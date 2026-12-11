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
/// Writes the Austrian e-invoice ebInterface 6.1, accepted by the federal e-invoicing portal (e-Rechnung.gv.at) and used between businesses.
/// </summary>
internal class InvoiceDescriptorEbInterfaceWriter : IInvoiceDescriptorWriter
{
    internal const string Namespace = "http://www.ebinterface.at/schema/6p1/";

    /// <summary>
    /// The VAT identification number ebInterface expects for parties without one
    /// </summary>
    internal const string NoVatID = "00000000";

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.EbInterface)
        {
            throw new UnsupportedException($"The ebInterface writer only writes format {ZUGFeRDFormats.EbInterface}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;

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

            var d = descriptor;
            _Writer.WriteStartElement("Invoice", Namespace);
            _Writer.WriteAttributeString("GeneratingSystem", "OpenEInvoice");
            _Writer.WriteAttributeString("DocumentType", DocumentType(d.Type));
            _Writer.WriteAttributeString("InvoiceCurrency", d.Currency.EnumToString());
            _Writer.WriteElementString("InvoiceNumber", d.InvoiceNo);
            _Writer.WriteElementString("InvoiceDate", _Date(d.InvoiceDate));
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Writer.WriteStartElement("RelatedDocument");
                _Writer.WriteElementString("InvoiceNumber", reference.ID);
                if (reference.IssueDateTime.HasValue)
                {
                    _Writer.WriteElementString("InvoiceDate", _Date(reference.IssueDateTime));
                }
                _Writer.WriteEndElement();
            }
            _WriteExchange();
            _WriteDelivery(d.ActualDeliveryDate, d.BillingPeriodStart, d.BillingPeriodEnd);
            _WriteBiller();
            _WriteRecipient();
            _WriteDetails();
            _WriteDocumentAllowanceCharges();
            _WriteTax();
            _Writer.WriteElementString("TotalGrossAmount", _Amount(d.GrandTotalAmount.Value));
            if ((d.TotalPrepaidAmount ?? 0m) != 0m)
            {
                _Writer.WriteElementString("PrepaidAmount", _Amount(d.TotalPrepaidAmount.Value));
            }
            if ((d.RoundingAmount ?? 0m) != 0m)
            {
                _Writer.WriteElementString("RoundingAmount", _Amount(d.RoundingAmount.Value));
            }
            _Writer.WriteElementString("PayableAmount", _Amount(d.DuePayableAmount ?? (d.GrandTotalAmount.Value + (d.RoundingAmount ?? 0m) - (d.TotalPrepaidAmount ?? 0m))));
            _WritePaymentMethod();
            _WritePaymentConditions();
            var notes = string.Join("\n", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
            if (notes.Length > 0)
            {
                _Writer.WriteElementString("Comment", notes);
            }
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
            error = $"ebInterface supports the invoice types {InvoiceType.Invoice}, {InvoiceType.PartialInvoice}, {InvoiceType.PrepaymentInvoice}, {InvoiceType.SelfBilledInvoice}, {InvoiceType.CreditNote} and {InvoiceType.DebitNote}, not {descriptor.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || (descriptor.InvoiceNo.Length > 255) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (InvoiceNumber) and the invoice date (InvoiceDate) are required.";
        }
        else if (!_HasAddress(descriptor.Seller) || !_HasAddress(descriptor.Buyer))
        {
            error = "Seller and buyer need a name, post code, city and country (Address).";
        }
        else if (!descriptor.GrandTotalAmount.HasValue)
        {
            error = "The invoice total amount with VAT is required (TotalGrossAmount).";
        }
        else if (descriptor.Taxes.Any(t => !t.CategoryCode.HasValue))
        {
            error = "Every VAT breakdown needs a VAT category (TaxCategoryCode).";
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
    /// ebInterface document type of an invoice type, null if not supported
    /// </summary>
    internal static string DocumentType(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "Invoice",
        InvoiceType.PartialInvoice => "InvoiceForPartialDelivery",
        InvoiceType.PrepaymentInvoice => "InvoiceForAdvancePayment",
        InvoiceType.SelfBilledInvoice => "SelfBilling",
        InvoiceType.CreditNote => "CreditMemo",
        InvoiceType.DebitNote => "SubsequentDebit",
        _ => null
    };


    private static bool _HasAddress(Party party) => !string.IsNullOrWhiteSpace(party?.Name) && !string.IsNullOrWhiteSpace(party.Postcode)
                                                     && !string.IsNullOrWhiteSpace(party.City) && party.Country.HasValue;


    private void _WriteExchange()
    {
        var d = _Descriptor;
        if (!d.TaxCurrency.HasValue || (d.TaxCurrency == d.Currency) || !d.TaxExchangeRate.HasValue)
        {
            return;
        }
        _Writer.WriteStartElement("CurrencyExchangeInformation");
        _Writer.WriteElementString("Currency", d.TaxCurrency.Value.EnumToString());
        _Writer.WriteElementString("ExchangeRate", _Number(d.TaxExchangeRate.Value, 8));
        _Writer.WriteEndElement();
    } // !_WriteExchange()


    private void _WriteDelivery(DateTime? date, DateTime? start, DateTime? end)
    {
        if (!date.HasValue && !(start.HasValue && end.HasValue))
        {
            return;
        }
        _Writer.WriteStartElement("Delivery");
        if (date.HasValue)
        {
            _Writer.WriteElementString("Date", _Date(date));
        }
        else
        {
            _Writer.WriteStartElement("Period");
            _Writer.WriteElementString("FromDate", _Date(start));
            _Writer.WriteElementString("ToDate", _Date(end));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Delivery
    } // !_WriteDelivery()


    private void _WriteBiller()
    {
        var d = _Descriptor;
        _Writer.WriteStartElement("Biller");
        _WritePartyStart(d.Seller, d.SellerTaxRegistration, d.SellerOrderReferencedDocument?.ID, d.SellerOrderReferencedDocument?.IssueDateTime, d.SellerContact);
        _WriteOptional("InvoiceRecipientsBillerID", d.Seller.ID?.ID);
        _Writer.WriteEndElement(); // !Biller
    } // !_WriteBiller()


    private void _WriteRecipient()
    {
        var d = _Descriptor;
        // the order reference of the buyer is required by the Austrian federal administration
        var order = !string.IsNullOrWhiteSpace(d.OrderNo) ? d.OrderNo : d.ReferenceOrderNo;
        _Writer.WriteStartElement("InvoiceRecipient");
        _WritePartyStart(d.Buyer, d.BuyerTaxRegistration, order, d.OrderDate, d.BuyerContact);
        _WriteOptional("BillersInvoiceRecipientID", d.Buyer.ID?.ID);
        _Writer.WriteEndElement(); // !InvoiceRecipient
    } // !_WriteRecipient()


    private void _WritePartyStart(Party party, IEnumerable<TaxRegistration> registrations, string orderID, DateTime? orderDate, Contact contact)
    {
        var vat = registrations.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No))?.No?.Replace(" ", string.Empty);
        _Writer.WriteElementString("VATIdentificationNumber", vat ?? NoVatID);
        var register = party.SpecifiedLegalOrganization?.ID?.ID;
        if (!string.IsNullOrWhiteSpace(register))
        {
            // the Austrian company register number (Firmenbuchnummer)
            _Writer.WriteStartElement("FurtherIdentification");
            _Writer.WriteAttributeString("IdentificationType", "FN");
            _Writer.WriteString(register.Trim());
            _Writer.WriteEndElement();
        }
        var taxNumber = registrations.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.FC) && !string.IsNullOrWhiteSpace(t.No))?.No;
        if (taxNumber != null)
        {
            _Writer.WriteStartElement("FurtherIdentification");
            _Writer.WriteAttributeString("IdentificationType", "FS");
            _Writer.WriteString(taxNumber.Trim());
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(orderID))
        {
            _Writer.WriteStartElement("OrderReference");
            _Writer.WriteElementString("OrderID", orderID.Trim());
            if (orderDate.HasValue)
            {
                _Writer.WriteElementString("ReferenceDate", _Date(orderDate));
            }
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("Address");
        if (!string.IsNullOrWhiteSpace(party.GlobalID?.ID))
        {
            _Writer.WriteStartElement("AddressIdentifier");
            _Writer.WriteAttributeString("AddressIdentifierType", party.GlobalID.SchemeID == GlobalIDSchemeIdentifiers.GLN ? "GLN" : "ProprietaryAddressID");
            _Writer.WriteString(party.GlobalID.ID);
            _Writer.WriteEndElement();
        }
        _Writer.WriteElementString("Name", party.Name);
        _WriteOptional("Street", party.Street);
        _Writer.WriteElementString("Town", party.City);
        _Writer.WriteElementString("ZIP", party.Postcode);
        _Writer.WriteStartElement("Country");
        _Writer.WriteAttributeString("CountryCode", party.Country.Value.EnumToString());
        _Writer.WriteString(party.Country.Value.EnumToString());
        _Writer.WriteEndElement();
        _WriteOptional("Phone", contact?.PhoneNo);
        _WriteOptional("Email", contact?.EmailAddress);
        _Writer.WriteEndElement(); // !Address

        if (!string.IsNullOrWhiteSpace(contact?.Name))
        {
            _Writer.WriteStartElement("Contact");
            _Writer.WriteElementString("Name", contact.Name.Trim());
            _WriteOptional("Phone", contact.PhoneNo);
            _WriteOptional("Email", contact.EmailAddress);
            _Writer.WriteEndElement();
        }
    } // !_WritePartyStart()


    private void _WriteOptional(string elementName, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(elementName, value.Trim());
        }
    } // !_WriteOptional()


    private void _WriteDetails()
    {
        _Writer.WriteStartElement("Details");
        _Writer.WriteStartElement("ItemList");
        var no = 0;
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var net = line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice);
            _Writer.WriteStartElement("ListLineItem");
            _Writer.WriteElementString("PositionNumber", int.TryParse(line.AssociatedDocument?.LineID, NumberStyles.None, CultureInfo.InvariantCulture, out var position) && (position > 0)
                ? position.ToString(CultureInfo.InvariantCulture)
                : no.ToString(CultureInfo.InvariantCulture));
            _Writer.WriteElementString("Description", !string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(line.Name) && !string.IsNullOrWhiteSpace(line.Description) && (line.Description != line.Name))
            {
                _Writer.WriteElementString("Description", line.Description);
            }
            _WriteArticleNumber("BillersArticleNumber", line.SellerAssignedID);
            _WriteArticleNumber("InvoiceRecipientsArticleNumber", line.BuyerAssignedID);
            _WriteArticleNumber("GTIN", line.GlobalID?.ID);
            _Writer.WriteStartElement("Quantity");
            _Writer.WriteAttributeString("Unit", (line.UnitCode ?? QuantityCodes.C62).EnumToString());
            _Writer.WriteString(_Number(line.BilledQuantity, 4));
            _Writer.WriteEndElement();
            _Writer.WriteElementString("UnitPrice", _Number(line.NetUnitPrice, 4));

            var lineCharges = line.SpecifiedTradeAllowanceCharges;
            if (lineCharges.Count > 0)
            {
                _Writer.WriteStartElement("ReductionAndSurchargeListLineItemDetails");
                foreach (var charge in lineCharges)
                {
                    _Writer.WriteStartElement(charge.ChargeIndicator ? "SurchargeListLineItem" : "ReductionListLineItem");
                    _Writer.WriteElementString("BaseAmount", _Amount(charge.BasisAmount ?? (line.BilledQuantity * line.NetUnitPrice)));
                    if (charge.ChargePercentage.HasValue)
                    {
                        _Writer.WriteElementString("Percentage", _Amount(charge.ChargePercentage.Value));
                    }
                    _Writer.WriteElementString("Amount", _Amount(charge.ActualAmount));
                    _WriteOptional("Comment", charge.Reason);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement();
            }

            if (line.BillingPeriodStart.HasValue && line.BillingPeriodEnd.HasValue)
            {
                _WriteDelivery(null, line.BillingPeriodStart, line.BillingPeriodEnd);
            }
            if (!string.IsNullOrWhiteSpace(line.BuyerOrderReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("InvoiceRecipientsOrderReference");
                _Writer.WriteElementString("OrderID", line.BuyerOrderReferencedDocument.ID);
                if (line.BuyerOrderReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteElementString("ReferenceDate", _Date(line.BuyerOrderReferencedDocument.IssueDateTime));
                }
                _WriteOptional("OrderPositionNumber", line.BuyerOrderReferencedDocument.LineID);
                _Writer.WriteEndElement();
            }
            var exemption = !string.IsNullOrWhiteSpace(line.TaxExemptionReason) ? line.TaxExemptionReason : null;
            _WriteTaxItem(net, line.TaxPercent, line.TaxCategoryCode ?? TaxCategoryCodes.S, null, exemption);
            _Writer.WriteElementString("LineItemAmount", _Amount(net));
            _Writer.WriteEndElement(); // !ListLineItem
        }
        _Writer.WriteEndElement(); // !ItemList
        _Writer.WriteEndElement(); // !Details
    } // !_WriteDetails()


    private void _WriteArticleNumber(string type, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Writer.WriteStartElement("ArticleNumber");
        _Writer.WriteAttributeString("ArticleNumberType", type);
        _Writer.WriteString(value.Trim());
        _Writer.WriteEndElement();
    } // !_WriteArticleNumber()


    private void _WriteTaxItem(decimal basis, decimal percent, TaxCategoryCodes category, decimal? amount, string comment)
    {
        _Writer.WriteStartElement("TaxItem");
        _Writer.WriteElementString("TaxableAmount", _Amount(basis));
        _Writer.WriteStartElement("TaxPercent");
        _Writer.WriteAttributeString("TaxCategoryCode", category.EnumToString());
        _Writer.WriteString(_Amount(percent));
        _Writer.WriteEndElement();
        if (amount.HasValue)
        {
            _Writer.WriteElementString("TaxAmount", _Amount(amount.Value));
            var d = _Descriptor;
            if (d.TaxCurrency.HasValue && (d.TaxCurrency != d.Currency) && d.TaxExchangeRate.HasValue)
            {
                _Writer.WriteStartElement("AccountingCurrencyAmount");
                _Writer.WriteAttributeString("Currency", d.TaxCurrency.Value.EnumToString());
                _Writer.WriteString(_Amount(amount.Value * d.TaxExchangeRate.Value));
                _Writer.WriteEndElement();
            }
        }
        _WriteOptional("Comment", comment);
        _Writer.WriteEndElement(); // !TaxItem
    } // !_WriteTaxItem()


    private void _WriteDocumentAllowanceCharges()
    {
        var list = _Descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_Descriptor.GetTradeCharges()).ToList();
        if (list.Count == 0)
        {
            return;
        }
        var lineTotal = _Descriptor.LineTotalAmount ?? _Descriptor.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? (l.BilledQuantity * l.NetUnitPrice));
        _Writer.WriteStartElement("ReductionAndSurchargeDetails");
        foreach (var charge in list)
        {
            _Writer.WriteStartElement(charge.ChargeIndicator ? "Surcharge" : "Reduction");
            _Writer.WriteElementString("BaseAmount", _Amount(charge.BasisAmount ?? lineTotal));
            if (charge.ChargePercentage.HasValue)
            {
                _Writer.WriteElementString("Percentage", _Amount(charge.ChargePercentage.Value));
            }
            _Writer.WriteElementString("Amount", _Amount(charge.ActualAmount));
            _WriteOptional("Comment", charge.Reason);
            _WriteTaxItem(charge.ActualAmount, charge.Tax?.Percent ?? 0m, charge.Tax?.CategoryCode ?? TaxCategoryCodes.S, null, null);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !ReductionAndSurchargeDetails
    } // !_WriteDocumentAllowanceCharges()


    private void _WriteTax()
    {
        _Writer.WriteStartElement("Tax");
        foreach (var tax in _Descriptor.Taxes)
        {
            _WriteTaxItem(tax.BasisAmount, tax.Percent, tax.CategoryCode.Value, tax.TaxAmount, tax.ExemptionReason);
        }
        _Writer.WriteEndElement(); // !Tax
    } // !_WriteTax()


    private void _WritePaymentMethod()
    {
        var d = _Descriptor;
        var means = d.PaymentMeans?.TypeCode;
        var due = d.DuePayableAmount ?? d.GrandTotalAmount.Value;
        if (!means.HasValue && (due != 0m))
        {
            return;
        }

        _Writer.WriteStartElement("PaymentMethod");
        _WriteOptional("Comment", d.PaymentMeans?.Information);
        switch (Kind(means, due))
        {
            case "NoPayment":
                _Writer.WriteElementString("NoPayment", string.Empty);
                break;
            case "SEPADirectDebit":
            {
                var account = d.DebitorBankAccounts.Find(a => !string.IsNullOrWhiteSpace(a.IBAN));
                _Writer.WriteStartElement("SEPADirectDebit");
                _WriteOptional("BIC", account?.BIC);
                _WriteOptional("IBAN", account?.IBAN?.Replace(" ", string.Empty));
                _WriteOptional("BankAccountOwner", account?.Name);
                _WriteOptional("CreditorID", d.PaymentMeans.SEPACreditorIdentifier);
                _WriteOptional("MandateReference", d.PaymentMeans.SEPAMandateReference);
                _Writer.WriteEndElement();
                break;
            }
            case "PaymentCard":
                _Writer.WriteStartElement("PaymentCard");
                _Writer.WriteElementString("PrimaryAccountNumber", d.PaymentMeans.FinancialCard.Id);
                _WriteOptional("CardHolderName", d.PaymentMeans.FinancialCard.CardholderName);
                _Writer.WriteEndElement();
                break;
            case "UniversalBankTransaction":
                _Writer.WriteStartElement("UniversalBankTransaction");
                foreach (var account in d.CreditorBankAccounts.Where(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID)))
                {
                    _Writer.WriteStartElement("BeneficiaryAccount");
                    _WriteOptional("BankName", account.BankName);
                    _WriteOptional("BIC", account.BIC);
                    if (string.IsNullOrWhiteSpace(account.IBAN))
                    {
                        _Writer.WriteElementString("BankAccountNr", account.ID);
                    }
                    _WriteOptional("IBAN", account.IBAN?.Replace(" ", string.Empty));
                    _WriteOptional("BankAccountOwner", account.Name);
                    _Writer.WriteEndElement();
                }
                var reference = d.PaymentReference?.Trim();
                if (!string.IsNullOrEmpty(reference))
                {
                    _Writer.WriteElementString("PaymentReference", reference.Length > 35 ? reference.Substring(0, 35) : reference);
                }
                _Writer.WriteEndElement();
                break;
            default:
                _Writer.WriteElementString("OtherPayment", string.Empty);
                break;
        }
        _Writer.WriteEndElement(); // !PaymentMethod
    } // !_WritePaymentMethod()


    /// <summary>
    /// The kind of payment method of ebInterface for an UNTDID 4461 payment means
    /// </summary>
    private string Kind(PaymentMeansTypeCodes? means, decimal due)
    {
        if (due == 0m)
        {
            return "NoPayment";
        }
        switch (means)
        {
            case PaymentMeansTypeCodes.SEPADirectDebit or PaymentMeansTypeCodes.DirectDebit:
                return "SEPADirectDebit";
            case PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard:
                return string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.FinancialCard?.Id) ? "OtherPayment" : "PaymentCard";
            case PaymentMeansTypeCodes.InCash or PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.MutuallyDefined:
                return "OtherPayment";
            default:
                return "UniversalBankTransaction";
        }
    } // !Kind()


    private void _WritePaymentConditions()
    {
        var terms = _Descriptor.GetTradePaymentTerms();
        var dueDate = terms.FirstOrDefault(t => t.DueDate.HasValue)?.DueDate;
        var discounts = terms.Where(t => t.PaymentTermsType == PaymentTermsType.Skonto && (t.Percentage.HasValue || t.ActualAmount.HasValue) && t.MaturityDate.HasValue).ToList();
        var text = string.Join("\n", terms.Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        if (!dueDate.HasValue && (discounts.Count == 0) && (text.Length == 0))
        {
            return;
        }
        _Writer.WriteStartElement("PaymentConditions");
        if (dueDate.HasValue)
        {
            _Writer.WriteElementString("DueDate", _Date(dueDate));
        }
        foreach (var discount in discounts)
        {
            _Writer.WriteStartElement("Discount");
            _Writer.WriteElementString("PaymentDate", _Date(discount.MaturityDate));
            if (discount.BaseAmount.HasValue)
            {
                _Writer.WriteElementString("BaseAmount", _Amount(discount.BaseAmount.Value));
            }
            if (discount.Percentage.HasValue)
            {
                _Writer.WriteElementString("Percentage", _Amount(discount.Percentage.Value));
            }
            if (discount.ActualAmount.HasValue)
            {
                _Writer.WriteElementString("Amount", _Amount(discount.ActualAmount.Value));
            }
            _Writer.WriteEndElement();
        }
        if (text.Length > 0)
        {
            _Writer.WriteElementString("Comment", text);
        }
        _Writer.WriteEndElement(); // !PaymentConditions
    } // !_WritePaymentConditions()


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Amount(decimal value) => _formatDecimal(value, 2);
    private static string _Number(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0.00" + new string('#', Math.Max(0, decimals - 2)), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorEbInterfaceWriter
