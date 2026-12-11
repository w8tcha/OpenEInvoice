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
/// Reads the electronic invoice (factura electrónica, rFE version 1.00) of Panama, also signed
/// </summary>
internal class InvoiceDescriptorFePanamaReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorFePanamaWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?rFE[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("p", InvoiceDescriptorFePanamaWriter.Ns);
        var fe = doc.SelectSingleNode("//p:rFE", ns);
        if (fe == null)
        {
            throw new IllegalStreamException("The document contains no rFE");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => (value?.Length >= 19) && DateTime.TryParseExact(value.Substring(0, 19), "yyyy-MM-dd'T'HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var general = fe.SelectSingleNode("p:gDGen", ns);
        var desc = InvoiceDescriptor.CreateInvoice($"{text(general, "p:dPtoFacDF")}-{text(general, "p:dNroDF")}",
            date(text(general, "p:dFechaEm")) ?? DateTime.MinValue, CurrencyCodes.USD);
        desc.Profile = Profile.Comfort;
        desc.Type = text(general, "p:iDoc") switch
        {
            "04" or "06" => InvoiceType.CreditNote,
            "05" or "07" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.UniversallyUniqueIdentifier = text(fe, "p:dId");
        desc.TestEnvironment = text(general, "p:iAmb") == "2";
        if (text(general, "p:dInfEmFE") is { } note)
        {
            desc.AddNote(note);
        }

        var issuer = general?.SelectSingleNode("p:gEmis", ns);
        desc.Seller = _Party(issuer, "dDirecEm", "gUbiEm", text);
        desc.Seller.Name = text(issuer, "p:dNombEm");
        desc.Seller.Country = CountryCodes.PA;
        desc.Seller.BranchID = text(issuer, "p:dSucEm");
        desc.Seller.Coordinates = text(issuer, "p:dCoordEm");
        if (text(issuer, "p:gRucEmi/p:dRuc") is { } ruc)
        {
            desc.AddSellerTaxRegistration($"{ruc} DV {text(issuer, "p:gRucEmi/p:dDV")}", TaxRegistrationSchemeID.FC);
        }
        desc.SellerContact = new Contact { PhoneNo = text(issuer, "p:dTfnEm"), EmailAddress = text(issuer, "p:dCorElectEmi") };

        var receiver = general?.SelectSingleNode("p:gDatRec", ns);
        if (receiver != null)
        {
            desc.Buyer = _Party(receiver, "dDirecRec", "gUbiRec", text);
            desc.Buyer.Name = text(receiver, "p:dNombRec");
            desc.Buyer.Country = text(receiver, "p:cPaisRec")?.StringToNullableEnum<CountryCodes>() ?? CountryCodes.PA;
            if (text(receiver, "p:gRucRec/p:dRuc") is { } buyerRuc)
            {
                var check = text(receiver, "p:gRucRec/p:dDV");
                desc.AddBuyerTaxRegistration(check != null ? $"{buyerRuc} DV {check}" : buyerRuc, TaxRegistrationSchemeID.FC);
            }
            else if (text(receiver, "p:gIdExt/p:dIdExt") is { } foreign)
            {
                desc.AddBuyerTaxRegistration(foreign, TaxRegistrationSchemeID.VA);
            }
            if ((text(receiver, "p:dTfnRec") != null) || (text(receiver, "p:dCorElectRec") != null))
            {
                desc.BuyerContact = new Contact { PhoneNo = text(receiver, "p:dTfnRec"), EmailAddress = text(receiver, "p:dCorElectRec") };
            }
        }

        foreach (var reference in general?.SelectNodes("p:gDFRef", ns).Cast<XmlNode>() ?? [])
        {
            if (text(reference, "p:gDFRefNum/p:gDFRefFE/p:dCUFERef") is { } cufe)
            {
                desc.AddInvoiceReferencedDocument(cufe, date(text(reference, "p:dFechaDFRef")));
            }
        }

        foreach (XmlNode row in fe.SelectNodes("p:gItem", ns))
        {
            var (rate, category) = text(row, "p:gITBMSItem/p:dTasaITBMS") switch
            {
                "01" => (7m, TaxCategoryCodes.S),
                "02" => (10m, TaxCategoryCodes.S),
                "03" => (15m, TaxCategoryCodes.S),
                _ => (0m, TaxCategoryCodes.E)
            };
            var quantity = number(row, "p:dCantCodInt");
            var unitCode = text(row, "p:cUnidad");
            var unit = InvoiceDescriptorFePanamaWriter.Units.FirstOrDefault(u => u.Unit == unitCode);
            var line = desc.AddTradeLineItem(text(row, "p:dCodProd") ?? text(row, "p:dSecItem") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, "p:dDescProd") ?? string.Empty,
                description: text(row, "p:dInfEmFE"),
                netUnitPrice: number(row, "p:gPrecios/p:dPrUnit"),
                unitCode: unit.Unit != null ? unit.Code : QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: number(row, "p:gPrecios/p:dPrItem"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: rate);
            line.SellerAssignedID = text(row, "p:dCodProd");
            var discount = number(row, "p:gPrecios/p:dPrUnitDesc") * quantity;
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(desc.Currency, null, discount, null, null);
            }
        }

        foreach (var group in fe.SelectNodes("p:gItem", ns).Cast<XmlNode>().GroupBy(r => text(r, "p:gITBMSItem/p:dTasaITBMS") ?? "00").OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var (rate, category) = group.Key switch
            {
                "01" => (7m, TaxCategoryCodes.S),
                "02" => (10m, TaxCategoryCodes.S),
                "03" => (15m, TaxCategoryCodes.S),
                _ => (0m, TaxCategoryCodes.E)
            };
            desc.AddApplicableTradeTax(Math.Round(group.Sum(r => number(r, "p:gPrecios/p:dPrItem")), 2, MidpointRounding.AwayFromZero), rate,
                Math.Round(group.Sum(r => number(r, "p:gITBMSItem/p:dValITBMS")), 2, MidpointRounding.AwayFromZero), TaxTypes.VAT, category);
        }

        var totals = fe.SelectSingleNode("p:gTot", ns);
        foreach (var payment in totals?.SelectNodes("p:gFormaPago", ns).Cast<XmlNode>() ?? [])
        {
            var form = text(payment, "p:iFormaPago");
            if (form == "01")
            {
                desc.AddTradePaymentTerms(string.Empty, date(text(totals, "p:gPagPlazo/p:dFecItPlazo")));
            }
            else if (desc.PaymentMeans == null)
            {
                desc.PaymentMeans = new PaymentMeans
                {
                    TypeCode = form switch
                    {
                        "02" => PaymentMeansTypeCodes.InCash,
                        "03" => PaymentMeansTypeCodes.CreditCard,
                        "04" => PaymentMeansTypeCodes.DebitCard,
                        "08" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                        "09" => PaymentMeansTypeCodes.Cheque,
                        _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                    }
                };
            }
        }

        if (text(fe, "p:gPedComGl/p:dNroPed") is { } order)
        {
            desc.OrderNo = order;
        }

        var total = number(totals, "p:dVTot");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: number(totals, "p:dTotNeto"),
            taxTotalAmount: number(totals, "p:dTotITBMS"),
            grandTotalAmount: total,
            duePayableAmount: total);
        return desc;
    } // !Load()


    private static Party _Party(XmlNode node, string street, string location, Func<XmlNode, string, string> text)
    {
        var place = node?.SelectSingleNode("*[local-name()='" + location + "']");
        var district = text(place, "*[local-name()='dDistr']");
        var corregimiento = text(place, "*[local-name()='dCorreg']");
        return new Party
        {
            Street = text(node, "*[local-name()='" + street + "']"),
            AddressLine3 = text(place, "*[local-name()='dCodUbi']"),
            Street2 = corregimiento != district ? corregimiento : null,
            City = district,
            CountrySubdivisionName = text(place, "*[local-name()='dProv']")
        };
    } // !_Party()
} // !InvoiceDescriptorFePanamaReader
