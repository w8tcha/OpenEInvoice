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

/// <summary>
/// Represents a ZUGFeRD / Factur-X invoice
/// </summary>
public class InvoiceDescriptor
{
    /// <summary>
    /// Invoice Number
    ///
    /// BT-1
    /// </summary>
    public string InvoiceNo { get; set; }

    /// <summary>
    /// Universally unique identifier of the invoice (UBL cbc:UUID). Written to UBL and, as access key, to SRI Ecuador and Hacienda Costa Rica.
    ///
    /// Peppol PINT SG requires it for invoices with GST (BR-108-GST-SG), e.g. <c>Guid.NewGuid().ToString()</c>.
    /// SRI Ecuador: the 49 digit access key (clave de acceso), or the eight digit numeric code that goes into it.
    /// Hacienda Costa Rica: the 50 digit key (clave), or the eight digit security code that goes into it.
    /// </summary>
    public string UniversallyUniqueIdentifier { get; set; }

    /// <summary>
    /// Transaction type code, written to UBL as cbc:ProfileExecutionID. Only written to UBL.
    ///
    /// Peppol PINT AE: invoice transaction type code (BTAE-02), eight flags of 0 or 1, one per position:
    /// free trade zone, deemed supply, profit margin scheme, summary invoice, continuous supply, agent billing,
    /// e-commerce, exports. "00000000" is a plain supply. Required for PINT AE.
    /// </summary>
    public string TransactionTypeCode { get; set; }

    /// <summary>
    /// Reason code of a credit note, written to UBL as cac:DiscrepancyResponse/cbc:ResponseCode.
    /// Only written to UBL credit notes, as the UBL invoice has no discrepancy response.
    ///
    /// Peppol PINT AE: credit note reason code (BTAE-03), e.g. "DL8.61.1.A" to "DL8.61.1.E" or "VD".
    /// </summary>
    public string CreditNoteReasonCode { get; set; }

    /// <summary>
    /// Exchange rate from the invoice currency (BT-5) to the tax accounting currency (BT-6), written to UBL as
    /// cac:TaxExchangeRate, only together with the tax accounting currency.
    ///
    /// Peppol PINT AE: currency exchange rate (BTAE-04), required when the invoice currency is not AED.
    /// Hacienda Costa Rica: colones per unit of the invoice currency, required when it is not CRC.
    /// </summary>
    public decimal? TaxExchangeRate { get; set; }

    /// <summary>
    /// Billing frequency code, written to UBL as cac:InvoicePeriod/cbc:DescriptionCode. Only written to UBL, and
    /// only if no VAT point date code (BT-8) is given, which uses the same element.
    ///
    /// Peppol PINT AE: frequency of billing (BTAE-06): DLY, WKY, Q15, MTH, Q45, Q60, QTR, YRL, HYR or OTH (others,
    /// explained in an invoice note).
    /// </summary>
    public string BillingFrequencyCode { get; set; }

    /// <summary>
    /// Identifier of the beneficiary, written to UBL as cac:BuyerCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID.
    ///
    /// Peppol PINT AE: beneficiary ID (BTAE-01), required for supplies in a free trade zone.
    /// </summary>
    public string BeneficiaryID { get; set; }

    /// <summary>
    /// Identifier of the principal the seller acts for, written to UBL as
    /// cac:SellerSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID.
    ///
    /// Peppol PINT AE: principal ID (BTAE-14), required for disclosed agent billing.
    /// </summary>
    public string PrincipalID { get; set; }

    /// <summary>
    /// Customs reference number, written to UBL as cac:StatementDocumentReference/cbc:ID.
    ///
    /// Peppol PINT AE: customs reference number (BTAE-21), e.g. for exports.
    /// </summary>
    public string CustomsReferenceNumber { get; set; }

    /// <summary>
    /// Invoice date
    ///
    /// BT-2
    /// </summary>
    public DateTime? InvoiceDate { get; set; } = null;

    /// <summary>
    /// Invoice issue time as xs:time, e.g. "18:24:10", "18:24:10+04:00" or "14:24:10Z". Only written to UBL (cbc:IssueTime).
    ///
    /// Peppol PINT: IBT-168. Malaysia, for instance, expects the time in UTC.
    /// </summary>
    public string InvoiceIssueTime { get; set; }

    /// <summary>
    /// A textual value used to establish a link between the payment and the invoice, issued by the seller.
    ///
    /// BT-83
    /// </summary>
    public string PaymentReference { get; set; } = string.Empty;

    /// <summary>
    /// Order Id
    ///
    /// BT-13
    /// </summary>
    public string OrderNo { get; set; } = string.Empty;

    /// <summary>
    /// Order date
    /// </summary>
    public DateTime? OrderDate { get; set; } = null;

    /// <summary>
    /// Details of an additional document reference
    ///
    /// A new reference document is added by AddAdditionalReferenceDocument()
    /// </summary>
    public List<AdditionalReferencedDocument> AdditionalReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// Detailed information about the corresponding despatch advice
    /// </summary>
    public DespatchAdviceReferencedDocument DespatchAdviceReferencedDocument { get; internal set; } = null;

    /// <summary>
    /// Detailed information about the corresponding receiving advice
    ///
    /// BT-15
    /// </summary>
    public ReceivingAdviceReferencedDocument ReceivingAdviceReferencedDocument { get; internal set; } = null;

    /// <summary>
    /// Detailed information about the corresponding delivery note
    /// </summary>
    public DeliveryNoteReferencedDocument DeliveryNoteReferencedDocument { get; set; } = null;

    /// <summary>
    /// Actual delivery date
    ///
    /// BT-72
    /// </summary>
    public DateTime? ActualDeliveryDate { get; set; } = null;

    /// <summary>
    /// Detailed information on the associated contract
    ///
    /// BT-12
    /// </summary>
    public ContractReferencedDocument ContractReferencedDocument { get; set; }

    /// <summary>
    /// Details about a project reference
    ///
    /// BT-11
    /// </summary>
    public SpecifiedProcuringProject SpecifiedProcuringProject { get; set; }

    /// <summary>
    /// Orders of the final customer
    ///
    /// BG-X-23 (Extended profile only)
    /// </summary>
    public List<UltimateCustomerOrderReferencedDocument> UltimateCustomerOrderReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// Currency of the invoice
    ///
    /// BT-5
    /// </summary>
    public CurrencyCodes Currency { get; set; }

    /// <summary>
    /// The VAT total amount expressed in the accounting currency accepted or
    /// required in the country of the seller.
    ///
    /// Note: Shall be used in combination with the invoice total VAT amount
    /// in accounting currency (BT-111), if the VAT accounting currency code
    /// differs from the invoice currency code.
    ///
    /// In normal invoicing scenarios, leave this property empty!
    ///
    /// The lists of valid currencies are
    /// registered with the ISO 4217 Maintenance Agency „Codes for the
    /// representation of currencies and funds”. Please refer to Article 230
    /// of the Council Directive 2006/112/EC [2] for further information.                
    ///
    /// BT-6
    /// </summary>
    public CurrencyCodes? TaxCurrency { get; set; }


    /// <summary>
    /// Exchange rate between invoice currency and local currency
    ///
    /// BG-X-80 (Extended only)
    /// </summary>
    public TradeCurrencyExchange TaxApplicableTradeCurrencyExchange { get; set; }


    /// <summary>
    /// Information about the buyer
    ///
    /// BG-7
    /// </summary>
    public Party Buyer { get; set; }

    /// <summary>
    /// Buyer contact information
    ///
    /// A group of business terms providing contact information relevant for the buyer.
    ///
    /// BG-9
    /// </summary>
    public Contact BuyerContact { get; set; }

    /// <summary>
    /// List of tax registration numbers for the buyer
    ///
    /// BT-48
    /// </summary>        
    public List<TaxRegistration> BuyerTaxRegistration { get; internal set; } = [];

    /// <summary>
    /// Buyer electronic address
    /// BT-49
    /// </summary>
    public ElectronicAddress BuyerElectronicAddress { get; set; }

    /// <summary>
    /// BG-4
    /// </summary>
    public Party Seller { get; set; }

    /// <summary>
    /// Details about the seller's contact information.
    ///
    /// BG-6
    /// </summary>
    public Contact SellerContact { get; set; }

    /// <summary>
    /// Name or code of the operator who issued the invoice (HR-CIUS: HR-BT-4).
    /// Written to UBL as cac:AccountingSupplierParty/cac:SellerContact/cbc:Name.
    /// </summary>
    public string OperatorName { get; set; }

    /// <summary>
    /// Tax regime of the seller (FatturaPA: RegimeFiscale, e.g. RF01 ordinary regime or RF19 flat-rate regime;
    /// CFDI: RegimenFiscal of the SAT catalogue c_RegimenFiscal, e.g. 601 general regime of legal entities;
    /// NF-e and NFS-e: the CRT, 1 or 2 Simples Nacional, 3 normal regime, 4 MEI).
    /// Written only to FatturaPA, which uses RF01 if it is empty, to CFDI, which requires it, and to the Brazilian NF-e and NFS-e.
    /// </summary>
    public string SellerTaxRegime { get; set; }

    /// <summary>
    /// Tax regime of the buyer (CFDI: RegimenFiscalReceptor of the SAT catalogue c_RegimenFiscal, e.g. 601 or 612).
    /// Written only to CFDI. Required there for Mexican buyers; foreign buyers get 616 (no tax obligations).
    /// </summary>
    public string BuyerTaxRegime { get; set; }

    /// <summary>
    /// Use the buyer makes of the invoice for tax purposes (CFDI: UsoCFDI of the SAT catalogue c_UsoCFDI, e.g. G03 general expenses).
    /// Written only to CFDI, which uses G03 for Mexican buyers and S01 (no tax effects) for foreign buyers if it is empty.
    /// </summary>
    public string BuyerInvoiceUse { get; set; }

    /// <summary>
    /// Serial number of the seller's signing certificate (CFDI: NoCertificado, 20 digits of the CSD).
    /// Written only to CFDI, together with SellerCertificate; the signature (Sello) itself is added by the signing software.
    /// </summary>
    public string SellerCertificateNumber { get; set; }

    /// <summary>
    /// The seller's signing certificate in Base64 (CFDI: Certificado, the public part of the CSD). Written only to CFDI.
    /// </summary>
    public string SellerCertificate { get; set; }

    /// <summary>
    /// Payments received for invoices issued before. Written only to CFDI: a descriptor with received payments and
    /// without lines is written as a payment receipt (CFDI of type P with the payment supplement Pagos 2.0).
    /// </summary>
    public List<ReceivedPayment> ReceivedPayments { get; set; } = [];

    /// <summary>
    /// The document is meant for the test environment of a government clearance platform
    /// (NF-e tpAmb 2 homologação, DIAN ProfileExecutionID 2, SRI ambiente 1). Written only to the formats that state it.
    /// </summary>
    public bool TestEnvironment { get; set; }

    /// <summary>
    /// Authorization of the invoice number range by the tax administration (DIAN numbering resolution). Written only to the formats that require it.
    /// </summary>
    public NumberingAuthorization NumberingAuthorization { get; set; }

    /// <summary>
    /// The invoicing software registered with the tax administration (DIAN software provider). Written only to the formats that require it.
    /// </summary>
    public IssuingSoftware IssuingSoftware { get; set; }

    /// <summary>
    /// Invoice counter of the issuing device (ZATCA ICV, KSA-16): a sequential number that is never reset. Written only to the formats that require it.
    /// NAV Online Számla: the modification index of a credit note, debit note or correction (1 for the first modification of an invoice).
    /// </summary>
    public long? InvoiceCounter { get; set; }

    /// <summary>
    /// Hash of the previous invoice of the issuing device, base64 encoded (ZATCA PIH, KSA-13). Written only to the formats that require it;
    /// empty for the first invoice.
    /// </summary>
    public string PreviousInvoiceHash { get; set; }

    /// <summary>
    /// Code of the economic activity of the seller that caused the invoice, e.g. the ETA taxpayer activity code in Egypt (four digits, ISIC).
    /// Written only to the formats that require it.
    /// </summary>
    public string SellerActivityCode { get; set; }

    /// <summary>
    /// Description of the economic activity of the seller, e.g. descActividad of an El Salvador DTE. Written only to the formats that require it.
    /// </summary>
    public string SellerActivityDescription { get; set; }

    /// <summary>
    /// Code of the economic activity of the buyer, e.g. codActividad of the receiver of an El Salvador DTE. Written only to the formats that require it.
    /// </summary>
    public string BuyerActivityCode { get; set; }

