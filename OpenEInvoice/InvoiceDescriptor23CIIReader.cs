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
using System.Xml;


namespace OpenEInvoice;

internal class InvoiceDescriptor23CIIReader : IInvoiceDescriptorReader
{
    internal InvoiceDescriptor23CIIReader()
    {
        _Namespaces = new Dictionary<string, string>
        {
            { "rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" },
            { "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100" },
            { "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100" },
            { "qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100" },
            { "a",   "urn:un:unece:uncefact:data:standard:QualifiedDataType:100" },
            { "xs",  "http://www.w3.org/2001/XMLSchema" }
        };
    } // !InvoiceDescriptor23CIIReader()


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
            IsTest = XmlUtils.NodeAsBool(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocumentContext/ram:TestIndicator/udt:Indicator", nsmgr, false),
            BusinessProcess = XmlUtils.NodeAsString(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocumentContext/ram:BusinessProcessSpecifiedDocumentContextParameter/ram:ID", nsmgr),
            Profile = Profile.FromString(XmlUtils.NodeAsString(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocumentContext/ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)),
            Name = XmlUtils.NodeAsString(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:Name", nsmgr),
            Type = XmlUtils.NodeAsString(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:TypeCode", nsmgr).StringToEnum<InvoiceType>(),
            InvoiceNo = XmlUtils.NodeAsString(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:ID", nsmgr),
            InvoiceDate = DataTypeReader.ReadFormattedIssueDateTime(doc.DocumentElement, "/rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:IssueDateTime", nsmgr)
        };

        // list namespaces in nsmgr


        foreach (XmlNode node in doc.SelectNodes("/rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:IncludedNote", nsmgr))
        {
            var content = XmlUtils.NodeAsString(node, ".//ram:Content", nsmgr);
            var parsedSubjectCode = XmlUtils.NodeAsString(node, ".//ram:SubjectCode", nsmgr);
            var subjectCode = parsedSubjectCode.StringToNullableEnum<SubjectCodes>();
            var parsedContentCode = XmlUtils.NodeAsString(node, ".//ram:ContentCode", nsmgr);
            var contentCode = parsedContentCode.StringToNullableEnum<ContentCodes>();
            retval.AddNote(content, subjectCode, contentCode);
        }

        retval.ReferenceOrderNo = XmlUtils.NodeAsString(doc, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerReference", nsmgr);

        retval.Seller = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerTradeParty", nsmgr);

        if (doc.SelectSingleNode("//ram:SellerTradeParty/ram:URIUniversalCommunication", nsmgr) != null)
        {
            var id = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:SellerTradeParty/ram:URIUniversalCommunication/ram:URIID/@schemeID", nsmgr);

            var eas = schemeID.StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();

            if (eas.HasValue)
            {
                retval.SetSellerElectronicAddress(id, eas.Value);
            }
        }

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

        if (doc.SelectSingleNode("//ram:BuyerTradeParty/ram:URIUniversalCommunication", nsmgr) != null)
        {
            var id = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:BuyerTradeParty/ram:URIUniversalCommunication/ram:URIID/@schemeID", nsmgr);

            var eas = schemeID.StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();

            if (eas.HasValue)
            {
                retval.SetBuyerElectronicAddress(id, eas.Value);
            }
        }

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

        // Not supported: SalesAgentTradeParty (BG-X-49) and BuyerTaxRepresentativeTradeParty (BG-X-54), Extended

        // SellerTaxRepresentativeTradeParty STEUERBEVOLLMÄCHTIGTER DES VERKÄUFERS, BG-11
        retval.SellerTaxRepresentative = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerTaxRepresentativeTradeParty", nsmgr);

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeAgreement/ram:SellerTaxRepresentativeTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddSellerTaxRepresentativeTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }

        // Not supported: ProductEndUserTradeParty (BG-X-18), Extended

        var deliveryCodeStr = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:ApplicableTradeDeliveryTerms/ram:DeliveryTypeCode", nsmgr);
        if (!string.IsNullOrWhiteSpace(deliveryCodeStr))
        {
            var tradeCode = deliveryCodeStr.StringToNullableEnum<TradeDeliveryTermCodes>();
            if (tradeCode != null)
            {
                retval.ApplicableTradeDeliveryTermsCode = tradeCode;
            }
        }

        //Get all referenced and embedded documents, BG-24
        var referencedDocNodes = doc.SelectNodes(".//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        foreach (XmlNode referenceNode in referencedDocNodes)
        {
            retval.AdditionalReferencedDocuments.Add(_readAdditionalReferencedDocument(referenceNode, nsmgr));
        }

        //Read TransportModeCodes --> BT-X-152
        if (XmlUtils.NodeExists(doc, "//ram:ApplicableHeaderTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr))
        {
            retval.TransportMode = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:RelatedSupplyChainConsignment/ram:SpecifiedLogisticsTransportMovement/ram:ModeCode", nsmgr).StringToNullableEnum<TransportModeCodes>();
        }

        retval.ShipTo = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty", nsmgr);
        retval.ShipToContact = _nodeAsContact(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:DefinedTradeContact", nsmgr);
        var shipToElectronicAddressScheme = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:URIUniversalCommunication/ram:URIID/@schemeID", nsmgr)
            .StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();
        if (shipToElectronicAddressScheme.HasValue)
        {
            retval.ShipToElectronicAddress = new ElectronicAddress
            {
                Address = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr),
                ElectronicAddressSchemeID = shipToElectronicAddressScheme.Value
            };
        }
        retval.UltimateShipTo = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:UltimateShipToTradeParty", nsmgr);
        retval.UltimateShipToContact = _nodeAsContact(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:UltimateShipToTradeParty/ram:DefinedTradeContact", nsmgr);
        retval.ShipFrom = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipFromTradeParty", nsmgr);
        retval.ActualDeliveryDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);

        // BT-X-66-00
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:SpecifiedTaxRegistration", nsmgr))
        {
            var id = XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr);
            var schemeID = XmlUtils.NodeAsString(node, ".//ram:ID/@schemeID", nsmgr);

            retval.AddShipToTaxRegistration(id, schemeID.StringToEnum<TaxRegistrationSchemeID>());
        }


        var despatchAdviceNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DespatchAdviceReferencedDocument/ram:IssuerAssignedID", nsmgr);
        var despatchAdviceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DespatchAdviceReferencedDocument/ram:FormattedIssueDateTime/udt:DateTimeString", nsmgr);

        if (!despatchAdviceDate.HasValue)
        {
            despatchAdviceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DespatchAdviceReferencedDocument/ram:FormattedIssueDateTime", nsmgr);
        }

        if (despatchAdviceDate.HasValue || !string.IsNullOrWhiteSpace(despatchAdviceNo))
        {
            retval.DespatchAdviceReferencedDocument = new DespatchAdviceReferencedDocument()
            {
                ID = despatchAdviceNo,
                IssueDateTime = despatchAdviceDate
            };
        }

        var receivingAdviceReferencedDocumentNode = doc.DocumentElement.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ReceivingAdviceReferencedDocument", nsmgr);
        if (receivingAdviceReferencedDocumentNode != null)
        {
            retval.ReceivingAdviceReferencedDocument = new ReceivingAdviceReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(receivingAdviceReferencedDocumentNode, "ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(receivingAdviceReferencedDocumentNode, "ram:FormattedIssueDateTime", nsmgr)
            };
        }

        var deliveryNoteID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr);
        var deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:FormattedIssueDateTime/udt:DateTimeString", nsmgr);

        if (!deliveryNoteDate.HasValue)
        {
            deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:FormattedIssueDateTime", nsmgr);
        }

        if (deliveryNoteDate.HasValue || !string.IsNullOrWhiteSpace(deliveryNoteID))
        {
            retval.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = deliveryNoteID,
                IssueDateTime = deliveryNoteDate,
                LineID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:LineID", nsmgr, null) // BT-X-93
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

        XmlNode currencyExchangeNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:TaxApplicableTradeCurrencyExchange", nsmgr); // BG-X-80
        if (currencyExchangeNode != null)
        {
            var sourceCurrency = XmlUtils.NodeAsString(currencyExchangeNode, "ram:SourceCurrencyCode", nsmgr).StringToEnum<CurrencyCodes>();
            var targetCurrency = XmlUtils.NodeAsString(currencyExchangeNode, "ram:TargetCurrencyCode", nsmgr).StringToEnum<CurrencyCodes>();
            var conversionRate = XmlUtils.NodeAsDecimal(currencyExchangeNode, "ram:ConversionRate", nsmgr, 0m) ?? 0m;
            var conversionRateDateTime = XmlUtils.NodeAsDateTime(currencyExchangeNode, "ram:ConversionRateDateTime/udt:DateTimeString", nsmgr);
            retval.TaxApplicableTradeCurrencyExchange = conversionRateDateTime.HasValue
                ? new TradeCurrencyExchange(sourceCurrency, targetCurrency, conversionRate, conversionRateDateTime.Value)
                : new TradeCurrencyExchange(sourceCurrency, targetCurrency, conversionRate);
        }

        // Note: the model holds a single PaymentMeans; type code and information are read from the first SpecifiedTradeSettlementPaymentMeans.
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

        var creditorFinancialAccountNodes = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeePartyCreditorFinancialAccount", nsmgr);
        var creditorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeeSpecifiedCreditorFinancialInstitution", nsmgr);

        var numberOfAccounts = Math.Max(creditorFinancialAccountNodes.Count, creditorFinancialInstitutions.Count);

        for (var i = 0; i < numberOfAccounts; i++)
        {
            retval.AddCreditorFinancialAccount(
                iban: i < creditorFinancialAccountNodes.Count ? XmlUtils.NodeAsString(creditorFinancialAccountNodes[i], ".//ram:IBANID", nsmgr) : string.Empty,
                bic: i < creditorFinancialInstitutions.Count ? XmlUtils.NodeAsString(creditorFinancialInstitutions[i], ".//ram:BICID", nsmgr) : string.Empty,
                id: i < creditorFinancialAccountNodes.Count ? XmlUtils.NodeAsString(creditorFinancialAccountNodes[i], ".//ram:ProprietaryID", nsmgr) : string.Empty,
                bankleitzahl: i < creditorFinancialInstitutions.Count ? XmlUtils.NodeAsString(creditorFinancialInstitutions[i], ".//ram:GermanBankleitzahlID", nsmgr) : string.Empty,
                bankName: i < creditorFinancialInstitutions.Count ? XmlUtils.NodeAsString(creditorFinancialInstitutions[i], ".//ram:Name", nsmgr) : string.Empty,
                name: i < creditorFinancialAccountNodes.Count ? XmlUtils.NodeAsString(creditorFinancialAccountNodes[i], ".//ram:AccountName", nsmgr) : string.Empty);
        } // !for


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
                BankName = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, ".//ram:Name", nsmgr),
                Name = XmlUtils.NodeAsString(payerPartyDebtorFinancialAccountNode, "./ram:AccountName", nsmgr), // BT-216
                BIC = XmlUtils.NodeAsString(specifiedTradeSettlementPaymentMeansNode, "./ram:PayerSpecifiedDebtorFinancialInstitution/ram:BICID", nsmgr) // BT-215
            };

            retval._AddDebitorFinancialAccount(account);
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax", nsmgr))
        {
            var tax = retval._AddApplicableTradeTax(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculatedAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, ".//ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:AllowanceChargeBasisAmount", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:ExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
                    XmlUtils.NodeAsString(node, ".//ram:ExemptionReason", nsmgr),
                    XmlUtils.NodeAsDecimal(node, ".//ram:LineTotalBasisAmount", nsmgr));
            tax.SetTaxPointDate(XmlUtils.NodeAsDateTime(node, ".//ram:TaxPointDate/udt:DateString", nsmgr),
                XmlUtils.NodeAsString(node, ".//ram:DueDateTypeCode", nsmgr).StringToNullableEnum<DateTypeCodes>());
            tax.BasisAmountIncludingVAT = XmlUtils.NodeAsDecimal(node, "./ram:GrandTotalAmount", nsmgr); // BT-X-629
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeAllowanceCharge", nsmgr))
        {
            AbstractTradeAllowanceCharge allowanceCharge;
            var chargeIndicator = XmlUtils.NodeAsBool(node, ".//ram:ChargeIndicator", nsmgr);
            if (chargeIndicator) // charge
            {
                allowanceCharge = retval._AddTradeCharge(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode[not(@listID='5153')]", nsmgr).StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                allowanceCharge = retval._AddTradeAllowance(XmlUtils.NodeAsDecimal(node, ".//ram:BasisAmount", nsmgr),
                    retval.Currency,
                    XmlUtils.NodeAsDecimal(node, ".//ram:ActualAmount", nsmgr, 0).Value,
                    XmlUtils.NodeAsDecimal(node, ".//ram:CalculationPercent", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:Reason", nsmgr),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                    XmlUtils.NodeAsString(node, ".//ram:CategoryTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                    XmlUtils.NodeAsDecimal(node, ".//ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
                    XmlUtils.NodeAsString(node, "./ram:ReasonCode", nsmgr).StringToNullableEnum<AllowanceReasonCodes>());
            }

            // BT-173..BT-176 (Factur-X 1.09+ / ZUGFeRD 2.5+), BT-X-627, BT-X-628 (Factur-X 1.10 / ZUGFeRD 2.6)
            _readChargeTaxExtensions(allowanceCharge, node.SelectSingleNode("./ram:CategoryTradeTax", nsmgr), nsmgr);
            _readNonVATTaxCode(allowanceCharge, node, nsmgr); // BT-177-1
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedLogisticsServiceCharge", nsmgr))
        {
            var serviceCharge = retval._AddLogisticsServiceCharge(XmlUtils.NodeAsDecimal(node, ".//ram:AppliedAmount", nsmgr, 0).Value,
                XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
                XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
                XmlUtils.NodeAsDecimal(node, ".//ram:AppliedTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value);

            // BT-X-591, BT-X-592 (Factur-X 1.09+ / ZUGFeRD 2.5+), BT-X-630 (Factur-X 1.10 / ZUGFeRD 2.6)
            _readChargeTaxExtensions(serviceCharge, node.SelectSingleNode("./ram:AppliedTradeTax", nsmgr), nsmgr);
        }

        foreach (XmlNode invoiceReferencedDocumentNodes in doc.DocumentElement.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:InvoiceReferencedDocument", nsmgr))
        {
            retval.AddInvoiceReferencedDocument(
                XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./ram:IssuerAssignedID", nsmgr),
                XmlUtils.NodeAsDateTime(invoiceReferencedDocumentNodes, "./ram:FormattedIssueDateTime", nsmgr),
                XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./ram:TypeCode", nsmgr).StringToNullableEnum<InvoiceType>()
            );
        }

        var paymentTermNodes = doc.SelectNodes("//ram:SpecifiedTradePaymentTerms", nsmgr);
        if (!_tryReadXRechnungPaymentTerms(retval, paymentTermNodes, nsmgr))
        {
            foreach (XmlNode node in paymentTermNodes)
            {
                var discountPercent = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:CalculationPercent", nsmgr, null);
                int? discountDueDays = null;
                if (QuantityCodes.DAY == XmlUtils.NodeAsString(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisPeriodMeasure/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>())
                {
                    discountDueDays = XmlUtils.NodeAsInt(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisPeriodMeasure", nsmgr);
                }

                var discountMaturityDate = XmlUtils.NodeAsDateTime(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisDateTime/udt:DateTimeString", nsmgr); //BT-X-282-0
                var discountBaseAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:BasisAmount", nsmgr, null);
                var discountActualAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentDiscountTerms/ram:ActualDiscountAmount", nsmgr, null);
                var penaltyPercent = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:CalculationPercent", nsmgr, null);
                int? penaltyDueDays = null;
                if (QuantityCodes.DAY == XmlUtils.NodeAsString(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisPeriodMeasure/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>())
                    penaltyDueDays = XmlUtils.NodeAsInt(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisPeriodMeasure", nsmgr);
                var penaltyMaturityDate = XmlUtils.NodeAsDateTime(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisDateTime/udt:DateTimeString", nsmgr); // BT-X-276-0
                var penaltyBaseAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:BasisAmount", nsmgr, null);
                var penaltyActualAmount = XmlUtils.NodeAsDecimal(node, ".//ram:ApplicableTradePaymentPenaltyTerms/ram:ActualPenaltyAmount", nsmgr, null);
                var paymentTermsType = discountPercent.HasValue ? PaymentTermsType.Skonto :
                    penaltyPercent.HasValue ? PaymentTermsType.Verzug :
                    (PaymentTermsType?)null;

                var description = XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr).TrimEnd(' '); // remove trailing spaces before </ram:Description> tag
                retval.AddTradePaymentTerms(description,
                    XmlUtils.NodeAsDateTime(node, ".//ram:DueDateDateTime/udt:DateTimeString", nsmgr),
                    paymentTermsType,
                    discountDueDays ?? penaltyDueDays,
                    discountPercent ?? penaltyPercent,
                    discountBaseAmount ?? penaltyBaseAmount,
                    discountActualAmount ?? penaltyActualAmount,
                    discountMaturityDate ?? penaltyMaturityDate);
            }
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

        // BG-34 (Factur-X 1.09+ / ZUGFeRD 2.5+)
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedFinancialAdjustment", nsmgr))
        {
            retval.AddFinancialAdjustment(XmlUtils.NodeAsString(node, "./ram:Reason", nsmgr),
                XmlUtils.NodeAsDecimal(node, "./ram:ActualAmount", nsmgr, 0).Value);
        }

        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr))
        {
            retval.AddReceivableSpecifiedTradeAccountingAccount(
                AccountID: XmlUtils.NodeAsString(node, ".//ram:ID", nsmgr),
                AccountTypeCode: XmlUtils.NodeAsString(node, "./ram:TypeCode", nsmgr).StringToNullableEnum<AccountingAccountTypeCodes>()
            );
        }

        // BG-X-45 ist eine eigenständige Aufschlüsselung und nicht mit BT-113 gleichzusetzen.
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedAdvancePayment", nsmgr))
        {
            var paidAmount = XmlUtils.NodeAsDecimal(node, "./ram:PaidAmount", nsmgr);
            if (!paidAmount.HasValue)
            {
                throw new MissingDataException("Advance payment paid amount is required (BG-X-45).");
            }

            var advancePayment = retval.AddAdvancePayment(
                paidAmount.Value,
                DataTypeReader.ReadFormattedIssueDateTime(node, "./ram:FormattedReceivedDateTime", nsmgr));

            var includedTradeTaxNodes = node.SelectNodes("./ram:IncludedTradeTax", nsmgr);
            if (includedTradeTaxNodes.Count == 0)
            {
                throw new MissingDataException("At least one included trade tax is required for an advance payment (BG-X-45).");
            }

            foreach (XmlNode includedTradeTaxNode in includedTradeTaxNodes)
            {
                var typeCode = XmlUtils.NodeAsString(includedTradeTaxNode, "./ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>();
                var categoryCode = XmlUtils.NodeAsString(includedTradeTaxNode, "./ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>();
                var taxAmount = XmlUtils.NodeAsDecimal(includedTradeTaxNode, "./ram:CalculatedAmount", nsmgr);
                if (!taxAmount.HasValue || !typeCode.HasValue || !categoryCode.HasValue)
                {
                    throw new MissingDataException("Advance payment tax amount, type and category are required (BG-X-45).");
                }

                var includedTradeTax = new Tax
                {
                    TaxAmount = taxAmount.Value,
                    TypeCode = typeCode,
                    CategoryCode = categoryCode
                };
                var percent = XmlUtils.NodeAsDecimal(includedTradeTaxNode, "./ram:RateApplicablePercent", nsmgr);
                if (percent.HasValue)
                {
                    includedTradeTax.Percent = percent.Value;
                }
                advancePayment.AddIncludedTradeTax(includedTradeTax);
            }

            var referencedDocumentNode = node.SelectSingleNode("./ram:InvoiceSpecifiedReferencedDocument", nsmgr);
            if (referencedDocumentNode != null)
            {
                var referencedDocumentId = XmlUtils.NodeAsString(referencedDocumentNode, "./ram:IssuerAssignedID", nsmgr);
                if (string.IsNullOrWhiteSpace(referencedDocumentId))
                {
                    throw new MissingDataException("Advance payment invoice reference ID is required when a reference is specified (BG-X-45).");
                }
                advancePayment.SetInvoiceReferencedDocument(
                    referencedDocumentId,
                    DataTypeReader.ReadFormattedIssueDateTime(referencedDocumentNode, "./ram:FormattedIssueDateTime", nsmgr),
                    XmlUtils.NodeAsString(referencedDocumentNode, "./ram:TypeCode", nsmgr).StringToNullableEnum<InvoiceType>());
            }
        }

        retval.OrderDate = DataTypeReader.ReadFormattedIssueDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerOrderReferencedDocument/ram:FormattedIssueDateTime", nsmgr);
        retval.OrderNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:BuyerOrderReferencedDocument/ram:IssuerAssignedID", nsmgr);

        // Read SellerOrderReferencedDocument
        if (doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:SellerOrderReferencedDocument", nsmgr) != null)
        {
            retval.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerOrderReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SellerOrderReferencedDocument/ram:FormattedIssueDateTime", nsmgr)
            };
        }

        // Read ContractReferencedDocument
        if (doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:ContractReferencedDocument", nsmgr) != null)
        {
            retval.ContractReferencedDocument = new ContractReferencedDocument
            {
                ID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:ContractReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:ContractReferencedDocument/ram:FormattedIssueDateTime", nsmgr)
            };
        }

        if (doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:SpecifiedProcuringProject", nsmgr) != null)
        {
            retval.SpecifiedProcuringProject = new SpecifiedProcuringProject
            {
                ID = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SpecifiedProcuringProject/ram:ID", nsmgr),
                Name = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SpecifiedProcuringProject/ram:Name", nsmgr)
            };
        }

        // BG-X-23, orders of the final customer (Extended)
        foreach (XmlNode node in doc.SelectNodes("//ram:ApplicableHeaderTradeAgreement/ram:UltimateCustomerOrderReferencedDocument", nsmgr))
        {
            retval.AddUltimateCustomerOrderReferencedDocument(
                XmlUtils.NodeAsString(node, "./ram:IssuerAssignedID", nsmgr),
                DataTypeReader.ReadFormattedIssueDateTime(node, "./ram:FormattedIssueDateTime", nsmgr));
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
            "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", // Factur-X 1.03 EXTENDED
            "urn:cen.eu:en16931:2017",  // Profil EN 16931 (COMFORT)
            "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", // BASIC
            "urn:factur-x.eu:1p0:basicwl", // BASIC WL
            "urn:factur-x.eu:1p0:minimum", // MINIMUM
            "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2", // XRechnung 1.2
            "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.0", // XRechnung 2.0
            "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.1", // XRechnung 2.1
            "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.2", // XRechnung 2.2
            "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3", // XRechnung 2.3
            "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", // XRechnung 3.0
            "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0", // XRechnung 3.0
            ProfileExtensions.NLCIUSSpecificationIdentifier, // NLCIUS
            ProfileExtensions.CIUSROSpecificationIdentifier, // CIUS-RO
            ProfileExtensions.CIUSPTSpecificationIdentifier, // CIUS-PT
            "urn.cpro.gouv.fr:1p0:ereporting" //Factur-X E-reporting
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
        var parentLineId = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:ParentLineID", nsmgr, null);
        var lineStatusCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:LineStatusCode", nsmgr, null).StringToNullableEnum<LineStatusCodes>();
        var lineStatusReasonCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:AssociatedDocumentLineDocument/ram:LineStatusReasonCode", nsmgr, null).StringToNullableEnum<LineStatusReasonCodes>();

        var item = new TradeLineItem(lineId)
        {
            GlobalID = new GlobalID(XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:GlobalID", nsmgr)),
            SellerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:SellerAssignedID", nsmgr),
            BuyerAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:BuyerAssignedID", nsmgr),
            IndustryAssignedID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:IndustryAssignedID", nsmgr),
            ModelID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:ModelID", nsmgr),
            Name = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Name", nsmgr),
            Description = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:Description", nsmgr),
            BatchID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:BatchID", nsmgr),
            BrandName = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:BrandName", nsmgr),
            ModelName = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedTradeProduct/ram:ModelName", nsmgr),
            BilledQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:BilledQuantity", nsmgr, 0).Value,
            ShipTo = _nodeAsParty(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:ShipToTradeParty", nsmgr),
            UltimateShipTo = _nodeAsParty(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:UltimateShipToTradeParty", nsmgr),
            ChargeFreeQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:ChargeFreeQuantity", nsmgr),
            PackageQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:PackageQuantity", nsmgr),
            LineTotalAmount = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:LineTotalAmount", nsmgr),
            TaxCategoryCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:CategoryCode", nsmgr).StringToNullableEnum<TaxCategoryCodes>(),
            TaxType = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:TypeCode", nsmgr).StringToNullableEnum<TaxTypes>(),
            TaxPercent = XmlUtils.NodeAsDecimal(tradeLineItem, ".//ram:ApplicableTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value,
            TaxExemptionReasonCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:ExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>(),
            TaxExemptionReason = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ApplicableTradeTax/ram:ExemptionReason", nsmgr),
            NetUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice[not(ram:TypeCode)]/ram:ChargeAmount", nsmgr) ?? 0m,
            NetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice[not(ram:TypeCode)]/ram:BasisQuantity", nsmgr),
            GrossUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice[not(ram:TypeCode)]/ram:ChargeAmount", nsmgr),
            GrossQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice[not(ram:TypeCode)]/ram:BasisQuantity", nsmgr),
            UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            ChargeFreeUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:ChargeFreeQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            PackageUnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:PackageQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>(),
            BillingPeriodStart = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:StartDateTime/udt:DateTimeString", nsmgr),
            BillingPeriodEnd = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:BillingSpecifiedPeriod/ram:EndDateTime/udt:DateTimeString", nsmgr)
        };


        // Factur-X 1.10 / ZUGFeRD 2.6: prices including VAT, informative prices and effective net price
        item.GrossUnitPriceIncludingVAT = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice[not(ram:TypeCode)]/ram:IncludedTradeTax/ram:GrandTotalAmount", nsmgr); // BT-X-621
        item.NetUnitPriceIncludingVAT = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice[not(ram:TypeCode)]/ram:IncludedTradeTax/ram:GrandTotalAmount", nsmgr); // BT-X-619
        item.AdditionalGrossPrices.AddRange(_readAdditionalItemPrices(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice[ram:TypeCode]", nsmgr)); // BT-X-617
        item.AdditionalNetPrices.AddRange(_readAdditionalItemPrices(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice[ram:TypeCode]", nsmgr)); // BT-X-618
        item.EffectiveNetUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:EffectiveNetProductTradePrice/ram:ChargeAmount", nsmgr); // BT-X-623
        item.EffectiveNetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:EffectiveNetProductTradePrice/ram:BasisQuantity", nsmgr); // BT-X-624

        // BG-X-93, manufacturer (Factur-X 1.09+ / ZUGFeRD 2.5+)
        var manufacturer = _readLineParty(tradeLineItem, "./ram:SpecifiedTradeProduct/ram:ManufacturerTradeParty", nsmgr);
        item.Manufacturer = manufacturer.Party;
        item.ManufacturerContact = manufacturer.Contact;
        item.ManufacturerElectronicAddress = manufacturer.ElectronicAddress;
        item.ManufacturerTaxRegistrations.AddRange(manufacturer.TaxRegistrations);

        // BG-X-90, seller on line level
        var itemSeller = _readLineParty(tradeLineItem, "./ram:SpecifiedLineTradeAgreement/ram:ItemSellerTradeParty", nsmgr);
        item.ItemSeller = itemSeller.Party;
        item.ItemSellerContact = itemSeller.Contact;
        item.ItemSellerElectronicAddress = itemSeller.ElectronicAddress;
        item.ItemSellerTaxRegistrations.AddRange(itemSeller.TaxRegistrations);

        if (!string.IsNullOrWhiteSpace(parentLineId))
        {
            item.SetParentLineId(parentLineId);
        }

        item.AssociatedDocument.SetLineStatus(lineStatusCode, lineStatusReasonCode);

        if (tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:ApplicableProductCharacteristic", nsmgr) != null)
        {
            foreach (XmlNode applicableProductCharacteristic in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:ApplicableProductCharacteristic", nsmgr))
            {
                item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
                {
                    TypeCode = XmlUtils.NodeAsString(applicableProductCharacteristic, "./ram:TypeCode", nsmgr, null), // BT-X-11
                    TypeCodeListID = XmlUtils.NodeAsString(applicableProductCharacteristic, "./ram:TypeCode/@listID", nsmgr, null), // BT-X-11-1
                    Description = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//ram:Description", nsmgr),
                    Value = XmlUtils.NodeAsString(applicableProductCharacteristic, ".//ram:Value", nsmgr),
                    ValueMeasure = XmlUtils.NodeAsDecimal(applicableProductCharacteristic, "./ram:ValueMeasure", nsmgr), // BT-X-12
                    ValueMeasureUnitCode = XmlUtils.NodeAsString(applicableProductCharacteristic, "./ram:ValueMeasure/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>() // BT-X-12-0
                });
            }
        }

        foreach (XmlNode includedItem in tradeLineItem.SelectNodes(".//ram:SpecifiedTradeProduct/ram:IncludedReferencedProduct", nsmgr))
        {
            var unitCode = XmlUtils.NodeAsString(includedItem, ".//ram:UnitQuantity/@unitCode", nsmgr, null);

            item.IncludedReferencedProducts.Add(new IncludedReferencedProduct()
            {
                GlobalID = new GlobalID(XmlUtils.NodeAsString(includedItem, ".//ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                    XmlUtils.NodeAsString(includedItem, ".//ram:GlobalID", nsmgr)),
                SellerAssignedID = XmlUtils.NodeAsString(includedItem, ".//ram:SellerAssignedID", nsmgr),
                BuyerAssignedID = XmlUtils.NodeAsString(includedItem, ".//ram:BuyerAssignedID", nsmgr),
                IndustryAssignedID = XmlUtils.NodeAsString(includedItem, ".//ram:IndustryAssignedID", nsmgr),
                Name = XmlUtils.NodeAsString(includedItem, ".//ram:Name", nsmgr),
                Description = XmlUtils.NodeAsString(includedItem, ".//ram:Description", nsmgr),
                UnitQuantity = XmlUtils.NodeAsDecimal(includedItem, ".//ram:UnitQuantity", nsmgr, null),
                UnitCode = unitCode.StringToNullableEnum<QuantityCodes>()
            });
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument", nsmgr) != null)
        {
            item.BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument/ram:FormattedIssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument/ram:LineID", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:SellerOrderReferencedDocument", nsmgr) != null)
        {
            item.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:SellerOrderReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:SellerOrderReferencedDocument/ram:FormattedIssueDateTime", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument", nsmgr) != null)
        {
            item.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:FormattedIssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:LineID", nsmgr)
            };
        }

        // BG-X-5, orders of the final customer (Extended)
        foreach (XmlNode ultimateCustomerOrderNode in tradeLineItem.SelectNodes("./ram:SpecifiedLineTradeAgreement/ram:UltimateCustomerOrderReferencedDocument", nsmgr))
        {
            item.AddUltimateCustomerOrderReferencedDocument(
                XmlUtils.NodeAsString(ultimateCustomerOrderNode, "./ram:IssuerAssignedID", nsmgr),
                DataTypeReader.ReadFormattedIssueDateTime(ultimateCustomerOrderNode, "./ram:FormattedIssueDateTime", nsmgr),
                XmlUtils.NodeAsString(ultimateCustomerOrderNode, "./ram:LineID", nsmgr, null));
        }

        // read SpecifiedLineTradeSettlement
        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeSettlement", nsmgr) != null)
        {
            // ApplicableTradeTax and BillingSpecifiedPeriod are read together with the other line item values above

            foreach (XmlNode specifiedTradeAllowanceChargeNode in tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeSettlement/ram:SpecifiedTradeAllowanceCharge", nsmgr))
            {
                var chargeIndicator = XmlUtils.NodeAsBool(specifiedTradeAllowanceChargeNode, "./ram:ChargeIndicator/udt:Indicator", nsmgr);
                var basisAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./ram:BasisAmount", nsmgr, null);
                var currency = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./ram:BasisAmount/@currencyID", nsmgr);
                if (string.IsNullOrEmpty(currency))
                {
                    currency = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./ram:ActualAmount/@currencyID", nsmgr);
                }
                var actualAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./ram:ActualAmount", nsmgr, 0).Value;
                var reason = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./ram:Reason", nsmgr);
                var chargePercentage = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./ram:CalculationPercent", nsmgr, null);
                var reasonCode = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./ram:ReasonCode[not(@listID='5153')]", nsmgr);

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

                // BT-X-625, BT-X-626 (Factur-X 1.10 / ZUGFeRD 2.6)
                item.SpecifiedTradeAllowanceCharges[item.SpecifiedTradeAllowanceCharges.Count - 1].AmountIncludingVAT = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./ram:CategoryTradeTax/ram:GrandTotalAmount", nsmgr);
                _readNonVATTaxCode(item.SpecifiedTradeAllowanceCharges[item.SpecifiedTradeAllowanceCharges.Count - 1], specifiedTradeAllowanceChargeNode, nsmgr); // BT-193-1
            }

            var specifiedTradeSettlementLineMonetarySummationNode = tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeSettlement/ram:SpecifiedTradeSettlementLineMonetarySummation", nsmgr);
            if (specifiedTradeSettlementLineMonetarySummationNode != null)
            {
                // Der Reader erhält vorhandene Daten unabhängig von der späteren Profilvalidierung.
                item.TotalAllowanceChargeAmount = XmlUtils.NodeAsDecimal(specifiedTradeSettlementLineMonetarySummationNode, "./ram:TotalAllowanceChargeAmount", nsmgr);
            }

            // BG-X-48, preceding invoices on line level (Extended)
            foreach (XmlNode invoiceReferencedDocumentNode in tradeLineItem.SelectNodes("./ram:SpecifiedLineTradeSettlement/ram:InvoiceReferencedDocument", nsmgr))
            {
                item.AddInvoiceReferencedDocument(
                    XmlUtils.NodeAsString(invoiceReferencedDocumentNode, "./ram:IssuerAssignedID", nsmgr),
                    DataTypeReader.ReadFormattedIssueDateTime(invoiceReferencedDocumentNode, "./ram:FormattedIssueDateTime", nsmgr),
                    XmlUtils.NodeAsString(invoiceReferencedDocumentNode, "./ram:TypeCode", nsmgr).StringToNullableEnum<InvoiceType>(),
                    XmlUtils.NodeAsString(invoiceReferencedDocumentNode, "./ram:LineID", nsmgr, null));
            }
        }

        // BG-X-3 (Extended)
        foreach (XmlNode additionalReferencedDocumentNode in tradeLineItem.SelectNodes("./ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument", nsmgr))
        {
            item.AdditionalReferencedDocuments.Add(_readAdditionalReferencedDocument(additionalReferencedDocumentNode, nsmgr));
        }

        // BT-128
        foreach (XmlNode additionalReferencedDocumentNode in tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeSettlement/ram:AdditionalReferencedDocument", nsmgr))
        {
            item.AdditionalReferencedDocuments.Add(_readAdditionalReferencedDocument(additionalReferencedDocumentNode, nsmgr));
        }

        foreach (XmlNode receivableSpecifiedTradeAccountingAccountNode in tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeSettlement/ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr))
        {
            item.ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount()
            {
                TradeAccountID = XmlUtils.NodeAsString(receivableSpecifiedTradeAccountingAccountNode, "./ram:ID", nsmgr),
                TradeAccountTypeCode = XmlUtils.NodeAsString(receivableSpecifiedTradeAccountingAccountNode, ".//ram:TypeCode", nsmgr).StringToNullableEnum<AccountingAccountTypeCodes>()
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

        var appliedTradeAllowanceChargeNodes = tradeLineItem.SelectNodes("./ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice[not(ram:TypeCode)]/ram:AppliedTradeAllowanceCharge", nsmgr);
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
            var chargePercentage = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:CalculationPercent", nsmgr, null);
            var reasonCode = XmlUtils.NodeAsString(appliedTradeAllowanceChargeNode, "./ram:ReasonCode[not(@listID='5153')]", nsmgr); // BT-X-313, BT-X-314

            if (chargeIndicator) // charge
            {
                item.AddTradeCharge(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    chargePercentage,
                    reason,
                    reasonCode.StringToNullableEnum<ChargeReasonCodes>());
            }
            else // allowance
            {
                item.AddTradeAllowance(currency.StringToNullableEnum<CurrencyCodes>() ?? documentCurrency,
                    basisAmount,
                    actualAmount,
                    chargePercentage,
                    reason,
                    reasonCode.StringToNullableEnum<AllowanceReasonCodes>());
            }

            // BT-X-620, BT-X-622 (Factur-X 1.10 / ZUGFeRD 2.6)
            item.TradeAllowanceCharges[item.TradeAllowanceCharges.Count - 1].AmountIncludingVAT = XmlUtils.NodeAsDecimal(appliedTradeAllowanceChargeNode, "./ram:CategoryTradeTax/ram:GrandTotalAmount", nsmgr);
            _readNonVATTaxCode(item.TradeAllowanceCharges[item.TradeAllowanceCharges.Count - 1], appliedTradeAllowanceChargeNode, nsmgr); // BT-X-616-1
        }

        if (!item.UnitCode.HasValue)
        {
            // UnitCode alternativ aus BilledQuantity extrahieren
            item.UnitCode = XmlUtils.NodeAsString(tradeLineItem, ".//ram:BilledQuantity/@unitCode", nsmgr).StringToNullableEnum<QuantityCodes>();
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr) != null)
        {
            item.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            {
                ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr),
                IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:FormattedIssueDateTime", nsmgr),
                LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:LineID", nsmgr)
            };
        }

        if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime", nsmgr) != null)
        {
            item.ActualDeliveryDate = DataTypeReader.ReadFormattedIssueDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime", nsmgr);
        }

        foreach (XmlNode designatedProductClassificationNode in tradeLineItem.SelectNodes(".//ram:DesignatedProductClassification", nsmgr))
        {
            var className = XmlUtils.NodeAsString(designatedProductClassificationNode, "./ram:ClassName", nsmgr);
            var classCode = XmlUtils.NodeAsString(designatedProductClassificationNode, "./ram:ClassCode", nsmgr);
            var listID = XmlUtils.NodeAsString(designatedProductClassificationNode, "./ram:ClassCode/@listID", nsmgr).StringToNullableEnum<DesignatedProductClassificationClassCodes>();
            var listVersionID = XmlUtils.NodeAsString(designatedProductClassificationNode, "./ram:ClassCode/@listVersionID", nsmgr);

            item._AddDesignatedProductClassification(listID, listVersionID, classCode, className);
        } // !foreach(designatedProductClassificationNode))

        if (tradeLineItem.SelectSingleNode(".//ram:OriginTradeCountry//ram:ID", nsmgr) != null)
        {
            item.OriginTradeCountry = XmlUtils.NodeAsString(tradeLineItem, ".//ram:OriginTradeCountry//ram:ID", nsmgr).StringToNullableEnum<CountryCodes>();
        }


        return item;
    } // !_parseTradeLineItem()


    /// <summary>
    /// Reads the exemption reason and the amount including VAT of a document level allowance/charge
    /// or of a logistics service charge (BT-173..BT-176, BT-X-591, BT-X-592, BT-X-627, BT-X-628, BT-X-630)
    /// </summary>
    private static void _readChargeTaxExtensions(Charge charge, XmlNode taxNode, XmlNamespaceManager nsmgr)
    {
        if (taxNode == null)
        {
            return;
        }

        charge.Tax.ExemptionReason = XmlUtils.NodeAsString(taxNode, "./ram:ExemptionReason", nsmgr, null);
        charge.Tax.ExemptionReasonCode = XmlUtils.NodeAsString(taxNode, "./ram:ExemptionReasonCode", nsmgr).StringToNullableEnum<TaxExemptionReasonCodes>();
        charge.AmountIncludingVAT = XmlUtils.NodeAsDecimal(taxNode, "./ram:GrandTotalAmount", nsmgr);
    } // !_readChargeTaxExtensions()


    /// <summary>
    /// Reads a party on line level (seller on line level BG-X-90, manufacturer BG-X-93) together with its
    /// contact, electronic address and tax registrations
    /// </summary>
    private static (Party Party, Contact Contact, ElectronicAddress ElectronicAddress, List<TaxRegistration> TaxRegistrations) _readLineParty(XmlNode tradeLineItem, string path, XmlNamespaceManager nsmgr)
    {
        var taxRegistrations = new List<TaxRegistration>();
        var party = _nodeAsParty(tradeLineItem, path, nsmgr);
        if (party == null)
        {
            return (null, null, null, taxRegistrations);
        }

        var contact = _nodeAsContact(tradeLineItem, path + "/ram:DefinedTradeContact", nsmgr);

        ElectronicAddress electronicAddress = null;
        var addressScheme = XmlUtils.NodeAsString(tradeLineItem, path + "/ram:URIUniversalCommunication/ram:URIID/@schemeID", nsmgr)
            .StringToNullableEnum<ElectronicAddressSchemeIdentifiers>();
        if (addressScheme.HasValue)
        {
            electronicAddress = new ElectronicAddress()
            {
                Address = XmlUtils.NodeAsString(tradeLineItem, path + "/ram:URIUniversalCommunication/ram:URIID", nsmgr),
                ElectronicAddressSchemeID = addressScheme.Value
            };
        }

        foreach (XmlNode taxRegistrationNode in tradeLineItem.SelectNodes(path + "/ram:SpecifiedTaxRegistration", nsmgr))
        {
            taxRegistrations.Add(new TaxRegistration()
            {
                No = XmlUtils.NodeAsString(taxRegistrationNode, "./ram:ID", nsmgr),
                SchemeID = XmlUtils.NodeAsString(taxRegistrationNode, "./ram:ID/@schemeID", nsmgr).StringToEnum<TaxRegistrationSchemeID>()
            });
        }

        return (party, contact, electronicAddress, taxRegistrations);
    } // !_readLineParty()


    /// <summary>
    /// Reads a non-VAT tax code of a charge (ReasonCode with listID 5153; BT-177-1, BT-193-1, BT-X-616-1)
    /// </summary>
    private static void _readNonVATTaxCode(AbstractTradeAllowanceCharge allowanceCharge, XmlNode allowanceChargeNode, XmlNamespaceManager nsmgr)
    {
        if (allowanceCharge is TradeCharge charge)
        {
            charge.NonVATTaxCode = XmlUtils.NodeAsString(allowanceChargeNode, "./ram:ReasonCode[@listID='5153']", nsmgr).StringToNullableEnum<TaxTypes>();
        }
    } // !_readNonVATTaxCode()


    /// <summary>
    /// Reads the informative gross or net prices with price type code (BT-X-617, BT-X-618; Factur-X 1.10 / ZUGFeRD 2.6)
    /// </summary>
    private static IEnumerable<ItemPrice> _readAdditionalItemPrices(XmlNode tradeLineItem, string xpath, XmlNamespaceManager nsmgr)
    {
        foreach (XmlNode priceNode in tradeLineItem.SelectNodes(xpath, nsmgr))
        {
            var typeCode = XmlUtils.NodeAsString(priceNode, "./ram:TypeCode", nsmgr).StringToNullableEnum<PriceTypeCodes>();
            if (!typeCode.HasValue)
            {
                continue;
            }

            yield return new ItemPrice()
            {
                TypeCode = typeCode.Value,
                Amount = XmlUtils.NodeAsDecimal(priceNode, "./ram:ChargeAmount", nsmgr) ?? 0m,
                BasisQuantity = XmlUtils.NodeAsDecimal(priceNode, "./ram:BasisQuantity", nsmgr),
                AmountIncludingVAT = XmlUtils.NodeAsDecimal(priceNode, "./ram:IncludedTradeTax/ram:GrandTotalAmount", nsmgr)
            };
        }
    } // !_readAdditionalItemPrices()


    private static LegalOrganization _nodeAsLegalOrganization(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (baseNode == null)
            return null;
        var node = baseNode.SelectSingleNode(xpath, nsmgr);
        if (node == null)
            return null;
        var retval = new LegalOrganization()
        {
            ID = new GlobalID(XmlUtils.NodeAsString(node, "ram:ID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "ram:ID", nsmgr)),
            TradingBusinessName = XmlUtils.NodeAsString(node, "ram:TradingBusinessName", nsmgr)
        };
        return retval;
    }

    private static Contact _nodeAsContact(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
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

        var retval = new Contact()
        {
            Name = XmlUtils.NodeAsString(node, "./ram:PersonName", nsmgr),
            OrgUnit = XmlUtils.NodeAsString(node, "./ram:DepartmentName", nsmgr),
            PhoneNo = XmlUtils.NodeAsString(node, "./ram:TelephoneUniversalCommunication/ram:CompleteNumber", nsmgr),
            FaxNo = XmlUtils.NodeAsString(node, "./ram:FaxUniversalCommunication/ram:CompleteNumber", nsmgr),
            EmailAddress = XmlUtils.NodeAsString(node, "./ram:EmailURIUniversalCommunication/ram:URIID", nsmgr)
        };
        return retval;
    }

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
            ID = new GlobalID(XmlUtils.NodeAsString(node, "./ram:ID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "./ram:ID", nsmgr)),
            GlobalID = new GlobalID(XmlUtils.NodeAsString(node, "./ram:GlobalID/@schemeID", nsmgr).StringToNullableEnum<GlobalIDSchemeIdentifiers>(),
                XmlUtils.NodeAsString(node, "./ram:GlobalID", nsmgr)),
            Name = XmlUtils.NodeAsString(node, "./ram:Name", nsmgr),
            Description = XmlUtils.NodeAsString(node, "./ram:Description", nsmgr), // BT-33 Seller only
            Postcode = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:PostcodeCode", nsmgr),
            City = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:CityName", nsmgr),
            Country = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:CountryID", nsmgr).StringToNullableEnum<CountryCodes>(),
            SpecifiedLegalOrganization = _nodeAsLegalOrganization(node, "./ram:SpecifiedLegalOrganization", nsmgr)

        };

        var lineOne = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:LineOne", nsmgr);
        var lineTwo = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:LineTwo", nsmgr);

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

        retval.AddressLine3 = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:LineThree", nsmgr);
        retval.CountrySubdivisionName = XmlUtils.NodeAsString(node, "./ram:PostalTradeAddress/ram:CountrySubDivisionName", nsmgr);

        return retval;
    } // !_nodeAsParty()


    private static AdditionalReferencedDocument _readAdditionalReferencedDocument(XmlNode node, XmlNamespaceManager nsmgr)
    {
        var strBase64BinaryData = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject", nsmgr);
        return new AdditionalReferencedDocument
        {
            ID = XmlUtils.NodeAsString(node, "ram:IssuerAssignedID", nsmgr),
            TypeCode = XmlUtils.NodeAsString(node, "ram:TypeCode", nsmgr).StringToNullableEnum<AdditionalReferencedDocumentTypeCode>(),
            Name = XmlUtils.NodeAsString(node, "ram:Name", nsmgr),
            IssueDateTime = DataTypeReader.ReadFormattedIssueDateTime(node, "ram:FormattedIssueDateTime", nsmgr),
            // an empty attachment element (e.g. carrying only filename/mimeCode) is kept as an empty array
            AttachmentBinaryObject = !string.IsNullOrWhiteSpace(strBase64BinaryData)
                ? Convert.FromBase64String(strBase64BinaryData)
                : (XmlUtils.NodeExists(node, "ram:AttachmentBinaryObject", nsmgr) ? [] : null),
            Filename = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject/@filename", nsmgr),
            ReferenceTypeCode = XmlUtils.NodeAsString(node, "ram:ReferenceTypeCode", nsmgr).StringToNullableEnum<ReferenceTypeCodes>(),
            URIID = XmlUtils.NodeAsString(node, "ram:URIID", nsmgr, null),
            LineID = XmlUtils.NodeAsString(node, "ram:LineID", nsmgr, null)
        };
    } // !_readAdditionalReferencedDocument()


    /// <summary>
    /// Tries to parse payment terms from #SKONTO# / #VERZUG# format in the description field.
    /// This format is used by XRechnung where structured XML elements (ApplicableTradePaymentDiscountTerms)
    /// are not available.
    ///
    /// Example lines:
    /// #SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=252.94#
    /// #VERZUG#TAGE=30#PROZENT=1.00#
    /// </summary>
    /// <returns>true if #SKONTO# or #VERZUG# format was found and parsed, false otherwise</returns>
    private static bool _tryReadXRechnungPaymentTerms(InvoiceDescriptor invoice, XmlNodeList nodes, XmlNamespaceManager nsmgr)
    {
        // check if any node contains #SKONTO# or #VERZUG# in the description
        var found = false;
        foreach (XmlNode node in nodes)
        {
            var desc = XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr);
            if (desc.Contains("#SKONTO#") || desc.Contains("#VERZUG#"))
            {
                found = true;
                break;
            }
        }

        if (!found)
            return false;

        foreach (XmlNode node in nodes)
        {
            var fullDescription = XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr);
            var allLines = fullDescription.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

            var terms = new List<string>();
            var description = "";

            foreach (var rawLine in allLines)
            {
                var trimmedLine = rawLine.Trim();
                if (string.IsNullOrEmpty(trimmedLine))
                    continue;

                if (trimmedLine[0] == '#')
                {
                    terms.Add(trimmedLine);
                }
                else
                {
                    // preserve text descriptions
                    if (string.IsNullOrEmpty(description))
                        description = trimmedLine;
                    else
                        description = $"{description}\r\n{trimmedLine}";
                }
            }

            var first = true;
            foreach (var term in terms)
            {
                var paymentTerms = new PaymentTerms();

                if (first)
                {
                    paymentTerms.Description = description;
                    paymentTerms.DueDate = XmlUtils.NodeAsDateTime(node, ".//ram:DueDateDateTime/udt:DateTimeString", nsmgr);
                    first = false;
                }

                var parts = term.Split('#'); // [0] empty, [1] SKONTO/VERZUG, [2] TAGE=, [3] PROZENT=, [4] empty or BASISBETRAG=
                if (parts.Length >= 4)
                {
                    if (parts[1] == "SKONTO")
                        paymentTerms.PaymentTermsType = PaymentTermsType.Skonto;
                    else if (parts[1] == "VERZUG")
                        paymentTerms.PaymentTermsType = PaymentTermsType.Verzug;

                    if (parts[2].StartsWith("TAGE=") && int.TryParse(parts[2].Substring(5), out var dueDays))
                    {
                        paymentTerms.DueDays = dueDays;
                    }

                    if (parts[3].StartsWith("PROZENT=") && decimal.TryParse(parts[3].Substring(8), NumberStyles.Any, CultureInfo.InvariantCulture, out var percentage))
                    {
                        paymentTerms.Percentage = percentage;
                    }

                    if (parts.Length > 4 && parts[4].StartsWith("BASISBETRAG=") && decimal.TryParse(parts[4].Substring(12), NumberStyles.Any, CultureInfo.InvariantCulture, out var baseAmount))
                    {
                        paymentTerms.BaseAmount = baseAmount;
                    }
                }

                invoice.PaymentTerms.Add(paymentTerms);
            }
        }

        return true;
    } // !_tryReadXRechnungPaymentTerms()
}
