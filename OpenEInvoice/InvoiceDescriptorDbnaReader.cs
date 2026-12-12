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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Core Invoice and the Credit Note of the DBNAlliance (UBL 2.3 with X12 code lists)
/// </summary>
internal class InvoiceDescriptorDbnaReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("##DBNAlliance-") && (data.Contains(":Invoice-2") || data.Contains(":CreditNote-2"));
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
        ns.AddNamespace("cac", InvoiceDescriptorDbnaWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorDbnaWriter.Cbc);
        var root = doc.DocumentElement;
        var credit = root.LocalName == "CreditNote";

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal? optional(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        decimal number(XmlNode node, string xpath) => optional(node, xpath) ?? 0m;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.USD;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), date(root, "cbc:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = credit ? InvoiceType.CreditNote : InvoiceType.Invoice;
        if (text(root, "cbc:Note") is { } note)
        {
            desc.AddNote(note);
        }
        if (text(root, "cbc:AccountingCost") is { } accountingCost)
        {
            desc.AddReceivableSpecifiedTradeAccountingAccount(accountingCost);
        }
        desc.ReferenceOrderNo = text(root, "cbc:BuyerReference");
        desc.BillingPeriodStart = date(root, "cac:InvoicePeriod/cbc:StartDate");
        desc.BillingPeriodEnd = date(root, "cac:InvoicePeriod/cbc:EndDate");
        if (text(root, "cac:OrderReference/cbc:ID") is { } order)
        {
            desc.OrderNo = order;
        }
        if (text(root, "cac:OrderReference/cbc:SalesOrderID") is { } salesOrder)
        {
            desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = salesOrder };
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            if (text(reference, "cbc:ID") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id);
            }
        }
        if (text(root, "cac:DespatchDocumentReference/cbc:ID") is { } despatch)
        {
            desc.SetDespatchAdviceReferencedDocument(despatch);
        }
        if (text(root, "cac:ContractDocumentReference/cbc:ID") is { } contract)
        {
            desc.SetContractReferencedDocument(contract, null);
        }

        (Party party, Contact contact) readParty(XmlNode node, Action<string> addEin)
        {
            if (node == null)
            {
                return (null, null);
            }
            var registrationName = text(node, "cac:PartyLegalEntity/cbc:RegistrationName");
            var partyName = text(node, "cac:PartyName/cbc:Name");
            var party = new Party
            {
                Name = registrationName ?? partyName,
                City = text(node, "cac:PostalAddress/cbc:CityName"),
                Postcode = text(node, "cac:PostalAddress/cbc:PostalZone"),
                CountrySubdivisionName = text(node, "cac:PostalAddress/cbc:CountrySubentityCode"),
                Street = text(node, "cac:PostalAddress/cac:AddressLine[1]/cbc:Line"),
                Street2 = text(node, "cac:PostalAddress/cac:AddressLine[2]/cbc:Line"),
                Country = text(node, "cac:PostalAddress/cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
            };
            if ((registrationName != null) && (partyName != null) && (partyName != registrationName))
            {
                party.SpecifiedLegalOrganization = new LegalOrganization { TradingBusinessName = partyName };
            }
            string ein = null;
            var idNode = node.SelectSingleNode("cac:PartyIdentification/cbc:ID", ns);
            var idScheme = (idNode as XmlElement)?.GetAttribute("schemeID");
            if (idNode != null)
            {
                if (idScheme == InvoiceDescriptorDbnaWriter.EinScheme)
                {
                    ein = idNode.InnerText.Trim();
                }
                else if (_Scheme(idScheme) is { } scheme)
                {
                    party.GlobalID = new GlobalID(scheme, idNode.InnerText.Trim());
                }
            }
            var companyNode = node.SelectSingleNode("cac:PartyLegalEntity/cbc:CompanyID", ns);
            if (companyNode != null)
            {
                var companyScheme = (companyNode as XmlElement)?.GetAttribute("schemeID");
                if (companyScheme == InvoiceDescriptorDbnaWriter.EinScheme)
                {
                    ein ??= companyNode.InnerText.Trim();
                }
                if ((companyScheme != InvoiceDescriptorDbnaWriter.EinScheme) || (companyNode.InnerText.Trim() != ein))
                {
                    party.SpecifiedLegalOrganization ??= new LegalOrganization();
                    party.SpecifiedLegalOrganization.ID = new GlobalID(_Scheme(companyScheme), companyNode.InnerText.Trim());
                }
            }
            if (ein != null)
            {
                addEin(ein);
            }
            var contactNode = node.SelectSingleNode("cac:Contact", ns);
            var contact = contactNode == null ? null : new Contact
            {
                Name = text(contactNode, "cbc:Name"),
                PhoneNo = text(contactNode, "cbc:Telephone"),
                EmailAddress = text(contactNode, "cbc:ElectronicMail")
            };
            return (party, contact);
        }

        (desc.Seller, desc.SellerContact) = readParty(root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns), ein => desc.AddSellerTaxRegistration(ein, TaxRegistrationSchemeID.FC));
        (desc.Buyer, desc.BuyerContact) = readParty(root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns), ein => desc.AddBuyerTaxRegistration(ein, TaxRegistrationSchemeID.FC));

        desc.ActualDeliveryDate = date(root, "cac:Delivery/cbc:ActualDeliveryDate");
        var location = root.SelectSingleNode("cac:Delivery/cac:DeliveryLocation/cac:Address", ns);
        var deliveryName = text(root, "cac:Delivery/cac:DeliveryParty/cac:PartyName/cbc:Name");
        if ((location != null) || (deliveryName != null))
        {
            desc.ShipTo = new Party
            {
                Name = deliveryName,
                City = text(location, "cbc:CityName"),
                Postcode = text(location, "cbc:PostalZone"),
                CountrySubdivisionName = text(location, "cbc:CountrySubentityCode"),
                Street = text(location, "cac:AddressLine[1]/cbc:Line"),
                Street2 = text(location, "cac:AddressLine[2]/cbc:Line"),
                Country = text(location, "cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
            };
        }

        var means = root.SelectSingleNode("cac:PaymentMeans", ns);
        if (means != null)
        {
            var code = int.TryParse(text(means, "cbc:PaymentMeansCode"), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && Enum.IsDefined(typeof(PaymentMeansTypeCodes), value)
                ? (PaymentMeansTypeCodes)value : (PaymentMeansTypeCodes?)null;
            if (code.HasValue)
            {
                desc.SetPaymentMeans(code.Value);
            }
            desc.PaymentReference = text(means, "cbc:PaymentID") ?? string.Empty;
            if (text(means, "cac:PayeeFinancialAccount/cbc:ID") is { } account)
            {
                desc.AddCreditorFinancialAccount(null, null, account, text(means, "cac:PayeeFinancialAccount/cac:FinancialInstitutionBranch/cbc:ID"), null, text(means, "cac:PayeeFinancialAccount/cbc:Name"));
            }
        }
        var dueDate = date(root, "cbc:DueDate");
        foreach (XmlNode terms in root.SelectNodes("cac:PaymentTerms", ns))
        {
            desc.AddTradePaymentTerms(text(terms, "cbc:Note") ?? string.Empty, dueDate);
            dueDate = null;
        }
        if (dueDate.HasValue)
        {
            desc.AddTradePaymentTerms(string.Empty, dueDate);
        }

        foreach (XmlNode charge in root.SelectNodes("cac:AllowanceCharge", ns))
        {
            var isCharge = text(charge, "cbc:ChargeIndicator") is "true" or "1";
            var amount = number(charge, "cbc:Amount");
            var basis = optional(charge, "cbc:BaseAmount");
            var percent = optional(charge, "cbc:MultiplierFactorNumeric");
            var reason = text(charge, "cbc:AllowanceChargeReason") ?? text(charge, "cbc:AllowanceChargeReasonCode");
            if (isCharge)
            {
                desc.AddTradeCharge(basis, currency, amount, percent, reason, TaxTypes.SIT, TaxCategoryCodes.O, 0m);
            }
            else
            {
                desc.AddTradeAllowance(basis, currency, amount, percent, reason, TaxTypes.SIT, TaxCategoryCodes.O, 0m);
            }
        }

        foreach (XmlNode row in root.SelectNodes(credit ? "cac:CreditNoteLine" : "cac:InvoiceLine", ns))
        {
            var quantityNode = row.SelectSingleNode(credit ? "cbc:CreditedQuantity" : "cbc:InvoicedQuantity", ns) as XmlElement;
            var unit = InvoiceDescriptorDbnaWriter.Units.Where(u => u.Code == quantityNode?.GetAttribute("unitCode")).Select(u => (QuantityCodes?)u.Unit).FirstOrDefault();
            var taxes = row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns).Cast<XmlNode>().ToList();
            var first = taxes.FirstOrDefault();
            var firstType = InvoiceDescriptorDbnaWriter.TaxCodes.Where(t => t.Code == text(first, "cac:TaxCategory/cbc:ID")).Select(t => (TaxTypes?)t.Type).FirstOrDefault();
            var primary = (firstType != null) && (optional(first, "cac:TaxCategory/cbc:Percent") is > 0m);
            var line = desc.AddTradeLineItem(text(row, "cbc:ID") ?? string.Empty, text(row, "cac:Item/cbc:Name") ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount"),
                description: text(row, "cac:Item/cbc:Description"),
                unitCode: unit ?? QuantityCodes.H87,
                billedQuantity: decimal.TryParse(quantityNode?.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out var quantity) ? quantity : 0m,
                lineTotalAmount: number(row, "cbc:LineExtensionAmount"),
                taxType: primary ? firstType.Value : TaxTypes.SIT,
                categoryCode: primary ? TaxCategoryCodes.S : TaxCategoryCodes.O,
                taxPercent: primary ? optional(first, "cac:TaxCategory/cbc:Percent").Value : 0m,
                buyerAssignedID: text(row, "cac:Item/cac:BuyersItemIdentification/cbc:ID"),
                sellerAssignedID: text(row, "cac:Item/cac:SellersItemIdentification/cbc:ID") ?? string.Empty);
            if (text(row, "cbc:Note") is { } lineNote)
            {
                line.AssociatedDocument.Notes.Add(new Note(lineNote, null, null));
            }
            if (text(row, "cbc:AccountingCost") is { } lineAccount)
            {
                line.ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount { TradeAccountID = lineAccount });
            }
            if (text(row, "cac:OrderLineReference/cbc:LineID") is { } orderLine)
            {
                line.SetOrderReferencedDocument(null, null, orderLine);
            }
            if (text(row, "cac:Item/cac:StandardItemIdentification/cbc:ID") is { } gtin)
            {
                line.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin);
            }
            foreach (XmlNode charge in row.SelectNodes("cac:AllowanceCharge", ns))
            {
                var amount = number(charge, "cbc:Amount");
                var reason = text(charge, "cbc:AllowanceChargeReason") ?? text(charge, "cbc:AllowanceChargeReasonCode");
                if (text(charge, "cbc:ChargeIndicator") is "true" or "1")
                {
                    line.AddSpecifiedTradeCharge(currency, optional(charge, "cbc:BaseAmount"), amount, reason);
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, optional(charge, "cbc:BaseAmount"), amount, reason);
                }
            }
            foreach (var tax in taxes.Skip(primary ? 1 : 0))
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = null,
                    SchemeName = text(tax, "cac:TaxCategory/cbc:ID"),
                    Percent = optional(tax, "cac:TaxCategory/cbc:Percent"),
                    TaxAmount = number(tax, "cbc:TaxAmount")
                });
            }
        }

        foreach (XmlNode subtotal in root.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns))
        {
            var code = text(subtotal, "cac:TaxCategory/cbc:ID");
            var type = InvoiceDescriptorDbnaWriter.TaxCodes.Where(t => t.Code == code).Select(t => (TaxTypes?)t.Type).FirstOrDefault() ?? TaxTypes.OTH;
            desc.AddApplicableTradeTax(number(subtotal, "cbc:TaxableAmount"), optional(subtotal, "cac:TaxCategory/cbc:Percent") ?? 0m, number(subtotal, "cbc:TaxAmount"), type, TaxCategoryCodes.S);
        }

        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal", ns);
        desc.SetTotals(lineTotalAmount: number(totals, "cbc:LineExtensionAmount"),
            chargeTotalAmount: optional(totals, "cbc:ChargeTotalAmount"),
            allowanceTotalAmount: optional(totals, "cbc:AllowanceTotalAmount"),
            taxBasisAmount: optional(totals, "cbc:TaxExclusiveAmount"),
            taxTotalAmount: optional(root, "cac:TaxTotal/cbc:TaxAmount") ?? 0m,
            grandTotalAmount: optional(totals, "cbc:TaxInclusiveAmount"),
            totalPrepaidAmount: optional(totals, "cbc:PrepaidAmount"),
            duePayableAmount: optional(totals, "cbc:PayableAmount"));
        return desc;
    } // !Load()


    private static GlobalIDSchemeIdentifiers? _Scheme(string scheme) => scheme switch
    {
        "DUNS" => GlobalIDSchemeIdentifiers.DUNS,
        "GLN" => GlobalIDSchemeIdentifiers.GLN,
        "LEI" => GlobalIDSchemeIdentifiers.Lei,
        _ => null
    };
} // !InvoiceDescriptorDbnaReader
