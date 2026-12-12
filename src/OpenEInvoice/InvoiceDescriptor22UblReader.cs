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
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;


namespace OpenEInvoice;

internal class InvoiceDescriptor22UBLReader : IInvoiceDescriptorReader
{
    // BT-21 as prefix of the note text: #ADU#text
    private static readonly Regex _NoteSubjectCodePrefix = new Regex("^#([A-Za-z0-9]{3})#(.*)$", RegexOptions.Singleline, TimeSpan.FromSeconds(1));

    /// <summary>
    /// Parses the ZUGFeRD invoice from the given stream.
    ///
    /// Make sure that the stream is open, otherwise an IllegalStreamException exception is thrown.
    /// Important: the stream will not be closed by this function.
    /// </summary>
    /// <param name="stream">The stream to read, positioned at the start of the invoice</param>
    /// <returns>The parsed ZUGFeRD invoice</returns>
    /// <remarks>BT-110 wird bei fehlender Währungszuordnung nur aus einer strukturell eindeutigen Kopfgruppe gelesen (R053).</remarks>
    public override InvoiceDescriptor Load(Stream stream)
    {
        if (!stream.CanRead)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        doc.Load(stream);
        var nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);

        // decide on the parsed root element, the namespace prefix of the root element is arbitrary
        XmlNode baseNode = doc.DocumentElement;
        var isInvoice = baseNode.LocalName != "CreditNote";

        nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
        nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");

        var typeSelector = "//cbc:InvoiceTypeCode";
        var tradeLineItemSelector = "//cac:InvoiceLine";
        if (!isInvoice)
        {
            typeSelector = "//cbc:CreditNoteTypeCode";
            tradeLineItemSelector = "//cac:CreditNoteLine";
        }

