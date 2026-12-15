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

namespace OpenEInvoice;

internal class InvoiceDescriptor22UBLWriter : IInvoiceDescriptorWriter
{
    private ProfileAwareXmlTextWriter _Writer;
    private InvoiceDescriptor _Descriptor;

    /// <summary>
    /// Writes UBL; BR-53 and R054 tie BT-6 to BT-111 actually being written.
    /// </summary>
    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }


        var streamPosition = stream.Position;

        _Descriptor = descriptor;
        // Peppol BIS Billing, the national CIUS and XRechnung all cover the whole EN 16931 data model, so they filter the same elements
        var effectiveProfile = (descriptor.Profile.IsPeppol() || descriptor.Profile.IsNationalCius()) ? Profile.XRechnung : descriptor.Profile;
        _Writer = new ProfileAwareXmlTextWriter(stream, effectiveProfile, options?.AutomaticallyCleanInvalidCharacters ?? false);
        var isInvoice = _IsInvoiceAccordingToUBLSpecification(_Descriptor.Type);

        var namespaces = new Dictionary<string, string>()
        {
            { "cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2" },
            { "cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" },
            { "ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2" },
            { "xs", "http://www.w3.org/2001/XMLSchema" }
        };

        if (isInvoice)
        {
            namespaces.Add("ubl", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
        }
        else
        {
            namespaces.Add("ubl", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
        }
        _Writer.SetNamespaces(namespaces);


        _Writer.WriteStartDocument();
        _WriteHeaderComments(_Writer, options);

        #region Kopfbereich
        // UBL has different namespace for different types
        if (isInvoice)
        {
            _Writer.WriteStartElement("ubl", "Invoice");
            _Writer.WriteAttributeString("xmlns", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
        }
        else
        {
            _Writer.WriteStartElement("ubl", "CreditNote");
            _Writer.WriteAttributeString("xmlns", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
        }
        _Writer.WriteAttributeString("xmlns", "cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
        _Writer.WriteAttributeString("xmlns", "cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
        _Writer.WriteAttributeString("xmlns", "ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2");
        _Writer.WriteAttributeString("xmlns", "xs", "http://www.w3.org/2001/XMLSchema");
        #endregion


        // BT-24
        _Writer.WriteElementString("cbc", "CustomizationID", (descriptor.Profile.IsPeppol() || descriptor.Profile.IsNationalCius())
            ? descriptor.Profile.EnumToString(ZUGFeRDVersion.Version23)
            : "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0");
        // BT-23, falls back to the Peppol billing process if none is given
        var defaultBusinessProcess = descriptor.Profile.IsPint() ? ProfileExtensions.PintBusinessProcessIdentifier : "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        _Writer.WriteElementString("cbc", "ProfileID", string.IsNullOrWhiteSpace(_Descriptor.BusinessProcess) ? defaultBusinessProcess : _Descriptor.BusinessProcess);
        if (_Descriptor.Profile != Profile.PintOM)
        {
            _Writer.WriteOptionalElementString("cbc", "ProfileExecutionID", _Descriptor.TransactionTypeCode); // BTAE-02
        }

        _Writer.WriteElementString("cbc", "ID", _Descriptor.InvoiceNo); //Invoice number
        _Writer.WriteOptionalElementString("cbc", "UUID", _Descriptor.UniversallyUniqueIdentifier);

        if (_Descriptor.InvoiceDate.HasValue)
        {
            _Writer.WriteElementString("cbc", "IssueDate", _formatDate(_Descriptor.InvoiceDate.Value, false, true));
        }
        _Writer.WriteOptionalElementString("cbc", "IssueTime", _Descriptor.InvoiceIssueTime); // IBT-168


        if (isInvoice)
        {
            // DueDate (BT-9)
            // has cardinality 0..1
            var dueDate = _Descriptor.GetTradePaymentTerms().FirstOrDefault(x => x.DueDate != null)?.DueDate;
            if (dueDate != null)
            {
                _Writer.WriteElementString("cbc", "DueDate", _formatDate(dueDate.Value, false, true));
            }
        }

        _Writer.WriteStartElement("cbc", isInvoice ? "InvoiceTypeCode" : "CreditNoteTypeCode"); // BT-3
        if ((_Descriptor.Profile == Profile.PintOM) && !string.IsNullOrWhiteSpace(_Descriptor.TransactionTypeCode))
        {
            _Writer.WriteAttributeString("name", _Descriptor.TransactionTypeCode); // BTOM-001, the 20 flags of the transaction type
        }
        _Writer.WriteValue(_Descriptor.Type.EnumToString<InvoiceType>());
        _Writer.WriteEndElement(); // !InvoiceTypeCode / CreditNoteTypeCode


        _writeNotes(_Writer, _Descriptor.Notes);

        // BT-7 and BT-8 are document level terms in UBL, the model keeps them on the VAT breakdown like CII.
        // They are mutually exclusive, the tax point date wins.
        var taxPointDate = _Descriptor.Taxes.FirstOrDefault(t => t.TaxPointDate.HasValue)?.TaxPointDate;
        var taxPointDateCode = taxPointDate.HasValue ? null : _Descriptor.Taxes.FirstOrDefault(t => t.DueDateTypeCode.HasValue)?.DueDateTypeCode;
        if (taxPointDate.HasValue)
        {
            _Writer.WriteElementString("cbc", "TaxPointDate", _formatDate(taxPointDate.Value, false, true)); // BT-7
        }

        _Writer.WriteElementString("cbc", "DocumentCurrencyCode", _Descriptor.Currency.EnumToString());

        //   BT-6
        // BR-53/R054: BT-6 only together with the BT-111 group that is actually written.
        // R005 requires a different currency; the preconditions for BT-110 are also part of the condition.
        var writeAccountingCurrency = _Descriptor.AnyApplicableTradeTaxes() &&
                                      _Descriptor.TaxTotalAmount.HasValue &&
                                      _Descriptor.TaxCurrency.HasValue &&
                                      _Descriptor.TaxCurrency.Value != _Descriptor.Currency &&
                                      _Descriptor.TaxTotalAmountInAccountingCurrency.HasValue;
        if (writeAccountingCurrency)
        {
            _Writer.WriteElementString("cbc", "TaxCurrencyCode", _Descriptor.TaxCurrency.Value.EnumToString());
        }

        //   BT-19
        if (_Descriptor.AnyReceivableSpecifiedTradeAccountingAccounts())
        {
            foreach (var traceAccountingAccount in _Descriptor.GetReceivableSpecifiedTradeAccountingAccounts())
            {
                if (string.IsNullOrWhiteSpace(traceAccountingAccount.TradeAccountID))
                {
                    continue;
                }

                _Writer.WriteOptionalElementString("cbc", "AccountingCost", traceAccountingAccount.TradeAccountID);

                break; // Cardinality 0..1
            }
        }

        _Writer.WriteOptionalElementString("cbc", "BuyerReference", _Descriptor.ReferenceOrderNo);

        // BT-8 and the billing frequency (BTAE-06) share cbc:DescriptionCode
        var periodDescriptionCode = taxPointDateCode.HasValue ? _MapTaxPointDateCode(taxPointDateCode.Value) : _Descriptor.BillingFrequencyCode;
        if (_Descriptor.BillingPeriodStart.HasValue || _Descriptor.BillingPeriodEnd.HasValue || !string.IsNullOrWhiteSpace(periodDescriptionCode))
        {
            _Writer.WriteStartElement("cac", "InvoicePeriod");

            if (_Descriptor.BillingPeriodStart.HasValue)
            {
                _Writer.WriteElementString("cbc", "StartDate", _formatDate(_Descriptor.BillingPeriodStart.Value, false, true));
            }
            if (_Descriptor.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteElementString("cbc", "EndDate", _formatDate(_Descriptor.BillingPeriodEnd.Value, false, true));
            }
            _Writer.WriteOptionalElementString("cbc", "DescriptionCode", periodDescriptionCode); // BT-8, BTAE-06

            _Writer.WriteEndElement(); // !InvoicePeriod
        }

        // BTAE-03, the UBL invoice has no discrepancy response
        if (!isInvoice && !string.IsNullOrWhiteSpace(_Descriptor.CreditNoteReasonCode) && (_Descriptor.Profile != Profile.PintOM))
        {
            _Writer.WriteStartElement("cac", "DiscrepancyResponse");
            _Writer.WriteElementString("cbc", "ResponseCode", _Descriptor.CreditNoteReasonCode);
            _Writer.WriteEndElement(); // !DiscrepancyResponse
        }

        // OrderReference is optional
        if (!string.IsNullOrWhiteSpace(_Descriptor.OrderNo))
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerOrderReferencedDocumentComment);
            _Writer.WriteStartElement("cac", "OrderReference");
            _Writer.WriteElementString("cbc", "ID", _Descriptor.OrderNo);
            _Writer.WriteOptionalElementString("cbc", "SalesOrderID",
                _Descriptor.SellerOrderReferencedDocument?.ID);
            _Writer.WriteEndElement(); // !OrderReference
        }

        // BillingReference
        if (_Descriptor.GetInvoiceReferencedDocuments().Count > 0)
        {
            _Writer.WriteStartElement("cac", "BillingReference");
            foreach (var invoiceReferencedDocument in _Descriptor.GetInvoiceReferencedDocuments())
            {
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                _Writer.WriteOptionalElementString("cbc", "ID", invoiceReferencedDocument.ID);
                if (_Descriptor.Profile == Profile.PintOM)
                {
                    _Writer.WriteOptionalElementString("cbc", "UUID", invoiceReferencedDocument.UniversallyUniqueIdentifier); // BTOM-031
                }
                if (invoiceReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteElementString("cbc", "IssueDate", _formatDate(invoiceReferencedDocument.IssueDateTime.Value, false, true));
                }
                if (_Descriptor.Profile == Profile.PintOM)
                {
                    // BTOM-032, the reason of a credit or debit note (CAN, VAT, VAL, QTY, OTH)
                    _Writer.WriteOptionalElementString("cbc", "DocumentStatusCode", _Descriptor.CreditNoteReasonCode);
                }
                _Writer.WriteEndElement(); // !cac:InvoiceDocumentReference
                break; // only one reference allowed in UBL
            }
            _Writer.WriteEndElement(); // !cac:BillingReference
        }

        // DespatchDocumentReference
        if (_Descriptor.DespatchAdviceReferencedDocument != null)
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.DespatchAdviceReferencedDocumentComment);
            _Writer.WriteStartElement("cac", "DespatchDocumentReference");
            _Writer.WriteOptionalElementString("cbc", "ID", _Descriptor.DespatchAdviceReferencedDocument.ID);
            _Writer.WriteEndElement(); // !DespatchDocumentReference
        }

        // ReceiptDocumentReference
        if (_Descriptor.ReceivingAdviceReferencedDocument != null)
        {
            _Writer.WriteStartElement("cac", "ReceiptDocumentReference", Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            _Writer.WriteOptionalElementString("cbc", "ID", _Descriptor.ReceivingAdviceReferencedDocument.ID);
            _Writer.WriteEndElement(); // !ReceiptDocumentReference
        }

        // the UBL invoice has the statement and originator references before the contract reference,
        // the UBL credit note after the additional document references
        if (isInvoice)
        {
            _WriteStatementAndOriginatorReferences();
        }

        // ContractDocumentReference
        if (_Descriptor.ContractReferencedDocument != null)
        {
            _Writer.WriteStartElement("cac", "ContractDocumentReference");
            _Writer.WriteOptionalElementString("cbc", "ID", _Descriptor.ContractReferencedDocument.ID);
            _Writer.WriteOptionalElementString("cbc", "DocumentDescription", _Descriptor.ContractReferencedDocument.Description); // BTAE-05
            _Writer.WriteEndElement(); // !ContractDocumentReference
        }

        if (_Descriptor.AdditionalReferencedDocuments.Count > 0)
        {
            foreach (var document in _Descriptor.AdditionalReferencedDocuments.Where(d => !_IsTenderOrLotReference(d)))
            {
                _Writer.WriteStartElement("cac", "AdditionalDocumentReference");
                _Writer.WriteStartElement("cbc", "ID"); // BT-18, BT-22

                if (document.ReferenceTypeCode.HasValue)
                {
                    _Writer.WriteAttributeString("schemeID", document.ReferenceTypeCode.Value.EnumToString()); // BT-18-1
                }

                _Writer.WriteValue(document.ID);
                _Writer.WriteEndElement(); // !cbc:ID
                if (document.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("cbc", "DocumentTypeCode", document.TypeCode.Value.EnumToString<AdditionalReferencedDocumentTypeCode>());
                }
                _Writer.WriteOptionalElementString("cbc", "DocumentDescription", document.Name); // BT-123

                if (document.AttachmentBinaryObject != null || !string.IsNullOrWhiteSpace(document.URIID))
                {
                    _Writer.WriteStartElement("cac", "Attachment");

                    if (document.AttachmentBinaryObject != null)
                    {
                        _Writer.WriteStartElement("cbc", "EmbeddedDocumentBinaryObject"); // BT-125
                        _Writer.WriteAttributeString("filename", document.Filename);
                        _Writer.WriteAttributeString("mimeCode", MimeTypeMapper.GetMimeType(document.Filename));
                        _Writer.WriteValue(Convert.ToBase64String(document.AttachmentBinaryObject));
                        _Writer.WriteEndElement(); // !cbc:EmbeddedDocumentBinaryObject
                    }

                    if (!string.IsNullOrWhiteSpace(document.URIID))
                    {
                        _Writer.WriteStartElement("cac", "ExternalReference");
                        _Writer.WriteElementString("cbc", "URI", document.URIID); // BT-124
                        _Writer.WriteEndElement(); // !cac:ExternalReference
                    }

                    _Writer.WriteEndElement(); // !cac:Attachment
                }

                _Writer.WriteEndElement(); // !AdditionalDocumentReference
            }
        }

        // BT-11: the UBL CreditNote schema has no cac:ProjectReference, so the project reference
        // is transported as AdditionalDocumentReference with DocumentTypeCode 50 (Peppol BIS 3 / XRechnung)
        if (!isInvoice && !string.IsNullOrWhiteSpace(_Descriptor.SpecifiedProcuringProject?.ID))
        {
            _Writer.WriteStartElement("cac", "AdditionalDocumentReference");
            _Writer.WriteElementString("cbc", "ID", _Descriptor.SpecifiedProcuringProject.ID);
            _Writer.WriteElementString("cbc", "DocumentTypeCode", AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse.EnumToString<AdditionalReferencedDocumentTypeCode>());
            _Writer.WriteEndElement(); // !AdditionalDocumentReference
        }

        if (!isInvoice)
        {
            _WriteStatementAndOriginatorReferences();
        }

        // ProjectReference (only defined in the UBL Invoice schema)
        if (isInvoice && _Descriptor.SpecifiedProcuringProject != null)
        {
            _Writer.WriteStartElement("cac", "ProjectReference");
            _Writer.WriteOptionalElementString("cbc", "ID", _Descriptor.SpecifiedProcuringProject.ID);
            _Writer.WriteEndElement(); // !ProjectReference
        }


        #region SellerTradeParty

        // AccountingSupplierParty = PartyTypes.SellerTradeParty
        _WriteComment(_Writer, options, InvoiceCommentConstants.SellerTradePartyComment);
        _writeOptionalParty(_Writer, PartyTypes.SellerTradeParty, _Descriptor.Seller, _Descriptor.SellerContact, _Descriptor.SellerElectronicAddress, _Descriptor.SellerTaxRegistration);
        #endregion

        #region BuyerTradeParty
        //AccountingCustomerParty = PartyTypes.BuyerTradeParty
        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerTradePartyComment);
        _writeOptionalParty(_Writer, PartyTypes.BuyerTradeParty, _Descriptor.Buyer, _Descriptor.BuyerContact, _Descriptor.BuyerElectronicAddress, _Descriptor.BuyerTaxRegistration);
        #endregion

        _writePayeeParty(_Writer, _Descriptor.Payee);

        _WritePartyWithIdentifier("BuyerCustomerParty", _Descriptor.BeneficiaryID); // BTAE-01
        _WritePartyWithIdentifier("SellerSupplierParty", _Descriptor.PrincipalID); // BTAE-14

        if (_Descriptor.SellerTaxRepresentative != null)
        {
            // BG-11 with the tax representative's VAT identifier (BT-63, BR-56)
            _writeOptionalParty(_Writer, PartyTypes.SellerTaxRepresentativeTradeParty, _Descriptor.SellerTaxRepresentative, taxRegistrations: _Descriptor.SellerTaxRepresentativeTaxRegistration);
        }

        // Incoterms (BTAE-22), only written for PINT: EN 16931 has no business term for them
        var incoterms = _Descriptor.Profile.IsPint() ? _Descriptor.ApplicableTradeDeliveryTermsCode : null;

        // Delivery = ShipToTradeParty
        if ((_Descriptor.ShipTo != null) || (_Descriptor.ActualDeliveryDate.HasValue) || incoterms.HasValue)
        {
            _Writer.WriteStartElement("cac", "Delivery");

            if (_Descriptor.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteStartElement("cbc", "ActualDeliveryDate");
                _Writer.WriteValue(_formatDate(_Descriptor.ActualDeliveryDate.Value, false, true));
                _Writer.WriteEndElement(); // !ActualDeliveryDate
            }

            if (_Descriptor.ShipTo != null)
            {
                _Writer.WriteStartElement("cac", "DeliveryLocation");

                // BT-71, despite this is a mandatory field, the component should not throw an exception if this is not the case
                var locationID = !string.IsNullOrWhiteSpace(_Descriptor.ShipTo.ID?.ID) ? _Descriptor.ShipTo.ID : _Descriptor.ShipTo.GlobalID;
                if (!string.IsNullOrWhiteSpace(locationID?.ID))
                {
                    _Writer.WriteStartElement("cbc", "ID");
                    if (locationID.SchemeID.HasValue)
                    {
                        _Writer.WriteAttributeString("schemeID", locationID.SchemeID.Value.EnumToString()); // BT-71-1
                    }
                    _Writer.WriteValue(locationID.ID);
                    _Writer.WriteEndElement(); // !ID
                }
                _Writer.WriteStartElement("cac", "Address");
                _Writer.WriteOptionalElementString("cbc", "StreetName", _Descriptor.ShipTo.Street);
                _Writer.WriteOptionalElementString("cbc", "AdditionalStreetName", _Descriptor.ShipTo.Street2); // BT-76
                _Writer.WriteOptionalElementString("cbc", "CityName", _Descriptor.ShipTo.City);
                _Writer.WriteOptionalElementString("cbc", "PostalZone", _Descriptor.ShipTo.Postcode);
                _Writer.WriteOptionalElementString("cbc", "CountrySubentity", _Descriptor.ShipTo.CountrySubdivisionName);
                if (!string.IsNullOrWhiteSpace(_Descriptor.ShipTo.AddressLine3))
                {
                    _Writer.WriteStartElement("cac", "AddressLine");
                    _Writer.WriteElementString("cbc", "Line", _Descriptor.ShipTo.AddressLine3); // BT-165
                    _Writer.WriteEndElement(); // !AddressLine
                }
                _Writer.WriteStartElement("cac", "Country");
                if (_Descriptor.ShipTo.Country.HasValue)
                {
                    _Writer.WriteElementString("cbc", "IdentificationCode", _Descriptor.ShipTo.Country.Value.EnumToString());
                }
                _Writer.WriteEndElement(); // !Country
                _Writer.WriteEndElement(); // !Address
                _Writer.WriteEndElement(); // !DeliveryLocation

                if (!string.IsNullOrWhiteSpace(_Descriptor.ShipTo.Name))
                {
                    _Writer.WriteStartElement("cac", "DeliveryParty");
                    _Writer.WriteStartElement("cac", "PartyName");
                    _Writer.WriteStartElement("cbc", "Name");
                    _Writer.WriteValue(_Descriptor.ShipTo.Name);
                    _Writer.WriteEndElement(); // !Name
                    _Writer.WriteEndElement(); // !PartyName
                    _Writer.WriteEndElement(); // !DeliveryParty
                }
            }

            if (incoterms.HasValue)
            {
                _Writer.WriteStartElement("cac", "DeliveryTerms");
                _Writer.WriteStartElement("cbc", "ID");
                _Writer.WriteAttributeString("schemeID", "Incoterms");
                _Writer.WriteValue(incoterms.Value.EnumToString());
                _Writer.WriteEndElement(); // !ID
                _Writer.WriteEndElement(); // !DeliveryTerms
            }

            _Writer.WriteEndElement(); // !Delivery
        }

        // PaymentMeans
        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeSettlementComment);
        if (!_Descriptor.AnyCreditorFinancialAccount() && !_Descriptor.AnyDebitorFinancialAccount())
        {
            if (_Descriptor.PaymentMeans is { TypeCode: not null })
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("cac", "PaymentMeans", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                _writePaymentMeansCode();
                _Writer.WriteOptionalElementString("cbc", "PaymentID", _Descriptor.PaymentReference);

                if (_Descriptor.PaymentMeans.FinancialCard != null)
                {
                    _WriteCardAccount(_Descriptor.PaymentMeans.FinancialCard);
                }
                _Writer.WriteEndElement(); // !PaymentMeans
            }
        }
        else
        {
            // EN 16931 has one payment instruction (BG-16) with one card (BG-18, BR-66) and one mandate (BG-19, BR-67), but
            // several credited accounts (BG-17). UBL repeats cac:PaymentMeans per account: the card goes into the first one only,
            // and the n-th debited account is paired with the n-th credited account, so a mandate keeps its payment means.
            var creditorAccounts = _Descriptor.GetCreditorFinancialAccounts();
            var debitorAccounts = _Descriptor.GetDebitorFinancialAccounts();
            for (var i = 0; i < Math.Max(creditorAccounts.Count, debitorAccounts.Count); i++)
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("cac", "PaymentMeans", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _writePaymentMeansCode();
                    _Writer.WriteOptionalElementString("cbc", "PaymentID", _Descriptor.PaymentReference);

                    if ((i == 0) && (_Descriptor.PaymentMeans.FinancialCard != null))
                    {
                        _WriteCardAccount(_Descriptor.PaymentMeans.FinancialCard);
                    }
                }

                if (i < creditorAccounts.Count)
                {
                    var account = creditorAccounts[i];

                    // PayeeFinancialAccount
                    _Writer.WriteStartElement("cac", "PayeeFinancialAccount");
                    _Writer.WriteElementString("cbc", "ID", account.IBAN);
                    _Writer.WriteOptionalElementString("cbc", "Name", account.Name);

                    if (!string.IsNullOrWhiteSpace(account.BIC))
                    {
                        _Writer.WriteStartElement("cac", "FinancialInstitutionBranch");
                        _Writer.WriteElementString("cbc", "ID", account.BIC);

                        //[UBL - CR - 664] - A UBL invoice should not include the FinancialInstitutionBranch FinancialInstitution
                        _Writer.WriteEndElement(); // !FinancialInstitutionBranch
                    }

                    _Writer.WriteEndElement(); // !PayeeFinancialAccount
                }

                //[BR - 67] - An Invoice shall contain maximum one Payment Mandate(BG - 19).
                if (i < debitorAccounts.Count)
                {
                    _Writer.WriteStartElement("cac", "PaymentMandate");

                    //PEPPOL-EN16931-R061: Mandate reference MUST be provided for direct debit.
                    _Writer.WriteOptionalElementString("cbc", "ID", _Descriptor.PaymentMeans?.SEPAMandateReference);

                    _Writer.WriteStartElement("cac", "PayerFinancialAccount");

                    _Writer.WriteElementString("cbc", "ID", debitorAccounts[i].IBAN);

                    //[UBL-CR-440]-A UBL invoice should not include the PaymentMeans PaymentMandate PayerFinancialAccount Name
                    //[UBL-CR-446]-A UBL invoice should not include the PaymentMeans PaymentMandate PayerFinancialAccount FinancialInstitutionBranch
                    //[UBL - CR - 664] - A UBL invoice should not include the FinancialInstitutionBranch FinancialInstitution

                    _Writer.WriteEndElement(); // !PayerFinancialAccount
                    _Writer.WriteEndElement(); // !PaymentMandate
                }

                _Writer.WriteEndElement(); // !PaymentMeans
            }
        }

        // PaymentTerms (optional)
        if (_Descriptor.GetTradePaymentTerms().Where(x => !string.IsNullOrEmpty(x.Description)).ToList().Count > 0)
        {
            _Writer.WriteStartElement("cac", "PaymentTerms");

            if (_Descriptor.GetTradePaymentTerms().Any(x => !string.IsNullOrWhiteSpace(x.Description)))
            {
                _Writer.WriteStartElement("cbc", "Note");

                if (_Descriptor.Profile == Profile.CIUSPT)
                {
                    // CIUS-PT allows the payment terms (BT-20) on one line only (DT-CIUS-PT-019)
                    _Writer.WriteValue(string.Join(" ", _Descriptor.GetTradePaymentTerms().Where(x => !string.IsNullOrWhiteSpace(x.Description)).Select(x => x.Description.Trim())));
                }
                else
                {
                    foreach (var paymentTerms in _Descriptor.GetTradePaymentTerms().Where(x => !string.IsNullOrEmpty(x.Description)))
                    {
                        _Writer.WriteRawString(Environment.NewLine);
                        _Writer.WriteRawIndention();
                        _Writer.WriteValue(paymentTerms.Description);
                    }

                    _Writer.WriteRawString(Environment.NewLine);
                }
                _Writer.WriteEndElement(); // !Note()
            }

            _Writer.WriteEndElement(); // !PaymentTerms
        }

        if (!isInvoice)
        {
            _WriteTaxExchangeRate();
        }

        #region AllowanceCharge
        // keep the order in which the allowances and charges were added / read
        foreach (var allowanceCharge in descriptor.TradeAllowanceCharges.Where(t => t is TradeAllowance { ChargeIndicator: false } or TradeCharge { ChargeIndicator: true }))
        {
            _WriteDocumentLevelAllowanceCharges(allowanceCharge);
        } // !foreach(allowanceCharge)
        #endregion

        if (isInvoice)
        {
            _WriteTaxExchangeRate();
        }

        // Tax Total
        if (_Descriptor.AnyApplicableTradeTaxes() && (_Descriptor.TaxTotalAmount != null))
        {
            _Writer.WriteStartElement("cac", "TaxTotal");
            _writeOptionalAmount(_Writer, "cbc", "TaxAmount", _Descriptor.TaxTotalAmount, forceCurrency: true);

            foreach (var tax in _Descriptor.GetApplicableTradeTaxes())
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableTradeTaxComment);
                _Writer.WriteStartElement("cac", "TaxSubtotal");
                _writeOptionalAmount(_Writer, "cbc", "TaxableAmount", tax.BasisAmount, forceCurrency: true);
                _writeOptionalAmount(_Writer, "cbc", "TaxAmount", tax.TaxAmount, forceCurrency: true);

                _Writer.WriteStartElement("cac", "TaxCategory");
                _Writer.WriteElementString("cbc", "ID", tax.CategoryCode.EnumToString());

                if (!_HasNoTaxRate(tax.CategoryCode)) // BR-O-05, aligned-ibrp-048 (MY)
                {
                    _Writer.WriteElementString("cbc", "Percent", _formatDecimal(tax.Percent));
                }

                if (_AllowsExemptionReason(tax.CategoryCode))
                {
                    if (tax.ExemptionReasonCode.HasValue)
                    {
                        _Writer.WriteElementString("cbc", "TaxExemptionReasonCode", tax.ExemptionReasonCode.Value.EnumToString());
                    }
                    _Writer.WriteOptionalElementString("cbc", "TaxExemptionReason", tax.ExemptionReason);
                }
                _Writer.WriteStartElement("cac", "TaxScheme");
                _Writer.WriteElementString("cbc", "ID", (tax.TypeCode ?? TaxTypes.VAT).EnumToString()); // the tax scheme is mandatory, EN 16931 only knows VAT
                _Writer.WriteEndElement(); // !TaxScheme

                _Writer.WriteEndElement(); // !TaxCategory
                _Writer.WriteEndElement(); // !TaxSubtotal
            }

            _Writer.WriteEndElement(); // !TaxTotal
        }

        if (writeAccountingCurrency)
        {
            // BT-111 uses a separate TaxTotal group without TaxSubtotal elements.
            // BR-CO-14: The amount in the tax accounting currency must not be checked against the BT-110 breakdown.
            _Writer.WriteStartElement("cac", "TaxTotal");
            _Writer.WriteStartElement("cbc", "TaxAmount");
            _Writer.WriteAttributeString("currencyID", _Descriptor.TaxCurrency.Value.EnumToString());
            _Writer.WriteValue(_formatAmount(_Descriptor.TaxTotalAmountInAccountingCurrency.Value));
            _Writer.WriteEndElement(); // !TaxAmount
            _Writer.WriteEndElement(); // !TaxTotal
        }

        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementHeaderMonetarySummationComment);
        _Writer.WriteStartElement("cac", "LegalMonetaryTotal");
        _writeOptionalAmount(_Writer, "cbc", "LineExtensionAmount", _Descriptor.LineTotalAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "TaxExclusiveAmount", _Descriptor.TaxBasisAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "TaxInclusiveAmount", _Descriptor.GrandTotalAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "AllowanceTotalAmount", _Descriptor.AllowanceTotalAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "ChargeTotalAmount", _Descriptor.ChargeTotalAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "PrepaidAmount", _Descriptor.TotalPrepaidAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "PayableRoundingAmount", _Descriptor.RoundingAmount, forceCurrency: true);
        _writeOptionalAmount(_Writer, "cbc", "PayableAmount", _Descriptor.DuePayableAmount, forceCurrency: true);            
        _Writer.WriteEndElement(); //!LegalMonetaryTotal            

        foreach (var tradeLineItem in _Descriptor.GetTradeLineItems())
        {
            //Skip items with parent line id because these are written recursively in the _WriteTradeLineItem method
            if (string.IsNullOrEmpty(tradeLineItem.AssociatedDocument.ParentLineID))
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.IncludedSupplyChainTradeLineItemComment);
                _WriteTradeLineItem(tradeLineItem, isInvoice, options);
            }
        }


        _Writer.WriteEndDocument(); //Invoice
        _Writer.Flush();

        stream.Seek(streamPosition, SeekOrigin.Begin);

    }


    /// <summary>
    /// cac:BuyerCustomerParty or cac:SellerSupplierParty that only carries a party identifier
    /// </summary>
    private void _WritePartyWithIdentifier(string elementName, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        _Writer.WriteStartElement("cac", elementName);
        _Writer.WriteStartElement("cac", "Party");
        _Writer.WriteStartElement("cac", "PartyIdentification");
        _Writer.WriteElementString("cbc", "ID", id);
        _Writer.WriteEndElement(); // !PartyIdentification
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement(); // elementName
    } // !_WritePartyWithIdentifier()


    /// <summary>
    /// Exchange rate from the invoice currency to the tax accounting currency (BTAE-04)
    /// </summary>
    private void _WriteTaxExchangeRate()
    {
        if (!_Descriptor.TaxExchangeRate.HasValue || !_Descriptor.TaxCurrency.HasValue)
        {
            return;
        }

        _Writer.WriteStartElement("cac", "TaxExchangeRate");
        _Writer.WriteElementString("cbc", "SourceCurrencyCode", _Descriptor.Currency.EnumToString());
        _Writer.WriteElementString("cbc", "TargetCurrencyCode", _Descriptor.TaxCurrency.Value.EnumToString());
        _Writer.WriteElementString("cbc", "CalculationRate",
            _Descriptor.TaxExchangeRate.Value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
        _Writer.WriteEndElement(); // !TaxExchangeRate
    } // !_WriteTaxExchangeRate()


    private void _WriteStatementAndOriginatorReferences()
    {
        // StatementDocumentReference: customs reference number (BTAE-21)
        if (!string.IsNullOrWhiteSpace(_Descriptor.CustomsReferenceNumber))
        {
            _Writer.WriteStartElement("cac", "StatementDocumentReference");
            _Writer.WriteElementString("cbc", "ID", _Descriptor.CustomsReferenceNumber);
            _Writer.WriteEndElement(); // !StatementDocumentReference
        }

        // OriginatorDocumentReference: the tender or lot reference (BT-17) is an additional referenced document
        // with type code 50 in the model (as in CII), UBL has a dedicated element for it
        foreach (var document in _Descriptor.AdditionalReferencedDocuments.Where(_IsTenderOrLotReference))
        {
            _Writer.WriteStartElement("cac", "OriginatorDocumentReference");
            _Writer.WriteElementString("cbc", "ID", document.ID); // BT-17
            _Writer.WriteEndElement(); // !OriginatorDocumentReference
        }
    } // !_WriteStatementAndOriginatorReferences()


    private static bool _IsTenderOrLotReference(AdditionalReferencedDocument document)
    {
        return document.TypeCode == AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse
               && document.AttachmentBinaryObject == null
               && !string.IsNullOrWhiteSpace(document.ID);
    } // !_IsTenderOrLotReference()


    /// <summary>
    /// Writes the payment means type code (BT-81) together with the payment means text (BT-82),
    /// which UBL carries as name attribute of the code.
    /// </summary>
    private void _writePaymentMeansCode()
    {
        _Writer.WriteStartElement("cbc", "PaymentMeansCode");
        if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.Information))
        {
            _Writer.WriteAttributeString("name", _Descriptor.PaymentMeans.Information); // BT-82
        }
        _Writer.WriteValue(_Descriptor.PaymentMeans.TypeCode.EnumToString()); // BT-81
        _Writer.WriteEndElement(); // !PaymentMeansCode

        // BT-9: the UBL CreditNote has no cbc:DueDate on document level, the due date is part of the payment means
        if (!_IsInvoiceAccordingToUBLSpecification(_Descriptor.Type))
        {
            var dueDate = _Descriptor.GetTradePaymentTerms().FirstOrDefault(x => x.DueDate != null)?.DueDate;
            if (dueDate != null)
            {
                _Writer.WriteElementString("cbc", "PaymentDueDate", _formatDate(dueDate.Value, false, true));
            }
        }
    } // !_writePaymentMeansCode()


    private void _WriteDocumentLevelAllowanceCharges(AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (tradeAllowanceCharge == null)
        {
            return;
        }

        _Writer.WriteStartElement("cac", "AllowanceCharge");

        _Writer.WriteElementString("cbc", "ChargeIndicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");

        if ((tradeAllowanceCharge is TradeAllowance { ReasonCode: not null } allowance))
        {
            _Writer.WriteStartElement("cbc", "AllowanceChargeReasonCode"); // BT-97                
            _ = allowance.ReasonCode.EnumToString<AllowanceReasonCodes>();
            _Writer.WriteValue(allowance.ReasonCode.EnumToString<AllowanceReasonCodes>());
            _Writer.WriteEndElement();
        }
        else if ((tradeAllowanceCharge is TradeCharge { ReasonCode: not null } charge))
        {
            _Writer.WriteStartElement("cbc", "AllowanceChargeReasonCode"); // BT-104
            _Writer.WriteValue(charge.ReasonCode.EnumToString<ChargeReasonCodes>());
            _Writer.WriteEndElement();
        }

        if (!string.IsNullOrWhiteSpace(tradeAllowanceCharge.Reason))
        {
            _Writer.WriteStartElement("cbc", "AllowanceChargeReason"); // BT-97 / BT-104
            _Writer.WriteValue(tradeAllowanceCharge.Reason);
            _Writer.WriteEndElement();
        }

        if (tradeAllowanceCharge.ChargePercentage.HasValue && tradeAllowanceCharge.BasisAmount != null)
        {
            _Writer.WriteStartElement("cbc", "MultiplierFactorNumeric");
            _Writer.WriteValue(_formatPercentage(tradeAllowanceCharge.ChargePercentage.Value));
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("cbc", "Amount"); // BT-92 / BT-99
        _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        _Writer.WriteValue(_formatAmount(tradeAllowanceCharge.ActualAmount));
        _Writer.WriteEndElement();

        if (tradeAllowanceCharge.BasisAmount != null)
        {
            _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-93 / BT-100
            _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatAmount(tradeAllowanceCharge.BasisAmount));
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("cac", "TaxCategory");
        _Writer.WriteElementString("cbc", "ID", tradeAllowanceCharge.Tax.CategoryCode.EnumToString());
        if (tradeAllowanceCharge.Tax?.Percent != null && tradeAllowanceCharge.Tax.CategoryCode is not (TaxCategoryCodes.O or TaxCategoryCodes.TTX)) // BR-O-06, BR-O-07, aligned-ibrp-048 (MY); exempt allowances keep the rate 0 (aligned-ibrp-e-06)
        {
            _Writer.WriteElementString("cbc", "Percent", _formatDecimal(tradeAllowanceCharge.Tax.Percent));
        }
        _Writer.WriteStartElement("cac", "TaxScheme");
        _Writer.WriteElementString("cbc", "ID", (tradeAllowanceCharge.Tax.TypeCode ?? TaxTypes.VAT).EnumToString());
        _Writer.WriteEndElement(); // cac:TaxScheme
        _Writer.WriteEndElement(); // cac:TaxCategory

        _Writer.WriteEndElement(); // !AllowanceCharge()            
    } // !_WriteDocumentLevelAllowanceCharges()


    private void _WriteTradeLineItem(TradeLineItem tradeLineItem, bool isInvoice = true, InvoiceFormatOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(tradeLineItem.AssociatedDocument.ParentLineID))
        {
            if (isInvoice)
            {
                _Writer.WriteStartElement("cac", "InvoiceLine");
            }
            else
            {
                _Writer.WriteStartElement("cac", "CreditNoteLine");
            }
        }
        else
        {
            if (isInvoice)
            {
                _Writer.WriteStartElement("cac", "SubInvoiceLine");
            }
            else
            {
                _Writer.WriteStartElement("cac", "SubCreditNoteLine");
            }
        }
        _Writer.WriteElementString("cbc", "ID", tradeLineItem.AssociatedDocument.LineID);

        if (tradeLineItem.AssociatedDocument?.Notes?.Count > 0)
        {
            // BT-127
            _Writer.WriteStartElement("cbc", "Note");
            _Writer.WriteValue(string.Join(Environment.NewLine, tradeLineItem.AssociatedDocument.Notes.Select(n => n.Content)));
            _Writer.WriteEndElement(); // cbc:Note
        }

        if (isInvoice)
        {
            _Writer.WriteStartElement("cbc", "InvoicedQuantity");
        }
        else
        {
            _Writer.WriteStartElement("cbc", "CreditedQuantity");
        }
        _Writer.WriteAttributeString("unitCode", tradeLineItem.UnitCode.EnumToString());
        // CIUS-PT allows three decimals for the quantity (DT-CIUS-PT-117)
        _Writer.WriteValue(_formatDecimal(tradeLineItem.BilledQuantity, _Descriptor.Profile == Profile.CIUSPT ? 3 : 4));
        _Writer.WriteEndElement(); // !InvoicedQuantity || CreditedQuantity

        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementLineMonetarySummationComment);
        var lineTotalAmount = 0m;
        if (tradeLineItem.LineTotalAmount.HasValue)
        {
            lineTotalAmount = tradeLineItem.LineTotalAmount.Value;
        }
        else
        {
            lineTotalAmount = tradeLineItem.NetUnitPrice * tradeLineItem.BilledQuantity;
            if (tradeLineItem.NetQuantity.HasValue && (tradeLineItem.NetQuantity.Value != 0))
            {
                lineTotalAmount /= tradeLineItem.NetQuantity.Value;
            }
        }
        _Writer.WriteStartElement("cbc", "LineExtensionAmount");
        _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        _Writer.WriteValue(_formatAmount(lineTotalAmount));
        _Writer.WriteEndElement(); // cbc:LineExtensionAmount

        // BT-133, cardinality 0..1
        var lineAccountingCost = tradeLineItem.ReceivableSpecifiedTradeAccountingAccounts?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.TradeAccountID));
        _Writer.WriteOptionalElementString("cbc", "AccountingCost", lineAccountingCost?.TradeAccountID);

        if (tradeLineItem.BillingPeriodStart.HasValue || tradeLineItem.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("cac", "InvoicePeriod");

            if (tradeLineItem.BillingPeriodStart.HasValue)
            {
                _Writer.WriteElementString("cbc", "StartDate", _formatDate(tradeLineItem.BillingPeriodStart.Value, false, true));
            }

            if (tradeLineItem.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteElementString("cbc", "EndDate", _formatDate(tradeLineItem.BillingPeriodEnd.Value, false, true));
            }

            _Writer.WriteEndElement(); // !InvoicePeriod
        }

        if (!string.IsNullOrWhiteSpace(tradeLineItem.BuyerOrderReferencedDocument?.LineID))
        {
            // the order itself (BT-13) is only given on document level
            _Writer.WriteStartElement("cac", "OrderLineReference");
            _Writer.WriteElementString("cbc", "LineID", tradeLineItem.BuyerOrderReferencedDocument.LineID); // BT-132
            _Writer.WriteEndElement(); // !OrderLineReference
        }

        if (tradeLineItem.AdditionalReferencedDocuments.Count > 0)
        {
            foreach (var document in tradeLineItem.AdditionalReferencedDocuments)
            {
                _Writer.WriteStartElement("cac", "DocumentReference");
                _Writer.WriteStartElement("cbc", "ID"); // BT-18, BT-22

                if (document.ReferenceTypeCode.HasValue)
                {
                    _Writer.WriteAttributeString("schemeID", document.ReferenceTypeCode.Value.EnumToString()); // BT-18-1
                }

                _Writer.WriteValue(document.ID);
                _Writer.WriteEndElement(); // !cbc:ID
                if (document.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("cbc", "DocumentTypeCode", document.TypeCode.Value.EnumToString<AdditionalReferencedDocumentTypeCode>());
                }
                _Writer.WriteOptionalElementString("cbc", "DocumentDescription", document.Name); // BT-123

                _Writer.WriteEndElement(); // !DocumentReference
            }
        }

        foreach (var specifiedTradeAllowanceCharge in tradeLineItem.GetSpecifiedTradeAllowances())
        {
            _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeAllowanceCharge);
        }

        foreach (var specifiedTradeAllowanceCharge in tradeLineItem.GetSpecifiedTradeCharges())
        {
            _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeAllowanceCharge);
        }

        var additionalTaxes = _GetAdditionalTaxes(tradeLineItem);
        if (additionalTaxes.Count > 0)
        {
            _WriteLineTaxTotal(tradeLineItem, additionalTaxes, Math.Round(lineTotalAmount, _AmountDecimals, MidpointRounding.AwayFromZero));
        }

        _Writer.WriteStartElement("cac", "Item");

        _Writer.WriteOptionalElementString("cbc", "Description", tradeLineItem.Description);
        _Writer.WriteElementString("cbc", "Name", tradeLineItem.Name);

        if (!string.IsNullOrWhiteSpace(tradeLineItem.BuyerAssignedID))
        {
            _Writer.WriteStartElement("cac", "BuyersItemIdentification");
            _Writer.WriteElementString("cbc", "ID", tradeLineItem.BuyerAssignedID);
            _Writer.WriteEndElement(); //!BuyersItemIdentification
        }

        if (!string.IsNullOrWhiteSpace(tradeLineItem.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification");
            _Writer.WriteElementString("cbc", "ID", tradeLineItem.SellerAssignedID);
            _Writer.WriteEndElement(); //!SellersItemIdentification
        }

        if (!string.IsNullOrWhiteSpace(tradeLineItem.GlobalID?.ID))
        {
            _Writer.WriteStartElement("cac", "StandardItemIdentification");
            _Writer.WriteStartElement("cbc", "ID"); // BT-157
            if (tradeLineItem.GlobalID.SchemeID.HasValue)
            {
                _Writer.WriteAttributeString("schemeID", tradeLineItem.GlobalID.SchemeID.Value.EnumToString()); // BT-157-1
            }
            _Writer.WriteValue(tradeLineItem.GlobalID.ID);
            _Writer.WriteEndElement(); // !ID
            _Writer.WriteEndElement(); //!StandardItemIdentification
        }

        if (!string.IsNullOrWhiteSpace(tradeLineItem.ServiceAccountingCode)) // BTAE-17
        {
            _Writer.WriteStartElement("cac", "AdditionalItemIdentification");
            _Writer.WriteStartElement("cbc", "ID");
            _Writer.WriteAttributeString("schemeID", "SAC");
            _Writer.WriteValue(tradeLineItem.ServiceAccountingCode);
            _Writer.WriteEndElement(); // !ID
            _Writer.WriteEndElement(); // !AdditionalItemIdentification
        }

        var classifications = tradeLineItem.GetDesignatedProductClassifications();
        if (_Descriptor.Profile == Profile.PintOM)
        {
            _WriteOmanItemCodes(tradeLineItem, classifications);
            // the ISIC code and the service type are written above, the item classification keeps the HS code (IBR-056-OM)
            classifications = [.. classifications.Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS)];
        }

        if (tradeLineItem.OriginTradeCountry.HasValue) // BT-159
        {
            _Writer.WriteStartElement("cac", "OriginCountry");
            _Writer.WriteElementString("cbc", "IdentificationCode", tradeLineItem.OriginTradeCountry.Value.EnumToString());
            _Writer.WriteEndElement(); // !OriginCountry
        }

        _WriteCommodityClassification(_Writer, classifications, _Descriptor.Profile == Profile.PintOM ? null : tradeLineItem.NatureCode, tradeLineItem.ItemTypeCode);

        //[UBL-SR-48] - Invoice lines shall have one and only one classified tax category.
        _Writer.WriteStartElement("cac", "ClassifiedTaxCategory");
        _Writer.WriteElementString("cbc", "ID", tradeLineItem.TaxCategoryCode.EnumToString());
        if (!_HasNoTaxRate(tradeLineItem.TaxCategoryCode)) // BR-O-05, aligned-ibrp-048 (MY)
        {
            _Writer.WriteElementString("cbc", "Percent", _formatDecimal(tradeLineItem.TaxPercent));
        }

        // PINT AE and OM require the exemption reason on exempt lines (ibr-167-ae, CL-05-OM, CL-10-OM); EN 16931 has it on the VAT breakdown only
        if (_Descriptor.Profile.In(Profile.PintAE, Profile.PintOM) && _AllowsExemptionReason(tradeLineItem.TaxCategoryCode))
        {
            if (tradeLineItem.TaxExemptionReasonCode.HasValue)
            {
                _Writer.WriteElementString("cbc", "TaxExemptionReasonCode", tradeLineItem.TaxExemptionReasonCode.Value.EnumToString());
            }
            _Writer.WriteOptionalElementString("cbc", "TaxExemptionReason", tradeLineItem.TaxExemptionReason);
        }

        _Writer.WriteStartElement("cac", "TaxScheme");
        _Writer.WriteElementString("cbc", "ID", (tradeLineItem.TaxType ?? TaxTypes.VAT).EnumToString()); // the tax scheme is mandatory, EN 16931 only knows VAT
        _Writer.WriteEndElement();// !TaxScheme

        _Writer.WriteEndElement();// !ClassifiedTaxCategory

        foreach (var additionalTax in additionalTaxes)
        {
            _WriteClassifiedTaxCategory(additionalTax);
        }

        _writeApplicableProductCharacteristics(_Writer, tradeLineItem.ApplicableProductCharacteristics);

        // CIUS-PT carries the exemption reason of an exempt line as item property (BR-CIUS-PT-17)
        if ((_Descriptor.Profile == Profile.CIUSPT) && (tradeLineItem.TaxCategoryCode is TaxCategoryCodes.E or TaxCategoryCodes.ISE))
        {
            var exemptionProperties = new List<ApplicableProductCharacteristic>();
            if (tradeLineItem.TaxExemptionReasonCode.HasValue)
            {
                exemptionProperties.Add(new ApplicableProductCharacteristic { Description = CiusPtExemptionReasonCodeProperty, Value = tradeLineItem.TaxExemptionReasonCode.Value.EnumToString() });
            }
            if (!string.IsNullOrWhiteSpace(tradeLineItem.TaxExemptionReason))
            {
                exemptionProperties.Add(new ApplicableProductCharacteristic { Description = CiusPtExemptionReasonProperty, Value = tradeLineItem.TaxExemptionReason });
            }
            _writeApplicableProductCharacteristics(_Writer, exemptionProperties);
        }

        if (!string.IsNullOrWhiteSpace(tradeLineItem.LotNumber)) // BTAE-24
        {
            _Writer.WriteStartElement("cac", "ItemInstance");
            _Writer.WriteStartElement("cac", "LotIdentification");
            _Writer.WriteElementString("cbc", "LotNumberID", tradeLineItem.LotNumber);
            _Writer.WriteEndElement(); // !LotIdentification
            _Writer.WriteEndElement(); // !ItemInstance
        }

        _Writer.WriteEndElement(); //!Item

        _Writer.WriteStartElement("cac", "Price");  // BG-29

        _WriteComment(_Writer, options, InvoiceCommentConstants.NetPriceProductTradePriceComment);
        _Writer.WriteStartElement("cbc", "PriceAmount");
        _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        // UBL-DT-01 explicitly excempts the price amount from the 2 decimal rule for amount elements,
        // thus allowing for 4 decimal places (needed for e.g. fuel prices)
        _Writer.WriteValue(_formatDecimal(tradeLineItem.NetUnitPrice, 4));
        _Writer.WriteEndElement();

        if (tradeLineItem.NetQuantity.HasValue)
        {
            _Writer.WriteStartElement("cbc", "BaseQuantity"); // BT-149
            _Writer.WriteAttributeString("unitCode", tradeLineItem.UnitCode.EnumToString()); // BT-150
            _Writer.WriteValue(_formatDecimal(tradeLineItem.NetQuantity));
            _Writer.WriteEndElement();
        }

        // EN 16931 allows one price discount (BT-147, UBL-SR-37) and no charge on the price (PEPPOL-EN16931-R044)
        var tradeAllowanceCharge = tradeLineItem.GetTradeAllowances().FirstOrDefault();
        if (tradeAllowanceCharge != null)
        {
            _Writer.WriteStartElement("cac", "AllowanceCharge");
            _Writer.WriteElementString("cbc", "ChargeIndicator", "false");

            _Writer.WriteStartElement("cbc", "Amount"); // BT-147
            _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatAmount(tradeAllowanceCharge.ActualAmount));
            _Writer.WriteEndElement();

            if (tradeAllowanceCharge.BasisAmount != null) // BT-148 is optional
            {
                _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-148
                _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
                _Writer.WriteValue(_formatAmount(tradeAllowanceCharge.BasisAmount));
                _Writer.WriteEndElement();
            }

            _Writer.WriteEndElement(); // !AllowanceCharge()
        }

        _Writer.WriteEndElement(); //!Price

        //Write sub invoice lines recursively
        foreach (var subTradeLineItem in _Descriptor.GetTradeLineItems().Where(t => t.AssociatedDocument.ParentLineID == tradeLineItem.AssociatedDocument.LineID))
        {
            _WriteTradeLineItem(subTradeLineItem, isInvoice, options);
        }

        _WriteItemPriceExtension(tradeLineItem, Math.Round(lineTotalAmount, _AmountDecimals, MidpointRounding.AwayFromZero));

        _Writer.WriteEndElement(); //!InvoiceLine
    }

    private void _WriteItemLevelSpecifiedTradeAllowanceCharge(AbstractTradeAllowanceCharge specifiedTradeAllowanceCharge)
    {
        _Writer.WriteStartElement("cac", "AllowanceCharge");
        _Writer.WriteElementString("cbc", "ChargeIndicator",
            specifiedTradeAllowanceCharge.ChargeIndicator ? "true" : "false"); // BG-28-0
        switch (specifiedTradeAllowanceCharge)
        {
            case TradeAllowance { ReasonCode: not null } allowance:
                _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReasonCode", allowance.ReasonCode.EnumToString()); // BT-140
                break;
            case TradeCharge { ReasonCode: not null } charge:
                _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReasonCode", charge.ReasonCode.EnumToString()); // BT-145
                break;
        }

        _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReason",
            specifiedTradeAllowanceCharge.Reason); // BT-139, BT-144

        if (specifiedTradeAllowanceCharge.ChargePercentage.HasValue)
        {
            _Writer.WriteOptionalElementString("cbc", "MultiplierFactorNumeric",
                _formatPercentage(specifiedTradeAllowanceCharge.ChargePercentage));
        }

        _Writer.WriteStartElement("cbc", "Amount");
        _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        _Writer.WriteValue(_formatAmount(specifiedTradeAllowanceCharge.ActualAmount));
        _Writer.WriteEndElement(); // !Amount
        if (specifiedTradeAllowanceCharge.BasisAmount.HasValue)
        {
            _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-137, BT-142
            _Writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatAmount(specifiedTradeAllowanceCharge.BasisAmount));
            _Writer.WriteEndElement(); // !BaseAmount
        }

        _Writer.WriteEndElement(); // !AllowanceCharge
    }


    /// <summary>
    /// Payment card (BG-18)
    /// </summary>
    private void _WriteCardAccount(FinancialCard card)
    {
        _Writer.WriteStartElement("cac", "CardAccount", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
        _Writer.WriteElementString("cbc", "PrimaryAccountNumberID", card.Id); // BT-87
        // cbc:NetworkID is mandatory in UBL but has no EN 16931 business term
        _Writer.WriteElementString("cbc", "NetworkID", string.IsNullOrWhiteSpace(card.NetworkID) ? "NA" : card.NetworkID);
        _Writer.WriteOptionalElementString("cbc", "HolderName", card.CardholderName); // BT-88
        _Writer.WriteEndElement(); //!CardAccount
    } // !_WriteCardAccount()


    /// <summary>
    /// UBL codes BT-8 with UNTDID 2005 (3, 35, 432), CII with UNTDID 2475 (5, 29, 72)
    /// </summary>
    private static string _MapTaxPointDateCode(DateTypeCodes code)
    {
        return code switch
        {
            DateTypeCodes.InvoiceDate => "3",
            DateTypeCodes.DeliveryDate => "35",
            DateTypeCodes.PaymentDate => "432",
            _ => null
        };
    } // !_MapTaxPointDateCode()


    /// <summary>
    /// Allowance/charge percentage (BT-94, BT-101, BT-138, BT-143) with two to four decimals. Rounding to two decimals
    /// could break amount = base amount * percentage / 100 (PEPPOL-EN16931-R040) for percentages such as 4.434325.
    /// </summary>
    private static string _formatPercentage(decimal? value)
    {
        return value.HasValue
            ? Math.Round(value.Value, 4, MidpointRounding.AwayFromZero).ToString("0.00##", System.Globalization.CultureInfo.InvariantCulture)
            : string.Empty;
    } // !_formatPercentage()


    /// <summary>
    /// Tax categories without a tax rate: outside the scope of VAT (O), and the Malaysian tourism tax (TTX),
    /// which is a flat amount per night
    /// </summary>
    /// <summary>
    /// Further line taxes that are written: only Peppol PINT allows more than one tax category on a line (UBL-SR-48).
    /// </summary>
    private List<TradeLineItemTax> _GetAdditionalTaxes(TradeLineItem tradeLineItem)
    {
        if (!_Descriptor.Profile.IsPint() || (tradeLineItem.AdditionalTaxes == null))
        {
            return [];
        }
        return [.. tradeLineItem.AdditionalTaxes.Where(t => t?.CategoryCode != null)];
    } // !_GetAdditionalTaxes()


    private static decimal _GetAdditionalTaxAmount(TradeLineItem tradeLineItem, TradeLineItemTax tax, decimal lineNetAmount)
    {
        if (tax.TaxAmount.HasValue)
        {
            return tax.TaxAmount.Value;
        }
        if (tax.PerUnitAmount.HasValue)
        {
            return Math.Round(tax.PerUnitAmount.Value * tradeLineItem.BilledQuantity, 2, MidpointRounding.AwayFromZero);
        }
        return Math.Round(lineNetAmount * (tax.Percent ?? 0m) / 100m, 2, MidpointRounding.AwayFromZero);
    } // !_GetAdditionalTaxAmount()


    /// <summary>
    /// Line-level cac:TaxTotal with the further taxes of the line (Peppol PINT, e.g. Malaysian tourism tax, aligned-ibrp-ttx-09).
    /// The main tax of the line is part of the document tax breakdown only.
    /// </summary>
    private void _WriteLineTaxTotal(TradeLineItem tradeLineItem, List<TradeLineItemTax> additionalTaxes, decimal lineNetAmount)
    {
        var amounts = additionalTaxes.Select(t => _GetAdditionalTaxAmount(tradeLineItem, t, lineNetAmount)).ToList();

        _Writer.WriteStartElement("cac", "TaxTotal");
        _writeOptionalAmount(_Writer, "cbc", "TaxAmount", amounts.Sum(), forceCurrency: true);
        for (int i = 0; i < additionalTaxes.Count; i++)
        {
            var tax = additionalTaxes[i];
            _Writer.WriteStartElement("cac", "TaxSubtotal");
            _writeOptionalAmount(_Writer, "cbc", "TaxableAmount", lineNetAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "TaxAmount", amounts[i], forceCurrency: true);
            if (tax.BaseUnitMeasure.HasValue)
            {
                _Writer.WriteStartElement("cbc", "BaseUnitMeasure");
                _Writer.WriteAttributeString("unitCode", tax.BaseUnitMeasure.Value.EnumToString());
                _Writer.WriteValue("1");
                _Writer.WriteEndElement(); // !BaseUnitMeasure
            }
            _writeOptionalAmount(_Writer, "cbc", "PerUnitAmount", tax.PerUnitAmount, forceCurrency: true);
            _WriteTaxCategory("TaxCategory", tax);
            _Writer.WriteEndElement(); // !TaxSubtotal
        }
        _Writer.WriteEndElement(); // !TaxTotal
    } // !_WriteLineTaxTotal()


    private void _WriteClassifiedTaxCategory(TradeLineItemTax tax)
    {
        _WriteTaxCategory("ClassifiedTaxCategory", tax);
    } // !_WriteClassifiedTaxCategory()


    private void _WriteTaxCategory(string elementName, TradeLineItemTax tax)
    {
        _Writer.WriteStartElement("cac", elementName);
        _Writer.WriteElementString("cbc", "ID", tax.CategoryCode.EnumToString());
        if (tax.Percent.HasValue && !_HasNoTaxRate(tax.CategoryCode))
        {
            _Writer.WriteElementString("cbc", "Percent", _formatDecimal(tax.Percent.Value));
        }
        if ((_Descriptor.Profile == Profile.PintOM) && _AllowsExemptionReason(tax.CategoryCode))
        {
            // exempt and zero rated allowances and charges carry the reason of their VAT breakdown (IBR-062-OM, IBR-064-OM)
            var breakdown = _Descriptor.Taxes.FirstOrDefault(t => (t.CategoryCode == tax.CategoryCode) && t.ExemptionReasonCode.HasValue);
            if (breakdown != null)
            {
                _Writer.WriteElementString("cbc", "TaxExemptionReasonCode", breakdown.ExemptionReasonCode.Value.EnumToString());
                _Writer.WriteOptionalElementString("cbc", "TaxExemptionReason", breakdown.ExemptionReason);
            }
        }
        _Writer.WriteStartElement("cac", "TaxScheme");
        _Writer.WriteElementString("cbc", "ID", (tax.TypeCode ?? TaxTypes.VAT).EnumToString());
        _Writer.WriteEndElement(); // !TaxScheme
        _Writer.WriteEndElement(); // !TaxCategory / ClassifiedTaxCategory
    } // !_WriteTaxCategory()


    /// <summary>
    /// PINT OM gives the reason for exempt and zero rated items and breakdowns, never for out of scope ones (IBR-069-OM, IBR-070-OM)
    /// </summary>
    private bool _AllowsExemptionReason(TaxCategoryCodes? categoryCode) => _Descriptor.Profile == Profile.PintOM
        ? categoryCode is TaxCategoryCodes.E or TaxCategoryCodes.Z
        : _AllowsTaxExemptionReason(categoryCode);


    private bool _HasNoTaxRate(TaxCategoryCodes? categoryCode)
    {
        // PINT AE: exempt lines and breakdowns carry no rate (aligned-ibrp-e-05, ibr-119-ae) and PINT OM (ALIGNED-IBRP-E-05-OM), unlike EN 16931 (BR-E-05)
        return categoryCode is TaxCategoryCodes.O or TaxCategoryCodes.TTX
               || ((categoryCode == TaxCategoryCodes.E) && _Descriptor.Profile.In(Profile.PintAE, Profile.PintOM));
    } // !_HasNoTaxRate()


    /// <summary>
    /// The item codes of PINT OM: the ISIC code (BTOM-033, classification CC) and the goods or services flag (BTOM-019, NatureCode G or S)
    /// with the service type (BTOM-034, classification MP)
    /// </summary>
    private void _WriteOmanItemCodes(TradeLineItem tradeLineItem, List<DesignatedProductClassification> classifications)
    {
        foreach (var isic in classifications.Where(c => (c.ListID == DesignatedProductClassificationClassCodes.CC) && !string.IsNullOrWhiteSpace(c.ClassCode)))
        {
            _Writer.WriteStartElement("cac", "AdditionalItemIdentification");
            _Writer.WriteStartElement("cbc", "ID");
            _Writer.WriteAttributeString("schemeName", "CC");
            _Writer.WriteValue(isic.ClassCode.Trim());
            _Writer.WriteEndElement(); // !ID
            _Writer.WriteEndElement(); // !AdditionalItemIdentification
        }

        var serviceType = classifications.FirstOrDefault(c => (c.ListID == DesignatedProductClassificationClassCodes.MP) && !string.IsNullOrWhiteSpace(c.ClassCode))?.ClassCode.Trim();
        if (string.IsNullOrWhiteSpace(tradeLineItem.NatureCode) && (serviceType == null))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "ItemSpecificationDocumentReference");
        _Writer.WriteStartElement("cbc", "ID");
        _Writer.WriteAttributeString("schemeName", "MP");
        _Writer.WriteValue(serviceType ?? OmanNoServiceType);
        _Writer.WriteEndElement(); // !ID
        _Writer.WriteOptionalElementString("cbc", "DocumentTypeCode", tradeLineItem.NatureCode?.Trim());
        _Writer.WriteEndElement(); // !ItemSpecificationDocumentReference
    } // !_WriteOmanItemCodes()


    /// <summary>
    /// Line amount including tax (BTAE-10) and line tax amount (BTAE-08) in cac:ItemPriceExtension.
    /// For PINT AE they are required and calculated if not given.
    /// </summary>
    private void _WriteItemPriceExtension(TradeLineItem tradeLineItem, decimal lineNetAmount)
    {
        var lineTaxAmount = tradeLineItem.LineTaxAmount;
        var lineTotalAmount = tradeLineItem.LineTotalAmountIncludingTax;

        if (_Descriptor.Profile.In(Profile.PintAE, Profile.PintOM))
        {
            // PINT AE: exempt lines have no line tax amount (ibr-163-ae), zero rated and reverse charge lines a zero one (ibr-165-ae, ibr-162-ae);
            // PINT OM: every line has one, zero for exempt, zero rated and out of scope lines (IBR-038-OM, IBR-039-OM, IBR-054-OM, IBR-077-OM)
            if ((tradeLineItem.TaxCategoryCode == TaxCategoryCodes.E) && (_Descriptor.Profile == Profile.PintAE))
            {
                lineTaxAmount = null;
            }
            else if (!lineTaxAmount.HasValue)
            {
                lineTaxAmount = tradeLineItem.TaxCategoryCode is TaxCategoryCodes.Z or TaxCategoryCodes.AE or TaxCategoryCodes.O or TaxCategoryCodes.E
                    ? 0m
                    : Math.Round(lineNetAmount * tradeLineItem.TaxPercent / 100m, _AmountDecimals, MidpointRounding.AwayFromZero);
            }

            lineTotalAmount ??= lineNetAmount + (lineTaxAmount ?? 0m);
        }

        if (!lineTotalAmount.HasValue && !lineTaxAmount.HasValue)
        {
            return;
        }

        _Writer.WriteStartElement("cac", "ItemPriceExtension");
        _writeOptionalAmount(_Writer, "cbc", "Amount", lineTotalAmount, forceCurrency: true); // BTAE-10
        if (lineTaxAmount.HasValue)
        {
            _Writer.WriteStartElement("cac", "TaxTotal");
            _writeOptionalAmount(_Writer, "cbc", "TaxAmount", lineTaxAmount, forceCurrency: true); // BTAE-08
            _Writer.WriteEndElement(); // !TaxTotal
        }
        _Writer.WriteEndElement(); // !ItemPriceExtension
    } // !_WriteItemPriceExtension()


    /// <summary>
    /// Tax scheme of a party tax registration: the scheme of the original invoice if it was read from UBL,
    /// otherwise derived from the registration type and the profile
    /// </summary>
    private string _GetTaxSchemeID(TaxRegistration tax)
    {
        if (!string.IsNullOrWhiteSpace(tax.TaxSchemeID))
        {
            return tax.TaxSchemeID;
        }

        // Australia, New Zealand and Singapore levy GST, the seller GST identifier uses tax scheme "GST" (e.g. BR-105-GST-SG)
        if ((tax.SchemeID == TaxRegistrationSchemeID.VA) && _Descriptor.Profile.In(Profile.PintAUNZ, Profile.PintSG))
        {
            return "GST";
        }

        // Serbia writes the seller tax registration (BT-32) with the tax scheme "RS-VAT-STATUS" (RSR-12)
        if ((tax.SchemeID == TaxRegistrationSchemeID.FC) && (_Descriptor.Profile == Profile.SRBDT))
        {
            return "RS-VAT-STATUS";
        }

        // Peppol uses "TAX" for the local tax registration (BT-32), e.g. in the Norwegian rule NO-R-002
        if ((tax.SchemeID == TaxRegistrationSchemeID.FC) && _Descriptor.Profile.IsPeppol())
        {
            return "TAX";
        }

        return UBLTaxRegistrationSchemeIDMapper.Map(tax.SchemeID);
    } // !_GetTaxSchemeID()


    private void _WriteCommodityClassification(ProfileAwareXmlTextWriter writer, List<DesignatedProductClassification> designatedProductClassifications,
        string natureCode = null, string itemTypeCode = null)
    {
        var classifications = (designatedProductClassifications ?? []).Where(c => c.ListID != null).ToList();

        // PINT AE puts the nature code (BTAE-09) and item type (BTAE-13) into the first classification
        var hasUaeCodes = !string.IsNullOrWhiteSpace(natureCode) || !string.IsNullOrWhiteSpace(itemTypeCode);
        if (hasUaeCodes && (classifications.Count == 0))
        {
            writer.WriteStartElement("cac", "CommodityClassification");
            writer.WriteOptionalElementString("cbc", "NatureCode", natureCode);
            writer.WriteOptionalElementString("cbc", "CommodityCode", itemTypeCode);
            writer.WriteEndElement(); // !CommodityClassification
            return;
        }

        // one CommodityClassification per code: it holds exactly one ItemClassificationCode (PEPPOL-EN16931-R246)
        for (var i = 0; i < classifications.Count; i++)
        {
            var classification = classifications[i];

            writer.WriteStartElement("cac", "CommodityClassification");
            if (i == 0)
            {
                writer.WriteOptionalElementString("cbc", "NatureCode", natureCode);
                writer.WriteOptionalElementString("cbc", "CommodityCode", itemTypeCode);
            }
            writer.WriteStartElement("cbc", "ItemClassificationCode"); // BT-158
            _Writer.WriteAttributeString("listID", classification.ListID.EnumToString()); // BT-158-1

            if (!string.IsNullOrWhiteSpace(classification.ListVersionID))
            {
                _Writer.WriteAttributeString("listVersionID", classification.ListVersionID); // BT-158-2
            }

            // no name attribute in Peppol Billing!
            writer.WriteValue(classification.ClassCode);

            writer.WriteEndElement(); // !ItemClassificationCode
            writer.WriteEndElement(); // !CommodityClassification
        }
    } // !_WriteCommodityClassification()


    private void _writeOptionalParty(ProfileAwareXmlTextWriter writer, PartyTypes partyType, Party party, Contact contact = null, ElectronicAddress ElectronicAddress = null, List<TaxRegistration> taxRegistrations = null)
    {
        // filter according to https://github.com/stephanstapel/ZUGFeRD-csharp/pull/221
        switch (partyType)
        {
            case PartyTypes.Unknown:
                return;
            case PartyTypes.SellerTradeParty:
                break;
            case PartyTypes.BuyerTradeParty:
                break;
            case PartyTypes.SellerTaxRepresentativeTradeParty:
                break;
            case PartyTypes.ShipFromTradeParty:
                return;
            case PartyTypes.ShipToTradeParty: // ship to trade party/ cac:Delivery has very minimized information, thus generic _writeOptionalParty() cannot be used
                return;
            default:
                return;
        }

        if (party != null)
        {
            switch (partyType)
            {
                case PartyTypes.SellerTradeParty:
                    writer.WriteStartElement("cac", "AccountingSupplierParty");
                    break;
                case PartyTypes.BuyerTradeParty:
                    writer.WriteStartElement("cac", "AccountingCustomerParty");
                    break;
                case PartyTypes.SellerTaxRepresentativeTradeParty:
                    writer.WriteStartElement("cac", "TaxRepresentativeParty");
                    break;
            }

            // TaxRepresentativeParty is already of type PartyType in UBL, no nested cac:Party needed
            if (partyType != PartyTypes.SellerTaxRepresentativeTradeParty)
                writer.WriteStartElement("cac", "Party");

            if (!string.IsNullOrWhiteSpace(ElectronicAddress?.Address))
            {
                writer.WriteStartElement("cbc", "EndpointID");
                writer.WriteAttributeString("schemeID", ElectronicAddress.ElectronicAddressSchemeID.EnumToString());
                writer.WriteValue(ElectronicAddress.Address);
                writer.WriteEndElement();
            }

            if (partyType == PartyTypes.SellerTradeParty)
            {
                // This is the identification of the seller, not the buyer
                if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPACreditorIdentifier))
                {
                    writer.WriteStartElement("cac", "PartyIdentification");
                    writer.WriteStartElement("cbc", "ID"); // BT-90
                    writer.WriteAttributeString("schemeID", "SEPA");
                    writer.WriteValue(_Descriptor.PaymentMeans.SEPACreditorIdentifier);
                    writer.WriteEndElement();//!ID
                    writer.WriteEndElement();//!PartyIdentification
                }
                // no 'else' because the cardinality is 0..n
                if ((party.ID != null) && (!string.IsNullOrWhiteSpace(party.ID.ID)))
                {
                    writer.WriteStartElement("cac", "PartyIdentification");
                    writer.WriteStartElement("cbc", "ID"); // BT-29
                    // 'SchemeID' is optional
                    if (party.ID.SchemeID.HasValue)
                    {
                        writer.WriteAttributeString("schemeID", party.ID.SchemeID.Value.EnumToString());
                    }
                    writer.WriteValue(party.ID.ID);
                    writer.WriteEndElement();//!ID
                    writer.WriteEndElement();//!PartyIdentification
                }
            }
            else if (partyType == PartyTypes.BuyerTradeParty)
            {
                if ((party.GlobalID != null) && (!string.IsNullOrWhiteSpace(party.GlobalID.ID)))
                {
                    writer.WriteStartElement("cac", "PartyIdentification");
                    writer.WriteStartElement("cbc", "ID");

                    if (party.GlobalID.SchemeID.HasValue)
                    {
                        writer.WriteAttributeString("schemeID", party.GlobalID.SchemeID.Value.EnumToString());
                    }
                    writer.WriteValue(party.GlobalID.ID);
                    writer.WriteEndElement();//!ID
                    writer.WriteEndElement();//!PartyIdentification
                }
                else if ((party.ID != null) && (!string.IsNullOrWhiteSpace(party.ID.ID)))
                {
                    writer.WriteStartElement("cac", "PartyIdentification");
                    writer.WriteStartElement("cbc", "ID");

                    if (party.ID.SchemeID.HasValue)
                    {
                        writer.WriteAttributeString("schemeID", party.ID.SchemeID.Value.EnumToString());
                    }

                    writer.WriteValue(party.ID.ID);
                    writer.WriteEndElement();//!ID
                    writer.WriteEndElement();//!PartyIdentification
                }
            }

            // the tax representative has no legal entity in UBL, its name (BT-62) is the party name (BR-18)
            var partyName = party.SpecifiedLegalOrganization?.TradingBusinessName;
            if (partyType == PartyTypes.SellerTaxRepresentativeTradeParty && !string.IsNullOrWhiteSpace(party.Name))
            {
                partyName = party.Name;
            }

            if (!string.IsNullOrWhiteSpace(partyName))
            {
                writer.WriteStartElement("cac", "PartyName");
                writer.WriteStartElement("cbc", "Name");
                writer.WriteValue(partyName);
                writer.WriteEndElement();//!Name
                writer.WriteEndElement();//!PartyName
            }

            writer.WriteStartElement("cac", "PostalAddress");
            _Writer.WriteOptionalElementString("cbc", "StreetName", party.Street);
            _Writer.WriteOptionalElementString("cbc", "AdditionalStreetName", party.Street2);
            _Writer.WriteOptionalElementString("cbc", "CityName", party.City); // BT-37, optional
            _Writer.WriteOptionalElementString("cbc", "PostalZone", party.Postcode); // BT-38, optional
            _Writer.WriteOptionalElementString("cbc", "CountrySubentity", party.CountrySubdivisionName);
            if (!string.IsNullOrWhiteSpace(party.AddressLine3))
            {
                writer.WriteStartElement("cac", "AddressLine");
                _Writer.WriteOptionalElementString("cbc", "Line", party.AddressLine3);
                writer.WriteEndElement(); //!AddressLine
            }

            writer.WriteStartElement("cac", "Country");
            if (party.Country.HasValue)
            {
                _Writer.WriteElementString("cbc", "IdentificationCode", party.Country.Value.EnumToString());
            }
            writer.WriteEndElement(); //!Country

            writer.WriteEndElement(); //!PostalTradeAddress


            if (taxRegistrations != null)
            {
                foreach (var tax in taxRegistrations.Where(t => !string.IsNullOrWhiteSpace(t.No))) // PEPPOL-EN16931-R008: no empty CompanyID
                {
                    _Writer.WriteStartElement("cac", "PartyTaxScheme");
                    _Writer.WriteElementString("cbc", "CompanyID", tax.No);
                    _Writer.WriteStartElement("cac", "TaxScheme");
                    // cbc:ID is optional in cac:TaxScheme, it is left out for an unknown scheme.
                    var taxSchemeID = _GetTaxSchemeID(tax);
                    _Writer.WriteOptionalElementString("cbc", "ID", taxSchemeID);
                    _Writer.WriteEndElement(); //!TaxScheme
                    _Writer.WriteEndElement(); //!PartyTaxScheme
                }
            }
                
            if ((partyType != PartyTypes.SellerTaxRepresentativeTradeParty)
                && ((party.SpecifiedLegalOrganization != null) || !string.IsNullOrWhiteSpace(party.Description) || !string.IsNullOrWhiteSpace(party.Name)))
            {
                writer.WriteStartElement("cac", "PartyLegalEntity");

                if ((party.SpecifiedLegalOrganization != null) || !string.IsNullOrWhiteSpace(party.Name))
                {
                    writer.WriteOptionalElementString("cbc", "RegistrationName", party.Name);

                    if (party.SpecifiedLegalOrganization?.ID != null && !string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization.ID.ID))
                    {
                        //Party legal registration identifier (BT-30)
                        _Writer.WriteStartElement("cbc", "CompanyID");

                        if (party.SpecifiedLegalOrganization.ID.SchemeID.HasValue)
                        {
                            _Writer.WriteAttributeString("schemeID", party.SpecifiedLegalOrganization.ID.SchemeID.Value.EnumToString());
                        }
                        // PINT AE: registration type (BTAE-15, BTAE-16) and issuing authority or passport country (BTAE-11/12/18/19)
                        if (!string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization.RegistrationTypeCode))
                        {
                            _Writer.WriteAttributeString("schemeAgencyID", party.SpecifiedLegalOrganization.RegistrationTypeCode);
                        }
                        if (!string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization.RegistrationAuthority))
                        {
                            _Writer.WriteAttributeString("schemeAgencyName", party.SpecifiedLegalOrganization.RegistrationAuthority);
                        }
                        _Writer.WriteValue(party.SpecifiedLegalOrganization.ID.ID);
                        _Writer.WriteEndElement(); // !CompanyID
                    }
                }

                //Party additional legal information (BT-33)
                _Writer.WriteOptionalElementString("cbc", "CompanyLegalForm", party.Description);

                writer.WriteEndElement(); //!PartyLegalEntity
            }

            if (contact != null)
            {
                writer.WriteStartElement("cac", "Contact");
                writer.WriteOptionalElementString("cbc", "Name", contact.Name);
                writer.WriteOptionalElementString("cbc", "Telephone", contact.PhoneNo);
                writer.WriteOptionalElementString("cbc", "ElectronicMail", contact.EmailAddress);
                writer.WriteEndElement(); // !Contact
            }

            if (partyType != PartyTypes.SellerTaxRepresentativeTradeParty)
                writer.WriteEndElement(); //!Party

            // operator who issued the invoice (HR-CIUS: HR-BT-4, HR-BT-5)
            if ((partyType == PartyTypes.SellerTradeParty) && (!string.IsNullOrWhiteSpace(_Descriptor.OperatorName) || !string.IsNullOrWhiteSpace(_Descriptor.OperatorID)))
            {
                writer.WriteStartElement("cac", "SellerContact");
                writer.WriteOptionalElementString("cbc", "ID", _Descriptor.OperatorID);
                writer.WriteOptionalElementString("cbc", "Name", _Descriptor.OperatorName);
                writer.WriteEndElement(); // !SellerContact
            }
            _Writer.WriteEndElement(); //!*TradeParty
        }
    } // !_writeOptionalParty()

    /// <summary>
    /// Writes the payee (BG-10). In UBL the payee only carries its identifier (BT-60),
    /// its name (BT-59) and its legal registration identifier (BT-61).
    /// </summary>
    private static void _writePayeeParty(ProfileAwareXmlTextWriter writer, Party payee)
    {
        if (payee == null)
        {
            return;
        }

        writer.WriteStartElement("cac", "PayeeParty");

        var id = !string.IsNullOrWhiteSpace(payee.GlobalID?.ID) ? payee.GlobalID : payee.ID;
        if (!string.IsNullOrWhiteSpace(id?.ID))
        {
            writer.WriteStartElement("cac", "PartyIdentification");
            writer.WriteStartElement("cbc", "ID"); // BT-60
            if (id.SchemeID.HasValue)
            {
                writer.WriteAttributeString("schemeID", id.SchemeID.Value.EnumToString()); // BT-60-1
            }
            writer.WriteValue(id.ID);
            writer.WriteEndElement(); // !ID
            writer.WriteEndElement(); // !PartyIdentification
        }

        if (!string.IsNullOrWhiteSpace(payee.Name))
        {
            writer.WriteStartElement("cac", "PartyName");
            writer.WriteElementString("cbc", "Name", payee.Name); // BT-59
            writer.WriteEndElement(); // !PartyName
        }

        var legalId = payee.SpecifiedLegalOrganization?.ID;
        if (!string.IsNullOrWhiteSpace(legalId?.ID))
        {
            writer.WriteStartElement("cac", "PartyLegalEntity");
            writer.WriteStartElement("cbc", "CompanyID"); // BT-61
            if (legalId.SchemeID.HasValue)
            {
                writer.WriteAttributeString("schemeID", legalId.SchemeID.Value.EnumToString()); // BT-61-1
            }
            writer.WriteValue(legalId.ID);
            writer.WriteEndElement(); // !CompanyID
            writer.WriteEndElement(); // !PartyLegalEntity
        }

        writer.WriteEndElement(); // !PayeeParty
    } // !_writePayeeParty()

    private static void _writeApplicableProductCharacteristics(ProfileAwareXmlTextWriter writer, List<ApplicableProductCharacteristic> productCharacteristics)
    {

        if (productCharacteristics.Count > 0)
        {
            foreach (var characteristic in productCharacteristics)
            {
                writer.WriteStartElement("cac", "AdditionalItemProperty");
                writer.WriteElementString("cbc", "Name", characteristic.Description);
                writer.WriteElementString("cbc", "Value", characteristic.Value);
                writer.WriteEndElement();
            }
        }
    } // !_writeApplicableProductCharacteristics()

    private static void _writeNotes(ProfileAwareXmlTextWriter writer, List<Note> notes)
    {
        if (notes.Count > 0)
        {
            foreach (var note in notes)
            {
                // BT-21: UBL has no element for the subject code, it is prefixed to the text (Peppol BIS 3 / XRechnung)
                var content = note.SubjectCode.HasValue
                    ? $"#{note.SubjectCode.Value.EnumToString()}#{note.Content}"
                    : note.Content;
                writer.WriteElementString("cbc", "Note", content);
            }
        }
    } // !_writeNotes()

    /// <summary>
    /// Decimals of the amounts: PINT OM writes the baisa of the Omani rial (IBR-DEC-03-OM), everything else two
    /// </summary>
    private int _AmountDecimals => _Descriptor.Profile == Profile.PintOM ? 3 : 2;


    private string _formatAmount(decimal? value) => _formatDecimal(value, _AmountDecimals);


    private void _writeOptionalAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, int numDecimals = 2, bool forceCurrency = false, Profile profile = Profile.Unknown)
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
        writer.WriteValue(_formatDecimal(value.Value, numDecimals == 2 ? _AmountDecimals : numDecimals));
        writer.WriteEndElement(); // !tagName
    } // !_writeOptionalAmount()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        throw new NotImplementedException();
    }


    /// <summary>
    /// Item property names that CIUS-PT uses for the exemption reason code and text of an exempt line
    /// </summary>
    internal const string CiusPtExemptionReasonCodeProperty = "#TAXEXEMPTIONREASONCODE@CLASSIFIEDTAXCATEGORY#";
    internal const string CiusPtExemptionReasonProperty = "#TAXEXEMPTIONREASON@CLASSIFIEDTAXCATEGORY#";

    /// <summary>
    /// The service type of PINT OM for goods and services without a service type (BTOM-034, code list CL-12-OM)
    /// </summary>
    internal const string OmanNoServiceType = "00000000";


    private static bool _IsInvoiceAccordingToUBLSpecification(InvoiceType type)
    {
        return type switch
        {
            // 71
            InvoiceType.RequestForPayment or InvoiceType.DebitNoteRelatedToGoodsOrServices or InvoiceType.MeteredServicesInvoice or InvoiceType.DebitnoteRelatedToFinancialAdjustments or InvoiceType.TaxNotification or InvoiceType.FinalPaymentRequestBasedOnCompletionOfWork or InvoiceType.PaymentRequestForCompletedUnits or InvoiceType.PartialInvoice or InvoiceType.CommercialInvoiceWithPackingList or InvoiceType.Invoice or InvoiceType.CommissionNote or InvoiceType.DebitNote or InvoiceType.Correction or InvoiceType.PrepaymentInvoice or InvoiceType.TaxInvoice or InvoiceType.SelfBilledInvoice or InvoiceType.FactoredInvoice or InvoiceType.ConsignmentInvoice or InvoiceType.ForwardersInvoiceDiscrepancyReport or InvoiceType.InsurersInvoice or InvoiceType.ForwardersInvoice or InvoiceType.FreightInvoice or InvoiceType.ClaimNotification or InvoiceType.ConsularInvoice or InvoiceType.PartialConstructionInvoice or InvoiceType.PartialFinalConstructionInvoice or InvoiceType.FinalConstructionInvoice or InvoiceType.OutOfScopeOfVatInvoice
                or InvoiceType.InvoicePT or InvoiceType.SimplifiedInvoicePT or InvoiceType.InvoiceReceiptPT or InvoiceType.DebitNotePT or InvoiceType.PremiumReceiptPT
                or InvoiceType.ReversalReceiptPT or InvoiceType.CoinsurerAllocationPT or InvoiceType.LeadCoinsurerAllocationPT or InvoiceType.AcceptedReinsurancePT => true,
            // 81
            InvoiceType.CreditNoteRelatedToGoodsOrServices or InvoiceType.CreditNoteRelatedToFinancialAdjustments or InvoiceType.CreditNote or InvoiceType.FactoredCreditNote or InvoiceType.ForwardersCreditNote or InvoiceType.CreditNotePT => false,
            _ => throw new NotImplementedException($"Invoice type {type} not implemented in UBL writer.")
        };
    } // !_IsInvoiceAccordingToUBLSpecification()
}
