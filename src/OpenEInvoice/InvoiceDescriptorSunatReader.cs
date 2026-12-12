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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Peruvian electronic invoice of SUNAT (UBL 2.1, customization 2.0): factura, boleta de venta, credit and debit note
/// </summary>
internal class InvoiceDescriptorSunatReader : IInvoiceDescriptorReader
{
    private static readonly Regex _Root = new(@":(Invoice|CreditNote|DebitNote)-2""", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _Customization = new(@"CustomizationID[^>]*>\s*2\.0\s*<", RegexOptions.None, TimeSpan.FromSeconds(1));


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return _Root.IsMatch(data) && _Customization.IsMatch(data) && Regex.IsMatch(data, @"UBLVersionID>\s*2\.1\s*<", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("cac", InvoiceDescriptorSunatWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorSunatWriter.Cbc);
        var root = doc.DocumentElement;
        var rootName = root.LocalName;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        decimal? optional(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.PEN;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), date(root, "cbc:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = rootName switch
        {
            "CreditNote" => InvoiceType.CreditNote,
            "DebitNote" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.InvoiceIssueTime = text(root, "cbc:IssueTime");
        desc.BusinessProcess = root.SelectSingleNode("cbc:InvoiceTypeCode/@listID", ns)?.Value?.Trim();
        if (rootName != "Invoice")
        {
            desc.CreditNoteReasonCode = text(root, "cac:DiscrepancyResponse/cbc:ResponseCode");
            if (text(root, "cac:DiscrepancyResponse/cbc:Description") is { } reason)
            {
                desc.AddNote(reason);
            }
            foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
            {
                if (text(reference, "cbc:ID") is { } id)
                {
                    desc.AddInvoiceReferencedDocument(id);
                }
            }
        }
        foreach (XmlNode note in root.SelectNodes("cbc:Note", ns))
        {
            if (!string.IsNullOrWhiteSpace(note.InnerText))
            {
                desc.AddNote(note.InnerText.Trim());
            }
        }
        desc.OrderNo = text(root, "cac:OrderReference/cbc:ID") ?? string.Empty;
        if (text(root, "cac:DespatchDocumentReference/cbc:ID") is { } despatch)
        {
            desc.SetDespatchAdviceReferencedDocument(despatch);
        }

        var supplier = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = _ReadParty(supplier, desc.SellerTaxRegistration, ns, text);
        desc.SellerContact = _ReadContact(supplier, text);
        var customer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = _ReadParty(customer, desc.BuyerTaxRegistration, ns, text);
        desc.BuyerContact = _ReadContact(customer, text);

        foreach (XmlNode terms in root.SelectNodes("cac:PaymentTerms[cbc:ID='FormaPago']", ns))
        {
            var id = text(terms, "cbc:PaymentMeansID") ?? string.Empty;
            if (id.StartsWith("Cuota", StringComparison.OrdinalIgnoreCase))
            {
                desc.AddTradePaymentTerms(id, date(terms, "cbc:PaymentDueDate"));
                var allTerms = desc.GetTradePaymentTerms();
                allTerms[allTerms.Count - 1].ActualAmount = optional(terms, "cbc:Amount");
            }
        }

        var lineNodes = root.SelectNodes($"cac:{rootName}Line", ns).Cast<XmlNode>().ToList();
        var igvRate = lineNodes.Select(n => n.SelectSingleNode("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='1000']", ns))
            .Where(n => n != null).Select(n => number(n, "cac:TaxCategory/cbc:Percent")).FirstOrDefault();
        foreach (XmlNode node in root.SelectNodes("cac:AllowanceCharge", ns))
        {
            var code = text(node, "cbc:AllowanceChargeReasonCode");
            var factor = optional(node, "cbc:MultiplierFactorNumeric");
            if (code == "02")
            {
                desc.AddTradeAllowance(optional(node, "cbc:BaseAmount"), currency, number(node, "cbc:Amount"), factor * 100m, null, TaxTypes.VAT, TaxCategoryCodes.S, igvRate);
            }
            else if (code == "49")
            {
                desc.AddTradeCharge(optional(node, "cbc:BaseAmount"), currency, number(node, "cbc:Amount"), factor * 100m, null, TaxTypes.VAT, TaxCategoryCodes.S, igvRate);
            }
        }

        var quantityName = rootName switch { "CreditNote" => "cbc:CreditedQuantity", "DebitNote" => "cbc:DebitedQuantity", _ => "cbc:InvoicedQuantity" };
        foreach (var row in lineNodes)
        {
            var quantity = row.SelectSingleNode(quantityName, ns);
            var tax = row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>()
                .FirstOrDefault(s => text(s, "cac:TaxCategory/cac:TaxScheme/cbc:ID") is "1000" or "9995" or "9996" or "9997" or "9998");
            var category = text(tax, "cac:TaxCategory/cac:TaxScheme/cbc:ID") switch
            {
                "1000" => TaxCategoryCodes.S,
                "9995" => TaxCategoryCodes.G,
                "9997" => TaxCategoryCodes.E,
                "9998" => TaxCategoryCodes.O,
                _ => TaxCategoryCodes.Z
            };
            var standardID = text(row, "cac:Item/cac:StandardItemIdentification/cbc:ID");
            var line = desc.AddTradeLineItem(text(row, "cbc:ID"), text(row, "cac:Item/cbc:Description") ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount"),
                unitCode: quantity?.Attributes?["unitCode"]?.Value?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.NIU,
                billedQuantity: number(row, quantityName),
                lineTotalAmount: number(row, "cbc:LineExtensionAmount"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: category == TaxCategoryCodes.S ? number(tax, "cac:TaxCategory/cbc:Percent") : 0m,
                id: standardID == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, standardID),
                sellerAssignedID: text(row, "cac:Item/cac:SellersItemIdentification/cbc:ID") ?? string.Empty);
            if (text(row, "cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode") is { } unspsc)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.TST, null, unspsc);
            }
            foreach (XmlNode node in row.SelectNodes("cac:AllowanceCharge", ns))
            {
                var code = text(node, "cbc:AllowanceChargeReasonCode");
                var factor = optional(node, "cbc:MultiplierFactorNumeric");
                if (code == "00")
                {
                    line.AddSpecifiedTradeAllowance(currency, optional(node, "cbc:BaseAmount"), number(node, "cbc:Amount"), factor * 100m, null);
                }
                else if (code == "47")
                {
                    line.AddSpecifiedTradeCharge(currency, optional(node, "cbc:BaseAmount"), number(node, "cbc:Amount"), factor * 100m, null);
                }
            }
        }

        foreach (XmlNode subtotal in root.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns))
        {
            var (category, percent) = text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:ID") switch
            {
                "1000" => (TaxCategoryCodes.S, igvRate),
                "9995" => (TaxCategoryCodes.G, 0m),
                "9997" => (TaxCategoryCodes.E, 0m),
                "9998" => (TaxCategoryCodes.O, 0m),
                _ => ((TaxCategoryCodes?)null, 0m)
            };
            if (category.HasValue)
            {
                desc.AddApplicableTradeTax(number(subtotal, "cbc:TaxableAmount"), percent, number(subtotal, "cbc:TaxAmount"), TaxTypes.VAT, category.Value);
            }
        }

        var totals = root.SelectSingleNode(rootName == "DebitNote" ? "cac:RequestedMonetaryTotal" : "cac:LegalMonetaryTotal", ns);
        var allowances = desc.GetTradeAllowances().Sum(a => a.ActualAmount);
        var charges = desc.GetTradeCharges().Sum(c => c.ActualAmount);
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            chargeTotalAmount: charges == 0m ? null : charges,
            allowanceTotalAmount: allowances == 0m ? null : allowances,
            taxBasisAmount: number(totals, "cbc:LineExtensionAmount"),
            taxTotalAmount: number(root, "cac:TaxTotal/cbc:TaxAmount"),
            grandTotalAmount: number(totals, "cbc:TaxInclusiveAmount"),
            duePayableAmount: number(totals, "cbc:PayableAmount"),
            roundingAmount: optional(totals, "cbc:PayableRoundingAmount"));
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, List<TaxRegistration> registrations, XmlNamespaceManager ns, Func<XmlNode, string, string> text)
    {
        var party = new Party();
        if (node == null)
        {
            return party;
        }
        registrations.Clear();
        var id = node.SelectSingleNode("cac:PartyIdentification/cbc:ID", ns);
        var scheme = id?.Attributes?["schemeID"]?.Value?.Trim();
        if (scheme == "6")
        {
            registrations.Add(new TaxRegistration { No = id.InnerText.Trim(), SchemeID = TaxRegistrationSchemeID.FC });
        }
        else if (id != null)
        {
            party.SpecifiedLegalOrganization = new LegalOrganization(null, id.InnerText.Trim()) { RegistrationTypeCode = scheme };
        }
        if (text(node, "cac:PartyName/cbc:Name") is { } tradingName)
        {
            party.SpecifiedLegalOrganization ??= new LegalOrganization();
            party.SpecifiedLegalOrganization.TradingBusinessName = tradingName;
        }
        party.Name = text(node, "cac:PartyLegalEntity/cbc:RegistrationName");
        var address = node.SelectSingleNode("cac:PartyLegalEntity/cac:RegistrationAddress", ns);
        party.CityCode = text(address, "cbc:ID");
        party.BranchID = text(address, "cbc:AddressTypeCode");
        party.Street2 = text(address, "cbc:CitySubdivisionName");
        party.City = text(address, "cbc:CityName");
        party.CountrySubdivisionName = text(address, "cbc:CountrySubentity");
        party.AddressLine3 = text(address, "cbc:District");
        party.Street = text(address, "cac:AddressLine/cbc:Line");
        party.Country = text(address, "cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>();
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, Func<XmlNode, string, string> text)
    {
        var phone = text(node, "cac:Contact/cbc:Telephone");
        var email = text(node, "cac:Contact/cbc:ElectronicMail");
        return (phone == null) && (email == null) ? null : new Contact { PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorSunatReader
