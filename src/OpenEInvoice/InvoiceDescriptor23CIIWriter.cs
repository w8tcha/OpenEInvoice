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


namespace OpenEInvoice;

internal class InvoiceDescriptor23CIIWriter : IInvoiceDescriptorWriter
{        
    private ProfileAwareXmlTextWriter _Writer;
    private InvoiceDescriptor _Descriptor;

    /// <summary>
    /// Profile used for filtering the written elements. EReporting has no own element set,
    /// it is written with the elements of the Minimum profile.
    /// </summary>
    private Profile _EffectiveProfile;


    private readonly Profile PROFILE_COMFORT_EXTENDED_XRECHNUNG = Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;
    private readonly Profile ALL_PROFILES = Profile.Minimum | Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;



    internal InvoiceDescriptor23CIIWriter()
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
    } // !InvoiceDescriptor23CIIWriter()


    /// <summary>
    /// Saves the given invoice to the given stream.
    /// Make sure that the stream is open and writeable. Otherwise, an IllegalStreamException will be thrown.
    /// </summary>
    /// <param name="descriptor">The invoice object that should be saved</param>
    /// <param name="stream">The target stream for saving the invoice</param>
    /// <param name="format">Format of the target file</param>
    /// <param name="options">Optional `InvoiceFormatOptions` for custom formatting of invoice file</param>
    /// <remarks>BR-53: BT-6 and BT-111 use the same output condition.</remarks>
    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        long streamPosition = stream.Position;

        _Descriptor = descriptor;
        // a national CIUS is written like the EN 16931 profile, only the specification identifier differs
        _EffectiveProfile = descriptor.Profile == Profile.EReporting ? Profile.Minimum
            : descriptor.Profile.IsNationalCius() ? Profile.Comfort
            : descriptor.Profile;
        _validateAdvancePayments();
        _Writer = new ProfileAwareXmlTextWriter(stream, _EffectiveProfile, options?.AutomaticallyCleanInvalidCharacters ?? false);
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

        #region ExchangedDocumentContext
        //Process control
        _Writer.WriteStartElement("rsm", "ExchangedDocumentContext");
        if (_Descriptor.IsTest)
        {
            _Writer.WriteStartElement("ram", "TestIndicator", Profile.Extended);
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
        //Grouping of the guideline (application recommendation) information
        _Writer.WriteElementString("ram", "ID", _Descriptor.Profile.EnumToString(ZUGFeRDVersion.Version23));
        _Writer.WriteEndElement(); // !ram:GuidelineSpecifiedDocumentContextParameter
        _Writer.WriteEndElement(); // !rsm:ExchangedDocumentContext
        #endregion

        #region ExchangedDocument
        //Grouping of the properties that concern the entire document.
        _Writer.WriteStartElement("rsm", "ExchangedDocument");
        _Writer.WriteElementString("ram", "ID", _Descriptor.InvoiceNo); //Invoice number
        _Writer.WriteOptionalElementString("ram", "Name", _Descriptor.Name, Profile.Extended); //Document type (free text), ISO 15000-5:2014, Annex B
        _Writer.WriteElementString("ram", "TypeCode",
            $"{_Descriptor.Type.EnumToString<InvoiceType>()}"); //Invoice type code

        if (_Descriptor.InvoiceDate.HasValue)
        {
            _Writer.WriteStartElement("ram", "IssueDateTime");
            _Writer.WriteStartElement("udt", "DateTimeString");  //Invoice date
            _Writer.WriteAttributeString("format", "102");
            _Writer.WriteValue(_formatDate(_Descriptor.InvoiceDate.Value));
            _Writer.WriteEndElement(); // !udt:DateTimeString
            _Writer.WriteEndElement(); // !IssueDateTime
        }

        // Not supported: CopyIndicator (BT-X-3) and LanguageID (BT-X-4), Extended

        _writeNotes(_Writer, _Descriptor.Notes, ALL_PROFILES ^ Profile.Minimum); // BG-1, BT-X-5, BT-22, BT-21

        // Not supported: EffectiveSpecifiedPeriod (BT-X-6), Extended

        _Writer.WriteEndElement(); // !rsm:ExchangedDocument
        #endregion

        #region SupplyChainTradeTransaction
        //Grouping of the information on the business transaction
        _Writer.WriteStartElement("rsm", "SupplyChainTradeTransaction");

        #region IncludedSupplyChainTradeLineItem            
        foreach (TradeLineItem tradeLineItem in _Descriptor.GetTradeLineItems())
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.IncludedSupplyChainTradeLineItemComment);
            _Writer.WriteStartElement("ram", "IncludedSupplyChainTradeLineItem");

            #region AssociatedDocumentLineDocument
            //Grouping of general invoice line information
            if (tradeLineItem.AssociatedDocument != null)
            {
                _Writer.WriteStartElement("ram", "AssociatedDocumentLineDocument", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                // Invoice line identifier, BT-126
                if (!string.IsNullOrWhiteSpace(tradeLineItem.AssociatedDocument.LineID))
                {
                    _Writer.WriteElementString("ram", "LineID", tradeLineItem.AssociatedDocument.LineID);
                }
                // ID of the parent line, BT-X-304, Extended
                // It is necessary that Parent Line Id be written directly under LineId
                if (!string.IsNullOrWhiteSpace(tradeLineItem.AssociatedDocument.ParentLineID))
                {
                    _Writer.WriteElementString("ram", "ParentLineID", tradeLineItem.AssociatedDocument.ParentLineID, Profile.Extended);
                }
                // Invoice line type (code), BT-X-7, Extended
                if (tradeLineItem.AssociatedDocument.LineStatusCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "LineStatusCode", tradeLineItem.AssociatedDocument.LineStatusCode.EnumToString<LineStatusCodes>(), Profile.Extended);
                }
                // Invoice line subtype, BT-X-8, Extended
                if (tradeLineItem.AssociatedDocument.LineStatusReasonCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "LineStatusReasonCode", tradeLineItem.AssociatedDocument.LineStatusReasonCode.EnumToString<LineStatusReasonCodes>(), Profile.Extended);
                }
                _writeNotes(_Writer, tradeLineItem.AssociatedDocument.Notes, ALL_PROFILES ^ Profile.Minimum ^ Profile.BasicWL);
                _Writer.WriteEndElement(); // ram:AssociatedDocumentLineDocument(Basic|Comfort|Extended|XRechnung)
            }
            #endregion

            // is this a comment?
            bool isCommentItem = false;
            if ((tradeLineItem.AssociatedDocument?.Notes.Count > 0) && (tradeLineItem.BilledQuantity == 0) && (string.IsNullOrWhiteSpace(tradeLineItem.Description)))
            {
                isCommentItem = true;
            }

            #region SpecifiedTradeProduct
            //A group of business terms providing information on the goods and services invoiced
            _Writer.WriteStartElement("ram", "SpecifiedTradeProduct", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            if (tradeLineItem.GlobalID?.SchemeID != null && !string.IsNullOrWhiteSpace(tradeLineItem.GlobalID.ID))
            {
                _writeElementWithAttribute(_Writer, "ram", "GlobalID", "schemeID", tradeLineItem.GlobalID.SchemeID.Value.EnumToString(), tradeLineItem.GlobalID.ID, Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            }

            _Writer.WriteOptionalElementString("ram", "SellerAssignedID", tradeLineItem.SellerAssignedID, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteOptionalElementString("ram", "BuyerAssignedID", tradeLineItem.BuyerAssignedID, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteOptionalElementString("ram", "IndustryAssignedID", tradeLineItem.IndustryAssignedID, Profile.Extended); // BT-X-532, Industry assigned product identifier
            _Writer.WriteOptionalElementString("ram", "ModelID", tradeLineItem.ModelID, Profile.Extended); // BT-X-533, Model identifier of the item

            // BT-153
            _Writer.WriteOptionalElementString("ram", "Name", tradeLineItem.Name, Profile.Basic | Profile.Comfort | Profile.Extended);
            _Writer.WriteOptionalElementString("ram", "Name", isCommentItem ? "TEXT" : tradeLineItem.Name, Profile.XRechnung1 | Profile.XRechnung); // XRechnung requires an item name (BR-25)

            _Writer.WriteOptionalElementString("ram", "Description", tradeLineItem.Description, PROFILE_COMFORT_EXTENDED_XRECHNUNG);

            // the schema allows several BatchIDs, the model holds one
            _Writer.WriteOptionalElementString("ram", "BatchID", tradeLineItem.BatchID, Profile.Extended); // BT-X-534, Batch (lot) identifier of the item
            _Writer.WriteOptionalElementString("ram", "BrandName", tradeLineItem.BrandName, Profile.Extended); // BT-X-535, Brand name of the item
            _Writer.WriteOptionalElementString("ram", "ModelName", tradeLineItem.ModelName, Profile.Extended); // BT-X-536, Model name of the item

            // BG-32, Item attributes
            if (tradeLineItem.ApplicableProductCharacteristics?.Count > 0)
            {
                foreach (var productCharacteristic in tradeLineItem.ApplicableProductCharacteristics)
                {
                    // outside Extended, item attribute name (BT-160) and value (BT-161) are both mandatory
                    if (descriptor.Profile != Profile.Extended
                        && (string.IsNullOrWhiteSpace(productCharacteristic.Description) || string.IsNullOrWhiteSpace(productCharacteristic.Value)))
                    {
                        continue;
                    }

                    _Writer.WriteStartElement("ram", "ApplicableProductCharacteristic", PROFILE_COMFORT_EXTENDED_XRECHNUNG); // BG-32, not in Basic
                    if (!string.IsNullOrWhiteSpace(productCharacteristic.TypeCode))
                    {
                        if (string.IsNullOrWhiteSpace(productCharacteristic.TypeCodeListID))
                        {
                            _Writer.WriteElementString("ram", "TypeCode", productCharacteristic.TypeCode, Profile.Extended); // BT-X-11
                        }
                        else
                        {
                            _writeElementWithAttribute(_Writer, "ram", "TypeCode", "listID", productCharacteristic.TypeCodeListID, productCharacteristic.TypeCode, Profile.Extended); // BT-X-11, BT-X-11-1
                        }
                    }
                    _Writer.WriteOptionalElementString("ram", "Description", productCharacteristic.Description);
                    if (productCharacteristic.ValueMeasure.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "ValueMeasure", "unitCode", productCharacteristic.ValueMeasureUnitCode.EnumToString(), _formatDecimal(productCharacteristic.ValueMeasure.Value, 4), Profile.Extended); // BT-X-12, BT-X-12-0
                    }
                    _Writer.WriteOptionalElementString("ram", "Value", productCharacteristic.Value); // BT-161
                    _Writer.WriteEndElement(); // !ram:ApplicableProductCharacteristic
                }
            }

            foreach (var designatedProductClassification in tradeLineItem.GetDesignatedProductClassifications())
            {
                if (designatedProductClassification.ListID == default)
                {
                    continue;
                }

                _Writer.WriteStartElement("ram", "DesignatedProductClassification", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                _Writer.WriteStartElement("ram", "ClassCode");
                _Writer.WriteAttributeString("listID", designatedProductClassification.ListID.EnumToString());

                if (!string.IsNullOrWhiteSpace(designatedProductClassification.ListVersionID))
                {
                    _Writer.WriteAttributeString("listVersionID", designatedProductClassification.ListVersionID);
                }

                _Writer.WriteValue(designatedProductClassification.ClassCode);
                _Writer.WriteEndElement(); // !ram::ClassCode
                _Writer.WriteOptionalElementString("ram", "ClassName", designatedProductClassification.ClassName);
                _Writer.WriteEndElement(); // !ram:DesignatedProductClassification
            }

            // Not supported: IndividualTradeProductInstance (BG-X-84), Extended

            // BT-159, Details on the product origin
            if (tradeLineItem.OriginTradeCountry != null)
            {
                _Writer.WriteStartElement("ram", "OriginTradeCountry", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                _Writer.WriteElementString("ram", "ID", tradeLineItem.OriginTradeCountry.ToString());
                _Writer.WriteEndElement(); // !ram:OriginTradeCountry
            }

            // BG-X-93, manufacturer of the item (Factur-X 1.09+ / ZUGFeRD 2.5+)
            if (tradeLineItem.Manufacturer != null)
            {
                _writeOptionalParty(_Writer, PartyTypes.ManufacturerTradeParty, tradeLineItem.Manufacturer, Profile.Extended,
                    tradeLineItem.ManufacturerContact, tradeLineItem.ManufacturerElectronicAddress, tradeLineItem.ManufacturerTaxRegistrations);
            }

            if ((descriptor.Profile == Profile.Extended) && (tradeLineItem.IncludedReferencedProducts?.Count > 0)) // BG-X-1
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
                    _Writer.WriteOptionalElementString("ram", "IndustryAssignedID", includedItem.IndustryAssignedID); 
                    _Writer.WriteOptionalElementString("ram", "Name", includedItem.Name); // BT-X-18
                    _Writer.WriteOptionalElementString("ram", "Description", includedItem.Description);
                        
                    if (includedItem.UnitQuantity.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "UnitQuantity", "unitCode", includedItem.UnitCode.Value.EnumToString(), _formatDecimal(includedItem.UnitQuantity, 4));
                    }
                    _Writer.WriteEndElement(); // !ram:IncludedReferencedProduct
                }
            }

            _Writer.WriteEndElement(); // !ram:SpecifiedTradeProduct(Basic|Comfort|Extended|XRechnung)
            #endregion

            // Factur-X 1.10 / ZUGFeRD 2.6: in Extended, a GROUP or INFORMATION line may come without quantity and net price
            bool isNonDetailLineWithoutQuantity = descriptor.Profile == Profile.Extended
                && tradeLineItem.AssociatedDocument?.LineStatusReasonCode is LineStatusReasonCodes.GROUP or LineStatusReasonCodes.INFORMATION
                && !tradeLineItem.UnitCode.HasValue
                && tradeLineItem.BilledQuantity == 0m;

            #region SpecifiedLineTradeAgreement (Basic, Comfort, Extended, XRechnung)
            //A group of business terms providing information on the price of the goods and services invoiced on the invoice line

            if (_EffectiveProfile.In(Profile.Basic, Profile.Comfort, Profile.Extended, Profile.XRechnung, Profile.XRechnung1))
            {
                _Writer.WriteStartElement("ram", "SpecifiedLineTradeAgreement", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

                #region SellerOrderReferencedDocument (Extended)
                if (tradeLineItem.SellerOrderReferencedDocument != null &&
                    !string.IsNullOrWhiteSpace(tradeLineItem.SellerOrderReferencedDocument.ID))
                {
                    _Writer.WriteStartElement("ram", "SellerOrderReferencedDocument", Profile.Extended);
                    _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.SellerOrderReferencedDocument.ID);

                    if (tradeLineItem.SellerOrderReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                        _Writer.WriteStartElement("qdt", "DateTimeString");
                        _Writer.WriteAttributeString("format", "102");
                        _Writer.WriteValue(_formatDate(tradeLineItem.SellerOrderReferencedDocument.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !qdt:DateTimeString
                        _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                    }

                    _Writer.WriteEndElement(); // !ram:SellerOrderReferencedDocument
                }
                #endregion

                #region BuyerOrderReferencedDocument (Comfort, Extended, XRechnung)
                // Details of the associated order
                bool hasLineID = !string.IsNullOrWhiteSpace(tradeLineItem.BuyerOrderReferencedDocument?.LineID);
                bool hasIssuerAssignedID = !string.IsNullOrWhiteSpace(tradeLineItem.BuyerOrderReferencedDocument?.ID);
                bool hasIssueDateTime = tradeLineItem.BuyerOrderReferencedDocument?.IssueDateTime != null;

                if (tradeLineItem.BuyerOrderReferencedDocument != null &&
                    (((descriptor.Profile != Profile.Extended) && hasLineID) ||
                     ((descriptor.Profile == Profile.Extended) && (hasLineID || hasIssuerAssignedID || hasIssueDateTime))))
                {
                    _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument", PROFILE_COMFORT_EXTENDED_XRECHNUNG);

                    //Order number
                    _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.BuyerOrderReferencedDocument.ID, Profile.Extended);

                    // reference to the order position
                    _Writer.WriteOptionalElementString("ram", "LineID", tradeLineItem.BuyerOrderReferencedDocument.LineID);

                    if (tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                        _Writer.WriteStartElement("qdt", "DateTimeString");
                        _Writer.WriteAttributeString("format", "102");
                        _Writer.WriteValue(_formatDate(tradeLineItem.BuyerOrderReferencedDocument.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !qdt:DateTimeString
                        _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                    }

                    _Writer.WriteEndElement(); // !ram:BuyerOrderReferencedDocument
                }
                #endregion

                #region ContractReferencedDocument
                //Details of the associated contract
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
                #endregion

                #region AdditionalReferencedDocument (Extended)

                //Details of an additional document reference
                foreach (AdditionalReferencedDocument document in tradeLineItem.AdditionalReferencedDocuments.Where(x => x.TypeCode != AdditionalReferencedDocumentTypeCode.InvoiceDataSheet || _isLineAgreementInvoiceDataSheet(x)))
                {
                    _writeAdditionalReferencedDocument(document, Profile.Extended, "BG-X-3");
                } // !foreach(document)
                #endregion

                #region GrossPriceProductTradePrice (Comfort, Extended, XRechnung)
                bool needToWriteGrossUnitPrice = false;
                // Only Extended allows several price allowances and price charges. EN 16931 knows a single item
                // price discount (BT-147), so the other profiles get the first price allowance only.
                List<AbstractTradeAllowanceCharge> priceAllowanceCharges = descriptor.Profile == Profile.Extended
                    ? [.. tradeLineItem.GetTradeAllowanceCharges()]
                    : [.. tradeLineItem.GetTradeAllowances().Take(1).Cast<AbstractTradeAllowanceCharge>()];
                bool hasGrossUnitPrice = tradeLineItem.GrossUnitPrice.HasValue;
                bool hasAllowanceCharges = priceAllowanceCharges.Count > 0;

                if (descriptor.Profile == Profile.XRechnung)
                {
                    // PEPPOL-EN16931-R046 (XRechnung schematron since v2.0.0 / XRechnung 3.0) requires
                    // net price = gross price - price allowance whenever a gross price is given. Without a
                    // price allowance the assertion cannot hold, so the gross price is only written together
                    // with allowances. The rule is not part of EN16931 (Comfort) or older XRechnung versions.
                    needToWriteGrossUnitPrice = hasGrossUnitPrice && hasAllowanceCharges;
                }
                else
                {
                    // For other profiles, the gross price is sufficient.
                    // ChargeAmount (BT-148) is mandatory within GrossPriceProductTradePrice, so price
                    // allowances/charges cannot be written without a gross price.
                    needToWriteGrossUnitPrice = hasGrossUnitPrice;
                }

                if (needToWriteGrossUnitPrice)
                {
                    _Writer.WriteStartElement("ram", "GrossPriceProductTradePrice", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                    _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.GrossUnitPrice, 2, 4);   // BT-148

                    // BR-TMP-3 (XRechnung schematron 2.5.0+): BT-149/BT-150 in the gross price must equal the
                    // values in the net price. EN 16931 knows only one item price base quantity, so XRechnung
                    // writes the net base quantity on both paths when one is given.
                    decimal? grossBasisQuantity = descriptor.Profile == Profile.XRechnung && tradeLineItem.NetQuantity.HasValue
                        ? tradeLineItem.NetQuantity
                        : tradeLineItem.GrossQuantity;
                    if (grossBasisQuantity.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(grossBasisQuantity.Value, 4)); // BT-149, BT-150
                    }

                    foreach (AbstractTradeAllowanceCharge tradeAllowanceCharge in priceAllowanceCharges) // BT-147
                    {
                        _WriteItemLevelAppliedTradeAllowanceCharge(_Writer, tradeAllowanceCharge);
                    }

                    _writeOptionalIncludedTradeTax(tradeLineItem.GrossUnitPriceIncludingVAT, tradeLineItem.TaxType); // BT-X-621

                    _Writer.WriteEndElement(); // ram:GrossPriceProductTradePrice(Comfort|Extended|XRechnung)
                }

                // BT-X-617, informative gross prices like the old or the new price (Factur-X 1.10 / ZUGFeRD 2.6)
                foreach (ItemPrice additionalGrossPrice in tradeLineItem.AdditionalGrossPrices)
                {
                    _writeAdditionalItemPrice("GrossPriceProductTradePrice", additionalGrossPrice, tradeLineItem);
                }
                #endregion // !GrossPriceProductTradePrice(Comfort|Extended|XRechnung)

                #region NetPriceProductTradePrice
                //The net price includes all allowances and charges, but not the VAT.
                _WriteComment(_Writer, options, InvoiceCommentConstants.NetPriceProductTradePriceComment);
                if (!isNonDetailLineWithoutQuantity || tradeLineItem.NetUnitPrice != 0m || tradeLineItem.NetQuantity.HasValue || tradeLineItem.NetUnitPriceIncludingVAT.HasValue)
                {
                    _Writer.WriteStartElement("ram", "NetPriceProductTradePrice", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                    _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.NetUnitPrice, 2, 4); // BT-146

                    if (tradeLineItem.NetQuantity.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.NetQuantity.Value, 4));
                    }

                    _writeOptionalIncludedTradeTax(tradeLineItem.NetUnitPriceIncludingVAT, tradeLineItem.TaxType); // BT-X-619
                    _Writer.WriteEndElement(); // ram:NetPriceProductTradePrice(Basic|Comfort|Extended|XRechnung)
                }

                // BT-X-618, informative net prices like the old or the new price (Factur-X 1.10 / ZUGFeRD 2.6)
                foreach (ItemPrice additionalNetPrice in tradeLineItem.AdditionalNetPrices)
                {
                    _writeAdditionalItemPrice("NetPriceProductTradePrice", additionalNetPrice, tradeLineItem);
                }
                #endregion // !NetPriceProductTradePrice(Basic|Comfort|Extended|XRechnung)

                // BG-X-90, seller of this line
                if (tradeLineItem.ItemSeller != null)
                {
                    _writeOptionalParty(_Writer, PartyTypes.ItemSellerTradeParty, tradeLineItem.ItemSeller, Profile.Extended,
                        tradeLineItem.ItemSellerContact, tradeLineItem.ItemSellerElectronicAddress, tradeLineItem.ItemSellerTaxRegistrations);
                }

                // BG-X-5, orders of the final customer (Extended)
                foreach (UltimateCustomerOrderReferencedDocument ultimateCustomerOrder in tradeLineItem.GetUltimateCustomerOrderReferencedDocuments())
                {
                    _writeUltimateCustomerOrderReferencedDocument(ultimateCustomerOrder, true); // BT-X-43, BT-X-44, BT-X-45
                }

                // BT-X-623-00, item effective net price (Factur-X 1.10 / ZUGFeRD 2.6)
                if (tradeLineItem.EffectiveNetUnitPrice.HasValue)
                {
                    _Writer.WriteStartElement("ram", "EffectiveNetProductTradePrice", Profile.Extended);
                    _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", tradeLineItem.EffectiveNetUnitPrice, 2, 4); // BT-X-623
                    if (tradeLineItem.EffectiveNetQuantity.HasValue)
                    {
                        _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.EffectiveNetQuantity.Value, 4)); // BT-X-624
                    }
                    _Writer.WriteEndElement(); // !ram:EffectiveNetProductTradePrice
                }
                _Writer.WriteEndElement(); // ram:SpecifiedLineTradeAgreement
            }
            #endregion

            #region SpecifiedLineTradeDelivery (Basic, Comfort, Extended)
            _Writer.WriteStartElement("ram", "SpecifiedLineTradeDelivery", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            if (!isNonDetailLineWithoutQuantity)
            {
                _writeElementWithAttribute(_Writer, "ram", "BilledQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(tradeLineItem.BilledQuantity, 4));
            }
            if (tradeLineItem.ChargeFreeQuantity.HasValue)
            {
                _writeElementWithAttribute(_Writer, "ram", "ChargeFreeQuantity", "unitCode", tradeLineItem.ChargeFreeUnitCode.EnumToString(), _formatDecimal(tradeLineItem.ChargeFreeQuantity, 4), Profile.Extended);
            }
            if (tradeLineItem.PackageQuantity.HasValue)
            {
                _writeElementWithAttribute(_Writer, "ram", "PackageQuantity", "unitCode", tradeLineItem.PackageUnitCode.EnumToString(), _formatDecimal(tradeLineItem.PackageQuantity, 4), Profile.Extended);
            }
            if (tradeLineItem.ShipTo != null)
            {
                _writeOptionalParty(_Writer, PartyTypes.ShipToTradeParty, tradeLineItem.ShipTo, Profile.Extended);
            }

            if (tradeLineItem.UltimateShipTo != null)
            {
                _writeOptionalParty(_Writer, PartyTypes.UltimateShipToTradeParty, tradeLineItem.UltimateShipTo, Profile.Extended);
            }

            if (tradeLineItem.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteStartElement("ram", "ActualDeliverySupplyChainEvent", Profile.Extended); // Delivery date in line item level should only be added in the extended profile. 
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
                _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument", Profile.Extended); // this violates CII-SR-175 for XRechnung 3
                _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", tradeLineItem.DeliveryNoteReferencedDocument.ID);

                // reference to the delivery note item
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
            #endregion

            #region SpecifiedLineTradeSettlement
            _Writer.WriteStartElement("ram", "SpecifiedLineTradeSettlement", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

            #region ApplicableTradeTax
            // in Extended, the tax of a GROUP or INFORMATION line is optional (minOccurs 0); a line read without one stays without one
            bool isNonDetailLineWithoutTax = descriptor.Profile == Profile.Extended
                && tradeLineItem.AssociatedDocument?.LineStatusReasonCode is LineStatusReasonCodes.GROUP or LineStatusReasonCodes.INFORMATION
                && !tradeLineItem.TaxType.HasValue
                && !tradeLineItem.TaxCategoryCode.HasValue
                && !tradeLineItem.TaxExemptionReasonCode.HasValue
                && string.IsNullOrWhiteSpace(tradeLineItem.TaxExemptionReason);
            if (!isNonDetailLineWithoutTax)
            {
                _Writer.WriteStartElement("ram", "ApplicableTradeTax", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung); // BG-30

                // the tax type is mandatory in CII (BR-CO-04); EN 16931 only knows VAT
                _Writer.WriteElementString("ram", "TypeCode", (tradeLineItem.TaxType ?? TaxTypes.VAT).EnumToString()); // BT-151-0

                _Writer.WriteOptionalElementString("ram", "ExemptionReason", tradeLineItem.TaxExemptionReason, Profile.Extended); // BT-X-96

                if (tradeLineItem.TaxCategoryCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "CategoryCode", tradeLineItem.TaxCategoryCode.EnumToString()); // BT-151
                }

                if (tradeLineItem.TaxExemptionReasonCode.HasValue)
                {
                    _Writer.WriteOptionalElementString("ram", "ExemptionReasonCode", tradeLineItem.TaxExemptionReasonCode?.EnumToString(), Profile.Extended); // BT-X-97
                }

                if (tradeLineItem.TaxCategoryCode.HasValue && (tradeLineItem.TaxCategoryCode.Value != TaxCategoryCodes.O)) // required so that the validation succeeds
                {
                    _Writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tradeLineItem.TaxPercent)); // BT-152
                }

                _Writer.WriteEndElement(); // !ram:ApplicableTradeTax(Basic|Comfort|Extended|XRechnung)
            }
            #endregion // !ApplicableTradeTax(Basic|Comfort|Extended|XRechnung)

            #region BillingSpecifiedPeriod
            if (tradeLineItem.BillingPeriodStart.HasValue || tradeLineItem.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", ALL_PROFILES ^ Profile.Minimum);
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
            #endregion

            #region SpecifiedTradeAllowanceCharge (Basic, Comfort, Extended, XRechnung)
            //Allowances on invoice line level (Basic, Comfort, Extended, XRechnung)
            if (_EffectiveProfile.In(Profile.Basic, Profile.Comfort, Profile.Extended, Profile.XRechnung1, Profile.XRechnung))
            {
                foreach (TradeAllowance specifiedTradeAllowance in tradeLineItem.GetSpecifiedTradeAllowances()) // BG-28
                {
                    _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeAllowance);
                }

                foreach (TradeCharge specifiedTradeCharge in tradeLineItem.GetSpecifiedTradeCharges()) // BG-28
                {
                    _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeCharge);
                }
            }
            #endregion

            #region SpecifiedTradeSettlementLineMonetarySummation (Basic, Comfort, Extended)
            //Details on invoice line totals
            _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementLineMonetarySummationComment);
            _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementLineMonetarySummation");
            decimal lineTotalAmount = 0m;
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

            _Writer.WriteStartElement("ram", "LineTotalAmount", Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
            _Writer.WriteValue(_formatDecimal(lineTotalAmount));
            _Writer.WriteEndElement(); // !ram:LineTotalAmount

            // Total amount of the invoice line allowances and charges; Extended only, not used in EN 16931.
            _writeOptionalAmount(_Writer, "ram", "TotalAllowanceChargeAmount", tradeLineItem.TotalAllowanceChargeAmount, 2, false, Profile.Extended);
            _Writer.WriteEndElement(); // ram:SpecifiedTradeSettlementMonetarySummation
            #endregion

            #region InvoiceReferencedDocument
            // BG-X-48, preceding invoices on line level (Extended)
            foreach (InvoiceReferencedDocument invoiceReferencedDocument in tradeLineItem.GetInvoiceReferencedDocuments())
            {
                _Writer.WriteStartElement("ram", "InvoiceReferencedDocument", Profile.Extended);
                _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", invoiceReferencedDocument.ID); // BT-X-331
                _Writer.WriteOptionalElementString("ram", "LineID", invoiceReferencedDocument.LineID); // BT-X-540
                if (invoiceReferencedDocument.TypeCode.HasValue)
                {
                    _Writer.WriteElementString("ram", "TypeCode", invoiceReferencedDocument.TypeCode.EnumToString()); // BT-X-332
                }
                if (invoiceReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                    _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(invoiceReferencedDocument.IssueDateTime.Value)); // BT-X-333
                    _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                }
                _Writer.WriteEndElement(); // !ram:InvoiceReferencedDocument
            }
            #endregion

            #region AdditionalReferencedDocument
            //Object identifier on invoice line level, BT-128-00
            if (tradeLineItem.GetAdditionalReferencedDocuments().Count > 0)
            {
                foreach (var document in tradeLineItem.GetAdditionalReferencedDocuments()
                             .Where(x => x.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet && !_isLineAgreementInvoiceDataSheet(x)))  // PEPPOL-EN16931-R101: Element Document reference can only be used for Invoice line object
                {
                    if (string.IsNullOrWhiteSpace(document.ID))
                    {
                        continue;
                    }

                    _writeAdditionalReferencedDocument(document, PROFILE_COMFORT_EXTENDED_XRECHNUNG, "BT-128-00");
                    // only Extended allows multiple entries
                    if (_Descriptor.Profile != Profile.Extended)
                    {
                        break;
                    }
                }
            }
            #endregion

            #region ReceivableSpecifiedTradeAccountingAccount
            // Details on the accounting reference, BT-133-00
            if (tradeLineItem.ReceivableSpecifiedTradeAccountingAccounts?.Count > 0)
            {
                foreach (var traceAccountingAccount in tradeLineItem.ReceivableSpecifiedTradeAccountingAccounts)
                {
                    if (string.IsNullOrWhiteSpace(traceAccountingAccount.TradeAccountID))
                    {
                        continue;
                    }

                    _Writer.WriteStartElement("ram", "ReceivableSpecifiedTradeAccountingAccount", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                    _Writer.WriteStartElement("ram", "ID");
                    _Writer.WriteValue(traceAccountingAccount.TradeAccountID); // BT-133
                    _Writer.WriteEndElement(); // !ram:ID

                    if (traceAccountingAccount.TradeAccountTypeCode.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "TypeCode", Profile.Extended);
                        _Writer.WriteValue(((int)traceAccountingAccount.TradeAccountTypeCode.Value).ToString()); // BT-X-99
                        _Writer.WriteEndElement(); // !ram:TypeCode
                    }

                    _Writer.WriteEndElement(); // !ram:ReceivableSpecifiedTradeAccountingAccount

                    // Only Extended allows multiple accounts per line item, otherwise break
                    if (descriptor.Profile != Profile.Extended)
                    {
                        break;
                    }
                }
            }
            #endregion

            _Writer.WriteEndElement(); // !ram:SpecifiedLineTradeSettlement
            #endregion

            _Writer.WriteEndElement(); // !ram:IncludedSupplyChainTradeLineItemComment
        } // !foreach(tradeLineItem)
        #endregion

        #region ApplicableHeaderTradeAgreement
        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeAgreementComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeAgreement");

        #region BuyerReference
        // BT-10
        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerReferenceComment);
        _Writer.WriteOptionalElementString("ram", "BuyerReference", _Descriptor.ReferenceOrderNo);
        #endregion

        #region SellerTradeParty
        // BT-31: this._Descriptor.SellerTaxRegistration
        _WriteComment(_Writer, options, InvoiceCommentConstants.SellerTradePartyComment);
        _writeOptionalParty(_Writer, PartyTypes.SellerTradeParty, _Descriptor.Seller, ALL_PROFILES, _Descriptor.SellerContact, _Descriptor.SellerElectronicAddress, _Descriptor.SellerTaxRegistration);
        #endregion

        #region BuyerTradeParty
        // BT-48: this._Descriptor.BuyerTaxRegistration
        _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerTradePartyComment);
        _writeOptionalParty(_Writer, PartyTypes.BuyerTradeParty, _Descriptor.Buyer, ALL_PROFILES, _Descriptor.BuyerContact, _Descriptor.BuyerElectronicAddress, _Descriptor.BuyerTaxRegistration);
        #endregion

        #region ApplicableTradeDeliveryTerms
        if (_Descriptor.ApplicableTradeDeliveryTermsCode.HasValue)
        {
            // BG-X-22, BT-X-145
            _Writer.WriteStartElement("ram", "ApplicableTradeDeliveryTerms", Profile.Extended);
            _Writer.WriteElementString("ram", "DeliveryTypeCode", _Descriptor.ApplicableTradeDeliveryTermsCode.EnumToString<TradeDeliveryTermCodes>());
            _Writer.WriteEndElement(); // !ApplicableTradeDeliveryTerms
        }
        #endregion

        #region SellerTaxRepresentativeTradeParty
        // BT-63: the tax taxRegistration of the SellerTaxRepresentativeTradeParty
        // BG-11 (SellerTaxRepresentativeTradeParty)
        _writeOptionalParty(_Writer, PartyTypes.SellerTaxRepresentativeTradeParty, _Descriptor.SellerTaxRepresentative, ALL_PROFILES ^ Profile.Minimum, null, null, _Descriptor.SellerTaxRepresentativeTaxRegistration);
        #endregion

        #region 1. SellerOrderReferencedDocument (BT-14-00: Comfort+)
        if (!string.IsNullOrWhiteSpace(_Descriptor.SellerOrderReferencedDocument?.ID))
        {
            _Writer.WriteStartElement("ram", "SellerOrderReferencedDocument", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.SellerOrderReferencedDocument.ID); // BT-14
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

        #region 2. BuyerOrderReferencedDocument
        if (!string.IsNullOrWhiteSpace(_Descriptor.OrderNo))
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerOrderReferencedDocumentComment);
            _Writer.WriteStartElement("ram", "BuyerOrderReferencedDocument");
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.OrderNo);
            if (_Descriptor.OrderDate.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.OrderDate.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !IssueDateTime()
            }

            _Writer.WriteEndElement(); // !BuyerOrderReferencedDocument
        }
        #endregion

        #region 3. ContractReferencedDocument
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
                _Writer.WriteEndElement(); // !IssueDateTime()
            }

            _Writer.WriteEndElement(); // !ram:ContractReferencedDocument
        }
        #endregion

        #region 4. AdditionalReferencedDocument
        if (_Descriptor.AdditionalReferencedDocuments != null) // BG-24 | BT-18-00
        {
            foreach (var document in _Descriptor.AdditionalReferencedDocuments)
            {
                // the invoiced object (BT-18) has a reference type code and type code 130; any other type is a
                // supporting document (BG-24), which keeps its name and URI even when a reference type code was given
                bool isInvoicedObject = document.ReferenceTypeCode.HasValue
                    && (!document.TypeCode.HasValue || document.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet);
                _writeAdditionalReferencedDocument(document, PROFILE_COMFORT_EXTENDED_XRECHNUNG,
                    isInvoicedObject ? "BT-18-00" : "BG-24");
            }
        }
        #endregion

        #region SpecifiedProcuringProject
        if (!string.IsNullOrWhiteSpace(_Descriptor.SpecifiedProcuringProject?.ID))
        {

            _Writer.WriteStartElement("ram", "SpecifiedProcuringProject", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteElementString("ram", "ID", _Descriptor.SpecifiedProcuringProject.ID, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteElementString("ram", "Name", _Descriptor.SpecifiedProcuringProject.Name, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
            _Writer.WriteEndElement(); // !ram:SpecifiedProcuringProject
        }
        #endregion

        // BG-X-23, orders of the final customer (Extended)
        foreach (UltimateCustomerOrderReferencedDocument ultimateCustomerOrder in _Descriptor.GetUltimateCustomerOrderReferencedDocuments())
        {
            _writeUltimateCustomerOrderReferencedDocument(ultimateCustomerOrder, false); // BT-X-150, BT-X-151
        }

        _Writer.WriteEndElement(); // !ApplicableHeaderTradeAgreement
        #endregion

        #region ApplicableHeaderTradeDelivery
        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeDeliveryComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeDelivery", forceWrite: true); // mandatory in all profiles, even if empty

        //RelatedSupplyChainConsignment --> SpecifiedLogisticsTransportMovement --> ModeCode // Only in extended profile
        if (_Descriptor.TransportMode != null)
        {
            _Writer.WriteStartElement("ram", "RelatedSupplyChainConsignment", Profile.Extended); // BG-X-24
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsTransportMovement", Profile.Extended); // BT-X-152-00
            _Writer.WriteElementString("ram", "ModeCode", _Descriptor.TransportMode.EnumToString<TransportModeCodes>()); // BT-X-152
            _Writer.WriteEndElement(); // !ram:SpecifiedLogisticsTransportMovement 
            _Writer.WriteEndElement(); // !ram:RelatedSupplyChainConsignment
        }

        // the electronic address of the ShipToTradeParty is only allowed in Extended
        _writeOptionalParty(_Writer, PartyTypes.ShipToTradeParty, _Descriptor.ShipTo, ALL_PROFILES ^ Profile.Minimum, _Descriptor.ShipToContact,
            _EffectiveProfile == Profile.Extended ? _Descriptor.ShipToElectronicAddress : null, _Descriptor.GetShipToTaxRegistration());
        _writeOptionalParty(_Writer, PartyTypes.UltimateShipToTradeParty, _Descriptor.UltimateShipTo, Profile.Extended | Profile.XRechnung1 | Profile.XRechnung, _Descriptor.UltimateShipToContact);
        _writeOptionalParty(_Writer, PartyTypes.ShipFromTradeParty, _Descriptor.ShipFrom, Profile.Extended);

        #region ActualDeliverySupplyChainEvent
        if (_Descriptor.ActualDeliveryDate.HasValue)
        {
            _Writer.WriteStartElement("ram", "ActualDeliverySupplyChainEvent", ALL_PROFILES ^ Profile.Minimum); // content model of ApplicableHeaderTradeDelivery is empty in Minimum
            _Writer.WriteStartElement("ram", "OccurrenceDateTime");
            _Writer.WriteStartElement("udt", "DateTimeString");
            _Writer.WriteAttributeString("format", "102");
            _Writer.WriteValue(_formatDate(_Descriptor.ActualDeliveryDate.Value));
            _Writer.WriteEndElement(); // "udt:DateTimeString
            _Writer.WriteEndElement(); // !OccurrenceDateTime()
            _Writer.WriteEndElement(); // !ActualDeliverySupplyChainEvent
        }
        #endregion

        #region DespatchAdviceReferencedDocument
        if (_Descriptor.DespatchAdviceReferencedDocument != null)
        {
            _WriteComment(_Writer, options, InvoiceCommentConstants.DespatchAdviceReferencedDocumentComment);
            _Writer.WriteStartElement("ram", "DespatchAdviceReferencedDocument", ALL_PROFILES ^ Profile.Minimum);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.DespatchAdviceReferencedDocument.ID);

            if (_Descriptor.DespatchAdviceReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.DespatchAdviceReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // "qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }

            _Writer.WriteEndElement(); // !DespatchAdviceReferencedDocument
        }
        #endregion

        #region ReceivingAdviceReferencedDocument
        if (_Descriptor.ReceivingAdviceReferencedDocument != null)
        {
            _Writer.WriteStartElement("ram", "ReceivingAdviceReferencedDocument", PROFILE_COMFORT_EXTENDED_XRECHNUNG); // CII-SR-174 is a warning only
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
        #endregion

        #region DeliveryNoteReferencedDocument
        if (_Descriptor.DeliveryNoteReferencedDocument != null)
        {
            _Writer.WriteStartElement("ram", "DeliveryNoteReferencedDocument", Profile.Extended);
            _Writer.WriteElementString("ram", "IssuerAssignedID", _Descriptor.DeliveryNoteReferencedDocument.ID);
            _Writer.WriteOptionalElementString("ram", "LineID", _Descriptor.DeliveryNoteReferencedDocument.LineID); // BT-X-93

            if (_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime", ALL_PROFILES ^ (Profile.XRechnung1 | Profile.XRechnung));
                _Writer.WriteStartElement("qdt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(_Descriptor.DeliveryNoteReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !qdt:DateTimeString
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }

            _Writer.WriteEndElement(); // !DeliveryNoteReferencedDocument
        }
        #endregion

        _Writer.WriteEndElement(); // !ApplicableHeaderTradeDelivery
        #endregion

        #region ApplicableHeaderTradeSettlement            
        _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeSettlementComment);
        _Writer.WriteStartElement("ram", "ApplicableHeaderTradeSettlement");
        // order of sub-elements of ApplicableHeaderTradeSettlement:
        //   1. CreditorReferenceID (BT-90) is only required/allowed on DirectDebit (BR-DE-30)
        //   2. PaymentReference (optional)
        //   3. TaxCurrencyCode (optional)
        //   4. InvoiceCurrencyCode (optional)
        //   5. InvoiceIssuerReference (optional)
        //   6. InvoicerTradeParty (optional)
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

        //   1. CreditorReferenceID (BT-90) is only required/allowed on DirectDebit (BR-DE-30)
        if ((_Descriptor.PaymentMeans?.TypeCode == PaymentMeansTypeCodes.DirectDebit || _Descriptor.PaymentMeans?.TypeCode == PaymentMeansTypeCodes.SEPADirectDebit) &&
            !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPACreditorIdentifier))
        {
            _Writer.WriteElementString("ram", "CreditorReferenceID", _Descriptor.PaymentMeans?.SEPACreditorIdentifier, ALL_PROFILES ^ Profile.Minimum);
        }

        //   2. PaymentReference (optional), remittance information, BT-83
        _Writer.WriteOptionalElementString("ram", "PaymentReference", _Descriptor.PaymentReference, ALL_PROFILES ^ Profile.Minimum);

        //   3. TaxCurrencyCode (optional)
        //   BT-6
        // BR-53 requires BT-111 for BT-6; R005 requires a currency different from BT-5.
        // The shared condition prevents BT-6 without an amount actually being written.
        bool writeAccountingCurrency = _Descriptor.TaxCurrency.HasValue &&
                                       _Descriptor.TaxCurrency.Value != _Descriptor.Currency &&
                                       _Descriptor.TaxTotalAmountInAccountingCurrency.HasValue;
        if (writeAccountingCurrency)
        {
            _Writer.WriteElementString("ram", "TaxCurrencyCode", _Descriptor.TaxCurrency.Value.EnumToString(), profile: Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
        }

        //   4. InvoiceCurrencyCode (optional), BT-5
        _Writer.WriteElementString("ram", "InvoiceCurrencyCode", _Descriptor.Currency.EnumToString());

        //   5. InvoiceIssuerReference (optional), BT-X-204
        _Writer.WriteOptionalElementString("ram", "InvoiceIssuerReference", _Descriptor.SellerReferenceNo, Profile.Extended);

        //   6. InvoicerTradeParty (optional), BG-X-33
        _writeOptionalParty(_Writer, PartyTypes.InvoicerTradeParty, _Descriptor.Invoicer, Profile.Extended, _Descriptor.InvoicerContact);

        //   7. InvoiceeTradeParty (optional), BG-X-36
        _writeOptionalParty(_Writer, PartyTypes.InvoiceeTradeParty, _Descriptor.Invoicee, Profile.Extended, default, default, _Descriptor.GetInvoiceeTaxRegistration());

        //   8. PayeeTradeParty (optional), BG-10
        _writeOptionalParty(_Writer, PartyTypes.PayeeTradeParty, _Descriptor.Payee, ALL_PROFILES ^ Profile.Minimum);

        //   9. TaxApplicableTradeCurrencyExchange (optional), BG-X-80
        if (_Descriptor.TaxApplicableTradeCurrencyExchange != null)
        {
            var currencyExchange = _Descriptor.TaxApplicableTradeCurrencyExchange;
            _Writer.WriteStartElement("ram", "TaxApplicableTradeCurrencyExchange", Profile.Extended);
            _Writer.WriteElementString("ram", "SourceCurrencyCode", currencyExchange.SourceCurrency.EnumToString()); // BT-X-260
            _Writer.WriteElementString("ram", "TargetCurrencyCode", currencyExchange.TargetCurrency.EnumToString()); // BT-X-261
            _Writer.WriteElementString("ram", "ConversionRate", currencyExchange.ConversionRate.ToString(System.Globalization.CultureInfo.InvariantCulture)); // BT-X-262
            if (currencyExchange.ConversionRateTimestamp.HasValue)
            {
                _Writer.WriteStartElement("ram", "ConversionRateDateTime"); // BT-X-263
                _Writer.WriteStartElement("udt", "DateTimeString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(currencyExchange.ConversionRateTimestamp.Value));
                _Writer.WriteEndElement(); // !udt:DateTimeString
                _Writer.WriteEndElement(); // !ram:ConversionRateDateTime
            }
            _Writer.WriteEndElement(); // !ram:TaxApplicableTradeCurrencyExchange
        }

        #region SpecifiedTradeSettlementPaymentMeans
        //  10. SpecifiedTradeSettlementPaymentMeans (optional), BG-16

        if (!_Descriptor.AnyCreditorFinancialAccount() && !_Descriptor.AnyDebitorFinancialAccount())
        {
            if (_Descriptor.PaymentMeans?.TypeCode != null)
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans", ALL_PROFILES ^ Profile.Minimum); // BG-16
                _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString(), ALL_PROFILES ^ Profile.Minimum);
                _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_COMFORT_EXTENDED_XRECHNUNG);

                if (!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.FinancialCard?.Id)) // BG-18
                {
                    _Writer.WriteStartElement("ram", "ApplicableTradeSettlementFinancialCard", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                    _Writer.WriteElementString("ram", "ID", _Descriptor.PaymentMeans.FinancialCard.Id); // BT-87
                    _Writer.WriteOptionalElementString("ram", "CardholderName", _Descriptor.PaymentMeans.FinancialCard.CardholderName); // BT-88
                    _Writer.WriteEndElement(); // !ram:ApplicableTradeSettlementFinancialCard
                }
                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }
        else
        {
            foreach (BankAccount account in _Descriptor.GetCreditorFinancialAccounts())
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans", ALL_PROFILES ^ Profile.Minimum);

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString(), ALL_PROFILES ^ Profile.Minimum);
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_COMFORT_EXTENDED_XRECHNUNG);

                    if (_Descriptor.PaymentMeans.FinancialCard != null)
                    {
                        _Writer.WriteStartElement("ram", "ApplicableTradeSettlementFinancialCard", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                        _Writer.WriteOptionalElementString("ram", "ID", _Descriptor.PaymentMeans.FinancialCard.Id);
                        _Writer.WriteOptionalElementString("ram", "CardholderName", _Descriptor.PaymentMeans.FinancialCard.CardholderName);
                        _Writer.WriteEndElement(); // !ram:ApplicableTradeSettlementFinancialCard
                    }
                }

                _Writer.WriteStartElement("ram", "PayeePartyCreditorFinancialAccount", ALL_PROFILES ^ Profile.Minimum);
                _Writer.WriteElementString("ram", "IBANID", account.IBAN);
                _Writer.WriteOptionalElementString("ram", "AccountName", account.Name, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                _Writer.WriteOptionalElementString("ram", "ProprietaryID", account.ID);
                _Writer.WriteEndElement(); // !PayeePartyCreditorFinancialAccount

                if (!string.IsNullOrWhiteSpace(account.BIC))
                {
                    _Writer.WriteStartElement("ram", "PayeeSpecifiedCreditorFinancialInstitution", PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                    _Writer.WriteElementString("ram", "BICID", account.BIC);
                    _Writer.WriteEndElement(); // !PayeeSpecifiedCreditorFinancialInstitution
                }

                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }

            // BR-DE-30/BR-DE-31: the direct debit group BG-19 (BT-89, BT-90, BT-91) must be complete. In XRechnung,
            // BT-89 and BT-90 are only written for a direct debit, so the debited account (BT-91) must follow them.
            bool isDirectDebit = _Descriptor.PaymentMeans?.TypeCode is PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit;
            bool writeDebitorAccounts = isDirectDebit || (_Descriptor.Profile != Profile.XRechnung && _Descriptor.Profile != Profile.XRechnung1);
            foreach (BankAccount account in _Descriptor.GetDebitorFinancialAccounts().Where(_ => writeDebitorAccounts))
            {
                _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans", ALL_PROFILES ^ Profile.Minimum); // BG-16

                if (_Descriptor.PaymentMeans?.TypeCode != null)
                {
                    _Writer.WriteElementString("ram", "TypeCode", _Descriptor.PaymentMeans.TypeCode.EnumToString(), ALL_PROFILES ^ Profile.Minimum);
                    _Writer.WriteOptionalElementString("ram", "Information", _Descriptor.PaymentMeans.Information, PROFILE_COMFORT_EXTENDED_XRECHNUNG);
                }

                _Writer.WriteStartElement("ram", "PayerPartyDebtorFinancialAccount", ALL_PROFILES ^ Profile.Minimum);
                _Writer.WriteElementString("ram", "IBANID", account.IBAN);
                _Writer.WriteOptionalElementString("ram", "AccountName", account.Name, Profile.Extended); // BT-216 (Factur-X 1.09+ / ZUGFeRD 2.5+)
                _Writer.WriteEndElement(); // !PayerPartyDebtorFinancialAccount

                // BT-215 (Factur-X 1.09+ / ZUGFeRD 2.5+)
                if (!string.IsNullOrWhiteSpace(account.BIC))
                {
                    _Writer.WriteStartElement("ram", "PayerSpecifiedDebtorFinancialInstitution", Profile.Extended);
                    _Writer.WriteElementString("ram", "BICID", account.BIC);
                    _Writer.WriteEndElement(); // !PayerSpecifiedDebtorFinancialInstitution
                }

                _Writer.WriteEndElement(); // !SpecifiedTradeSettlementPaymentMeans
            }
        }
        #endregion

        #region ApplicableTradeTax
        //  11. ApplicableTradeTax (optional)            
        _writeOptionalTaxes(_Writer, options);
        #endregion

        #region BillingSpecifiedPeriod
        //  12. BillingSpecifiedPeriod (optional)
        if (_Descriptor.BillingPeriodStart.HasValue || _Descriptor.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("ram", "BillingSpecifiedPeriod", ALL_PROFILES ^ Profile.Minimum);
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
        // keep the original order of allowances and charges (same filter as GetTradeAllowances()/GetTradeCharges())
        foreach (AbstractTradeAllowanceCharge tradeAllowanceCharge in _Descriptor.TradeAllowanceCharges
                     .Where(t => t is TradeAllowance { ChargeIndicator: false } or TradeCharge { ChargeIndicator: true }))
        {
            _WriteDocumentLevelSpecifiedTradeAllowanceCharge(_Writer, tradeAllowanceCharge);
        }

        // SpecifiedLogisticsServiceCharge only exists in Extended profile.
        // For all other profiles, the logistics service charges are written as document level charges (BG-21)
        // to keep the charge total (BT-108) consistent.
        if (_Descriptor.Profile != Profile.Extended)
        {
            foreach (ServiceCharge serviceCharge in _Descriptor.GetLogisticsServiceCharges())
            {
                _WriteDocumentLevelSpecifiedTradeAllowanceCharge(_Writer, new TradeCharge()
                {
                    ActualAmount = serviceCharge.Amount,
                    Reason = serviceCharge.Description,
                    Tax = serviceCharge.Tax
                });
            }
        }

        //  14. SpecifiedLogisticsServiceCharge (optional)
        foreach (ServiceCharge serviceCharge in _Descriptor.GetLogisticsServiceCharges())
        {
            _Writer.WriteStartElement("ram", "SpecifiedLogisticsServiceCharge", Profile.Extended);
            _Writer.WriteOptionalElementString("ram", "Description", serviceCharge.Description);
            _Writer.WriteElementString("ram", "AppliedAmount", _formatDecimal(serviceCharge.Amount));
            if (serviceCharge.Tax != null)
            {
                _writeChargeTradeTax(_Writer, "AppliedTradeTax", serviceCharge.Tax, serviceCharge.AmountIncludingVAT); // BT-X-591, BT-X-592, BT-X-630
            }
            _Writer.WriteEndElement();
        }

        //  15. SpecifiedTradePaymentTerms (optional)
        //  The cardinality depends on the profile.
        switch (_EffectiveProfile)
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
                    foreach (PaymentTerms paymentTerms in _Descriptor.GetTradePaymentTerms())
                    {

                        // every line break must be a valid xml line break.
                        // if a note already exists, append a valid line break.
                        if (sbPaymentNotes.Length > 0)
                        {
                            sbPaymentNotes.Append('\n');
                        }

                        if (paymentTerms.PaymentTermsType.HasValue)
                        {
                            // also write the descriptions if it exists.
                            if (!string.IsNullOrWhiteSpace(paymentTerms.Description))
                            {
                                sbPaymentNotes.Append(paymentTerms.Description);
                                sbPaymentNotes.Append('\n');
                            }

                            if (paymentTerms.PaymentTermsType.HasValue && paymentTerms.DueDays.HasValue && paymentTerms.Percentage.HasValue)
                            {
                                sbPaymentNotes.Append($"#{((PaymentTermsType)paymentTerms.PaymentTermsType).EnumToString<PaymentTermsType>().ToUpper()}");
                                sbPaymentNotes.Append($"#TAGE={paymentTerms.DueDays}");
                                sbPaymentNotes.Append($"#PROZENT={_formatDecimal(paymentTerms.Percentage)}");
                                sbPaymentNotes.Append(paymentTerms.BaseAmount.HasValue ? $"#BASISBETRAG={_formatDecimal(paymentTerms.BaseAmount)}" : "");
                                sbPaymentNotes.Append('#');
                            }
                        }
                        else
                        {
                            if (!string.IsNullOrWhiteSpace(paymentTerms.Description))
                            {
                                sbPaymentNotes.Append(paymentTerms.Description.Trim());
                            }
                        }
                        dueDate ??= paymentTerms.DueDate;
                    }

                    string paymentNotes = sbPaymentNotes.ToString().TrimEnd();
                    if (paymentNotes.EndsWith("#", StringComparison.Ordinal))
                    {
                        // BR-DE-18: a complete #SKONTO#/#VERZUG# entry must be followed by a line break.
                        // Plain text is written unchanged (without trailing line break or indentation)
                        // so that it survives a round trip.
                        paymentNotes += "\n";
                    }
                    _Writer.WriteOptionalElementString("ram", "Description", paymentNotes); // BT-20
                    if (dueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime");
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(dueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }

                    // BT-89 is only required/allowed on DirectDebit (BR-DE-29)
                    if (_Descriptor.PaymentMeans?.TypeCode == PaymentMeansTypeCodes.DirectDebit || _Descriptor.PaymentMeans?.TypeCode == PaymentMeansTypeCodes.SEPADirectDebit)
                    {
                        _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    }

                    _Writer.WriteEndElement(); // !ram:SpecifiedTradePaymentTerms
                }
                break;
            case Profile.Extended:
                foreach (PaymentTerms paymentTerms in _Descriptor.GetTradePaymentTerms())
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
                            if (paymentTerms.MaturityDate.HasValue)
                            {
                                _Writer.WriteStartElement("ram", "BasisDateTime");
                                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(paymentTerms.MaturityDate.Value));
                                _Writer.WriteEndElement(); // !ram:BasisDateTime
                            }
                            if (paymentTerms.DueDays.HasValue)
                            {
                                _writeElementWithAttribute(_Writer, "ram", "BasisPeriodMeasure", "unitCode", "DAY", paymentTerms.DueDays.Value.ToString());
                            }
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount, forceCurrency: false);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualDiscountAmount", paymentTerms.ActualAmount, forceCurrency: false);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentDiscountTerms
                        }
                        if (paymentTerms.PaymentTermsType == PaymentTermsType.Verzug)
                        {
                            _Writer.WriteStartElement("ram", "ApplicableTradePaymentPenaltyTerms");
                            if (paymentTerms.MaturityDate.HasValue)
                            {
                                _Writer.WriteStartElement("ram", "BasisDateTime");
                                _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(paymentTerms.MaturityDate.Value));
                                _Writer.WriteEndElement(); // !ram:BasisDateTime
                            }
                            if (paymentTerms.DueDays.HasValue)
                            {
                                _writeElementWithAttribute(_Writer, "ram", "BasisPeriodMeasure", "unitCode", "DAY", paymentTerms.DueDays.Value.ToString());
                            }
                            _writeOptionalAmount(_Writer, "ram", "BasisAmount", paymentTerms.BaseAmount, forceCurrency: false);
                            _Writer.WriteOptionalElementString("ram", "CalculationPercent", _formatDecimal(paymentTerms.Percentage));
                            _writeOptionalAmount(_Writer, "ram", "ActualPenaltyAmount", paymentTerms.ActualAmount, forceCurrency: false);
                            _Writer.WriteEndElement(); // !ram:ApplicableTradePaymentPenaltyTerms
                        }
                    }
                    _Writer.WriteEndElement(); // !ram:SpecifiedTradePaymentTerms
                }
                if (_Descriptor.GetTradePaymentTerms().Count == 0 && !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPAMandateReference))
                {
                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference);
                    _Writer.WriteEndElement();
                }
                break;
            default:
                // BasicWL, Basic, Comfort: SpecifiedTradePaymentTerms may occur at most once,
                // thus all payment terms are merged into one element
                if (_Descriptor.GetTradePaymentTerms().Count > 0 || !string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans?.SEPAMandateReference))
                {
                    var descriptions = _Descriptor.GetTradePaymentTerms()
                        .Where(pt => !string.IsNullOrWhiteSpace(pt.Description))
                        .Select(pt => pt.Description.Trim());
                    DateTime? dueDate = _Descriptor.GetTradePaymentTerms().FirstOrDefault(pt => pt.DueDate.HasValue)?.DueDate;

                    _Writer.WriteStartElement("ram", "SpecifiedTradePaymentTerms");
                    _Writer.WriteOptionalElementString("ram", "Description", string.Join("\n", descriptions), ALL_PROFILES ^ Profile.Minimum); // BT-20
                    if (dueDate.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "DueDateDateTime", ALL_PROFILES ^ Profile.Minimum);
                        _writeElementWithAttribute(_Writer, "udt", "DateTimeString", "format", "102", _formatDate(dueDate.Value));
                        _Writer.WriteEndElement(); // !ram:DueDateDateTime
                    }
                    _Writer.WriteOptionalElementString("ram", "DirectDebitMandateID", _Descriptor.PaymentMeans?.SEPAMandateReference, ALL_PROFILES ^ Profile.Minimum);
                    _Writer.WriteEndElement(); // !ram:SpecifiedTradePaymentTerms
                }
                break;
        }

        #region SpecifiedTradeSettlementHeaderMonetarySummation
        //Document level totals
        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementHeaderMonetarySummationComment);
        _Writer.WriteStartElement("ram", "SpecifiedTradeSettlementHeaderMonetarySummation");
        _writeAmount(_Writer, "ram", "LineTotalAmount", _Descriptor.LineTotalAmount, profile: ALL_PROFILES ^ Profile.Minimum);   // Sum of the net amounts of all invoice lines
        _writeOptionalAmount(_Writer, "ram", "ChargeTotalAmount", _Descriptor.ChargeTotalAmount, profile: ALL_PROFILES ^ Profile.Minimum);       // Sum of charges on document level, BT-108
        _writeOptionalAmount(_Writer, "ram", "AllowanceTotalAmount", _Descriptor.AllowanceTotalAmount, profile: ALL_PROFILES ^ Profile.Minimum); // Sum of allowances on document level, BT-107
        // both fields are mandatory according to BR-FXEXT-CO-11
        // and BR-FXEXT-CO-12

        if (_Descriptor.Profile == Profile.Extended)
        {
            // there shall be no currency for tax basis total amount, see
            // https://github.com/stephanstapel/ZUGFeRD-csharp/issues/56#issuecomment-655525467
            _writeOptionalAmount(_Writer, "ram", "TaxBasisTotalAmount", _Descriptor.TaxBasisAmount, forceCurrency: false);   // Invoice total amount without VAT
        }
        else
        {
            _writeOptionalAmount(_Writer, "ram", "TaxBasisTotalAmount", _Descriptor.TaxBasisAmount);   // Invoice total amount without VAT
        }

        _writeOptionalAmount(_Writer, "ram", "TaxTotalAmount", _Descriptor.TaxTotalAmount, forceCurrency: true);               // BT-110: Invoice total VAT amount in the invoice currency

        // BT-111: VAT amount in the tax accounting currency BT-6, which differs from BT-5.
        if (writeAccountingCurrency)
        {
            _Writer.WriteStartElement("ram", "TaxTotalAmount");
            _Writer.WriteAttributeString("currencyID", _Descriptor.TaxCurrency.Value.EnumToString());
            _Writer.WriteValue(_formatDecimal(_Descriptor.TaxTotalAmountInAccountingCurrency.Value, 2));
            _Writer.WriteEndElement(); // !ram:TaxTotalAmount
        }

        _writeOptionalAmount(_Writer, "ram", "RoundingAmount", _Descriptor.RoundingAmount, profile: Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);  // RoundingAmount  //Rounding amount
        _writeOptionalAmount(_Writer, "ram", "GrandTotalAmount", _Descriptor.GrandTotalAmount);                                // Invoice total amount with VAT
        _writeOptionalAmount(_Writer, "ram", "TotalPrepaidAmount", _Descriptor.TotalPrepaidAmount, profile: ALL_PROFILES ^ Profile.Minimum);                            // Paid amount (prepayment)
        _writeOptionalAmount(_Writer, "ram", "DuePayableAmount", _Descriptor.DuePayableAmount);                                // Amount due for payment
        _Writer.WriteEndElement(); // !ram:SpecifiedTradeSettlementMonetarySummation
        #endregion

        #region SpecifiedFinancialAdjustment
        // BG-34, charges collected on behalf of a third party (Factur-X 1.09+ / ZUGFeRD 2.5+)
        foreach (FinancialAdjustment financialAdjustment in _Descriptor.GetFinancialAdjustments())
        {
            _Writer.WriteStartElement("ram", "SpecifiedFinancialAdjustment", Profile.Extended);
            _Writer.WriteElementString("ram", "Reason", financialAdjustment.Reason ?? string.Empty); // BT-180
            _writeAmount(_Writer, "ram", "ActualAmount", financialAdjustment.Amount); // BT-179
            _Writer.WriteEndElement(); // !ram:SpecifiedFinancialAdjustment
        }
        #endregion

        #region InvoiceReferencedDocument
        foreach (InvoiceReferencedDocument invoiceReferencedDocument in _Descriptor.GetInvoiceReferencedDocuments())
        {
            _Writer.WriteStartElement("ram", "InvoiceReferencedDocument", ALL_PROFILES ^ Profile.Minimum);
            _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", invoiceReferencedDocument.ID);
            _Writer.WriteOptionalElementString("ram", "TypeCode", invoiceReferencedDocument.TypeCode.EnumToString(), profile: Profile.Extended); // BT-X-332 
            if (invoiceReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(invoiceReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
            }
            _Writer.WriteEndElement(); // !ram:InvoiceReferencedDocument
        }
        #endregion

        #region ReceivableSpecifiedTradeAccountingAccount
        // Details on the accounting reference, BT-19-00
        if (_Descriptor.AnyReceivableSpecifiedTradeAccountingAccounts())
        {
            foreach (var traceAccountingAccount in _Descriptor.GetReceivableSpecifiedTradeAccountingAccounts())
            {
                if (string.IsNullOrWhiteSpace(traceAccountingAccount.TradeAccountID))
                {
                    continue;
                }

                _Writer.WriteStartElement("ram", "ReceivableSpecifiedTradeAccountingAccount", ALL_PROFILES ^ Profile.Minimum);
                _Writer.WriteStartElement("ram", "ID");
                _Writer.WriteValue(traceAccountingAccount.TradeAccountID); // BT-19
                _Writer.WriteEndElement(); // !ram:ID

                if (traceAccountingAccount.TradeAccountTypeCode.HasValue)
                {
                    _Writer.WriteStartElement("ram", "TypeCode", Profile.Extended);
                    _Writer.WriteValue(((int)traceAccountingAccount.TradeAccountTypeCode.Value).ToString()); // BT-X-290
                    _Writer.WriteEndElement(); // !ram:TypeCode
                }

                _Writer.WriteEndElement(); // !ram:ReceivableSpecifiedTradeAccountingAccount

                // Only Extended allows multiple accounts (BasicWL is limited to one since ZUGFeRD 2.2 / Factur-X 1.0.06)
                if (_Descriptor.Profile != Profile.Extended)
                {
                    break;
                }
            }
        }

        #region SpecifiedAdvancePayment
        if (_Descriptor.Profile == Profile.Extended)
        {
            foreach (AdvancePayment advancePayment in _Descriptor.GetAdvancePayments())
            {
                _Writer.WriteStartElement("ram", "SpecifiedAdvancePayment");
                _writeOptionalAmount(_Writer, "ram", "PaidAmount", advancePayment.PaidAmount);

                if (advancePayment.FormattedReceivedDateTime.HasValue)
                {
                    _Writer.WriteStartElement("ram", "FormattedReceivedDateTime");
                    _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(advancePayment.FormattedReceivedDateTime.Value));
                    _Writer.WriteEndElement(); // !ram:FormattedReceivedDateTime
                }

                foreach (Tax includedTradeTax in advancePayment.IncludedTradeTaxes)
                {
                    _Writer.WriteStartElement("ram", "IncludedTradeTax");
                    _Writer.WriteElementString("ram", "CalculatedAmount", _formatDecimal(includedTradeTax.TaxAmount));
                    _Writer.WriteElementString("ram", "TypeCode", includedTradeTax.TypeCode.EnumToString());
                    _Writer.WriteElementString("ram", "CategoryCode", includedTradeTax.CategoryCode.EnumToString());
                    _Writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(includedTradeTax.Percent));
                    _Writer.WriteEndElement(); // !ram:IncludedTradeTax
                }

                InvoiceReferencedDocument referencedDocument = advancePayment.InvoiceSpecifiedReferencedDocument;
                if (referencedDocument != null)
                {
                    _Writer.WriteStartElement("ram", "InvoiceSpecifiedReferencedDocument");
                    _Writer.WriteElementString("ram", "IssuerAssignedID", referencedDocument.ID);
                    _Writer.WriteOptionalElementString("ram", "TypeCode", referencedDocument.TypeCode.EnumToString());
                    if (referencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
                        _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(referencedDocument.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
                    }
                    _Writer.WriteEndElement(); // !ram:InvoiceSpecifiedReferencedDocument
                }

                _Writer.WriteEndElement(); // !ram:SpecifiedAdvancePayment
            }
        }
        #endregion

        #endregion
        _Writer.WriteEndElement(); // !ram:ApplicableHeaderTradeSettlement

        #endregion

        _Writer.WriteEndElement(); // !ram:SupplyChainTradeTransaction
        #endregion

        _Writer.WriteEndElement(); // !ram:Invoice
        _Writer.WriteEndDocument();
        _Writer.Flush();

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    /// <summary>
    /// Checks the data required for BG-X-45 before serialization.
    /// </summary>
    private void _validateAdvancePayments()
    {
        if (_Descriptor.Profile != Profile.Extended || _Descriptor.AdvancePayments == null)
        {
            return;
        }

        foreach (AdvancePayment advancePayment in _Descriptor.AdvancePayments)
        {
            if (advancePayment?.PaidAmount == null)
            {
                throw new MissingDataException("Advance payment paid amount is required (BG-X-45).");
            }
            if (advancePayment.IncludedTradeTaxes == null || advancePayment.IncludedTradeTaxes.Count == 0)
            {
                throw new MissingDataException("At least one included trade tax is required for an advance payment (BG-X-45).");
            }
            if (advancePayment.IncludedTradeTaxes.Any(tax => tax?.TypeCode == null || !tax.CategoryCode.HasValue))
            {
                throw new MissingDataException("Advance payment tax type and category are required (BG-X-45).");
            }
            if (advancePayment.InvoiceSpecifiedReferencedDocument != null &&
                string.IsNullOrWhiteSpace(advancePayment.InvoiceSpecifiedReferencedDocument.ID))
            {
                throw new MissingDataException("Advance payment invoice reference ID is required when a reference is specified (BG-X-45).");
            }
        }
    } // !_validateAdvancePayments()


    private void _WriteDocumentLevelSpecifiedTradeAllowanceCharge(ProfileAwareXmlTextWriter writer, AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (tradeAllowanceCharge == null)
        {
            return;
        }

        writer.WriteStartElement("ram", "SpecifiedTradeAllowanceCharge", ALL_PROFILES ^ Profile.Minimum);
        writer.WriteStartElement("ram", "ChargeIndicator"); // BG-21-0
        writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false"); // BG-21-1
        writer.WriteEndElement(); // !ram:ChargeIndicator

        // Not supported: SequenceNumeric (BT-X-268), Extended

        if (tradeAllowanceCharge.ChargePercentage.HasValue)
        {
            writer.WriteStartElement("ram", "CalculationPercent"); // allowance: BT-94, charge: BT-101
            writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ChargePercentage.Value));
            writer.WriteEndElement();
        }

        if (tradeAllowanceCharge.BasisAmount.HasValue)
        {
            writer.WriteStartElement("ram", "BasisAmount"); // allowance: BT-137, charge: BT-100
            writer.WriteValue(_formatDecimal(tradeAllowanceCharge.BasisAmount.Value));
            writer.WriteEndElement();
        }

        // Not supported: BasisQuantity (BT-X-269), Extended

        writer.WriteStartElement("ram", "ActualAmount"); // BT-99
        writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ActualAmount, 2));
        writer.WriteEndElement();

        _writeReasonCode(writer, tradeAllowanceCharge, Profile.Unknown); // BT-98, BT-105, BT-177-1

        writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason); // BT-97

        if (tradeAllowanceCharge.Tax != null)
        {
            // allowance: BT-95..BT-96, BT-173, BT-174, BT-X-627; charge: BT-102..BT-103, BT-175, BT-176, BT-X-628
            _writeChargeTradeTax(writer, "CategoryTradeTax", tradeAllowanceCharge.Tax, tradeAllowanceCharge.AmountIncludingVAT);
        }
        writer.WriteEndElement();
    } // !_WriteDocumentLevelSpecifiedTradeAllowanceCharge()


    /// <summary>
    /// Writes the tax of a document level allowance/charge or of a logistics service charge.
    ///
    /// The exemption reason (BT-173..BT-176, BT-X-591, BT-X-592; Factur-X 1.09+ / ZUGFeRD 2.5+) and the amount including VAT
    /// (BT-X-627, BT-X-628, BT-X-630; Factur-X 1.10 / ZUGFeRD 2.6) are only written in the Extended profile.
    /// </summary>
    private void _writeChargeTradeTax(ProfileAwareXmlTextWriter writer, string elementName, Tax tax, decimal? amountIncludingVAT)
    {
        writer.WriteStartElement("ram", elementName);

        if (tax.TypeCode.HasValue)
        {
            writer.WriteElementString("ram", "TypeCode", tax.TypeCode.EnumToString());
        }

        if (_AllowsCiiTaxExemptionReason(tax.CategoryCode))
        {
            writer.WriteOptionalElementString("ram", "ExemptionReason", tax.ExemptionReason, Profile.Extended);
        }

        if (tax.CategoryCode.HasValue)
        {
            writer.WriteElementString("ram", "CategoryCode", tax.CategoryCode.EnumToString());
        }

        if (tax.ExemptionReasonCode.HasValue && _AllowsCiiTaxExemptionReason(tax.CategoryCode))
        {
            writer.WriteElementString("ram", "ExemptionReasonCode", tax.ExemptionReasonCode.EnumToString(), Profile.Extended);
        }

        if (tax.CategoryCode != TaxCategoryCodes.O) // BR-O-06, BR-O-07
        {
            writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tax.Percent));
        }

        _writeOptionalAmount(writer, "ram", "GrandTotalAmount", amountIncludingVAT, profile: Profile.Extended);
        writer.WriteEndElement(); // !elementName
    } // !_writeChargeTradeTax()


    private void _WriteItemLevelSpecifiedTradeAllowanceCharge(AbstractTradeAllowanceCharge specifiedTradeAllowanceCharge)
    {
        if (specifiedTradeAllowanceCharge == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "SpecifiedTradeAllowanceCharge");
        #region ChargeIndicator
        _Writer.WriteStartElement("ram", "ChargeIndicator"); // BG-28-0
        _Writer.WriteElementString("udt", "Indicator", specifiedTradeAllowanceCharge.ChargeIndicator ? "true" : "false"); // BG-28-1
        _Writer.WriteEndElement(); // !ram:ChargeIndicator
        #endregion

        #region ChargePercentage
        if (specifiedTradeAllowanceCharge.ChargePercentage.HasValue)
        {
            _Writer.WriteStartElement("ram", "CalculationPercent"); // allowance: BT-138, charge: BT-143
            _Writer.WriteValue(_formatDecimal(specifiedTradeAllowanceCharge.ChargePercentage.Value, 2));
            _Writer.WriteEndElement();
        }
        #endregion

        #region BasisAmount
        if (specifiedTradeAllowanceCharge.BasisAmount.HasValue)
        {
            _Writer.WriteStartElement("ram", "BasisAmount", ALL_PROFILES ^ Profile.Basic); // BT-137, BT-142
            _Writer.WriteValue(_formatDecimal(specifiedTradeAllowanceCharge.BasisAmount.Value, 2));
            _Writer.WriteEndElement();
        }
        #endregion

        #region ActualAmount
        _Writer.WriteStartElement("ram", "ActualAmount");
        _Writer.WriteValue(_formatDecimal(specifiedTradeAllowanceCharge.ActualAmount, 2));
        _Writer.WriteEndElement();
        #endregion

        _writeReasonCode(_Writer, specifiedTradeAllowanceCharge, Profile.Unknown); // BT-140, BT-145, BT-193-1

        _Writer.WriteOptionalElementString("ram", "Reason", specifiedTradeAllowanceCharge.Reason); // BT-139, BT-144

        _writeOptionalCategoryTradeTaxIncludingVAT(specifiedTradeAllowanceCharge); // BT-X-625, BT-X-626

        _Writer.WriteEndElement(); // !ram:SpecifiedTradeAllowanceCharge
    } // !_WriteItemLevelSpecifiedTradeAllowanceCharge()


    private void _WriteItemLevelAppliedTradeAllowanceCharge(ProfileAwareXmlTextWriter writer, AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (tradeAllowanceCharge == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "AppliedTradeAllowanceCharge");

        #region ChargeIndicator
        _Writer.WriteStartElement("ram", "ChargeIndicator");
        _Writer.WriteElementString("udt", "Indicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");
        _Writer.WriteEndElement(); // !ram:ChargeIndicator
        #endregion

        #region ChargePercentage
        if (tradeAllowanceCharge.ChargePercentage.HasValue)
        {
            _Writer.WriteStartElement("ram", "CalculationPercent", profile: Profile.Extended); // not in XRechnung, according to CII-SR-122
            _writeOptionalAdaptiveValue(writer, tradeAllowanceCharge.ChargePercentage.Value, 2, 4); // BT-X-34
            _Writer.WriteEndElement();
        }
        #endregion

        #region BasisAmount
        if (tradeAllowanceCharge.BasisAmount.HasValue)
        {
            _Writer.WriteStartElement("ram", "BasisAmount", profile: Profile.Extended); // not in XRechnung, according to CII-SR-123
            _writeOptionalAdaptiveValue(writer, tradeAllowanceCharge.BasisAmount.Value, 2, 4); // BT-X-35
            _Writer.WriteEndElement();
        }
        #endregion

        #region ActualAmount
        _Writer.WriteStartElement("ram", "ActualAmount");
        _writeOptionalAdaptiveValue(writer, tradeAllowanceCharge.ActualAmount, 2, 4); // BT-147
        _Writer.WriteEndElement();
        #endregion

        _writeReasonCode(_Writer, tradeAllowanceCharge, Profile.Extended); // BT-X-313, BT-X-314, BT-X-616-1

        _Writer.WriteOptionalElementString("ram", "Reason", tradeAllowanceCharge.Reason, Profile.Extended); // not in XRechnung according to CII-SR-128

        _writeOptionalCategoryTradeTaxIncludingVAT(tradeAllowanceCharge); // BT-X-620, BT-X-622

        _Writer.WriteEndElement(); // !AppliedTradeAllowanceCharge
    } // !_WriteItemLevelAppliedTradeAllowanceCharge()


    /// <summary>
    /// Writes an order of the final customer (BG-X-5 on line level, BG-X-23 on document level; Extended)
    /// </summary>
    private void _writeUltimateCustomerOrderReferencedDocument(UltimateCustomerOrderReferencedDocument document, bool isLineLevel)
    {
        if (document == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "UltimateCustomerOrderReferencedDocument", Profile.Extended);
        _Writer.WriteOptionalElementString("ram", "IssuerAssignedID", document.ID);
        if (isLineLevel)
        {
            _Writer.WriteOptionalElementString("ram", "LineID", document.LineID);
        }
        if (document.IssueDateTime.HasValue)
        {
            _Writer.WriteStartElement("ram", "FormattedIssueDateTime");
            _writeElementWithAttribute(_Writer, "qdt", "DateTimeString", "format", "102", _formatDate(document.IssueDateTime.Value));
            _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
        }
        _Writer.WriteEndElement(); // !ram:UltimateCustomerOrderReferencedDocument
    } // !_writeUltimateCustomerOrderReferencedDocument()


    /// <summary>
    /// Writes the reason code of an allowance or charge. In Extended, a charge with a non-VAT tax code
    /// (BT-177-1, BT-193-1, BT-X-616-1; Factur-X 1.10 / ZUGFeRD 2.6) is written as ReasonCode with listID 5153 instead.
    /// </summary>
    private void _writeReasonCode(ProfileAwareXmlTextWriter writer, AbstractTradeAllowanceCharge tradeAllowanceCharge, Profile profile)
    {
        if (tradeAllowanceCharge is TradeCharge { NonVATTaxCode: not null } taxCharge && _Descriptor.Profile == Profile.Extended)
        {
            _writeElementWithAttribute(writer, "ram", "ReasonCode", "listID", "5153", taxCharge.NonVATTaxCode.EnumToString(), Profile.Extended);
        }
        else if (tradeAllowanceCharge is TradeAllowance { ReasonCode: not null } allowance)
        {
            writer.WriteOptionalElementString("ram", "ReasonCode", allowance.ReasonCode.EnumToString<AllowanceReasonCodes>(), profile);
        }
        else if (tradeAllowanceCharge is TradeCharge { ReasonCode: not null } charge)
        {
            writer.WriteOptionalElementString("ram", "ReasonCode", charge.ReasonCode.EnumToString<ChargeReasonCodes>(), profile);
        }
    } // !_writeReasonCode()


    /// <summary>
    /// Writes the amount including VAT of an item price or line allowance/charge
    /// (BT-X-620, BT-X-622, BT-X-625, BT-X-626; Factur-X 1.10 / ZUGFeRD 2.6, Extended)
    /// </summary>
    private void _writeOptionalCategoryTradeTaxIncludingVAT(AbstractTradeAllowanceCharge tradeAllowanceCharge)
    {
        if (!tradeAllowanceCharge.AmountIncludingVAT.HasValue)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "CategoryTradeTax", Profile.Extended);
        _Writer.WriteElementString("ram", "TypeCode", (tradeAllowanceCharge.Tax?.TypeCode ?? TaxTypes.VAT).EnumToString());
        _writeOptionalAdaptiveAmount(_Writer, "ram", "GrandTotalAmount", tradeAllowanceCharge.AmountIncludingVAT, 2, 4);
        _Writer.WriteEndElement(); // !ram:CategoryTradeTax
    } // !_writeOptionalCategoryTradeTaxIncludingVAT()


    /// <summary>
    /// Writes the item gross or net price including VAT (BT-X-619, BT-X-621; Factur-X 1.10 / ZUGFeRD 2.6, Extended)
    /// </summary>
    private void _writeOptionalIncludedTradeTax(decimal? amountIncludingVAT, TaxTypes? taxType)
    {
        if (!amountIncludingVAT.HasValue)
        {
            return;
        }

        _Writer.WriteStartElement("ram", "IncludedTradeTax", Profile.Extended);
        _Writer.WriteElementString("ram", "TypeCode", (taxType ?? TaxTypes.VAT).EnumToString());
        _writeOptionalAdaptiveAmount(_Writer, "ram", "GrandTotalAmount", amountIncludingVAT, 2, 4);
        _Writer.WriteEndElement(); // !ram:IncludedTradeTax
    } // !_writeOptionalIncludedTradeTax()


    /// <summary>
    /// Writes an informative gross or net price with price type code (BT-X-617, BT-X-618; Factur-X 1.10 / ZUGFeRD 2.6, Extended)
    /// </summary>
    private void _writeAdditionalItemPrice(string elementName, ItemPrice price, TradeLineItem tradeLineItem)
    {
        if (price == null)
        {
            return;
        }

        _Writer.WriteStartElement("ram", elementName, Profile.Extended);
        _Writer.WriteElementString("ram", "TypeCode", price.TypeCode.EnumToString());
        _writeOptionalAdaptiveAmount(_Writer, "ram", "ChargeAmount", price.Amount, 2, 4);
        if (price.BasisQuantity.HasValue)
        {
            _writeElementWithAttribute(_Writer, "ram", "BasisQuantity", "unitCode", tradeLineItem.UnitCode.EnumToString(), _formatDecimal(price.BasisQuantity.Value, 4));
        }
        _writeOptionalIncludedTradeTax(price.AmountIncludingVAT, tradeLineItem.TaxType);
        _Writer.WriteEndElement(); // !elementName
    } // !_writeAdditionalItemPrice()


    /// <summary>
    /// In Extended, invoice data sheets (TypeCode 130) of a line can also be referenced in
    /// SpecifiedLineTradeAgreement (BG-X-3). The reference in SpecifiedLineTradeSettlement (BT-128)
    /// does not allow LineID, Name, URIID, attachment or issue date, so documents carrying such
    /// data are written in the trade agreement to avoid losing them.
    /// </summary>
    private bool _isLineAgreementInvoiceDataSheet(AdditionalReferencedDocument document)
    {
        return _EffectiveProfile == Profile.Extended
            && document.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet
            && (!string.IsNullOrWhiteSpace(document.LineID)
                || !string.IsNullOrWhiteSpace(document.Name)
                || !string.IsNullOrWhiteSpace(document.URIID)
                || document.AttachmentBinaryObject != null
                || document.IssueDateTime.HasValue);
    } // !_isLineAgreementInvoiceDataSheet()


    private void _writeAdditionalReferencedDocument(AdditionalReferencedDocument document, Profile profile, string parentElement = "")
    {
        if (string.IsNullOrWhiteSpace(document?.ID))
        {
            return;
        }

        _Writer.WriteStartElement("ram", "AdditionalReferencedDocument", profile);
        _Writer.WriteElementString("ram", "IssuerAssignedID", document.ID);

        var subProfile = profile;
        switch (parentElement)
        {
            case "BT-18-00":
            case "BG-24":
                subProfile = PROFILE_COMFORT_EXTENDED_XRECHNUNG;
                break;
            case "BG-X-3":
                subProfile = Profile.Extended;
                break;
        }
        if (parentElement == "BG-24" || parentElement == "BG-X-3")
        {
            _Writer.WriteOptionalElementString("ram", "URIID", document.URIID, subProfile); // BT-124, BT-X-28
        }
        if (parentElement == "BG-X-3")
        {
            _Writer.WriteOptionalElementString("ram", "LineID", document.LineID, subProfile); // BT-X-29
        }

        if (document.TypeCode.HasValue)
        {
            _Writer.WriteElementString("ram", "TypeCode", document.TypeCode.Value.EnumToString<AdditionalReferencedDocumentTypeCode>());
        }
        else if (parentElement == "BG-24")
        {
            // a supporting document without type code (e.g. read from UBL) is a reference document in CII (BT-122, CII-DT-015)
            _Writer.WriteElementString("ram", "TypeCode", AdditionalReferencedDocumentTypeCode.ReferenceDocument.EnumToString<AdditionalReferencedDocumentTypeCode>());
        }

        if (parentElement == "BG-24" || parentElement == "BG-X-3")
        {
            _Writer.WriteOptionalElementString("ram", "Name", document.Name, subProfile); // BT-123, BT-X-299
        }

        if (document.AttachmentBinaryObject != null)
        {
            _Writer.WriteStartElement("ram", "AttachmentBinaryObject", subProfile); // BT-125, BT-X-31
            _Writer.WriteAttributeString("filename", document.Filename);
            _Writer.WriteAttributeString("mimeCode", MimeTypeMapper.GetMimeType(document.Filename));
            _Writer.WriteValue(Convert.ToBase64String(document.AttachmentBinaryObject));
            _Writer.WriteEndElement(); // !AttachmentBinaryObject()
        }

        // schema order: ReferenceTypeCode follows Name and AttachmentBinaryObject
        // CII-DT-024: ReferenceTypeCode is only allowed in BT-18-00 and BT-128-00 for InvoiceDataSheet
        if (document.ReferenceTypeCode.HasValue
            && (((parentElement == "BT-18-00" || parentElement == "BT-128-00") && document.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet)
                || parentElement == "BG-X-3"))
        {
            _Writer.WriteOptionalElementString("ram", "ReferenceTypeCode", document.ReferenceTypeCode.Value.EnumToString()); // BT-128-1, BT-18-1, BT-X-32
        }

        if (document.IssueDateTime.HasValue)
        {
            _Writer.WriteStartElement("ram", "FormattedIssueDateTime", Profile.Extended);
            _Writer.WriteStartElement("qdt", "DateTimeString");
            _Writer.WriteAttributeString("format", "102");
            _Writer.WriteValue(_formatDate(document.IssueDateTime.Value));
            _Writer.WriteEndElement(); // !qdt:DateTimeString
            _Writer.WriteEndElement(); // !ram:FormattedIssueDateTime
        }

        _Writer.WriteEndElement(); // !ram:AdditionalReferencedDocument
    } // !_writeAdditionalReferencedDocument()


    private static void _writeOptionalAdaptiveValue(ProfileAwareXmlTextWriter writer, decimal? value, int numDecimals = 2, int maxNumDecimals = 4)
    {
        if (!value.HasValue)
        {
            return;
        }

        decimal rounded = Math.Round(value.Value, numDecimals, MidpointRounding.AwayFromZero);
        if (value == rounded)
        {
            writer.WriteValue(_formatDecimal(value.Value, numDecimals));
        }
        else
        {
            writer.WriteValue(_formatDecimal(value.Value, maxNumDecimals));
        }
    } // !_writeOptionalAdaptiveValue()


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

        _writeOptionalAdaptiveValue(writer, value, numDecimals, maxNumDecimals);

        writer.WriteEndElement(); // !tagName
    } // !_writeOptionalAdaptiveAmount()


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
        writer.WriteValue(_formatDecimal(value.Value, numDecimals));
        writer.WriteEndElement(); // !tagName
    } // !_writeOptionalAmount()


    private void _writeAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, decimal defaultValue = 0m, int numDecimals = 2, bool forceCurrency = false, Profile profile = Profile.Unknown)
    {
        writer.WriteStartElement(prefix, tagName, profile);
        if (forceCurrency)
        {
            writer.WriteAttributeString("currencyID", _Descriptor.Currency.EnumToString());
        }
        writer.WriteValue(_formatDecimal(value ?? defaultValue, numDecimals));
        writer.WriteEndElement(); // !tagName
    } // !_writeAmount()


    private static void _writeElementWithAttribute(ProfileAwareXmlTextWriter writer, string prefix, string tagName, string attributeName, string attributeValue, string nodeValue, Profile profile = Profile.Unknown)
    {
        writer.WriteStartElement(prefix, tagName, profile);
        writer.WriteAttributeString(attributeName, attributeValue);
        writer.WriteValue(nodeValue);
        writer.WriteEndElement(); // !tagName
    } // !_writeElementWithAttribute()


    private void _writeOptionalTaxes(ProfileAwareXmlTextWriter writer, InvoiceFormatOptions options)
    {
        // the tax point date (BT-7) applies to the whole invoice, CII allows it only once (CII-SR-461)
        bool taxPointDateWritten = false;
        _Descriptor.GetApplicableTradeTaxes()?.ForEach(tax =>
        {
            _WriteComment(writer, options, InvoiceCommentConstants.ApplicableTradeTaxComment);
            writer.WriteStartElement("ram", "ApplicableTradeTax", ALL_PROFILES ^ Profile.Minimum);

            writer.WriteStartElement("ram", "CalculatedAmount");
            writer.WriteValue(_formatDecimal(tax.TaxAmount));
            writer.WriteEndElement(); // !CalculatedAmount

            writer.WriteElementString("ram", "TypeCode", tax.TypeCode.EnumToString());

            if (_AllowsCiiTaxExemptionReason(tax.CategoryCode))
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

            if (tax.ExemptionReasonCode.HasValue && _AllowsCiiTaxExemptionReason(tax.CategoryCode))
            {
                writer.WriteElementString("ram", "ExemptionReasonCode", tax.ExemptionReasonCode?.EnumToString());
            }

            if (tax.TaxPointDate.HasValue && !taxPointDateWritten)
            {
                taxPointDateWritten = true;
                _Writer.WriteStartElement("ram", "TaxPointDate");
                _Writer.WriteStartElement("udt", "DateString");
                _Writer.WriteAttributeString("format", "102");
                _Writer.WriteValue(_formatDate(tax.TaxPointDate.Value));
                _Writer.WriteEndElement(); // !udt:DateString
                _Writer.WriteEndElement(); // !TaxPointDate
            }
            else if (!tax.TaxPointDate.HasValue && tax.DueDateTypeCode.HasValue) // TaxPointDate and DueDateTypeCode are mutually exclusive
            {
                _Writer.WriteElementString("ram", "DueDateTypeCode", tax.DueDateTypeCode?.EnumToString());
            }

            writer.WriteElementString("ram", "RateApplicablePercent", _formatDecimal(tax.Percent));
            _writeOptionalAmount(writer, "ram", "GrandTotalAmount", tax.BasisAmountIncludingVAT, profile: Profile.Extended); // BT-X-629
            writer.WriteEndElement(); // !ApplicableTradeTax
        });
    } // !_writeOptionalTaxes()


    private static void _writeNotes(ProfileAwareXmlTextWriter writer, List<Note> notes, Profile profile = Profile.Unknown)
    {
        notes?.ForEach(note =>
        {
            writer.WriteStartElement("ram", "IncludedNote", profile);
            if (note.ContentCode.HasValue)
            {
                writer.WriteElementString("ram", "ContentCode", note.ContentCode.EnumToString(), Profile.Extended);
            }
            writer.WriteOptionalElementString("ram", "Content", note.Content);
            if (note.SubjectCode.HasValue)
            {
                writer.WriteElementString("ram", "SubjectCode", note.SubjectCode.EnumToString());
            }
            writer.WriteEndElement();
        });
    } // !_writeNotes()


    private void _writeOptionalLegalOrganization(ProfileAwareXmlTextWriter writer, string prefix, string legalOrganizationTag, LegalOrganization legalOrganization, PartyTypes partyType = PartyTypes.Unknown)
    {
        if (legalOrganization == null)
        {
            return;
        }

        switch (partyType)
        {
            case PartyTypes.SellerTradeParty:
            case PartyTypes.BuyerTradeParty:
                // all profiles
                break;
            case PartyTypes.ShipToTradeParty:
                if (_EffectiveProfile == Profile.Minimum) { return; } // it is also possible to add ShipToTradeParty() to a LineItem. In this case, the correct profile filter is different!
                break;
            case PartyTypes.PayeeTradeParty:
                if (_EffectiveProfile == Profile.Minimum) { return; } // BT-61 / BT-X-508-00
                break;
            case PartyTypes.BuyerAgentTradeParty:
            case PartyTypes.BuyerTaxRepresentativeTradeParty:
            case PartyTypes.InvoiceeTradeParty:
            case PartyTypes.InvoicerTradeParty:
            case PartyTypes.PayerTradeParty:
            case PartyTypes.ProductEndUserTradeParty:
            case PartyTypes.SalesAgentTradeParty:
            case PartyTypes.ShipFromTradeParty:
            case PartyTypes.UltimateShipToTradeParty:
            case PartyTypes.ItemSellerTradeParty: // line level, EXT-FR-FE-167
            case PartyTypes.ManufacturerTradeParty: // line level
                if (_Descriptor.Profile != Profile.Extended) { return; }
                break;
            default:
                return;
        }

        writer.WriteStartElement(prefix, legalOrganizationTag, _EffectiveProfile);
        if (!string.IsNullOrWhiteSpace(legalOrganization.ID?.ID))
        {
            if (legalOrganization.ID.SchemeID.HasValue && !string.IsNullOrWhiteSpace(legalOrganization.ID.SchemeID.Value.EnumToString()))
            {
                writer.WriteStartElement("ram", "ID");
                writer.WriteAttributeString("schemeID", legalOrganization.ID.SchemeID.Value.EnumToString());
                writer.WriteValue(legalOrganization.ID.ID);
                writer.WriteEndElement();
            }
            else
            {
                writer.WriteElementString("ram", "ID", legalOrganization.ID.ID);
            }
        }

        // filter according to https://github.com/stephanstapel/ZUGFeRD-csharp/pull/221
        if ((_Descriptor.Profile == Profile.Extended) ||
            ((partyType == PartyTypes.SellerTradeParty) && (_EffectiveProfile != Profile.Minimum)) ||
            ((partyType == PartyTypes.BuyerTradeParty) && _EffectiveProfile.In(Profile.Comfort, Profile.XRechnung1, Profile.XRechnung, Profile.Extended)))
        {
            writer.WriteOptionalElementString("ram", "TradingBusinessName", legalOrganization.TradingBusinessName, _EffectiveProfile);
        }
        writer.WriteEndElement();
    } // !_writeOptionalLegalOrganization()


    private void _writeOptionalParty(ProfileAwareXmlTextWriter writer, PartyTypes partyType, Party party, Profile profile, Contact contact = null, ElectronicAddress electronicAddress = null, List<TaxRegistration> taxRegistrations = null)
    {
        if (party == null)
        {
            return;
        }

        switch (partyType)
        {
            case PartyTypes.SellerTradeParty:
                writer.WriteStartElement("ram", "SellerTradeParty", profile);
                break;
            case PartyTypes.SellerTaxRepresentativeTradeParty:
                writer.WriteStartElement("ram", "SellerTaxRepresentativeTradeParty", profile);
                break;
            case PartyTypes.BuyerTradeParty:
                writer.WriteStartElement("ram", "BuyerTradeParty", profile);
                break;
            case PartyTypes.ShipToTradeParty:
                writer.WriteStartElement("ram", "ShipToTradeParty", profile);
                break;
            case PartyTypes.UltimateShipToTradeParty:
                writer.WriteStartElement("ram", "UltimateShipToTradeParty", profile);
                break;
            case PartyTypes.ShipFromTradeParty:
                writer.WriteStartElement("ram", "ShipFromTradeParty", profile);
                break;
            case PartyTypes.InvoiceeTradeParty:
                writer.WriteStartElement("ram", "InvoiceeTradeParty", profile);
                break;
            case PartyTypes.PayeeTradeParty:
                writer.WriteStartElement("ram", "PayeeTradeParty", profile);
                break;
            case PartyTypes.PayerTradeParty:
                writer.WriteStartElement("ram", "PayerTradeParty", profile);
                break;
            case PartyTypes.SalesAgentTradeParty:
                writer.WriteStartElement("ram", "SalesAgentTradeParty", profile);
                break;
            case PartyTypes.BuyerTaxRepresentativeTradeParty:
                writer.WriteStartElement("ram", "BuyerTaxRepresentativeTradeParty", profile);
                break;
            case PartyTypes.ProductEndUserTradeParty:
                writer.WriteStartElement("ram", "ProductEndUserTradeParty", profile);
                break;
            case PartyTypes.BuyerAgentTradeParty:
                writer.WriteStartElement("ram", "BuyerAgentTradeParty", profile);
                break;
            case PartyTypes.InvoicerTradeParty:
                writer.WriteStartElement("ram", "InvoicerTradeParty", profile);
                break;
            case PartyTypes.ManufacturerTradeParty:
                writer.WriteStartElement("ram", "ManufacturerTradeParty", profile);
                break;
            case PartyTypes.ItemSellerTradeParty:
                writer.WriteStartElement("ram", "ItemSellerTradeParty", profile);
                break;
            default:
                return;
        }

        if (!string.IsNullOrWhiteSpace(party.ID?.ID))
        {
            writer.WriteOptionalElementString("ram", "ID", party.ID.ID, ALL_PROFILES ^ Profile.Minimum);
        }
        else if (!string.IsNullOrWhiteSpace(party.GlobalID?.ID) && !party.GlobalID.SchemeID.HasValue)
        {
            // a global ID needs a scheme; without one it is kept as the party identifier (e.g. BT-29), which
            // may be the only seller identifier (BR-CO-26)
            writer.WriteOptionalElementString("ram", "ID", party.GlobalID.ID, ALL_PROFILES ^ Profile.Minimum);
        }

        if (!string.IsNullOrWhiteSpace(party.GlobalID?.ID) && party.GlobalID.SchemeID.HasValue)
        {
            writer.WriteStartElement("ram", "GlobalID", ALL_PROFILES ^ Profile.Minimum);
            writer.WriteAttributeString("schemeID", party.GlobalID.SchemeID.Value.EnumToString());
            writer.WriteValue(party.GlobalID.ID);
            writer.WriteEndElement();
        }

        writer.WriteOptionalElementString("ram", "Name", party.Name);
        writer.WriteOptionalElementString("ram", "Description", party.Description, PROFILE_COMFORT_EXTENDED_XRECHNUNG); // BT-33

        _writeOptionalLegalOrganization(writer, "ram", "SpecifiedLegalOrganization", party.SpecifiedLegalOrganization, partyType);
        _writeOptionalContact(writer, "ram", "DefinedTradeContact", contact, PROFILE_COMFORT_EXTENDED_XRECHNUNG);

        // Minimum only allows CountryID within PostalTradeAddress
        if ((_Descriptor.Profile == Profile.Extended) || partyType.In(PartyTypes.BuyerTradeParty, PartyTypes.SellerTradeParty, PartyTypes.SellerTaxRepresentativeTradeParty, PartyTypes.BuyerTaxRepresentativeTradeParty, PartyTypes.ShipToTradeParty, PartyTypes.ShipToTradeParty, PartyTypes.UltimateShipToTradeParty, PartyTypes.SalesAgentTradeParty))
        {
            writer.WriteStartElement("ram", "PostalTradeAddress");
            writer.WriteOptionalElementString("ram", "PostcodeCode", party.Postcode, ALL_PROFILES ^ Profile.Minimum); // buyer: BT-53
            string lineOneValue = !string.IsNullOrWhiteSpace(party.Street2) ? party.Street2 : (!string.IsNullOrWhiteSpace(party.ContactName) ? party.ContactName : party.Street);
            string lineTwoValue = (!string.IsNullOrWhiteSpace(party.Street2) || !string.IsNullOrWhiteSpace(party.ContactName)) ? party.Street : null;
            writer.WriteOptionalElementString("ram", "LineOne", lineOneValue, ALL_PROFILES ^ Profile.Minimum); // buyer: BT-50
            writer.WriteOptionalElementString("ram", "LineTwo", lineTwoValue, ALL_PROFILES ^ Profile.Minimum); // buyer: BT-51
            writer.WriteOptionalElementString("ram", "LineThree", party.AddressLine3, ALL_PROFILES ^ Profile.Minimum); // buyer: BT-163
            writer.WriteOptionalElementString("ram", "CityName", party.City, ALL_PROFILES ^ Profile.Minimum); // buyer: BT-52

            if (party.Country != null)
            {
                writer.WriteElementString("ram", "CountryID", party.Country.Value.EnumToString()); // buyer: BT-55
            }

            writer.WriteOptionalElementString("ram", "CountrySubDivisionName", party.CountrySubdivisionName, ALL_PROFILES ^ Profile.Minimum); // BT-79
            writer.WriteEndElement(); // !PostalTradeAddress
        }

        if (!string.IsNullOrWhiteSpace(electronicAddress?.Address))
        {
            writer.WriteStartElement("ram", "URIUniversalCommunication", ALL_PROFILES ^ Profile.Minimum);
            writer.WriteStartElement("ram", "URIID");
            writer.WriteAttributeString("schemeID", electronicAddress.ElectronicAddressSchemeID.EnumToString());
            writer.WriteValue(electronicAddress.Address);
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        if (taxRegistrations?.Count > 0)
        {
            // for seller: BT-31
            // for buyer : BT-48
            foreach (TaxRegistration taxRegistration in taxRegistrations.Where(tr => !string.IsNullOrWhiteSpace(tr.No)))
            {
                // FC (BT-32) is allowed for SellerTradeParty in all profiles, from Minimum to Extended,
                // and for the seller on line level (BT-X-588) and the manufacturer (BT-X-615) in Extended (BR-FXEXT-03).
                if (taxRegistration.SchemeID == TaxRegistrationSchemeID.FC
                    && !partyType.In(PartyTypes.SellerTradeParty, PartyTypes.ItemSellerTradeParty, PartyTypes.ManufacturerTradeParty))
                {
                    continue;
                }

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

        writer.WriteEndElement(); // !*Party
    } // !_writeOptionalParty()


    /// <summary>
    /// BR-S-10, BR-Z-10, BR-AF-10 and BR-AG-10 forbid an exemption reason on these categories up to EN 16931.
    /// The Factur-X / ZUGFeRD Extended rules do not contain them, and the official Extended samples use the reason
    /// (e.g. as a reference key on category S in the multi-seller use cases), so it is kept there.
    /// </summary>
    private bool _AllowsCiiTaxExemptionReason(TaxCategoryCodes? categoryCode)
    {
        return _Descriptor.Profile == Profile.Extended || _AllowsTaxExemptionReason(categoryCode);
    } // !_AllowsCiiTaxExemptionReason()


    private void _writeOptionalContact(ProfileAwareXmlTextWriter writer, string prefix, string contactTag, Contact contact, Profile profile = Profile.Unknown)
    {
        if (contact == null)
        {
            return;
        }

        writer.WriteStartElement(prefix, contactTag, profile);

        writer.WriteOptionalElementString("ram", "PersonName", contact.Name);

        // PersonName and DepartmentName are both the contact point (BT-41 / BT-56), which EN 16931 allows only once
        // (CII-SR-465 / CII-SR-466, errors in XRechnung and Factur-X EN 16931). Only EXTENDED may carry both.
        if (_EffectiveProfile == Profile.Extended || string.IsNullOrWhiteSpace(contact.Name))
        {
            writer.WriteOptionalElementString("ram", "DepartmentName", contact.OrgUnit);
        }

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
    } // !_writeOptionalContact()


    /// <summary>
    /// This function is implemented in class InvoiceDescriptor23Writer.
    /// </summary>
    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        return false;
    } // !Validate()
}