    /// <summary>
    /// Description of the economic activity of the buyer, e.g. descActividad of the receiver of an El Salvador DTE. Written only to the formats that require it.
    /// </summary>
    public string BuyerActivityDescription { get; set; }

    /// <summary>
    /// DIR3 code of the accounting office (oficina contable) of a Spanish public administration buyer.
    /// Written only to Facturae, as administrative centre with role 01; FACe requires it together with the managing body and the processing unit.
    /// </summary>
    public string BuyerAccountingOffice { get; set; }

    /// <summary>
    /// DIR3 code of the managing body (Órgano gestor) of a Spanish public administration buyer. Written only to Facturae, as administrative centre with role 02.
    /// </summary>
    public string BuyerManagingBody { get; set; }

    /// <summary>
    /// DIR3 code of the processing unit (unidad tramitadora) of a Spanish public administration buyer. Written only to Facturae, as administrative centre with role 03.
    /// </summary>
    public string BuyerProcessingUnit { get; set; }

    /// <summary>
    /// Personal identification number (OIB) of the operator who issued the invoice (HR-CIUS: HR-BT-5).
    /// Written to UBL as cac:AccountingSupplierParty/cac:SellerContact/cbc:ID.
    /// </summary>
    public string OperatorID { get; set; }

    /// <summary>
    /// List of tax registration numbers for the seller.
    ///
    /// BT-31
    /// </summary>        
    public List<TaxRegistration> SellerTaxRegistration { get; internal set; } = [];

    /// <summary>
    /// Seller electronic address
    /// BT-34
    /// </summary>
    public ElectronicAddress SellerElectronicAddress { get; set; }

    /// <summary>
    /// Given seller reference number for routing purposes after biliteral agreement
    ///
    /// This field seems not to be used in common scenarios.
    /// </summary>
    public string SellerReferenceNo { get; set; } = string.Empty;

    /// <summary>
    /// A group of business terms providing information about the Seller's tax representative.
    /// BG-11
    /// </summary>
    public Party SellerTaxRepresentative { get; set; }

    /// <summary>
    /// List of tax registration numbers for the seller tax representative.
    ///
    /// BT-63
    /// </summary>        
    public List<TaxRegistration> SellerTaxRepresentativeTaxRegistration { get; internal set; } = [];

    /// <summary>
    /// This party is optional and only relevant for Extended profile
    /// </summary>
    public Party Invoicee { get; set; }

    /// <summary>
    ///     Detailed information on tax information 
    ///     
    ///     BT-X-242-00
    /// </summary>
    private readonly List<TaxRegistration> _InvoiceeTaxRegistration = [];

    /// <summary>
    /// This party is optional and only relevant for Extended profile.
    ///
    /// It seems to be used under rate condition only.
    /// </summary>
    public Party Invoicer { get; set; }

    /// <summary>
    /// Optional contact only used in Extended profile.
    /// Detailed contact information of the invoicer BG-X-34
    /// </summary>
    public Contact InvoicerContact { get; set; }

    /// <summary>
    /// This party is optional and is written in most profiles except Minimum profile
    ///
    /// BG-13
    /// </summary>
    public Party ShipTo { get; set; }

    /// <summary>
    ///     Detailed information on tax information of the goods recipient
    ///     
    ///     BT-X-66-00
    /// </summary>
    private readonly List<TaxRegistration> _ShipToTaxRegistration = [];

    /// <summary>
    /// Detailed contact information of the recipient
    /// BG-X-26
    /// </summary>
    public Contact ShipToContact { get; set; }

    /// <summary>
    /// Electronic address of the recipient (ShipToTradeParty/URIUniversalCommunication)
    /// This is only relevant for Extended profile
    /// </summary>
    public ElectronicAddress ShipToElectronicAddress { get; set; }

    /// <summary>
    /// This party is optional and only relevant for Extended profile
    /// </summary>
    public Party UltimateShipTo { get; set; }

    /// <summary>
    /// Detailed contact information of the final goods recipient
    /// BG-X-11
    /// </summary>
    public Contact UltimateShipToContact { get; set; }

    /// <summary>
    /// This party is optional and only relevant for Extended profile
    /// </summary>
    public Party Payee { get; set; }

    /// <summary>
    /// This party is optional and only relevant for Extended profile
    /// </summary>
    public Party ShipFrom { get; set; }

    /// <summary>
    /// Free text on header level
    ///
    /// BG-1
    /// </summary>        
    public List<Note> Notes { get; internal set; } = [];

    /// <summary>
    /// Description: Identifies the context of a business process where the transaction is taking place,
    /// thus allowing the buyer to process the invoice in an appropriate manner.
    ///
    /// Note: These data make it possible to define the purpose of the settlement(invoice of the authorised person,
    /// contractual partner, subcontractor, settlement document for a building contract etc.).
    ///
    /// BT-23
    /// </summary>
    public string BusinessProcess { get; set; }

    /// <summary>
    /// The Indicator type may be used when implementing a new system in order to mark the invoice as "trial invoice".
    /// </summary>
    public bool IsTest { get; set; } = false;

    /// <summary>
    /// Representation of information that should be used for the document.
    ///
    /// As the library can be used to both write ZUGFeRD files and read ZUGFeRD files, the profile serves two purposes:
    /// It indicates the profile that was used to write the ZUGFeRD file that was loaded or the profile that is to be used when
    /// the document is saved.
    /// </summary>
    public Profile Profile { get; internal set; } = Profile.Basic;

    /// <summary>
    /// Document name (free text)
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Indicates the type of the document, if it represents an invoice, a credit note or one of the available 'sub types'
    ///
    /// BT-3
    /// </summary>
    public InvoiceType Type { get; set; } = InvoiceType.Invoice;

    /// <summary>
    /// The identifier is defined by the buyer (e.g. contact ID, department, office ID, project code), but provided by the seller in the invoice.
    /// In France it needs to be filled with 999, if not available.
    ///
    /// BT-10
    /// </summary>
    public string ReferenceOrderNo { get; set; }

    /// <summary>
    /// An aggregation of business terms containing information about individual invoice positions
    ///
    /// BG-31
    /// </summary>        
    public List<TradeLineItem> TradeLineItems { get; internal set; } = [];

    /// <summary>
    /// Sum of all invoice line net amounts (BT-131) in the invoice
    ///
    /// BT-106
    /// </summary>
    public decimal? LineTotalAmount { get; set; } = null;

    /// <summary>
    /// Sum of all surcharges on document level in the invoice
    ///
    /// Surcharges on line level are included in the invoice line net amount which is summed up into the sum of invoice line net amount.
    /// BT-108
    /// </summary>
    public decimal? ChargeTotalAmount { get; set; } = null;

    /// <summary>
    /// Sum of discounts on document level in the invoice
    ///
    /// Discounts on line level are included in the invoice line net amount which is summed up into the sum of invoice line net amount.
    ///
    /// BT-107
    /// </summary>
    public decimal? AllowanceTotalAmount { get; set; } = null;

    /// <summary>
    /// The total amount of the invoice without VAT.
    ///
    /// The invoice total amount without VAT is the sum of invoice line net amount minus sum of discounts on document level plus sum of surcharges on document level.
    ///
    /// BT-109
    /// </summary>
    public decimal? TaxBasisAmount { get; set; } = null;

    /// <summary>
    /// The total VAT amount for the invoice in invoice currency (BT-5).
    ///
    /// BT-110
    /// </summary>
    public decimal? TaxTotalAmount { get; set; } = null;

    /// <summary>
    /// The total VAT amount expressed in the accounting currency (BT-6).
    ///
    /// To be used when the VAT accounting currency (BT-6) differs from the Invoice currency code (BT-5) in accordance
    /// with article 230 of Directive 2006/112 / EC on VAT. The VAT amount in accounting currency is not used
    /// in the calculation of the Invoice totals.
    ///
    /// BT-111
    /// </summary>
    public decimal? TaxTotalAmountInAccountingCurrency { get; set; } = null;

    /// <summary>
    /// Invoice total amount with VAT
    ///
    /// The invoice total amount with VAT is the invoice without VAT plus the invoice total VAT amount.
    ///
    /// BT-112
    /// </summary>
    public decimal? GrandTotalAmount { get; set; } = null;

    /// <summary>
    /// Sum of amount paid in advance
    ///
    /// This amount is subtracted from the invoice total amount with VAT to calculate the amount due for payment.
    ///
    /// BT-113
    /// </summary>
    public decimal? TotalPrepaidAmount { get; set; } = null;

    /// <summary>
    /// The amount to be added to the invoice total to round the amount to be paid.
    ///
    /// BT-114
    /// </summary>
    public decimal? RoundingAmount { get; set; } = null;

    /// <summary>
    /// The outstanding amount that is requested to be paid.
    ///
    /// This amount is the invoice total amount with VAT minus the paid amount that has
    /// been paid in advance. The amount is zero in case of a fully paid invoice.
    /// The amount may be negative; in that case the seller owes the amount to the buyer.
    ///
    /// BT-115
    /// </summary>
    public decimal? DuePayableAmount { get; set; } = null;

    /// <summary>
    /// A group of business terms providing information about VAT breakdown by different categories, rates and exemption reasons
    ///
    /// BG-23
    /// </summary>        
    public List<Tax> Taxes { get; internal set; } = [];


    /// <summary>
    /// Transport and packaging costs
    /// </summary>        
    public List<ServiceCharge> ServiceCharges { get; internal set; } = [];

    /// <summary>
    /// Detailed information on discounts and charges.        
    ///
    /// BG-21
    /// </summary>
    public List<AbstractTradeAllowanceCharge> TradeAllowanceCharges { get; internal set; } = [];

    /// <summary>
    /// Detailed information about payment terms
    ///
    /// BT-20
    /// </summary>
    public List<PaymentTerms> PaymentTerms { get; internal set; } = [];

    /// <summary>
    /// Details of advance payments in the Extended profile.
    ///
    /// BG-X-45
    /// </summary>
    public List<AdvancePayment> AdvancePayments { get; internal set; } = [];

    /// <summary>
    /// Charges collected on behalf of a third party. They are not part of the invoice total (BT-112)
    /// but are added to the amount due for payment (BT-115).
    ///
    /// BG-34 (Factur-X 1.09+ / ZUGFeRD 2.5+, Extended profile only)
    /// </summary>
    public List<FinancialAdjustment> FinancialAdjustments { get; internal set; } = [];

    /// <summary>
    /// A group of business terms providing information about a preceding invoices.
    ///
    /// To be used in case:
    /// — a preceding invoice is corrected;
    /// — preceding partial invoices are referred to from a final invoice;
    /// — preceding pre-payment invoices are referred to from a final invoice.
    ///
    /// BG-3
    /// </summary>
    public List<InvoiceReferencedDocument> _InvoiceReferencedDocuments { get; internal set; } = [];

    /// <summary>
    /// Detailed information about the accounting reference
    ///
    /// BT-19
    /// </summary>        
    public List<ReceivableSpecifiedTradeAccountingAccount> _ReceivableSpecifiedTradeAccountingAccounts { get; internal set; } =
        [];

    /// <summary>
    /// Credit Transfer
    ///
    /// A group of business terms to specify credit transfer payments
    ///
    /// BG-17
    /// </summary>        
    public List<BankAccount> CreditorBankAccounts { get; internal set; } = [];

    /// <summary>
    /// Buyer bank information
    ///
    /// BG-16
    /// </summary>        
    public List<BankAccount> DebitorBankAccounts { get; internal set; } = [];

    /// <summary>
    /// Payment instructions
    ///
    /// /// If various accounts for credit transfers shall be transferred, the element
    /// SpecifiedTradeSettlementPaymentMeans can be repeated for each account. The code
    /// for the type of payment within the element typecode (BT-81) should therefore not
    /// differ within the repetitions.
    ///
    /// BG-16 / BG-17 / BG-18
    /// </summary>
    public PaymentMeans PaymentMeans { get; set; }

    /// <summary>
    /// Detailed information about the invoicing period, start date
    ///
    /// BT-73
    /// </summary>
    public DateTime? BillingPeriodStart { get; set; }

    /// <summary>
    /// Detailed information about the invoicing period, end date
    ///
    /// BT-74
    /// </summary>
    public DateTime? BillingPeriodEnd { get; set; }

    /// <summary>
    /// Code for trade delivery terms, BT-X-22
    /// </summary>
    public TradeDeliveryTermCodes? ApplicableTradeDeliveryTermsCode { get; set; }

    /// <summary>
    /// Details about the associated order confirmation (BT-14).
    /// This is optional and can be used in Profiles Comfort and Extended.
    /// If you add a SellerOrderReferencedDocument you must set the property "ID".
    /// The property "IssueDateTime" is optional an only used in profile "Extended"
    /// </summary>
    public SellerOrderReferencedDocument SellerOrderReferencedDocument { get; set; } = new();

    /// <summary>
    /// The code specifying the mode, such as air, sea, rail, road or inland waterway, for this logistics transport movement.
    /// BG-X-24 --> BT-X-152
    /// </summary>
    public TransportModeCodes? TransportMode { get; set; }

    /// <summary>
    /// Gets the ZUGFeRD version of a ZUGFeRD invoice that is passed via filename
    ///
    /// </summary>
    /// <param name="filename">Stream where to read the ZUGFeRD invoice</param>
    /// <returns>ZUGFeRD version of the invoice that was passed to the function</returns>
    public static ZUGFeRDVersion GetVersion(string filename)
    {
        IInvoiceDescriptorReader reader = new InvoiceDescriptor1Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version1;
        }

        reader = new InvoiceDescriptorOioUblReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDianReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorZatcaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorUblTrReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMyInvoisReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSunatReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorJoFotaraReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMyDataReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNavReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDteReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSriReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorHaciendaCRReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCfeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFelReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEcfReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSifenReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFePanamaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNfseReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMigTaiwanReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEsfReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorVerifactuReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorTicketBaiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEslogReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorTeifReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorThaiETaxReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSiatReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEdifactReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCxmlReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCamInvoiceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFbrDiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDteSvReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorPnUaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDbnaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorUpdRuReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor22UBLReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor23CIIReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor20Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version20;
        }

        // national formats are read into the current data model
        reader = new InvoiceDescriptorKsefFa3Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFatturaPAReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFacturaeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorIsdocReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEbInterfaceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFinvoiceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCfdiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNfeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorIndiaGstReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEtaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return ZUGFeRDVersion.Version23;
        }

        throw new UnsupportedException($"No ZUGFeRD invoice reader was able to parse this file '{filename}'!");

    } // !GetVersion()



    /// <summary>
    /// Gets the ZUGFeRD version of a ZUGFeRD invoice that is passed via stream
    ///
    /// The invoice is read from the current position of the stream; the position is not changed.
    /// </summary>
    /// <param name="stream">Stream where to read the ZUGFeRD invoice</param>
    /// <returns>ZUGFeRD version of the invoice that was passed to the function</returns>
    public static ZUGFeRDVersion GetVersion(Stream stream)
    {
        stream = _PrepareInputStream(stream);
        using var probe = ReaderProbe.Begin(stream);

        IInvoiceDescriptorReader reader = new InvoiceDescriptor1Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version1;
        }

        reader = new InvoiceDescriptorOioUblReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDianReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorZatcaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorUblTrReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMyInvoisReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSunatReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorJoFotaraReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMyDataReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNavReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDteReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSriReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorHaciendaCRReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCfeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFelReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEcfReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSifenReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFePanamaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNfseReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorMigTaiwanReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEsfReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorVerifactuReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorTicketBaiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEslogReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorTeifReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorThaiETaxReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorSiatReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEdifactReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCxmlReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCamInvoiceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFbrDiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDteSvReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorPnUaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorDbnaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorUpdRuReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor22UBLReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor23CIIReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptor20Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version20;
        }

        // national formats are read into the current data model
        reader = new InvoiceDescriptorKsefFa3Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFatturaPAReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFacturaeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorIsdocReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEbInterfaceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorFinvoiceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorCfdiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorNfeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorIndiaGstReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        reader = new InvoiceDescriptorEtaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return ZUGFeRDVersion.Version23;
        }

        throw new UnsupportedException("No ZUGFeRD invoice reader was able to parse this stream!");
    } // !GetVersion()


    /// <summary>
    /// Validates a stream passed to Load() or GetVersion().
    /// The reader detection rewinds the stream, so a stream that cannot seek is buffered in memory.
    /// </summary>
    private static Stream _PrepareInputStream(Stream stream)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (!stream.CanRead)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        if (stream.CanSeek)
        {
            return stream;
        }

        var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        buffer.Position = 0;
        return buffer;
    } // !_PrepareInputStream()


    /// <summary>
    /// Loads a ZUGFeRD invoice from a stream.
    ///
    /// Please make sure that the stream is open, otherwise this call will raise an IllegalStreamException.
    ///
    /// Important: the stream will not be closed by this function, make sure to close it by yourself!
    ///
    /// The invoice is read from the current position of the stream. Save() resets the stream to the
    /// position it had before writing, so a stream can be loaded directly after saving to it.
    /// </summary>
    /// <param name="stream">Stream where to read the ZUGFeRD invoice</param>
    /// <returns>The invoice, in the format that was detected</returns>
    public static InvoiceDescriptor Load(Stream stream)
    {
        stream = _PrepareInputStream(stream);
        // the readers share the decoded text of the stream for the format detection
        using var probe = ReaderProbe.Begin(stream);

        IInvoiceDescriptorReader reader = new InvoiceDescriptor1Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorOioUblReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorDianReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorZatcaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorUblTrReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorMyInvoisReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorSunatReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorJoFotaraReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorMyDataReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorNavReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorDteReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorSriReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorHaciendaCRReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorCfeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFelReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEcfReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorSifenReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFePanamaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorNfseReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorMigTaiwanReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEsfReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorVerifactuReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorTicketBaiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEslogReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorTeifReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorThaiETaxReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorSiatReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEdifactReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorCxmlReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorCamInvoiceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFbrDiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorDteSvReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorPnUaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorDbnaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorUpdRuReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptor22UBLReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptor23CIIReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptor20Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorKsefFa3Reader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFatturaPAReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFacturaeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorIsdocReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEbInterfaceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorFinvoiceReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorCfdiReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorNfeReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorIndiaGstReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        reader = new InvoiceDescriptorEtaReader();
        if (reader.IsReadableByThisReaderVersion(stream))
        {
            return reader.Load(stream);
        }

        throw new UnsupportedException("No ZUGFeRD invoice reader was able to parse this stream!");

    } // !Load()


    /// <summary>
    /// Loads a ZUGFeRD invoice from a file.
    ///
    /// Please make sure that the file is exists, otherwise this call will raise a FileNotFoundException.
    /// </summary>
    /// <param name="filename">Name of the ZUGFeRD invoice file</param>
    /// <returns>The invoice, in the format that was detected</returns>
    public static InvoiceDescriptor Load(string filename)
    {
        IInvoiceDescriptorReader reader = new InvoiceDescriptor1Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorOioUblReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorDianReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorZatcaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorUblTrReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorMyInvoisReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorSunatReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorJoFotaraReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorMyDataReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorNavReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorDteReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorSriReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorHaciendaCRReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorCfeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFelReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEcfReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorSifenReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFePanamaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorNfseReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorMigTaiwanReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEsfReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorVerifactuReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorTicketBaiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEslogReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorTeifReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorThaiETaxReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorSiatReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEdifactReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorCxmlReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorCamInvoiceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFbrDiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorDteSvReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorPnUaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorDbnaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorUpdRuReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptor22UBLReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptor23CIIReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptor20Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorKsefFa3Reader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFatturaPAReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFacturaeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorIsdocReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEbInterfaceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorFinvoiceReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorCfdiReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorNfeReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorIndiaGstReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        reader = new InvoiceDescriptorEtaReader();
        if (reader.IsReadableByThisReaderVersion(filename))
        {
            return reader.Load(filename);
        }

        throw new UnsupportedException($"No ZUGFeRD invoice reader was able to parse this file '{filename}'!");

    } // !Load()


    /// <summary>
    /// Initializes a new invoice object and returns it.
    /// </summary>
    /// <param name="invoiceNo">Invoice number</param>
    /// <param name="invoiceDate">Invoice date</param>
    /// <param name="currency">Currency</param>
    /// <param name="invoiceNoAsReference">Remittance information</param>
    /// <returns>The new invoice</returns>
    public static InvoiceDescriptor CreateInvoice(string invoiceNo, DateTime invoiceDate, CurrencyCodes currency, string invoiceNoAsReference = "")
    {
        var retval = new InvoiceDescriptor
        {
            InvoiceDate = invoiceDate,
            InvoiceNo = invoiceNo,
            Currency = currency,
            PaymentReference = invoiceNoAsReference
        };
        return retval;
    } // !CreateInvoice()


    /// <summary>
    /// Adds a note to the invoice with optional subject and content codes        
    ///
    /// BG-1
    /// </summary>
    /// <param name="note">The note text to add</param>
    /// <param name="subjectCode">Optional subject code categorizing the note</param>
    /// <param name="contentCode">Optional content code categorizing the note</param>
    /// <remarks>
    /// The content codes ST1, ST2 and ST3 belong to the subject code AAK, the content codes EEV, WEB and VEV to the subject code AAJ.
    /// The combination is not checked.
    /// </remarks>
    public void AddNote(string note, SubjectCodes? subjectCode = null, ContentCodes? contentCode = null)
    {
        Notes.Add(new Note(note, subjectCode, contentCode));
    } // !AddNote()


    /// <summary>
    /// Sets the buyer information for the invoice
    ///
    /// BG-7
    /// </summary>
    /// <param name="name">Name of the buyer</param>
    /// <param name="postcode">Postal code</param>
    /// <param name="city">City name</param>
    /// <param name="street">Street address</param>
    /// <param name="country">Country code</param>
    /// <param name="id">Optional buyer ID</param>
    /// <param name="globalID">Optional global identifier</param>
    /// <param name="receiver">Optional receiver name</param>
    /// <param name="legalOrganization">Optional legal organization details</param>
    /// <param name="countrySubdivisonName">Optional country subdivision name</param>
    /// <param name="addressLine3">Optional additional address line</param>
    public void SetBuyer(string name, string postcode, string city, string street, CountryCodes? country = null, string id = null,
        GlobalID globalID = null, string receiver = "", LegalOrganization legalOrganization = null, string countrySubdivisonName = null, string addressLine3 = null)
    {
        Buyer = new Party()
        {
            ID = new GlobalID(null, id),
            Name = name,
            Postcode = postcode,
            ContactName = receiver,
            City = city,
            Street = street,
            CountrySubdivisionName = countrySubdivisonName,
            AddressLine3 = addressLine3,
            Country = country,
            GlobalID = globalID,
            SpecifiedLegalOrganization = legalOrganization
        };
    }


    /// <summary>
    /// Sets the seller information for the invoice
    ///
    /// BG-4
    /// </summary>
    /// <param name="name">Name of the seller</param>
    /// <param name="postcode">Postal code</param>
    /// <param name="city">City name</param>
    /// <param name="street">Street address</param>
    /// <param name="country">Country code</param>
    /// <param name="id">Optional seller ID</param>
    /// <param name="globalID">Optional global identifier</param>
    /// <param name="legalOrganization">Optional legal organization details</param>
    /// <param name="description">Optional seller description</param>
    /// <param name="countrySubdivisonName">Optional country subdivision name</param>
    /// <param name="addressLine3">Optional additional address line</param>
    public void SetSeller(string name, string postcode, string city, string street, CountryCodes? country = null, string id = null,
        GlobalID globalID = null, LegalOrganization legalOrganization = null, string description = null, string countrySubdivisonName = null, string addressLine3 = null)
    {
        Seller = new Party()
        {
            ID = new GlobalID(null, id),
            Name = name,
            Postcode = postcode,
            City = city,
            Street = street,
            CountrySubdivisionName = countrySubdivisonName,
            AddressLine3 = addressLine3,
            Country = country,
            GlobalID = globalID,
            SpecifiedLegalOrganization = legalOrganization,
            Description = description
        };
    } // !SetSeller()


    /// <summary>
    /// Sets the seller contact information
    ///
    /// BG-6
    /// </summary>
    /// <param name="name">Contact person name</param>
    /// <param name="orgunit">Organizational unit</param>
    /// <param name="emailAddress">Email address</param>
    /// <param name="phoneno">Phone number</param>
    /// <param name="faxno">Fax number</param>
    public void SetSellerContact(string name = "", string orgunit = "", string emailAddress = "", string phoneno = "", string faxno = "")
    {
        SellerContact = new Contact()
        {
            Name = name,
            OrgUnit = orgunit,
            EmailAddress = emailAddress,
            PhoneNo = phoneno,
            FaxNo = faxno
        };
    } // !SetSellerContact()


    /// <summary>
    /// Sets the buyer contact information
    ///
    /// BG-9
    /// </summary>
    /// <param name="name">Contact person name</param>
    /// <param name="orgunit">Organizational unit</param>
    /// <param name="emailAddress">Email address</param>
    /// <param name="phoneno">Phone number</param>
    /// <param name="faxno">Fax number</param>
    public void SetBuyerContact(string name, string orgunit = "", string emailAddress = "", string phoneno = "", string faxno = "")
    {
        BuyerContact = new Contact()
        {
            Name = name,
            OrgUnit = orgunit,
            EmailAddress = emailAddress,
            PhoneNo = phoneno,
            FaxNo = faxno
        };
    } // !SetBuyerContact()


    /// <summary>
    /// Sets the project information for the invoice
    ///
    /// BT-11
    /// </summary>
    /// <param name="id">Project identifier</param>
    /// <param name="name">Project name</param>
    public void SetSpecifiedProcuringProject(string id, string name)
    {
        SpecifiedProcuringProject = new SpecifiedProcuringProject()
        {
            ID = id,
            Name = name
        };
    } // !SetSpecifiedProcuringProject


    /// <summary>
    /// Adds a tax registration number for the buyer
    ///
    /// BT-48
    /// </summary>
    /// <param name="no">Tax registration number</param>
    /// <param name="schemeID">Type of tax registration</param>
    public void AddBuyerTaxRegistration(string no, TaxRegistrationSchemeID schemeID)
    {
        BuyerTaxRegistration.Add(new TaxRegistration()
        {
            No = no,
            SchemeID = schemeID
        });
    } // !AddBuyerTaxRegistration()


    /// <summary>
    /// Adds a tax registration number for the seller.
    ///
    /// BT-31
    /// </summary>
    /// <param name="no">The tax registration number.</param>
    /// <param name="schemeID">The tax registration scheme identifier.</param>
    public void AddSellerTaxRegistration(string no, TaxRegistrationSchemeID schemeID)
    {
        SellerTaxRegistration.Add(new TaxRegistration()
        {
            No = no,
            SchemeID = schemeID
        });
    } // !AddSellerTaxRegistration()

    /// <summary>
    /// Adds a tax registration number for the seller's tax representative.
    ///
    /// BT-11
    /// </summary>
    /// <param name="no">The tax registration number.</param>
    /// <param name="schemeID">The tax registration scheme identifier.</param>
    public void AddSellerTaxRepresentativeTaxRegistration(string no, TaxRegistrationSchemeID schemeID)
    {
        SellerTaxRepresentativeTaxRegistration.Add(new TaxRegistration()
        {
            No = no,
            SchemeID = schemeID
        });
    } // !AddSellerTaxRepresentativeTaxRegistration()

    /// <summary>
    /// Adds a tax registration number for the ship to trade party.
    ///
    /// BT-X-66-00
    /// <param name="no">The tax registration number.</param>
    /// <param name="schemeID">The tax registration scheme identifier.</param>
    /// </summary>
    public void AddShipToTaxRegistration(string no, TaxRegistrationSchemeID schemeID)
    {
        _ShipToTaxRegistration.Add(new TaxRegistration()
        {
            No = no,
            SchemeID = schemeID
        });
    } // !AddShipToTaxRegistration()

    /// <summary>
    /// Adds a tax registration number for the invoicee party.
    ///
    /// BT-X-242-00
    /// </summary>
    /// <param name="no">The tax registration number.</param>
    /// <param name="schemeID">The tax registration scheme identifier.</param>
    public void AddInvoiceeTaxRegistration(string no, TaxRegistrationSchemeID schemeID)
    {
        _InvoiceeTaxRegistration.Add(new TaxRegistration()
        {
            No = no,
            SchemeID = schemeID
        });
    } // !AddInvoiceeTaxRegistration()

    /// <summary>
    /// Sets the buyer's electronic address for Peppol
    ///
    /// BT-49
    /// </summary>
    /// <param name="address">Electronic address</param>
    /// <param name="electronicAddressSchemeID">Type of electronic address</param>
    public void SetBuyerElectronicAddress(string address, ElectronicAddressSchemeIdentifiers electronicAddressSchemeID)
    {
        BuyerElectronicAddress = new ElectronicAddress()
        {
            Address = address,
            ElectronicAddressSchemeID = electronicAddressSchemeID
        };
    } // !SetBuyerEndpointID()

    /// <summary>
    /// Sets the seller's electronic address for Peppol
    ///
    /// BT-34
    /// </summary>
    /// <param name="address">Electronic address</param>
    /// <param name="electronicAddressSchemeID">Type of electronic address</param>
    public void SetSellerElectronicAddress(string address, ElectronicAddressSchemeIdentifiers electronicAddressSchemeID)
    {
        SellerElectronicAddress = new ElectronicAddress()
        {
            Address = address,
            ElectronicAddressSchemeID = electronicAddressSchemeID
        };
    } // !SetSellerEndpointID()


    /// <summary>
    /// Adds an additional reference document to the invoice
    /// </summary>
    /// <param name="id">Document number such as delivery note no or credit memo no</param>
    /// <param name="typeCode">Type code of the referenced document</param>
    /// <param name="issueDateTime">Document date</param>
    /// <param name="name">Document name</param>
    /// <param name="referenceTypeCode">Type of the referenced document</param>
    /// <param name="attachmentBinaryObject">Optional binary attachment</param>
    /// <param name="filename">Optional filename for the attachment</param>
    /// <param name="uriID">Optional URI identifier</param>
    public void AddAdditionalReferencedDocument(string id, AdditionalReferencedDocumentTypeCode? typeCode,
        DateTime? issueDateTime = null, string name = null, ReferenceTypeCodes? referenceTypeCode = null,
        byte[] attachmentBinaryObject = null, string filename = null, string uriID = null)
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
            URIID = uriID
        });
    } // !AddAdditionalReferencedDocument()

    /// <summary>
    /// Sets the buyer's order reference information
    /// </summary>
    /// <param name="orderNo">Order number</param>
    /// <param name="orderDate">Order date</param>
    public void SetBuyerOrderReferenceDocument(string orderNo, DateTime? orderDate = null)
    {
        OrderNo = orderNo;
        OrderDate = orderDate;
    } // !SetBuyerOrderReferenceDocument()

    /// <summary>
    /// Sets the despatch advice reference information
    /// </summary>
    /// <param name="despatchAdviceNo">Despatch advice number</param>
    /// <param name="despatchAdviceDate">Despatch advice date</param>
    public void SetDespatchAdviceReferencedDocument(string despatchAdviceNo, DateTime? despatchAdviceDate = null)
    {
        DespatchAdviceReferencedDocument = new DespatchAdviceReferencedDocument()
        {
            ID = despatchAdviceNo,
            IssueDateTime = despatchAdviceDate
        };
    } // !SetDespatchAdviceReferencedDocument()

    /// <summary>
    /// Sets the receiving advice reference information
    /// </summary>
    /// <param name="receivingAdviceNo">Receiving advice number</param>
    /// <param name="receivingAdviceDate">Receiving advice date</param>
    public void SetReceivingAdviceReferencedDocument(string receivingAdviceNo, DateTime? receivingAdviceDate = null)
    {
        ReceivingAdviceReferencedDocument = new ReceivingAdviceReferencedDocument()
        {
            ID = receivingAdviceNo,
            IssueDateTime = receivingAdviceDate
        };
    } // !SetReceivingAdviceReferencedDocument()

    /// <summary>
    /// Sets the delivery note reference information
    /// </summary>
    /// <param name="deliveryNoteNo">Delivery note number</param>
    /// <param name="deliveryNoteDate">Delivery note date</param>
    public void SetDeliveryNoteReferenceDocument(string deliveryNoteNo, DateTime? deliveryNoteDate = null)
    {
        DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
        {
            ID = deliveryNoteNo,
            IssueDateTime = deliveryNoteDate
        };
    } // !SetDeliveryNoteReferenceDocument()

    /// <summary>
    /// Sets the contract reference information
    ///
    /// BT-12
    /// </summary>
    /// <param name="contractNo">Contract number</param>
    /// <param name="contractDate">Contract date</param>
    public void SetContractReferencedDocument(string contractNo, DateTime? contractDate)
    {
        ContractReferencedDocument = new ContractReferencedDocument()
        {
            ID = contractNo,
            IssueDateTime = contractDate
        };
    } // !SetContractReferencedDocument()


    internal ServiceCharge _AddLogisticsServiceCharge(decimal amount, string description, TaxTypes? taxTypeCode, TaxCategoryCodes? taxCategoryCode, decimal taxPercent)
    {
        var retval = new ServiceCharge()
        {
            Description = description,
            Amount = amount,
            Tax = new Tax()
            {
                CategoryCode = taxCategoryCode,
                TypeCode = taxTypeCode,
                Percent = taxPercent
            }
        };
        ServiceCharges.Add(retval);
        return retval;
    } // !AddLogisticsServiceCharge()


    /// <summary>
    /// Adds a logistics service charge (ram:SpecifiedLogisticsServiceCharge).
    ///
    /// How the charge is written depends on version, profile and format:
    /// <list type="bullet">
    /// <item>ZUGFeRD 2.3 / Factur-X CII, Extended profile: as ram:SpecifiedLogisticsServiceCharge.</item>
    /// <item>ZUGFeRD 2.3 / Factur-X CII, BasicWL, Basic, EN16931 and XRechnung profiles: ram:SpecifiedLogisticsServiceCharge
    /// only exists in the Extended schema, so the charge is written as a document level charge
    /// (ram:SpecifiedTradeAllowanceCharge with ChargeIndicator=true, BG-21) instead. When such an invoice is loaded again,
    /// the charge is returned as a trade charge (see GetTradeCharges()), not as a logistics service charge.</item>
    /// <item>ZUGFeRD 2.3 / Factur-X CII, Minimum profile: not written, as the profile has no document level charges.</item>
    /// <item>ZUGFeRD 1.0 and 2.0: as ram:SpecifiedLogisticsServiceCharge.</item>
    /// <item>UBL: not written.</item>
    /// </list>
    ///
    /// Unless you need ram:SpecifiedLogisticsServiceCharge in the Extended profile, consider using AddTradeCharge() instead.
    /// </summary>
    /// <param name="amount">Charge amount</param>
    /// <param name="description">Description of the charge</param>
    /// <param name="taxTypeCode">Type of tax</param>
    /// <param name="taxCategoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    public ServiceCharge AddLogisticsServiceCharge(decimal amount, string description, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent)
    {
        return _AddLogisticsServiceCharge(amount, description, taxTypeCode, taxCategoryCode, taxPercent);
    } // !AddLogisticsServiceCharge()        


    /// <summary>
    /// Adds an allowance (discount) on document level.
    ///
    /// BG-21
    /// </summary>
    /// <param name="basisAmount">Base amount for calculation</param>
    /// <param name="currency">Currency code</param>
    /// <param name="actualAmount">Actual amount of allowance/charge</param>
    /// <param name="reason">Reason for allowance/charge</param>
    /// <param name="taxTypeCode">Type of tax</param>
    /// <param name="taxCategoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    /// <param name="reasonCode">Optional reason code</param>
    public TradeAllowance AddTradeAllowance(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent,
        AllowanceReasonCodes? reasonCode = null)
    {
        return _AddTradeAllowance(basisAmount, currency, actualAmount, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
    } // !AddTradeAllowance()


    internal TradeAllowance _AddTradeAllowance(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        string reason, TaxTypes? taxTypeCode, TaxCategoryCodes? taxCategoryCode, decimal taxPercent,
        AllowanceReasonCodes? reasonCode = null)
    {
        var retval = new TradeAllowance()
        {
            Reason = reason,
            ReasonCode = reasonCode,
            BasisAmount = basisAmount,
            ActualAmount = actualAmount,
            Currency = currency,
            Amount = actualAmount,
            ChargePercentage = null,
            Tax = new Tax()
            {
                CategoryCode = taxCategoryCode,
                TypeCode = taxTypeCode,
                Percent = taxPercent
            }
        };
        TradeAllowanceCharges.Add(retval);
        return retval;
    } // !AddTradeAllowance()


    /// <summary>
    /// Adds an charge on document level.
    ///
    /// BG-21       
    /// </summary>
    /// <param name="basisAmount">Base amount for calculation</param>
    /// <param name="currency">Currency code</param>
    /// <param name="actualAmount">Actual amount of charge</param>
    /// <param name="chargePercentage">Actual percentage of charge</param>
    /// <param name="reason">Reason for charge</param>
    /// <param name="taxTypeCode">Type of tax</param>
    /// <param name="taxCategoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    /// <param name="reasonCode">Optional reason code</param>
    public TradeCharge AddTradeCharge(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        decimal? chargePercentage,
        string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent,
        ChargeReasonCodes? reasonCode = null)
    {
        return _AddTradeCharge(basisAmount, currency, actualAmount, chargePercentage, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
    } // !AddTradeCharge()


    internal TradeCharge _AddTradeCharge(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        decimal? chargePercentage,
        string reason, TaxTypes? taxTypeCode, TaxCategoryCodes? taxCategoryCode, decimal taxPercent,
        ChargeReasonCodes? reasonCode = null)
    {
        var retval = new TradeCharge()
        {
            Reason = reason,
            ReasonCode = reasonCode,
            BasisAmount = basisAmount,
            ActualAmount = actualAmount,
            Currency = currency,
            Amount = actualAmount,
            ChargePercentage = chargePercentage,
            Tax = new Tax()
            {
                CategoryCode = taxCategoryCode,
                TypeCode = taxTypeCode,
                Percent = taxPercent
            }
        };
        TradeAllowanceCharges.Add(retval);
        return retval;
    } // !AddTradeCharge()


    /// <summary>
    /// Adds an charge on document level.
    ///
    /// BG-21
    /// </summary>
    /// <param name="basisAmount">Base amount for calculation</param>
    /// <param name="currency">Currency code</param>
    /// <param name="actualAmount">Actual amount of charge</param>
    /// <param name="reason">Reason for charge</param>
    /// <param name="taxTypeCode">Type of tax</param>
    /// <param name="taxCategoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    /// <param name="reasonCode">Optional reason code</param>
    public TradeCharge AddTradeCharge(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent,
        ChargeReasonCodes? reasonCode = null)
    {
        return _AddTradeCharge(basisAmount, currency, actualAmount, null, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
    } // !AddTradeCharge()


    internal TradeCharge _AddTradeCharge(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
        string reason, TaxTypes? taxTypeCode, TaxCategoryCodes? taxCategoryCode, decimal taxPercent,
        ChargeReasonCodes? reasonCode = null)
    {
        var retval = new TradeCharge()
        {
            Reason = reason,
            ReasonCode = reasonCode,
            BasisAmount = basisAmount,
            ActualAmount = actualAmount,
            Currency = currency,
            Amount = actualAmount,
            ChargePercentage = null,
            Tax = new Tax()
            {
                CategoryCode = taxCategoryCode,
                TypeCode = taxTypeCode,
                Percent = taxPercent
            }
        };
        TradeAllowanceCharges.Add(retval);
        return retval;
    } // !AddTradeCharge()        


    /// <summary>
    /// Adds an allowance (discount) on document level.
    ///
    /// BG-21
    /// </summary>        
    /// <param name="basisAmount">Base amount (basis of allowance)</param>
    /// <param name="currency">Curency of the allowance</param>
    /// <param name="actualAmount">Actual allowance amount</param>
    /// <param name="chargePercentage">Actual allowance percentage</param>
    /// <param name="reason">Reason for the allowance</param>
    /// <param name="taxTypeCode">VAT type code for document level allowance</param>
    /// <param name="taxCategoryCode">VAT type code for document level allowance</param>
    /// <param name="taxPercent">VAT rate for the allowance</param>
    /// <param name="reasonCode">Reason code for the allowance</param>
    public TradeAllowance AddTradeAllowance(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount, decimal? chargePercentage, string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent, AllowanceReasonCodes? reasonCode = null)
    {
        return _AddTradeAllowance(basisAmount, currency, actualAmount, chargePercentage, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
    } // !AddTradeAllowance()


    internal TradeAllowance _AddTradeAllowance(decimal? basisAmount, CurrencyCodes currency, decimal actualAmount, decimal? chargePercentage, string reason, TaxTypes? taxTypeCode, TaxCategoryCodes? taxCategoryCode, decimal taxPercent, AllowanceReasonCodes? reasonCode = null)
    {
        var retval = new TradeAllowance()
        {
            Reason = reason,
            ReasonCode = reasonCode,
            BasisAmount = basisAmount,
            ActualAmount = actualAmount,
            Currency = currency,
            Amount = actualAmount,
            ChargePercentage = chargePercentage,
            Tax = new Tax()
            {
                CategoryCode = taxCategoryCode,
                TypeCode = taxTypeCode,
                Percent = taxPercent
            }
        };
        TradeAllowanceCharges.Add(retval);
        return retval;
    } // !AddTradeAllowance()


    /// <summary>
    /// Returns all existing trade allowances
    ///
    /// BG-21
    /// </summary>
    public IList<TradeAllowance> GetTradeAllowances()
    {
        return
        [
            .. TradeAllowanceCharges.Where(t => t is TradeAllowance { ChargeIndicator: false })
                .Select(t => t as TradeAllowance)
        ];
    } // !GetTradeAllowances()


    /// <summary>
    /// Returns all existing trade allowance charges
    ///
    /// BG-21
    /// </summary>
    public IList<TradeCharge> GetTradeCharges()
    {
        return
        [
            .. TradeAllowanceCharges.Where(t => t is TradeCharge { ChargeIndicator: true })
                .Select(t => t as TradeCharge)
        ];
    } // !GetTradeCharges()


    /// <summary>
    /// Adds payment terms to the invoice
    ///
    /// BT-20
    /// </summary>
    /// <param name="description">Description of payment terms</param>
    /// <param name="dueDate">Due date for payment</param>
    /// <param name="paymentTermsType">Type of payment terms</param>
    /// <param name="dueDays">Number of days until payment is due</param>
    /// <param name="percentage">Optional percentage</param>
    /// <param name="baseAmount">Optional base amount</param>
    /// <param name="actualAmount">Optional actual amount</param>
    /// <param name="maturityDate">Optional `DateTime?`</param>
    public void AddTradePaymentTerms(string description, DateTime? dueDate = null,
        PaymentTermsType? paymentTermsType = null, int? dueDays = null,
        decimal? percentage = null, decimal? baseAmount = null, decimal? actualAmount = null, DateTime? maturityDate = null)
    {
        PaymentTerms.Add(new PaymentTerms()
        {
            Description = description,
            DueDate = dueDate,
            PaymentTermsType = paymentTermsType,
            DueDays = dueDays,
            Percentage = percentage,
            BaseAmount = baseAmount,
            ActualAmount = actualAmount,
            MaturityDate = maturityDate
        });
    }


    /// <summary>
    /// Removes all existing payment terms
    ///
    /// BT-20
    /// </summary>
    public void ClearTradePaymentTerms()
    {
        PaymentTerms.Clear();
    } // !ClearTradePaymentTerms()


    /// <summary>
    /// Gets all payment terms
    ///
    /// BT-20
    /// </summary>
    /// <returns>List of payment terms</returns>
    public IList<PaymentTerms> GetTradePaymentTerms()
    {
        return PaymentTerms;
    }

    /// <summary>
    /// Adds a reference to a preceding invoice
    /// Please note that all versions prior ZUGFeRD 2.3 and UBL only allow one of such reference.
    ///
    /// BG-3
    /// </summary>
    /// <param name="id">Preceding invoice number</param>
    /// <param name="IssueDateTime">Preceding invoice date</param>
    /// <param name="TypeCode">Preceding invoice Type</param>
    public void AddInvoiceReferencedDocument(string id, DateTime? IssueDateTime = null, InvoiceType? TypeCode = null)
    {
        _InvoiceReferencedDocuments.Add(new InvoiceReferencedDocument()
        {
            ID = id,
            IssueDateTime = IssueDateTime,
            TypeCode = TypeCode
        });
    }


    /// <summary>
    /// Gets all preceding invoice references
    ///
    /// BG-3
    /// </summary>
    /// <returns>List of invoice references</returns>
    public List<InvoiceReferencedDocument> GetInvoiceReferencedDocuments()
    {
        return _InvoiceReferencedDocuments;
    } // !GetInvoiceReferencedDocuments()


    /// <summary>
    /// Adds the details of an advance payment.
    ///
    /// BG-X-45
    /// </summary>
    /// <param name="paidAmount">Paid advance payment amount</param>
    /// <param name="receivedDateTime">Date of the receipt of payment</param>
    /// <returns>The added advance payment</returns>
    public AdvancePayment AddAdvancePayment(decimal paidAmount, DateTime? receivedDateTime = null)
    {
        var advancePayment = new AdvancePayment
        {
            PaidAmount = paidAmount,
            FormattedReceivedDateTime = receivedDateTime
        };
        AdvancePayments.Add(advancePayment);
        return advancePayment;
    } // !AddAdvancePayment()


    /// <summary>
    /// Returns the details of all advance payments.
    ///
    /// BG-X-45
    /// </summary>
    /// <returns>List of the advance payments</returns>
    public List<AdvancePayment> GetAdvancePayments()
    {
        return AdvancePayments;
    } // !GetAdvancePayments()


    /// <summary>
    /// Adds a charge that is collected on behalf of a third party. The amount is not part of the
    /// invoice total (BT-112) but is added to the amount due for payment (BT-115).
    ///
    /// BG-34 (Factur-X 1.09+ / ZUGFeRD 2.5+, Extended profile only)
    /// </summary>
    /// <param name="reason">Description of the charge (BT-180)</param>
    /// <param name="amount">Amount collected on behalf of the third party (BT-179)</param>
    /// <returns>The financial adjustment that was added</returns>
    public FinancialAdjustment AddFinancialAdjustment(string reason, decimal amount)
    {
        var retval = new FinancialAdjustment()
        {
            Reason = reason,
            Amount = amount
        };
        FinancialAdjustments.Add(retval);
        return retval;
    } // !AddFinancialAdjustment()


    /// <summary>
    /// Adds a reference to an order of the final customer
    ///
    /// BG-X-23 (Extended profile only)
    /// </summary>
    /// <param name="id">Order number of the final customer (BT-X-150)</param>
    /// <param name="issueDateTime">Order date (BT-X-151)</param>
    /// <returns>The reference that was added</returns>
    public UltimateCustomerOrderReferencedDocument AddUltimateCustomerOrderReferencedDocument(string id, DateTime? issueDateTime = null)
    {
        var retval = new UltimateCustomerOrderReferencedDocument()
        {
            ID = id,
            IssueDateTime = issueDateTime
        };
        UltimateCustomerOrderReferencedDocuments.Add(retval);
        return retval;
    } // !AddUltimateCustomerOrderReferencedDocument()


    /// <summary>
    /// Gets the references to orders of the final customer
    ///
    /// BG-X-23
    /// </summary>
    /// <returns>List of references</returns>
    public List<UltimateCustomerOrderReferencedDocument> GetUltimateCustomerOrderReferencedDocuments()
    {
        return UltimateCustomerOrderReferencedDocuments;
    } // !GetUltimateCustomerOrderReferencedDocuments()


    /// <summary>
    /// Gets all charges collected on behalf of a third party
    ///
    /// BG-34
    /// </summary>
    /// <returns>List of financial adjustments</returns>
    public List<FinancialAdjustment> GetFinancialAdjustments()
    {
        return FinancialAdjustments;
    } // !GetFinancialAdjustments()


    /// <summary>
    /// Sets the total amounts for the invoice
    /// </summary>
    /// <param name="lineTotalAmount">Sum of all line items</param>
    /// <param name="chargeTotalAmount">Sum of all charges</param>
    /// <param name="allowanceTotalAmount">Sum of all allowances</param>
    /// <param name="taxBasisAmount">Base amount for tax calculation</param>
    /// <param name="taxTotalAmount">Total tax amount in invoice currency (BT-110)</param>
    /// <param name="grandTotalAmount">Total amount including tax</param>
    /// <param name="totalPrepaidAmount">Amount already paid</param>
    /// <param name="duePayableAmount">Amount due for payment</param>
    /// <param name="roundingAmount">Rounding adjustment amount</param>        
    public void SetTotals(decimal lineTotalAmount, decimal? chargeTotalAmount = null,
        decimal? allowanceTotalAmount = null, decimal? taxBasisAmount = null,
        decimal? taxTotalAmount = null, decimal? grandTotalAmount = null,
        decimal? totalPrepaidAmount = null, decimal? duePayableAmount = null,
        decimal? roundingAmount = null)
    {
        LineTotalAmount = lineTotalAmount;
        ChargeTotalAmount = chargeTotalAmount;
        AllowanceTotalAmount = allowanceTotalAmount;
        TaxBasisAmount = taxBasisAmount;
        TaxTotalAmount = taxTotalAmount;
        GrandTotalAmount = grandTotalAmount;
        TotalPrepaidAmount = totalPrepaidAmount;
        DuePayableAmount = duePayableAmount;
        RoundingAmount = roundingAmount;            
    } // !SetTotals()


    /// <summary>
    /// Add information about VAT and apply to the invoice line items for goods and services on the invoice.
    ///
    /// This tax is added per VAT tax rate.
    ///
    /// BG-23
    /// </summary>
    /// <param name="basisAmount">Base amount for tax calculation</param>
    /// <param name="percent">Tax percentage rate</param>
    /// <param name="taxAmount">Calculated tax amount</param>
    /// <param name="typeCode">Type of tax</param>
    /// <param name="categoryCode">Tax category</param>
    /// <param name="allowanceChargeBasisAmount">Base amount for allowances/charges</param>
    /// <param name="exemptionReasonCode">Tax exemption reason code</param>
    /// <param name="exemptionReason">Tax exemption reason text</param>
    /// <param name="lineTotalBasisAmount">Line total base amount for tax calculation</param>
    public Tax AddApplicableTradeTax(decimal basisAmount,
        decimal percent,
        decimal taxAmount,
        TaxTypes typeCode,
        TaxCategoryCodes categoryCode,
        decimal? allowanceChargeBasisAmount = null,
        TaxExemptionReasonCodes? exemptionReasonCode = null,
        string exemptionReason = null,
        decimal? lineTotalBasisAmount = null)
    {
        return _AddApplicableTradeTax(basisAmount, percent, taxAmount, typeCode, categoryCode, allowanceChargeBasisAmount, exemptionReasonCode, exemptionReason, lineTotalBasisAmount);
    } // !AddApplicableTradeTax()


    internal Tax _AddApplicableTradeTax(decimal basisAmount,
        decimal percent,
        decimal taxAmount,
        TaxTypes? typeCode,
        TaxCategoryCodes? categoryCode,
        decimal? allowanceChargeBasisAmount = null,
        TaxExemptionReasonCodes? exemptionReasonCode = null,
        string exemptionReason = null,
        decimal? lineTotalBasisAmount = null)
    {
        var tax = new Tax()
        {
            BasisAmount = basisAmount,
            TaxAmount = taxAmount,
            Percent = percent,
            TypeCode = typeCode,
            AllowanceChargeBasisAmount = allowanceChargeBasisAmount,
            LineTotalBasisAmount = lineTotalBasisAmount,
            ExemptionReasonCode = exemptionReasonCode,
            ExemptionReason = exemptionReason,
            CategoryCode = categoryCode
        };

        Taxes.Add(tax);
        return tax;
    } // !AddApplicableTradeTax()


    /// <summary>
    /// Gets all applicable trade taxes
    ///
    /// BG-23
    /// </summary>
    /// <returns>List of trade taxes</returns>
    public List<Tax> GetApplicableTradeTaxes()
    {
        return Taxes;
    } // !GetApplicableTradeTaxes()


    /// <summary>
    /// Checks if any trade taxes are defined
    ///
    /// BG-23
    /// </summary>
    /// <returns>True if trade taxes exist, false otherwise</returns>
    public bool AnyApplicableTradeTaxes()
    {
        return Taxes?.Count > 0;
    } // !AnyApplicableTradeTaxes()


    /// <summary>
    /// Selects appropriate invoice writer based on ZUGFeRD version
    /// </summary>
    /// <param name="version">ZUGFeRD version</param>
    /// <param name="format">Output format; national formats such as KSeF FA(3) have their own writer, whatever the version</param>
    /// <returns>Invoice writer instance</returns>
    private static IInvoiceDescriptorWriter _SelectInvoiceDescriptorWriter(ZUGFeRDVersion version, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        if (format == ZUGFeRDFormats.KsefFa3)
        {
            return new InvoiceDescriptorKsefFa3Writer();
        }

        if (format == ZUGFeRDFormats.FatturaPA)
        {
            return new InvoiceDescriptorFatturaPAWriter();
        }

        if (format == ZUGFeRDFormats.Facturae)
        {
            return new InvoiceDescriptorFacturaeWriter();
        }

        if (format == ZUGFeRDFormats.Isdoc)
        {
            return new InvoiceDescriptorIsdocWriter();
        }

        if (format == ZUGFeRDFormats.EbInterface)
        {
            return new InvoiceDescriptorEbInterfaceWriter();
        }

        if (format == ZUGFeRDFormats.Finvoice)
        {
            return new InvoiceDescriptorFinvoiceWriter();
        }

        if (format == ZUGFeRDFormats.OioUbl)
        {
            return new InvoiceDescriptorOioUblWriter();
        }

        if (format == ZUGFeRDFormats.Cfdi)
        {
            return new InvoiceDescriptorCfdiWriter();
        }

        if (format == ZUGFeRDFormats.Nfe)
        {
            return new InvoiceDescriptorNfeWriter();
        }

        if (format == ZUGFeRDFormats.Nfce)
        {
            return new InvoiceDescriptorNfeWriter(consumer: true);
        }

        if (format == ZUGFeRDFormats.Dian)
        {
            return new InvoiceDescriptorDianWriter();
        }

        if (format == ZUGFeRDFormats.Zatca)
        {
            return new InvoiceDescriptorZatcaWriter();
        }

        if (format == ZUGFeRDFormats.IndiaGst)
        {
            return new InvoiceDescriptorIndiaGstWriter();
        }

        if (format == ZUGFeRDFormats.Eta)
        {
            return new InvoiceDescriptorEtaWriter();
        }

        if (format == ZUGFeRDFormats.UblTr)
        {
            return new InvoiceDescriptorUblTrWriter();
        }

        if (format == ZUGFeRDFormats.MyInvois)
        {
            return new InvoiceDescriptorMyInvoisWriter();
        }

        if (format == ZUGFeRDFormats.Sunat)
        {
            return new InvoiceDescriptorSunatWriter();
        }

        if (format == ZUGFeRDFormats.JoFotara)
        {
            return new InvoiceDescriptorJoFotaraWriter();
        }

        if (format == ZUGFeRDFormats.MyData)
        {
            return new InvoiceDescriptorMyDataWriter();
        }

        if (format == ZUGFeRDFormats.NavOnlineInvoice)
        {
            return new InvoiceDescriptorNavWriter();
        }

        if (format == ZUGFeRDFormats.SiiDte)
        {
            return new InvoiceDescriptorDteWriter();
        }

        if (format == ZUGFeRDFormats.SriEcuador)
        {
            return new InvoiceDescriptorSriWriter();
        }

        if (format == ZUGFeRDFormats.HaciendaCR)
        {
            return new InvoiceDescriptorHaciendaCRWriter();
        }

        if (format == ZUGFeRDFormats.CfeUruguay)
        {
            return new InvoiceDescriptorCfeWriter();
        }

        if (format == ZUGFeRDFormats.FelGuatemala)
        {
            return new InvoiceDescriptorFelWriter();
        }

        if (format == ZUGFeRDFormats.EcfDominicanRepublic)
        {
            return new InvoiceDescriptorEcfWriter();
        }

        if (format == ZUGFeRDFormats.SifenParaguay)
        {
            return new InvoiceDescriptorSifenWriter();
        }

        if (format == ZUGFeRDFormats.FePanama)
        {
            return new InvoiceDescriptorFePanamaWriter();
        }

        if (format == ZUGFeRDFormats.Nfse)
        {
            return new InvoiceDescriptorNfseWriter();
        }

        if (format == ZUGFeRDFormats.MigTaiwan)
        {
            return new InvoiceDescriptorMigTaiwanWriter();
        }

        if (format == ZUGFeRDFormats.EsfKazakhstan)
        {
            return new InvoiceDescriptorEsfWriter();
        }

        if (format == ZUGFeRDFormats.Verifactu)
        {
            return new InvoiceDescriptorVerifactuWriter();
        }

        if (format == ZUGFeRDFormats.TicketBai)
        {
            return new InvoiceDescriptorTicketBaiWriter();
        }

        if (format == ZUGFeRDFormats.Eslog)
        {
            return new InvoiceDescriptorEslogWriter();
        }

        if (format == ZUGFeRDFormats.Teif)
        {
            return new InvoiceDescriptorTeifWriter();
        }

        if (format == ZUGFeRDFormats.ThaiETax)
        {
            return new InvoiceDescriptorThaiETaxWriter();
        }

        if (format == ZUGFeRDFormats.Siat)
        {
            return new InvoiceDescriptorSiatWriter();
        }

        if (format == ZUGFeRDFormats.Edifact)
        {
            return new InvoiceDescriptorEdifactWriter();
        }

        if (format == ZUGFeRDFormats.Cxml)
        {
            return new InvoiceDescriptorCxmlWriter();
        }

        if (format == ZUGFeRDFormats.CamInvoice)
        {
            return new InvoiceDescriptorCamInvoiceWriter();
        }

        if (format == ZUGFeRDFormats.FbrDi)
        {
            return new InvoiceDescriptorFbrDiWriter();
        }

        if (format == ZUGFeRDFormats.DteSv)
        {
            return new InvoiceDescriptorDteSvWriter();
        }

        if (format == ZUGFeRDFormats.PnUa)
        {
            return new InvoiceDescriptorPnUaWriter();
        }

        if (format == ZUGFeRDFormats.Dbna)
        {
            return new InvoiceDescriptorDbnaWriter();
        }
        if (format == ZUGFeRDFormats.UpdRu)
        {
            return new InvoiceDescriptorUpdRuWriter();
        }

        return version switch
        {
            ZUGFeRDVersion.Version1 => new InvoiceDescriptor1Writer(),
            ZUGFeRDVersion.Version20 => new InvoiceDescriptor20Writer(),
            ZUGFeRDVersion.Version23 => new InvoiceDescriptor23Writer(),
            _ => throw new UnsupportedException($"New ZUGFeRDVersion '{version}' defined but not implemented!")
        };
    } // !_SelectInvoiceDescriptorWriter()


    /// <summary>
    /// Saves the descriptor object into a stream.
    ///
    /// The stream position will be reset to the original position after writing is finished.
    /// This allows easy further processing of the stream.
    /// </summary>
    /// <param name="stream">Target stream</param>
    /// <param name="version">ZUGFeRD version to use</param>
    /// <param name="profile">ZUGFeRD profile to use</param>
    /// <param name="format">Output format (CII or UBL)</param>
    /// <param name="options">Optional `InvoiceFormatOptions`</param>
    /// <exception cref="UnsupportedException">The invoice cannot be written with the given version and profile.</exception>
    /// <exception cref="MissingDataException">Data required by the given profile is missing.</exception>
    public void Save(Stream stream, ZUGFeRDVersion version = ZUGFeRDVersion.Version23, Profile profile = Profile.Basic, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        Profile = profile;
        var writer = _SelectInvoiceDescriptorWriter(version, format);
        // same checks as when saving to a file, so both overloads accept and reject the same invoices
        writer.Validate(this, true);
        writer.Save(this, stream, format, options);
    } // !Save()


    /// <summary>
    /// Saves the descriptor object into a file with given name.
    /// </summary>
    /// <param name="filename">Target filename</param>
    /// <param name="version">ZUGFeRD version to use</param>
    /// <param name="profile">ZUGFeRD profile to use</param>
    /// <param name="format">Output format (CII or UBL)</param>
    /// <param name="options">Optional `InvoiceFormatOptions`</param>
    public void Save(string filename, ZUGFeRDVersion version = ZUGFeRDVersion.Version23, Profile profile = Profile.Basic, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        Profile = profile;
        var writer = _SelectInvoiceDescriptorWriter(version, format);
        writer.Save(this, filename, format, options);
    } // !Save()


    /// <summary>
    /// Adds a new comment as a dedicated line of the invoice.
    ///
    /// The line id is generated automatically
    /// </summary>
    /// <param name="comment">Comment text</param>
    /// <param name="name">Item name</param>
    /// <param name="sellerAssignedID">ID of the comment, same as item no for regular invoice lines. Could e.g. be TEXT or COMMENT</param>
    /// <returns>Created trade line item</returns>
    public TradeLineItem AddTradeLineCommentItem(string comment, string name = "", string sellerAssignedID = "")
    {
        return AddTradeLineCommentItemWithLineID(_getNextLineId(), comment, name, sellerAssignedID);
    } // !AddTradeLineCommentItem()


    /// <summary>
    /// Adds a new comment as a dedicated line of the invoice.
    ///
    /// The line id is passed as a parameter. This method has its own name because an overload of
    /// AddTradeLineCommentItem with the same leading string parameters made calls ambiguous: with three
    /// arguments the line id silently became the comment text.
    /// </summary>
    /// <param name="lineID">Line id of the comment line, must be unique within the invoice</param>
    /// <param name="comment">Comment text</param>
    /// <param name="name">The item name (could e.g. be TEXT or COMMENT for comment items)</param>
    /// <param name="sellerAssignedID">ID of the comment, same as item no for regular invoice lines. Could e.g. be TEXT or COMMENT</param>
    /// <returns>Created trade line item</returns>
    public TradeLineItem AddTradeLineCommentItemWithLineID(string lineID, string comment, string name = "", string sellerAssignedID = "")
    {
        if (string.IsNullOrWhiteSpace(lineID))
        {
            throw new ArgumentException("LineID cannot be Null or Empty");
        }
        else
        {
            if (_IsLineIdInUse(lineID))
            {
                throw new ArgumentException("LineID must be unique");
            }
        }

        var item = new TradeLineItem(lineID)
        {
            GrossUnitPrice = 0m,
            NetUnitPrice = 0m,
            BilledQuantity = 0m,
            UnitCode = QuantityCodes.C62,
            TaxCategoryCode = TaxCategoryCodes.O
        };

        if (!string.IsNullOrWhiteSpace(name))
        {
            item.Name = name;
        }

        if (!string.IsNullOrWhiteSpace(sellerAssignedID))
        {
            item.SellerAssignedID = sellerAssignedID;
        }

        item.AssociatedDocument.Notes.Add(new Note(
            content: comment
            // no subjectcode
            // no contentcode
        ));

        TradeLineItems.Add(item);
        return item;
    } // !AddTradeLineCommentItem()


    /// <summary>
    /// Adds a new line to the invoice. The line id is generated automatically.
    ///
    /// Please note that this function returns the new trade line item object that you might use
    /// in your code to add more detailed information to the trade line item.
    /// </summary>
    /// <param name="name">Item name</param>
    /// <param name="netUnitPrice">Net price per unit</param>
    /// <param name="description">Item description</param>
    /// <param name="unitCode">Unit of measure code</param>
    /// <param name="unitQuantity">Quantity per unit</param>
    /// <param name="grossUnitPrice">Gross price per unit</param>
    /// <param name="billedQuantity">Quantity being invoiced</param>
    /// <param name="lineTotalAmount">net total including discounts and surcharges. This parameter is optional. If it is not filled, the line total amount is automatically calculated based on netUnitPrice and billedQuantity</param>
    /// <param name="taxType">Type of tax</param>
    /// <param name="categoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    /// <param name="comment">Optional comment</param>
    /// <param name="id">Optional global ID</param>
    /// <param name="sellerAssignedID">Seller's reference ID</param>
    /// <param name="buyerAssignedID">Buyer's reference ID</param>
    /// <param name="deliveryNoteID">Delivery note reference</param>
    /// <param name="deliveryNoteDate">Delivery note date</param>
    /// <param name="buyerOrderLineID">Buyer's order line reference</param>
    /// <param name="buyerOrderID">Buyer's order reference</param>
    /// <param name="buyerOrderDate">Order date</param>
    /// <param name="billingPeriodStart">Start of billing period</param>
    /// <param name="billingPeriodEnd">End of billing period</param>
    /// <returns>Returns the instance of the trade line item. You might use this object to add details such as trade allowance charges</returns>
    public TradeLineItem AddTradeLineItem(string name,
        decimal netUnitPrice,
        QuantityCodes unitCode,
        string description = null,
        decimal? unitQuantity = null,
        decimal? grossUnitPrice = null,
        decimal billedQuantity = 0,
        decimal? lineTotalAmount = null,
        TaxTypes? taxType = null,
        TaxCategoryCodes? categoryCode = null,
        decimal taxPercent = 0,
        string comment = null,
        GlobalID id = null,
        string sellerAssignedID = "", string buyerAssignedID = "",
        string deliveryNoteID = "", DateTime? deliveryNoteDate = null,
        string buyerOrderLineID = "", string buyerOrderID = "", DateTime? buyerOrderDate = null,
        DateTime? billingPeriodStart = null, DateTime? billingPeriodEnd = null
    )
    {
        return _AddTradeLineItem(
            lineID: _getNextLineId(),
            name,
            netUnitPrice,
            description: description,
            unitCode: unitCode,
            unitQuantity: unitQuantity,
            grossUnitPrice: grossUnitPrice,
            billedQuantity: billedQuantity,
            lineTotalAmount: lineTotalAmount,
            taxType: taxType,
            categoryCode: categoryCode,
            taxPercent: taxPercent,
            comment: comment,
            id: id,
            sellerAssignedID: sellerAssignedID,
            buyerAssignedID: buyerAssignedID,
            deliveryNoteID: deliveryNoteID,
            deliveryNoteDate: deliveryNoteDate,
            buyerOrderLineID: buyerOrderLineID,
            buyerOrderID: buyerOrderID, // Extended!
            buyerOrderDate: buyerOrderDate,
            billingPeriodStart: billingPeriodStart,
            billingPeriodEnd: billingPeriodEnd
        );
    } // !AddTradeLineItem()


    /// <summary>
    /// Adds a new line to the invoice. The line id is passed as a parameter.
    /// </summary>
    /// <param name="lineID">Line identifier</param>
    /// <param name="name">Item name</param>
    /// <param name="netUnitPrice">Net price per unit</param>
    /// <param name="description">Item description</param>
    /// <param name="unitCode">Unit of measure code</param>
    /// <param name="unitQuantity">Quantity per unit</param>
    /// <param name="grossUnitPrice">Gross price per unit</param>
    /// <param name="billedQuantity">Quantity being invoiced</param>
    /// <param name="lineTotalAmount">Total line amount</param>
    /// <param name="taxType">Type of tax</param>
    /// <param name="categoryCode">Tax category</param>
    /// <param name="taxPercent">Tax percentage</param>
    /// <param name="comment">Optional comment</param>
    /// <param name="id">Optional global ID</param>
    /// <param name="sellerAssignedID">Seller's reference ID</param>
    /// <param name="buyerAssignedID">Buyer's reference ID</param>
    /// <param name="deliveryNoteID">Delivery note reference</param>
    /// <param name="deliveryNoteDate">Delivery note date</param>
    /// <param name="buyerOrderLineID">Buyer's order line reference</param>
    /// <param name="buyerOrderID">Buyer's order reference</param>
    /// <param name="buyerOrderDate">Order date</param>
    /// <param name="billingPeriodStart">Start of billing period</param>
    /// <param name="billingPeriodEnd">End of billing period</param>
    /// <returns>Created trade line item</returns>
    public TradeLineItem AddTradeLineItem(string lineID,
        string name,
        decimal netUnitPrice,
        QuantityCodes unitCode,
        string description = null,
        decimal? unitQuantity = null,
        decimal? grossUnitPrice = null,
        decimal billedQuantity = 0,
        decimal? lineTotalAmount = null,
        TaxTypes? taxType = null,
        TaxCategoryCodes? categoryCode = null,
        decimal taxPercent = 0,
        string comment = null,
        GlobalID id = null,
        string sellerAssignedID = "", string buyerAssignedID = "",
        string deliveryNoteID = "", DateTime? deliveryNoteDate = null,
        string buyerOrderLineID = "", string buyerOrderID = "", DateTime? buyerOrderDate = null,
        DateTime? billingPeriodStart = null, DateTime? billingPeriodEnd = null
    )
    {
        return _AddTradeLineItem(lineID: lineID,
            name: name,
            netUnitPrice: netUnitPrice,
            description: description,
            unitCode: unitCode,
            unitQuantity: unitQuantity,
            grossUnitPrice: grossUnitPrice,
            billedQuantity: billedQuantity,
            lineTotalAmount: lineTotalAmount,
            taxType: taxType,
            categoryCode: categoryCode,
            taxPercent: taxPercent,
            comment: comment,
            id: id,
            sellerAssignedID: sellerAssignedID,
            buyerAssignedID: buyerAssignedID,
            deliveryNoteID: deliveryNoteID,
            deliveryNoteDate: deliveryNoteDate,
            buyerOrderLineID: buyerOrderLineID,
            buyerOrderID: buyerOrderID, // Extended!
            buyerOrderDate: buyerOrderDate,
            billingPeriodStart: billingPeriodStart,
            billingPeriodEnd: billingPeriodEnd
        );
    } // !AddTradeLineItem()


    internal TradeLineItem _AddTradeLineItem(string lineID,
        string name,
        decimal netUnitPrice,
        string description = null,
        QuantityCodes? unitCode = null,
        decimal? unitQuantity = null,
        decimal? grossUnitPrice = null,
        decimal billedQuantity = 0,
        decimal? lineTotalAmount = null,
        TaxTypes? taxType = null,
        TaxCategoryCodes? categoryCode = null,
        decimal taxPercent = 0,
        string comment = null,
        GlobalID id = null,
        string sellerAssignedID = "", string buyerAssignedID = "",
        string deliveryNoteID = "", DateTime? deliveryNoteDate = null,
        string buyerOrderLineID = "", string buyerOrderID = "", DateTime? buyerOrderDate = null,
        DateTime? billingPeriodStart = null, DateTime? billingPeriodEnd = null
    )
    {
        if (string.IsNullOrWhiteSpace(lineID))
        {
            throw new ArgumentException("LineID cannot be Null or Empty");
        }
        else
        {
            if (_IsLineIdInUse(lineID))
            {
                throw new ArgumentException("LineID must be unique");
            }
        }

        var newItem = new TradeLineItem(lineID)
        {
            GlobalID = id,
            SellerAssignedID = sellerAssignedID,
            BuyerAssignedID = buyerAssignedID,
            Name = name,
            Description = description,
            UnitCode = unitCode,
            NetQuantity = unitQuantity,
            GrossUnitPrice = grossUnitPrice,
            NetUnitPrice = netUnitPrice,
            BilledQuantity = billedQuantity,
            LineTotalAmount = lineTotalAmount,
            TaxType = taxType,
            TaxCategoryCode = categoryCode,
            TaxPercent = taxPercent,
            BillingPeriodStart = billingPeriodStart,
            BillingPeriodEnd = billingPeriodEnd
        };

        if (!string.IsNullOrWhiteSpace(comment))
        {
            newItem.AssociatedDocument.Notes.Add(new Note(comment));
        }

        if (!string.IsNullOrWhiteSpace(deliveryNoteID) || deliveryNoteDate.HasValue)
        {
            newItem.SetDeliveryNoteReferencedDocument(deliveryNoteID, deliveryNoteDate);
        }

        if (!string.IsNullOrWhiteSpace(buyerOrderLineID) || buyerOrderDate.HasValue || !string.IsNullOrWhiteSpace(buyerOrderID))
        {
            newItem.SetOrderReferencedDocument(buyerOrderID, buyerOrderDate, buyerOrderLineID);
        }

        TradeLineItems.Add(newItem);
        return newItem;
    } // !AddTradeLineItem()


    /// <summary>
    /// Checks whether a line id is already used, ignoring case.
    /// Existing items without line id (or associated document) are ignored.
    /// </summary>
    /// <param name="lineID">The line id to look for</param>
    private bool _IsLineIdInUse(string lineID)
    {
        return TradeLineItems?.Any(p => string.Equals(p?.AssociatedDocument?.LineID, lineID, StringComparison.OrdinalIgnoreCase)) == true;
    } // !_IsLineIdInUse()


    internal void _AddTradeLineItem(TradeLineItem item)
    {
        TradeLineItems.Add(item);
    } // !_AddTradeLineItem()


    /// <summary>
    /// Internal method to add multiple trade line items
    /// </summary>
    /// <param name="items">Collection of trade line items to add</param>
    internal void _AddTradeLineItems(IEnumerable<TradeLineItem> items)
    {
        TradeLineItems.AddRange(items);
    } // !_AddTradeLineItems()


    /// <summary>
    /// Gets all trade line items
    /// </summary>
    /// <returns>List of trade line items</returns>
    public List<TradeLineItem> GetTradeLineItems()
    {
        return TradeLineItems;
    } // !GetTradeLineItems()


    /// <summary>
    /// Checks if any trade line items exist
    /// </summary>
    /// <returns>True if trade line items exist, false otherwise</returns>
    public bool AnyTradeLineItems()
    {
        return TradeLineItems?.Count > 0;
    } // !AnyTradeLineItems()


    /// <summary>
    /// Sets the invoicing period (BG-14)
    /// </summary>
    /// <param name="billingPeriodStart">Start of the invoicing period</param>
    /// <param name="billingPeriodEnd">End of the invoicing period</param>
    /// <returns>The invoice descriptor</returns>
    public InvoiceDescriptor SetBillingPeriod(DateTime? billingPeriodStart, DateTime? billingPeriodEnd)
    {
        BillingPeriodStart = billingPeriodStart;
        BillingPeriodEnd = billingPeriodEnd;
        return this;
    } // !SetBillingPeriod()


    /// <summary>
    /// Sets up payment means information
    ///
    /// In case of direct debit or SEPA direct debit (Lastschrift), you have to pass 'identifkationsnummer
    /// (in German: Gläubiger ID, formatted as DE98ZZZxxxxxxxxxxx)
    /// and mandatsnummer (sometimes called Mandatsreferenz).        
    /// </summary>
    /// <param name="paymentCode">Payment means type</param>
    /// <param name="information">Additional payment information</param>
    /// <param name="identifikationsnummer">SEPA creditor identifier (in German: Gläubiger ID, formatted as DE98ZZZxxxxxxxxxxx)</param>
    /// <param name="mandatsnummer">SEPA mandate reference</param>
    public void SetPaymentMeans(PaymentMeansTypeCodes paymentCode, string information = "", string identifikationsnummer = null, string mandatsnummer = null)
    {
        PaymentMeans = new PaymentMeans
        {
            TypeCode = paymentCode,
            Information = information,
            SEPACreditorIdentifier = identifikationsnummer,
            SEPAMandateReference = mandatsnummer
        };
    } // !SetPaymentMeans()


    /// <summary>
    /// Sets up payment means for SEPA direct debit
    /// </summary>
    /// <param name="sepaCreditorIdentifier">SEPA creditor identifier</param>
    /// <param name="sepaMandateReference">SEPA mandate reference</param>
    /// <param name="information">Additional payment information</param>
    public void SetPaymentMeansSepaDirectDebit(string sepaCreditorIdentifier, string sepaMandateReference, string information = "")
    {
        PaymentMeans = new PaymentMeans
        {
            TypeCode = PaymentMeansTypeCodes.SEPADirectDebit,
            Information = information,
            SEPACreditorIdentifier = sepaCreditorIdentifier,
            SEPAMandateReference = sepaMandateReference
        };
    } // !SetPaymentMeans()


    /// <summary>
    /// Sets up payment means for bank card payment
    /// </summary>
    /// <param name="bankCardId">Bank card identifier</param>
    /// <param name="bankCardCardholder">Cardholder name</param>
    /// <param name="information">Additional payment information</param>
    public void SetPaymentMeansBankCard(string bankCardId, string bankCardCardholder, string information = "")
    {
        PaymentMeans = new PaymentMeans
        {
            TypeCode = PaymentMeansTypeCodes.BankCard,
            Information = information,
            FinancialCard = new FinancialCard
            {
                Id = bankCardId,
                CardholderName = bankCardCardholder
            }
        };
    } // !SetPaymentMeans()


    /// <summary>
    /// Adds a group of business terms to specify credit transfer payments
    ///
    /// BG-17
    /// </summary>
    /// <param name="iban">IBAN</param>
    /// <param name="bic">BIC</param>
    /// <param name="id">Optional: old German bank account no</param>
    /// <param name="bankleitzahl">Optional: old German Bankleitzahl</param>
    /// <param name="bankName">Optional: old German bank name</param>
    /// <param name="name">Optional: bank account name</param>
    public void AddCreditorFinancialAccount(string iban, string bic, string id = null, string bankleitzahl = null, string bankName = null, string name = null)
    {
        CreditorBankAccounts.Add(new BankAccount()
        {
            ID = id,
            IBAN = iban,
            BIC = bic,
            Bankleitzahl = bankleitzahl,
            BankName = bankName,
            Name = name
        });
    } // !AddCreditorFinancialAccount()


    internal void _AddCreditorFinancialAccount(BankAccount bankAccount)
    {
        CreditorBankAccounts.Add(bankAccount);
    } // !_AddCreditorFinancialAccount()


    /// <summary>
    /// Gets all creditor financial accounts
    ///
    /// BG-17
    /// </summary>
    /// <returns>List of creditor financial accounts</returns>
    public List<BankAccount> GetCreditorFinancialAccounts()
    {
        return CreditorBankAccounts;
    } // !GetCreditorFinancialAccounts()


    /// <summary>
    /// Checks if any creditor financial accounts exist
    ///
    /// BG-17
    /// </summary>
    /// <returns>True if creditor financial accounts exist, false otherwise</returns>
    public bool AnyCreditorFinancialAccount()
    {
        return CreditorBankAccounts?.Count > 0;
    } // !AnyCreditorFinancialAccount()


    /// <summary>
    /// Adds a debitor financial account with bank details
    /// </summary>
    /// <param name="iban">IBAN</param>
    /// <param name="bic">BIC</param>
    /// <param name="id">Optional: old German bank account no</param>
    /// <param name="bankleitzahl">Optional: old German Bankleitzahl</param>
    /// <param name="bankName">Optional: old German bank name</param>
    /// <param name="name">Optional: name of the debited account (BT-216, Factur-X 1.09+ / ZUGFeRD 2.5+, Extended profile only)</param>
    /// <returns>The bank account that was added</returns>
    public BankAccount AddDebitorFinancialAccount(string iban, string bic, string id = null, string bankleitzahl = null, string bankName = null, string name = null)
    {
        var retval = new BankAccount()
        {
            ID = id,
            IBAN = iban,
            BIC = bic,
            Bankleitzahl = bankleitzahl,
            BankName = bankName,
            Name = name
        };
        DebitorBankAccounts.Add(retval);
        return retval;
    } // !AddDebitorFinancialAccount()


    /// <summary>
    /// BT-91
    /// </summary>
    /// <param name="bankAccount">The bank account of the buyer to add</param>
    internal void _AddDebitorFinancialAccount(BankAccount bankAccount)
    {
        DebitorBankAccounts.Add(bankAccount);
    } // !_AddDebitorFinancialAccount()


    /// <summary>
    /// Gets all debitor financial accounts
    ///
    /// BT-91
    /// </summary>
    /// <returns>List of debitor financial accounts</returns>
    public List<BankAccount> GetDebitorFinancialAccounts()
    {
        return DebitorBankAccounts;
    } // !GetDebitorFinancialAccounts()


    /// <summary>
    /// Checks if any debitor financial accounts exist
    /// </summary>
    /// <returns>True if debitor financial accounts exist, false otherwise</returns>
    public bool AnyDebitorFinancialAccount()
    {
        return DebitorBankAccounts?.Count > 0;
    } // !AnyDebitorFinancialAccount()


    /// <summary>
    /// Adds a receivable specified trade accounting account with ID and type code
    ///
    /// BT-19
    /// </summary>
    /// <param name="AccountID">The account identifier</param>
    /// <param name="AccountTypeCode">The account type code</param>
    public void AddReceivableSpecifiedTradeAccountingAccount(string AccountID, AccountingAccountTypeCodes? AccountTypeCode = null)
    {
        _ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount()
        {
            TradeAccountID = AccountID,
            TradeAccountTypeCode = AccountTypeCode
        });
    } // !AddReceivableSpecifiedTradeAccountingAccount()


    /// <summary>
    /// Gets all receivable specified trade accounting accounts
    ///
    /// BT-19
    /// </summary>
    /// <returns>List of receivable specified trade accounting accounts</returns>
    public List<ReceivableSpecifiedTradeAccountingAccount> GetReceivableSpecifiedTradeAccountingAccounts()
    {
        return _ReceivableSpecifiedTradeAccountingAccounts;
    } // !GetReceivableSpecifiedTradeAccountingAccounts()


    /// <summary>
    /// Checks if any receivable specified trade accounting accounts exist
    ///
    /// BT-19
    /// </summary>
    /// <returns>True if receivable specified trade accounting accounts exist, false otherwise</returns>
    public bool AnyReceivableSpecifiedTradeAccountingAccounts()
    {
        return _ReceivableSpecifiedTradeAccountingAccounts?.Count > 0;
    } // !AnyReceivableSpecifiedTradeAccountingAccounts()


    /// <summary>
    /// Gets all logistics service charges
    /// </summary>
    /// <returns>List of service charges</returns>
    public List<ServiceCharge> GetLogisticsServiceCharges()
    {
        return ServiceCharges;
    } // !GetLogisticsServiceCharges()


    /// <summary>
    /// Gets all additional referenced documents
    /// </summary>
    /// <returns>List of additional referenced documents</returns>
    public List<AdditionalReferencedDocument> GetAdditionalReferencedDocuments()
    {
        return AdditionalReferencedDocuments;
    } // !GetAdditionalReferencedDocuments()


    /// <summary>
    /// List of tax registration numbers for the buyer
    ///
    /// BT-48
    /// </summary>
    /// <returns>The tax registrations of the buyer; changes to the list change the invoice</returns>
    public List<TaxRegistration> GetBuyerTaxRegistration()
    {
        return BuyerTaxRegistration;
    } // !GetBuyerTaxRegistration()


    /// <summary>
    /// List of tax registration numbers for the seller.
    ///
    /// BT-31
    /// </summary>
    public List<TaxRegistration> GetSellerTaxRegistration()
    {
        return SellerTaxRegistration;
    } // !GetSellerTaxRegistration()

    /// <summary>
    /// List of tax registration numbers for the seller's Tax representative.
    ///
    /// BT-63
    /// </summary>        
    public List<TaxRegistration> GetSellerTaxRepresentativeTaxRegistration()
    {
        return SellerTaxRepresentativeTaxRegistration;
    } // !GetSellerTaxRepresentativeTaxRegistration()


    /// <summary>
    /// List of tax registration numbers for the ship-to party.
    ///
    /// BT-63
    /// </summary>        
    public List<TaxRegistration> GetShipToTaxRegistration()
    {
        return _ShipToTaxRegistration;
    } // !GetShipToTaxRegistration()

    /// <summary>
    /// List of tax registration numbers of the invoicee (the party the invoice is addressed to, Extended profile only)
    /// </summary>
    /// <returns>The tax registrations of the invoicee; changes to the list change the invoice</returns>
    public List<TaxRegistration> GetInvoiceeTaxRegistration()
    {
        return _InvoiceeTaxRegistration;
    } // !GetInvoiceeTaxRegistration()

    /// <summary>
    /// Free text on header level
    ///
    /// BG-1
    /// </summary>
    /// <returns>The notes of the invoice</returns>
    public List<Note> GetNotes()
    {
        return Notes;
    } // !GetNotes()


    /// <summary>
    /// For specific scenarios, it might be necessary to specify the tax total amount in the accounting currency of the buyer or seller (instead of the invoice currency).
    /// This happens e.g. when the invoice is issued to a buyer in a foreign country and the tax authorities need to receive the tax total in the local currency
    /// for tax reporting purposes.
    /// </summary>
    /// <param name="taxTotalInAccountingCurrency">Tax in accounting currency</param>
    /// <param name="accountingCurrency">The accounting currency</param>
    public void SetTaxTotalInAccountingCurrency(decimal taxTotalInAccountingCurrency, CurrencyCodes accountingCurrency)
    {
        TaxTotalAmountInAccountingCurrency = taxTotalInAccountingCurrency;
        TaxCurrency = accountingCurrency;
    } // !SetTaxTotalInAccountingCurrency()


    private string _getNextLineId()
    {
        int? highestLineId = GetTradeLineItems()?.Select(i =>
            {
                if (int.TryParse(i.AssociatedDocument?.LineID, out var id))
                    return id;
                else return 0;
            }
        ).DefaultIfEmpty(0).Max() ?? 0;
        return highestLineId == null ? "1" : (highestLineId + 1).ToString();
    } // !_getNextLineId()
}
