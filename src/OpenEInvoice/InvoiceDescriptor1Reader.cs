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

using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace OpenEInvoice;

internal class InvoiceDescriptor1Reader : IInvoiceDescriptorReader
{
    public InvoiceDescriptor1Reader()
    {
        _Namespaces = new Dictionary<string, string>
        {
            { "xsi", "http://www.w3.org/2001/XMLSchema-instance" },
            { "rsm", "urn:ferd:CrossIndustryDocument:invoice:1p0" },
            { "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12" },
            { "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:15" }
        };
    } // !InvoiceDescriptor1Reader()


    /// <summary>
    /// Parses the ZUGFeRD invoice from the given stream.
    ///
    /// Make sure that the stream is open, otherwise an IllegalStreamException exception is thrown.
    /// Important: the stream will not be closed by this function.
    /// </summary>
    /// <param name="stream">The stream to read, positioned at the start of the invoice</param>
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
            IsTest = XmlUtils.NodeAsBool(doc.DocumentElement, "//rsm:SpecifiedExchangedDocumentContext/ram:TestIndicator", nsmgr, false),
            BusinessProcess = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BusinessProcessSpecifiedDocumentContextParameter/ram:ID", nsmgr),
            Profile = Profile.FromString(XmlUtils.NodeAsString(doc.DocumentElement, "//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)),
            Name = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:HeaderExchangedDocument/ram:Name", nsmgr),
            Type = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:HeaderExchangedDocument/ram:TypeCode", nsmgr).StringToEnum<InvoiceType>(),
            InvoiceNo = XmlUtils.NodeAsString(doc.DocumentElement, "//rsm:HeaderExchangedDocument/ram:ID", nsmgr),
            InvoiceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//rsm:HeaderExchangedDocument/ram:IssueDateTime/udt:DateTimeString", nsmgr)
        };

        foreach (XmlNode node in doc.SelectNodes("//rsm:HeaderExchangedDocument/ram:IncludedNote", nsmgr))
        {
            var content = XmlUtils.NodeAsString(node, ".//ram:Content", nsmgr);
            var subjectCodeAsString = XmlUtils.NodeAsString(node, ".//ram:SubjectCode", nsmgr);
            var subjectCode = subjectCodeAsString.StringToNullableEnum<SubjectCodes>();
            var contentCodeAsString = XmlUtils.NodeAsString(node, ".//ram:ContentCode", nsmgr);
            var contentCode = contentCodeAsString.StringToNullableEnum<ContentCodes>();
            retval.AddNote(content, subjectCode, contentCode);
        }

        retval.ReferenceOrderNo = XmlUtils.NodeAsString(doc, "//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerReference", nsmgr);

        retval.Seller = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeAgreement/ram:SellerTradeParty", nsmgr);
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableSupplyChainTradeAgreement/ram:SellerTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddSellerTaxRegistration(id, TaxRegistrationSchemeID.FromString(schemeID));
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

        retval.Buyer = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerTradeParty", nsmgr);
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.FromString(schemeID));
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

        //Read TransportModeCodes --> BT-X-152
        if (XmlUtils.NodeExists(doc, "//ram:ApplicableSupplyChainTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr))
        {
            retval.TransportMode = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr).StringToNullableEnum<TransportModeCodes>();
        }

        retval.ShipTo = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:ShipToTradeParty", nsmgr);
        retval.ShipToContact = _nodeAsContact(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:ShipToTradeParty/ram:DefinedTradeContact", nsmgr);
        retval.ShipFrom = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:ShipFromTradeParty", nsmgr);
        retval.ActualDeliveryDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);

        var deliveryNoteNoAsString = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:ID", nsmgr);
        var deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssueDateTime/udt:DateTimeString", nsmgr);

        if (!deliveryNoteDate.HasValue)
        {
            deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssueDateTime", nsmgr);
        }

        if (deliveryNoteDate.HasValue || !string.IsNullOrWhiteSpace(deliveryNoteNoAsString))
        {
            retval.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = deliveryNoteNoAsString,
                IssueDateTime = deliveryNoteDate
            };
        }

        retval.Invoicee = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:InvoiceeTradeParty", nsmgr);
        retval.Payee = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:PayeeTradeParty", nsmgr);

        retval.PaymentReference = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:PaymentReference", nsmgr);
        retval.Currency = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:InvoiceCurrencyCode", nsmgr).StringToEnum<CurrencyCodes>();

