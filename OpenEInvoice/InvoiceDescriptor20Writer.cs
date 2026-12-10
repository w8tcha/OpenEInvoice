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
using System.Reflection;
using System.Text;

namespace OpenEInvoice;

internal class InvoiceDescriptor20Writer : IInvoiceDescriptorWriter
{
    private ProfileAwareXmlTextWriter _Writer;
    private InvoiceDescriptor _Descriptor;


    private readonly Profile ALL_PROFILES = Profile.Minimum | Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;
    private readonly Profile PROFILE_COMFORT_EXTENDED_XRECHNUNG = Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;
    // everything except MINIMUM and BASIC WL, whose zugferd2p0_basicwl_minimum.xsd is much more restrictive
    private const Profile PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG = Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;


    public InvoiceDescriptor20Writer()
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
    } // !InvoiceDescriptor20Writer()


    /// <summary>
    /// Saves the given invoice to the given stream.
    /// Make sure that the stream is open and writeable. Otherwise, an IllegalStreamException will be thron.
    /// </summary>
    /// <param name="descriptor">The invoice object that should be saved</param>
    /// <param name="stream">The target stream for saving the invoice</param>
    /// <param name="format">Format of the target file</param>
    /// <param name="options">Optional `InvoiceFormatOptions` for custom formatting of invoice file</param>
    /// <remarks>BR-53: BT-6 und BT-111 verwenden dieselbe Ausgabebedingung.</remarks>
    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format == ZUGFeRDFormats.UBL)
        {
            throw new UnsupportedException("UBL format is not supported for ZUGFeRD 2.0");
        }

        // write data
        var streamPosition = stream.Position;

        _Descriptor = descriptor;
        _Writer = new ProfileAwareXmlTextWriter(stream, descriptor.Profile, options?.AutomaticallyCleanInvalidCharacters ?? false);
        _Writer.SetNamespaces(_Namespaces);

        _Writer.WriteStartDocument();
        _WriteHeaderComments(_Writer, options);

        #region Kopfbereich
        _Writer.WriteStartElement("rsm", "CrossIndustryInvoice");
        _Writer.WriteAttributeString("xmlns", "a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
        _Writer.WriteAttributeString("xmlns", "rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
        _Writer.WriteAttributeString("xmlns", "qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
        _Writer.WriteAttributeString("xmlns", "ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
        _Writer.WriteAttributeString("xmlns", "xs", "http://www.w3.org/2001/XMLSchema");
        _Writer.WriteAttributeString("xmlns", "udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");
        #endregion

        #region SpecifiedExchangedDocumentContext
        _Writer.WriteStartElement("rsm", "ExchangedDocumentContext");

        if (_Descriptor.IsTest)
        {
            _Writer.WriteStartElement("ram", "TestIndicator");
            _Writer.WriteElementString("udt", "Indicator", "true");
            _Writer.WriteEndElement(); // !ram:TestIndicator
        }

        if (!string.IsNullOrWhiteSpace(_Descriptor.BusinessProcess))
        {
            _Writer.WriteStartElement("ram", "BusinessProcessSpecifiedDocumentContextParameter");
            _Writer.WriteElementString("ram", "ID", _Descriptor.BusinessProcess);
            _Writer.WriteEndElement(); // !ram:BusinessProcessSpecifiedDocumentContextParameter
        }

        _Writer.WriteStartElement("ram", "GuidelineSpecifiedDocumentContextParameter");
        _Writer.WriteElementString("ram", "ID", _Descriptor.Profile.EnumToString(ZUGFeRDVersion.Version20));
        _Writer.WriteEndElement(); // !ram:GuidelineSpecifiedDocumentContextParameter
        _Writer.WriteEndElement(); // !rsm:ExchangedDocumentContext

        _Writer.WriteStartElement("rsm", "ExchangedDocument");
        _Writer.WriteElementString("ram", "ID", _Descriptor.InvoiceNo);
        _Writer.WriteOptionalElementString("ram", "Name", _Descriptor.Name, Profile.Extended);
        _Writer.WriteElementString("ram", "TypeCode",
            $"{_Descriptor.Type.EnumToString<InvoiceType>()}"); //Code für den Rechnungstyp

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
        _Writer.WriteEndElement(); // !rsm:ExchangedDocument
        #endregion

        #region SupplyChainTradeTransaction
        _Writer.WriteStartElement("rsm", "SupplyChainTradeTransaction");

        // MINIMUM and BASIC WL contain no line items (zugferd2p0_basicwl_minimum.xsd)
        var tradeLineItems = (_Descriptor.Profile == Profile.Minimum) || (_Descriptor.Profile == Profile.BasicWL) ? [] : _Descriptor.GetTradeLineItems();
        foreach (var tradeLineItem in tradeLineItems)
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.IncludedSupplyChainTradeLineItemComment);
            _Writer.WriteStartElement("ram", "IncludedSupplyChainTradeLineItem");

            if (tradeLineItem.AssociatedDocument != null)
            {
                _Writer.WriteStartElement("ram", "AssociatedDocumentLineDocument");
                _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.AssociatedDocument.LineID);
                if (tradeLineItem.AssociatedDocument.LineStatusCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "LineStatusCode", tradeLineItem.AssociatedDocument.LineStatusCode.EnumToString<LineStatusCodes>());
                }
                if (tradeLineItem.AssociatedDocument.LineStatusReasonCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "LineStatusReasonCode", tradeLineItem.AssociatedDocument.LineStatusReasonCode.Value.EnumToString());
                }
                _writeNotes(_Writer, tradeLineItem.AssociatedDocument.Notes);
                _Writer.WriteEndElement(); // ram:AssociatedDocumentLineDocument
            }

            // handelt es sich um einen Kommentar?
            if ((tradeLineItem.AssociatedDocument?.Notes.Count > 0) && (tradeLineItem.BilledQuantity == 0) && (string.IsNullOrWhiteSpace(tradeLineItem.Description)))
            {
                _Writer.WriteEndElement(); // !ram:IncludedSupplyChainTradeLineItemComment
                continue;
            }

            _Writer.WriteStartElement("ram", "SpecifiedTradeProduct");
            if (tradeLineItem.GlobalID?.SchemeID != null && !string.IsNullOrWhiteSpace(tradeLineItem.GlobalID.ID))
            {
                _writeElementWithAttribute(_Writer, "ram", "GlobalID", "schemeID", tradeLineItem.GlobalID.SchemeID.Value.EnumToString(), tradeLineItem.GlobalID.ID);
            }

            _Writer.WriteOptionalElementString("ram", "SellerAssignedID", tradeLineItem.SellerAssignedID);
            _Writer.WriteOptionalElementString("ram", "BuyerAssignedID", tradeLineItem.BuyerAssignedID);
            _Writer.WriteOptionalElementString("ram", "Name", tradeLineItem.Name);
            _Writer.WriteOptionalElementString("ram", "Description", tradeLineItem.Description);

            if (tradeLineItem.ApplicableProductCharacteristics is { Count: > 0 })
            {
                foreach (var productCharacteristic in tradeLineItem.ApplicableProductCharacteristics)
                {
                    _Writer.WriteStartElement("ram", "ApplicableProductCharacteristic");
                    _Writer.WriteOptionalElementString("ram", "Description", productCharacteristic.Description);
                    _Writer.WriteOptionalElementString("ram", "Value", productCharacteristic.Value);
                    _Writer.WriteEndElement(); // !ram:ApplicableProductCharacteristic
                }
            }

            if (tradeLineItem.OriginTradeCountry.HasValue)
            {
                _Writer.WriteStartElement("ram", "OriginTradeCountry", PROFILE_COMFORT_EXTENDED_XRECHNUNG); // BT-159
                _Writer.WriteElementString("ram", "ID", tradeLineItem.OriginTradeCountry.Value.EnumToString());
                _Writer.WriteEndElement(); // !ram:OriginTradeCountry
            }

            if (tradeLineItem.IncludedReferencedProducts is { Count: > 0 })
            {
                foreach (var includedItem in tradeLineItem.IncludedReferencedProducts)
                {
                    _Writer.WriteStartElement("ram", "IncludedReferencedProduct");
                    if (includedItem.GlobalID?.SchemeID != null && !string.IsNullOrWhiteSpace(includedItem.GlobalID.ID))
                    {
                        _writeElementWithAttribute(_Writer, "ram", "GlobalID", "schemeID", includedItem.GlobalID.SchemeID.Value.EnumToString(), includedItem.GlobalID.ID);
                    }

                    _Writer.WriteOptionalElementString("ram", "SellerAssignedID", includedItem.SellerAssignedID);
                    _Writer.WriteOptionalElementString("ram", "BuyerAssignedID", includedItem.BuyerAssignedID);
                    _Writer.WriteOptionalElementString("ram", "Name", includedItem.Name); // BT-X-18
                    _Writer.WriteOptionalElementString("ram", "Description", includedItem.Description);

                    if (includedItem.UnitQuantity.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "UnitQuantity", "unitCode", includedItem.UnitCode.Value.EnumToString(), _formatDecimal(includedItem.UnitQuantity, 4));
                    }
                    _Writer.WriteEndElement(); // !ram:IncludedReferencedProduct
                }
            }

            _Writer.WriteEndElement(); // !ram:SpecifiedTradeProduct

            _Writer.WriteStartElement("ram", "SpecifiedLineTradeAgreement", Profile.Basic | Profile.Comfort | Profile.Extended);

            if (tradeLineItem.BuyerOrderReferencedDocument != null)
            {
                _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument", Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                // order number
                _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.BuyerOrderReferencedDocument.ID);

                // reference to the order position
                _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.BuyerOrderReferencedDocument.LineID);

                if (tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                    _Writer.WriteStartElement("qdt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.Value));
                    _Writer.WriteEndElement(); // !qdt:DateTimeString
                    _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                }

                _Writer.WriteEndElement(); // !ram:BuyerOrderReferencedDocument
            }

            if (tradeLineItem.ContractReferencedDocument != null)
            {
                _Writer.WriteStartElement("ram", "ContractReferencedDocument", Profile.Extended);

                _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.ContractReferencedDocument.ID);

                // reference to the contract position
                _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.ContractReferencedDocument.LineID);

                if (tradeLineItem.ContractReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                    _Writer.WriteStartElement("qdt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(tradeLineItem.ContractReferencedDocument.IssueDateTime.Value));
                    _Writer.WriteEndElement(); // !udt:DateTimeString
                    _Writer.WriteEndElement(); // !ram:IssueDateTime
                }                    

                _Writer.WriteEndElement(); // !ram:ContractReferencedDocument(Extended)
            }

            foreach (var document in tradeLineItem.AdditionalReferencedDocuments)
            {
                // line-level AdditionalReferencedDocument only exists in the Extended LineTradeAgreementType
                _Writer.WriteStartElement("ram", "AdditionalReferencedDocument", Profile.Extended);
                _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", document.ID);
                // no LineID: the model has no line id of the referenced document (AssociatedDocument.LineID is this invoice line's own id)

                if (document.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", document.TypeCode.Value.EnumToString<AdditionalReferencedDocumentTypeCode>());
                }

                if (document.ReferenceTypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "ReferenceTypeCode", document.ReferenceTypeCode.Value.EnumToString());
                }

                if (document.IssueDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                    _Writer.WriteStartElement("qdt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(document.IssueDateTime.Value));
                    _Writer.WriteEndElement(); // !qdt:DateTimeString
                    _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                }

                _Writer.WriteEndElement(); // !ram:AdditionalReferencedDocument
            } // !foreach(document)

            bool needToWriteGrossUnitPrice;
            var hasGrossUnitPrice = tradeLineItem.GrossUnitPrice.HasValue;
            var hasAllowanceCharges = tradeLineItem.GetTradeAllowanceCharges().Count > 0;

            if ((descriptor.Profile == Profile.XRechnung) || (descriptor.Profile == Profile.XRechnung1) || (descriptor.Profile == Profile.Comfort))
            {
                // PEPPOL-EN16931-R046: For XRechnung, both must be present
                needToWriteGrossUnitPrice = hasGrossUnitPrice && hasAllowanceCharges;
            }
            else
            {
                // For other profiles, the gross price is written whenever it is present.
                // Without it the mandatory ChargeAmount of GrossPriceProductTradePrice would be missing.
                needToWriteGrossUnitPrice = hasGrossUnitPrice;
            }

            if (needToWriteGrossUnitPrice)
            {
                _Writer.WriteStartElement("ram", "GrossPriceProductTradePrice");
                _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.GrossUnitPrice, 2, 4); // BT-148
                if (tradeLineItem.GrossQuantity.HasValue)
                {
                    _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.GrossQuantity.Value, 4));
                }

                foreach (var tradeAllowanceCharge in tradeLineItem.GetTradeAllowanceCharges())
                {
                    _Writer.WriteStartElement("ram", "AppliedTradeAllowanceCharge");

                    _Writer.WriteStartElement("ram", "ChargeIndicator");
                    _Writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");
                    _Writer.WriteEndElement(); // !ram:ChargeIndicator

                    _writeOptionalAdaptiveAmount(_Writer, "ram", "BasisAmount", tradeAllowanceCharge.BasisAmount, 2, 4, forceCurrency: false); // BT-X-35
                    _writeOptionalAdaptiveAmount(_Writer, "ram", "ActualAmount", tradeAllowanceCharge.ActualAmount, 2, 4, forceCurrency: false); // BT-147

                    _Writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason, Profile.Comfort | Profile.Extended);
                    // "ReasonCode" nicht im 2.0 Standard!

                    _Writer.WriteEndElement(); // !AppliedTradeAllowanceCharge
                }

                _Writer.WriteEndElement(); // ram:GrossPriceProductTradePrice
            }

            _WriteComment(_Writer, options, InvoiceCommentConstants.NetPriceProductTradePriceComment);
            _Writer.WriteStartElement("ram", "NetPriceProductTradePrice");
            _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.NetUnitPrice, 2, 4);

            if (tradeLineItem.NetQuantity.HasValue)
            {
                _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.NetQuantity.Value, 4));
            }
            _Writer.WriteEndElement(); // ram:NetPriceProductTradePrice

            _Writer.WriteEndElement(); // !ram:SpecifiedLineTradeAgreement

            if (_Descriptor.Profile != Profile.Basic)
            {
                _Writer.WriteStartElement("ram", "SpecifiedLineTradeDelivery");
                _writeElementWithAttribute(_Writer, "ram", "BilledQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.BilledQuantity, 4));
                if ((tradeLineItem.ChargeFreeQuantity.HasValue) && (descriptor.Profile == Profile.Extended))
                {
                    _writeQuantity(_Writer, "ChargeFreeQuantity", tradeLineItem.ChargeFreeQuantity.Value, tradeLineItem.ChargeFreeUnitCode);
                }
                if ((tradeLineItem.PackageQuantity.HasValue) && (descriptor.Profile == Profile.Extended))
                {
                    _writeQuantity(_Writer, "PackageQuantity", tradeLineItem.PackageQuantity.Value, tradeLineItem.PackageUnitCode, isPackageUnit: true);
                }

                if (_Descriptor.Profile == Profile.Extended)
                {
                    _writeOptionalParty(_Writer, "ram", "ShipToTradeParty", tradeLineItem.ShipTo);
                }

                if (tradeLineItem.ActualDeliveryDate.HasValue)
                {
                    _Writer.WriteStartElement("ram", "ActualDeliverySupplyChainEvent", Profile.Extended); // not part of the EN16931 LineTradeDeliveryType
                    _Writer.WriteStartElement("ram", "OccurrenceDateTime");
                    _Writer.WriteStartElement("udt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(tradeLineItem.ActualDeliveryDate.Value));
                    _Writer.WriteEndElement(); // !udt:DateTimeString
                    _Writer.WriteEndElement(); // !OccurrenceDateTime()
                    _Writer.WriteEndElement(); // !ActualDeliverySupplyChainEvent
                }

                // DeliveryNoteReferencedDocument is the last element of LineTradeDeliveryType and exists in Extended only
                if (tradeLineItem.DeliveryNoteReferencedDocument != null)
                {
                    _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument", Profile.Extended);
                    _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.DeliveryNoteReferencedDocument.ID);
                    _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.DeliveryNoteReferencedDocument.LineID);

                    if (tradeLineItem.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                        _Writer.WriteStartElement("qdt", "DateTimeString");
                        _Writer.WriteAttributeString("format", "102");
                        _Writer.WriteValue(_formatDate(tradeLineItem.DeliveryNoteReferencedDocument.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !qdt:DateTimeString
                        _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                    }

                    _Writer.WriteEndElement(); // !ram:DeliveryNoteReferencedDocument
                }

                _Writer.WriteEndElement(); // !ram:SpecifiedLineTradeDelivery
            }
            else
            {
                _Writer.WriteStartElement("ram", "SpecifiedLineTradeDelivery");
                _writeElementWithAttribute(_Writer, "ram", "BilledQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.BilledQuantity, 4));
                _Writer.WriteEndElement(); // !ram:SpecifiedLineTradeDelivery
            }

            _Writer.WriteStartElement("ram", "SpecifiedLineTradeSettlement");

            _Writer.WriteStartElement("ram", "ApplicableTradeTax", Profile.Basic | Profile.Comfort | Profile.Extended);

            if (tradeLineItem.TaxType.HasValue)
            {
                _Writer.WriteElementString("ram", "TypeCode", tradeLineItem.TaxType.EnumToString());
            }

            _Writer.WriteOptionalElementString("ram", "ExemptionReason", tradeLineItem.TaxExemptionReason, Profile.Extended); // BT-X-96

            if (tradeLineItem.TaxCategoryCode.HasValue)
            {
                _Writer.WriteElementString("ram", "CategoryCode", tradeLineItem.TaxCategoryCode.EnumToString());
            }

            if (tradeLineItem.TaxExemptionReasonCode.HasValue)
            {
                _Writer.WriteElementString("ram", "ExemptionReasonCode", tradeLineItem.TaxExemptionReasonCode.EnumToString(), Profile.Extended); // BT-X-97
            }

            _Writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tradeLineItem.TaxPercent));
            _Writer.WriteEndElement(); // !ram:ApplicableTradeTax

            if (tradeLineItem.BillingPeriodStart.HasValue || tradeLineItem.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                if (tradeLineItem.BillingPeriodStart.HasValue)
                {
                    _Writer.WriteStartElement("ram", "StartDateTime");
                    _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(tradeLineItem.BillingPeriodStart.Value));
                    _Writer.WriteEndElement(); // !StartDateTime
                }

                if (tradeLineItem.BillingPeriodEnd.HasValue)
                {
                    _Writer.WriteStartElement("ram", "EndDateTime");
                    _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(tradeLineItem.BillingPeriodEnd.Value));
                    _Writer.WriteEndElement(); // !EndDateTime
                }
                _Writer.WriteEndElement(); // !BillingSpecifiedPeriod
            }

            _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementLineMonetarySummationComment);
            _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementLineMonetarySummation");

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

            _Writer.WriteElementString("ram", "LineTotalAmount", _formatDecimal(total));

            _Writer.WriteEndElement(); // ram:SpecifiedTradeSettlementLineMonetarySummation

            // BT-133
            foreach (var accountingAccount in tradeLineItem.ReceivableSpecifiedTradeAccountingAccounts)
            {
                if (string.IsNullOrWhiteSpace(accountingAccount.TradeAccountID))
                {
                    continue;
                }

                _Writer.WriteStartElement("ram", "ReceivableSpecifiedTradeAccountingAccount", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                _Writer.WriteElementString("ram", "ID", accountingAccount.TradeAccountID); // BT-133
                if (accountingAccount.TradeAccountTypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", ((int)accountingAccount.TradeAccountTypeCode.Value).ToString(CultureInfo.InvariantCulture), Profile.Extended); // BT-X-99
                }
                _Writer.WriteEndElement(); // !ram:ReceivableSpecifiedTradeAccountingAccount

                // only Extended allows more than one account
                if (_Descriptor.Profile != Profile.Extended)
                {
                    break;
                }
            }

            _Writer.WriteEndElement(); // !ram:SpecifiedLineTradeSettlement

            _Writer.WriteEndElement(); // !ram:IncludedSupplyChainTradeLineItemComment
        } // !foreach(tradeLineItem)

        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeAgreementComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeAgreement");

        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerReferenceComment);
        _Writer.WriteOptionalElementString("ram", "BuyerReference", _Descriptor.ReferenceOrderNo);

        _WriteComment(_Writer, options, InvoiceCommentConstants.SellerTradePartyComment);
        _writeOptionalParty(_Writer, "ram", "SellerTradeParty", _Descriptor.Seller, _Descriptor.SellerContact, _Descriptor.SellerElectronicAddress, _Descriptor.SellerTaxRegistration);

        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerTradePartyComment);
        _writeOptionalParty(_Writer, "ram", "BuyerTradeParty", _Descriptor.Buyer, _Descriptor.BuyerContact, _Descriptor.BuyerElectronicAddress, _Descriptor.BuyerTaxRegistration);

        #region SellerTaxRepresentativeTradeParty
        // BT-63: the tax taxRegistration of the SellerTaxRepresentativeTradeParty
        _writeOptionalParty(_Writer, "ram", "SellerTaxRepresentativeTradeParty", _Descriptor.SellerTaxRepresentative, taxRegistrations: _Descriptor.SellerTaxRepresentativeTaxRegistration);
        #endregion

        #region ApplicableTradeDeliveryTerms
        // must follow SellerTaxRepresentativeTradeParty (and ProductEndUserTradeParty) according to HeaderTradeAgreementType
        if (_Descriptor.ApplicableTradeDeliveryTermsCode.HasValue)
        {
            // BG-X-22, BT-X-145
            _Writer.WriteStartElement("ram", "ApplicableTradeDeliveryTerms", Profile.Extended);
            _Writer.WriteElementString("ram", "DeliveryTypeCode", _Descriptor.ApplicableTradeDeliveryTermsCode.EnumToString<TradeDeliveryTermCodes>());
            _Writer.WriteEndElement(); // !ApplicableTradeDeliveryTerms
        }
        #endregion

        #region SellerOrderReferencedDocument (BT-14: Comfort, Extended)
        if (null != _Descriptor.SellerOrderReferencedDocument && !string.IsNullOrWhiteSpace(_Descriptor.SellerOrderReferencedDocument.ID))
        {
            _Writer.WriteStartElement("ram", "SellerOrderReferencedDocument", Profile.Comfort | Profile.Extended);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.SellerOrderReferencedDocument.ID);
            if (_Descriptor.SellerOrderReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.SellerOrderReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !IssueDateTime()
            }

            _Writer.WriteEndElement(); // !SellerOrderReferencedDocument
        }
        #endregion


        if (!string.IsNullOrWhiteSpace(_Descriptor.OrderNo))
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerOrderReferencedDocumentComment);
            _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument");
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.OrderNo);
            if (_Descriptor.OrderDate.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.OrderDate.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }
            _Writer.WriteEndElement(); // !BuyerOrderReferencedDocument
        }

        // BT-12
        if (_Descriptor.ContractReferencedDocument != null)
        {
            _Writer.WriteStartElement("ram", "ContractReferencedDocument", ALL_PROFILES ^ Profile.Minimum);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.ContractReferencedDocument.ID);
            if (_Descriptor.ContractReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", ALL_PROFILES ^ (Profile.XRechnung1 | Profile.XRechnung));
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.ContractReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }
            _Writer.WriteEndElement(); // !ram:ContractReferencedDocument
        }

        if (_Descriptor.AdditionalReferencedDocuments != null)
        {
            foreach (var document in _Descriptor.AdditionalReferencedDocuments)
            {
                _Writer.WriteStartElement("ram", "AdditionalReferencedDocument", PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG); // not part of zugferd2p0_basicwl_minimum.xsd
                // order of ReferencedDocumentType: IssuerAssignedID, URIID, LineID, TypeCode, Name, AttachmentBinaryObject, ReferenceTypeCode, FormattedIssueDateTime
                _Writer.WriteElementString("ram", "IssuerAssignedID", document.ID);

                if (document.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", document.TypeCode.Value.EnumToString());
                }

                if (document.AttachmentBinaryObject != null)
                {
                    _Writer.WriteStartElement("ram", "AttachmentBinaryObject", Profile.Comfort | Profile.Extended); // BT-125, BT-X-31
                    _Writer.WriteAttributeString("filename", document.Filename);
                    _Writer.WriteAttributeString("mimeCode", MimeTypeMapper.GetMimeType(document.Filename));
                    _Writer.WriteValue(Convert.ToBase64String(document.AttachmentBinaryObject));
                    _Writer.WriteEndElement(); // !AttachmentBinaryObject()
                }

                if (document.ReferenceTypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "ReferenceTypeCode", document.ReferenceTypeCode.Value.EnumToString());
                }

                if (document.IssueDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended); // EN16931 has no issue date for additional supporting documents (BG-24)
                    _Writer.WriteStartElement("qdt", "DateTimeString");
                    _Writer.WriteAttributeString("format", "102");
                    _Writer.WriteValue(_formatDate(document.IssueDateTime.Value));
                    _Writer.WriteEndElement(); // !qdt:DateTimeString
                    _Writer.WriteEndElement(); // !FormattedIssueDateTime
                }

                _Writer.WriteEndElement(); // !ram:AdditionalReferencedDocument
            } // !foreach(document)
        }

        // BT-11
        if (_Descriptor.SpecifiedProcuringProject != null)
        {
            _Writer.WriteStartElement("ram", "SpecifiedProcuringProject", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteElementString("ram", "ID", _Descriptor.SpecifiedProcuringProject.ID);
            _Writer.WriteElementString("ram", "Name", _Descriptor.SpecifiedProcuringProject.Name);
            _Writer.WriteEndElement(); // !ram:SpecifiedProcuringProject
        }

        _Writer.WriteEndElement(); // !ApplicableHeaderTradeAgreement

        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeDeliveryComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeDelivery", forceWrite: true); // Pflichteintrag, mandatory in all profiles even if empty

        //RelatedSupplyChainConsignment --> SpecifiedLogisticsTransportMovement --> ModeCode // Only in extended profile
        if (_Descriptor.TransportMode != null)
        {
            _Writer.WriteStartElement("ram", "RelatedSupplyChainConsignment", Profile.Extended); // BG-X-24
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsTransportMovement", Profile.Extended); // BT-X-152-00
            _Writer.WriteElementString("ram", "ModeCode", _Descriptor.TransportMode.EnumToString<TransportModeCodes>()); // BT-X-152
            _Writer.WriteEndElement(); // !ram:SpecifiedLogisticsTransportMovement 
            _Writer.WriteEndElement(); // !ram:RelatedSupplyChainConsignment
        }

        if (_Descriptor.Profile == Profile.Comfort || _Descriptor.Profile == Profile.Extended)
        {
            // BG-13: deliver to, part of the EN16931 and Extended schema
            // the electronic address of the deliver-to party is only part of the Extended profile (EN16931 marks it as not used)
            _writeOptionalParty(_Writer, "ram", "ShipToTradeParty", _Descriptor.ShipTo, _Descriptor.ShipToContact,
                _Descriptor.Profile == Profile.Extended ? _Descriptor.ShipToElectronicAddress : null);
        }

        if (_Descriptor.Profile == Profile.Extended)
        {
            _writeOptionalParty(_Writer, "ram", "ShipFromTradeParty", _Descriptor.ShipFrom);
        }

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

        if (_Descriptor.ReceivingAdviceReferencedDocument != null)
        {
            _Writer.WriteStartElement("ram", "ReceivingAdviceReferencedDocument", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.ReceivingAdviceReferencedDocument.ID);

            if (_Descriptor.ReceivingAdviceReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.ReceivingAdviceReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }

            _Writer.WriteEndElement(); // !ReceivingAdviceReferencedDocument
        }

        if (_Descriptor.DeliveryNoteReferencedDocument != null)
        {
            _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument", Profile.Extended);
            _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", _Descriptor.DeliveryNoteReferencedDocument.ID);

            if (_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }

            _Writer.WriteEndElement(); // !DeliveryNoteReferencedDocument
        }

        _Writer.WriteEndElement(); // !ApplicableHeaderTradeDelivery

        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeSettlementComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeSettlement");
        // order of sub-elements of ApplicableHeaderTradeSettlement:
        //   1. CreditorReferenceID (optional)
        //   2. PaymentReference (optional)
        //   3. TaxCurrencyCode (optional)
        //   4. InvoiceCurrencyCode (optional)
        //   5. InvoiceIssuerReference (optional)
        //   6. (InvoicerTradeParty, not in the 2.0 schema)
        //   7. InvoiceeTradeParty (optional)
        //   8. PayeeTradeParty (optional)
        //   9. TaxApplicableTradeCurrencyExchange (optional)
        //  10. SpecifiedTradeSettlementPaymentMeans (optional)
        //  11. ApplicableTradeTax (optional)
        //  12. BillingSpecifiedPeriod (optional)
        //  13. SpecifiedTradeAllowanceCharge (optional)
        //  14. SpecifiedLogisticsServiceCharge (optional)
        //  15. SpecifiedTradePaymentTerms (optional)
        //  16. SpecifiedTradeSettlementHeaderMonetarySummation
        //  17. InvoiceReferencedDocument (optional)
        //  18. ReceivableSpecifiedTradeAccountingAccount (optional)
        //  19. SpecifiedAdvancePayment (optional)

        //   1. CreditorReferenceID (optional)
        if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPACreditorIdentifier))
        {
            _Writer.WriteOptionalElementString("ram", "CreditorReferenceID", _Descriptor.PaymentMeans?.SEPACreditorIdentifier, Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung | Profile.XRechnung1);
        }

        //   2. PaymentReference (optional)
        _Writer.WriteOptionalElementString("ram", "PaymentReference", _Descriptor.PaymentReference);

        //   3. TaxCurrencyCode (optional)
        //   BT-6
        // BR-53 verlangt BT-111 zu BT-6; R005 verlangt eine von BT-5 abweichende Währung.
        // Die gemeinsame Bedingung verhindert BT-6 ohne tatsächlich ausgegebenen Betrag.
        var writeAccountingCurrency = _Descriptor.TaxCurrency.HasValue &&
                                      _Descriptor.TaxCurrency.Value != _Descriptor.Currency &&
                                      _Descriptor.TaxTotalAmountInAccountingCurrency.HasValue;
        if (writeAccountingCurrency)
        {
            _Writer.WriteElementString("ram", "TaxCurrencyCode", _Descriptor.TaxCurrency.Value.EnumToString(), profile: Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
        }

        //   4. InvoiceCurrencyCode (optional)
        _Writer.WriteElementString("ram", "InvoiceCurrencyCode", _Descriptor.Currency.EnumToString());

        //   5. InvoiceIssuerReference (optional), BT-X-204
        _Writer.WriteOptionalElementString("ram", "InvoiceIssuerReference", _Descriptor.SellerReferenceNo, Profile.Extended);

        //   6. InvoicerTradeParty is not part of any ZUGFeRD 2.0 schema (introduced with Factur-X 1.0 / ZUGFeRD 2.1),
        //      so Invoicer and InvoicerContact are not written for version 2.0

        //   7. InvoiceeTradeParty (optional)
        if (_Descriptor.Profile == Profile.Extended)
        {
            _writeOptionalParty(_Writer, "ram", "InvoiceeTradeParty", _Descriptor.Invoicee);
        }

        //   8. PayeeTradeParty (optional)
        if (_Descriptor.Profile != Profile.Minimum)
        {
            _writeOptionalParty(_Writer, "ram", "PayeeTradeParty", _Descriptor.Payee);
        }

        //  10. SpecifiedTradeSettlementPaymentMeans (optional)
        if (!_Descriptor.AnyCreditorFinancialAccount() && !_Descriptor.AnyDebitorFinancialAccount())
        {
            if (_Descriptor.PaymentMeans?.TypeCode != null)
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);

                    if (_Descriptor.PaymentMeans.FinancialCard != null)
                    {
                        _Writer.WriteStartElement("ram", "ApplicableTradeSettlementFinancialCard", Profile.Comfort | Profile.Extended | Profile.XRechnung);
                        _Writer.WriteElementString("ram", "ID", _Descriptor.PaymentMeans.FinancialCard.Id);
                        _Writer.WriteElementString("ram", "CardholderName", _Descriptor.PaymentMeans.FinancialCard.CardholderName);
                        _Writer.WriteEndElement(); // !ram:ApplicableTradeSettlementFinancialCard
                    }
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }
        else
        {
            foreach (var creditorAccount in _Descriptor.GetCreditorFinancialAccounts())
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);

                    if (_Descriptor.PaymentMeans.FinancialCard != null)
                    {
                        _Writer.WriteStartElement("ram", "ApplicableTradeSettlementFinancialCard", Profile.Comfort | Profile.Extended | Profile.XRechnung);
                        _Writer.WriteElementString("ram", "ID", _Descriptor.PaymentMeans.FinancialCard.Id);
                        _Writer.WriteElementString("ram", "CardholderName", _Descriptor.PaymentMeans.FinancialCard.CardholderName);
                        _Writer.WriteEndElement(); // !ram:ApplicableTradeSettlementFinancialCard
                    }
                }

                _Writer.WriteStartElement("ram", "PayeePartyCreditorFinancialAccount");
                _Writer.WriteElementString("ram", "IBANID", creditorAccount.IBAN);
                _Writer.WriteOptionalElementString("ram", "AccountName", creditorAccount.Name, PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);
                _Writer.WriteOptionalElementString("ram", "ProprietaryID", creditorAccount.ID);
                _Writer.WriteEndElement(); // !PayeePartyCreditorFinancialAccount

                if (!string.IsNullOrWhiteSpace(creditorAccount.BIC))
                {
                    _Writer.WriteStartElement("ram", "PayeeSpecifiedCreditorFinancialInstitution", PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);
                    _Writer.WriteElementString("ram", "BICID", creditorAccount.BIC);
                    _Writer.WriteOptionalElementString("ram", "GermanBankleitzahlID", creditorAccount.Bankleitzahl);
                    _Writer.WriteEndElement(); // !PayeeSpecifiedCreditorFinancialInstitution
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }

            foreach (var debitorAccount in _Descriptor.GetDebitorFinancialAccounts())
            {
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans");

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString());
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);
                }

                _Writer.WriteStartElement("ram", "PayerPartyDebtorFinancialAccount");
                _Writer.WriteElementString("ram", "IBANID", debitorAccount.IBAN); // DebtorFinancialAccountType of 2.0 only contains IBANID
                _Writer.WriteEndElement(); // !PayerPartyDebtorFinancialAccount

                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }

        //  11. ApplicableTradeTax (optional)
        _writeOptionalTaxes(_Writer, options);

        #region BillingSpecifiedPeriod
        //  12. BillingSpecifiedPeriod (optional)
        if (_Descriptor.BillingPeriodStart.HasValue || _Descriptor.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG); // not part of zugferd2p0_basicwl_minimum.xsd
            if (_Descriptor.BillingPeriodStart.HasValue)
            {
                _Writer.WriteStartElement("ram", "StartDateTime");
                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(_Descriptor.BillingPeriodStart.Value));
                _Writer.WriteEndElement(); // !StartDateTime
            }

            if (_Descriptor.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("ram", "EndDateTime");
                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(_Descriptor.BillingPeriodEnd.Value));
                _Writer.WriteEndElement(); // !EndDateTime
            }
            _Writer.WriteEndElement(); // !BillingSpecifiedPeriod
        }
        #endregion

        //  13. SpecifiedTradeAllowanceCharge (optional)
        foreach(var allowance in _Descriptor.GetTradeAllowances())
        {
            _WriteDocumentLevelTradeAllowanceCharge(_Writer, allowance);
        } // !foreach(TradeAllowance)

        foreach(var charge in _Descriptor.GetTradeCharges())
        {
            _WriteDocumentLevelTradeAllowanceCharge(_Writer, charge);
        } // !foreach(TradeCharge)

        //  14. SpecifiedLogisticsServiceCharge (optional)
        foreach (var serviceCharge in _Descriptor.GetLogisticsServiceCharges())
        {
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsServiceCharge", Profile.Extended); // only part of the Extended schema
            if (!string.IsNullOrWhiteSpace(serviceCharge.Description))
            {
                _Writer.WriteElementString("ram", "Description", serviceCharge.Description);
            }
            _Writer.WriteElementString("ram", "AppliedAmount", _formatDecimal(serviceCharge.Amount));
            if (serviceCharge.Tax != null)
            {
                _Writer.WriteStartElement("ram", "AppliedTradeTax");

                if (serviceCharge.Tax.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", serviceCharge.Tax.TypeCode.EnumToString());
                }

                if (serviceCharge.Tax.CategoryCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "CategoryCode", serviceCharge.Tax.CategoryCode.EnumToString());
                }

                _Writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(serviceCharge.Tax.Percent));
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }

        //  15. SpecifiedTradePaymentTerms (optional)
        //  The cardinality depends on the profile.
        switch (_Descriptor.Profile)
        {
            case Profile.Unknown:
            case Profile.Minimum:
                break;
            case Profile.XRechnung:
                if (_Descriptor.GetTradePaymentTerms().Count > 0 || !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPAMandateReference))
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    var sbPaymentNotes = new StringBuilder();
                    DateTime? dueDate = null;
                    foreach (var paymentTerms in _Descriptor.GetTradePaymentTerms())
                    {
                        if (paymentTerms.PaymentTermsType.HasValue && paymentTerms.DueDays.HasValue && paymentTerms.Percentage.HasValue)
                        {
                            sbPaymentNotes.Append($"#{((PaymentTermsType)paymentTerms.PaymentTermsType).EnumToString<PaymentTermsType>().ToUpper()}");
                            sbPaymentNotes.Append($"#TAGE={paymentTerms.DueDays}");
                            sbPaymentNotes.Append($"#PROZENT={_formatDecimal(paymentTerms.Percentage)}");
                            sbPaymentNotes.Append(paymentTerms.BaseAmount.HasValue ? $"#BASISBETRAG={_formatDecimal(paymentTerms.BaseAmount)}" : string.Empty);
                            sbPaymentNotes.AppendLine("#");
                        }
                        else
                        {
                            sbPaymentNotes.AppendLine(paymentTerms.Description);
                        }
                        dueDate ??= paymentTerms.DueDate;
                    }
                    _Writer.WriteOptionalElementString("ram", "Description", sbPaymentNotes.ToString());
                    if (dueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime");
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(dueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    _Writer.WriteEndElement();
                }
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
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    if (paymentTerms.PaymentTermsType.HasValue)
                    {
                        if (paymentTerms.PaymentTermsType == PaymentTermsType.Skonto)
                        {
                            _Writer.WriteStartElement("ram", "ApplicableTradePaymentDiscountTerms");
                            _writeOptionalDueDays(paymentTerms.DueDays);
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount, forceCurrency: false);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualDiscountAmount", paymentTerms.ActualAmount, forceCurrency: false);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentDiscountTerms
                        }
                        if (paymentTerms.PaymentTermsType == PaymentTermsType.Verzug)
                        {
                            _Writer.WriteStartElement("ram", "ApplicableTradePaymentPenaltyTerms");
                            _writeOptionalDueDays(paymentTerms.DueDays);
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount, forceCurrency: false);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualPenaltyAmount", paymentTerms.ActualAmount, forceCurrency: false);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentPenaltyTerms
                        }
                    }
                    _Writer.WriteEndElement();
                }
                if (_Descriptor.GetTradePaymentTerms().Count == 0 && !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPAMandateReference))
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    _Writer.WriteEndElement();
                }
                break;
            default:
                if (_Descriptor.GetTradePaymentTerms().Count > 0 || !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPAMandateReference))
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    var sbPaymentNotes = new StringBuilder();
                    DateTime? dueDate = null;
                    foreach (var paymentTerms in _Descriptor.GetTradePaymentTerms())
                    {
                        // Discount/penalty terms only exist in the Extended schema, so typed terms are
                        // carried in the free-text description here (same format as for XRechnung).
                        if (!string.IsNullOrWhiteSpace(paymentTerms.Description))
                        {
                            sbPaymentNotes.AppendLine(paymentTerms.Description);
                        }
                        else if (paymentTerms.PaymentTermsType.HasValue)
                        {
                            sbPaymentNotes.Append($"#{((PaymentTermsType)paymentTerms.PaymentTermsType).EnumToString<PaymentTermsType>().ToUpper()}");
                            sbPaymentNotes.Append(paymentTerms.DueDays.HasValue ? $"#TAGE={paymentTerms.DueDays}" : string.Empty);
                            sbPaymentNotes.Append(paymentTerms.Percentage.HasValue ? $"#PROZENT={_formatDecimal(paymentTerms.Percentage)}" : string.Empty);
                            sbPaymentNotes.Append(paymentTerms.BaseAmount.HasValue ? $"#BASISBETRAG={_formatDecimal(paymentTerms.BaseAmount)}" : string.Empty);
                            sbPaymentNotes.AppendLine("#");
                        }
                        dueDate ??= paymentTerms.DueDate;
                    }
                    _Writer.WriteOptionalElementString("ram", "Description", sbPaymentNotes.ToString().TrimEnd(), PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);
                    if (dueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime");
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(dueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    _Writer.WriteEndElement();
                }
                break;
        }

        //  16. SpecifiedTradeSettlementHeaderMonetarySummation
        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementHeaderMonetarySummationComment);
        _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementHeaderMonetarySummation");
        _writeOptionalAmount(_Writer, "ram", "LineTotalAmount", _Descriptor.LineTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "ChargeTotalAmount", _Descriptor.ChargeTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "AllowanceTotalAmount", _Descriptor.AllowanceTotalAmount);
        _writeOptionalAmount(_Writer, "ram", "TaxBasisTotalAmount", _Descriptor.TaxBasisAmount);
        _writeOptionalAmount(_Writer, "ram", "TaxTotalAmount", _Descriptor.TaxTotalAmount, forceCurrency: true);

        // BT-111: Steuerbetrag in der von BT-5 abweichenden Buchungswährung BT-6.
        if (writeAccountingCurrency)
        {
            _Writer.WriteStartElement("ram", "TaxTotalAmount");
            _Writer.WriteAttributeString("currencyID", _Descriptor.TaxCurrency.Value.EnumToString());
            _Writer.WriteValue(_formatDecimal(_Descriptor.TaxTotalAmountInAccountingCurrency.Value, 2));
            _Writer.WriteEndElement(); // !ram:TaxTotalAmount
        }

        _writeOptionalAmount(_Writer, "ram", "RoundingAmount", _Descriptor.RoundingAmount, profile: Profile.Comfort | Profile.Extended);  // RoundingAmount  //Rundungsbetrag
        _writeOptionalAmount(_Writer, "ram", "GrandTotalAmount", _Descriptor.GrandTotalAmount);

        if (_Descriptor.TotalPrepaidAmount.HasValue)
        {
            _writeOptionalAmount(_Writer, "ram", "TotalPrepaidAmount", _Descriptor.TotalPrepaidAmount.Value);
        }

        _writeOptionalAmount(_Writer, "ram", "DuePayableAmount", _Descriptor.DuePayableAmount);
        _Writer.WriteEndElement(); // !ram:SpecifiedTradeSettlementHeaderMonetarySummation

        #region InvoiceReferencedDocument
        //  17. InvoiceReferencedDocument (optional)
        foreach (var invoiceReferencedDocument in _Descriptor.GetInvoiceReferencedDocuments())
        {
            _Writer.WriteStartElement("ram", "InvoiceReferencedDocument", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", invoiceReferencedDocument.ID);
            if (invoiceReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(invoiceReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }
            _Writer.WriteEndElement(); // !ram:InvoiceReferencedDocument
            break; // only one occurrence allowed in this version!
        }
        #endregion

        //  18. ReceivableSpecifiedTradeAccountingAccount (optional), BT-19
        foreach (var accountingAccount in _Descriptor.GetReceivableSpecifiedTradeAccountingAccounts())
        {
            if (string.IsNullOrWhiteSpace(accountingAccount.TradeAccountID))
            {
                continue;
            }

            _Writer.WriteStartElement("ram", "ReceivableSpecifiedTradeAccountingAccount", ALL_PROFILES ^ Profile.Minimum);
            _Writer.WriteElementString("ram", "ID", accountingAccount.TradeAccountID); // BT-19
            if (accountingAccount.TradeAccountTypeCode.HasValue)
            {
                _Writer.WriteElementString("ram", "TypeCode", ((int)accountingAccount.TradeAccountTypeCode.Value).ToString(CultureInfo.InvariantCulture), Profile.Extended); // BT-X-290
            }
            _Writer.WriteEndElement(); // !ram:ReceivableSpecifiedTradeAccountingAccount

            // only Extended allows more than one account
            if (_Descriptor.Profile != Profile.Extended)
            {
                break;
            }
        }


        _Writer.WriteEndElement(); // !ram:ApplicableHeaderTradeSettlement

        _Writer.WriteEndElement(); // !ram:SupplyChainTradeTransaction
        #endregion

        _Writer.WriteEndElement(); // !ram:Invoice
        _Writer.WriteEndDocument();
        _Writer.Flush();

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteDocumentLevelTradeAllowanceCharge(ProfileAwareXmlTextWriter writer, AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (tradeAllowanceCharge == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "SpecifiedTradeAllowanceCharge", ALL_PROFILES ^ Profile.Minimum);
        _Writer.WriteStartElement("ram", "ChargeIndicator");
        _Writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");
        _Writer.WriteEndElement(); // !ram:ChargeIndicator

        // Not supported: SequenceNumeric, Extended

        if (tradeAllowanceCharge.ChargePercentage.HasValue)
        {
            writer.WriteStartElement("ram", "CalculationPercent"); // allowance: BT-94, charge: BT-101
            writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ChargePercentage.Value));
            writer.WriteEndElement();
        }

        if (tradeAllowanceCharge.BasisAmount.HasValue)
        {
            _Writer.WriteStartElement("ram", "BasisAmount");
            _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.BasisAmount.Value));
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("ram", "ActualAmount");
        _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ActualAmount));
        _Writer.WriteEndElement();

        if ((tradeAllowanceCharge is TradeAllowance { ReasonCode: not null } allowance))
        {
            _Writer.WriteOptionalElementString("ram", "ReasonCode", allowance.ReasonCode.EnumToString<AllowanceReasonCodes>()); // BT-98
        }
        else if ((tradeAllowanceCharge is TradeCharge { ReasonCode: not null } charge))
        {
            _Writer.WriteOptionalElementString("ram", "ReasonCode", charge.ReasonCode.EnumToString<ChargeReasonCodes>()); // BT-98
        }

        _Writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason); // BT-97

        if (tradeAllowanceCharge.Tax != null)
        {
            _Writer.WriteStartElement("ram", "CategoryTradeTax");

            if (tradeAllowanceCharge.Tax.TypeCode.HasValue)
            {
                _Writer.WriteElementString("ram", "TypeCode", tradeAllowanceCharge.Tax.TypeCode.EnumToString());
            }

            if (tradeAllowanceCharge.Tax.CategoryCode.HasValue)
            {
                _Writer.WriteElementString("ram", "CategoryCode", tradeAllowanceCharge.Tax.CategoryCode.EnumToString());
            }
                
            _Writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tradeAllowanceCharge.Tax.Percent));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteDocumentLevelTradeAllowanceCharge()


    /// <summary>
    /// Writes a quantity, the unitCode attribute is only written if a unit code is given.
    /// </summary>
    /// <param name="writer">The writer to write to</param>
    /// <param name="tagName">The element name, without prefix</param>
    /// <param name="quantity">The quantity</param>
    /// <param name="unitCode">The unit code, optional</param>
    /// <param name="isPackageUnit">
    /// The ZUGFeRD 2.0 samples use the two-letter UNTDID 7065 package codes (e.g. CT), which the library
    /// maps to the UN/ECE Rec. 21 codes with an X prefix (e.g. XCT). Those are written in their 2.0 form.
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


    private void _writeOptionalAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, int numDecimals = 2, bool forceCurrency = false, Profile profile = Profile.Unknown)
    {
        if (value.HasValue)
        {
            writer.WriteStartElement(prefix, tagName, profile);
            if (forceCurrency)
            {
                writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
            }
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
            _WriteComment(writer, options, InvoiceCommentConstants.ApplicableTradeTaxComment);
            writer.WriteStartElement("ram", "ApplicableTradeTax");

            writer.WriteStartElement("ram", "CalculatedAmount");
            writer.WriteValue(_formatDecimal(tax.TaxAmount));
            writer.WriteEndElement(); // !CalculatedAmount

            writer.WriteElementString("ram", "TypeCode", tax.TypeCode.EnumToString());

            if (_AllowsTaxExemptionReason(tax.CategoryCode))
            {
                writer.WriteOptionalElementString("ram", "ExemptionReason", tax.ExemptionReason);
            }

            writer.WriteStartElement("ram", "BasisAmount");
            writer.WriteValue(_formatDecimal(tax.BasisAmount));
            writer.WriteEndElement(); // !BasisAmount

            if (tax.LineTotalBasisAmount.HasValue && (tax.LineTotalBasisAmount.Value != 0))
            {
                writer.WriteStartElement("ram", "LineTotalBasisAmount", Profile.Extended);
                writer.WriteValue(_formatDecimal(tax.LineTotalBasisAmount));
                writer.WriteEndElement();
            }
            if (tax.AllowanceChargeBasisAmount.HasValue && (tax.AllowanceChargeBasisAmount.Value != 0))
            {
                writer.WriteStartElement("ram", "AllowanceChargeBasisAmount", Profile.Extended);
                writer.WriteValue(_formatDecimal(tax.AllowanceChargeBasisAmount));
                writer.WriteEndElement(); // !AllowanceChargeBasisAmount
            }

            if (tax.CategoryCode.HasValue)
            {
                writer.WriteElementString("ram", "CategoryCode", tax.CategoryCode.EnumToString());
            }

            if (tax.ExemptionReasonCode.HasValue && _AllowsTaxExemptionReason(tax.CategoryCode))
            {
                writer.WriteElementString("ram", "ExemptionReasonCode", tax.ExemptionReasonCode?.EnumToString());
            }

            if (tax.TaxPointDate.HasValue)
            {
                _Writer.WriteStartElement("ram", "TaxPointDate", PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG); // not part of zugferd2p0_basicwl_minimum.xsd
                _Writer.WriteStartElement("udt", "DateString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(tax.TaxPointDate.Value));
                _Writer.WriteEndElement(); // !udt:DateString
                _Writer.WriteEndElement(); // !TaxPointDate
            }
            else if (tax.DueDateTypeCode.HasValue) // TaxPointDate and DueDateTypeCode are mutually exclusive
            {
                _Writer.WriteElementString("ram", "DueDateTypeCode", tax.DueDateTypeCode?.EnumToString());
            }

            writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tax.Percent));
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


    private void _writeOptionalParty(ProfileAwareXmlTextWriter writer, string prefix, string partyTag, Party party, Contact contact = null, ElectronicAddress electronicAddress = null, List<TaxRegistration> taxRegistrations = null)
    {
        if (party != null)
        {
            writer.WriteStartElement(prefix, partyTag);

            if ((party.ID != null) && !string.IsNullOrWhiteSpace(party.ID.ID))
            {
                if (party.ID.SchemeID.HasValue)
                {
                    writer.WriteStartElement("ram", "ID");
                    writer.WriteAttributeString("schemeID", party.ID.SchemeID.Value.EnumToString());
                    writer.WriteValue(party.ID.ID);
                    writer.WriteEndElement();
                }
                else
                {
                    writer.WriteElementString("ram", "ID", party.ID.ID);
                }
            }

            if ((party.GlobalID != null) && !string.IsNullOrWhiteSpace(party.GlobalID.ID) && party.GlobalID.SchemeID.HasValue)
            {
                writer.WriteStartElement("ram", "GlobalID");
                writer.WriteAttributeString("schemeID", party.GlobalID.SchemeID.Value.EnumToString());
                writer.WriteValue(party.GlobalID.ID);
                writer.WriteEndElement();
            }
            writer.WriteOptionalElementString("ram", "Name", party.Name);
            writer.WriteOptionalElementString("ram", "Description", party.Description, PROFILE_COMFORT_EXTENDED_XRECHNUNG); // BT-33
            _writeOptionalContact(writer, "ram", "DefinedTradeContact", contact);

            writer.WriteStartElement("ram", "PostalTradeAddress");
            writer.WriteOptionalElementString("ram", "PostcodeCode", party.Postcode);
            var lineOneValue = !string.IsNullOrWhiteSpace(party.Street2) ? party.Street2 : (!string.IsNullOrWhiteSpace(party.ContactName) ? party.ContactName : party.Street);
            var lineTwoValue = (!string.IsNullOrWhiteSpace(party.Street2) || !string.IsNullOrWhiteSpace(party.ContactName)) ? party.Street : null;
            writer.WriteOptionalElementString("ram", "LineOne", lineOneValue);
            writer.WriteOptionalElementString("ram", "LineTwo", lineTwoValue);

            writer.WriteOptionalElementString("ram", "LineThree", party.AddressLine3); // BT-163

            writer.WriteOptionalElementString("ram", "CityName", party.City);

            if (party.Country.HasValue)
            {
                writer.WriteElementString("ram", "CountryID", party.Country.Value.EnumToString());
            }

            writer.WriteOptionalElementString("ram", "CountrySubDivisionName", party.CountrySubdivisionName); // BT-79
            writer.WriteEndElement(); // !PostalTradeAddress

            if (!string.IsNullOrWhiteSpace(electronicAddress?.Address))
            {
                // BT-34, BT-49: not part of the MINIMUM profile
                writer.WriteStartElement("ram", "URIUniversalCommunication", ALL_PROFILES ^ Profile.Minimum);
                writer.WriteStartElement("ram", "URIID");
                writer.WriteAttributeString("schemeID", electronicAddress.ElectronicAddressSchemeID.EnumToString());
                writer.WriteValue(electronicAddress.Address);
                writer.WriteEndElement(); // !ram:URIID
                writer.WriteEndElement(); // !ram:URIUniversalCommunication
            }

            if (taxRegistrations != null)
            {
                foreach (var registration in taxRegistrations)
                {
                    if (!string.IsNullOrWhiteSpace(registration.No))
                    {
                        writer.WriteStartElement("ram", "SpecifiedTaxRegistration");
                        writer.WriteStartElement("ram", "ID");
                        if (registration.SchemeID != TaxRegistrationSchemeID.Unknown) // schemeID is optional, there is no code for Unknown
                        {
                            writer.WriteAttributeString("schemeID", registration.SchemeID.EnumToString());
                        }
                        writer.WriteValue(registration.No);
                        writer.WriteEndElement();
                        writer.WriteEndElement();
                    }
                }
            }
            writer.WriteEndElement(); // !*TradeParty
        }
    } // !_writeOptionalParty()


    private static void _writeOptionalContact(ProfileAwareXmlTextWriter writer, string prefix, string contactTag, Contact contact)
    {
        if (contact != null)
        {
            writer.WriteStartElement(prefix, contactTag, PROFILE_BASIC_COMFORT_EXTENDED_XRECHNUNG);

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


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        // unknown codes (e.g. read from an invoice with an unsupported currency) cannot be written
        if (!UnknownCodeValidator.Validate(descriptor, throwExceptions))
        {
            return false;
        }

        // check tax types, only extended profile allows tax types other than vat
        if (descriptor.Profile != Profile.Extended && !descriptor.GetTradeLineItems().All(l => !l.TaxType.HasValue || l.TaxType.Equals(TaxTypes.VAT)))
        {
            if (throwExceptions) { throw new UnsupportedException("Tax types other than VAT only possible with extended profile."); }
            return false;
        }

        return true;
    } // !Validate()
}
