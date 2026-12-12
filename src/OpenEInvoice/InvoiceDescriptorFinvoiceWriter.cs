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
/// Writes the Finnish e-invoice Finvoice 3.0, as used by Finnish banks and operators, encoded in ISO-8859-15.
/// </summary>
internal class InvoiceDescriptorFinvoiceWriter : IInvoiceDescriptorWriter
{
    internal const string Version = "3.0";

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;
    private decimal _Sign = 1m;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Finvoice)
        {
            throw new UnsupportedException($"The Finvoice writer only writes format {ZUGFeRDFormats.Finvoice}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;
        _Sign = IsCreditNote(descriptor.Type) ? -1m : 1m;

        var xml = new StringBuilder();
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true };
        using (var stringWriter = new StringWriter(xml, CultureInfo.InvariantCulture))
        using (_Writer = XmlWriter.Create(stringWriter, settings))
        {
            if ((options?.IncludeXmlComments ?? false) && (options.XmlHeaderComments != null))
            {
                foreach (var comment in options.XmlHeaderComments.Where(c => !string.IsNullOrEmpty(c)))
                {
                    _Writer.WriteComment(comment);
                }
            }

            _Writer.WriteStartElement("Finvoice");
            _Writer.WriteAttributeString("Version", Version);
            _WriteSeller();
            _WriteBuyer();
            _WriteDelivery();
            _WriteInvoiceDetails();
            _WritePaymentInfo();
            _WriteRows();
            _WriteEpiDetails();
            _Writer.WriteEndElement(); // !Finvoice
        }

        var data = Iso885915.EncodeXml("<?xml version=\"1.0\" encoding=\"ISO-8859-15\"?>" + Environment.NewLine + xml + Environment.NewLine);
        stream.Write(data, 0, data.Length);
        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;

        if (descriptor.Type == InvoiceType.Unknown)
        {
            error = "The invoice type is required.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || (descriptor.InvoiceNo.Length > 20) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (InvoiceNumber, at most 20 characters) and the invoice date (InvoiceDate) are required.";
        }
        else if ((descriptor.Seller?.Name?.Trim().Length ?? 0) < 2 || (descriptor.Buyer?.Name?.Trim().Length ?? 0) < 2)
        {
            error = "Seller and buyer need a name of at least two characters (SellerOrganisationName, BuyerOrganisationName).";
        }
        else if (!descriptor.GrandTotalAmount.HasValue)
        {
            error = "The invoice total amount with VAT is required (InvoiceTotalVatIncludedAmount).";
        }
        else if (descriptor.GetTradeLineItems().Count == 0)
        {
            error = "Finvoice requires at least one invoice line (InvoiceRow).";
        }
        else if (!descriptor.CreditorBankAccounts.Any(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID)))
        {
            error = "Finvoice requires the seller's bank account (EpiAccountID).";
        }
        else if (descriptor.Taxes.Any(t => !t.CategoryCode.HasValue))
        {
            error = "Every VAT breakdown needs a VAT category (VatCode).";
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
    /// Finvoice writes credit notes (INV02) with negative amounts
    /// </summary>
    internal static bool IsCreditNote(InvoiceType type) => type == InvoiceType.CreditNote;


    /// <summary>
    /// Finnish business ID (Y-tunnus, 1234567-8) of a Finnish VAT ID (FI12345678), null otherwise
    /// </summary>
    internal static string BusinessIDFromVatID(string vatID)
    {
        var compact = vatID?.Replace(" ", string.Empty).ToUpperInvariant();
        return (compact?.Length == 10) && compact.StartsWith("FI") && compact.Skip(2).All(char.IsDigit)
            ? compact.Substring(2, 7) + "-" + compact.Substring(9, 1)
            : null;
    } // !BusinessIDFromVatID()


    private void _WriteSeller()
    {
        var d = _Descriptor;
        var seller = d.Seller;
        var vatID = d.SellerTaxRegistration?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No;
        var taxNo = d.SellerTaxRegistration?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.FC)?.No;

        _Writer.WriteStartElement("SellerPartyDetails");
        _WritePartyIdentifier("SellerPartyIdentifier", seller, vatID);
        _WriteText("SellerOrganisationName", seller.Name, 70);
        _WriteOptional("SellerOrganisationTradingName", seller.SpecifiedLegalOrganization?.TradingBusinessName, 70, 2);
        _WriteOptional("SellerOrganisationTaxCode", vatID, 35);
        _WritePartyCode("SellerCode", seller.GlobalID);
        _WritePartyCode("SellerCode", string.IsNullOrWhiteSpace(seller.ID?.ID) ? null : seller.ID);
        _WriteAddress("Seller", seller);
        _Writer.WriteEndElement(); // !SellerPartyDetails

        _WriteContact("Seller", d.SellerContact);

        var accounts = d.CreditorBankAccounts.Where(a => (a.BIC?.Trim().Length is >= 8 and <= 11) && (!string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID))).ToList();
        if (!string.IsNullOrWhiteSpace(taxNo) || (accounts.Count > 0))
        {
            _Writer.WriteStartElement("SellerInformationDetails");
            _WriteOptional("SellerTaxRegistrationText", taxNo, 35);
            foreach (var account in accounts)
            {
                _Writer.WriteStartElement("SellerAccountDetails");
                _WriteAccountID("SellerAccountID", account);
                _Writer.WriteStartElement("SellerBic");
                _Writer.WriteAttributeString("IdentificationSchemeName", "BIC");
                _Writer.WriteString(account.BIC.Trim());
                _Writer.WriteEndElement();
                _WriteOptional("SellerAccountName", account.Name, 70);
                _Writer.WriteEndElement(); // !SellerAccountDetails
            }
            _Writer.WriteEndElement(); // !SellerInformationDetails
        }
    } // !_WriteSeller()


    private void _WriteBuyer()
    {
        var d = _Descriptor;
        var buyer = d.Buyer;
        var vatID = d.BuyerTaxRegistration?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No;

        _Writer.WriteStartElement("BuyerPartyDetails");
        _WritePartyIdentifier("BuyerPartyIdentifier", buyer, vatID);
        _WriteText("BuyerOrganisationName", buyer.Name, 70);
        _WriteOptional("BuyerOrganisationTradingName", buyer.SpecifiedLegalOrganization?.TradingBusinessName, 70, 2);
        _WriteOptional("BuyerOrganisationTaxCode", vatID, 35);
        _WritePartyCode("BuyerCode", !string.IsNullOrWhiteSpace(buyer.GlobalID?.ID) ? buyer.GlobalID : (string.IsNullOrWhiteSpace(buyer.ID?.ID) ? null : buyer.ID));
        _WriteAddress("Buyer", buyer);
        _Writer.WriteEndElement(); // !BuyerPartyDetails

        _WriteContact("Buyer", d.BuyerContact);
    } // !_WriteBuyer()


    private void _WriteDelivery()
    {
        var d = _Descriptor;
        var shipTo = d.ShipTo;
        if ((shipTo?.Name?.Trim().Length ?? 0) >= 2 && _HasAddress(shipTo))
        {
            _Writer.WriteStartElement("DeliveryPartyDetails");
            _WritePartyIdentifier("DeliveryPartyIdentifier", shipTo, null);
            _WriteText("DeliveryOrganisationName", shipTo.Name, 35);
            _WriteAddress("Delivery", shipTo);
            _Writer.WriteEndElement(); // !DeliveryPartyDetails
        }

        if (d.ActualDeliveryDate.HasValue)
        {
            _Writer.WriteStartElement("DeliveryDetails");
            _WriteDate("DeliveryDate", d.ActualDeliveryDate);
            _Writer.WriteEndElement();
        }
    } // !_WriteDelivery()


    private void _WriteInvoiceDetails()
    {
        var d = _Descriptor;
        var currency = d.Currency.EnumToString();
        _Writer.WriteStartElement("InvoiceDetails");
        _Writer.WriteStartElement("InvoiceTypeCode");
        _Writer.WriteAttributeString("CodeListAgencyIdentifier", "SPY");
        _Writer.WriteString(IsCreditNote(d.Type) ? "INV02" : "INV01");
        _Writer.WriteEndElement();
        _Writer.WriteElementString("InvoiceTypeCodeUN", d.Type.EnumToString());
        _Writer.WriteElementString("InvoiceTypeText", IsCreditNote(d.Type) ? "HYVITYSLASKU" : "LASKU");
        _Writer.WriteElementString("OriginCode", "Original");
        _Writer.WriteElementString("InvoiceNumber", d.InvoiceNo.Trim());
        _WriteDate("InvoiceDate", d.InvoiceDate);
        foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            _Writer.WriteStartElement("OriginalInvoiceReference");
            _WriteText("InvoiceNumber", reference.ID, 20);
            if (reference.IssueDateTime.HasValue)
            {
                _WriteDate("InvoiceDate", reference.IssueDateTime);
            }
            _Writer.WriteEndElement();
        }
        if (d.BillingPeriodStart.HasValue)
        {
            _WriteDate("InvoicingPeriodStartDate", d.BillingPeriodStart);
        }
        if (d.BillingPeriodEnd.HasValue)
        {
            _WriteDate("InvoicingPeriodEndDate", d.BillingPeriodEnd);
        }
        _WriteOptional("SellerReferenceIdentifier", d.SellerOrderReferencedDocument?.ID, 70);
        _WriteOptional("OrderIdentifier", d.OrderNo, 70);
        if (!string.IsNullOrWhiteSpace(d.OrderNo) && d.OrderDate.HasValue)
        {
            _WriteDate("OrderDate", d.OrderDate);
        }
        _WriteOptional("AgreementIdentifier", d.ContractReferencedDocument?.ID, 70);
        _WriteOptional("BuyerReferenceIdentifier", d.ReferenceOrderNo, 70);
        _WriteOptional("ProjectReferenceIdentifier", d.SpecifiedProcuringProject?.ID, 70);

        _WriteAmount("RowsTotalVatExcludedAmount", d.LineTotalAmount, currency);
        _WriteAmount("DiscountsTotalVatExcludedAmount", (d.AllowanceTotalAmount ?? 0m) != 0m ? d.AllowanceTotalAmount : null, currency);
        _WriteAmount("ChargesTotalVatExcludedAmount", (d.ChargeTotalAmount ?? 0m) != 0m ? d.ChargeTotalAmount : null, currency);
        _WriteAmount("InvoiceTotalVatExcludedAmount", d.TaxBasisAmount, currency);
        _WriteAmount("InvoiceTotalVatAmount", d.TaxTotalAmount, currency);
        if (d.TaxCurrency.HasValue && (d.TaxCurrency != d.Currency) && d.TaxExchangeRate.HasValue)
        {
            _WriteAmount("InvoiceTotalVatAccountingAmount", (d.TaxTotalAmount ?? d.Taxes.Sum(t => t.TaxAmount)) * d.TaxExchangeRate.Value, d.TaxCurrency.Value.EnumToString());
        }
        _WriteAmount("InvoiceTotalVatIncludedAmount", d.GrandTotalAmount, currency);
        _WriteAmount("InvoiceTotalRoundoffAmount", (d.RoundingAmount ?? 0m) != 0m ? d.RoundingAmount : null, currency);
        _WriteAmount("InvoicePaidAmount", (d.TotalPrepaidAmount ?? 0m) != 0m ? d.TotalPrepaidAmount : null, currency);
        if (d.TaxCurrency.HasValue && (d.TaxCurrency != d.Currency) && d.TaxExchangeRate.HasValue)
        {
            _Writer.WriteElementString("ExchangeRate", _Format(d.TaxExchangeRate.Value, 0, 6));
        }

        foreach (var tax in d.Taxes)
        {
            _Writer.WriteStartElement("VatSpecificationDetails");
            _WriteAmount("VatBaseAmount", tax.BasisAmount, currency);
            _Writer.WriteElementString("VatRatePercent", _Percent(tax.Percent));
            _Writer.WriteElementString("VatCode", tax.CategoryCode.Value.EnumToString());
            _WriteAmount("VatRateAmount", tax.TaxAmount, currency);
            foreach (var text in _Chunks(tax.ExemptionReason, 70).Take(3))
            {
                _Writer.WriteElementString("VatFreeText", text);
            }
            if (tax.ExemptionReasonCode.HasValue)
            {
                _Writer.WriteElementString("VatExemptionReasonCode", tax.ExemptionReasonCode.Value.EnumToString());
            }
            _Writer.WriteEndElement(); // !VatSpecificationDetails
        }

        foreach (var note in d.Notes)
        {
            foreach (var text in _Chunks(note.Content, 512))
            {
                _Writer.WriteElementString("InvoiceFreeText", text);
            }
        }

        _WritePaymentTerms(currency);

        foreach (var allowance in d.GetTradeAllowances())
        {
            _Writer.WriteStartElement("DiscountDetails");
            _WriteOptional("FreeText", allowance.Reason, 70);
            if (allowance.ReasonCode.HasValue)
            {
                _Writer.WriteElementString("ReasonCode", allowance.ReasonCode.Value.EnumToString());
            }
            _WriteAllowanceChargeAmounts(allowance, currency);
            _Writer.WriteEndElement();
        }
        foreach (var charge in d.GetTradeCharges())
        {
            _Writer.WriteStartElement("ChargeDetails");
            _WriteOptional("ReasonText", charge.Reason, 70);
            if (charge.ReasonCode.HasValue)
            {
                _Writer.WriteElementString("ReasonCode", charge.ReasonCode.Value.EnumToString());
            }
            _WriteAllowanceChargeAmounts(charge, currency);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !InvoiceDetails
    } // !_WriteInvoiceDetails()


    private void _WriteAllowanceChargeAmounts(AbstractTradeAllowanceCharge item, string currency)
    {
        if (item.ChargePercentage.HasValue)
        {
            _Writer.WriteElementString("Percent", _Percent(item.ChargePercentage.Value));
        }
        _WriteAmount("Amount", item.ActualAmount, currency);
        _WriteAmount("BaseAmount", item.BasisAmount, currency);
        if (item.Tax?.CategoryCode != null)
        {
            _Writer.WriteElementString("VatCategoryCode", item.Tax.CategoryCode.Value.EnumToString());
            _Writer.WriteElementString("VatRatePercent", _Percent(item.Tax.Percent));
        }
    } // !_WriteAllowanceChargeAmounts()


    private void _WritePaymentTerms(string currency)
    {
        var terms = _Descriptor.GetTradePaymentTerms();
        var dueDate = terms.FirstOrDefault(t => t.DueDate.HasValue)?.DueDate;
        var text = string.Join(" ", terms.Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        if (dueDate.HasValue || (text.Length > 0))
        {
            _Writer.WriteStartElement("PaymentTermsDetails");
            foreach (var chunk in _Chunks(text, 70).Take(2))
            {
                _Writer.WriteElementString("PaymentTermsFreeText", chunk);
            }
            if (dueDate.HasValue)
            {
                _WriteDate("InvoiceDueDate", dueDate);
            }
            _Writer.WriteEndElement();
        }

        foreach (var discount in terms.Where(t => t.PaymentTermsType == PaymentTermsType.Skonto && (t.Percentage.HasValue || t.ActualAmount.HasValue)))
        {
            _Writer.WriteStartElement("PaymentTermsDetails");
            var date = discount.MaturityDate ?? (discount.DueDays.HasValue ? _Descriptor.InvoiceDate?.AddDays(discount.DueDays.Value) : null);
            if (date.HasValue)
            {
                _WriteDate("CashDiscountDate", date);
            }
            _WriteAmount("CashDiscountBaseAmount", discount.BaseAmount, currency);
            if (discount.Percentage.HasValue)
            {
                _Writer.WriteElementString("CashDiscountPercent", _Percent(discount.Percentage.Value));
            }
            _WriteAmount("CashDiscountAmount", discount.ActualAmount, currency);
            _Writer.WriteEndElement();
        }
    } // !_WritePaymentTerms()


    private void _WritePaymentInfo()
    {
        var means = _Descriptor.PaymentMeans;
        if (!string.IsNullOrWhiteSpace(means?.FinancialCard?.Id))
        {
            _Writer.WriteStartElement("PaymentCardInfo");
            _WriteText("PrimaryAccountNumber", means.FinancialCard.Id, 19);
            _WriteOptional("CardHolderName", means.FinancialCard.CardholderName, 70);
            _Writer.WriteEndElement();
        }
        var debtorAccount = _Descriptor.DebitorBankAccounts.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID));
        if (!string.IsNullOrWhiteSpace(means?.SEPAMandateReference) || !string.IsNullOrWhiteSpace(means?.SEPACreditorIdentifier) || ((means?.TypeCode == PaymentMeansTypeCodes.SEPADirectDebit) && (debtorAccount != null)))
        {
            _Writer.WriteStartElement("DirectDebitInfo");
            _WriteOptional("MandateReference", means.SEPAMandateReference, 35);
            _WriteOptional("CreditorIdentifier", means.SEPACreditorIdentifier, 35);
            if (debtorAccount != null)
            {
                _WriteAccountID("DebitedAccountID", debtorAccount);
            }
            _Writer.WriteEndElement();
        }
    } // !_WritePaymentInfo()


    private void _WriteRows()
    {
        var currency = _Descriptor.Currency.EnumToString();
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            var net = line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice);
            _Writer.WriteStartElement("InvoiceRow");
            _WriteOptional("ArticleIdentifier", line.SellerAssignedID, 70);
            _WriteOptional("ArticleName", !string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description, 100);
            if (!string.IsNullOrWhiteSpace(line.Name) && !string.IsNullOrWhiteSpace(line.Description) && (line.Description != line.Name))
            {
                _WriteOptional("ArticleDescription", line.Description, 512);
            }
            _WriteOptional("BuyerArticleIdentifier", line.BuyerAssignedID, 70);
            if (!string.IsNullOrWhiteSpace(line.GlobalID?.ID))
            {
                _Writer.WriteStartElement("EanCode");
                if (line.GlobalID.SchemeID.HasValue && Regex.IsMatch(line.GlobalID.SchemeID.Value.EnumToString(), "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
                {
                    _Writer.WriteAttributeString("SchemeID", line.GlobalID.SchemeID.Value.EnumToString());
                }
                _Writer.WriteString(_Truncate(line.GlobalID.ID, 35));
                _Writer.WriteEndElement();
            }
            var unit = (line.UnitCode ?? QuantityCodes.C62).EnumToString();
            _WriteQuantity("InvoicedQuantity", _Sign * line.BilledQuantity, unit);
            if (line.BillingPeriodStart.HasValue)
            {
                _WriteDate("StartDate", line.BillingPeriodStart);
            }
            if (line.BillingPeriodEnd.HasValue)
            {
                _WriteDate("EndDate", line.BillingPeriodEnd);
            }
            if (line.GrossUnitPrice.HasValue)
            {
                _WriteUnitAmount("UnitPriceAmount", line.GrossUnitPrice.Value, currency);
            }
            _WriteUnitAmount("UnitPriceNetAmount", line.NetUnitPrice, currency);
            if (line.NetQuantity.HasValue && (line.NetQuantity.Value != 1m))
            {
                _WriteQuantity("UnitPriceBaseQuantity", line.NetQuantity.Value, unit);
            }
            var order = line.BuyerOrderReferencedDocument;
            _WriteOptional("RowIdentifier", order?.ID, 35);
            _WriteOptional("RowOrderPositionIdentifier", order?.LineID, 35);
            if (!string.IsNullOrWhiteSpace(order?.ID) && order.IssueDateTime.HasValue)
            {
                _WriteDate("RowIdentifierDate", order.IssueDateTime);
            }
            _WriteOptional("RowPositionIdentifier", line.AssociatedDocument?.LineID, 35);
            foreach (var note in line.AssociatedDocument?.Notes ?? [])
            {
                foreach (var text in _Chunks(note.Content, 512))
                {
                    _Writer.WriteElementString("RowFreeText", text);
                }
            }

            var allowances = line.SpecifiedTradeAllowanceCharges.Where(c => !c.ChargeIndicator).ToList();
            for (int i = 0; i < allowances.Count; i++)
            {
                if (i > 0)
                {
                    _Writer.WriteStartElement("RowProgressiveDiscountDetails");
                }
                _WriteRowAllowance(allowances[i], line, currency);
                if (i > 0)
                {
                    _Writer.WriteEndElement();
                }
            }
            foreach (var charge in line.SpecifiedTradeAllowanceCharges.Where(c => c.ChargeIndicator))
            {
                _Writer.WriteStartElement("RowChargeDetails");
                _WriteOptional("ReasonText", charge.Reason, 70);
                if ((charge as TradeCharge)?.ReasonCode is { } code)
                {
                    _Writer.WriteElementString("ReasonCode", code.EnumToString());
                }
                if (charge.ChargePercentage.HasValue)
                {
                    _Writer.WriteElementString("Percent", _Percent(charge.ChargePercentage.Value));
                }
                _WriteAmount("Amount", charge.ActualAmount, currency);
                _WriteAmount("BaseAmount", charge.BasisAmount, currency);
                _Writer.WriteEndElement();
            }

            _Writer.WriteElementString("RowVatRatePercent", _Percent(line.TaxPercent));
            _Writer.WriteElementString("RowVatCode", (line.TaxCategoryCode ?? TaxCategoryCodes.S).EnumToString());
            _WriteAmount("RowVatExcludedAmount", net, currency);
            _Writer.WriteEndElement(); // !InvoiceRow
        }
    } // !_WriteRows()


    private void _WriteRowAllowance(AbstractTradeAllowanceCharge allowance, TradeLineItem line, string currency)
    {
        if (allowance.ChargePercentage.HasValue)
        {
            _Writer.WriteElementString("RowDiscountPercent", _Percent(allowance.ChargePercentage.Value));
        }
        _WriteAmount("RowDiscountAmount", allowance.ActualAmount, currency);
        _WriteAmount("RowDiscountBaseAmount", allowance.BasisAmount ?? (line.BilledQuantity * line.NetUnitPrice), currency);
        if ((allowance as TradeAllowance)?.ReasonCode is { } code)
        {
            _Writer.WriteElementString("RowDiscountTypeCode", code.EnumToString());
        }
        _WriteOptional("RowDiscountTypeText", allowance.Reason, 35);
    } // !_WriteRowAllowance()


    private void _WriteEpiDetails()
    {
        var d = _Descriptor;
        var account = d.CreditorBankAccounts.First(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID));
        var reference = d.PaymentReference?.Replace(" ", string.Empty);
        var dueDate = d.GetTradePaymentTerms().FirstOrDefault(t => t.DueDate.HasValue)?.DueDate ?? d.InvoiceDate;

        _Writer.WriteStartElement("EpiDetails");
        _Writer.WriteStartElement("EpiIdentificationDetails");
        _WriteDate("EpiDate", d.InvoiceDate);
        _Writer.WriteElementString("EpiReference", (reference?.Length <= 35) && Regex.IsMatch(reference, "^[A-Za-z0-9._:-]*$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? reference : string.Empty);
        _Writer.WriteEndElement(); // !EpiIdentificationDetails

        _Writer.WriteStartElement("EpiPartyDetails");
        _Writer.WriteStartElement("EpiBfiPartyDetails");
        if (!string.IsNullOrWhiteSpace(account.BIC) && (account.BIC.Trim().Length >= 8))
        {
            _Writer.WriteStartElement("EpiBfiIdentifier");
            _Writer.WriteAttributeString("IdentificationSchemeName", "BIC");
            _Writer.WriteString(account.BIC.Trim());
            _Writer.WriteEndElement();
        }
        _WriteOptional("EpiBfiName", account.BankName, 35);
        _Writer.WriteEndElement(); // !EpiBfiPartyDetails
        _Writer.WriteStartElement("EpiBeneficiaryPartyDetails");
        _WriteOptional("EpiNameAddressDetails", (account.Name?.Trim().Length ?? 0) >= 2 ? account.Name : d.Seller.Name, 35, 2);
        var businessID = _PartyIdentifier(d.Seller, d.SellerTaxRegistration?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No);
        if ((businessID != null) && Regex.IsMatch(businessID, "^[A-Za-z0-9._:-]{8,11}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            _Writer.WriteElementString("EpiBei", businessID);
        }
        _WriteAccountID("EpiAccountID", account);
        _Writer.WriteEndElement(); // !EpiBeneficiaryPartyDetails
        _Writer.WriteEndElement(); // !EpiPartyDetails

        _Writer.WriteStartElement("EpiPaymentInstructionDetails");
        if (!string.IsNullOrEmpty(reference))
        {
            if (Regex.IsMatch(reference, "^[0-9]{2,20}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                _WriteReference(reference, "SPY");
            }
            else if (Regex.IsMatch(reference, "^RF[0-9]{2}[0-9A-Za-z]{1,21}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                _WriteReference(reference, "ISO");
            }
        }
        var payable = d.DuePayableAmount ?? (d.GrandTotalAmount.Value + (d.RoundingAmount ?? 0m) - (d.TotalPrepaidAmount ?? 0m));
        _Writer.WriteStartElement("EpiInstructedAmount");
        _Writer.WriteAttributeString("AmountCurrencyIdentifier", d.Currency.EnumToString());
        _Writer.WriteString(_Format(_Sign * payable, 2, 2));
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("EpiCharge");
        _Writer.WriteAttributeString("ChargeOption", "SHA");
        _Writer.WriteString("SHA");
        _Writer.WriteEndElement();
        _WriteDate("EpiDateOptionDate", dueDate);
        if (d.PaymentMeans?.TypeCode != null)
        {
            _Writer.WriteElementString("EpiPaymentMeansCode", d.PaymentMeans.TypeCode.Value.EnumToString());
        }
        _WriteOptional("EpiPaymentMeansText", d.PaymentMeans?.Information, 70);
        _Writer.WriteEndElement(); // !EpiPaymentInstructionDetails
        _Writer.WriteEndElement(); // !EpiDetails
    } // !_WriteEpiDetails()


    private void _WriteReference(string reference, string scheme)
    {
        _Writer.WriteStartElement("EpiRemittanceInfoIdentifier");
        _Writer.WriteAttributeString("IdentificationSchemeName", scheme);
        _Writer.WriteString(reference);
        _Writer.WriteEndElement();
    } // !_WriteReference()


    /// <summary>
    /// Business ID of a party: its legal organization id, else derived from a Finnish VAT ID
    /// </summary>
    private static string _PartyIdentifier(Party party, string vatID)
    {
        var legal = party?.SpecifiedLegalOrganization?.ID?.ID;
        return !string.IsNullOrWhiteSpace(legal) ? legal.Trim() : BusinessIDFromVatID(vatID);
    } // !_PartyIdentifier()


    private void _WritePartyIdentifier(string elementName, Party party, string vatID)
    {
        var id = _PartyIdentifier(party, vatID);
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }
        _Writer.WriteStartElement(elementName);
        var scheme = party.SpecifiedLegalOrganization?.ID?.SchemeID?.EnumToString();
        if (string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization?.ID?.ID))
        {
            scheme = GlobalIDSchemeIdentifiers.LyTunnus.EnumToString();
        }
        if ((scheme != null) && Regex.IsMatch(scheme, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            _Writer.WriteAttributeString("SchemeID", scheme);
        }
        _Writer.WriteString(_Truncate(id, 35));
        _Writer.WriteEndElement();
    } // !_WritePartyIdentifier()


    private void _WritePartyCode(string elementName, GlobalID id)
    {
        if (string.IsNullOrWhiteSpace(id?.ID))
        {
            return;
        }
        _Writer.WriteStartElement(elementName);
        var scheme = id.SchemeID?.EnumToString();
        if ((scheme != null) && Regex.IsMatch(scheme, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            _Writer.WriteAttributeString("SchemeID", scheme);
        }
        _Writer.WriteString(_Truncate(id.ID, 70));
        _Writer.WriteEndElement();
    } // !_WritePartyCode()


    private static bool _HasAddress(Party party) => !string.IsNullOrWhiteSpace(party?.Street) && ((party.City?.Trim().Length ?? 0) >= 2) && ((party.Postcode?.Trim().Length ?? 0) >= 2);


    private void _WriteAddress(string prefix, Party party)
    {
        if (!_HasAddress(party))
        {
            return;
        }
        _Writer.WriteStartElement(prefix + "PostalAddressDetails");
        var streets = _Chunks(party.Street, 35).Where(s => s.Length >= 2).Take(3).ToList();
        if (streets.Count == 0)
        {
            streets.Add(_Truncate(party.Street, 35).PadRight(2, '.'));
        }
        foreach (var street in streets)
        {
            _Writer.WriteElementString(prefix + "StreetName", street);
        }
        _WriteText(prefix + "TownName", party.City, 35);
        _WriteText(prefix + "PostCodeIdentifier", party.Postcode, 35);
        _WriteOptional(prefix + "CountrySubdivision", party.CountrySubdivisionName, 35, 2);
        if (party.Country.HasValue)
        {
            _Writer.WriteElementString("CountryCode", party.Country.Value.EnumToString());
        }
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteContact(string prefix, Contact contact)
    {
        if (contact == null)
        {
            return;
        }
        _WriteOptional(prefix + "ContactPersonName", contact.Name, 70);
        if (!string.IsNullOrWhiteSpace(contact.PhoneNo) || !string.IsNullOrWhiteSpace(contact.EmailAddress))
        {
            _Writer.WriteStartElement(prefix + "CommunicationDetails");
            _WriteOptional(prefix + "PhoneNumberIdentifier", contact.PhoneNo, 35);
            _WriteOptional(prefix + "EmailaddressIdentifier", contact.EmailAddress, 70);
            _Writer.WriteEndElement();
        }
    } // !_WriteContact()


    private void _WriteAccountID(string elementName, BankAccount account)
    {
        var iban = !string.IsNullOrWhiteSpace(account.IBAN);
        _Writer.WriteStartElement(elementName);
        _Writer.WriteAttributeString("IdentificationSchemeName", iban ? "IBAN" : "BBAN");
        _Writer.WriteString(_Truncate((iban ? account.IBAN : account.ID).Replace(" ", string.Empty), 34));
        _Writer.WriteEndElement();
    } // !_WriteAccountID()


    private void _WriteDate(string elementName, DateTime? date)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteAttributeString("Format", "CCYYMMDD");
        _Writer.WriteString(date.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_WriteDate()


    private void _WriteAmount(string elementName, decimal? value, string currency)
    {
        if (!value.HasValue)
        {
            return;
        }
        _Writer.WriteStartElement(elementName);
        _Writer.WriteAttributeString("AmountCurrencyIdentifier", currency);
        _Writer.WriteString(_Format(_Sign * value.Value, 2, 2));
        _Writer.WriteEndElement();
    } // !_WriteAmount()


    private void _WriteUnitAmount(string elementName, decimal value, string currency)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteAttributeString("AmountCurrencyIdentifier", currency);
        _Writer.WriteString(_Format(value, 2, 5));
        _Writer.WriteEndElement();
    } // !_WriteUnitAmount()


    private void _WriteQuantity(string elementName, decimal value, string unit)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteAttributeString("QuantityUnitCodeUN", unit);
        _Writer.WriteString(_Format(value, 0, 4));
        _Writer.WriteEndElement();
    } // !_WriteQuantity()


    private void _WriteText(string elementName, string value, int maxLength) => _Writer.WriteElementString(elementName, _Truncate(value, maxLength));


    private void _WriteOptional(string elementName, string value, int maxLength, int minLength = 1)
    {
        if (string.IsNullOrWhiteSpace(value) || (value.Trim().Length < minLength))
        {
            return;
        }
        _WriteText(elementName, value, maxLength);
    } // !_WriteOptional()


    private static string _Truncate(string value, int maxLength)
    {
        var text = Regex.Replace(value ?? string.Empty, "\\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
        return text.Length > maxLength ? text.Substring(0, maxLength) : text;
    } // !_Truncate()


    /// <summary>
    /// Splits a text into parts of at most the given length
    /// </summary>
    private static IEnumerable<string> _Chunks(string value, int maxLength)
    {
        var text = Regex.Replace(value ?? string.Empty, "\\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
        for (int i = 0; i < text.Length; i += maxLength)
        {
            var chunk = text.Substring(i, Math.Min(maxLength, text.Length - i)).Trim();
            if (chunk.Length > 0)
            {
                yield return chunk;
            }
        }
    } // !_Chunks()


    /// <summary>
    /// Finvoice decimal format with comma as decimal separator
    /// </summary>
    private static string _Format(decimal value, int minDecimals, int maxDecimals)
    {
        var format = "0" + (maxDecimals > 0 ? "." + new string('0', minDecimals) + new string('#', maxDecimals - minDecimals) : string.Empty);
        return Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero).ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
    } // !_Format()


    private static string _Percent(decimal value) => _Format(Math.Abs(value), 0, 3);
} // !InvoiceDescriptorFinvoiceWriter
