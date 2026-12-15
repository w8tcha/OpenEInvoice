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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenEInvoice;

internal class InvoiceDescriptor1Writer : IInvoiceDescriptorWriter
{
    private ProfileAwareXmlTextWriter _Writer;
    private InvoiceDescriptor _Descriptor;


    public InvoiceDescriptor1Writer()
    {
        _Namespaces = new Dictionary<string, string>
        {
            { "xsi", "http://www.w3.org/2001/XMLSchema-instance" },
            { "rsm", "urn:ferd:CrossIndustryDocument:invoice:1p0" },
            { "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12" },
            { "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:15" }
        };
    } // !InvoiceDescriptor1Writer()


    /// <summary>
    /// Saves the given invoice to the given stream.
    /// Make sure that the stream is open and writeable. Otherwise, an IllegalStreamException will be thron.
    /// </summary>
    /// <param name="descriptor">The invoice object that should be saved</param>
    /// <param name="stream">The target stream for saving the invoice</param>
    /// <param name="format">Format of the target file</param>
    /// <param name="options">Optional `InvoiceFormatOptions` for custom formatting of invoice file</param>
    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format == ZUGFeRDFormats.UBL)
        {
            throw new UnsupportedException("UBL format is not supported for ZUGFeRD 1");
        }

        // validate data
        if ((descriptor.Profile == Profile.BasicWL) || (descriptor.Profile == Profile.Minimum))
        {
            throw new UnsupportedException("Invalid profile used for ZUGFeRD 1.x invoice.");
        }

        // write data
        var streamPosition = stream.Position;

        _Descriptor = descriptor;
        _Writer = new ProfileAwareXmlTextWriter(stream, descriptor.Profile, options?.AutomaticallyCleanInvalidCharacters ?? false);
        _Writer.SetNamespaces(_Namespaces);
        _Writer.WriteStartDocument();
        _WriteHeaderComments(_Writer, options);

        #region Kopfbereich
        _Writer.WriteStartElement("rsm", "CrossIndustryDocument");
        _Writer.WriteAttributeString("xmlns", "xsi", "http://www.w3.org/2001/XMLSchema-instance");
        _Writer.WriteAttributeString("xmlns", "rsm", "urn:ferd:CrossIndustryDocument:invoice:1p0");
        _Writer.WriteAttributeString("xmlns", "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12");
        _Writer.WriteAttributeString("xmlns", "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:15");
        #endregion

        #region SpecifiedExchangedDocumentContext
        _Writer.WriteStartElement("rsm", "SpecifiedExchangedDocumentContext");
        _Writer.WriteStartElement("ram", "TestIndicator");
        _Writer.WriteElementString("udt", "Indicator", _Descriptor.IsTest ? "true" : "false");
        _Writer.WriteEndElement(); // !ram:TestIndicator

        if (!string.IsNullOrWhiteSpace(_Descriptor.BusinessProcess))
        {
            _Writer.WriteStartElement("ram", "BusinessProcessSpecifiedDocumentContextParameter", Profile.Extended);
            _Writer.WriteElementString("ram", "ID", _Descriptor.BusinessProcess, Profile.Extended);
            _Writer.WriteEndElement(); // !ram:BusinessProcessSpecifiedDocumentContextParameter
        }

        _Writer.WriteStartElement("ram", "GuidelineSpecifiedDocumentContextParameter");
        _Writer.WriteElementString("ram", "ID", _Descriptor.Profile.EnumToString(ZUGFeRDVersion.Version1));
        _Writer.WriteEndElement(); // !ram:GuidelineSpecifiedDocumentContextParameter
        _Writer.WriteEndElement(); // !rsm:SpecifiedExchangedDocumentContext

        _Writer.WriteStartElement("rsm", "HeaderExchangedDocument");
        _Writer.WriteElementString("ram", "ID", _Descriptor.InvoiceNo);
        _Writer.WriteElementString("ram", "Name", _Descriptor.Name);
        _Writer.WriteElementString("ram", "TypeCode",
            $"{_Descriptor.Type.EnumToString<InvoiceType>()}"); //Code for the invoice type

        if (_Descriptor.InvoiceDate.HasValue)
        {
            _Writer.WriteStartElement("ram", "IssueDateTime");
            _Writer.WriteStartElement("udt", "DateTimeString");
            _Writer.WriteAttributeString("format", "102");
            _Writer.WriteValue(_formatDate(_Descriptor.InvoiceDate.Value));
            _Writer.WriteEndElement(); // !udt:DateTimeString
            _Writer.WriteEndElement(); // !IssueDateTime
        }
        _writeNotes(_Writer, _Descriptor.Notes);
        _Writer.WriteEndElement(); // !rsm:HeaderExchangedDocument
        #endregion

        #region SpecifiedSupplyChainTradeTransaction
        _Writer.WriteStartElement("rsm", "SpecifiedSupplyChainTradeTransaction");

        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeAgreementComment);
        _Writer.WriteStartElement("ram", "ApplicableSupplyChainTradeAgreement");
        if (!string.IsNullOrWhiteSpace(_Descriptor.ReferenceOrderNo))
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerReferenceComment);
            _Writer.WriteElementString("ram", "BuyerReference", _Descriptor.ReferenceOrderNo);
        }

        _WriteComment(_Writer, options, InvoiceCommentConstants.SellerTradePartyComment);
        _writeOptionalParty(_Writer, "ram", "SellerTradeParty", _Descriptor.Seller, _Descriptor.SellerContact, TaxRegistrations: _Descriptor.SellerTaxRegistration);
        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerTradePartyComment);
        _writeOptionalParty(_Writer, "ram", "BuyerTradeParty", _Descriptor.Buyer, _Descriptor.BuyerContact, TaxRegistrations: _Descriptor.BuyerTaxRegistration);

        if (!string.IsNullOrWhiteSpace(_Descriptor.OrderNo))
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerOrderReferencedDocumentComment);
            _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument");
            if (_Descriptor.OrderDate.HasValue)
            {
                _Writer.WriteStartElement("ram", "IssueDateTime");
                _Writer.WriteValue(_formatDate(_Descriptor.OrderDate.Value, false));
                _Writer.WriteEndElement(); // !IssueDateTime()
            }

            _Writer.WriteElementString("ram", "ID", _Descriptor.OrderNo);
            _Writer.WriteEndElement(); // !BuyerOrderReferencedDocument
        }


        foreach (var document in _Descriptor.AdditionalReferencedDocuments)
        {
            _Writer.WriteStartElement("ram", "AdditionalReferencedDocument");
            if (document.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "IssueDateTime");
                _Writer.WriteValue(_formatDate(document.IssueDateTime.Value, false));
                _Writer.WriteEndElement(); // !IssueDateTime()
            }

            // The ZUGFeRD 1.0 code list for TypeCode is UNTDID 1153 (modelled as ReferenceTypeCode),
            // so a reference type code without a document type code is written as TypeCode
            var writeReferenceTypeCodeAsTypeCode = !document.TypeCode.HasValue && document.ReferenceTypeCode.HasValue;
            if (document.TypeCode.HasValue)
            {
                _Writer.WriteElementString("ram", "TypeCode", document.TypeCode.Value.EnumToString());
            }
            else if (writeReferenceTypeCodeAsTypeCode)
            {
                _Writer.WriteElementString("ram", "TypeCode", document.ReferenceTypeCode.Value.EnumToString());
            }

            // ReferencedDocumentType order: IssueDateTime, LineID, TypeCode, ID, ReferenceTypeCode
            _Writer.WriteElementString("ram", "ID", document.ID);

            if (document.ReferenceTypeCode.HasValue && !writeReferenceTypeCodeAsTypeCode)
            {
                _Writer.WriteElementString("ram", "ReferenceTypeCode", document.ReferenceTypeCode.Value.EnumToString());
            }

            _Writer.WriteEndElement(); // !ram:AdditionalReferencedDocument
        } // !foreach(document)

        _Writer.WriteEndElement(); // !ApplicableSupplyChainTradeAgreement

        _Writer.WriteStartElement("ram", "ApplicableSupplyChainTradeDelivery", forceWrite: true); // mandatory element, written even if empty

        //RelatedSupplyChainConsignment --> SpecifiedLogisticsTransportMovement --> ModeCode // Only in extended profile
        if (_Descriptor.TransportMode != null)
        {
            _Writer.WriteStartElement("ram", "RelatedSupplyChainConsignment", Profile.Extended); // BG-X-24
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsTransportMovement", Profile.Extended); // BT-X-152-00
            _Writer.WriteElementString("ram", "ModeCode", _Descriptor.TransportMode.EnumToString<TransportModeCodes>()); // BT-X-152
            _Writer.WriteEndElement(); // !ram:SpecifiedLogisticsTransportMovement 
            _Writer.WriteEndElement(); // !ram:RelatedSupplyChainConsignment
        }

        if (_Descriptor.Profile == Profile.Extended)
        {
            _writeOptionalParty(_Writer, "ram", "ShipToTradeParty", _Descriptor.ShipTo, _Descriptor.ShipToContact);
            _writeOptionalParty(_Writer, "ram", "ShipFromTradeParty", _Descriptor.ShipFrom);
        }

        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeDeliveryComment);
        if (_Descriptor.ActualDeliveryDate.HasValue)
        {
            _Writer.WriteStartElement("ram", "ActualDeliverySupplyChainEvent");
            _Writer.WriteStartElement("ram", "OccurrenceDateTime");
            _Writer.WriteStartElement("udt", "DateTimeString");
            _Writer.WriteAttributeString("format", "102");
            _Writer.WriteValue(_formatDate(_Descriptor.ActualDeliveryDate.Value));
            _Writer.WriteEndElement(); // !udt:DateTimeString
            _Writer.WriteEndElement(); // !OccurrenceDateTime()
            _Writer.WriteEndElement(); // !ActualDeliverySupplyChainEvent
        }

        if (_Descriptor.DeliveryNoteReferencedDocument != null)
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.DespatchAdviceReferencedDocumentComment);
            _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument");

            if (_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "IssueDateTime");
                _Writer.WriteValue(_formatDate(_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.Value, false));
                _Writer.WriteEndElement(); // !IssueDateTime
            }

            _Writer.WriteElementString("ram", "ID", _Descriptor.DeliveryNoteReferencedDocument.ID);
            _Writer.WriteEndElement(); // !DeliveryNoteReferencedDocument
        }

        _Writer.WriteEndElement(); // !ApplicableSupplyChainTradeDelivery

        _Writer.WriteStartElement("ram", "ApplicableSupplyChainTradeSettlement");
        _Writer.WriteOptionalElementString("ram", "PaymentReference", _Descriptor.PaymentReference); // first child of SupplyChainTradeSettlementType
        _Writer.WriteElementString("ram", "InvoiceCurrencyCode", _Descriptor.Currency.EnumToString());

        if (_Descriptor.Profile != Profile.Basic)
        {
            _writeOptionalParty(_Writer, "ram", "InvoiceeTradeParty", _Descriptor.Invoicee);
        }
        if (_Descriptor.Profile == Profile.Extended)
        {
            _writeOptionalParty(_Writer, "ram", "PayeeTradeParty", _Descriptor.Payee);
        }

        if (!_Descriptor.AnyCreditorFinancialAccount() && ! _Descriptor.AnyDebitorFinancialAccount())
        {
            if (_Descriptor.PaymentMeans != null)
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information);

                    if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPACreditorIdentifier) && !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPAMandateReference))
                    {
                        _Writer.WriteStartElement("ram", "ID");
                        _Writer.WriteAttributeString("schemeAgencyID", _Descriptor.PaymentMeans.SEPACreditorIdentifier);
                        _Writer.WriteValue(_Descriptor.PaymentMeans.SEPAMandateReference);
                        _Writer.WriteEndElement(); // !ram:ID
                    }
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }
        else
        {
            foreach (var creditorBankAccount in _Descriptor.GetCreditorFinancialAccounts())
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information);

                    if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPACreditorIdentifier) && !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPAMandateReference))
                    {
                        _Writer.WriteStartElement("ram", "ID");
                        _Writer.WriteAttributeString("schemeAgencyID", _Descriptor.PaymentMeans.SEPACreditorIdentifier);
                        _Writer.WriteValue(_Descriptor.PaymentMeans.SEPAMandateReference);
                        _Writer.WriteEndElement(); // !ram:ID
                    }
                }

                _Writer.WriteStartElement("ram", "PayeePartyCreditorFinancialAccount");
                _Writer.WriteElementString("ram", "IBANID", creditorBankAccount.IBAN);
                if (!string.IsNullOrWhiteSpace(creditorBankAccount.Name))
                {
                    _Writer.WriteOptionalElementString("ram", "AccountName", creditorBankAccount.Name);
                }
                _Writer.WriteOptionalElementString("ram", "ProprietaryID", creditorBankAccount.ID);
                _Writer.WriteEndElement(); // !PayeePartyCreditorFinancialAccount

                if (!string.IsNullOrWhiteSpace(creditorBankAccount.BIC) || !string.IsNullOrWhiteSpace(creditorBankAccount.Bankleitzahl) || !string.IsNullOrWhiteSpace(creditorBankAccount.BankName))
                {
                    _Writer.WriteStartElement("ram", "PayeeSpecifiedCreditorFinancialInstitution");
                    _Writer.WriteOptionalElementString("ram", "BICID", creditorBankAccount.BIC);
                    _Writer.WriteOptionalElementString("ram", "GermanBankleitzahlID", creditorBankAccount.Bankleitzahl);
                    _Writer.WriteOptionalElementString("ram", "Name", creditorBankAccount.BankName);
                    _Writer.WriteEndElement(); // !PayeeSpecifiedCreditorFinancialInstitution
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }

            foreach (var debitorBankAccount in _Descriptor.GetDebitorFinancialAccounts())
            {
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information);

                    if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPACreditorIdentifier) && !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.SEPAMandateReference))
                    {
                        _Writer.WriteStartElement("ram", "ID");
                        _Writer.WriteAttributeString("schemeAgencyID", _Descriptor.PaymentMeans.SEPACreditorIdentifier);
                        _Writer.WriteValue(_Descriptor.PaymentMeans.SEPAMandateReference);
                        _Writer.WriteEndElement(); // !ram:ID
                    }
                }

                _Writer.WriteStartElement("ram", "PayerPartyDebtorFinancialAccount");
                _Writer.WriteElementString("ram", "IBANID", debitorBankAccount.IBAN);
                _Writer.WriteOptionalElementString("ram", "ProprietaryID", debitorBankAccount.ID);
                _Writer.WriteEndElement(); // !PayerPartyDebtorFinancialAccount

                if (!string.IsNullOrWhiteSpace(debitorBankAccount.BIC) || !string.IsNullOrWhiteSpace(debitorBankAccount.Bankleitzahl) || !string.IsNullOrWhiteSpace(debitorBankAccount.BankName))
                {
                    _Writer.WriteStartElement("ram", "PayerSpecifiedDebtorFinancialInstitution");
                    _Writer.WriteOptionalElementString("ram", "BICID", debitorBankAccount.BIC);
                    _Writer.WriteOptionalElementString("ram", "GermanBankleitzahlID", debitorBankAccount.Bankleitzahl);
                    _Writer.WriteOptionalElementString("ram", "Name", debitorBankAccount.BankName);
                    _Writer.WriteEndElement(); // !PayerSpecifiedDebtorFinancialInstitution
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }

        _writeOptionalTaxes(_Writer, options);

        // header billing period, after ApplicableTradeTax; the 1.0 schematron requires both dates
        if (_Descriptor.BillingPeriodStart.HasValue && _Descriptor.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", Profile.Comfort | Profile.Extended);
            _Writer.WriteStartElement("ram", "StartDateTime");
            _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(_Descriptor.BillingPeriodStart.Value));
            _Writer.WriteEndElement(); // !StartDateTime
            _Writer.WriteStartElement("ram", "EndDateTime");
            _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(_Descriptor.BillingPeriodEnd.Value));
            _Writer.WriteEndElement(); // !EndDateTime
            _Writer.WriteEndElement(); // !BillingSpecifiedPeriod
        }

        foreach (var tradeAllowance in _Descriptor.GetTradeAllowances())
        {
            _WriteDocumentLevelSpecifiedTradeAllowanceCharge(tradeAllowance);
        }

        foreach (var tradeCharge in _Descriptor.GetTradeCharges())
        {
            _WriteDocumentLevelSpecifiedTradeAllowanceCharge(tradeCharge);
        }

        foreach (var serviceCharge in _Descriptor.GetLogisticsServiceCharges())
        {
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsServiceCharge");
            _Writer.WriteOptionalElementString("ram", "Description", serviceCharge.Description, Profile.Comfort | Profile.Extended);
            _Writer.WriteStartElement("ram", "AppliedAmount", Profile.Comfort | Profile.Extended);
            _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatDecimal(serviceCharge.Amount));
            _Writer.WriteEndElement(); // !ram:AppliedAmount
            if (serviceCharge.Tax != null)
            {
                _Writer.WriteStartElement("ram", "AppliedTradeTax");

                if (serviceCharge.Tax.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", serviceCharge.Tax.TypeCode.EnumToString(), Profile.Comfort | Profile.Extended);
                }

                if (serviceCharge.Tax.CategoryCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "CategoryCode", serviceCharge.Tax.CategoryCode.EnumToString(), Profile.Comfort | Profile.Extended);
                }
                    
                _Writer.WriteElementString("ram", "ApplicablePercent", _formatDecimal(serviceCharge.Tax.Percent), Profile.Comfort | Profile.Extended);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }

        //  The cardinality depends on the profile.
        switch (_Descriptor.Profile)
        {
            case Profile.Unknown:
            case Profile.Minimum:
                break;
            case Profile.Extended:
                foreach (var paymentTerms in _Descriptor.GetTradePaymentTerms())
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    _Writer.WriteOptionalElementString("ram", "Description", paymentTerms.Description);
                    if (paymentTerms.DueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime");
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(paymentTerms.DueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }
                    // ZUGFeRD 1.0 has no DirectDebitMandateID, the mandate is written to SpecifiedTradeSettlementPaymentMeans/ID
                    if (paymentTerms.PaymentTermsType.HasValue)
                    {
                        if (paymentTerms.PaymentTermsType == PaymentTermsType.Skonto)
                        {
                            _Writer.WriteStartElement("ram", "ApplicableTradePaymentDiscountTerms");
                            _writeOptionalDueDays(paymentTerms.DueDays);
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualDiscountAmount", paymentTerms.ActualAmount);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentDiscountTerms
                        }
                        if (paymentTerms.PaymentTermsType == PaymentTermsType.Verzug)
                        {
                            _Writer.WriteStartElement("ram", "ApplicableTradePaymentPenaltyTerms");
                            _writeOptionalDueDays(paymentTerms.DueDays);
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualPenaltyAmount", paymentTerms.ActualAmount);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentPenaltyTerms
                        }
                    }
                    _Writer.WriteEndElement();
                }
                break;
            default:
                if (_Descriptor.GetTradePaymentTerms().Count > 0)
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    var sbPaymentNotes = new StringBuilder();
                    DateTime? dueDate = null;
                    foreach (var paymentTerms in _Descriptor.GetTradePaymentTerms())
                    {
                        sbPaymentNotes.AppendLine(paymentTerms.Description);
                        dueDate ??= paymentTerms.DueDate;
                    }
                    _Writer.WriteOptionalElementString("ram", "Description", sbPaymentNotes.ToString().TrimEnd());
                    if (dueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime");
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(dueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }
                    _Writer.WriteEndElement();
                }
                break;
        }

        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementHeaderMonetarySummationComment);
        _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementMonetarySummation");
        _writeOptionalAmount(_Writer, "ram", "LineTotalAmount", _Descriptor.LineTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "ChargeTotalAmount", _Descriptor.ChargeTotalAmount ?? 0m); // must occur exactly 1 time
        _writeOptionalAmount(_Writer, "ram", "AllowanceTotalAmount", _Descriptor.AllowanceTotalAmount ?? 0m); // must occur exactly 1 time
        _writeOptionalAmount(_Writer, "ram", "TaxBasisTotalAmount", _Descriptor.TaxBasisAmount);
        _writeOptionalAmount(_Writer, "ram", "TaxTotalAmount", _Descriptor.TaxTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "GrandTotalAmount", _Descriptor.GrandTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "TotalPrepaidAmount", _Descriptor.TotalPrepaidAmount);
        _writeOptionalAmount(_Writer, "ram", "DuePayableAmount", _Descriptor.DuePayableAmount);
        _Writer.WriteEndElement(); // !ram:SpecifiedTradeSettlementMonetarySummation

        _Writer.WriteEndElement(); // !ram:ApplicableSupplyChainTradeSettlement

        foreach (var tradeLineItem in _Descriptor.GetTradeLineItems())
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.IncludedSupplyChainTradeLineItemComment);
            _Writer.WriteStartElement("ram", "IncludedSupplyChainTradeLineItem");

            if (tradeLineItem.AssociatedDocument != null)
            {
                _Writer.WriteStartElement("ram", "AssociatedDocumentLineDocument");
                _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.AssociatedDocument.LineID);
                _writeNotes(_Writer, tradeLineItem.AssociatedDocument.Notes);
                _Writer.WriteEndElement(); // ram:AssociatedDocumentLineDocument
            }

            // is this a comment line?
            if ((tradeLineItem.AssociatedDocument?.Notes.Count > 0) && (tradeLineItem.BilledQuantity == 0) && (string.IsNullOrWhiteSpace(tradeLineItem.Description)))
            {
                _Writer.WriteEndElement(); // !ram:IncludedSupplyChainTradeLineItemComment
                continue;
            }

            if (_Descriptor.Profile != Profile.Basic)
            {
                _Writer.WriteStartElement("ram", "SpecifiedSupplyChainTradeAgreement");

                if (tradeLineItem.BuyerOrderReferencedDocument != null)
                {
                    _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument");
                    if (tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "IssueDateTime");
                        _Writer.WriteValue(_formatDate(tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.Value, false));
                        _Writer.WriteEndElement(); // !ram:IssueDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.BuyerOrderReferencedDocument.LineID);
                    _Writer.WriteOptionalElementString("ram", "ID", tradeLineItem.BuyerOrderReferencedDocument.ID);
                    _Writer.WriteEndElement(); // !ram:BuyerOrderReferencedDocument
                }

                if (tradeLineItem.ContractReferencedDocument != null)
                {
                    _Writer.WriteStartElement("ram", "ContractReferencedDocument");
                    if (tradeLineItem.ContractReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "IssueDateTime");
                        _Writer.WriteValue(_formatDate(tradeLineItem.ContractReferencedDocument.IssueDateTime.Value, false));
                        _Writer.WriteEndElement(); // !ram:IssueDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.ContractReferencedDocument.LineID);
                    _Writer.WriteOptionalElementString("ram", "ID", tradeLineItem.ContractReferencedDocument.ID);
                    _Writer.WriteEndElement(); // !ram:ContractReferencedDocument
                }

                if (tradeLineItem.AdditionalReferencedDocuments != null)
                {
                    foreach (var document in tradeLineItem.AdditionalReferencedDocuments)
                    {
                        _Writer.WriteStartElement("ram", "AdditionalReferencedDocument");
                        if (document.IssueDateTime.HasValue)
                        {
                            _Writer.WriteStartElement("ram", "IssueDateTime");
                            _Writer.WriteValue(_formatDate(document.IssueDateTime.Value, false));
                            _Writer.WriteEndElement(); // !ram:IssueDateTime
                        }

                        _Writer.WriteElementString("ram", "LineID", $"{tradeLineItem.AssociatedDocument?.LineID}");
                        _Writer.WriteOptionalElementString("ram", "ID", document.ID);

                        if (document.ReferenceTypeCode.HasValue)
                        {
                            _Writer.WriteElementString("ram", "ReferenceTypeCode", document.ReferenceTypeCode.Value.EnumToString());
                        }

                        _Writer.WriteEndElement(); // !ram:AdditionalReferencedDocument
                    }
                }

                _Writer.WriteStartElement("ram", "GrossPriceProductTradePrice");
                _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.GrossUnitPrice, 2, 4, true);
                if (tradeLineItem.GrossQuantity.HasValue)
                {
                    _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.GrossQuantity.Value, 4));
                }

                foreach (var tradeAllowanceCharge in tradeLineItem.GetTradeAllowanceCharges())
                {
                    _Writer.WriteStartElement("ram", "AppliedTradeAllowanceCharge");

                    _Writer.WriteStartElement("ram", "ChargeIndicator", Profile.Comfort | Profile.Extended);
                    _Writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");
                    _Writer.WriteEndElement(); // !ram:ChargeIndicator

                    if (tradeAllowanceCharge.ChargePercentage.HasValue)
                    {
                        // udt:PercentType, no currencyID
                        _Writer.WriteElementString("ram", "CalculationPercent", _formatDecimal(tradeAllowanceCharge.ChargePercentage.Value), Profile.Comfort | Profile.Extended);
                    }

                    if (tradeAllowanceCharge.BasisAmount.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "BasisAmount", Profile.Extended);
                        _Writer.WriteAttributeString("currencyID", tradeAllowanceCharge.Currency.EnumToString());
                        _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.BasisAmount.Value, 4));
                        _Writer.WriteEndElement();
                    }
                    _Writer.WriteStartElement("ram", "ActualAmount", Profile.Comfort | Profile.Extended);
                    _Writer.WriteAttributeString("currencyID", tradeAllowanceCharge.Currency.EnumToString());
                    _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ActualAmount, 4));
                    _Writer.WriteEndElement();

                    _Writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason, Profile.Comfort | Profile.Extended);

                    _Writer.WriteEndElement(); // !AppliedTradeAllowanceCharge
                }

                _Writer.WriteEndElement(); // ram:GrossPriceProductTradePrice

                _WriteComment(_Writer, options, InvoiceCommentConstants.NetPriceProductTradePriceComment);
                _Writer.WriteStartElement("ram", "NetPriceProductTradePrice");
                _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.NetUnitPrice, 2, 4, true);

                if (tradeLineItem.NetQuantity.HasValue)
                {
                    _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.NetQuantity.Value, 4));
                }
                _Writer.WriteEndElement(); // ram:NetPriceProductTradePrice

                _Writer.WriteEndElement(); // !ram:SpecifiedSupplyChainTradeAgreement
            }

            if (_Descriptor.Profile != Profile.Basic)
            {
                _Writer.WriteStartElement("ram", "SpecifiedSupplyChainTradeDelivery");
                _writeElementWithAttribute(_Writer, "ram", "BilledQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.BilledQuantity, 4));

                if (tradeLineItem.ChargeFreeQuantity.HasValue && (_Descriptor.Profile == Profile.Extended))
                {
                    _writeQuantity(_Writer, "ChargeFreeQuantity", tradeLineItem.ChargeFreeQuantity.Value, tradeLineItem.ChargeFreeUnitCode);
                }

                if (tradeLineItem.PackageQuantity.HasValue && (_Descriptor.Profile == Profile.Extended))
                {
                    _writeQuantity(_Writer, "PackageQuantity", tradeLineItem.PackageQuantity.Value, tradeLineItem.PackageUnitCode, isPackageUnit: true);
                }

                if ((tradeLineItem.ShipTo != null) && (_Descriptor.Profile == Profile.Extended))
                {
                    _writeOptionalParty(_Writer, "ram", "ShipToTradeParty", tradeLineItem.ShipTo);
                }

                // SupplyChainTradeDeliveryType order: ..., ActualDeliverySupplyChainEvent, ..., DeliveryNoteReferencedDocument
                if (tradeLineItem.ActualDeliveryDate.HasValue)
                {
                    _Writer.WriteStartElement("ram", "ActualDeliverySupplyChainEvent");
                    _Writer.WriteStartElement("ram", "OccurrenceDateTime");
                    _Writer.WriteStartElement("udt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(tradeLineItem.ActualDeliveryDate.Value));
                    _Writer.WriteEndElement(); // !udt:DateTimeString
                    _Writer.WriteEndElement(); // !OccurrenceDateTime()
                    _Writer.WriteEndElement(); // !ActualDeliverySupplyChainEvent
                }

                if (tradeLineItem.DeliveryNoteReferencedDocument != null)
                {
                    _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument");
                    if (tradeLineItem.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "IssueDateTime");
                        _Writer.WriteValue(_formatDate(tradeLineItem.DeliveryNoteReferencedDocument.IssueDateTime.Value, false));
                        _Writer.WriteEndElement(); // !ram:IssueDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.DeliveryNoteReferencedDocument.LineID);
                    _Writer.WriteOptionalElementString("ram", "ID", tradeLineItem.DeliveryNoteReferencedDocument.ID);
                    _Writer.WriteEndElement(); // !ram:DeliveryNoteReferencedDocument
                }

                _Writer.WriteEndElement(); // !ram:SpecifiedSupplyChainTradeDelivery
            }
            else
            {
                _Writer.WriteStartElement("ram", "SpecifiedSupplyChainTradeDelivery");
                _writeElementWithAttribute(_Writer, "ram", "BilledQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.BilledQuantity, 4));
                _Writer.WriteEndElement(); // !ram:SpecifiedSupplyChainTradeDelivery
            }

            _Writer.WriteStartElement("ram", "SpecifiedSupplyChainTradeSettlement");

            if (_Descriptor.Profile != Profile.Basic)
            {                    
                _Writer.WriteStartElement("ram", "ApplicableTradeTax");

                if (tradeLineItem.TaxType.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", tradeLineItem.TaxType.EnumToString());
                }

                if (tradeLineItem.TaxCategoryCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "CategoryCode", tradeLineItem.TaxCategoryCode.EnumToString());
                }
                    
                _Writer.WriteElementString("ram", "ApplicablePercent", _formatDecimal(tradeLineItem.TaxPercent));
                _Writer.WriteEndElement(); // !ram:ApplicableTradeTax
            }

            if (tradeLineItem.BillingPeriodStart.HasValue && tradeLineItem.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

                _Writer.WriteStartElement("ram", "StartDateTime");
                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(tradeLineItem.BillingPeriodStart.Value));
                _Writer.WriteEndElement(); // !StartDateTime


                _Writer.WriteStartElement("ram", "EndDateTime");
                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(tradeLineItem.BillingPeriodEnd.Value));
                _Writer.WriteEndElement(); // !EndDateTime

                _Writer.WriteEndElement(); // !BillingSpecifiedPeriod
            }

            _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementLineMonetarySummationComment);
            _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementMonetarySummation");

            decimal total;

            if (tradeLineItem.LineTotalAmount.HasValue)
            {
                total = tradeLineItem.LineTotalAmount.Value;
            }
            else
            {
                total = tradeLineItem.NetUnitPrice * tradeLineItem.BilledQuantity;
                if (tradeLineItem.NetQuantity.HasValue && (tradeLineItem.NetQuantity.Value != 0))
                {
                    total /= tradeLineItem.NetQuantity.Value;
                }
            }

            _writeElementWithAttribute(_Writer, "ram", "LineTotalAmount", "currencyID", _Descriptor.Currency.EnumToString(), _formatDecimal(total));
            _Writer.WriteEndElement(); // ram:SpecifiedTradeSettlementMonetarySummation
            _Writer.WriteEndElement(); // !ram:SpecifiedSupplyChainTradeSettlement

            _Writer.WriteStartElement("ram", "SpecifiedTradeProduct");
            if (tradeLineItem.GlobalID?.SchemeID != null && !string.IsNullOrWhiteSpace(tradeLineItem.GlobalID.ID))
            {
                _writeElementWithAttribute(_Writer, "ram", "GlobalID", "schemeID", tradeLineItem.GlobalID.SchemeID.Value.EnumToString(), tradeLineItem.GlobalID.ID);
            }

            _Writer.WriteOptionalElementString("ram", "SellerAssignedID", tradeLineItem.SellerAssignedID);
            _Writer.WriteOptionalElementString("ram", "BuyerAssignedID", tradeLineItem.BuyerAssignedID);
            _Writer.WriteOptionalElementString("ram", "Name", tradeLineItem.Name);
            _Writer.WriteOptionalElementString("ram", "Description", tradeLineItem.Description);

            // structured product details are only used in the Extended profile
            if (_Descriptor.Profile == Profile.Extended)
            {
                foreach (var productCharacteristic in tradeLineItem.ApplicableProductCharacteristics)
                {
                    _Writer.WriteStartElement("ram", "ApplicableProductCharacteristic");
                    _Writer.WriteOptionalElementString("ram", "Description", productCharacteristic.Description);
                    _Writer.WriteOptionalElementString("ram", "Value", productCharacteristic.Value);
                    _Writer.WriteEndElement(); // !ram:ApplicableProductCharacteristic
                }

                if (tradeLineItem.OriginTradeCountry.HasValue)
                {
                    _Writer.WriteStartElement("ram", "OriginTradeCountry");
                    _Writer.WriteElementString("ram", "ID", tradeLineItem.OriginTradeCountry.Value.EnumToString());
                    _Writer.WriteEndElement(); // !ram:OriginTradeCountry
                }

                foreach (var includedItem in tradeLineItem.IncludedReferencedProducts)
                {
                    _Writer.WriteStartElement("ram", "IncludedReferencedProduct");
                    if (includedItem.GlobalID?.SchemeID != null && !string.IsNullOrWhiteSpace(includedItem.GlobalID.ID))
                    {
                        _writeElementWithAttribute(_Writer, "ram", "GlobalID", "schemeID", includedItem.GlobalID.SchemeID.Value.EnumToString(), includedItem.GlobalID.ID);
                    }

                    _Writer.WriteOptionalElementString("ram", "SellerAssignedID", includedItem.SellerAssignedID);
                    _Writer.WriteOptionalElementString("ram", "BuyerAssignedID", includedItem.BuyerAssignedID);
                    _Writer.WriteOptionalElementString("ram", "Name", includedItem.Name);
                    _Writer.WriteOptionalElementString("ram", "Description", includedItem.Description);
                    if (includedItem.UnitQuantity.HasValue)
                    {
                        _writeQuantity(_Writer, "UnitQuantity", includedItem.UnitQuantity.Value, includedItem.UnitCode);
                    }
                    _Writer.WriteEndElement(); // !ram:IncludedReferencedProduct
                }
            }

            _Writer.WriteEndElement(); // !ram:SpecifiedTradeProduct
            _Writer.WriteEndElement(); // !ram:IncludedSupplyChainTradeLineItemComment
        } // !foreach(tradeLineItem)

        _Writer.WriteEndElement(); // !ram:SpecifiedSupplyChainTradeTransaction
        #endregion

        _Writer.WriteEndElement(); // !ram:Invoice
        _Writer.WriteEndDocument();
        _Writer.Flush();

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteDocumentLevelSpecifiedTradeAllowanceCharge(AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (tradeAllowanceCharge == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "SpecifiedTradeAllowanceCharge");
        _Writer.WriteStartElement("ram", "ChargeIndicator", Profile.Comfort | Profile.Extended);
        _Writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");
        _Writer.WriteEndElement(); // !ram:ChargeIndicator

        if (tradeAllowanceCharge.ChargePercentage.HasValue)
        {
            // udt:PercentType, no currencyID
            _Writer.WriteElementString("ram", "CalculationPercent", _formatDecimal(tradeAllowanceCharge.ChargePercentage.Value), Profile.Extended);
        }

        if (tradeAllowanceCharge.BasisAmount.HasValue)
        {
            // used in the official COMFORT samples, e.g. ZUGFeRD_1p0_COMFORT_Rabatte.xml
            _Writer.WriteStartElement("ram", "BasisAmount", Profile.Comfort | Profile.Extended);
            _Writer.WriteAttributeString("currencyID", tradeAllowanceCharge.Currency.EnumToString());
            _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.BasisAmount.Value));
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("ram", "ActualAmount", Profile.Comfort | Profile.Extended);
        _Writer.WriteAttributeString("currencyID", tradeAllowanceCharge.Currency.EnumToString());
        _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ActualAmount, 2));
        _Writer.WriteEndElement();

        if ((tradeAllowanceCharge is TradeAllowance { ReasonCode: not null } allowance))
        {
            _Writer.WriteOptionalElementString("ram", "ReasonCode", allowance.ReasonCode.EnumToString<AllowanceReasonCodes>(), Profile.Comfort | Profile.Extended);
        }
        else if ((tradeAllowanceCharge is TradeCharge { ReasonCode: not null } charge))
        {
            _Writer.WriteOptionalElementString("ram", "ReasonCode", charge.ReasonCode.EnumToString<ChargeReasonCodes>(), Profile.Comfort | Profile.Extended);
        }

        _Writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason, Profile.Comfort | Profile.Extended);

        if (tradeAllowanceCharge.Tax != null)
        {
            _Writer.WriteStartElement("ram", "CategoryTradeTax");

            if (tradeAllowanceCharge.Tax.TypeCode.HasValue)
            {
                _Writer.WriteElementString("ram", "TypeCode", tradeAllowanceCharge.Tax.TypeCode.EnumToString(), Profile.Comfort | Profile.Extended);
            }

            if (tradeAllowanceCharge.Tax.CategoryCode.HasValue)
            {
                _Writer.WriteElementString("ram", "CategoryCode", tradeAllowanceCharge.Tax.CategoryCode.EnumToString(), Profile.Comfort | Profile.Extended);
            }
                
            _Writer.WriteElementString("ram", "ApplicablePercent", _formatDecimal(tradeAllowanceCharge.Tax.Percent), Profile.Comfort | Profile.Extended);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteItemLevelSpecifiedTradeAllowanceCharge()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        // unknown codes (e.g. read from an invoice with an unsupported currency) cannot be written
        if (!UnknownCodeValidator.Validate(descriptor, throwExceptions))
        {
            return false;
        }

        if (descriptor.Profile == Profile.BasicWL)
        {
            if (throwExceptions)
            {
                throw new UnsupportedException("Profile BasicWL is not supported by ZUGFeRD version 1.0.");
            }
            return false;
        }

        // check tax types, only extended profile allows tax types other than vat
        if (descriptor.Profile != Profile.Extended && !descriptor.GetTradeLineItems().All(l => !l.TaxType.HasValue || l.TaxType.Value.Equals(TaxTypes.VAT)))
        {
            if (throwExceptions) { throw new UnsupportedException("Tax types other than VAT only possible with extended profile."); }
            return false;
        }

        return true;
    } // !Validate()


    /// <summary>
    /// Writes a quantity, the unitCode attribute is only written if a unit code is given.
    /// </summary>
    /// <param name="writer">The writer to write to</param>
    /// <param name="tagName">The element name, without prefix</param>
    /// <param name="quantity">The quantity</param>
    /// <param name="unitCode">The unit code, optional</param>
    /// <param name="isPackageUnit">
    /// ZUGFeRD 1.0 uses UNTDID 7065 for package units (e.g. CT), which the library maps to the
    /// UN/ECE Rec. 21 codes with an X prefix (e.g. XCT). Those are written in their 1.0 form.
    /// </param>
    private static void _writeQuantity(ProfileAwareXmlTextWriter writer, string tagName, decimal quantity, QuantityCodes? unitCode, bool isPackageUnit = false)
    {
        writer.WriteStartElement("ram", tagName);
        if (unitCode.HasValue)
        {
            var unitCodeAsString = unitCode.Value.EnumToString();
            if (isPackageUnit && (unitCodeAsString.Length == 3) && unitCodeAsString[0] == 'X')
            {
                var legacyValues = typeof(QuantityCodes).GetField(unitCode.Value.ToString())?.GetCustomAttribute<EnumStringValueAttribute>()?.LegacyValues ?? [];
                unitCodeAsString = legacyValues.FirstOrDefault(v => v == unitCodeAsString.Substring(1)) ?? unitCodeAsString;
            }
            writer.WriteAttributeString("unitCode", unitCodeAsString);
        }
        writer.WriteValue(_formatDecimal(quantity, 4));
        writer.WriteEndElement(); // !tagName
    } // !_writeQuantity()


    private void _writeOptionalDueDays(int? dueDays)
    {
        if (dueDays.HasValue)
        {
            _writeElementWithAttribute(_Writer, "ram", "BasisPeriodMeasure", "unitCode", QuantityCodes.DAY.EnumToString(), dueDays.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    } // !_writeOptionalDueDays()


    private void _writeOptionalAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, int numDecimals = 2)
    {
        if (value.HasValue)
        {
            writer.WriteStartElement(prefix, tagName);
            writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            writer.WriteValue(_formatDecimal(value.Value, numDecimals));
            writer.WriteEndElement(); // !tagName
        }
    } // !_writeOptionalAmount()


    private void _writeOptionalAdaptiveAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, int numDecimals = 2, int maxNumDecimals = 4, bool forceCurrency = false, Profile profile = Profile.Unknown)
    {
        if (!value.HasValue)
        {
            return;
        }

        writer.WriteStartElement(prefix, tagName, profile);
        if (forceCurrency)
        {
            writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        }

        var rounded = Math.Round(value.Value, numDecimals, MidpointRounding.AwayFromZero);
        if (value == rounded)
        {
            writer.WriteValue(_formatDecimal(value.Value, numDecimals));
        }
        else
        {
            writer.WriteValue(_formatDecimal(value.Value, maxNumDecimals));
        }

        writer.WriteEndElement(); // !tagName
    } // !_writeOptionalAdaptiveAmount()


    private static void _writeElementWithAttribute(ProfileAwareXmlTextWriter writer, string prefix, string tagName, string attributeName, string attributeValue, string nodeValue)
    {
        writer.WriteStartElement(prefix, tagName);
        writer.WriteAttributeString(attributeName, attributeValue);
        writer.WriteValue(nodeValue);
        writer.WriteEndElement(); // !tagName
    } // !_writeElementWithAttribute()


    private void _writeOptionalTaxes(ProfileAwareXmlTextWriter writer, InvoiceFormatOptions options)
    {
        foreach (var tax in _Descriptor.GetApplicableTradeTaxes())
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableTradeTaxComment);
            writer.WriteStartElement("ram", "ApplicableTradeTax");

            writer.WriteStartElement("ram", "CalculatedAmount");
            writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            writer.WriteValue(_formatDecimal(tax.TaxAmount));
            writer.WriteEndElement(); // !CalculatedAmount

            writer.WriteElementString("ram", "TypeCode", tax.TypeCode.EnumToString());

            writer.WriteStartElement("ram", "BasisAmount");
            writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            writer.WriteValue(_formatDecimal(tax.BasisAmount));
            writer.WriteEndElement(); // !BasisAmount
            if (_Descriptor.Profile == Profile.Extended)
            {
                if (tax.LineTotalBasisAmount.HasValue && (tax.LineTotalBasisAmount.Value != 0))
                {
                    writer.WriteStartElement("ram", "LineTotalBasisAmount");
                    writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
                    writer.WriteValue(_formatDecimal(tax.LineTotalBasisAmount));
                    writer.WriteEndElement();
                }
                if (tax.AllowanceChargeBasisAmount.HasValue && (tax.AllowanceChargeBasisAmount.Value != 0))
                {
                    writer.WriteStartElement("ram", "AllowanceChargeBasisAmount");
                    writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
                    writer.WriteValue(_formatDecimal(tax.AllowanceChargeBasisAmount));
                    writer.WriteEndElement(); // !AllowanceChargeBasisAmount
                }
            }

            if (tax.CategoryCode.HasValue)
            {
                writer.WriteElementString("ram", "CategoryCode", tax.CategoryCode.EnumToString());
            }

            writer.WriteElementString("ram", "ApplicablePercent", _formatDecimal(tax.Percent));
            writer.WriteEndElement(); // !ApplicableTradeTax
        }
    } // !_writeOptionalTaxes()


    private static void _writeNotes(ProfileAwareXmlTextWriter writer, List<Note> notes)
    {
        if (notes.Count > 0)
        {
            foreach (var note in notes)
            {
                writer.WriteStartElement("ram", "IncludedNote");
                if (note.ContentCode.HasValue)
                {
                    writer.WriteElementString("ram", "ContentCode", note.ContentCode.EnumToString());
                }
                writer.WriteElementString("ram", "Content", note.Content);
                if (note.SubjectCode.HasValue)
                {
                    writer.WriteElementString("ram", "SubjectCode", note.SubjectCode.EnumToString());
                }
                writer.WriteEndElement();
            }
        }
    } // !_writeNotes()


    private void _writeOptionalParty(ProfileAwareXmlTextWriter writer, string prefix, string PartyTag, Party Party, Contact Contact = null, List<TaxRegistration> TaxRegistrations = null)
    {
        if (Party == null)
        {
            return;
        }

        writer.WriteStartElement(prefix, PartyTag);

        if ((Party.ID != null) && !string.IsNullOrWhiteSpace(Party.ID.ID))
        {
            if (Party.ID.SchemeID.HasValue)
            {
                writer.WriteStartElement("ram", "ID");
                writer.WriteAttributeString("schemeID", Party.ID.SchemeID.Value.EnumToString());
                writer.WriteValue(Party.ID.ID);
                writer.WriteEndElement();
            }
            else
            {
                writer.WriteElementString("ram", "ID", Party.ID.ID);
            }
        }

        if ((Party.GlobalID != null) && !string.IsNullOrWhiteSpace(Party.GlobalID.ID) && (Party.GlobalID.SchemeID.HasValue) )
        {
            writer.WriteStartElement("ram", "GlobalID");
            writer.WriteAttributeString("schemeID", Party.GlobalID.SchemeID.Value.EnumToString());
            writer.WriteValue(Party.GlobalID.ID);
            writer.WriteEndElement();
        }

        _Writer.WriteOptionalElementString("ram", "Name", Party.Name);
        // no Description (BT-33): the ZUGFeRD 1.0 TradePartyType does not contain it
        _writeOptionalContact(writer, "ram", "DefinedTradeContact", Contact);
        writer.WriteStartElement("ram", "PostalTradeAddress");
        writer.WriteOptionalElementString("ram", "PostcodeCode", Party.Postcode);
        var lineOneValue = !string.IsNullOrWhiteSpace(Party.Street2) ? Party.Street2 : (!string.IsNullOrWhiteSpace(Party.ContactName) ? Party.ContactName : Party.Street);
        var lineTwoValue = (!string.IsNullOrWhiteSpace(Party.Street2) || !string.IsNullOrWhiteSpace(Party.ContactName)) ? Party.Street : null;
        writer.WriteOptionalElementString("ram", "LineOne", lineOneValue);
        writer.WriteOptionalElementString("ram", "LineTwo", lineTwoValue);
        writer.WriteOptionalElementString("ram", "CityName", Party.City);

        if (Party.Country.HasValue)
        {
            writer.WriteElementString("ram", "CountryID", Party.Country.Value.EnumToString());
        }

        writer.WriteEndElement(); // !PostalTradeAddress

        if (TaxRegistrations != null)
        {
            foreach (var taxRegistration in TaxRegistrations)
            {
                if (!string.IsNullOrWhiteSpace(taxRegistration.No))
                {
                    writer.WriteStartElement("ram", "SpecifiedTaxRegistration");
                    writer.WriteStartElement("ram", "ID");
                    if (taxRegistration.SchemeID != TaxRegistrationSchemeID.Unknown) // schemeID is optional, there is no code for Unknown
                    {
                        writer.WriteAttributeString("schemeID", taxRegistration.SchemeID.EnumToString());
                    }
                    writer.WriteValue(taxRegistration.No);
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }
            }
        }
        writer.WriteEndElement(); // !*TradeParty
    } // !_writeOptionalParty()


    private static void _writeOptionalContact(ProfileAwareXmlTextWriter writer, string prefix, string contactTag, Contact contact)
    {
        if (contact != null)
        {
            writer.WriteStartElement(prefix, contactTag);

            writer.WriteOptionalElementString("ram", "PersonName", contact.Name);
            writer.WriteOptionalElementString("ram", "DepartmentName", contact.OrgUnit);

            if (!string.IsNullOrWhiteSpace(contact.PhoneNo))
            {
                writer.WriteStartElement("ram", "TelephoneUniversalCommunication");
                writer.WriteElementString("ram", "CompleteNumber", contact.PhoneNo);
                writer.WriteEndElement();
            }

            if (!string.IsNullOrWhiteSpace(contact.FaxNo))
            {
                writer.WriteStartElement("ram", "FaxUniversalCommunication", Profile.Extended);
                writer.WriteElementString("ram", "CompleteNumber", contact.FaxNo);
                writer.WriteEndElement();
            }

            if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
            {
                writer.WriteStartElement("ram", "EmailURIUniversalCommunication");
                writer.WriteElementString("ram", "URIID", contact.EmailAddress);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }
    } // !_writeOptionalContact()
}
