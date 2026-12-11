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
/// Reads the Czech e-invoice ISDOC 6.0.x (the XML document; for an ISDOCX package, read the .isdoc file it contains)
/// </summary>
internal class InvoiceDescriptorIsdocReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("\"" + InvoiceDescriptorIsdocWriter.Namespace + "\"") && data.Contains("Invoice");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        doc.Load(stream);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("i", InvoiceDescriptorIsdocWriter.Namespace);
        var root = doc.DocumentElement;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        // amounts of an invoice in a foreign currency are read in that currency
        var foreign = text(root, "i:ForeignCurrencyCode")?.StringToNullableEnum<CurrencyCodes>();
        var local = (text(root, "i:LocalCurrencyCode") ?? "CZK").StringToEnum<CurrencyCodes>();
        var currency = foreign ?? local;
        var suffix = foreign.HasValue ? "Curr" : string.Empty;
        decimal amount(XmlNode node, string name) => number(node, "i:" + name + suffix) ?? number(node, "i:" + name) ?? 0m;
        var rate = foreign.HasValue ? (number(root, "i:CurrRate") ?? 1m) / (number(root, "i:RefCurrRate") ?? 1m) : 1m;

        var desc = InvoiceDescriptor.CreateInvoice(text(root, "i:ID"), date(root, "i:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = text(root, "i:DocumentType") switch
        {
            "2" or "6" => InvoiceType.CreditNote,
            "3" => InvoiceType.DebitNote,
            "4" or "5" => InvoiceType.PrepaymentInvoice,
            _ => InvoiceType.Invoice
        };
        if (foreign.HasValue)
        {
            desc.TaxCurrency = local;
            desc.TaxExchangeRate = rate;
        }
        var taxPoint = date(root, "i:TaxPointDate");
        if (taxPoint.HasValue && (taxPoint != desc.InvoiceDate))
        {
            desc.ActualDeliveryDate = taxPoint;
        }
        var note = text(root, "i:Note");
        if (note != null)
        {
            desc.AddNote(note);
        }

        // parties
        var seller = root.SelectSingleNode("i:AccountingSupplierParty/i:Party", ns);
        desc.Seller = _ReadParty(seller, text);
        desc.SellerContact = _ReadContact(seller, ns, text);
        _ReadTaxIDs(seller, ns, text, desc.AddSellerTaxRegistration);
        var buyer = root.SelectSingleNode("i:AccountingCustomerParty/i:Party", ns);
        if (buyer != null)
        {
            desc.Buyer = _ReadParty(buyer, text);
            desc.BuyerContact = _ReadContact(buyer, ns, text);
            _ReadTaxIDs(buyer, ns, text, desc.AddBuyerTaxRegistration);
        }

        // references
        var order = root.SelectSingleNode("i:OrderReferences/i:OrderReference", ns);
        if (order != null)
        {
            var external = text(order, "i:ExternalOrderID");
            var sales = text(order, "i:SalesOrderID");
            desc.SetBuyerOrderReferenceDocument(external ?? sales, date(order, "i:ExternalOrderIssueDate"));
            if ((external != null) && (sales != external))
            {
                desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = sales, IssueDateTime = date(order, "i:IssueDate") };
            }
        }
        var deliveryNote = root.SelectSingleNode("i:DeliveryNoteReferences/i:DeliveryNoteReference", ns);
        if (deliveryNote != null)
        {
            desc.SetDeliveryNoteReferenceDocument(text(deliveryNote, "i:ID"), date(deliveryNote, "i:IssueDate"));
        }
        foreach (XmlNode original in root.SelectNodes("i:OriginalDocumentReferences/i:OriginalDocumentReference", ns))
        {
            desc.AddInvoiceReferencedDocument(text(original, "i:ID"), date(original, "i:IssueDate"));
        }
        var contract = root.SelectSingleNode("i:ContractReferences/i:ContractReference", ns);
        if (contract != null)
        {
            desc.SetContractReferencedDocument(text(contract, "i:ID"), date(contract, "i:IssueDate"));
        }

        // VAT breakdown
        var buyerCountry = desc.Buyer?.Country;
        foreach (XmlNode subtotal in root.SelectNodes("i:TaxTotal/i:TaxSubTotal", ns))
        {
            var percent = number(subtotal, "i:TaxCategory/i:Percent") ?? 0m;
            var reverseCharge = text(subtotal, "i:TaxCategory/i:LocalReverseChargeFlag") == "true";
            var lineAtRate = root.SelectNodes("i:InvoiceLines/i:InvoiceLine", ns).Cast<XmlNode>().FirstOrDefault(l => (number(l, "i:ClassifiedTaxCategory/i:Percent") ?? 0m) == percent);
            var category = Category(percent, reverseCharge, text(lineAtRate, "i:ClassifiedTaxCategory/i:VATApplicable") != "false", text(lineAtRate, "i:VATNote"), buyerCountry);
            desc.AddApplicableTradeTax(amount(subtotal, "TaxableAmount"), percent, amount(subtotal, "TaxAmount"), TaxTypes.VAT, category,
                exemptionReason: category == TaxCategoryCodes.S ? null : text(lineAtRate, "i:VATNote"));
        }

        // lines; the lines written for document level allowances and charges are read back as such
        decimal lineTotal = 0m;
        decimal allowanceTotal = 0m;
        decimal chargeTotal = 0m;
        foreach (XmlNode row in root.SelectNodes("i:InvoiceLines/i:InvoiceLine", ns))
        {
            var percent = number(row, "i:ClassifiedTaxCategory/i:Percent") ?? 0m;
            var tax = desc.Taxes.FirstOrDefault(t => t.Percent == percent);
            var category = tax?.CategoryCode ?? Category(percent, false, text(row, "i:ClassifiedTaxCategory/i:VATApplicable") != "false", text(row, "i:VATNote"), buyerCountry);
            var net = amount(row, "LineExtensionAmount");
            var name = text(row, "i:Item/i:Description") ?? string.Empty;
            var rowNote = text(row, "i:Note");

            if (rowNote is InvoiceDescriptorIsdocWriter.AllowanceNote or InvoiceDescriptorIsdocWriter.ChargeNote)
            {
                if (rowNote == InvoiceDescriptorIsdocWriter.AllowanceNote)
                {
                    desc.AddTradeAllowance(null, currency, -net, name, TaxTypes.VAT, category, percent);
                    allowanceTotal += -net;
                }
                else
                {
                    desc.AddTradeCharge(null, currency, net, name, TaxTypes.VAT, category, percent);
                    chargeTotal += net;
                }
                continue;
            }

            var quantity = number(row, "i:InvoicedQuantity") ?? 1m;
            // the unit price is given in the local currency only
            var unitPrice = foreign.HasValue
                ? (quantity != 0m ? Math.Round(net / quantity, 8) : Math.Round((number(row, "i:UnitPrice") ?? 0m) / rate, 8))
                : number(row, "i:UnitPrice") ?? 0m;
            var gtin = text(row, "i:Item/i:CatalogueItemIdentification/i:ID");
            var line = desc.AddTradeLineItem(name,
                netUnitPrice: unitPrice,
                unitCode: row.SelectSingleNode("i:InvoicedQuantity/@unitCode", ns)?.Value?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                description: rowNote,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent,
                id: gtin == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
                sellerAssignedID: text(row, "i:Item/i:SellersItemIdentification/i:ID") ?? string.Empty,
                buyerAssignedID: text(row, "i:Item/i:BuyersItemIdentification/i:ID") ?? string.Empty);
            line.AssociatedDocument.LineID = text(row, "i:ID");
            if (category != TaxCategoryCodes.S)
            {
                line.TaxExemptionReason = text(row, "i:VATNote");
            }
            lineTotal += net;
        }

        // payment
        foreach (XmlNode payment in root.SelectNodes("i:PaymentMeans/i:Payment", ns))
        {
            if (desc.PaymentMeans == null)
            {
                desc.SetPaymentMeans(PaymentMeans(text(payment, "i:PaymentMeansCode")));
            }
            var details = payment.SelectSingleNode("i:Details", ns);
            var due = date(details, "i:PaymentDueDate");
            if (due.HasValue)
            {
                desc.AddTradePaymentTerms(string.Empty, due);
            }
            var iban = text(details, "i:IBAN");
            var accountID = text(details, "i:ID");
            if (((iban != null) || (accountID != null)) && !desc.CreditorBankAccounts.Exists(a => (a.IBAN == iban) && (a.ID == accountID)))
            {
                desc.AddCreditorFinancialAccount(iban, text(details, "i:BIC"), id: accountID, bankleitzahl: text(details, "i:BankCode"), bankName: text(details, "i:Name"));
            }
            var symbol = text(details, "i:VariableSymbol");
            if (symbol != null)
            {
                desc.PaymentReference = symbol;
            }
        }

        var totals = root.SelectSingleNode("i:LegalMonetaryTotal", ns);
        var prepaid = amount(totals, "PaidDepositsAmount");
        var rounding = amount(totals, "PayableRoundingAmount");
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: chargeTotal != 0m ? chargeTotal : null,
            allowanceTotalAmount: allowanceTotal != 0m ? allowanceTotal : null,
            taxBasisAmount: amount(totals, "TaxExclusiveAmount"),
            taxTotalAmount: amount(root.SelectSingleNode("i:TaxTotal", ns), "TaxAmount"),
            grandTotalAmount: amount(totals, "TaxInclusiveAmount"),
            totalPrepaidAmount: prepaid != 0m ? prepaid : null,
            roundingAmount: rounding != 0m ? rounding : null,
            duePayableAmount: amount(totals, "PayableAmount"));
        return desc;
    } // !Load()


    /// <summary>
    /// EN 16931 VAT category of an ISDOC tax rate
    /// </summary>
    internal static TaxCategoryCodes Category(decimal percent, bool reverseCharge, bool vatApplicable, string vatNote, CountryCodes? buyerCountry)
    {
        if (reverseCharge)
        {
            return TaxCategoryCodes.AE;
        }
        if (percent != 0m)
        {
            return TaxCategoryCodes.S;
        }
        if (!vatApplicable)
        {
            return TaxCategoryCodes.O;
        }
        if (string.IsNullOrEmpty(vatNote))
        {
            return TaxCategoryCodes.Z;
        }
        // exempt supplies: to other EU countries intra-community, outside the EU export
        if (!buyerCountry.HasValue || (buyerCountry == CountryCodes.CZ))
        {
            return TaxCategoryCodes.E;
        }
        return InvoiceDescriptorFacturaeWriter.Residence(buyerCountry) == "U" ? TaxCategoryCodes.K : TaxCategoryCodes.G;
    } // !Category()


    /// <summary>
    /// UNTDID 4461 payment means of an ISDOC payment means
    /// </summary>
    internal static PaymentMeansTypeCodes PaymentMeans(string code) => code switch
    {
        "10" => PaymentMeansTypeCodes.InCash,
        "20" => PaymentMeansTypeCodes.Cheque,
        "31" => PaymentMeansTypeCodes.DebitTransferNonSEPA,
        "48" => PaymentMeansTypeCodes.BankCard,
        "49" => PaymentMeansTypeCodes.DirectDebit,
        "97" => PaymentMeansTypeCodes.ClearingBetweenPartners,
        _ => PaymentMeansTypeCodes.PaymentToBankAccount
    };


    private static Party _ReadParty(XmlNode node, Func<XmlNode, string, string> text)
    {
        var street = text(node, "i:PostalAddress/i:StreetName");
        var building = text(node, "i:PostalAddress/i:BuildingNumber");
        var party = new Party
        {
            Name = text(node, "i:PartyName/i:Name"),
            Street = building == null ? street : $"{street} {building}".Trim(),
            City = text(node, "i:PostalAddress/i:CityName"),
            Postcode = text(node, "i:PostalAddress/i:PostalZone"),
            Country = text(node, "i:PostalAddress/i:Country/i:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
        };
        var userID = text(node, "i:PartyIdentification/i:UserID");
        if (userID != null)
        {
            party.ID = new GlobalID(null, userID);
        }
        var catalogID = text(node, "i:PartyIdentification/i:CatalogFirmIdentification");
        if (catalogID != null)
        {
            party.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, catalogID);
        }
        var companyID = text(node, "i:PartyIdentification/i:ID");
        if (companyID != null)
        {
            party.SpecifiedLegalOrganization = new LegalOrganization(null, companyID);
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text)
    {
        if (node.SelectSingleNode("i:Contact", ns) == null)
        {
            return null;
        }
        return new Contact
        {
            Name = text(node, "i:Contact/i:Name"),
            PhoneNo = text(node, "i:Contact/i:Telephone"),
            EmailAddress = text(node, "i:Contact/i:ElectronicMail")
        };
    } // !_ReadContact()


    private static void _ReadTaxIDs(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text, Action<string, TaxRegistrationSchemeID> add)
    {
        foreach (XmlNode scheme in node.SelectNodes("i:PartyTaxScheme", ns))
        {
            var id = text(scheme, "i:CompanyID");
            if (id != null)
            {
                add(id, text(scheme, "i:TaxScheme") == "VAT" ? TaxRegistrationSchemeID.VA : TaxRegistrationSchemeID.FC);
            }
        }
    } // !_ReadTaxIDs()
} // !InvoiceDescriptorIsdocReader
