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
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Czech e-invoice ISDOC 6.0.2 (Information System DOCument).
/// </summary>
internal class InvoiceDescriptorIsdocWriter : IInvoiceDescriptorWriter
{
    internal const string Namespace = "http://isdoc.cz/namespace/2013";
    internal const string Version = "6.0.2";

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;

    /// <summary>
    /// Exchange rate to the local currency; 1 if the invoice is in the local currency
    /// </summary>
    private decimal _Rate;
    private bool _IsForeign;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Isdoc)
        {
            throw new UnsupportedException($"The ISDOC writer only writes format {ZUGFeRDFormats.Isdoc}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;
        // an invoice in a foreign currency gives its amounts in the local (tax) currency too
        _IsForeign = descriptor.TaxCurrency.HasValue && (descriptor.TaxCurrency != descriptor.Currency) && (descriptor.TaxExchangeRate ?? 0m) > 0m;
        _Rate = _IsForeign ? descriptor.TaxExchangeRate.Value : 1m;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            if ((options?.IncludeXmlComments ?? false) && (options.XmlHeaderComments != null))
            {
                foreach (var comment in options.XmlHeaderComments.Where(c => !string.IsNullOrEmpty(c)))
                {
                    _Writer.WriteComment(comment);
                }
            }

            _Writer.WriteStartElement("Invoice", Namespace);
            _Writer.WriteAttributeString("version", Version);
            _WriteHeader();
            _WriteParty("AccountingSupplierParty", descriptor.Seller, descriptor.SellerTaxRegistration, descriptor.SellerContact);
            _WriteParty("AccountingCustomerParty", descriptor.Buyer, descriptor.BuyerTaxRegistration, descriptor.BuyerContact);
            _WriteReferences();
            _WriteLines();
            _WriteTaxTotal();
            _WriteMonetaryTotal();
            _WritePayment();
            _Writer.WriteEndElement(); // !Invoice
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;

        if (DocumentType(descriptor.Type) == null)
        {
            error = $"ISDOC supports the invoice types {InvoiceType.Invoice}, {InvoiceType.CreditNote} and {InvoiceType.DebitNote}, not {descriptor.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || (descriptor.InvoiceNo.Length > 36) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (ID, at most 36 characters) and the invoice date (IssueDate) are required.";
        }
        else if (!_HasAddress(descriptor.Seller) || !_HasAddress(descriptor.Buyer))
        {
            error = "Seller and buyer need a name, street, post code, city and country (PostalAddress).";
        }
        else if (!descriptor.GrandTotalAmount.HasValue || !descriptor.TaxBasisAmount.HasValue)
        {
            error = "The invoice totals with and without VAT are required (TaxInclusiveAmount, TaxExclusiveAmount).";
        }
        else if ((descriptor.Type != InvoiceType.Invoice) && !descriptor.GetInvoiceReferencedDocuments().Any(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            error = "A credit note or debit note needs the number of the invoice it corrects (OriginalDocumentReference), see AddInvoiceReferencedDocument().";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new MissingDataException(error);
        }
        return false;
    } // !Validate()


    /// <summary>
    /// ISDOC document type of an invoice type, null if not supported
    /// </summary>
    internal static string DocumentType(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "1",
        InvoiceType.CreditNote => "2",
        InvoiceType.DebitNote => "3",
        _ => null
    };


    private static bool _HasAddress(Party party) => !string.IsNullOrWhiteSpace(party?.Name) && !string.IsNullOrWhiteSpace(party.Street)
                                                     && !string.IsNullOrWhiteSpace(party.Postcode) && !string.IsNullOrWhiteSpace(party.City) && party.Country.HasValue;


    /// <summary>
    /// Splits a street into street name and building number, the last word if it contains a digit, e.g. "Na Příkopě 12/3"
    /// </summary>
    internal static (string Street, string BuildingNumber) SplitStreet(string street)
    {
        var text = street?.Trim() ?? string.Empty;
        var space = text.LastIndexOf(' ');
        if ((space > 0) && text.Substring(space + 1).Any(char.IsDigit))
        {
            return (text.Substring(0, space).Trim(), text.Substring(space + 1));
        }
        return (text, string.Empty);
    } // !SplitStreet()


    /// <summary>
    /// Company identification number (IČO): the legal organization's id, else the number of a Czech VAT id of eight digits
    /// </summary>
    internal static string CompanyID(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var id = party.SpecifiedLegalOrganization?.ID?.ID;
        if (!string.IsNullOrWhiteSpace(id))
        {
            return id.Trim();
        }
        var vat = registrations.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No))?.No?.Replace(" ", string.Empty);
        if ((vat?.Length == 10) && vat.StartsWith("CZ", StringComparison.OrdinalIgnoreCase) && vat.Skip(2).All(char.IsDigit))
        {
            return vat.Substring(2);
        }
        return string.Empty;
    } // !CompanyID()


    private void _WriteHeader()
    {
        var d = _Descriptor;
        _Writer.WriteElementString("DocumentType", DocumentType(d.Type));
        _Writer.WriteElementString("ID", d.InvoiceNo);
        _Writer.WriteElementString("UUID", _Uuid());
        _Writer.WriteElementString("IssuingSystem", "OpenEInvoice");
        _Writer.WriteElementString("IssueDate", _Date(d.InvoiceDate));
        if (d.Type == InvoiceType.Invoice)
        {
            // credit and debit notes take their tax point from the receipt by the buyer, it is not written on them
            _Writer.WriteElementString("TaxPointDate", _Date(d.ActualDeliveryDate ?? d.InvoiceDate));
        }
        _Writer.WriteElementString("VATApplicable", _VatApplicable() ? "true" : "false");
        _Writer.WriteElementString("ElectronicPossibilityAgreementReference", string.Empty);
        var notes = string.Join("\n", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        if (notes.Length > 0)
        {
            _Writer.WriteElementString("Note", notes);
        }
        if (_IsForeign)
        {
            _Writer.WriteElementString("LocalCurrencyCode", d.TaxCurrency.Value.EnumToString());
            _Writer.WriteElementString("ForeignCurrencyCode", d.Currency.EnumToString());
            _Writer.WriteElementString("CurrRate", _Number(_Rate));
        }
        else
        {
            _Writer.WriteElementString("LocalCurrencyCode", d.Currency.EnumToString());
            _Writer.WriteElementString("CurrRate", "1");
        }
        _Writer.WriteElementString("RefCurrRate", "1");
    } // !_WriteHeader()


    /// <summary>
    /// A UUID derived from seller and invoice number, so the same invoice always gets the same UUID
    /// </summary>
    private string _Uuid()
    {
        var seller = _Descriptor.SellerTaxRegistration.FirstOrDefault()?.No ?? _Descriptor.Seller.Name;
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes($"{seller}|{_Descriptor.InvoiceNo}|{_Date(_Descriptor.InvoiceDate)}"));
        return new Guid(hash.Take(16).ToArray()).ToString().ToUpperInvariant();
    } // !_Uuid()


    /// <summary>
    /// The invoice is subject to VAT unless all its VAT breakdowns are outside the scope of VAT (category O)
    /// </summary>
    private bool _VatApplicable() => (_Descriptor.Taxes.Count == 0) || _Descriptor.Taxes.Any(t => t.CategoryCode != TaxCategoryCodes.O);


    private void _WriteParty(string elementName, Party party, IEnumerable<TaxRegistration> registrations, Contact contact)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteStartElement("Party");
        _Writer.WriteStartElement("PartyIdentification");
        if (!string.IsNullOrWhiteSpace(party.ID?.ID))
        {
            _Writer.WriteElementString("UserID", party.ID.ID);
        }
        if (!string.IsNullOrWhiteSpace(party.GlobalID?.ID))
        {
            _Writer.WriteElementString("CatalogFirmIdentification", party.GlobalID.ID);
        }
        _Writer.WriteElementString("ID", CompanyID(party, registrations));
        _Writer.WriteEndElement(); // !PartyIdentification

        _Writer.WriteStartElement("PartyName");
        _Writer.WriteElementString("Name", party.Name);
        _Writer.WriteEndElement();

        var (street, buildingNumber) = SplitStreet(party.Street);
        _Writer.WriteStartElement("PostalAddress");
        _Writer.WriteElementString("StreetName", street);
        _Writer.WriteElementString("BuildingNumber", buildingNumber);
        _Writer.WriteElementString("CityName", party.City);
        _Writer.WriteElementString("PostalZone", party.Postcode);
        _Writer.WriteStartElement("Country");
        _Writer.WriteElementString("IdentificationCode", party.Country.Value.EnumToString());
        _Writer.WriteElementString("Name", _CountryName(party.Country.Value));
        _Writer.WriteEndElement(); // !Country
        _Writer.WriteEndElement(); // !PostalAddress

        foreach (var registration in registrations.Where(t => !string.IsNullOrWhiteSpace(t.No)))
        {
            _Writer.WriteStartElement("PartyTaxScheme");
            _Writer.WriteElementString("CompanyID", registration.No.Replace(" ", string.Empty));
            // VAT for VAT identifiers, TIN for other tax numbers
            _Writer.WriteElementString("TaxScheme", registration.SchemeID == TaxRegistrationSchemeID.VA ? "VAT" : "TIN");
            _Writer.WriteEndElement();
        }

        if (!string.IsNullOrWhiteSpace(contact?.Name) || !string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            _Writer.WriteStartElement("Contact");
            _WriteOptional("Name", contact.Name);
            _WriteOptional("Telephone", contact.PhoneNo);
            _WriteOptional("ElectronicMail", contact.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement(); // !AccountingSupplierParty / AccountingCustomerParty
    } // !_WriteParty()


    private static string _CountryName(CountryCodes country)
    {
        var code = country.EnumToString();
        try
        {
            return new RegionInfo(code).EnglishName;
        }
        catch (ArgumentException)
        {
            return code;
        }
    } // !_CountryName()


    private void _WriteOptional(string elementName, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(elementName, value.Trim());
        }
    } // !_WriteOptional()


    private void _WriteReferences()
    {
        var d = _Descriptor;
        if (!string.IsNullOrWhiteSpace(d.OrderNo) || !string.IsNullOrWhiteSpace(d.SellerOrderReferencedDocument?.ID))
        {
            _Writer.WriteStartElement("OrderReferences");
            _Writer.WriteStartElement("OrderReference");
            _Writer.WriteAttributeString("id", "o1");
            // the seller's own order number, else the buyer's
            _Writer.WriteElementString("SalesOrderID", !string.IsNullOrWhiteSpace(d.SellerOrderReferencedDocument?.ID) ? d.SellerOrderReferencedDocument.ID : d.OrderNo);
            _WriteOptional("ExternalOrderID", d.OrderNo);
            if (d.SellerOrderReferencedDocument?.IssueDateTime.HasValue == true)
            {
                _Writer.WriteElementString("IssueDate", _Date(d.SellerOrderReferencedDocument.IssueDateTime));
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo) && d.OrderDate.HasValue)
            {
                _Writer.WriteElementString("ExternalOrderIssueDate", _Date(d.OrderDate));
            }
            _Writer.WriteEndElement(); // !OrderReference
            _Writer.WriteEndElement(); // !OrderReferences
        }

        if (!string.IsNullOrWhiteSpace(d.DeliveryNoteReferencedDocument?.ID))
        {
            _Writer.WriteStartElement("DeliveryNoteReferences");
            _Writer.WriteStartElement("DeliveryNoteReference");
            _Writer.WriteAttributeString("id", "dn1");
            _Writer.WriteElementString("ID", d.DeliveryNoteReferencedDocument.ID);
            if (d.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteElementString("IssueDate", _Date(d.DeliveryNoteReferencedDocument.IssueDateTime));
            }
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }

        var originals = d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)).ToList();
        if (originals.Count > 0)
        {
            _Writer.WriteStartElement("OriginalDocumentReferences");
            var no = 0;
            foreach (var original in originals)
            {
                _Writer.WriteStartElement("OriginalDocumentReference");
                _Writer.WriteAttributeString("id", "od" + (++no).ToString(CultureInfo.InvariantCulture));
                _Writer.WriteElementString("ID", original.ID);
                if (original.IssueDateTime.HasValue)
                {
                    _Writer.WriteElementString("IssueDate", _Date(original.IssueDateTime));
                }
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }

        var contract = d.ContractReferencedDocument;
        if (!string.IsNullOrWhiteSpace(contract?.ID) && contract.IssueDateTime.HasValue)
        {
            _Writer.WriteStartElement("ContractReferences");
            _Writer.WriteStartElement("ContractReference");
            _Writer.WriteAttributeString("id", "c1");
            _Writer.WriteElementString("ID", contract.ID);
            _Writer.WriteElementString("IssueDate", _Date(contract.IssueDateTime));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
    } // !_WriteReferences()


    /// <summary>
    /// The lines; document level allowances and charges become lines, as ISDOC has none
    /// </summary>
    private void _WriteLines()
    {
        _Writer.WriteStartElement("InvoiceLines");
        var no = 0;
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            var id = line.AssociatedDocument?.LineID;
            var net = line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice);
            var exemption = !string.IsNullOrWhiteSpace(line.TaxExemptionReason) ? line.TaxExemptionReason : _Tax(line.TaxCategoryCode, line.TaxPercent)?.ExemptionReason;
            no++;
            _WriteLine(string.IsNullOrWhiteSpace(id) ? no.ToString(CultureInfo.InvariantCulture) : id, line.BilledQuantity, line.UnitCode, net, line.NetUnitPrice,
                line.TaxCategoryCode, line.TaxPercent, line.Description, exemption,
                !string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description, line.GlobalID?.ID, line.SellerAssignedID, line.BuyerAssignedID);
        }

        var chargeNo = 0;
        foreach (var charge in _Descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_Descriptor.GetTradeCharges()))
        {
            var amount = charge.ChargeIndicator ? charge.ActualAmount : -charge.ActualAmount;
            var name = !string.IsNullOrWhiteSpace(charge.Reason) ? charge.Reason : (charge.ChargeIndicator ? "Příplatek" : "Sleva");
            var category = charge.Tax?.CategoryCode;
            var percent = charge.Tax?.Percent ?? 0m;
            _WriteLine(DocumentChargeLinePrefix + (++chargeNo).ToString(CultureInfo.InvariantCulture), 1m, null, amount, amount, category, percent,
                charge.ChargeIndicator ? ChargeNote : AllowanceNote, _Tax(category, percent)?.ExemptionReason, name, null, null, null);
        }
        _Writer.WriteEndElement(); // !InvoiceLines
    } // !_WriteLines()


    internal const string DocumentChargeLinePrefix = "DOC-AC-";
    internal const string AllowanceNote = "Sleva na doklad";
    internal const string ChargeNote = "Příplatek na doklad";


    private Tax _Tax(TaxCategoryCodes? category, decimal percent) => _Descriptor.Taxes.FirstOrDefault(t => (t.CategoryCode == category) && (t.Percent == percent));


    private void _WriteLine(string id, decimal quantity, QuantityCodes? unit, decimal net, decimal unitPrice, TaxCategoryCodes? category, decimal percent,
        string note, string exemption, string name, string gtin, string sellerID, string buyerID)
    {
        var tax = Math.Round(net * percent / 100m, 2, MidpointRounding.AwayFromZero);
        _Writer.WriteStartElement("InvoiceLine");
        _Writer.WriteElementString("ID", id.Length > 36 ? id.Substring(0, 36) : id);
        _Writer.WriteStartElement("InvoicedQuantity");
        if (unit.HasValue)
        {
            _Writer.WriteAttributeString("unitCode", unit.Value.EnumToString());
        }
        _Writer.WriteString(_Number(quantity));
        _Writer.WriteEndElement();
        _WriteAmountCurrFirst("LineExtensionAmount", net);
        _WriteAmountCurrFirst("LineExtensionAmountTaxInclusive", net + tax);
        _Writer.WriteElementString("LineExtensionTaxAmount", _Amount(_Local(tax)));
        _Writer.WriteElementString("UnitPrice", _Number(_Local(unitPrice, 8)));
        _Writer.WriteElementString("UnitPriceTaxInclusive", _Number(_Local(unitPrice * (100m + percent) / 100m, 8)));
        _Writer.WriteStartElement("ClassifiedTaxCategory");
        _Writer.WriteElementString("Percent", _Number(percent));
        _Writer.WriteElementString("VATCalculationMethod", "0"); // from the prices without VAT
        _Writer.WriteElementString("VATApplicable", category == TaxCategoryCodes.O ? "false" : "true");
        _Writer.WriteEndElement(); // !ClassifiedTaxCategory
        _WriteOptional("Note", note);
        if ((percent == 0m) || (category == TaxCategoryCodes.AE))
        {
            _WriteOptional("VATNote", !string.IsNullOrWhiteSpace(exemption) ? exemption : _DefaultVatNote(category));
        }
        _Writer.WriteStartElement("Item");
        _WriteOptional("Description", name);
        _WriteItemID("CatalogueItemIdentification", gtin);
        _WriteItemID("SellersItemIdentification", sellerID);
        _WriteItemID("BuyersItemIdentification", buyerID);
        _Writer.WriteEndElement(); // !Item
        _Writer.WriteEndElement(); // !InvoiceLine
    } // !_WriteLine()


    /// <summary>
    /// Legal reference of a supply without Czech VAT, after the Czech VAT act (zákon o DPH)
    /// </summary>
    private static string _DefaultVatNote(TaxCategoryCodes? category) => category switch
    {
        TaxCategoryCodes.K => "Osvobozeno od daně podle § 64 zákona o DPH",
        TaxCategoryCodes.G => "Osvobozeno od daně podle § 66 zákona o DPH",
        TaxCategoryCodes.AE => ReverseChargeNote,
        TaxCategoryCodes.O => "Není předmětem daně",
        TaxCategoryCodes.E => "Osvobozeno od daně",
        _ => null
    };


    internal const string ReverseChargeNote = "Daň odvede zákazník";


    private void _WriteItemID(string elementName, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("ID", id.Trim());
        _Writer.WriteEndElement();
    } // !_WriteItemID()


    private void _WriteTaxTotal()
    {
        _Writer.WriteStartElement("TaxTotal");
        foreach (var tax in _Descriptor.Taxes)
        {
            var basis = tax.BasisAmount;
            var amount = tax.TaxAmount;
            _Writer.WriteStartElement("TaxSubTotal");
            _WriteAmountCurrFirst("TaxableAmount", basis);
            _WriteAmountCurrFirst("TaxAmount", amount);
            _WriteAmountCurrFirst("TaxInclusiveAmount", basis + amount);
            // no tax deposits: nothing already claimed, the difference is the full amount
            _WriteAmountCurrFirst("AlreadyClaimedTaxableAmount", 0m);
            _WriteAmountCurrFirst("AlreadyClaimedTaxAmount", 0m);
            _WriteAmountCurrFirst("AlreadyClaimedTaxInclusiveAmount", 0m);
            _WriteAmountCurrFirst("DifferenceTaxableAmount", basis);
            _WriteAmountCurrFirst("DifferenceTaxAmount", amount);
            _WriteAmountCurrFirst("DifferenceTaxInclusiveAmount", basis + amount);
            _Writer.WriteStartElement("TaxCategory");
            _Writer.WriteElementString("Percent", _Number(tax.Percent));
            _Writer.WriteElementString("TaxScheme", "VAT");
            if (tax.CategoryCode == TaxCategoryCodes.AE)
            {
                _Writer.WriteElementString("LocalReverseChargeFlag", "true");
            }
            _Writer.WriteEndElement(); // !TaxCategory
            _Writer.WriteEndElement(); // !TaxSubTotal
        }
        _WriteAmountCurrFirst("TaxAmount", _Descriptor.TaxTotalAmount ?? _Descriptor.Taxes.Sum(t => t.TaxAmount));
        _Writer.WriteEndElement(); // !TaxTotal
    } // !_WriteTaxTotal()


    private void _WriteMonetaryTotal()
    {
        var d = _Descriptor;
        var basis = d.TaxBasisAmount.Value;
        var total = d.GrandTotalAmount.Value;
        var prepaid = d.TotalPrepaidAmount ?? 0m;
        var rounding = d.RoundingAmount ?? 0m;
        _Writer.WriteStartElement("LegalMonetaryTotal");
        _WriteAmountCurrLast("TaxExclusiveAmount", basis);
        _WriteAmountCurrLast("TaxInclusiveAmount", total);
        _WriteAmountCurrLast("AlreadyClaimedTaxExclusiveAmount", 0m);
        _WriteAmountCurrLast("AlreadyClaimedTaxInclusiveAmount", 0m);
        _WriteAmountCurrLast("DifferenceTaxExclusiveAmount", basis);
        _WriteAmountCurrLast("DifferenceTaxInclusiveAmount", total);
        if (rounding != 0m)
        {
            _WriteAmountCurrLast("PayableRoundingAmount", rounding);
        }
        _WriteAmountCurrLast("PaidDepositsAmount", prepaid);
        _WriteAmountCurrLast("PayableAmount", d.DuePayableAmount ?? (total + rounding - prepaid));
        _Writer.WriteEndElement(); // !LegalMonetaryTotal
    } // !_WriteMonetaryTotal()


    private void _WritePayment()
    {
        var d = _Descriptor;
        var means = d.PaymentMeans?.TypeCode;
        var terms = d.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).ToList();
        if (!means.HasValue && (terms.Count == 0))
        {
            return;
        }
        var code = PaymentMeansCode(means);
        var account = d.CreditorBankAccounts.Find(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID));
        var due = d.DuePayableAmount ?? d.GrandTotalAmount.Value;

        _Writer.WriteStartElement("PaymentMeans");
        foreach (var term in terms.Count > 0 ? terms : [null])
        {
            var amount = (terms.Count > 1) ? (term.ActualAmount ?? (term.Percentage.HasValue ? due * term.Percentage.Value / 100m : due / terms.Count)) : due;
            _Writer.WriteStartElement("Payment");
            _Writer.WriteElementString("PaidAmount", _Amount(_Local(amount)));
            _Writer.WriteElementString("PaymentMeansCode", code);
            if ((term != null) && (code is "31" or "42"))
            {
                var (accountID, bankCode) = LocalAccount(account);
                _Writer.WriteStartElement("Details");
                _Writer.WriteElementString("PaymentDueDate", _Date(term.DueDate));
                _Writer.WriteElementString("ID", accountID);
                _Writer.WriteElementString("BankCode", bankCode);
                _Writer.WriteElementString("Name", account?.BankName ?? string.Empty);
                _Writer.WriteElementString("IBAN", account?.IBAN?.Replace(" ", string.Empty) ?? string.Empty);
                _Writer.WriteElementString("BIC", account?.BIC?.Trim() ?? string.Empty);
                _WriteOptional("VariableSymbol", _VariableSymbol());
                _Writer.WriteEndElement(); // !Details
            }
            _Writer.WriteEndElement(); // !Payment
        }
        _Writer.WriteEndElement(); // !PaymentMeans
    } // !_WritePayment()


    /// <summary>
    /// Czech account number (prefix-number) and bank code; from the account's own values, else from a Czech IBAN
    /// </summary>
    internal static (string ID, string BankCode) LocalAccount(BankAccount account)
    {
        var iban = account?.IBAN?.Replace(" ", string.Empty).ToUpperInvariant();
        var id = account?.ID;
        var bankCode = account?.Bankleitzahl;
        if (string.IsNullOrWhiteSpace(id) && (iban?.Length == 24) && iban.StartsWith("CZ", StringComparison.Ordinal))
        {
            // CZkk BBBB PPPPPP AAAAAAAAAA: bank code, account prefix and account number
            var prefix = iban.Substring(8, 6).TrimStart('0');
            var number = iban.Substring(14).TrimStart('0');
            id = prefix.Length > 0 ? $"{prefix}-{number}" : number;
            bankCode = string.IsNullOrWhiteSpace(bankCode) ? iban.Substring(4, 4) : bankCode;
        }
        return (id ?? string.Empty, bankCode ?? string.Empty);
    } // !LocalAccount()


    /// <summary>
    /// Variable symbol: the payment reference if it has at most ten digits, else the digits of the invoice number
    /// </summary>
    private string _VariableSymbol()
    {
        var reference = _Descriptor.PaymentReference?.Trim();
        if (!string.IsNullOrEmpty(reference) && (reference.Length <= 10) && reference.All(char.IsDigit))
        {
            return reference;
        }
        var digits = new string(_Descriptor.InvoiceNo.Where(c => c >= '0' && c <= '9').ToArray()).TrimStart('0');
        return digits.Length > 10 ? digits.Substring(digits.Length - 10) : digits;
    } // !_VariableSymbol()


    /// <summary>
    /// ISDOC payment means of an UNTDID 4461 payment means
    /// </summary>
    internal static string PaymentMeansCode(PaymentMeansTypeCodes? means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "10",
        PaymentMeansTypeCodes.Cheque => "20",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "48",
        PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit => "49",
        PaymentMeansTypeCodes.ClearingBetweenPartners => "97",
        PaymentMeansTypeCodes.DebitTransferNonSEPA => "31",
        _ => "42"
    };


    /// <summary>
    /// Amount in the local currency, with the amount in the foreign currency before it (lines and VAT breakdown)
    /// </summary>
    private void _WriteAmountCurrFirst(string elementName, decimal amount)
    {
        if (_IsForeign)
        {
            _Writer.WriteElementString(elementName + "Curr", _Amount(amount));
        }
        _Writer.WriteElementString(elementName, _Amount(_Local(amount)));
    } // !_WriteAmountCurrFirst()


    /// <summary>
    /// Amount in the local currency, with the amount in the foreign currency after it (document totals)
    /// </summary>
    private void _WriteAmountCurrLast(string elementName, decimal amount)
    {
        _Writer.WriteElementString(elementName, _Amount(_Local(amount)));
        if (_IsForeign)
        {
            _Writer.WriteElementString(elementName + "Curr", _Amount(amount));
        }
    } // !_WriteAmountCurrLast()


    private decimal _Local(decimal amount, int decimals = 2) => Math.Round(amount * _Rate, decimals, MidpointRounding.AwayFromZero);


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Amount(decimal value) => _formatDecimal(value, 2);
    private static string _Number(decimal value) => Math.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorIsdocWriter
