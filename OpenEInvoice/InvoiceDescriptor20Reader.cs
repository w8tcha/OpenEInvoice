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
using System.Xml;


namespace OpenEInvoice;

internal class InvoiceDescriptor20Reader : IInvoiceDescriptorReader
{
    public InvoiceDescriptor20Reader()
    {
        _Namespaces = new Dictionary<string, string>()
        {
            { "a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100" },
            { "rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" },
            { "qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100" },
            { "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100" },
            { "xs", "http://www.w3.org/2001/XMLSchema" },
            { "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100" }
        };
    } // !InvoiceDescriptor20Reader()


    /// <summary>
    /// Parses the ZUGFeRD invoice from the given stream.
    ///
    /// Make sure that the stream is open, otherwise an IllegalStreamException exception is thrown.
    /// Important: the stream will not be closed by this function.
    /// </summary>
    /// <param name="stream"></param>
    /// <returns>The parsed ZUGFeRD invoice</returns>
    public override InvoiceDescriptor Load(Stream stream)
    {
        if (!stream.CanRead)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        doc.Load(stream);
        var nsmgr = _CreateFixedNamespaceManager(doc);

        if (!nsmgr.HasNamespace("rsm"))
        {
            nsmgr.AddNamespace("rsm", nsmgr.DefaultNamespace);
        }

        var retval = new InvoiceDescriptor
        {
            IsTest = XmlUtils.NodeAsBool(doc.DocumentElement, "//rsm:ExchangedDocumentContext/ram:TestIndicator/udt:Indicator", nsmgr, false),
            BusinessProcess = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BusinessProcessSpecifiedDocumentContextParameter/ram:ID", nsmgr),
            Profile = default(Profile).FromString(XmlUtils.NodeAsString(doc.DocumentElement, "//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)),
            Name = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:ExchangedDocument/ram:Name", nsmgr),
            Type = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:ExchangedDocument/ram:TypeCode", nsmgr).StringToEnum<InvoiceType>(),
            InvoiceNo = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:ExchangedDocument/ram:ID", nsmgr),
            InvoiceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//rsm:ExchangedDocument/ram:IssueDateTime/udt:DateTimeString", nsmgr)
        };

        foreach (XmlNode node in doc.SelectNodes("//rsm:ExchangedDocument/ram:IncludedNote", nsmgr))
        {
            var content = XmlUtils.NodeAsString(node, ".//ram:Content", nsmgr);
            var subjectCodeAsString = XmlUtils.NodeAsString(node, ".//ram:SubjectCode", nsmgr);
            var subjectCode = subjectCodeAsString.StringToNullableEnum<SubjectCodes>();
            var contentCodeAsString = XmlUtils.NodeAsString(node, ".//ram:ContentCode", nsmgr);
            var contentCode = contentCodeAsString.StringToNullableEnum<ContentCodes>();
            retval.AddNote(content, subjectCode, contentCode);
        }

        retval.ReferenceOrderNo = XmlUtils.NodeAsString(doc, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerReference", nsmgr);

        retval.Seller = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerTradeParty", nsmgr);
        retval.SellerElectronicAddress = _nodeAsElectronicAddress(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeAgreement/ram:SellerTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddSellerTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }

        if (doc.SelectSingleNode("//ram:SellerTradeParty/ram:DefinedTradeContact", nsmgr) != null)
        {
            retval.SellerContact = new Contact()
            {
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:PersonName", nsmgr),
                OrgUnit = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:DepartmentName", nsmgr),
                PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:TelephoneUniversalCommunication/ram:CompleteNumber", nsmgr),
                FaxNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:FaxUniversalCommunication/ram:CompleteNumber", nsmgr),
                EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:EmailURIUniversalCommunication/ram:URIID", nsmgr)
            };
        }

        retval.Buyer = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerTradeParty", nsmgr);
        retval.BuyerElectronicAddress = _nodeAsElectronicAddress(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeAgreement/ram:BuyerTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddBuyerTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }

        if (doc.SelectSingleNode("//ram:BuyerTradeParty/ram:DefinedTradeContact", nsmgr) != null)
        {
            retval.BuyerContact = new Contact()
            {
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:DefinedTradeContact/ram:PersonName", nsmgr),
                OrgUnit = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:DefinedTradeContact/ram:DepartmentName", nsmgr),
                PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:DefinedTradeContact/ram:TelephoneUniversalCommunication/ram:CompleteNumber", nsmgr),
                FaxNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:DefinedTradeContact/ram:FaxUniversalCommunication/ram:CompleteNumber", nsmgr),
                EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:DefinedTradeContact/ram:EmailURIUniversalCommunication/ram:URIID", nsmgr)
            };
        }

        // SellerTaxRepresentativeTradeParty STEUERBEVOLLMÄCHTIGTER DES VERKÄUFERS, BG-11
        retval.SellerTaxRepresentative = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerTaxRepresentativeTradeParty", nsmgr);

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeAgreement/ram:SellerTaxRepresentativeTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddSellerTaxRepresentativeTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }

        //Get all referenced and embedded documents (BG-24)
        var referencedDocNodes = doc.SelectNodes(".//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        foreach (XmlNode referenceNode in referencedDocNodes)
        {
            retval.AdditionalReferencedDocuments.Add(_getAdditionalReferencedDocument(referenceNode, nsmgr));
        }

        //Read TransportModeCodes --> BT-X-152
        if (XmlUtils.NodeExists(doc, "//ram:ApplicableHeaderTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr))
        {
            retval.TransportMode = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr).StringToNullableEnum<TransportModeCodes>();
        }

        retval.ShipTo = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty", nsmgr);
        retval.ShipToContact = _nodeAsContact(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:DefinedTradeContact", nsmgr);
        retval.ShipToElectronicAddress = _nodeAsElectronicAddress(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
        retval.ShipFrom = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipFromTradeParty", nsmgr);
        retval.ActualDeliveryDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);

        var receivingAdviceReferencedDocumentNode = doc.DocumentElement.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ReceivingAdviceReferencedDocument", nsmgr);
        if (receivingAdviceReferencedDocumentNode != null)
        {
            retval.ReceivingAdviceReferencedDocument = new ReceivingAdviceReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(receivingAdviceReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(receivingAdviceReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        var deliveryNoteReferencedDocumentNode = doc.DocumentElement.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument", nsmgr);
        var deliveryNoteNo = XmlUtils.NodeAsString(deliveryNoteReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr);
        var deliveryNoteDate = DataTypeReader.ReadFormattedIssueDateTime(deliveryNoteReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
                               // older versions of this library wrote the date directly into FormattedIssueDateTime
                               ?? XmlUtils.NodeAsDateTime(deliveryNoteReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr);

        if (deliveryNoteDate.HasValue || !string.IsNullOrWhiteSpace(deliveryNoteNo))
        {
            retval.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = deliveryNoteNo,
                IssueDateTime = deliveryNoteDate
            };
        }

        retval.Invoicee = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:InvoiceeTradeParty", nsmgr);
        //BT-X-242-00
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:InvoiceeTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddInvoiceeTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }

        retval.Invoicer = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:InvoicerTradeParty", nsmgr);
        if (doc.SelectSingleNode("//ram:InvoicerTradeParty/ram:DefinedTradeContact", nsmgr) != null)
        {
            retval.InvoicerContact = new Contact()
            {
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:InvoicerTradeParty/ram:DefinedTradeContact/ram:PersonName", nsmgr),
                OrgUnit = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:InvoicerTradeParty/ram:DefinedTradeContact/ram:DepartmentName", nsmgr),
                PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:InvoicerTradeParty/ram:DefinedTradeContact/ram:TelephoneUniversalCommunication/ram:CompleteNumber", nsmgr),
                FaxNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:InvoicerTradeParty/ram:DefinedTradeContact/ram:FaxUniversalCommunication/ram:CompleteNumber", nsmgr),
                EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:InvoicerTradeParty/ram:DefinedTradeContact/ram:EmailURIUniversalCommunication/ram:URIID", nsmgr)
            };
        }

        retval.Payee = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:PayeeTradeParty", nsmgr);

        retval.PaymentReference = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:PaymentReference", nsmgr);
        retval.Currency = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:InvoiceCurrencyCode", nsmgr).StringToEnum<CurrencyCodes>();
        retval.SellerReferenceNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:InvoiceIssuerReference", nsmgr);

        retval.TaxCurrency = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:TaxCurrencyCode", nsmgr).StringToNullableEnum<CurrencyCodes>(); // BT-6

        // TODO: Multiple SpecifiedTradeSettlementPaymentMeans can exist for each account/institution (with different SEPA?)
        var tempPaymentMeans = new PaymentMeans()
        {
            TypeCode = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:TypeCode", nsmgr).StringToNullableEnum<PaymentMeansTypeCodes>(),
            Information = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:Information", nsmgr),
            SEPACreditorIdentifier = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:CreditorReferenceID", nsmgr),
            SEPAMandateReference = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SpecifiedTradePaymentTerms/ram:DirectDebitMandateID", nsmgr)
        };
        var financialCardId = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:ApplicableTradeSettlementFinancialCard/ram:ID", nsmgr);
        var financialCardCardholderName = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:ApplicableTradeSettlementFinancialCard/ram:CardholderName", nsmgr);

        if (!string.IsNullOrWhiteSpace(financialCardId) || !string.IsNullOrWhiteSpace(financialCardCardholderName))
        {
            tempPaymentMeans.FinancialCard = new FinancialCard()
            {
                Id = financialCardId,
                CardholderName = financialCardCardholderName
            };
        }

        retval.PaymentMeans = tempPaymentMeans;

        retval.BillingPeriodStart = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:BillingSpecifiedPeriod/ram:StartDateTime", nsmgr);
        retval.BillingPeriodEnd = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:BillingSpecifiedPeriod/ram:EndDateTime", nsmgr);

        // the financial institution (BIC) is optional, so account and institution are paired per payment means
        foreach (XmlNode paymentMeansNode in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans", nsmgr))
        {
            var creditorFinancialAccountNode = paymentMeansNode.SelectSingleNode("ram:PayeePartyCreditorFinancialAccount", nsmgr);
            if (creditorFinancialAccountNode == null)
            {
                continue;
            }

            var creditorFinancialInstitutionNode = paymentMeansNode.SelectSingleNode("ram:PayeeSpecifiedCreditorFinancialInstitution", nsmgr);
            retval.AddCreditorFinancialAccount(iban: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:IBANID", nsmgr),
                bic: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:BICID", nsmgr),
                id: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:ProprietaryID", nsmgr),
                bankleitzahl: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:GermanBankleitzahlID", nsmgr),
                bankName: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:Name", nsmgr),
                name: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:AccountName", nsmgr));
        }

        var specifiedTradeSettlementPaymentMeansNodes = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans", nsmgr);

        foreach (var specifiedTradeSettlementPaymentMeansNode in specifiedTradeSettlementPaymentMeansNodes.OfType<XmlNode>())
        {
            var payerPartyDebtorFinancialAccountNode = specifiedTradeSettlementPaymentMeansNode.SelectSingleNode("ram:PayerPartyDebtorFinancialAccount", nsmgr);

            if (payerPartyDebtorFinancialAccountNode == null)
            {
                continue;
            }

            var account = new BankAccount()
            {
                ID = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, ".//ram:ProprietaryID", nsmgr),
                IBAN = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, ".//ram:IBANID", nsmgr),
                Bankleitzahl = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, ".//ram:GermanBankleitzahlID", nsmgr),
                BankName = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, ".//ram:Name", nsmgr)
            };

            retval._AddDebitorFinancialAccount(account);
        }

        //XmlNodeList debitorFinancialAccountNodes = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayerPartyDebtorFinancialAccount", nsmgr);
        //XmlNodeList debitorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayerSpecifiedDebtorFinancialInstitution", nsmgr);

        //if (debitorFinancialAccountNodes.Count == debitorFinancialInstitutions.Count)
        //{
        //    for (int i = 0; i < debitorFinancialAccountNodes.Count; i++)
        //    {
        //        BankAccount account = new BankAccount()
        //        {
        //            ID = XmlUtils.NodeAsString(debitorFinancialAccountNodes[0], ".//ram:ProprietaryID", nsmgr),
        //            IBAN = XmlUtils.NodeAsString(debitorFinancialAccountNodes[0], ".//ram:IBANID", nsmgr),
        //            BIC = XmlUtils.NodeAsString(debitorFinancialInstitutions[0], ".//ram:BICID", nsmgr),
        //            Bankleitzahl = XmlUtils.NodeAsString(debitorFinancialInstitutions[0], ".//ram:GermanBankleitzahlID", nsmgr),
        //            BankName = XmlUtils.NodeAsString(debitorFinancialInstitutions[0], ".//ram:Name", nsmgr),
        //        };

        //        retval.DebitorBankAccounts.Add(account);
        //    } // !for(i)
        //}

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax", nsmgr))
        {
            retval._AddApplicableTradeTax(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculatedAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, ".//ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:AllowanceChargeBasisAmount", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:ExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
                    XmlUtils.NodeAsString(node, ".//ram:ExemptionReason", nsmgr),
                    lineTotalBasisAmount: XmlUtils.NodeAsDecimal(node, ".//ram:LineTotalBasisAmount", nsmgr))
                .SetTaxPointDate(XmlUtils.NodeAsDateTime(node, ".//ram:TaxPointDate/udt:DateString", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:DueDateTypeCode", nsmgr).StringToNullableEnum<DateTypeCodes>());
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeAllowanceCharge", nsmgr))
        {
            var chargeIndicator = XmlUtils.NodeAsBool(node, ".//ram:ChargeIndicator", nsmgr);
            if (chargeIndicator) // charge
            {
                retval._AddTradeCharge(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode", nsmgr).StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                retval._AddTradeAllowance(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode", nsmgr).StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedLogisticsServiceCharge", nsmgr))
        {
            retval._AddLogisticsServiceCharge(XmlUtils.NodeAsDecimal(node, ".//ram:AppliedAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                XmlUtils.NodeAsDecimal(node, ".//ram:AppliedTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value);
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedTradePaymentTerms", nsmgr))
        {
            var discountPercent = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:CalculationPercent", nsmgr, null);
            var discountDueDays = _nodeAsDueDays(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisPeriodMeasure", nsmgr);
            var discountBaseAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisAmount", nsmgr, null);
            var discountActualAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:ActualDiscountAmount", nsmgr, null);
            var penaltyPercent = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:CalculationPercent", nsmgr, null);
            var penaltyDueDays = _nodeAsDueDays(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisPeriodMeasure", nsmgr);
            var penaltyBaseAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisAmount", nsmgr, null);
            var penaltyActualAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:ActualPenaltyAmount", nsmgr, null);
            var paymentTermsType = discountPercent.HasValue ? PaymentTermsType.Skonto :
                penaltyPercent.HasValue ? PaymentTermsType.Verzug :
                (PaymentTermsType?)null;

            retval.AddTradePaymentTerms(XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr),
                XmlUtils.NodeAsDateTime(node, ".//ram:DueDateDateTime/udt:DateTimeString", nsmgr),
                paymentTermsType,
                discountDueDays ?? penaltyDueDays,
                discountPercent ?? penaltyPercent,
                discountBaseAmount ?? penaltyBaseAmount,
                discountActualAmount ?? penaltyActualAmount);
        }

        retval.LineTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:LineTotalAmount", nsmgr);
        retval.ChargeTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:ChargeTotalAmount", nsmgr);
        retval.AllowanceTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:AllowanceTotalAmount", nsmgr);
        retval.TaxBasisAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TaxBasisTotalAmount", nsmgr);

        // BT-110: TaxTotalAmount in invoice currency — prefer the element with matching currencyID, fall back to first element
        retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, $"//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TaxTotalAmount[@currencyID='{retval.Currency.EnumToString()}']", nsmgr);
        if (!retval.TaxTotalAmount.HasValue)
        {
            retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TaxTotalAmount", nsmgr);
        }

        // BT-111: TaxTotalAmount in accounting currency — only when BT-6 differs from BT-5
        if (retval.TaxCurrency.HasValue && retval.TaxCurrency.Value != retval.Currency)
        {
            retval.TaxTotalAmountInAccountingCurrency = XmlUtils.NodeAsDecimal(doc.DocumentElement, $"//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TaxTotalAmount[@currencyID='{retval.TaxCurrency.Value.EnumToString()}']", nsmgr);
        }

        retval.GrandTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:GrandTotalAmount", nsmgr);
        retval.RoundingAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:RoundingAmount", nsmgr);
        retval.TotalPrepaidAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TotalPrepaidAmount", nsmgr);
        retval.DuePayableAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:DuePayableAmount", nsmgr);

        // in this version we should only have on invoice referenced document but nevertheless...
        foreach (XmlNode invoiceReferencedDocumentNodes in doc.DocumentElement.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:InvoiceReferencedDocument", nsmgr))
        {
            retval.AddInvoiceReferencedDocument(
                XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./ram:IssuerAssignedID", nsmgr),
                XmlUtils.NodeAsDateTime(invoiceReferencedDocumentNodes, "./ram:FormattedIssueDateTime", nsmgr)
            );
        }

        // BT-19
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr))
        {
            retval.AddReceivableSpecifiedTradeAccountingAccount(
                AccountID: XmlUtils.NodeAsString(node, "./ram:ID", nsmgr),
                AccountTypeCode: XmlUtils.NodeAsString(node, "./ram:TypeCode", nsmgr).StringToNullableEnum<AccountingAccountTypeCodes>());
        }



        var buyerOrderReferencedDocumentNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:BuyerOrderReferencedDocument", nsmgr);
        if (buyerOrderReferencedDocumentNode != null)
        {
            retval.OrderDate = DataTypeReader.ReadFormattedIssueDateTime(buyerOrderReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr);
            retval.OrderNo = XmlUtils.NodeAsString(buyerOrderReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr);
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:IncludedSupplyChainTradeLineItem", nsmgr))
        {
            retval._AddTradeLineItem(_parseTradeLineItem(node, retval.Currency, nsmgr));
        }

        var deliveryCodeStr = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:ApplicableTradeDeliveryTerms/ram:DeliveryTypeCode", nsmgr);
        if (!string.IsNullOrWhiteSpace(deliveryCodeStr))
        {
            var tradeCode = deliveryCodeStr.StringToNullableEnum<TradeDeliveryTermCodes>();
            if (tradeCode != null)
            {
                retval.ApplicableTradeDeliveryTermsCode = tradeCode;
            }
        }

        //SellerOrderReferencedDocument
        var sellerOrderReferencedDocumentNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:SellerOrderReferencedDocument", nsmgr);
        if (sellerOrderReferencedDocumentNode != null)
        {
            retval.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(sellerOrderReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(sellerOrderReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        // BT-12
        var contractReferencedDocumentNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:ContractReferencedDocument", nsmgr);
        if (contractReferencedDocumentNode != null)
        {
            retval.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(contractReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(contractReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        // BT-11
        var specifiedProcuringProjectNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:SpecifiedProcuringProject", nsmgr);
        if (specifiedProcuringProjectNode != null)
        {
            retval.SpecifiedProcuringProject = new SpecifiedProcuringProject()
            {
                ID = XmlUtils.NodeAsString(specifiedProcuringProjectNode, "ram:ID", nsmgr),
                Name = XmlUtils.NodeAsString(specifiedProcuringProjectNode, "ram:Name", nsmgr)
            };
        }



        return retval;

    } // !Load()


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var validURIs = new List<string>()
        {
            "urn:cen.eu:EN16931:2017#conformant#urn:zugferd.de:2p0:extended", // Profil EXTENDED
            "urn:cen.eu:EN16931:2017", // Profil EN 16931 (COMFORT)" +
            "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:comfort", // Profil COMFORT
            "urn:cen.eu:EN16931:2017#compliant#urn:zugferd.de:2p0:basic", // Profil BASIC
            "urn:zugferd.de:2p0:basicwl", // Profil BASIC WL
            "urn:zugferd.de:2p0:minimum" // Profil MINIMUM
        };

        return _IsReadableByThisReaderVersion(stream, validURIs);
    } // !IsReadableByThisReaderVersion()


    private static TradeLineItem _parseTradeLineItem(XmlNode tradeLineItem, CurrencyCodes documentCurrency, XmlNamespaceManager nsmgr = null)
    {
        if (tradeLineItem == null)
        {
            return null;
        }

        var lineId = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:LineID", nsmgr, string.Empty);

        var lineStatusCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:LineStatusCode", nsmgr, null).StringToNullableEnum<LineStatusCodes>();
        var lineStatusReasonCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:LineStatusReasonCode", nsmgr, null).StringToNullableEnum<LineStatusReasonCodes>();

        var item = new TradeLineItem(lineId)
        {
            GlobalID = new GlobalID(XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID", nsmgr)),
            SellerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:SellerAssignedID", nsmgr),
            BuyerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:BuyerAssignedID", nsmgr),
            Name = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Name", nsmgr),
            Description = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Description", nsmgr),
            OriginTradeCountry = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:OriginTradeCountry/ram:ID", nsmgr).StringToNullableEnum<CountryCodes>(),
            BilledQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:BilledQuantity", nsmgr, 0).Value,
            ChargeFreeQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:ChargeFreeQuantity", nsmgr),
            ChargeFreeUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ChargeFreeQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            PackageQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:PackageQuantity", nsmgr),
            PackageUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:PackageQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            ShipTo = _nodeAsParty(tradeLineItem, ".//ram:ShipToTradeParty", nsmgr),
            LineTotalAmount = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:LineTotalAmount", nsmgr),
            TaxCategoryCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
            TaxType = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
            TaxPercent = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:ApplicableTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
            TaxExemptionReason = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:ExemptionReason", nsmgr, null),
            TaxExemptionReasonCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:ExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
            NetUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:NetPriceProductTradePrice/ram:ChargeAmount", nsmgr) ?? 0,
            NetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:NetPriceProductTradePrice/ram:BasisQuantity", nsmgr),
            GrossUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:GrossPriceProductTradePrice/ram:ChargeAmount", nsmgr),
            GrossQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:GrossPriceProductTradePrice/ram:BasisQuantity", nsmgr),
            UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            BillingPeriodStart = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:StartDateTime/udt:DateTimeString", nsmgr),
            BillingPeriodEnd = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:EndDateTime/udt:DateTimeString", nsmgr)
        };

        item.AssociatedDocument.SetLineStatus(lineStatusCode, lineStatusReasonCode);

        if (tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:ApplicableProductCharacteristic", nsmgr) != null)
        {
            foreach (XmlNode applicableProductCharacteristic in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:ApplicableProductCharacteristic", nsmgr))
            {
                item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
                {
                    Description = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//ram:Description", nsmgr),
                    Value = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//ram:Value", nsmgr)
                });
            }
        }

        foreach (XmlNode includedItem in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:IncludedReferencedProduct", nsmgr))
        {
            QuantityCodes? unitCode = null;
            var unitCodeAsString = XmlUtils.NodeAsString(includedItem, ".//ram:UnitQuantity/@unitCode", nsmgr, null);

            if (!string.IsNullOrWhiteSpace(unitCodeAsString))
            {
                unitCode = unitCodeAsString.StringToNullableEnum<QuantityCodes>();
            }

            item.IncludedReferencedProducts.Add(new IncludedReferencedProduct()
            {
                GlobalID = new GlobalID(XmlUtils.NodeAsString(includedItem, ".//ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                    XmlUtils.NodeAsString(includedItem, ".//ram:GlobalID", nsmgr)),
                SellerAssignedID = XmlUtils.NodeAsString(includedItem, ".//ram:SellerAssignedID", nsmgr),
                BuyerAssignedID = XmlUtils.NodeAsString(includedItem, ".//ram:BuyerAssignedID", nsmgr),
                Name = XmlUtils.NodeAsString(includedItem, ".//ram:Name", nsmgr),
                Description = XmlUtils.NodeAsString(includedItem, ".//ram:Description", nsmgr),
                UnitQuantity = XmlUtils.NodeAsDecimal(includedItem, ".//ram:UnitQuantity", nsmgr, null),
                UnitCode = unitCode
            });
        }

        if (tradeLineItem.SelectSingleNode(".//ram:AssociatedDocumentLineDocument", nsmgr) != null)
        {
            var noteNodes = tradeLineItem.SelectNodes(".//ram:AssociatedDocumentLineDocument/ram:IncludedNote", nsmgr);
            foreach (XmlNode noteNode in noteNodes)
            {
                item.AssociatedDocument.Notes.Add(new Note(
                    content: XmlUtils.NodeAsString(noteNode, ".//ram:Content", nsmgr),
                    subjectCode: XmlUtils.NodeAsString(noteNode, ".//ram:SubjectCode", nsmgr).StringToNullableEnum<SubjectCodes>(),
                    contentCode: XmlUtils.NodeAsString(noteNode, ".//ram:ContentCode", nsmgr).StringToNullableEnum<ContentCodes>()
                ));
            }

        }

        var appliedTradeAllowanceChargeNodes = tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge", nsmgr);
        foreach (XmlNode appliedTradeAllowanceChargeNode in appliedTradeAllowanceChargeNodes)
        {
            var chargeIndicator = XmlUtils.NodeAsBool(appliedTradeAllowanceChargeNode, "./ram:ChargeIndicator/udt:Indicator", nsmgr);
            var basisAmount = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:BasisAmount", nsmgr, null);
            var currency = XmlUtils.NodeAsString(appliedTradeAllowanceChargeNode, "./ram:BasisAmount/@currencyID", nsmgr);
            if (string.IsNullOrEmpty(currency))
            {
                currency = XmlUtils.NodeAsString(appliedTradeAllowanceChargeNode, "./ram:ActualAmount/@currencyID", nsmgr);
            }
            var actualAmount = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:ActualAmount", nsmgr, 0).Value;
            var reason = XmlUtils.NodeAsString(appliedTradeAllowanceChargeNode, "./ram:Reason", nsmgr);

            if (chargeIndicator) // charge
            {
                item.AddTradeCharge(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    reason);
            }
            else // allowance
            {
                item.AddTradeAllowance(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    reason);
            }
        }

        if (!item.UnitCode.HasValue)
        {
            // UnitCode alternativ aus BilledQuantity extrahieren
            item.UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>();
        }

        var buyerOrderReferencedDocumentNode = tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument", nsmgr);
        if (buyerOrderReferencedDocumentNode != null)
        {
            item.BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(buyerOrderReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                LineID = XmlUtils.NodeAsString(buyerOrderReferencedDocumentNode, "ram:LineID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(buyerOrderReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        var deliveryNoteReferencedDocumentNode = tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument", nsmgr);
        if (deliveryNoteReferencedDocumentNode != null)
        {
            item.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(deliveryNoteReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                LineID = XmlUtils.NodeAsString(deliveryNoteReferencedDocumentNode, "ram:LineID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(deliveryNoteReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime", nsmgr) != null)
        {
            item.ActualDeliveryDate = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);
        }

        var contractReferencedDocument = tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument", nsmgr);
        if (contractReferencedDocument != null)
        {
            item.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(contractReferencedDocument, "ram:IssuerAssignedID", nsmgr),
                LineID = XmlUtils.NodeAsString(contractReferencedDocument, "ram:LineID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(contractReferencedDocument, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        //Get all referenced AND embedded documents
        var referenceNodes = tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        foreach (XmlNode referenceNode in referenceNodes)
        {
            item.AdditionalReferencedDocuments.Add(_getAdditionalReferencedDocument(referenceNode, nsmgr));
        }

        // BT-133
        foreach (XmlNode accountNode in tradeLineItem.SelectNodes("./ram:SpecifiedLineTradeSettlement/ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr))
        {
            item.ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount()
            {
                TradeAccountID = XmlUtils.NodeAsString(accountNode, "./ram:ID", nsmgr),
                TradeAccountTypeCode = XmlUtils.NodeAsString(accountNode, "./ram:TypeCode", nsmgr).StringToNullableEnum<AccountingAccountTypeCodes>()
            });
        }

        return item;
    } // !_parseTradeLineItem()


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

        var retval = new Party()
        {
            ID = new GlobalID(XmlUtils.NodeAsString(node, "ram:ID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "ram:ID", nsmgr)),
            GlobalID = new GlobalID(XmlUtils.NodeAsString(node, "ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "ram:GlobalID", nsmgr)),
            Name = XmlUtils.NodeAsString(node, "ram:Name", nsmgr),
            Description = XmlUtils.NodeAsString(node, "ram:Description", nsmgr), // BT-33 Seller only
            Postcode = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:PostcodeCode", nsmgr),
            City = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:CityName", nsmgr),
            Country = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:CountryID", nsmgr).StringToNullableEnum<CountryCodes>()
        };

        var lineOne = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:LineOne", nsmgr);
        var lineTwo = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:LineTwo", nsmgr);

        if (!string.IsNullOrWhiteSpace(lineTwo))
        {
            retval.Street2 = lineOne;
            retval.ContactName = lineOne;
            retval.Street = lineTwo;
        }
        else
        {
            retval.Street = lineOne;
            retval.Street2 = null;
        }

        retval.AddressLine3 = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:LineThree", nsmgr);
        retval.CountrySubdivisionName = XmlUtils.NodeAsString(node, "ram:PostalTradeAddress/ram:CountrySubDivisionName", nsmgr);

        return retval;
    } // !_nodeAsParty()


    /// <summary>
    /// Reads URIUniversalCommunication/URIID (BT-34, BT-49). Addresses with a scheme that is not
    /// part of ElectronicAddressSchemeIdentifiers cannot be represented and are ignored.
    /// </summary>
    private static ElectronicAddress _nodeAsElectronicAddress(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr)
    {
        var node = baseNode?.SelectSingleNode(xpath, nsmgr);
        var address = node?.InnerText;
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var schemeID = XmlUtils.NodeAsString(node, "@schemeID", nsmgr).StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();
        if (!schemeID.HasValue)
        {
            return null;
        }

        return new ElectronicAddress()
        {
            Address = address,
            ElectronicAddressSchemeID = schemeID.Value
        };
    } // !_nodeAsElectronicAddress()


    private static Contact _nodeAsContact(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr)
    {
        var node = baseNode?.SelectSingleNode(xpath, nsmgr);
        if (node == null)
        {
            return null;
        }

        return new Contact()
        {
            Name = XmlUtils.NodeAsString(node, "ram:PersonName", nsmgr),
            OrgUnit = XmlUtils.NodeAsString(node, "ram:DepartmentName", nsmgr),
            PhoneNo = XmlUtils.NodeAsString(node, "ram:TelephoneUniversalCommunication/ram:CompleteNumber", nsmgr),
            FaxNo = XmlUtils.NodeAsString(node, "ram:FaxUniversalCommunication/ram:CompleteNumber", nsmgr),
            EmailAddress = XmlUtils.NodeAsString(node, "ram:EmailURIUniversalCommunication/ram:URIID", nsmgr)
        };
    } // !_nodeAsContact()


    /// <summary>
    /// Reads a BasisPeriodMeasure of payment discount/penalty terms as number of days.
    /// Measures in other units than days cannot be represented by PaymentTerms.DueDays and are ignored.
    /// </summary>
    private static int? _nodeAsDueDays(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr)
    {
        var measureNode = baseNode.SelectSingleNode(xpath, nsmgr);
        if (measureNode == null)
        {
            return null;
        }

        var unitCode = XmlUtils.NodeAsString(measureNode, "@unitCode", nsmgr);
        if (!string.IsNullOrWhiteSpace(unitCode) && (unitCode.StringToNullableEnum<QuantityCodes>() != QuantityCodes.DAY))
        {
            return null;
        }

        var days = XmlUtils.NodeAsDecimal(measureNode, ".", nsmgr);
        return days.HasValue ? (int)days.Value : null;
    } // !_nodeAsDueDays()

    private static AdditionalReferencedDocument _getAdditionalReferencedDocument(XmlNode node, XmlNamespaceManager nsmgr)
    {
        var strBase64BinaryData = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject", nsmgr);
        return new AdditionalReferencedDocument
        {
            ID = XmlUtils.NodeAsString(node, "ram:IssuerAssignedID", nsmgr),
            TypeCode = XmlUtils.NodeAsString(node, "ram:TypeCode", nsmgr).StringToNullableEnum<AdditionalReferencedDocumentTypeCode>(),
            Name = XmlUtils.NodeAsString(node, "ram:Name", nsmgr),
            IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(node, "ram:FormattedIssueDateTime", nsmgr),
            AttachmentBinaryObject = !string.IsNullOrWhiteSpace(strBase64BinaryData) ? Convert.FromBase64String(strBase64BinaryData) : null,
            Filename = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject/@filename", nsmgr),
            ReferenceTypeCode = XmlUtils.NodeAsString(node, "ram:ReferenceTypeCode", nsmgr).StringToNullableEnum<ReferenceTypeCodes>()
        };
    }

}
