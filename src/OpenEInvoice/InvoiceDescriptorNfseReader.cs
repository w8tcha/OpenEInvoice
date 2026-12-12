/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */



using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the declaration of a service (DPS, versions 1.00 to 1.02) and the authorized NFS-e of the national standard of the
/// Brazilian electronic service invoice (NFS-e Nacional), also signed
/// </summary>
internal class InvoiceDescriptorNfseReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorNfseWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?infDPS[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", InvoiceDescriptorNfseWriter.Ns);
        var dps = doc.SelectSingleNode("//n:infDPS", ns);
        if (dps == null)
        {
            throw new IllegalStreamException("The document contains no DPS");
        }
        var nfse = doc.SelectSingleNode("//n:infNFSe", ns);

        string text(XmlNode node, string xpath)
        {
            var found = node?.SelectSingleNode(xpath, ns);
            var value = (found is XmlAttribute attribute ? attribute.Value : found?.InnerText)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => (value?.Length >= 10) && DateTime.TryParseExact(value.Length >= 19 ? value.Substring(0, 19) : value.Substring(0, 10),
            value.Length >= 19 ? "yyyy-MM-dd'T'HH:mm:ss" : "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var desc = InvoiceDescriptor.CreateInvoice($"{text(dps, "n:serie")}-{text(dps, "n:nDPS")}", date(text(dps, "n:dhEmi")) ?? DateTime.MinValue, CurrencyCodes.BRL);
        desc.Profile = Profile.Comfort;
        desc.TestEnvironment = text(dps, "n:tpAmb") == "2";
        if ((date(text(dps, "n:dCompet")) is { } competence) && (competence.Date != desc.InvoiceDate.Value.Date))
        {
            desc.ActualDeliveryDate = competence;
        }
        if (text(nfse, "@Id") is { } key)
        {
            desc.UniversallyUniqueIdentifier = key.StartsWith("NFS", StringComparison.Ordinal) ? key.Substring(3) : key;
        }

        var provider = dps.SelectSingleNode("n:prest", ns);
        var issuer = nfse?.SelectSingleNode("n:emit", ns);
        var issuerAddress = issuer?.SelectSingleNode("n:enderNac", ns);
        desc.Seller = new Party
        {
            Name = text(issuer, "n:xNome") ?? text(provider, "n:xNome"),
            Street = _Street(text(issuerAddress, "n:xLgr"), text(issuerAddress, "n:nro")),
            AddressLine3 = text(issuerAddress, "n:xBairro"),
            Postcode = text(issuerAddress, "n:CEP"),
            CountrySubdivisionName = text(issuerAddress, "n:UF"),
            City = text(nfse, "n:xLocEmi"),
            CityCode = text(dps, "n:cLocEmi"),
            Country = CountryCodes.BR
        };
        if ((text(provider, "n:CNPJ") ?? text(provider, "n:CPF")) is { } sellerID)
        {
            desc.AddSellerTaxRegistration(sellerID, TaxRegistrationSchemeID.FC);
        }
        if (text(provider, "n:IM") is { } sellerIM)
        {
            desc.AddSellerTaxRegistration(sellerIM, TaxRegistrationSchemeID.VA);
        }
        desc.SellerContact = new Contact { PhoneNo = text(provider, "n:fone"), EmailAddress = text(provider, "n:email") };
        desc.SellerTaxRegime = (text(provider, "n:regTrib/n:opSimpNac"), text(provider, "n:regTrib/n:regApTribSN")) switch
        {
            ("2", _) => "4",
            ("3", "1") => "1",
            ("3", _) => "2",
            _ => "3"
        };

        var taker = dps.SelectSingleNode("n:toma", ns);
        if (taker != null)
        {
            var address = taker.SelectSingleNode("n:end", ns);
            desc.Buyer = new Party
            {
                Name = text(taker, "n:xNome"),
                Street = _Street(text(address, "n:xLgr"), text(address, "n:nro")),
                AddressLine3 = text(address, "n:xBairro"),
                Postcode = text(address, "n:endNac/n:CEP") ?? text(address, "n:endExt/n:cEndPost"),
                CityCode = text(address, "n:endNac/n:cMun"),
                City = text(address, "n:endExt/n:xCidade"),
                Country = text(address, "n:endExt/n:cPais")?.StringToNullableEnum<CountryCodes>() ?? CountryCodes.BR
            };
            if ((text(taker, "n:CNPJ") ?? text(taker, "n:CPF") ?? text(taker, "n:NIF")) is { } buyerID)
            {
                desc.AddBuyerTaxRegistration(buyerID, TaxRegistrationSchemeID.FC);
            }
            if (text(taker, "n:IM") is { } buyerIM)
            {
                desc.AddBuyerTaxRegistration(buyerIM, TaxRegistrationSchemeID.VA);
            }
            if ((text(taker, "n:fone") != null) || (text(taker, "n:email") != null))
            {
                desc.BuyerContact = new Contact { PhoneNo = text(taker, "n:fone"), EmailAddress = text(taker, "n:email") };
            }
        }

        var place = text(dps, "n:serv/n:locPrest/n:cLocPrestacao");
        if ((place != null) && (place != desc.Seller.CityCode))
        {
            desc.ShipTo = new Party { CityCode = place, Country = CountryCodes.BR };
        }
        if (text(dps, "n:serv/n:infoCompl/n:xPed") is { } order)
        {
            desc.OrderNo = order;
        }
        if (text(dps, "n:serv/n:infoCompl/n:xInfComp") is { } note)
        {
            desc.AddNote(note);
        }

        var values = dps.SelectSingleNode("n:valores", ns);
        var service = number(values, "n:vServPrest/n:vServ");
        var discount = number(values, "n:vDescCondIncond/n:vDescIncond");
        var notTaxed = text(values, "n:trib/n:tribMun/n:tribISSQN") is "2" or "3" or "4";
        var rate = nfse != null ? number(nfse, "n:valores/n:pAliqAplic") : 0m;
        if (rate == 0m)
        {
            rate = number(values, "n:trib/n:tribMun/n:pAliq") is var given && given != 0m ? given : number(values, "n:trib/n:totTrib/n:pTotTribSN");
        }
        var line = desc.AddTradeLineItem("1", text(dps, "n:serv/n:cServ/n:xDescServ") ?? string.Empty,
            netUnitPrice: service,
            unitCode: QuantityCodes.C62,
            billedQuantity: 1m,
            lineTotalAmount: service - discount,
            taxType: TaxTypes.VAT,
            categoryCode: notTaxed ? TaxCategoryCodes.O : TaxCategoryCodes.S,
            taxPercent: notTaxed ? 0m : rate);
        if (text(dps, "n:serv/n:cServ/n:cTribNac") is { } code)
        {
            line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, code, text(nfse, "n:xTribNac"));
        }
        if (text(dps, "n:serv/n:cServ/n:cNBS") is { } nbs)
        {
            line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, nbs, text(nfse, "n:xNBS"));
        }
        if (discount != 0m)
        {
            line.AddSpecifiedTradeAllowance(CurrencyCodes.BRL, service, discount, null, null);
        }

        var basis = service - discount;
        var tax = nfse != null ? number(nfse, "n:valores/n:vISSQN") : 0m;
        desc.AddApplicableTradeTax(basis, notTaxed ? 0m : rate, tax, TaxTypes.VAT, notTaxed ? TaxCategoryCodes.O : TaxCategoryCodes.S);
        var net = nfse != null && text(nfse, "n:valores/n:vLiq") != null ? number(nfse, "n:valores/n:vLiq") : basis;
        desc.SetTotals(lineTotalAmount: basis,
            taxBasisAmount: basis,
            taxTotalAmount: tax,
            grandTotalAmount: basis,
            duePayableAmount: net);
        return desc;
    } // !Load()


    private static string _Street(string street, string number) => street == null ? null
        : (number == null || number == "S/N" || number == "0" ? street : street + ", " + number);
} // !InvoiceDescriptorNfseReader