        var retval = new InvoiceDescriptor
        {
            IsTest = XmlUtils.NodeAsBool(doc.DocumentElement, "//cbc:TestIndicator", nsmgr, false),
            BusinessProcess = XmlUtils.NodeAsString(doc.DocumentElement, "//cbc:ProfileID", nsmgr),
            Profile = _ReadProfile(XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:CustomizationID", nsmgr)),
            InvoiceNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:ID", nsmgr),
            UniversallyUniqueIdentifier = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:UUID", nsmgr),
            TransactionTypeCode = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:ProfileExecutionID", nsmgr, null) // BTAE-02
                ?? _ReadOmanTransactionType(doc, nsmgr) ?? string.Empty, // BTOM-001
            CreditNoteReasonCode = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:DiscrepancyResponse/cbc:ResponseCode", nsmgr), // BTAE-03
            TaxExchangeRate = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:TaxExchangeRate/cbc:CalculationRate", nsmgr), // BTAE-04
            BeneficiaryID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:BuyerCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID", nsmgr), // BTAE-01
            PrincipalID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:SellerSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID", nsmgr), // BTAE-14
            CustomsReferenceNumber = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:StatementDocumentReference/cbc:ID", nsmgr), // BTAE-21
            InvoiceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cbc:IssueDate", nsmgr),
            InvoiceIssueTime = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:IssueTime", nsmgr).Trim(), // IBT-168
            Type = XmlUtils.NodeAsString(doc.DocumentElement, typeSelector, nsmgr).StringToEnum<InvoiceType>()
        };

        foreach (XmlNode node in baseNode.SelectNodes("./cbc:Note", nsmgr))
        {
            var content = XmlUtils.NodeAsString(node, ".", nsmgr);
            if (string.IsNullOrWhiteSpace(content)) continue;
            // BT-21 is transported as prefix of the note text: #ADU#text (Peppol BIS 3 / XRechnung)
            SubjectCodes? subjectCode = null;
            var match = _NoteSubjectCodePrefix.Match(content);
            if (match.Success)
            {
                subjectCode = match.Groups[1].Value.StringToNullableEnum<SubjectCodes>();
                if (subjectCode.HasValue)
                {
                    content = match.Groups[2].Value;
                }
            }
            retval.AddNote(content, subjectCode);
        }

        retval.ReferenceOrderNo = XmlUtils.NodeAsString(doc, "//cbc:BuyerReference", nsmgr);

        retval.Seller = _nodeAsParty(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party", nsmgr);

        if (doc.SelectSingleNode("//cac:AccountingSupplierParty/cac:Party/cbc:EndpointID", nsmgr) != null)
        {
            var id = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cbc:EndpointID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

            var eas = schemeID.StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();

            if (eas.HasValue)
            {
                retval.SetSellerElectronicAddress(id, eas.Value);
            }
        }

        foreach (XmlNode node in doc.SelectNodes("//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//cbc:CompanyID", nsmgr);
            var schemeID = UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr));

            retval.AddSellerTaxRegistration(id, schemeID);
            retval.SellerTaxRegistration[retval.SellerTaxRegistration.Count - 1].TaxSchemeID = XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr).Trim();
        }

        if (doc.SelectSingleNode("//cac:AccountingSupplierParty/cac:Party/cac:Contact", nsmgr) != null)
        {
            retval.SellerContact = new Contact()
            {
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:Name", nsmgr),
                OrgUnit = string.Empty,
                PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:Telephone", nsmgr),
                FaxNo = string.Empty,
                EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:ElectronicMail", nsmgr)
            };
        }

        // operator who issued the invoice (HR-CIUS: HR-BT-4, HR-BT-5)
        retval.OperatorName = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:SellerContact/cbc:Name", nsmgr, null);
        retval.OperatorID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:SellerContact/cbc:ID", nsmgr, null);

        retval.Buyer = _nodeAsParty(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party", nsmgr);

        if (doc.SelectSingleNode("//cac:AccountingCustomerParty/cac:Party/cbc:EndpointID", nsmgr) != null)
        {
            var id = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party/cbc:EndpointID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

            var eas = schemeID.StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();

            if (eas.HasValue)
            {
                retval.SetBuyerElectronicAddress(id, eas.Value);
            }
        }

        foreach (XmlNode node in doc.SelectNodes("//cac:AccountingCustomerParty/cac:Party/cac:PartyTaxScheme", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//cbc:CompanyID", nsmgr);
            var schemeID = UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr));

            retval.AddBuyerTaxRegistration(id, schemeID);
            retval.BuyerTaxRegistration[retval.BuyerTaxRegistration.Count - 1].TaxSchemeID = XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr).Trim();
        }

        if (doc.SelectSingleNode("//cac:AccountingCustomerParty/cac:Party/cac:Contact", nsmgr) != null)
        {
            retval.BuyerContact = new Contact()
            {
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:Name", nsmgr),
                OrgUnit = string.Empty,
                PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:Telephone", nsmgr),
                FaxNo = string.Empty,
                EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:ElectronicMail", nsmgr)
            };
        }
            
        retval.SellerTaxRepresentative = _nodeAsParty(doc.DocumentElement, "/*/cac:TaxRepresentativeParty", nsmgr);
        if (retval.SellerTaxRepresentative != null)
        {
            if (string.IsNullOrWhiteSpace(retval.SellerTaxRepresentative.Name))
            {
                // BT-62 is the party name, the tax representative has no legal entity
                retval.SellerTaxRepresentative.Name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:TaxRepresentativeParty/cac:PartyName/cbc:Name", nsmgr);
            }

            // BT-63
            foreach (XmlNode node in doc.SelectNodes("/*/cac:TaxRepresentativeParty/cac:PartyTaxScheme", nsmgr))
            {
                retval.AddSellerTaxRepresentativeTaxRegistration(XmlUtils.NodeAsString(node, "cbc:CompanyID", nsmgr),
                    UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, "cac:TaxScheme/cbc:ID", nsmgr)));
                retval.SellerTaxRepresentativeTaxRegistration[retval.SellerTaxRepresentativeTaxRegistration.Count - 1].TaxSchemeID = XmlUtils.NodeAsString(node, "cac:TaxScheme/cbc:ID", nsmgr).Trim();
            }
        }

        var deliveryNode = doc.SelectSingleNode("//cac:Delivery", nsmgr);
        if (deliveryNode != null)
        {
            var deliveryLocationNode = deliveryNode.SelectSingleNode("//cac:DeliveryLocation", nsmgr);
            if (deliveryLocationNode != null)
            {
                retval.ShipTo = _nodeAsAddressParty(deliveryNode, ".//cac:Address", nsmgr) ?? new Party();
                retval.ShipTo.GlobalID = new GlobalID();
                retval.ShipTo.ID = new GlobalID(XmlUtils.NodeAsString(deliveryLocationNode, ".//cbc:ID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(), XmlUtils.NodeAsString(deliveryLocationNode, ".//cbc:ID", nsmgr));
                retval.ShipTo.Name = XmlUtils.NodeAsString(deliveryNode, ".//cac:DeliveryParty/cac:PartyName/cbc:Name", nsmgr);
            }
            retval.ActualDeliveryDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//cac:Delivery/cbc:ActualDeliveryDate", nsmgr);
        }

        retval.Payee = _nodeAsParty(doc.DocumentElement, "/*/cac:PayeeParty", nsmgr);
        if (retval.Payee != null && string.IsNullOrWhiteSpace(retval.Payee.Name))
        {
            // BT-59: the payee has no RegistrationName, its name is carried in cac:PartyName
            retval.Payee.Name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PayeeParty/cac:PartyName/cbc:Name", nsmgr);
        }

        retval.PaymentReference = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cbc:PaymentID", nsmgr);
        // Der öffentliche Enum-Standard AED ist kein Präsenznachweis für BT-5.
        // Für die Summenzuordnung zählt nur eine tatsächlich gelesene Dokumentwährung.
        var documentCurrency = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:DocumentCurrencyCode", nsmgr).StringToNullableEnum<CurrencyCodes>();
        retval.Currency = documentCurrency ?? CurrencyCodes.Unknown;

        // BT-6: AED ist ein gültiger Code, kein Ersatz für eine fehlende Angabe.
        retval.TaxCurrency = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:TaxCurrencyCode", nsmgr).StringToNullableEnum<CurrencyCodes>();

        // Note: the model holds a single PaymentMeans; type code and information are read from the first cac:PaymentMeans.
        var tempPaymentMeans = new PaymentMeans()
        {
            TypeCode = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cbc:PaymentMeansCode", nsmgr).StringToNullableEnum<PaymentMeansTypeCodes>(),
            Information = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cbc:PaymentMeansCode/@name", nsmgr),
            SEPACreditorIdentifier = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='SEPA']", nsmgr),
            SEPAMandateReference = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cac:PaymentMandate/cbc:ID", nsmgr)
        };

        var financialCardId = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cac:CardAccount/cbc:PrimaryAccountNumberID", nsmgr);
        var financialCardCardholderName = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cac:CardAccount/cbc:HolderName", nsmgr);

        if (!string.IsNullOrWhiteSpace(financialCardId) || !string.IsNullOrWhiteSpace(financialCardCardholderName))
        {
            tempPaymentMeans.FinancialCard = new FinancialCard()
            {
                Id = financialCardId,
                CardholderName = financialCardCardholderName,
                NetworkID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentMeans/cac:CardAccount/cbc:NetworkID", nsmgr)
            };
        }

        retval.PaymentMeans = tempPaymentMeans;

        retval.BillingPeriodStart = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*[1]/cac:InvoicePeriod/cbc:StartDate", nsmgr); // do not find InvoicePeriod in <cac:InvoiceLine>
        retval.BillingPeriodEnd = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*[1]/cac:InvoicePeriod/cbc:EndDate", nsmgr);

        var creditorFinancialAccountNodes = doc.SelectNodes("//cac:PaymentMeans/cac:PayeeFinancialAccount", nsmgr);
        foreach (XmlNode node in creditorFinancialAccountNodes)
        {
            retval._AddCreditorFinancialAccount(_nodeAsBankAccount(node, ".", nsmgr));
        }

        var debitorFinancialAccountNodes = doc.SelectNodes("//cac:PaymentMeans/cac:PaymentMandate/cac:PayerFinancialAccount", nsmgr);
        foreach (XmlNode node in debitorFinancialAccountNodes)
        {
            retval._AddDebitorFinancialAccount(_nodeAsBankAccount(node, ".", nsmgr));
        }

        // the VAT breakdown (BG-23) is the one in the invoice currency; PINT may add a second breakdown
        // in the tax accounting currency (IBG-38), which must not be read as further tax categories
        var taxSubtotalXPath = documentCurrency.HasValue
            ? $"/*/cac:TaxTotal[cbc:TaxAmount/@currencyID='{documentCurrency.Value.EnumToString()}']/cac:TaxSubtotal"
            : "(/*/cac:TaxTotal[cac:TaxSubtotal])[1]/cac:TaxSubtotal";
        // BT-7 and BT-8 are document level in UBL, the model keeps them on each VAT breakdown like CII
        var taxPointDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cbc:TaxPointDate", nsmgr);
        // cbc:DescriptionCode holds either BT-8 (UNTDID 2005) or the billing frequency of PINT AE (BTAE-06)
        var periodDescriptionCode = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:InvoicePeriod/cbc:DescriptionCode", nsmgr).Trim();
        var taxPointDateCode = periodDescriptionCode switch
        {
            "3" => DateTypeCodes.InvoiceDate,
            "35" => DateTypeCodes.DeliveryDate,
            "432" => DateTypeCodes.PaymentDate,
            _ => (DateTypeCodes?)null
        };
        if (!taxPointDateCode.HasValue && (periodDescriptionCode.Length > 0))
        {
            retval.BillingFrequencyCode = periodDescriptionCode;
        }

        // Incoterms (BTAE-22)
        var incoterms = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:Delivery/cac:DeliveryTerms/cbc:ID", nsmgr).StringToNullableEnum<TradeDeliveryTermCodes>();
        if (incoterms.HasValue)
        {
            retval.ApplicableTradeDeliveryTermsCode = incoterms;
        }
        foreach (XmlNode node in doc.SelectNodes(taxSubtotalXPath, nsmgr))
        {
            var tax = retval._AddApplicableTradeTax(XmlUtils.NodeAsDecimal(node, "cbc:TaxableAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsDecimal(node, "cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                XmlUtils.NodeAsDecimal(node, "cbc:TaxAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsString(node, "cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr).StringToNullableEnum<TaxTypes>(),
                XmlUtils.NodeAsString(node, "cac:TaxCategory/cbc:ID", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                null,
                XmlUtils.NodeAsString(node, "cac:TaxCategory/cbc:TaxExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
                XmlUtils.NodeAsString(node, "cac:TaxCategory/cbc:TaxExemptionReason", nsmgr)
            );
            tax.TaxPointDate = taxPointDate;
            tax.DueDateTypeCode = taxPointDateCode;
        }

        // As both document level and document item level element have same name
        // only using the //cac:AllowanceCharge gives all the allowances from the file
        // so we specify the node with the parent node
        foreach (XmlNode node in baseNode.SelectNodes("./cac:AllowanceCharge", nsmgr))
        {
            var chargeIndicator = XmlUtils.NodeAsBool(node, ".//cbc:ChargeIndicator", nsmgr);

            if (chargeIndicator) // charge
            {
                retval._AddTradeCharge(XmlUtils.NodeAsDecimal(node, ".//cbc:BaseAmount", nsmgr), // BT-93 / BT-100 are optional
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//cbc:Amount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//cbc:MultiplierFactorNumeric", nsmgr), // BT-101
                    XmlUtils.NodeAsString(node, ".//cbc:AllowanceChargeReason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//cac:TaxCategory/cbc:ID", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./cbc:AllowanceChargeReasonCode", nsmgr).StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                retval._AddTradeAllowance(XmlUtils.NodeAsDecimal(node, ".//cbc:BaseAmount", nsmgr), // BT-93 / BT-100 are optional
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//cbc:Amount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//cbc:MultiplierFactorNumeric", nsmgr), // BT-94
                    XmlUtils.NodeAsString(node, ".//cbc:AllowanceChargeReason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//cac:TaxCategory/cbc:ID", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./cbc:AllowanceChargeReasonCode", nsmgr).StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        foreach (XmlNode invoiceReferencedDocumentNodes in doc.DocumentElement.SelectNodes("//cac:BillingReference/cac:InvoiceDocumentReference", nsmgr))
        {
            retval.AddInvoiceReferencedDocument(
                XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./cbc:ID", nsmgr),
                XmlUtils.NodeAsDateTime(invoiceReferencedDocumentNodes, "./cbc:IssueDate", nsmgr)
            );
            var references = retval.GetInvoiceReferencedDocuments();
            references[references.Count - 1].UniversallyUniqueIdentifier = XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./cbc:UUID", nsmgr, null); // BTOM-031
            // PINT OM: the reason of a credit or debit note (BTOM-032)
            if (string.IsNullOrEmpty(retval.CreditNoteReasonCode))
            {
                retval.CreditNoteReasonCode = XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./cbc:DocumentStatusCode", nsmgr);
            }
            break; // only one occurrence allowed in UBL
        }

        var despatchDocumentReferenceIdNode = baseNode.SelectSingleNode("./cac:DespatchDocumentReference/cbc:ID", nsmgr);
        if (despatchDocumentReferenceIdNode != null)
        {
            retval.SetDespatchAdviceReferencedDocument(despatchDocumentReferenceIdNode.InnerText);
        }

        var receiptDocumentReferenceIdNode = baseNode.SelectSingleNode("./cac:ReceiptDocumentReference/cbc:ID", nsmgr);
        if (receiptDocumentReferenceIdNode != null)
        {
            retval.SetReceivingAdviceReferencedDocument(receiptDocumentReferenceIdNode.InnerText);
        }

        retval.AddTradePaymentTerms(
            description: _readPaymentTermsNote(XmlUtils.NodeAsString(doc.DocumentElement, "//cac:PaymentTerms/cbc:Note", nsmgr)),
            // BT-9: cbc:DueDate in the Invoice, cac:PaymentMeans/cbc:PaymentDueDate in the CreditNote
            dueDate: XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cbc:DueDate", nsmgr)
                     ?? XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cac:PaymentMeans/cbc:PaymentDueDate", nsmgr)
        );

        retval.LineTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:LineExtensionAmount", nsmgr);
        retval.ChargeTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:ChargeTotalAmount", nsmgr);
        retval.AllowanceTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount", nsmgr);
        retval.TaxBasisAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount", nsmgr);
        if (documentCurrency.HasValue)
        {
            retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement,
                $"/*/cac:TaxTotal/cbc:TaxAmount[@currencyID='{documentCurrency.Value.EnumToString()}']", nsmgr);
        }
        if (!retval.TaxTotalAmount.HasValue)
        {
            // R053 kennzeichnet BT-110 durch die eine Kopfgruppe mit Steueraufschlüsselung.
            // Nur eindeutig zuordenbare Beträge tolerieren; nie das erste BT-111 oder Positionssteuern übernehmen.
            var taxTotalAmounts = doc.DocumentElement.SelectNodes("/*/cac:TaxTotal[cac:TaxSubtotal]/cbc:TaxAmount", nsmgr);
            if (taxTotalAmounts?.Count == 1)
            {
                retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(taxTotalAmounts[0], ".", nsmgr);
            }
        }
        if (retval.TaxCurrency.HasValue && (!documentCurrency.HasValue || retval.TaxCurrency.Value != documentCurrency.Value))
        {
            retval.TaxTotalAmountInAccountingCurrency = XmlUtils.NodeAsDecimal(doc.DocumentElement,
                $"/*/cac:TaxTotal/cbc:TaxAmount[@currencyID='{retval.TaxCurrency.Value.EnumToString()}']", nsmgr);
        }
        retval.GrandTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount", nsmgr);
        retval.RoundingAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:PayableRoundingAmount", nsmgr);
        retval.TotalPrepaidAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:PrepaidAmount", nsmgr);
        retval.DuePayableAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//cac:LegalMonetaryTotal/cbc:PayableAmount", nsmgr);

        // BT-19, the accounting cost of the lines (BT-133) is read per line
        foreach (XmlNode node in doc.SelectNodes("/*/cbc:AccountingCost", nsmgr))
        {
            var content = XmlUtils.NodeAsString(node, ".", nsmgr);
            if (string.IsNullOrWhiteSpace(content)) continue;
            retval.AddReceivableSpecifiedTradeAccountingAccount(content);
        }

        retval.OrderNo = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:OrderReference/cbc:ID", nsmgr);

        // Read SellerOrderReferencedDocument
        if (doc.SelectSingleNode("//cac:OrderReference/cbc:SalesOrderID", nsmgr) != null)
        {
            retval.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:OrderReference/cbc:SalesOrderID", nsmgr)
            };
        }

        // Read ContractReferencedDocument
        // BT-12: an empty identifier is no reference (and cannot be written again, empty elements are not allowed)
        var contractReferenceID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:ContractDocumentReference/cbc:ID", nsmgr);
        if (!string.IsNullOrWhiteSpace(contractReferenceID))
        {
            retval.ContractReferencedDocument = new ContractReferencedDocument
            {
                ID = contractReferenceID,
                Description = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:ContractDocumentReference/cbc:DocumentDescription", nsmgr) // BTAE-05
            };
        }

        // BT-11: the UBL CreditNote schema has no cac:ProjectReference, so the project reference of a credit note
        // is transported as AdditionalDocumentReference with DocumentTypeCode 50 (Peppol BIS 3 / XRechnung)
        string projectReferenceID = XmlUtils.NodeAsString(doc.DocumentElement, "//cac:ProjectReference/cbc:ID", nsmgr);
        XmlNode creditNoteProjectReferenceNode = null;
        if (!isInvoice && string.IsNullOrWhiteSpace(projectReferenceID))
        {
            creditNoteProjectReferenceNode = doc.SelectSingleNode("//cac:AdditionalDocumentReference[normalize-space(cbc:DocumentTypeCode)='50' and not(cac:Attachment)]", nsmgr);
            projectReferenceID = XmlUtils.NodeAsString(creditNoteProjectReferenceNode, "cbc:ID", nsmgr);
        }

        // BT-17: the tender or lot reference is an additional referenced document with type code 50 in the model
        foreach (XmlNode node in doc.SelectNodes("/*/cac:OriginatorDocumentReference", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, "cbc:ID", nsmgr);
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            retval.AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
            {
                ID = id,
                TypeCode = AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse
            });
        }

        // Read AdditionalReferencedDocument
        foreach (XmlNode node in doc.SelectNodes("//cac:AdditionalDocumentReference", nsmgr))
        {
            if (node == creditNoteProjectReferenceNode)
            {
                continue; // already read as SpecifiedProcuringProject (BT-11)
            }

            var document = new AdditionalReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(node, ".//cbc:ID", nsmgr),
                ReferenceTypeCode = XmlUtils.NodeAsString(node, ".//cbc:ID/@schemeID", nsmgr).StringToNullableEnum<ReferenceTypeCodes>(),
                TypeCode = XmlUtils.NodeAsString(node, ".//cbc:DocumentTypeCode", nsmgr).StringToNullableEnum<AdditionalReferencedDocumentTypeCode>(),
                Name = XmlUtils.NodeAsString(node, ".//cbc:DocumentDescription", nsmgr),
                URIID = XmlUtils.NodeAsString(node, "./cac:Attachment/cac:ExternalReference/cbc:URI", nsmgr, null) // BT-124
            };

            var binaryObjectNode = node.SelectSingleNode(".//cac:Attachment/cbc:EmbeddedDocumentBinaryObject", nsmgr);
            if (binaryObjectNode != null)
            {
                document.Filename = binaryObjectNode.Attributes["filename"]?.InnerText;
                document.AttachmentBinaryObject = Convert.FromBase64String(binaryObjectNode.InnerText);
            }

            retval.AdditionalReferencedDocuments.Add(document);
        }

        if (!string.IsNullOrWhiteSpace(projectReferenceID))
        {
            retval.SpecifiedProcuringProject = new SpecifiedProcuringProject
            {
                ID = projectReferenceID,
                Name = string.Empty
            };
        }

        foreach (XmlNode node in doc.SelectNodes(tradeLineItemSelector, nsmgr))
        {
            retval._AddTradeLineItems(_parseTradeLineItem(node, retval.Currency, nsmgr));
        }

        return retval;
    } // !Load()


    /// <summary>
    /// The payment terms note (BT-20) is usually written as indented lines, e.g. for #SKONTO# entries (BR-DE-18).
    /// The indentation and the surrounding line breaks are formatting only and must not become part of the description,
    /// otherwise the description grows with every save/load cycle.
    /// </summary>
    private static string _readPaymentTermsNote(string note)
    {
        if (string.IsNullOrEmpty(note))
        {
            return note;
        }

        var lines = note.Replace("\r\n", "\n").Split('\n').Select(line => line.Trim());
        return string.Join("\n", lines).Trim();
    } // !_readPaymentTermsNote()


    /// <summary>
    /// The transaction type of PINT OM (BTOM-001): the 20 flags in the name of the invoice or credit note type code
    /// </summary>
    private static string _ReadOmanTransactionType(XmlDocument doc, XmlNamespaceManager nsmgr)
    {
        var name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:InvoiceTypeCode/@name | /*/cbc:CreditNoteTypeCode/@name", nsmgr)?.Trim();
        return Regex.IsMatch(name ?? string.Empty, "^[01]{20}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? name : null;
    } // !_ReadOmanTransactionType()


    /// <summary>
    /// Maps the specification identifier (BT-24) to a profile: Peppol BIS Billing (including national
    /// Peppol specifications), a Peppol PINT specification, a national CIUS, or XRechnung for everything else, which keeps
    /// the invoice writable as UBL.
    /// </summary>
    private static Profile _ReadProfile(string customizationID)
    {
        var profile = Profile.FromString(customizationID);
        return (profile.IsPeppol() || profile.IsNationalCius()) ? profile : Profile.XRechnung;
    } // !_ReadProfile()


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var validURIs = new List<string>()
        {
            "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2",
            "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2",
            "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"
        };

        return _IsReadableByThisReaderVersion(stream, validURIs);
    } // !IsReadableByThisReaderVersion()

    private new static bool _IsReadableByThisReaderVersion(Stream stream, IList<string> validURIs)
    {
        // detect from the current position, which is also where Load() starts reading
        var oldStreamPosition = stream.Position;
        using (var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
        {
            var data = reader.ReadToEnd().Replace(" ", string.Empty).ToLower();
            foreach (var validURI in validURIs)
            {
                if (data.Contains($"=\"{validURI.ToLower()}\""))
                {
                    stream.Position = oldStreamPosition;
                    return true;
                }
            }
        }

        stream.Position = oldStreamPosition;
        return false;
    }

    private static List<TradeLineItem> _parseTradeLineItem(XmlNode tradeLineItem, CurrencyCodes documentCurrency, XmlNamespaceManager nsmgr = null, string parentLineId = null)
    {
        var resultList = new List<TradeLineItem>();
        if (tradeLineItem == null)
        {
            return resultList;
        }

        // only read the line's own elements, sub lines (cac:SubInvoiceLine) are nested inside and parsed separately
        var lineId = XmlUtils.NodeAsString(tradeLineItem, "cbc:ID", nsmgr);
        var isInvoice = XmlUtils.NodeExists(tradeLineItem, "cbc:InvoicedQuantity", nsmgr);
        var billedQuantity = isInvoice
            ? XmlUtils.NodeAsDecimal(tradeLineItem, "cbc:InvoicedQuantity", nsmgr)
            : XmlUtils.NodeAsDecimal(tradeLineItem, "cbc:CreditedQuantity", nsmgr);
        var unitCode = isInvoice
            ? XmlUtils.NodeAsString(tradeLineItem, "cbc:InvoicedQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>()
            : XmlUtils.NodeAsString(tradeLineItem, "cbc:CreditedQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>();

        var netUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, "cac:Price/cbc:PriceAmount", nsmgr, 0).Value; // BT-146
        var priceAllowanceChargeNode = tradeLineItem.SelectSingleNode("./cac:Price/cac:AllowanceCharge", nsmgr);
        var priceBasisAmount = XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:BaseAmount", nsmgr); // BT-148
        var grossUnitPrice = priceBasisAmount;
        if ((grossUnitPrice == null) && (priceAllowanceChargeNode != null))
        {
            // BT-148 is optional, but the gross price is the net price plus the price discount (BT-147)
            grossUnitPrice = netUnitPrice + XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value;
        }

        var item = new TradeLineItem(lineId)
        {
            GlobalID = new GlobalID(XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:StandardItemIdentification/cbc:ID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:StandardItemIdentification/cbc:ID", nsmgr)),
            SellerAssignedID = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:SellersItemIdentification/cbc:ID", nsmgr),
            BuyerAssignedID = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:BuyersItemIdentification/cbc:ID", nsmgr),
            Name = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cbc:Name", nsmgr),
            Description = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cbc:Description", nsmgr),
            NetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, "cac:Price/cbc:BaseQuantity", nsmgr),
            BilledQuantity = billedQuantity ?? 0,
            LineTotalAmount = XmlUtils.NodeAsDecimal(tradeLineItem, "cbc:LineExtensionAmount", nsmgr, 0),
            TaxCategoryCode = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:ClassifiedTaxCategory/cbc:ID", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
            TaxType = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:ClassifiedTaxCategory/cac:TaxScheme/cbc:ID", nsmgr).StringToNullableEnum<TaxTypes>(),
            TaxPercent = XmlUtils.NodeAsDecimal(tradeLineItem, "cac:Item/cac:ClassifiedTaxCategory/cbc:Percent", nsmgr, 0).Value,
            NetUnitPrice = netUnitPrice,
            GrossUnitPrice = grossUnitPrice,
            UnitCode = unitCode,
            BillingPeriodStart = XmlUtils.NodeAsDateTime(tradeLineItem, "cac:InvoicePeriod/cbc:StartDate", nsmgr),
            BillingPeriodEnd = XmlUtils.NodeAsDateTime(tradeLineItem, "cac:InvoicePeriod/cbc:EndDate", nsmgr),
            OriginTradeCountry = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:OriginCountry/cbc:IdentificationCode", nsmgr).StringToNullableEnum<CountryCodes>(), // BT-159
            LineTotalAmountIncludingTax = XmlUtils.NodeAsDecimal(tradeLineItem, "cac:ItemPriceExtension/cbc:Amount", nsmgr), // BTAE-10
            LineTaxAmount = XmlUtils.NodeAsDecimal(tradeLineItem, "cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount", nsmgr), // BTAE-08
            NatureCode = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:CommodityClassification/cbc:NatureCode", nsmgr), // BTAE-09
            ItemTypeCode = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:CommodityClassification/cbc:CommodityCode", nsmgr), // BTAE-13
            ServiceAccountingCode = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:AdditionalItemIdentification/cbc:ID[@schemeID='SAC']", nsmgr), // BTAE-17
            LotNumber = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:ItemInstance/cac:LotIdentification/cbc:LotNumberID", nsmgr), // BTAE-24
            TaxExemptionReasonCode = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
            TaxExemptionReason = XmlUtils.NodeAsString(tradeLineItem, "cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReason", nsmgr)
        };

        // Peppol PINT: further tax categories of the line (e.g. Malaysian tourism tax), amounts from the line-level tax total
        var additionalTaxNodes = tradeLineItem.SelectNodes("cac:Item/cac:ClassifiedTaxCategory[position() > 1]", nsmgr);
        if (additionalTaxNodes != null)
        {
            foreach (XmlNode taxNode in additionalTaxNodes)
            {
                string categoryID = XmlUtils.NodeAsString(taxNode, "cbc:ID", nsmgr);
                string schemeID = XmlUtils.NodeAsString(taxNode, "cac:TaxScheme/cbc:ID", nsmgr);
                XmlNode subtotal = tradeLineItem.SelectNodes("cac:TaxTotal/cac:TaxSubtotal", nsmgr)?.Cast<XmlNode>()
                    .FirstOrDefault(n => (XmlUtils.NodeAsString(n, "cac:TaxCategory/cbc:ID", nsmgr) == categoryID)
                                         && (XmlUtils.NodeAsString(n, "cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr) == schemeID));

                item.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    CategoryCode = categoryID.StringToNullableEnum<TaxCategoryCodes>(),
                    TypeCode = schemeID.StringToNullableEnum<TaxTypes>(),
                    Percent = XmlUtils.NodeAsDecimal(taxNode, "cbc:Percent", nsmgr)
                              ?? (subtotal == null ? null : XmlUtils.NodeAsDecimal(subtotal, "cac:TaxCategory/cbc:Percent", nsmgr)),
                    TaxAmount = subtotal == null ? null : XmlUtils.NodeAsDecimal(subtotal, "cbc:TaxAmount", nsmgr),
                    PerUnitAmount = XmlUtils.NodeAsDecimal(taxNode, "cbc:PerUnitAmount", nsmgr)
                                    ?? (subtotal == null ? null : XmlUtils.NodeAsDecimal(subtotal, "cbc:PerUnitAmount", nsmgr)),
                    BaseUnitMeasure = (subtotal == null ? null : XmlUtils.NodeAsString(subtotal, "cbc:BaseUnitMeasure/@unitCode", nsmgr)).StringToNullableEnum<QuantityCodes>()
                });
            }
        }

        if (!string.IsNullOrWhiteSpace(parentLineId))
        {
            item.SetParentLineId(parentLineId);
        }

        // Read ApplicableProductCharacteristic
        if (tradeLineItem.SelectNodes("cac:Item/cac:CommodityClassification", nsmgr) != null)
        {
            foreach (XmlNode commodityClassification in tradeLineItem.SelectNodes("cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode", nsmgr))
            {
                var listID = XmlUtils.NodeAsString(commodityClassification, "./@listID", nsmgr).StringToNullableEnum<DesignatedProductClassificationClassCodes>();
                item._AddDesignatedProductClassification(
                    listID,
                    XmlUtils.NodeAsString(commodityClassification, "./@listVersionID", nsmgr),
                    commodityClassification.InnerText,
                    string.Empty // no name in Peppol Billing!
                );
            }
        }

        // PINT OM: the ISIC code (BTOM-033), the goods or services flag (BTOM-019) and the service type (BTOM-034)
        foreach (XmlNode isic in tradeLineItem.SelectNodes("cac:Item/cac:AdditionalItemIdentification/cbc:ID[@schemeName='CC']", nsmgr))
        {
            item._AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CC, null, isic.InnerText.Trim(), string.Empty);
        }
        var specification = tradeLineItem.SelectSingleNode("cac:Item/cac:ItemSpecificationDocumentReference[cbc:ID/@schemeName='MP']", nsmgr);
        if (specification != null)
        {
            // the goods or services flag of PINT OM is the one its rules check (IBR-078-OM), it wins over a nature code
            var goodsOrServices = XmlUtils.NodeAsString(specification, "./cbc:DocumentTypeCode", nsmgr);
            if (!string.IsNullOrEmpty(goodsOrServices))
            {
                item.NatureCode = goodsOrServices;
            }
            var serviceType = XmlUtils.NodeAsString(specification, "./cbc:ID", nsmgr)?.Trim();
            if (!string.IsNullOrEmpty(serviceType) && (serviceType != InvoiceDescriptor22UBLWriter.OmanNoServiceType))
            {
                item._AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.MP, null, serviceType, string.Empty);
            }
        }

        // Read ApplicableProductCharacteristic
        if (tradeLineItem.SelectNodes("cac:Item/cac:AdditionalItemProperty", nsmgr) != null)
        {
            foreach (XmlNode applicableProductCharacteristic in tradeLineItem.SelectNodes("cac:Item/cac:AdditionalItemProperty", nsmgr))
            {
                string name = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//cbc:Name", nsmgr);
                string value = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//cbc:Value", nsmgr);

                // CIUS-PT carries the exemption reason of an exempt line as item property (BR-CIUS-PT-17)
                if (name == InvoiceDescriptor22UBLWriter.CiusPtExemptionReasonCodeProperty)
                {
                    item.TaxExemptionReasonCode ??= value.StringToNullableEnum<TaxExemptionReasonCodes>();
                    continue;
                }
                if (name == InvoiceDescriptor22UBLWriter.CiusPtExemptionReasonProperty)
                {
                    item.TaxExemptionReason = string.IsNullOrWhiteSpace(item.TaxExemptionReason) ? value : item.TaxExemptionReason;
                    continue;
                }

                item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
                {
                    Description = name,
                    Value = value
                });
            }
        }

        // Read BuyerOrderReferencedDocument
        // BT-133
        var lineAccountingCost = XmlUtils.NodeAsString(tradeLineItem, "cbc:AccountingCost", nsmgr);
        if (!string.IsNullOrWhiteSpace(lineAccountingCost))
        {
            item.AddReceivableSpecifiedTradeAccountingAccount(lineAccountingCost);
        }

        // BT-132 is cac:OrderLineReference/cbc:LineID, only direct children (not the ones of sub lines)
        var orderLineReferenceNode = tradeLineItem.SelectSingleNode("cac:OrderLineReference", nsmgr);
        if (orderLineReferenceNode != null)
        {
            item.BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(orderLineReferenceNode, "cac:OrderReference/cbc:ID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(orderLineReferenceNode, "cac:OrderReference/cbc:IssueDate", nsmgr),
                LineID = XmlUtils.NodeAsString(orderLineReferenceNode, "cbc:LineID", nsmgr)
            };
        }

        // Read AdditionalReferencedDocument
        foreach (XmlNode node in tradeLineItem.SelectNodes("./cac:DocumentReference", nsmgr))
        {
            var document = new AdditionalReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(node, ".//cbc:ID", nsmgr),
                ReferenceTypeCode = XmlUtils.NodeAsString(node, ".//cbc:ID/@schemeID", nsmgr).StringToNullableEnum<ReferenceTypeCodes>(),
                TypeCode = XmlUtils.NodeAsString(node, ".//cbc:DocumentTypeCode", nsmgr).StringToNullableEnum<AdditionalReferencedDocumentTypeCode>(),
                Name = XmlUtils.NodeAsString(node, ".//cbc:DocumentDescription", nsmgr)
            };

            var binaryObjectNode = node.SelectSingleNode(".//cac:Attachment/cbc:EmbeddedDocumentBinaryObject", nsmgr);
            if (binaryObjectNode != null)
            {
                document.Filename = binaryObjectNode.Attributes["filename"]?.InnerText;
                document.AttachmentBinaryObject = Convert.FromBase64String(binaryObjectNode.InnerText);
            }

            item.AdditionalReferencedDocuments.Add(document);
        }

        var noteNodes = tradeLineItem.SelectNodes("cbc:Note", nsmgr);
        foreach (XmlNode noteNode in noteNodes)
        {
            item.AssociatedDocument.Notes.Add(new Note(
                content: noteNode.InnerText
            ));
        }

        // BG-27 / BG-28, allowances and charges of the invoice line itself.
        // Only direct children, the allowance of the price (BT-147) is a different concept.
        var specifiedTradeAllowanceChargeNodes = tradeLineItem.SelectNodes("./cac:AllowanceCharge", nsmgr);
        foreach (XmlNode specifiedTradeAllowanceChargeNode in specifiedTradeAllowanceChargeNodes)
        {
            var chargeIndicator = XmlUtils.NodeAsBool(specifiedTradeAllowanceChargeNode, "./cbc:ChargeIndicator", nsmgr);
            var basisAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:BaseAmount", nsmgr); // BT-137 / BT-142, optional
            var currency = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:BaseAmount/@currencyID", nsmgr);
            if (string.IsNullOrEmpty(currency))
            {
                currency = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr);
            }
            var actualAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value; // BT-136 / BT-141
            var chargePercentage = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:MultiplierFactorNumeric", nsmgr); // BT-138 / BT-143
            var reason = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:AllowanceChargeReason", nsmgr);
            var reasonCode = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr);

            if (chargeIndicator) // charge
            {
                item.AddSpecifiedTradeCharge(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    chargePercentage,
                    reason,
                    reasonCode.StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                item.AddSpecifiedTradeAllowance(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    chargePercentage,
                    reason,
                    reasonCode.StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        // BT-147 / BT-148, the discount of the item price. UBL allows one of them per line.
        if (priceAllowanceChargeNode != null)
        {
            var chargeIndicator = XmlUtils.NodeAsBool(priceAllowanceChargeNode, "./cbc:ChargeIndicator", nsmgr);
            var actualAmount = XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value; // BT-147
            var actualAmountCurrency = XmlUtils.NodeAsString(priceAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr);
            var reason = XmlUtils.NodeAsString(priceAllowanceChargeNode, "./cbc:AllowanceChargeReason", nsmgr);
            var reasonCode = XmlUtils.NodeAsString(priceAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr);

            if (chargeIndicator) // charge
            {
                item.AddTradeCharge(actualAmountCurrency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    priceBasisAmount,
                    actualAmount,
                    reason,
                    reasonCode.StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                item.AddTradeAllowance(actualAmountCurrency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    priceBasisAmount,
                    actualAmount,
                    reason,
                    reasonCode.StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        if (!item.UnitCode.HasValue)
        {
            // UnitCode alternativ aus InvoicedQuantity oder CreditedQuantity extrahieren
            item.UnitCode = XmlUtils.NodeAsString(tradeLineItem, "cbc:InvoicedQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>()
                            ?? XmlUtils.NodeAsString(tradeLineItem, "cbc:CreditedQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>();
        }

        //Add main item to result list
        resultList.Add(item);

        //Find sub invoice lines recursively - use direct children only (not .//)
        //to avoid capturing grandchildren which would cause duplicate entries with wrong ParentLineIDs
        var subSelector = isInvoice ? "cac:SubInvoiceLine" : "cac:SubCreditNoteLine";
        var subInvoiceLineNodes = tradeLineItem.SelectNodes(subSelector, nsmgr);
        foreach (XmlNode subInvoiceLineNode in subInvoiceLineNodes)
        {
            var parseResultList = _parseTradeLineItem(subInvoiceLineNode, documentCurrency, nsmgr, item.AssociatedDocument.LineID);
            foreach (var resultItem in parseResultList)
            {
                //Don't add nodes that are already in the resultList
                if (!resultList.Any(t => t.AssociatedDocument.LineID == resultItem.AssociatedDocument.LineID))
                {
                    resultList.Add(resultItem);
                }
            }
        }

        return resultList;
    } // !_parseTradeLineItem()


    private static LegalOrganization _nodeAsLegalOrganization(XmlNode partyNode, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (partyNode == null)
        {
            return null;
        }

        // the trading name (BT-28) lives in cac:PartyName and may be given without cac:PartyLegalEntity
        var node = partyNode.SelectSingleNode(xpath, nsmgr);
        var tradingBusinessName = XmlUtils.NodeAsString(partyNode, "cac:PartyName/cbc:Name", nsmgr);
        if ((node == null) && string.IsNullOrWhiteSpace(tradingBusinessName))
        {
            return null;
        }

        var retval = new LegalOrganization()
        {
            ID = new GlobalID(XmlUtils.NodeAsString(node, "cbc:CompanyID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "cbc:CompanyID", nsmgr)),
            TradingBusinessName = tradingBusinessName,
            RegistrationTypeCode = XmlUtils.NodeAsString(node, "cbc:CompanyID/@schemeAgencyID", nsmgr), // BTAE-15, BTAE-16
            RegistrationAuthority = XmlUtils.NodeAsString(node, "cbc:CompanyID/@schemeAgencyName", nsmgr) // BTAE-11/12/18/19
        };
        return retval;
    } // !_nodeAsLegalOrganization()


    private static Party _nodeAsParty(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (baseNode == null)
        {
            return null;
        }

        var node = baseNode.SelectSingleNode(xpath, nsmgr);
        if (node == null)
        {
            return null;
        }

        var retval = _nodeAsAddressParty(node, $"{xpath}/cac:PostalAddress", nsmgr) ?? new Party();
        retval.ID = new GlobalID();
        retval.GlobalID = new GlobalID();
        // the SEPA creditor identifier (BT-90) is also transported in the seller's PartyIdentification, it is read separately
        foreach (XmlNode idNode in node.SelectNodes("cac:PartyIdentification/cbc:ID[not(@schemeID='SEPA')]", nsmgr))
        {
            var id = new GlobalID(XmlUtils.NodeAsString(idNode, "@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(), idNode.InnerText);
            if (id.SchemeID == GlobalIDSchemeIdentifiers.GLN)
            {
                if (string.IsNullOrEmpty(retval.GlobalID.ID))
                {
                    retval.GlobalID = id;
                }
            }
            else if (string.IsNullOrEmpty(retval.ID.ID))
            {
                retval.ID = id;
            }
        }
        retval.Name = XmlUtils.NodeAsString(node, "cac:PartyLegalEntity/cbc:RegistrationName", nsmgr);
        retval.SpecifiedLegalOrganization = _nodeAsLegalOrganization(node, "cac:PartyLegalEntity", nsmgr);

        if (string.IsNullOrWhiteSpace(retval.Description))
        {
            retval.Description = XmlUtils.NodeAsString(node, "cac:PartyLegalEntity/cbc:CompanyLegalForm", nsmgr);
        }

        if (string.IsNullOrWhiteSpace(retval.ContactName))
        {
            retval.ContactName = null;
        }

        if (string.IsNullOrWhiteSpace(retval.AddressLine3))
        {
            retval.AddressLine3 = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(retval.CountrySubdivisionName))
        {
            retval.CountrySubdivisionName = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(retval.City))
        {
            retval.City = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(retval.Postcode))
        {
            retval.Postcode = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(retval.Street))
        {
            retval.Street = string.Empty;
        }

        return retval;
    } // !_nodeAsParty()


    private static Party _nodeAsAddressParty(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (baseNode == null)
        {
            return null;
        }

        var node = baseNode.SelectSingleNode(xpath, nsmgr);
        if (node == null)
        {
            return null;
        }

        var retval = new Party()
        {
            Street = XmlUtils.NodeAsString(node, "cbc:StreetName", nsmgr),
            Street2 = XmlUtils.NodeAsString(node, "cbc:AdditionalStreetName", nsmgr),
            AddressLine3 = XmlUtils.NodeAsString(node, "cac:AddressLine/cbc:Line", nsmgr),
            City = XmlUtils.NodeAsString(node, "cbc:CityName", nsmgr),
            Postcode = XmlUtils.NodeAsString(node, "cbc:PostalZone", nsmgr),
            CountrySubdivisionName = XmlUtils.NodeAsString(node, "cbc:CountrySubentity", nsmgr),
            Country = XmlUtils.NodeAsString(node, "cac:Country/cbc:IdentificationCode", nsmgr).StringToNullableEnum<CountryCodes>()
        };

        return retval;
    } // !_nodeAsAddressParty()


    private static BankAccount _nodeAsBankAccount(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (baseNode == null)
        {
            return null;
        }

        var node = baseNode.SelectSingleNode(xpath, nsmgr);
        if (node == null)
        {
            return null;
        }

        var retval = new BankAccount()
        {
            Name = XmlUtils.NodeAsString(node, "cbc:Name", nsmgr),
            IBAN = XmlUtils.NodeAsString(node, "cbc:ID", nsmgr),
            BIC = XmlUtils.NodeAsString(node, "cac:FinancialInstitutionBranch/cbc:ID", nsmgr, null),
            BankName = XmlUtils.NodeAsString(node, "cac:FinancialInstitutionBranch/cbc:Name", nsmgr, null),
            ID = string.Empty
        };

        return retval;
    } // !_nodeAsAddressParty()

}