        // Note: the model holds a single PaymentMeans; type code and information are read from the first SpecifiedTradeSettlementPaymentMeans.
        var paymentMeans = new PaymentMeans()
        {
            TypeCode = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:TypeCode", nsmgr).StringToNullableEnum<PaymentMeansTypeCodes>(),
            Information = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:Information", nsmgr),
            SEPACreditorIdentifier = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:ID/@schemeAgencyID", nsmgr), // <ram:ID schemeAgencyID="creditor identifier">mandate reference</ram:ID>
            SEPAMandateReference = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:ID", nsmgr)
        };
        retval.PaymentMeans = paymentMeans;

        retval.BillingPeriodStart = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:BillingSpecifiedPeriod/ram:StartDateTime", nsmgr);
        retval.BillingPeriodEnd = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeSettlement/ram:BillingSpecifiedPeriod/ram:EndDateTime", nsmgr);

        // the financial institution is optional, so account and institution are paired per payment means
        foreach (XmlNode paymentMeansNode in doc.SelectNodes("//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans", nsmgr))
        {
            var creditorFinancialAccountNode = paymentMeansNode.SelectSingleNode("ram:PayeePartyCreditorFinancialAccount", nsmgr);
            if (creditorFinancialAccountNode != null)
            {
                var creditorFinancialInstitutionNode = paymentMeansNode.SelectSingleNode("ram:PayeeSpecifiedCreditorFinancialInstitution", nsmgr);
                retval.AddCreditorFinancialAccount(iban: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:IBANID", nsmgr),
                    bic: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:BICID", nsmgr),
                    id: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:ProprietaryID", nsmgr),
                    bankleitzahl: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:GermanBankleitzahlID", nsmgr),
                    bankName: XmlUtils.NodeAsString(creditorFinancialInstitutionNode, ".//ram:Name", nsmgr),
                    name: XmlUtils.NodeAsString(creditorFinancialAccountNode, ".//ram:AccountName", nsmgr));
            }

            var debitorFinancialAccountNode = paymentMeansNode.SelectSingleNode("ram:PayerPartyDebtorFinancialAccount", nsmgr);
            if (debitorFinancialAccountNode != null)
            {
                var debitorFinancialInstitutionNode = paymentMeansNode.SelectSingleNode("ram:PayerSpecifiedDebtorFinancialInstitution", nsmgr);
                retval.AddDebitorFinancialAccount(iban: XmlUtils.NodeAsString(debitorFinancialAccountNode, ".//ram:IBANID", nsmgr),
                    bic: XmlUtils.NodeAsString(debitorFinancialInstitutionNode, ".//ram:BICID", nsmgr),
                    id: XmlUtils.NodeAsString(debitorFinancialAccountNode, ".//ram:ProprietaryID", nsmgr),
                    bankleitzahl: XmlUtils.NodeAsString(debitorFinancialInstitutionNode, ".//ram:GermanBankleitzahlID", nsmgr),
                    bankName: XmlUtils.NodeAsString(debitorFinancialInstitutionNode, ".//ram:Name", nsmgr));
            }
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableSupplyChainTradeSettlement/ram:ApplicableTradeTax", nsmgr))
        {
            retval._AddApplicableTradeTax(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsDecimal(node, ".//ram:ApplicablePercent", nsmgr, 0).Value,
                XmlUtils.NodeAsDecimal(node, ".//ram:CalculatedAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsString(node, ".//ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                XmlUtils.NodeAsString(node, ".//ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                XmlUtils.NodeAsDecimal(node, ".//ram:AllowanceChargeBasisAmount", nsmgr),
                lineTotalBasisAmount: XmlUtils.NodeAsDecimal(node, ".//ram:LineTotalBasisAmount", nsmgr));
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedTradeAllowanceCharge", nsmgr))
        {
            var chargeIndicator = XmlUtils.NodeAsBool(node, ".//ram:ChargeIndicator", nsmgr);
            if (chargeIndicator) // charge
            {
                retval._AddTradeCharge(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, "./ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:ApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode", nsmgr).StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                retval._AddTradeAllowance(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, "./ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:ApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode", nsmgr).StringToNullableEnum<AllowanceReasonCodes>());
            }


        }

        foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedLogisticsServiceCharge", nsmgr))
        {
            retval._AddLogisticsServiceCharge(XmlUtils.NodeAsDecimal(node, ".//ram:AppliedAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                XmlUtils.NodeAsDecimal(node, ".//ram:AppliedTradeTax/ram:ApplicablePercent", nsmgr, 0).Value);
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

        retval.LineTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:LineTotalAmount", nsmgr, 0).Value;
        retval.ChargeTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:ChargeTotalAmount", nsmgr, null);
        retval.AllowanceTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:AllowanceTotalAmount", nsmgr, null);
        retval.TaxBasisAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:TaxBasisTotalAmount", nsmgr, null);
        retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:TaxTotalAmount", nsmgr, 0).Value;
        retval.GrandTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:GrandTotalAmount", nsmgr, 0).Value;
        retval.TotalPrepaidAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:TotalPrepaidAmount", nsmgr, null);
        retval.DuePayableAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "//ram:SpecifiedTradeSettlementMonetarySummation/ram:DuePayableAmount", nsmgr, 0).Value;

        retval.OrderDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:IssueDateTime/udt:DateTimeString", nsmgr);
        if (!retval.OrderDate.HasValue)
        {
            retval.OrderDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:IssueDateTime", nsmgr);
        }
        retval.OrderNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:ID", nsmgr);

        foreach (XmlNode referenceNode in doc.DocumentElement.SelectNodes("//ram:ApplicableSupplyChainTradeAgreement/ram:AdditionalReferencedDocument", nsmgr))
        {
            var typeCodeAsString = XmlUtils.NodeAsString(referenceNode, "ram:TypeCode", nsmgr);
            var typeCode = typeCodeAsString.StringToNullableEnum<AdditionalReferencedDocumentTypeCode>();
            var referenceTypeCode = XmlUtils.NodeAsString(referenceNode, "ram:ReferenceTypeCode", nsmgr).StringToNullableEnum<ReferenceTypeCodes>();

            // The ZUGFeRD 1.0 code list for ReferencedDocument/TypeCode is UNTDID 1153 (e.g. VN, AAJ),
            // which is modelled as ReferenceTypeCode
            if (!typeCode.HasValue && !referenceTypeCode.HasValue)
            {
                referenceTypeCode = typeCodeAsString.StringToNullableEnum<ReferenceTypeCodes>();
            }

            retval.AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(referenceNode, "ram:ID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(referenceNode, "ram:IssueDateTime", nsmgr),
                TypeCode = typeCode,
                ReferenceTypeCode = referenceTypeCode
            });
        }


        foreach (XmlNode node in doc.SelectNodes("//ram:IncludedSupplyChainTradeLineItem", nsmgr))
        {
            retval._AddTradeLineItem(_parseTradeLineItem(node, retval.Currency, nsmgr));
        }
        return retval;
    } // !Load()


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var validURIs = new List<string>()
        {
            "urn:ferd:invoice:1.0:basic",
            "urn:ferd:invoice:1.0:comfort",
            "urn:ferd:invoice:1.0:extended",
            "urn:ferd:CrossIndustryDocument:invoice:1p0:basic",
            "urn:ferd:CrossIndustryDocument:invoice:1p0:comfort",
            "urn:ferd:CrossIndustryDocument:invoice:1p0:extended"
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
        var item = new TradeLineItem(lineId)
        {
            GlobalID = new GlobalID(XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID", nsmgr)),
            SellerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:SellerAssignedID", nsmgr),
            BuyerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:BuyerAssignedID", nsmgr),
            Name = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Name", nsmgr),
            Description = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Description", nsmgr),
            BilledQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:BilledQuantity", nsmgr, 0).Value,
            ChargeFreeQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:ChargeFreeQuantity", nsmgr),
            ChargeFreeUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:ChargeFreeQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            PackageQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:PackageQuantity", nsmgr),
            PackageUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:PackageQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            OriginTradeCountry = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:OriginTradeCountry/ram:ID", nsmgr).StringToNullableEnum<CountryCodes>(),
            ShipTo = _nodeAsParty(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:ShipToTradeParty", nsmgr),
            LineTotalAmount = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:LineTotalAmount", nsmgr, 0),
            TaxCategoryCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
            TaxType = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
            TaxPercent = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:ApplicableTradeTax/ram:ApplicablePercent", nsmgr, 0).Value,
            NetUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:NetPriceProductTradePrice/ram:ChargeAmount", nsmgr, 0).Value,
            NetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:NetPriceProductTradePrice/ram:BasisQuantity", nsmgr),
            GrossUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:GrossPriceProductTradePrice/ram:ChargeAmount", nsmgr, 0).Value,
            GrossQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:GrossPriceProductTradePrice/ram:BasisQuantity", nsmgr),
            UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            BillingPeriodStart = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:StartDateTime/udt:DateTimeString", nsmgr),
            BillingPeriodEnd = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:EndDateTime/udt:DateTimeString", nsmgr)
        };

        foreach (XmlNode characteristicNode in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:ApplicableProductCharacteristic", nsmgr))
        {
            item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
            {
                Description = XmlUtils.NodeAsString(characteristicNode, "ram:Description", nsmgr),
                Value = XmlUtils.NodeAsString(characteristicNode, "ram:Value", nsmgr)
            });
        }

        foreach (XmlNode includedItem in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:IncludedReferencedProduct", nsmgr))
        {
            item.IncludedReferencedProducts.Add(new IncludedReferencedProduct()
            {
                GlobalID = new GlobalID(XmlUtils.NodeAsString(includedItem, "ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                    XmlUtils.NodeAsString(includedItem, "ram:GlobalID", nsmgr)),
                SellerAssignedID = XmlUtils.NodeAsString(includedItem, "ram:SellerAssignedID", nsmgr),
                BuyerAssignedID = XmlUtils.NodeAsString(includedItem, "ram:BuyerAssignedID", nsmgr),
                Name = XmlUtils.NodeAsString(includedItem, "ram:Name", nsmgr),
                Description = XmlUtils.NodeAsString(includedItem, "ram:Description", nsmgr),
                UnitQuantity = XmlUtils.NodeAsDecimal(includedItem, "ram:UnitQuantity", nsmgr, null),
                UnitCode = XmlUtils.NodeAsString(includedItem, "ram:UnitQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>()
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

        var appliedTradeAllowanceChargeNodes = tradeLineItem.SelectNodes(".//ram:SpecifiedSupplyChainTradeAgreement/ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge", nsmgr);
        foreach (XmlNode appliedTradeAllowanceChargeNode in appliedTradeAllowanceChargeNodes)
        {
            var chargeIndicator = XmlUtils.NodeAsBool(appliedTradeAllowanceChargeNode, "./ram:ChargeIndicator/udt:Indicator", nsmgr);
            var basisAmount = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:BasisAmount", nsmgr, null);
            var calculationPercent = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:CalculationPercent", nsmgr, 0).Value;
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
                    calculationPercent,
                    reason);
            }
            else // allowance
            {
                item.AddTradeAllowance(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    calculationPercent,
                    reason);
            }
        }

        if (!item.UnitCode.HasValue)
        {
            // alternatively take the UnitCode from BilledQuantity
            item.UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>();
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:ID", nsmgr) != null)
        {
            item.BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:ID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:IssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:LineID", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:ID", nsmgr) != null)
        {
            item.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:ID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:LineID", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedSupplyChainTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime", nsmgr) != null)
        {
            item.ActualDeliveryDate = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedSupplyChainTradeAgreement/ram:ContractReferencedDocument/ram:ID", nsmgr) != null)
        {
            item.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:ContractReferencedDocument/ram:ID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:ContractReferencedDocument/ram:IssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:ContractReferencedDocument/ram:LineID", nsmgr)
            };
        }

        var referenceNodes = tradeLineItem.SelectNodes(".//ram:SpecifiedSupplyChainTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        foreach (XmlNode referenceNode in referenceNodes)
        {
            var typeCodeAsString = XmlUtils.NodeAsString(referenceNode, "ram:TypeCode", nsmgr);
            var codeAsString = XmlUtils.NodeAsString(referenceNode, "ram:ReferenceTypeCode", nsmgr);

            // the type code is optional, an unknown or missing one stays null
            item.AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(referenceNode, "ram:ID", nsmgr),
                TypeCode = typeCodeAsString.StringToNullableEnum<AdditionalReferencedDocumentTypeCode>(),
                ReferenceTypeCode = codeAsString.StringToNullableEnum<ReferenceTypeCodes>(),
                IssueDateTime = XmlUtils.NodeAsDateTime(referenceNode, "ram:IssueDateTime", nsmgr)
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
            ID = new GlobalID(null, XmlUtils.NodeAsString(node, "ram:ID", nsmgr)),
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
            retval.ContactName = null;
        }

        return retval;
    } // !_nodeAsParty()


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
}
