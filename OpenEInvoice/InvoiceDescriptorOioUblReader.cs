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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Danish e-invoice OIOUBL 2.0 and 2.1 (invoices and credit notes)
/// </summary>
internal class InvoiceDescriptorOioUblReader : IInvoiceDescriptorReader
{
#pragma warning disable S5332 // namespace identifiers, not URLs
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
#pragma warning restore S5332


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("OIOUBL-2") && data.Contains("CustomizationID") && (data.Contains(":Invoice-2") || data.Contains(":CreditNote-2"));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var root = doc.DocumentElement;
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        var isCreditNote = root.LocalName == "CreditNote";

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;
        string attribute(XmlNode node, string xpath, string name) => (node?.SelectSingleNode(xpath, ns) as XmlElement)?.GetAttribute(name);

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.DKK;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), date(root, "cbc:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = isCreditNote ? InvoiceType.CreditNote
            : (text(root, "cbc:InvoiceTypeCode")?.StringToNullableEnum<InvoiceType>() is { } type && (type != InvoiceType.Unknown) ? type : InvoiceType.Invoice);
        var note = text(root, "cbc:Note");
        if (note != null)
        {
            desc.AddNote(note);
        }
        desc.BillingPeriodStart = date(root, "cac:InvoicePeriod/cbc:StartDate");
        desc.BillingPeriodEnd = date(root, "cac:InvoicePeriod/cbc:EndDate");
        var order = root.SelectSingleNode("cac:OrderReference", ns);
        if (text(order, "cbc:ID") != null)
        {
            desc.SetBuyerOrderReferenceDocument(text(order, "cbc:ID"), date(order, "cbc:IssueDate"));
        }
        if (text(order, "cbc:SalesOrderID") != null)
        {
            desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = text(order, "cbc:SalesOrderID") };
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "cbc:ID"), date(reference, "cbc:IssueDate"));
        }
        if (text(root, "cac:ContractDocumentReference/cbc:ID") != null)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = text(root, "cac:ContractDocumentReference/cbc:ID") };
        }

        // parties
        var seller = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = _ReadParty(seller, ns, text);
        desc.SellerElectronicAddress = _ReadEndpoint(seller, text, attribute);
        desc.SellerContact = _ReadContact(seller, text);
        _ReadTaxID(seller, text, desc.AddSellerTaxRegistration);

        var buyer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = _ReadParty(buyer, ns, text);
        desc.BuyerElectronicAddress = _ReadEndpoint(buyer, text, attribute);
        desc.BuyerContact = _ReadContact(buyer, text);
        _ReadTaxID(buyer, text, desc.AddBuyerTaxRegistration);
        var contactID = text(buyer, "cac:Contact/cbc:ID");
        if ((contactID != null) && (contactID != desc.BuyerContact?.Name))
        {
            desc.ReferenceOrderNo = contactID;
        }

        desc.ActualDeliveryDate = date(root, "cac:Delivery/cbc:ActualDeliveryDate");

        // lines
        decimal lineTotal = 0m;
        var rowNumber = 0;
        foreach (XmlNode row in root.SelectNodes("cac:InvoiceLine | cac:CreditNoteLine", ns))
        {
            rowNumber++;
            var quantityNode = row.SelectSingleNode("cbc:InvoicedQuantity | cbc:CreditedQuantity", ns) as XmlElement;
            var quantity = number(quantityNode, ".") ?? 1m;
            var net = number(row, "cbc:LineExtensionAmount") ?? 0m;
            var baseQuantity = number(row, "cac:Price/cbc:BaseQuantity");
            var categoryNode = row.SelectSingleNode("cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory", ns);
            var reason = text(categoryNode, "cbc:TaxExemptionReason");
            var standardID = text(row, "cac:Item/cac:StandardItemIdentification/cbc:ID");
            var sellerIDNode = row.SelectSingleNode("cac:Item/cac:SellersItemIdentification/cbc:ID", ns) as XmlElement;
            var gtin = standardID ?? ((sellerIDNode?.GetAttribute("schemeID") == "GTIN") ? sellerIDNode.InnerText.Trim() : null);
            var sellerID = (sellerIDNode != null) && (sellerIDNode.GetAttribute("schemeID") != "GTIN") ? sellerIDNode.InnerText.Trim() : null;
            var name = text(row, "cac:Item/cbc:Name") ?? text(row, "cac:Item/cbc:Description") ?? string.Empty;
            var description = text(row, "cac:Item/cbc:Description");
            var line = desc.AddTradeLineItem(text(row, "cbc:ID") ?? rowNumber.ToString(CultureInfo.InvariantCulture), name,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount") ?? (quantity != 0m ? Math.Round(net / quantity, 4) : 0m),
                unitCode: quantityNode?.GetAttribute("unitCode")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                description: description != name ? description : null,
                unitQuantity: (baseQuantity is { } b) && (b != 1m) ? b : null,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: _Category(text(categoryNode, "cbc:ID"), reason),
                taxPercent: number(categoryNode, "cbc:Percent") ?? 0m,
                id: gtin == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
                sellerAssignedID: sellerID ?? string.Empty,
                buyerAssignedID: text(row, "cac:Item/cac:BuyersItemIdentification/cbc:ID") ?? string.Empty,
                buyerOrderLineID: text(row, "cac:OrderLineReference/cbc:LineID") ?? string.Empty,
                buyerOrderID: text(row, "cac:OrderLineReference/cbc:LineID") != null ? desc.OrderNo ?? string.Empty : string.Empty,
                billingPeriodStart: date(row, "cac:InvoicePeriod/cbc:StartDate"),
                billingPeriodEnd: date(row, "cac:InvoicePeriod/cbc:EndDate"));
            line.TaxExemptionReason = reason;
            var lineNote = text(row, "cbc:Note");
            if (lineNote != null)
            {
                line.AssociatedDocument.Notes.Add(new Note(lineNote, null, null));
            }
            lineTotal += net;
        }

        // document level allowances and charges
        decimal allowanceTotal = 0m;
        decimal chargeTotal = 0m;
        foreach (XmlNode item in root.SelectNodes("cac:AllowanceCharge", ns))
        {
            var amount = number(item, "cbc:Amount") ?? 0m;
            var category = _Category(text(item, "cac:TaxCategory/cbc:ID"), text(item, "cac:TaxCategory/cbc:TaxExemptionReason"));
            var percent = number(item, "cac:TaxCategory/cbc:Percent") ?? 0m;
            var factor = number(item, "cbc:MultiplierFactorNumeric");
            if (text(item, "cbc:ChargeIndicator") == "true")
            {
                desc.AddTradeCharge(number(item, "cbc:BaseAmount"), currency, amount, factor * 100m, text(item, "cbc:AllowanceChargeReason"), TaxTypes.VAT, category, percent);
                chargeTotal += amount;
            }
            else
            {
                desc.AddTradeAllowance(number(item, "cbc:BaseAmount"), currency, amount, factor * 100m, text(item, "cbc:AllowanceChargeReason"), TaxTypes.VAT, category, percent);
                allowanceTotal += amount;
            }
        }

        // VAT breakdown
        decimal basisTotal = 0m;
        decimal taxTotal = 0m;
        foreach (XmlNode subtotal in root.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", ns))
        {
            var basis = number(subtotal, "cbc:TaxableAmount") ?? 0m;
            var amount = number(subtotal, "cbc:TaxAmount") ?? 0m;
            var reason = text(subtotal, "cac:TaxCategory/cbc:TaxExemptionReason");
            desc.AddApplicableTradeTax(basis, number(subtotal, "cac:TaxCategory/cbc:Percent") ?? 0m, amount, TaxTypes.VAT, _Category(text(subtotal, "cac:TaxCategory/cbc:ID"), reason), exemptionReason: reason);
            basisTotal += basis;
            taxTotal += amount;
        }
        var exchange = root.SelectSingleNode("cac:TaxExchangeRate", ns);
        if (exchange != null)
        {
            desc.TaxCurrency = text(exchange, "cbc:TargetCurrencyCode")?.StringToNullableEnum<CurrencyCodes>();
            desc.TaxExchangeRate = number(exchange, "cbc:CalculationRate");
        }

        // payment
        var means = root.SelectSingleNode("cac:PaymentMeans", ns);
        if (means != null)
        {
            var account = means.SelectSingleNode("cac:PayeeFinancialAccount", ns);
            switch (text(means, "cbc:PaymentMeansCode"))
            {
                case "31":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
                    desc.AddCreditorFinancialAccount(text(account, "cbc:ID"), text(account, "cac:FinancialInstitutionBranch/cac:FinancialInstitution/cbc:ID"),
                        bankName: text(account, "cac:FinancialInstitutionBranch/cac:FinancialInstitution/cbc:Name"), name: text(account, "cbc:Name"));
                    break;
                case "42":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.PaymentToBankAccount);
                    desc.AddCreditorFinancialAccount(null, null, id: text(account, "cbc:ID"), bankleitzahl: text(account, "cac:FinancialInstitutionBranch/cbc:ID"),
                        bankName: text(account, "cac:FinancialInstitutionBranch/cbc:Name"), name: text(account, "cbc:Name"));
                    break;
                case "49":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.DirectDebit, string.Empty, null, text(means, "cbc:InstructionID"));
                    break;
                case "93":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.ReferenceGiro);
                    var instruction = text(means, "cbc:InstructionID") ?? string.Empty;
                    desc.PaymentReference = $"+{text(means, "cbc:PaymentID")}<{instruction}+{text(means, "cac:CreditAccount/cbc:AccountID")}<";
                    break;
                default:
                    var code = text(means, "cbc:PaymentMeansCode");
                    desc.SetPaymentMeans(code?.StringToNullableEnum<PaymentMeansTypeCodes>() ?? PaymentMeansTypeCodes.InstrumentNotDefined);
                    break;
            }
            if (string.IsNullOrEmpty(desc.PaymentReference) && (text(account, "cbc:PaymentNote") is { } paymentNote) && (paymentNote != desc.InvoiceNo))
            {
                desc.PaymentReference = paymentNote;
            }
            var dueDate = date(means, "cbc:PaymentDueDate");
            if (dueDate.HasValue)
            {
                desc.AddTradePaymentTerms(string.Empty, dueDate);
            }
        }
        var terms = root.SelectSingleNode("cac:PaymentTerms", ns);
        if (terms != null)
        {
            var termsNote = text(terms, "cbc:Note");
            if (termsNote != null)
            {
                var first = desc.GetTradePaymentTerms().FirstOrDefault();
                if (first != null)
                {
                    first.Description = termsNote;
                }
                else
                {
                    desc.AddTradePaymentTerms(termsNote);
                }
            }
            if (number(terms, "cbc:SettlementDiscountPercent") is { } discount)
            {
                desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, null, discount, null, null, date(terms, "cac:SettlementPeriod/cbc:EndDate"));
            }
        }

        // totals: OIOUBL uses TaxExclusiveAmount for the VAT total and includes the rounding in TaxInclusiveAmount
        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal", ns);
        var rounding = number(totals, "cbc:PayableRoundingAmount");
        var prepaid = number(totals, "cbc:PrepaidAmount");
        var taxAmount = number(root, "cac:TaxTotal/cbc:TaxAmount") ?? taxTotal;
        var lines = number(totals, "cbc:LineExtensionAmount") ?? lineTotal;
        var allowances = number(totals, "cbc:AllowanceTotalAmount") ?? allowanceTotal;
        var charges = number(totals, "cbc:ChargeTotalAmount") ?? chargeTotal;
        var grandTotal = (number(totals, "cbc:TaxInclusiveAmount") is { } inclusive) ? inclusive - (rounding ?? 0m) : lines - allowances + charges + taxAmount;
        desc.SetTotals(lineTotalAmount: lines,
            chargeTotalAmount: charges != 0m ? charges : null,
            allowanceTotalAmount: allowances != 0m ? allowances : null,
            taxBasisAmount: lines - allowances + charges,
            taxTotalAmount: taxAmount,
            grandTotalAmount: grandTotal,
            totalPrepaidAmount: (prepaid ?? 0m) != 0m ? prepaid : null,
            roundingAmount: (rounding ?? 0m) != 0m ? rounding : null,
            duePayableAmount: number(totals, "cbc:PayableAmount") ?? (grandTotal + (rounding ?? 0m) - (prepaid ?? 0m)));
        return desc;
    } // !Load()


    /// <summary>
    /// UNCL 5305 category of an OIOUBL VAT category; zero rated with exemption reason is read as exempt
    /// </summary>
    private static TaxCategoryCodes _Category(string category, string exemptionReason) => category switch
    {
        "StandardRated" => TaxCategoryCodes.S,
        "ReverseCharge" => TaxCategoryCodes.AE,
        "ZeroRated" => string.IsNullOrEmpty(exemptionReason) ? TaxCategoryCodes.Z : TaxCategoryCodes.E,
        _ => category?.StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S
    };


    private static ElectronicAddress _ReadEndpoint(XmlNode party, Func<XmlNode, string, string> text, Func<XmlNode, string, string, string> attribute)
    {
        var value = text(party, "cbc:EndpointID");
        var scheme = attribute(party, "cbc:EndpointID", "schemeID");
        var eas = InvoiceDescriptorOioUblWriter.Schemes.FirstOrDefault(s => s.Value == scheme).Key;
        if ((value == null) || (eas == null) || !(eas.StringToNullableEnum<ElectronicAddressSchemeIdentifiers>() is { } easScheme))
        {
            return null;
        }
        return new ElectronicAddress { Address = _StripDanishPrefix(scheme, value), ElectronicAddressSchemeID = easScheme };
    } // !_ReadEndpoint()


    /// <summary>
    /// CVR and SE numbers are written with country prefix in OIOUBL (DK12345678); the model keeps the eight digits
    /// </summary>
    private static string _StripDanishPrefix(string scheme, string value) => ((scheme == "DK:CVR") || (scheme == "DK:SE")) && (value.Length == 10) && value.StartsWith("DK", StringComparison.Ordinal) ? value.Substring(2) : value;


    private static void _ReadTaxID(XmlNode party, Func<XmlNode, string, string> text, Action<string, TaxRegistrationSchemeID> add)
    {
        var vatID = text(party, "cac:PartyTaxScheme/cbc:CompanyID");
        if (vatID != null)
        {
            add(vatID, TaxRegistrationSchemeID.VA);
        }
    } // !_ReadTaxID()


    private static Party _ReadParty(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text)
    {
        if (node == null)
        {
            return new Party();
        }
        var address = node.SelectSingleNode("cac:PostalAddress", ns);
        var street = text(address, "cbc:StreetName");
        var number = text(address, "cbc:BuildingNumber");
        var party = new Party
        {
            Name = text(node, "cac:PartyName/cbc:Name") ?? text(node, "cac:PartyLegalEntity/cbc:RegistrationName"),
            Street = number == null ? street : $"{street} {number}",
            City = text(address, "cbc:CityName"),
            Postcode = text(address, "cbc:PostalZone"),
            CountrySubdivisionName = text(address, "cbc:CountrySubentity"),
            Country = text(address, "cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
        };
        var legalNode = node.SelectSingleNode("cac:PartyLegalEntity/cbc:CompanyID", ns) as XmlElement;
        if (legalNode != null)
        {
            var scheme = legalNode.GetAttribute("schemeID");
            party.SpecifiedLegalOrganization = new LegalOrganization(scheme == "DK:CVR" ? GlobalIDSchemeIdentifiers.Digstorg : null, _StripDanishPrefix(scheme, legalNode.InnerText.Trim()));
        }
        var identification = node.SelectSingleNode("cac:PartyIdentification/cbc:ID", ns) as XmlElement;
        if (identification?.GetAttribute("schemeID") == "GLN")
        {
            party.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, identification.InnerText.Trim());
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode party, Func<XmlNode, string, string> text)
    {
        var name = text(party, "cac:Contact/cbc:Name");
        var phone = text(party, "cac:Contact/cbc:Telephone");
        var email = text(party, "cac:Contact/cbc:ElectronicMail");
        if ((name == null) && (phone == null) && (email == null))
        {
            return null;
        }
        return new Contact { Name = name, PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorOioUblReader
