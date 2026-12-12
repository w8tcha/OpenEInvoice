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
/// Reads the Cambodian CamInvoice e-invoice (UBL 2.1 invoice, credit note or debit note without customization id)
/// </summary>
internal class InvoiceDescriptorCamInvoiceReader : IInvoiceDescriptorReader
{
    private static readonly Regex _Root = new(@"xsd:(Invoice|CreditNote|DebitNote)-2""", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _Cambodian = new(@"EndpointID[^>]*>\s*KHUID|IdentificationCode[^>]*>\s*KH\s*<", RegexOptions.None, TimeSpan.FromSeconds(1));


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return _Root.IsMatch(data) && (data.IndexOf("CustomizationID", StringComparison.Ordinal) < 0) && (data.IndexOf("ProfileID", StringComparison.Ordinal) < 0)
            && _Cambodian.IsMatch(data);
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
        ns.AddNamespace("cac", InvoiceDescriptorCamInvoiceWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorCamInvoiceWriter.Cbc);
        var root = doc.DocumentElement;
        var kind = root.LocalName;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal? optional(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        decimal number(XmlNode node, string xpath) => optional(node, xpath) ?? 0m;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.KHR;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), DateTime.MinValue, currency);
        desc.InvoiceDate = date(root, "cbc:IssueDate");
        desc.Profile = Profile.Comfort;
        desc.Type = kind switch
        {
            "CreditNote" => InvoiceType.CreditNote,
            "DebitNote" => InvoiceType.DebitNote,
            _ => text(root, "cbc:InvoiceTypeCode") == "388" ? InvoiceType.TaxInvoice : InvoiceType.Invoice
        };
        foreach (XmlNode note in root.SelectNodes("cbc:Note", ns))
        {
            if (!string.IsNullOrWhiteSpace(note.InnerText))
            {
                desc.AddNote(Regex.Replace(note.InnerText.Trim(), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)));
            }
        }
        var terms = text(root, "cac:PaymentTerms/cbc:Note");
        var dueDate = date(root, "cbc:DueDate");
        if ((terms != null) || dueDate.HasValue)
        {
            desc.AddTradePaymentTerms(terms ?? string.Empty, dueDate);
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            if (text(reference, "cbc:ID") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id);
                var added = desc.GetInvoiceReferencedDocuments();
                added[added.Count - 1].UniversallyUniqueIdentifier = text(reference, "cbc:UUID");
            }
        }
        foreach (XmlNode reference in root.SelectNodes("cac:AdditionalDocumentReference", ns))
        {
            if (text(reference, "cbc:ID") is not { } id)
            {
                continue;
            }
            var embedded = reference.SelectSingleNode("cac:Attachment/cbc:EmbeddedDocumentBinaryObject", ns);
            byte[] content = null;
            if (!string.IsNullOrWhiteSpace(embedded?.InnerText))
            {
                try
                {
                    content = Convert.FromBase64String(embedded.InnerText.Trim());
                }
                catch (FormatException)
                {
                    content = null;
                }
            }
            desc.AddAdditionalReferencedDocument(id, null, name: text(reference, "cbc:DocumentDescription"), attachmentBinaryObject: content,
                filename: embedded?.Attributes?["filename"]?.Value, uriID: text(reference, "cac:Attachment/cac:ExternalReference/cbc:URI"));
        }

        var seller = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = _ReadParty(seller, text);
        desc.SellerContact = _ReadContact(seller, text);
        if (text(seller, "cac:PartyTaxScheme/cbc:CompanyID") is { } sellerTin)
        {
            desc.AddSellerTaxRegistration(sellerTin, TaxRegistrationSchemeID.VA);
        }
        var buyer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = _ReadParty(buyer, text);
        desc.BuyerContact = _ReadContact(buyer, text);
        if (text(buyer, "cac:PartyTaxScheme/cbc:CompanyID") is { } buyerTin)
        {
            desc.AddBuyerTaxRegistration(buyerTin, TaxRegistrationSchemeID.VA);
        }
        if (optional(root, "cac:TaxExchangeRate/cbc:CalculationRate") is { } rate)
        {
            desc.TaxExchangeRate = rate;
            desc.TaxCurrency = text(root, "cac:TaxExchangeRate/cbc:TargetCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.KHR;
        }

        // VAT subtotals: a subtotal without scheme is VAT too
        bool isVat(XmlNode subtotal) => (text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:ID") ?? "VAT") == "VAT";
        TaxCategoryCodes category(XmlNode subtotal) => text(subtotal, "cac:TaxCategory/cbc:ID") == "Z" ? TaxCategoryCodes.Z : TaxCategoryCodes.S;

        var vatSubtotals = root.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>().Where(isVat).ToList();
        var documentVat = vatSubtotals.Count == 1 ? vatSubtotals[0] : null;
        foreach (XmlNode node in root.SelectNodes("cac:AllowanceCharge", ns))
        {
            var amount = number(node, "cbc:Amount");
            if (amount == 0m)
            {
                continue;
            }
            var reason = text(node, "cbc:AllowanceChargeReason");
            var taxCategory = documentVat == null ? TaxCategoryCodes.S : category(documentVat);
            var percent = documentVat == null ? 0m : number(documentVat, "cac:TaxCategory/cbc:Percent");
            if (text(node, "cbc:ChargeIndicator") == "true")
            {
                desc.AddTradeCharge(null, currency, amount, reason, TaxTypes.VAT, taxCategory, percent);
            }
            else
            {
                desc.AddTradeAllowance(null, currency, amount, reason, TaxTypes.VAT, taxCategory, percent);
            }
        }

        var no = 0;
        foreach (XmlNode row in root.SelectNodes($"cac:{kind}Line", ns))
        {
            no++;
            var quantity = row.SelectSingleNode("cbc:InvoicedQuantity|cbc:CreditedQuantity|cbc:DebitedQuantity", ns);
            var subtotals = row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>().ToList();
            var vat = subtotals.FirstOrDefault(isVat);
            var description = text(row, "cac:Item/cbc:Description");
            var line = desc.AddTradeLineItem(text(row, "cbc:ID") ?? no.ToString(CultureInfo.InvariantCulture), text(row, "cac:Item/cbc:Name") ?? description ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount"),
                unitCode: quantity?.Attributes?["unitCode"]?.Value?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                description: description,
                billedQuantity: decimal.TryParse(quantity?.InnerText?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var billed) ? billed : 0m,
                lineTotalAmount: number(row, "cbc:LineExtensionAmount"),
                taxType: TaxTypes.VAT,
                categoryCode: vat == null ? TaxCategoryCodes.S : category(vat),
                taxPercent: vat == null ? 0m : number(vat, "cac:TaxCategory/cbc:Percent"),
                sellerAssignedID: text(row, "cac:Item/cac:SellersItemIdentification/cbc:ID") ?? string.Empty);
            var standard = row.SelectSingleNode("cac:Item/cac:StandardItemIdentification/cbc:ID", ns);
            if (!string.IsNullOrWhiteSpace(standard?.InnerText))
            {
                line.GlobalID = new GlobalID(standard.Attributes?["schemeID"]?.Value?.StringToNullableEnum<GlobalIDSchemeIdentifiers>(), standard.InnerText.Trim());
            }
            line.OriginTradeCountry = text(row, "cac:Item/cac:OriginCountry/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>();
            foreach (XmlNode node in row.SelectNodes("cac:AllowanceCharge", ns))
            {
                var amount = number(node, "cbc:Amount");
                if (amount == 0m)
                {
                    continue;
                }
                var reason = text(node, "cbc:AllowanceChargeReason");
                if (text(node, "cbc:ChargeIndicator") == "true")
                {
                    line.AddSpecifiedTradeCharge(currency, null, amount, null, reason);
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, null, amount, null, reason);
                }
            }
            foreach (var subtotal in subtotals.Where(s => s != vat))
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = TaxTypes.OTH,
                    SchemeName = text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:ID"),
                    CategoryCode = category(subtotal),
                    Percent = optional(subtotal, "cac:TaxCategory/cbc:Percent"),
                    TaxAmount = number(subtotal, "cbc:TaxAmount")
                });
            }
        }

        foreach (var subtotal in vatSubtotals)
        {
            desc.AddApplicableTradeTax(number(subtotal, "cbc:TaxableAmount"), number(subtotal, "cac:TaxCategory/cbc:Percent"), number(subtotal, "cbc:TaxAmount"), TaxTypes.VAT, category(subtotal));
        }

        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal|cac:RequestedMonetaryTotal", ns);
        desc.SetTotals(lineTotalAmount: number(totals, "cbc:LineExtensionAmount"),
            chargeTotalAmount: optional(totals, "cbc:ChargeTotalAmount"),
            allowanceTotalAmount: optional(totals, "cbc:AllowanceTotalAmount"),
            taxBasisAmount: number(totals, "cbc:TaxExclusiveAmount"),
            taxTotalAmount: number(root, "cac:TaxTotal/cbc:TaxAmount"),
            grandTotalAmount: number(totals, "cbc:TaxInclusiveAmount"),
            totalPrepaidAmount: optional(totals, "cbc:PrepaidAmount") ?? optional(root, "cac:PrepaidPayment/cbc:PaidAmount"),
            duePayableAmount: number(totals, "cbc:PayableAmount"));
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, Func<XmlNode, string, string> text)
    {
        if (node == null)
        {
            return null;
        }
        var party = new Party
        {
            Name = text(node, "cac:PartyLegalEntity/cbc:RegistrationName") ?? text(node, "cac:PartyName/cbc:Name"),
            Street = text(node, "cac:PostalAddress/cbc:StreetName"),
            Street2 = text(node, "cac:PostalAddress/cbc:AdditionalStreetName"),
            City = text(node, "cac:PostalAddress/cbc:CityName"),
            Postcode = text(node, "cac:PostalAddress/cbc:PostalZone"),
            Country = text(node, "cac:PostalAddress/cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
        };
        if (text(node, "cbc:EndpointID") is { } endpoint)
        {
            party.ID = new GlobalID(null, endpoint);
        }
        var companyID = text(node, "cac:PartyLegalEntity/cbc:CompanyID");
        var tradingName = text(node, "cac:PartyName/cbc:Name");
        if (companyID == InvoiceDescriptorCamInvoiceWriter.NoCompanyID)
        {
            companyID = null;
        }
        if ((companyID != null) || (tradingName != null))
        {
            party.SpecifiedLegalOrganization = new LegalOrganization { ID = companyID == null ? null : new GlobalID(null, companyID), TradingBusinessName = tradingName };
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, Func<XmlNode, string, string> text)
    {
        var name = text(node, "cac:Contact/cbc:Name");
        var phone = text(node, "cac:Contact/cbc:Telephone");
        var email = text(node, "cac:Contact/cbc:ElectronicMail");
        return (name == null) && (phone == null) && (email == null) ? null : new Contact { Name = name, PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorCamInvoiceReader
