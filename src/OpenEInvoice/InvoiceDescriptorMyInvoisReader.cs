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
/// Reads the Malaysian electronic invoice of the LHDNM (MyInvois, UBL 2.1 document versions 1.0 and 1.1)
/// </summary>
internal class InvoiceDescriptorMyInvoisReader : IInvoiceDescriptorReader
{
    private static readonly Regex _Version = new("""
                                                 InvoiceTypeCode\s+listVersionID="1\.[01]"
                                                 """, RegexOptions.None, TimeSpan.FromSeconds(1));


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains(":Invoice-2") && _Version.IsMatch(data) && data.Contains("schemeID=\"TIN\"");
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
        ns.AddNamespace("cac", InvoiceDescriptorMyInvoisWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorMyInvoisWriter.Cbc);
        var root = doc.DocumentElement;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        decimal? optional(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.MYR;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), date(root, "cbc:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.InvoiceIssueTime = text(root, "cbc:IssueTime");
        desc.Type = text(root, "cbc:InvoiceTypeCode") switch
        {
            "02" or "04" => InvoiceType.CreditNote,
            "03" => InvoiceType.DebitNote,
            "11" => InvoiceType.SelfBilledInvoice,
            "12" or "14" => InvoiceType.SelfBilledCreditNote,
            "13" => InvoiceType.SelfBilledDebitNote,
            _ => InvoiceType.Invoice
        };
        if ((currency != CurrencyCodes.MYR) && (optional(root, "cac:TaxExchangeRate/cbc:CalculationRate") is { } rate))
        {
            desc.TaxCurrency = CurrencyCodes.MYR;
            desc.TaxExchangeRate = rate;
        }
        if (root.SelectSingleNode("cac:InvoicePeriod", ns) is { } period)
        {
            desc.SetBillingPeriod(date(period, "cbc:StartDate"), date(period, "cbc:EndDate"));
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            if (text(reference, "cbc:ID") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id);
                var references = desc.GetInvoiceReferencedDocuments();
                references[references.Count - 1].UniversallyUniqueIdentifier = text(reference, "cbc:UUID");
            }
        }
        desc.PaymentReference = text(root, "cac:BillingReference/cac:AdditionalDocumentReference/cbc:ID");

        var supplier = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = _ReadParty(supplier, desc.SellerTaxRegistration, ns, text);
        desc.SellerContact = _ReadContact(supplier, text);
        desc.SellerActivityCode = text(supplier, "cbc:IndustryClassificationCode");
        desc.Seller.Description = supplier?.SelectSingleNode("cbc:IndustryClassificationCode/@name", ns)?.Value?.Trim();
        var customer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = _ReadParty(customer, desc.BuyerTaxRegistration, ns, text);
        desc.BuyerContact = _ReadContact(customer, text);

        if (root.SelectSingleNode("cac:PaymentMeans", ns) is { } means)
        {
            desc.SetPaymentMeans(text(means, "cbc:PaymentMeansCode") switch
            {
                "01" => PaymentMeansTypeCodes.InCash,
                "02" => PaymentMeansTypeCodes.Cheque,
                "03" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                "04" => PaymentMeansTypeCodes.CreditCard,
                "05" => PaymentMeansTypeCodes.DebitCard,
                _ => PaymentMeansTypeCodes.InstrumentNotDefined
            });
            if (text(means, "cac:PayeeFinancialAccount/cbc:ID") is { } account)
            {
                desc.AddCreditorFinancialAccount(string.Empty, null, id: account);
            }
        }
        if (text(root, "cac:PaymentTerms/cbc:Note") is { } terms)
        {
            desc.AddTradePaymentTerms(terms);
        }
        foreach (XmlNode node in root.SelectNodes("cac:AllowanceCharge", ns))
        {
            var amount = number(node, "cbc:Amount");
            if (amount == 0m)
            {
                continue;
            }
            var reason = text(node, "cbc:AllowanceChargeReason");
            if (text(node, "cbc:ChargeIndicator") == "true")
            {
                desc.AddTradeCharge(null, currency, amount, reason, TaxTypes.VAT, TaxCategoryCodes.O, 0m);
            }
            else
            {
                desc.AddTradeAllowance(null, currency, amount, reason, TaxTypes.VAT, TaxCategoryCodes.O, 0m);
            }
        }

