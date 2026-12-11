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
/// Reads the electronic document (DE, SIFEN) of Paraguay, also signed
/// </summary>
internal class InvoiceDescriptorSifenReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorSifenWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?DE[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("s", InvoiceDescriptorSifenWriter.Ns);
        var de = doc.SelectSingleNode("//s:DE", ns);
        if (de == null)
        {
            throw new IllegalStreamException("The document contains no DE");
        }

        string text(XmlNode node, string xpath)
        {
            var found = node?.SelectSingleNode(xpath, ns);
            var value = (found is XmlAttribute attribute ? attribute.Value : found?.InnerText)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => (value?.Length >= 10) && DateTime.TryParseExact(value.Length >= 19 ? value.Substring(0, 19) : value.Substring(0, 10),
            value.Length >= 19 ? "yyyy-MM-dd'T'HH:mm:ss" : "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var stamp = de.SelectSingleNode("s:gTimb", ns);
        var general = de.SelectSingleNode("s:gDatGralOpe", ns);
        var operation = general?.SelectSingleNode("s:gOpeCom", ns);
        var type = text(stamp, "s:iTiDE") ?? "1";
        var currency = text(operation, "s:cMoneOpe")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.PYG;

        var desc = InvoiceDescriptor.CreateInvoice($"{text(stamp, "s:dEst")}-{text(stamp, "s:dPunExp")}-{text(stamp, "s:dNumDoc")}",
            date(text(general, "s:dFeEmiDE")) ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = type switch
        {
            "5" => InvoiceType.CreditNote,
            "6" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.UniversallyUniqueIdentifier = text(de, "@Id");
        desc.NumberingAuthorization = new NumberingAuthorization { ID = text(stamp, "s:dNumTim"), StartDate = date(text(stamp, "s:dFeIniT")) };
        if (currency != CurrencyCodes.PYG)
        {
            desc.TaxExchangeRate = number(operation, "s:dTiCam");
        }

        var issuer = general?.SelectSingleNode("s:gEmis", ns);
        desc.Seller = _Party(issuer, "dDirEmi", "dNumCas", "cDepEmi", "cCiuEmi", "dDesCiuEmi", text);
        desc.Seller.Name = text(issuer, "s:dNomEmi");
        desc.Seller.Country = CountryCodes.PY;
        desc.Seller.BranchID = text(issuer, "s:dDenSuc");
        desc.Seller.Description = text(issuer, "s:gActEco/s:dDesActEco");
        if (text(issuer, "s:dNomFanEmi") is { } trading)
        {
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
        }
        if (text(issuer, "s:dRucEm") is { } ruc)
        {
            desc.AddSellerTaxRegistration($"{ruc}-{text(issuer, "s:dDVEmi")}", TaxRegistrationSchemeID.FC);
        }
        var activities = issuer?.SelectNodes("s:gActEco/s:cActEco", ns).Cast<XmlNode>().Select(n => n.InnerText.Trim()).ToList() ?? [];
        desc.SellerActivityCode = activities.Count > 0 ? string.Join(",", activities) : null;
        desc.SellerContact = new Contact { PhoneNo = text(issuer, "s:dTelEmi"), EmailAddress = text(issuer, "s:dEmailE") };

        var receiver = general?.SelectSingleNode("s:gDatRec", ns);
        if ((receiver != null) && (text(receiver, "s:iTipIDRec") != "5"))
        {
            desc.Buyer = _Party(receiver, "dDirRec", "dNumCasRec", "cDepRec", "cCiuRec", "dDesCiuRec", text);
            desc.Buyer.Name = text(receiver, "s:dNomRec");
            var country = text(receiver, "s:cPaisRec");
            desc.Buyer.Country = country == "PRY" ? CountryCodes.PY
                : Enum.GetValues(typeof(CountryCodes)).Cast<CountryCodes>().Cast<CountryCodes?>().FirstOrDefault(c => InvoiceDescriptorFacturaeWriter.Alpha3(c) == country);
            if (text(receiver, "s:dRucRec") is { } buyerRuc)
            {
                desc.AddBuyerTaxRegistration($"{buyerRuc}-{text(receiver, "s:dDVRec")}", TaxRegistrationSchemeID.FC);
            }
            else if (text(receiver, "s:dNumIDRec") is { } id)
            {
                if (text(receiver, "s:iTipIDRec") == "1")
                {
                    desc.Buyer.ID = new GlobalID(null, id);
                }
                else
                {
                    desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.VA);
                }
            }
            if ((text(receiver, "s:dTelRec") != null) || (text(receiver, "s:dEmailRec") != null))
            {
                desc.BuyerContact = new Contact { PhoneNo = text(receiver, "s:dTelRec"), EmailAddress = text(receiver, "s:dEmailRec") };
            }
        }

        var specific = de.SelectSingleNode("s:gDtipDE", ns);
        var condition = specific?.SelectSingleNode("s:gCamCond", ns);
        if (text(condition, "s:iCondOpe") == "2")
        {
            var days = Regex.Match(text(condition, "s:gPagCred/s:dPlazoCre") ?? string.Empty, "[0-9]+", RegexOptions.None, TimeSpan.FromSeconds(1));
            desc.AddTradePaymentTerms(string.Empty, days.Success ? desc.InvoiceDate.Value.Date.AddDays(int.Parse(days.Value, CultureInfo.InvariantCulture)) : null);
        }
        else if (text(condition, "s:gPaConEIni/s:iTiPago") is { } payment)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = payment switch
                {
                    "1" => PaymentMeansTypeCodes.InCash,
                    "2" => PaymentMeansTypeCodes.Cheque,
                    "3" => PaymentMeansTypeCodes.CreditCard,
                    "4" => PaymentMeansTypeCodes.DebitCard,
                    "5" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }
        if (text(specific, "s:gCamNCDE/s:iMotEmi") is { } reason)
        {
            desc.CreditNoteReasonCode = reason;
        }

        foreach (var row in specific?.SelectNodes("s:gCamItem", ns).Cast<XmlNode>() ?? [])
        {
            var affectation = text(row, "s:gCamIVA/s:iAfecIVA") ?? "3";
            var rate = affectation is "1" or "4" ? number(row, "s:gCamIVA/s:dTasaIVA") : 0m;
            var factor = 1m + (rate / 100m);
            var quantity = number(row, "s:dCantProSer");
            var unitCode = text(row, "s:cUniMed");
            var unit = InvoiceDescriptorSifenWriter.Units.FirstOrDefault(u => u.Number == unitCode);
            var net = affectation is "1" or "4" ? number(row, "s:gCamIVA/s:dBasGravIVA") + number(row, "s:gCamIVA/s:dBasExe") : number(row, "s:gValorItem/s:gValorRestaItem/s:dTotOpeItem");
            var line = desc.AddTradeLineItem(text(row, "s:dCodInt") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture), text(row, "s:dDesProSer") ?? string.Empty,
                description: text(row, "s:dInfItem"),
                netUnitPrice: Math.Round(number(row, "s:gValorItem/s:dPUniProSer") / factor, 8, MidpointRounding.AwayFromZero),
                unitCode: unit.Number != null ? unit.Code : QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: affectation switch { "2" => TaxCategoryCodes.Z, "3" => TaxCategoryCodes.E, _ => TaxCategoryCodes.S },
                taxPercent: rate);
            line.SellerAssignedID = text(row, "s:dCodInt");
            var discount = number(row, "s:gValorItem/s:gValorRestaItem/s:dDescItem") * quantity;
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, null, Math.Round(discount / factor, 8, MidpointRounding.AwayFromZero), null, null);
            }
        }

        if (text(de, "s:gCamGen/s:dOrdCompra") is { } order)
        {
            desc.OrderNo = order;
        }
        foreach (XmlNode reference in de.SelectNodes("s:gCamDEAsoc", ns))
        {
            if (text(reference, "s:dCdCDERef") is { } cdc)
            {
                desc.AddInvoiceReferencedDocument(cdc);
            }
        }

        var totals = de.SelectSingleNode("s:gTotSub", ns);
        var base10 = number(totals, "s:dBaseGrav10");
        var base5 = number(totals, "s:dBaseGrav5");
        var vat10 = number(totals, "s:dIVA10");
        var vat5 = number(totals, "s:dIVA5");
        var exempt = number(totals, "s:dSubExe");
        var exonerated = number(totals, "s:dSubExo");
        if ((base10 != 0m) || (vat10 != 0m))
        {
            desc.AddApplicableTradeTax(base10, 10m, vat10, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if ((base5 != 0m) || (vat5 != 0m))
        {
            desc.AddApplicableTradeTax(base5, 5m, vat5, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if (exonerated != 0m)
        {
            desc.AddApplicableTradeTax(exonerated, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        }
        if (exempt != 0m)
        {
            desc.AddApplicableTradeTax(exempt, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        var total = number(totals, "s:dTotGralOpe");
        var rounding = number(totals, "s:dRedon");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: base10 + base5 + exempt + exonerated,
            taxTotalAmount: number(totals, "s:dTotIVA"),
            grandTotalAmount: total + rounding,
            duePayableAmount: total,
            roundingAmount: rounding != 0m ? -rounding : null);
        return desc;
    } // !Load()


    private static Party _Party(XmlNode node, string street, string house, string department, string city, string cityName, Func<XmlNode, string, string> text)
    {
        var address = text(node, "s:" + street);
        var number = text(node, "s:" + house);
        if ((address != null) && (number != null) && (number != "0") && !address.EndsWith(" " + number, StringComparison.Ordinal))
        {
            address += " " + number;
        }
        return new Party
        {
            Street = address,
            CountrySubdivisionName = text(node, "s:" + department),
            AddressLine3 = text(node, "s:" + city),
            City = text(node, "s:" + cityName)
        };
    } // !_Party()
} // !InvoiceDescriptorSifenReader
