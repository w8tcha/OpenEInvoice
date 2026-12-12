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
using System.Linq;


namespace OpenEInvoice;

/// <summary>
///  Structure holding item information
///
/// Please note that you might use the object that is returned from InvoiceDescriptor.AddTradeLineItem(...) and use it
/// to e.g. add an allowance charge using lineItem.AddTradeAllowance(...)
/// </summary>
/// <remarks>
/// Creates a new trade line item with the specified line identifier
/// </remarks>
/// <param name="lineId">The unique identifier for this trade line item</param>
public class TradeLineItem(string lineId)
{
    /// <summary>
    /// The identification of articles based on a registered scheme
    ///
    /// The global identifier of the article is a globally unique identifier of the product being assigned to it by its
    /// producer, bases on the rules of a global standardisation body.
    ///
    /// BT-157
    /// </summary>
    public GlobalID GlobalID { get; set; } = new GlobalID();

    /// <summary>
    /// An identification of the item assigned by the seller.
    ///
    /// BT-155
    /// </summary>
    public string SellerAssignedID { get; set; }

    /// <summary>
    /// An identification of the item assigned by the buyer.
    ///
    /// BT-156
    /// </summary>
    public string BuyerAssignedID { get; set; }

    /// <summary>
    /// An identifier, assigned by the Industry, for the item.
    /// </summary>
    public string IndustryAssignedID { get; set; }

    /// <summary>
    /// A unique model identifier for this item.
    /// </summary>
    public string ModelID { get; set; }

    /// <summary>
    /// A batch identifier for this item.
    /// </summary>
    public string BatchID { get; set; }
        
    /// <summary>
    /// The brand name, expressed as text, for this item.
    /// </summary>
    public string BrandName { get; set; }
        
    /// <summary>
    /// A group of business terms providing information about properties of the goods and services ordered.
    /// </summary>
    public string ModelName { get; set; }

    /// <summary>
    /// An item’s name
    ///
    /// BT-153
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The description of an item
    ///
    /// The item’s description makes it possible to describe a product and its properties more comprehensively
    /// than would be possible with just the article name.
    ///
    /// BT-154
    /// </summary>
    public string Description { get; set; }        

    /// <summary>
    /// Invoiced quantity
    ///
    /// BT-129
    /// </summary>
    public decimal BilledQuantity { get; set; }

    /// <summary>
    /// No charge quantity
    ///
    /// BT-X-46
    /// </summary>
    public decimal? ChargeFreeQuantity { get; set; }

    /// <summary>
    /// Package quantity
    ///
    /// BT-X-47
    /// </summary>
    public decimal? PackageQuantity { get; set; }

    /// <summary>
    /// Invoice line net amount including (!) trade allowance charges for the line item
    ///
    /// BT-131
    /// </summary>
    public decimal? LineTotalAmount { get; set; }

    /// <summary>
    /// Total amount of the allowances and charges at line level
    ///
    /// Only available in the Extended profile. Profiles according to EN 16931 do not use this field.
    /// </summary>
    public decimal? TotalAllowanceChargeAmount { get; set; }

    /// <summary>
    /// Detailed information about the invoicing period
    ///
    /// Invoicing period start date
    ///
    /// BT-134
    /// </summary>
    public DateTime? BillingPeriodStart { get; set; }

    /// <summary>
    /// Detailed information about the invoicing period
    ///
    /// Invoicing period end date
    ///
    /// BT-135
    /// </summary>
    public DateTime? BillingPeriodEnd { get; set; }

    /// <summary>
    /// The code valid for the invoiced goods sales tax category
    ///
    /// BT-151
    /// </summary>
    public TaxCategoryCodes? TaxCategoryCode { get; set; }

    /// <summary>
    /// Tax rate
    ///
    /// BT-152
    /// </summary>
    public decimal TaxPercent { get; set; }

    /// <summary>
    /// Tax type
    ///
    /// BT-151-0
    /// </summary>
    public TaxTypes? TaxType { get; set; } = TaxTypes.VAT;

    /// <summary>
    /// Exemption Reason Text for no Tax
    /// 
    /// BT-X-96
    /// </summary>
    public string TaxExemptionReason { get; set; }

    /// <summary>
    /// ExemptionReasonCode for no Tax
    /// 
    /// BT-X-97
    /// </summary>
    public TaxExemptionReasonCodes? TaxExemptionReasonCode { get; set; }

    /// <summary>
    /// Included amount
    ///
    /// BT-149
    /// </summary>
    public decimal? NetQuantity { get; set; }

    /// <summary>
    /// Net unit price of the item
    ///
    /// BT-146
    /// </summary>        
    public decimal NetUnitPrice { get; set; }

    /// <summary>
    /// The number of item units to which the gross unit price applies.
    /// if *Gross*UnitPrice is present and NetQuantity is filled, should be equal to NetQuantity
    /// BT-149-1
    /// </summary>
    public decimal? GrossQuantity { get; set; }

    /// <summary>
    /// Item gross price including VAT. Informative, for invoices that are based on prices including VAT.
    ///
    /// BT-X-621 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public decimal? GrossUnitPriceIncludingVAT { get; set; }

    /// <summary>
    /// Item net price including VAT. Informative, for invoices that are based on prices including VAT.
    ///
    /// BT-X-619 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public decimal? NetUnitPriceIncludingVAT { get; set; }

    /// <summary>
    /// Additional gross prices that are given for information only, e.g. the old or the new price.
    /// The schema allows at most two of them besides the applied gross price (GrossUnitPrice).
    ///
    /// BT-148-00 with BT-X-617 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public List<ItemPrice> AdditionalGrossPrices { get; internal set; } = [];

    /// <summary>
    /// Additional net prices that are given for information only, e.g. the old or the new price.
    /// The schema allows at most two of them besides the applied net price (NetUnitPrice).
    ///
    /// BT-146-00 with BT-X-618 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public List<ItemPrice> AdditionalNetPrices { get; internal set; } = [];

    /// <summary>
    /// Item effective net price, e.g. after deduction of allowances that are not part of the net price
    ///
    /// BT-X-623 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public decimal? EffectiveNetUnitPrice { get; set; }

    /// <summary>
    /// The number of item units to which the effective net price applies; the unit code of the line is used
    ///
    /// BT-X-624 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public decimal? EffectiveNetQuantity { get; set; }

    /// <summary>
    /// Gross unit price of the item
    ///
    /// BT-148
    /// </summary>
    public decimal? GrossUnitPrice { get; set; }

    /// <summary>
    /// Item Base Quantity Unit Code
    ///
    /// BT-130
    /// </summary>
    public QuantityCodes? UnitCode { get; set; }

    /// <summary>
    /// Charge Free Quantity Unit Code
    /// 
    /// BT-X-46-0
    /// </summary>
    public QuantityCodes? ChargeFreeUnitCode { get; set; }

    /// <summary>
    /// Package Quantity Unit Code
    /// 
    /// BT-X-47-0
    /// </summary>
    public QuantityCodes? PackageUnitCode { get; set; }

    /// <summary>
    /// Identifier of the invoice line item
    ///
    /// BT-126
    /// </summary>
    public AssociatedDocument AssociatedDocument { get; internal set; } = new AssociatedDocument(lineId);

    /// <summary>
    /// Detailed information about the actual Delivery
    ///
    /// BT-X-85
    /// </summary>
    public DateTime? ActualDeliveryDate { get; set; }

    /// <summary>
    /// Details of the associated order
    ///
    /// BT-132
    /// </summary>
    public BuyerOrderReferencedDocument BuyerOrderReferencedDocument { get; set; }

    /// <summary>
    /// Details of the associated order confirmation (seller's order)
    ///
    /// BT-X (item level)
    /// </summary>
    public SellerOrderReferencedDocument SellerOrderReferencedDocument { get; set; }

    /// <summary>
    /// Detailed information about the corresponding delivery note
    ///
    /// BG-X-83
    /// </summary>
    public DeliveryNoteReferencedDocument DeliveryNoteReferencedDocument { get; set; }

    /// <summary>
    /// Details of the associated contract
    ///
    /// BG-X-2
    /// </summary>
    public ContractReferencedDocument ContractReferencedDocument { get; set; }

    /// <summary>
    /// Details of an additional document reference
    ///
    /// Marked as internal so it can be accessed by the readers and writers
    /// </summary>
    public List<AdditionalReferencedDocument> AdditionalReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// A group of business terms providing information about the applicable surcharges or discounts on the total amount of the invoice
    ///
    /// Now private. Please use GetTradeAllowanceCharges() instead
    /// </summary>
    public List<AbstractTradeAllowanceCharge> TradeAllowanceCharges { get; internal set; } = [];

    /// <summary>
    /// A group of business terms providing information about the applicable surcharges or discounts on the total amount of the invoice item
    ///
    /// Now private. Please use GetSpecifiedTradeAllowanceCharges() instead
    ///
    /// BG-27 / BG-28
    /// </summary>
    public List<AbstractTradeAllowanceCharge> SpecifiedTradeAllowanceCharges { get; internal set; } = [];

    /// <summary>
    /// Detailed information on the accounting reference
    ///
    /// BT-19-00
    /// </summary>
    public List<ReceivableSpecifiedTradeAccountingAccount> ReceivableSpecifiedTradeAccountingAccounts { get; set; } =
        [];

    /// <summary>
    /// Included Items referenced from this trade product.
    ///
    /// BG-X-1
    /// </summary>
    public List<IncludedReferencedProduct> IncludedReferencedProducts { get; internal set; } = [];

    /// <summary>
    /// Additional product information
    ///
    /// BG-32
    /// </summary>
    public List<ApplicableProductCharacteristic> ApplicableProductCharacteristics { get; internal set; } = [];


    /// <summary>
    /// Detailed information on the item classification
    ///
    /// BG-158
    /// </summary>
    public List<DesignatedProductClassification> DesignatedProductClassifications { get; internal set; } = [];

    /// <summary>
    /// Detailed information on the item origin country
    /// BT-159
    /// </summary>
    public CountryCodes? OriginTradeCountry { get; set; }

    /// <summary>
    /// Line amount including tax, written to UBL as cac:ItemPriceExtension/cbc:Amount in the invoice currency.
    ///
    /// Peppol PINT AE: invoice line amount (BTAE-10). If it is empty, the UBL writer calculates it for PINT AE as
    /// line net amount plus <see cref="LineTaxAmount"/>.
    /// </summary>
    public decimal? LineTotalAmountIncludingTax { get; set; }

    /// <summary>
    /// Tax amount of the line, written to UBL as cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount in the invoice currency.
    ///
    /// Peppol PINT AE: VAT line amount (BTAE-08). If it is empty, the UBL writer calculates it for PINT AE from the
    /// line net amount and the tax rate (zero for zero rated and reverse charge lines, none for exempt lines).
    /// </summary>
    public decimal? LineTaxAmount { get; set; }

    /// <summary>
    /// Item type code, written to UBL as cac:CommodityClassification/cbc:CommodityCode.
    ///
    /// Peppol PINT AE: item type (BTAE-13), "G" (goods), "S" (services) or "B" (both).
    /// </summary>
    public string ItemTypeCode { get; set; }

    /// <summary>
    /// Nature code of the item, written to UBL as cac:CommodityClassification/cbc:NatureCode.
    ///
    /// Peppol PINT AE: type of goods or services under the reverse charge mechanism (BTAE-09), e.g. "DL8.48.8.2"
    /// (electronic devices).
    /// </summary>
    public string NatureCode { get; set; }

    /// <summary>
    /// Service accounting code, written to UBL as cac:AdditionalItemIdentification/cbc:ID with scheme "SAC".
    ///
    /// Peppol PINT AE: service accounting code (BTAE-17), required for services.
    /// </summary>
    public string ServiceAccountingCode { get; set; }

    /// <summary>
    /// Batch or lot number, written to UBL as cac:ItemInstance/cac:LotIdentification/cbc:LotNumberID.
    ///
    /// Peppol PINT AE: batch number (BTAE-24).
    /// </summary>
    public string LotNumber { get; set; }

    /// <summary>
    /// Further taxes on this line besides the main tax category (TaxCategoryCode, TaxPercent),
    /// e.g. the Malaysian tourism tax. Only written for Peppol PINT, see <see cref="TradeLineItemTax"/>.
    /// </summary>
    public List<TradeLineItemTax> AdditionalTaxes { get; set; } = new List<TradeLineItemTax>();

    /// <summary>
    /// Fiscal operation code of the line, e.g. the Brazilian CFOP (NF-e, four digits such as 5102 for the sale of goods within the state).
    /// Written only to the national formats that use it; NF-e derives it from the operation if it is empty.
    /// </summary>
    public string FiscalOperationCode { get; set; }

    /// <summary>
    /// Manufacturer of the item, e.g. in case of multiple sellers
    ///
    /// BG-X-93 (Factur-X 1.09+ / ZUGFeRD 2.5+, Extended profile only)
    /// </summary>
    public Party Manufacturer { get; set; }

    /// <summary>
    /// Contact of the manufacturer
    ///
    /// BG-X-94
    /// </summary>
    public Contact ManufacturerContact { get; set; }

    /// <summary>
    /// Electronic address of the manufacturer
    ///
    /// BT-X-613
    /// </summary>
    public ElectronicAddress ManufacturerElectronicAddress { get; set; }

    /// <summary>
    /// Tax registrations of the manufacturer (VAT ID and/ or local tax ID)
    ///
    /// BT-X-614, BT-X-615
    /// </summary>
    public List<TaxRegistration> ManufacturerTaxRegistrations { get; internal set; } = [];

    /// <summary>
    /// Seller of this line if it differs from the seller of the invoice, e.g. on marketplaces
    ///
    /// BG-X-90 (Extended profile only)
    /// </summary>
    public Party ItemSeller { get; set; }

    /// <summary>
    /// Contact of the seller of this line
    ///
    /// BG-X-91
    /// </summary>
    public Contact ItemSellerContact { get; set; }

    /// <summary>
    /// Electronic address of the seller of this line
    ///
    /// BT-X-586
    /// </summary>
    public ElectronicAddress ItemSellerElectronicAddress { get; set; }

    /// <summary>
    /// Tax registrations of the seller of this line (VAT ID and/ or local tax ID)
    ///
    /// BT-X-587, BT-X-588
    /// </summary>
    public List<TaxRegistration> ItemSellerTaxRegistrations { get; internal set; } = [];

    /// <summary>
    /// References to preceding invoices on line level, e.g. the advance invoices that are settled with this line
    ///
    /// BG-X-48 (Extended profile only)
    /// </summary>
    public List<InvoiceReferencedDocument> InvoiceReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// Orders of the final customer that this line belongs to
    ///
    /// BG-X-5 (Extended profile only)
    /// </summary>
    public List<UltimateCustomerOrderReferencedDocument> UltimateCustomerOrderReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// Recipient of the delivered goods. This party is optional and is written in Extended profile only
    ///
    /// BG-X-7
    /// </summary>
    public Party ShipTo { get; set; }


    /// <summary>
    /// Detailed information on the deviating final recipient. This party is optional and only relevant for Extended profile
    ///
    /// BG-X-10
    /// </summary>
    public Party UltimateShipTo { get; set; }


    /// <summary>
    /// Adds an allowance on item level, attaching it to the corresponding item.
    ///
    /// The amounts are per unit, not for the whole item.
    /// </summary>
    /// <param name="currency">Currency of the allowance</param>
    /// <param name="basisAmount">Basis aount for the allowance, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual allowance amount</param>
    /// <param name="reason">Reason for the allowance </param>
    /// <param name="reasonCode">Reason code for the allowance</param>
    public TradeLineItem AddTradeAllowance(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        string reason, AllowanceReasonCodes? reasonCode = null)
    {
        TradeAllowanceCharges.Add(new TradeAllowance()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddTradeAllowance()


    /// <summary>
    /// Adds a charge on item level, attaching it to the corresponding item.
    ///
    /// The amounts are per unit, not for the whole item.
    /// </summary>
    /// <param name="currency">Currency of the surcharge</param>
    /// <param name="basisAmount">Basis aount for the surcharge, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual surcharge amount</param>        
    /// <param name="reason">Reason for the surcharge</param>
    /// <param name="reasonCode">Optional reason code for the surcharge</param>
    public TradeLineItem AddTradeCharge(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        string reason, ChargeReasonCodes? reasonCode = null)
    {
        TradeAllowanceCharges.Add(new TradeCharge()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddTradeAllowanceCharge()        


    /// <summary>
    /// Adds an allowance on item level, attaching it to the corresponding item.
    ///
    /// The amounts are per unit, not for the whole item.
    /// </summary>
    /// <param name="currency">Currency of the allowance</param>
    /// <param name="basisAmount">Basis aount for the allowance, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual allowance amount</param>
    /// <param name="allowancePercentage">Actual allowance percentage</param>
    /// <param name="reason">Reason for the allowance</param>
    /// <param name="reasonCode">Reason code for the allowance</param>
    public TradeLineItem AddTradeAllowance(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        decimal? allowancePercentage, string reason, AllowanceReasonCodes? reasonCode = null)
    {
        TradeAllowanceCharges.Add(new TradeAllowance()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            ChargePercentage = allowancePercentage,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddTradeAllowance()


    /// <summary>
    /// Adds a charge on item level, attaching it to the corresponding item.
    ///
    /// The amounts are per unit, not for the whole item.
    /// </summary>        
    /// <param name="currency">Currency of the surcharge</param>
    /// <param name="basisAmount">Basis aount for the surcharge, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual surcharge amount</param>
    /// <param name="chargePercentage">Actual surcharge charge percentage</param>
    /// <param name="reason">Reason for the surcharge</param>
    /// <param name="reasonCode">Reason code for the surcharge</param>
    public TradeLineItem AddTradeCharge(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        decimal? chargePercentage, string reason, ChargeReasonCodes? reasonCode = null)
    {
        TradeAllowanceCharges.Add(new TradeCharge()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            ChargePercentage = chargePercentage,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddTradeCharge()


    /// <summary>
    /// Returns all trade allowance charges for the trade line item
    /// </summary>
    /// <returns>The allowances and charges of the line</returns>
    public IList<AbstractTradeAllowanceCharge> GetTradeAllowanceCharges()
    {
        return TradeAllowanceCharges;
    } // !GetTradeAllowanceCharges()


    /// <summary>
    /// Returns all trade allowances for the trade line item
    /// </summary>
    public IList<TradeAllowance> GetTradeAllowances()
    {
        return [.. TradeAllowanceCharges.OfType<TradeAllowance>()];
    } // !GetTradeAllowances()


    /// <summary>
    /// Returns all trade charges for the trade line item
    /// </summary>
    public IList<TradeCharge> GetTradeCharges()
    {
        return [.. TradeAllowanceCharges.OfType<TradeCharge>()];
    } // !GetTradeCharges()


    /// <summary>
    /// As an allowance or charge on total item price, attaching it to the corresponding item.                
    /// <param name="currency">Currency of the allowance</param>
    /// <param name="basisAmount">Basis aount for the allowance, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual allowance amount</param>
    /// <param name="reason">Reason for the allowance</param>
    /// <param name="reasonCode">Reason code for the allowance</param>
    /// </summary>
    public TradeLineItem AddSpecifiedTradeAllowance(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        string reason,
        AllowanceReasonCodes? reasonCode = null)
    {
        SpecifiedTradeAllowanceCharges.Add(new TradeAllowance()
        {                
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddSpecifiedTradeAllowance()


    /// <summary>
    /// Adds a charge on total item price, attaching it to the corresponding item.
    /// </summary>        
    /// <param name="currency">Currency of the surcharge</param>
    /// <param name="basisAmount">Basis aount for the surcharge, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual surcharge amount</param>
    /// <param name="reason">Reason for the surcharge</param>
    /// <param name="reasonCode">Optional reason code for the surcharge</param>
    public TradeLineItem AddSpecifiedTradeCharge(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        string reason,
        ChargeReasonCodes? reasonCode = null)
    {
        SpecifiedTradeAllowanceCharges.Add(new TradeCharge()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddSpecifiedTradeCharge()


    /// <summary>
    /// Adds an allowance on total item price, attaching it to the corresponding item.
    /// </summary>
    /// <param name="currency">Currency of the allowance</param>
    /// <param name="basisAmount">Basis aount for the allowance, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual allowance amount</param>
    /// <param name="chargePercentage">Actual allowance charge percentage</param>
    /// <param name="reason">Reason for the allowance</param>
    /// <param name="reasonCode">Optional reason code for the allowance</param>
    public TradeLineItem AddSpecifiedTradeAllowance(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        decimal? chargePercentage, string reason,
        AllowanceReasonCodes? reasonCode = null)
    {
        SpecifiedTradeAllowanceCharges.Add(new TradeAllowance()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            ChargePercentage = chargePercentage,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddSpecifiedTradeAllowance()


    /// <summary>
    /// Adds a charge on total item price, attaching it to the corresponding item.
    /// </summary>
    /// <param name="currency">Currency of the surcharge</param>
    /// <param name="basisAmount">Basis aount for the surcharge, typicalls the net amount of the item</param>
    /// <param name="actualAmount">The actual surcharge amount</param>
    /// <param name="chargePercentage">Actual surcharge charge percentage</param>
    /// <param name="reason">Reason for the surcharge</param>
    /// <param name="reasonCode">Optional reason code for the surcharge</param>
    public TradeLineItem AddSpecifiedTradeCharge(CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
        decimal? chargePercentage, string reason,
        ChargeReasonCodes? reasonCode = null)
    {
        SpecifiedTradeAllowanceCharges.Add(new TradeCharge()
        {
            Currency = currency,
            ActualAmount = actualAmount,
            BasisAmount = basisAmount,
            ChargePercentage = chargePercentage,
            Reason = reason,
            ReasonCode = reasonCode
        });
        return this;
    } // !AddSpecifiedTradeCharge()


    /// <summary>
    /// Returns all specified trade allowances for the trade line item
    /// </summary>
    /// <returns>The allowances of the line</returns>
    public IList<TradeAllowance> GetSpecifiedTradeAllowances()
    {
        return
        [
            .. SpecifiedTradeAllowanceCharges.OfType<TradeAllowance>()
        ];
    } // !GetSpecifiedTradeAllowances()


    /// <summary>
    /// Returns all specified trade charges for the trade line item
    /// </summary>
    /// <returns>The charges of the line</returns>
    public IList<TradeCharge> GetSpecifiedTradeCharges()
    {
        return [.. SpecifiedTradeAllowanceCharges.OfType<TradeCharge>()];
    } // !GetSpecifiedTradeAllowanceCharges()


    /// <summary>
    /// The value given here refers to the superior line. In this way, a hierarchy tree of invoice items can be mapped.
    /// 
    /// BT-X-304
    /// </summary>
    public TradeLineItem SetParentLineId(string parentLineId)
    {
        AssociatedDocument.ParentLineID = parentLineId;
        return this;
    }

    /// <summary>
    /// Sets the status code and reason code for this trade line item
    /// </summary>
    /// <param name="lineStatusCode">The status code for this line</param>
    /// <param name="lineStatusReasonCode">The reason code explaining the status</param>
    public TradeLineItem SetLineStatus(LineStatusCodes lineStatusCode, LineStatusReasonCodes lineStatusReasonCode)
    {
        AssociatedDocument.SetLineStatus(lineStatusCode, lineStatusReasonCode);
        return this;
    }


    /// <summary>
    /// Sets the delivery note reference information for this trade line item. BG-X-83
    /// Only available in Extended profile.
    /// </summary>
    /// <param name="deliveryNoteId">The identifier of the delivery note. BT-X-92</param>
    /// <param name="deliveryNoteDate">The date of the delivery note. BT-X-94</param>
    /// <param name="deliveryNoteReferencedLineId">The identifier of the delivery note item. BT-X-93</param>
    public TradeLineItem SetDeliveryNoteReferencedDocument(string deliveryNoteId, DateTime? deliveryNoteDate, string deliveryNoteReferencedLineId = null)
    {
        DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
        {
            ID = deliveryNoteId,
            IssueDateTime = deliveryNoteDate,
            LineID = deliveryNoteReferencedLineId
        };
        return this;
    } // !SetDeliveryNoteReferencedDocument()


    /// <summary>
    /// Adds an additional reference document with basic information
    /// </summary>
    /// <param name="id">Document identifier</param>
    /// <param name="typeCode">Type of the document</param>
    /// <param name="code">Reference type code</param>
    /// <param name="issueDateTime">Issue date and time of the document</param>
    public TradeLineItem AddAdditionalReferencedDocument(string id, AdditionalReferencedDocumentTypeCode typeCode, ReferenceTypeCodes? code = null, DateTime? issueDateTime = null)
    {
        AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
        {
            ID = id,
            IssueDateTime = issueDateTime,
            TypeCode = typeCode,
            ReferenceTypeCode = code
        });
        return this;
    } // !AddAdditionalReferencedDocument()


    /// <summary>
    /// Adds a referenced product that is included in this trade line item
    /// </summary>
    /// <param name="name">Name of the included product</param>
    /// <param name="unitQuantity">Quantity of the included product</param>
    /// <param name="quantityCodes">Unit code for the quantity</param>
    public TradeLineItem AddIncludedReferencedProduct(string name, decimal? unitQuantity = null, QuantityCodes? quantityCodes = null)
    {
        IncludedReferencedProducts.Add(new IncludedReferencedProduct()
        {
            Name = name,
            UnitQuantity = unitQuantity,
            UnitCode = quantityCodes
        });
        return this;
    } // !AddIncludedReferencedProduct()


    /// <summary>
    /// Add an additional reference document
    /// </summary>
    /// <param name="id">Document number such as delivery note no or credit memo no</param>
    /// <param name="typeCode">The type of the document, e.g. InvoiceDataSheet (130) or ReferenceDocument (916)</param>
    /// <param name="issueDateTime">Document Date</param>
    /// <param name="name">A description of the document</param>
    /// <param name="referenceTypeCode">Type of the referenced document</param>
    /// <param name="attachmentBinaryObject">The document itself as attachment; null for none</param>
    /// <param name="filename">The file name of the attachment</param>
    /// <param name="uriID">An URL where the document can be found</param>
    /// <param name="lineID">The line in the referenced document</param>
    public TradeLineItem AddAdditionalReferencedDocument(string id, AdditionalReferencedDocumentTypeCode typeCode, DateTime? issueDateTime = null,
        string name = null, ReferenceTypeCodes? referenceTypeCode = null, byte[] attachmentBinaryObject = null,
        string filename = null, string uriID = null, string lineID = null)
    {
        AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
        {
            ReferenceTypeCode = referenceTypeCode,
            ID = id,
            IssueDateTime = issueDateTime,
            Name = name,
            AttachmentBinaryObject = attachmentBinaryObject,
            Filename = filename,
            TypeCode = typeCode,
            URIID = uriID,
            LineID = lineID
        });
        return this;
    } // !AddAdditionalReferencedDocument()


    /// <summary>
    /// Adds a reference to a preceding invoice on line level, e.g. an advance invoice that is settled with this line.
    ///
    /// BG-X-48 (Extended profile only)
    /// </summary>
    /// <param name="id">Number of the preceding invoice (BT-X-331)</param>
    /// <param name="issueDateTime">Issue date of the preceding invoice (BT-X-333)</param>
    /// <param name="typeCode">Type of the preceding invoice (BT-X-332)</param>
    /// <param name="lineID">Referenced line of the preceding invoice (BT-X-540)</param>
    /// <returns>The trade line item, for fluent use</returns>
    public TradeLineItem AddInvoiceReferencedDocument(string id, DateTime? issueDateTime = null, InvoiceType? typeCode = null, string lineID = null)
    {
        InvoiceReferencedDocuments.Add(new InvoiceReferencedDocument()
        {
            ID = id,
            IssueDateTime = issueDateTime,
            TypeCode = typeCode,
            LineID = lineID
        });
        return this;
    } // !AddInvoiceReferencedDocument()


    /// <summary>
    /// Adds a reference to an order of the final customer that this line belongs to
    ///
    /// BG-X-5 (Extended profile only)
    /// </summary>
    /// <param name="id">Order number of the final customer (BT-X-43)</param>
    /// <param name="issueDateTime">Order date (BT-X-45)</param>
    /// <param name="lineID">Line of the final customer's order (BT-X-44)</param>
    /// <returns>The trade line item, for fluent use</returns>
    public TradeLineItem AddUltimateCustomerOrderReferencedDocument(string id, DateTime? issueDateTime = null, string lineID = null)
    {
        UltimateCustomerOrderReferencedDocuments.Add(new UltimateCustomerOrderReferencedDocument()
        {
            ID = id,
            IssueDateTime = issueDateTime,
            LineID = lineID
        });
        return this;
    } // !AddUltimateCustomerOrderReferencedDocument()


    /// <summary>
    /// Returns the references to orders of the final customer
    ///
    /// BG-X-5
    /// </summary>
    /// <returns>List of references</returns>
    public List<UltimateCustomerOrderReferencedDocument> GetUltimateCustomerOrderReferencedDocuments()
    {
        return UltimateCustomerOrderReferencedDocuments;
    } // !GetUltimateCustomerOrderReferencedDocuments()


    /// <summary>
    /// Returns the references to preceding invoices on line level
    ///
    /// BG-X-48
    /// </summary>
    /// <returns>List of invoice references</returns>
    public List<InvoiceReferencedDocument> GetInvoiceReferencedDocuments()
    {
        return InvoiceReferencedDocuments;
    } // !GetInvoiceReferencedDocuments()


    /// <summary>
    /// Returns all additional referenced documents for the trade line item
    /// </summary>
    /// <returns>The additional referenced documents of the line</returns>
    public IList<AdditionalReferencedDocument> GetAdditionalReferencedDocuments()
    {
        return AdditionalReferencedDocuments;
    } // !GetAdditionalReferencedDocuments()


    /// <summary>
    /// Sets a purchase order line reference. BT-132
    /// Please note that XRechnung/ FacturX allows a maximum of one such reference and will only output the referenced order line id
    /// but not issuer assigned id and date
    /// </summary>
    public TradeLineItem SetOrderReferencedDocument(string orderReferencedId, DateTime? orderReferencedDate, string orderReferencedLineId)
    {
        BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
        {
            ID = orderReferencedId,
            IssueDateTime = orderReferencedDate,
            LineID = orderReferencedLineId
        };
        return this;
    } // !SetOrderReferencedDocument()


    /// <summary>
    /// Sets the contract reference information for this trade line item. BG-X-2
    /// Only available in Extended profile.
    /// </summary>
    /// <param name="contractReferencedId">The identifier of the contract. BT-X-24</param>
    /// <param name="contractReferencedDate">The date of the contract. BT-X-26</param>
    /// <param name="contractReferencedLineId">The identifier of the contract position. BT-X-25</param>
    public TradeLineItem SetContractReferencedDocument(string contractReferencedId, DateTime? contractReferencedDate, string contractReferencedLineId = null)
    {
        ContractReferencedDocument = new ContractReferencedDocument()
        {
            ID = contractReferencedId,
            IssueDateTime = contractReferencedDate,
            LineID = contractReferencedLineId
        };
        return this;
    } // !SetContractReferencedDocument()


    /// <summary>
    /// Adds an invoice line Buyer accounting reference. BT-133
    /// Please note that XRechnung/ FacturX allows a maximum of one such reference
    /// </summary>
    /// <param name="AccountID">The accounting reference identifier</param>
    /// <param name="AccountTypeCode">Type of the account - optional</param>
    public TradeLineItem AddReceivableSpecifiedTradeAccountingAccount(string AccountID, AccountingAccountTypeCodes? AccountTypeCode = null)
    {
        ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount()
        {
            TradeAccountID = AccountID,
            TradeAccountTypeCode = AccountTypeCode
        });
        return this;
    }


    /// <summary>
    /// Adds a product classification
    /// </summary>
    /// <param name="className">Classification name. If you leave className empty, it will be omitted in the output</param>
    /// <param name="classCode">Identifier of the item classification (optional)</param>
    /// <param name="listID">Product classification name (optional)</param>
    /// <param name="listVersionID">Version of product classification (optional)</param>
    public void AddDesignatedProductClassification(DesignatedProductClassificationClassCodes listID, string listVersionID = null, string classCode = null, string className = null)
    {
        _AddDesignatedProductClassification(listID, listVersionID, classCode, className);
    } // !AddDesignatedProductClassification()


    internal void _AddDesignatedProductClassification(DesignatedProductClassificationClassCodes? listID, string listVersionID = null, string classCode = null, string className = null)
    { 
        DesignatedProductClassifications.Add(new DesignatedProductClassification()
        {
            ClassCode = classCode,
            ClassName = className,
            ListID = listID,
            ListVersionID = listVersionID
        });
    } // !AddDesignatedProductClassification()


    /// <summary>
    /// Checks if any designated product classifications exist
    /// </summary>
    public bool AnyDesignatedProductClassifications()
    {
        return DesignatedProductClassifications.Count > 0;
    } // !AnyDesignatedProductClassifications()


    /// <summary>
    /// Returns all existing designated product classifications
    /// </summary>
    /// <returns>The product classifications of the line</returns>
    public List<DesignatedProductClassification> GetDesignatedProductClassifications()
    {
        return DesignatedProductClassifications;
    } // !GetDesignatedProductClassifications()


    /// <summary>
    /// Returns the designated product classifications with a given class code
    /// </summary>
    /// <param name="classCode">The class code, e.g. an HS code such as 8471300000</param>
    /// <returns>The product classifications of the line with that class code</returns>
    public List<DesignatedProductClassification> GetDesignatedProductClassificationsByClassCode(string classCode)
    {
        return [.. DesignatedProductClassifications.Where(c => string.Equals(c.ClassCode, classCode))];
    } // !GetDesignatedProductClassificationsByClassCode()


    /// <summary>
    /// Sets the quantity, at line level, free of charge, in this trade delivery.
    /// </summary>
    /// <param name="chargeFreeQuantity">Quantity of the included charge free product</param>
    /// <param name="chargeFreeUnitCode">Unit code for the quantity</param>
    /// <returns>This line item</returns>
    public TradeLineItem SetChargeFreeQuantity(decimal chargeFreeQuantity, QuantityCodes chargeFreeUnitCode)
    {
        ChargeFreeQuantity = chargeFreeQuantity;
        ChargeFreeUnitCode = chargeFreeUnitCode;
        return this;
    } // !SetChargeFreeQuantity()


    /// <summary>
    /// Sets the number of packages, at line level, in this trade delivery.        
    /// <param name="packageQuantity">Quantity of the included charge free product</param>
    /// <param name="packageUnitCode">Unit code for the quantity</param>
    /// </summary>
    public TradeLineItem SetPackageQuantity(decimal packageQuantity, QuantityCodes packageUnitCode)
    {
        PackageQuantity = packageQuantity;
        PackageUnitCode = packageUnitCode;
        return this;
    } // !SetPackageQuantity()


    /// <summary>
    /// Sets the invoice line period (BG-26)
    /// </summary>
    /// <param name="billingPeriodStart">Start of the invoice line period</param>
    /// <param name="billingPeriodEnd">End of the invoice line period</param>
    /// <returns>The trade line item</returns>
    public TradeLineItem SetBillingPeriod(DateTime? billingPeriodStart, DateTime? billingPeriodEnd)
    {
        BillingPeriodStart = billingPeriodStart;
        BillingPeriodEnd = billingPeriodEnd;
        return this;
    } // !SetBillingPeriod()


    /// <summary>
    /// Adds a product characteristic (BG-32)
    /// </summary>
    /// <param name="description">Name of the attribute</param>
    /// <param name="value">Value of the attribute</param>
    public void AddApplicableProductCharacteristic(string description, string value)
    {
        ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
        {
            Description = description,
            Value = value
        });
    } // !AddApplicableProductCharacteristic()
}