        var no = 0;
        foreach (XmlNode row in root.SelectNodes("cac:InvoiceLine", ns))
        {
            no++;
            var description = text(row, "cac:Item/cbc:Description");
            var quantity = row.SelectSingleNode("cbc:InvoicedQuantity", ns);
            var subtotals = row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>().ToList();
            var main = subtotals.FirstOrDefault(s => (text(s, "cbc:PerUnitAmount") == null) && (text(s, "cac:TaxCategory/cbc:ID") != "03"));
            var code = main == null ? "03" : text(main, "cac:TaxCategory/cbc:ID") ?? "06";
            var line = desc.AddTradeLineItem(text(row, "cbc:ID") ?? no.ToString(CultureInfo.InvariantCulture), text(row, "cac:Item/cbc:Name") ?? description ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount"),
                unitCode: quantity?.Attributes?["unitCode"]?.Value?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                description: description,
                unitQuantity: optional(row, "cac:Price/cbc:BaseQuantity"),
                billedQuantity: number(row, "cbc:InvoicedQuantity"),
                lineTotalAmount: number(row, "cbc:LineExtensionAmount"),
                taxType: TaxTypes.VAT,
                categoryCode: InvoiceDescriptorMyInvoisWriter.Category(code),
                taxPercent: main == null ? 0m : number(main, "cbc:Percent"),
                sellerAssignedID: text(row, "cac:Item/cac:SellersItemIdentification/cbc:ID") ?? string.Empty);
            line.TaxExemptionReason = text(main, "cac:TaxCategory/cbc:TaxExemptionReason");
            line.OriginTradeCountry = InvoiceDescriptorFacturaeWriter.Alpha2(text(row, "cac:Item/cac:OriginCountry/cbc:IdentificationCode"));
            foreach (XmlNode classification in row.SelectNodes("cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode", ns))
            {
                var list = classification.Attributes?["listID"]?.Value;
                if ((list is "PTC" or "CLASS") && !string.IsNullOrWhiteSpace(classification.InnerText))
                {
                    line.AddDesignatedProductClassification(list == "PTC" ? DesignatedProductClassificationClassCodes.HS : DesignatedProductClassificationClassCodes.ZZZ, null, classification.InnerText.Trim());
                }
            }
            var basis = optional(row, "cac:ItemPriceExtension/cbc:Amount");
            foreach (XmlNode node in row.SelectNodes("cac:AllowanceCharge", ns))
            {
                var amount = number(node, "cbc:Amount");
                if (amount == 0m)
                {
                    continue;
                }
                var factor = optional(node, "cbc:MultiplierFactorNumeric");
                var percent = factor.HasValue ? factor * 100m : null;
                var reason = text(node, "cbc:AllowanceChargeReason");
                if (text(node, "cbc:ChargeIndicator") == "true")
                {
                    line.AddSpecifiedTradeCharge(currency, basis, amount, percent, reason);
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, basis, amount, percent, reason);
                }
            }
            foreach (var subtotal in subtotals.Where(s => s != main))
            {
                var category = InvoiceDescriptorMyInvoisWriter.Category(text(subtotal, "cac:TaxCategory/cbc:ID"));
                var tax = new TradeLineItemTax
                {
                    TypeCode = category == TaxCategoryCodes.TTX ? TaxTypes.AAL : TaxTypes.VAT,
                    CategoryCode = category,
                    TaxAmount = number(subtotal, "cbc:TaxAmount")
                };
                if (optional(subtotal, "cbc:PerUnitAmount") is { } perUnit)
                {
                    tax.PerUnitAmount = perUnit;
                    tax.BaseUnitMeasure = subtotal.SelectSingleNode("cbc:BaseUnitMeasure/@unitCode", ns)?.Value?.StringToNullableEnum<QuantityCodes>();
                }
                else
                {
                    tax.Percent = number(subtotal, "cbc:Percent");
                }
                line.AdditionalTaxes.Add(tax);
            }
        }

        // the tax breakdown of the main taxes of the lines by category and rate
        var mainTaxes = root.SelectNodes("cac:InvoiceLine", ns).Cast<XmlNode>().Zip(desc.GetTradeLineItems(), (row, line) => (row, line)).ToList();
        foreach (var group in mainTaxes.GroupBy(p => (p.line.TaxCategoryCode ?? TaxCategoryCodes.S, p.line.TaxPercent)))
        {
            var basis = group.Sum(p => p.line.LineTotalAmount ?? 0m);
            var amount = group.Sum(p => p.line.TaxCategoryCode == TaxCategoryCodes.TTX ? 0m
                : number(p.row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>().FirstOrDefault(s => text(s, "cbc:PerUnitAmount") == null), "cbc:TaxAmount"));
            var reason = group.Select(p => p.line.TaxExemptionReason).FirstOrDefault(r => r != null);
            desc.AddApplicableTradeTax(basis, group.Key.TaxPercent, amount, TaxTypes.VAT, group.Key.Item1, exemptionReason: reason);
        }

        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal", ns);
        desc.SetTotals(lineTotalAmount: number(totals, "cbc:LineExtensionAmount"),
            chargeTotalAmount: optional(totals, "cbc:ChargeTotalAmount"),
            allowanceTotalAmount: optional(totals, "cbc:AllowanceTotalAmount"),
            taxBasisAmount: number(totals, "cbc:TaxExclusiveAmount"),
            taxTotalAmount: number(root, "cac:TaxTotal/cbc:TaxAmount"),
            grandTotalAmount: number(totals, "cbc:TaxInclusiveAmount"),
            totalPrepaidAmount: optional(root, "cac:PrepaidPayment/cbc:PaidAmount"),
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
        foreach (XmlNode id in node.SelectNodes("cac:PartyIdentification/cbc:ID", ns))
        {
            var value = id.InnerText.Trim();
            var scheme = id.Attributes?["schemeID"]?.Value?.Trim();
            switch (scheme)
            {
                case "TIN":
                    registrations.Add(new TaxRegistration { No = value, SchemeID = TaxRegistrationSchemeID.FC });
                    break;
                case "SST":
                    registrations.AddRange(value.Split(';').Select(n => n.Trim()).Where(n => n.Length > 0 && n != "NA").Select(n => new TaxRegistration { No = n, SchemeID = TaxRegistrationSchemeID.VA }));
                    break;
                case "TTX":
                    party.TourismTaxRegistration = value is "" or "NA" ? null : value;
                    break;
                default:
                    if (party.SpecifiedLegalOrganization == null)
                    {
                        party.SpecifiedLegalOrganization = new LegalOrganization(null, value) { RegistrationTypeCode = scheme };
                    }
                    break;
            }
        }
        party.Name = text(node, "cac:PartyLegalEntity/cbc:RegistrationName") ?? text(node, "cac:PartyName/cbc:Name");
        var address = node.SelectSingleNode("cac:PostalAddress", ns);
        var lines = address?.SelectNodes("cac:AddressLine/cbc:Line", ns).Cast<XmlNode>().Select(l => l.InnerText.Trim()).Where(l => l.Length > 0).ToList() ?? [];
        party.Street = lines.ElementAtOrDefault(0);
        party.Street2 = lines.ElementAtOrDefault(1);
        party.AddressLine3 = lines.Count > 2 ? string.Join(", ", lines.Skip(2)) : null;
        party.City = text(address, "cbc:CityName");
        party.Postcode = text(address, "cbc:PostalZone");
        party.Country = InvoiceDescriptorFacturaeWriter.Alpha2(text(address, "cac:Country/cbc:IdentificationCode"));
        var state = text(address, "cbc:CountrySubentityCode");
        if (int.TryParse(state, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && (code >= 1) && (code <= 16))
        {
            party.CountrySubdivisionName = InvoiceDescriptorMyInvoisWriter.States[code];
        }
        else if (party.Country == CountryCodes.MY)
        {
            party.CountrySubdivisionName = state;
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, Func<XmlNode, string, string> text)
    {
        var phone = text(node, "cac:Contact/cbc:Telephone");
        var email = text(node, "cac:Contact/cbc:ElectronicMail");
        return (phone == null) && (email == null) ? null : new Contact { PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorMyInvoisReader
