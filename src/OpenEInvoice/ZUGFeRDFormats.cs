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

namespace OpenEInvoice;

/// <summary>
/// Syntax of the invoice XML
/// </summary>
public enum ZUGFeRDFormats
{
    /// <summary>
    /// Cross Industrie Invoice
    /// </summary>
    CII,

    /// <summary>
    /// Universal Business Language
    /// </summary>
    UBL,

    /// <summary>
    /// Polish structured invoice FA(3) of the national e-invoicing system KSeF (Krajowy System e-Faktur).
    /// Written independently of version and profile.
    /// </summary>
    KsefFa3,

    /// <summary>
    /// Italian e-invoice FatturaPA (FatturaElettronica 1.2.x) for the exchange system SdI, to public administrations (FPA12) and
    /// private businesses (FPR12). Written independently of version and profile.
    /// </summary>
    FatturaPA,

    /// <summary>
    /// Spanish e-invoice Facturae 3.2.2, for invoices to public administrations through FACe and between businesses.
    /// Written unsigned and independently of version and profile.
    /// </summary>
    Facturae,

    /// <summary>
    /// Czech e-invoice ISDOC 6.0.2 (the XML document, not the ISDOCX package). Written independently of version and profile.
    /// </summary>
    Isdoc,

    /// <summary>
    /// Austrian e-invoice ebInterface 6.1. Written independently of version and profile.
    /// </summary>
    EbInterface,

    /// <summary>
    /// Finnish e-invoice Finvoice 3.0, encoded in ISO-8859-15. Written independently of version and profile.
    /// </summary>
    Finvoice,

    /// <summary>
    /// Danish e-invoice OIOUBL 2.1 (UBL 2.1 syntax with the Danish NemHandel rules). Written independently of version and profile.
    /// </summary>
    OioUbl,

    /// <summary>
    /// Mexican e-invoice CFDI 4.0, written unsigned and unstamped (the signature Sello is left empty). Written independently of version and profile.
    /// </summary>
    Cfdi,

    /// <summary>
    /// Brazilian electronic invoice NF-e 4.00 (model 55), written unsigned. Written independently of version and profile.
    /// </summary>
    Nfe,

    /// <summary>
    /// Colombian electronic invoice of DIAN (UBL 2.1 with the DIAN extensions of the technical annex 1.9), written unsigned. Written independently of version and profile.
    /// </summary>
    Dian,

    /// <summary>
    /// Saudi electronic invoice of ZATCA (FATOORA, UBL 2.1 according to the ZATCA XML implementation standard), written unsigned. Written independently of version and profile.
    /// </summary>
    Zatca,

    /// <summary>
    /// Indian GST e-invoice (JSON according to schema INV-01 version 1.1 of the Invoice Registration Portal), written before registration. Written independently of version and profile.
    /// </summary>
    IndiaGst,

    /// <summary>
    /// Egyptian electronic invoice of the Egyptian Tax Authority (ETA, JSON document type version 1.0), written unsigned. Written independently of version and profile.
    /// </summary>
    Eta,

    /// <summary>
    /// Turkish electronic invoice of the GIB (UBL-TR 1.2, e-Fatura and e-Arşiv), written before signing
    /// </summary>
    UblTr,

    /// <summary>
    /// Malaysian e-invoice of the LHDNM (MyInvois, UBL 2.1 document version 1.1, unsigned)
    /// </summary>
    MyInvois,

    /// <summary>
    /// Peruvian e-invoice of SUNAT (UBL 2.1, customization 2.0: factura, boleta de venta, credit and debit note, unsigned)
    /// </summary>
    Sunat,

    /// <summary>
    /// Jordanian JoFotara e-invoice of the Income and Sales Tax Department (UBL 2.1, profile reporting:1.0: income, general sales tax and special tax invoices and returns, unsigned)
    /// </summary>
    JoFotara,

    /// <summary>
    /// Greek myDATA invoice of the Independent Authority for Public Revenue (AADE, InvoicesDoc v2.0.2, XML): invoices, credit invoices and retail receipts, unsigned
    /// </summary>
    MyData,

    /// <summary>
    /// Hungarian invoice data report of the NAV Online Számla system (InvoiceData 3.0, XML): invoices and, as modification documents, credit notes, debit notes and corrections
    /// </summary>
    NavOnlineInvoice,

    /// <summary>
    /// Chilean electronic tax document of the SII (DTE_v10, XML): factura electrónica (33), factura exenta (34), nota de débito (56) and nota de crédito (61), without electronic stamp (TED) and signature
    /// </summary>
    SiiDte,

    /// <summary>
    /// Ecuadorian electronic vouchers of the SRI (XML): factura (01, version 1.1.0), nota de crédito (04, 1.1.0) and nota de débito (05, 1.0.0), without the XAdES signature
    /// </summary>
    SriEcuador,

    /// <summary>
    /// Costa Rican electronic vouchers of the Ministerio de Hacienda (version 4.4, XML): factura (01), nota de débito (02), nota de crédito (03) and tiquete (04), without the XAdES signature
    /// </summary>
    HaciendaCR,

    /// <summary>
    /// Uruguayan electronic tax receipt of the DGI (CFE, XML): e-Factura (111) and e-Ticket (101) with their credit and debit notes, without the signature
    /// </summary>
    CfeUruguay,

    /// <summary>
    /// Guatemalan electronic tax document (DTE, FEL 0.2.0) of the SAT: factura, nota de crédito and nota de débito, unsigned and before certification
    /// </summary>
    FelGuatemala,

    /// <summary>
    /// Electronic tax voucher (e-CF 1.0) of the DGII of the Dominican Republic: factura de crédito fiscal (31), factura de consumo (32), nota de débito (33) and nota de crédito (34), unsigned
    /// </summary>
    EcfDominicanRepublic,

    /// <summary>
    /// Electronic document (DE, SIFEN 150) of the SET (DNIT) of Paraguay: factura electrónica, nota de crédito and nota de débito, unsigned and without QR code
    /// </summary>
    SifenParaguay,

    /// <summary>
    /// Electronic invoice (factura electrónica, version 1.00) of the Dirección General de Ingresos (DGI) of Panama
    /// </summary>
    FePanama,

    /// <summary>
    /// Declaration of a service (DPS, version 1.02) of the national standard of the Brazilian electronic service invoice (NFS-e Nacional), unsigned
    /// </summary>
    Nfse,

    /// <summary>
    /// Taiwanese e-invoice of the Ministry of Finance (MIG 4.1): invoice F0401 and allowance G0401 for credit notes
    /// </summary>
    MigTaiwan,

    /// <summary>
    /// Electronic invoice (ESF, InvoiceV2) of the Kazakh tax authority, import container without signature
    /// </summary>
    EsfKazakhstan,

    /// <summary>
    /// Billing record (registro de facturación de alta) of the Spanish VERI*FACTU system with the fingerprint of the hash chain, without SOAP envelope and signature; needs InvoiceFormatOptions.Verifactu
    /// </summary>
    Verifactu,

    /// <summary>
    /// TicketBAI invoice of the Basque provinces (Araba, Bizkaia, Gipuzkoa), version 1.2, without the XAdES signature; needs InvoiceFormatOptions.TicketBai
    /// </summary>
    TicketBai,

    /// <summary>
    /// Slovenian e-invoice eSLOG 2.0 (INVOIC, urn:eslog:2.00) of GZS, without signature
    /// </summary>
    Eslog,

    /// <summary>
    /// Brazilian consumer invoice NFC-e 4.00 (model 65), written unsigned and without the QR code (infNFeSupl). Written independently of version and profile.
    /// </summary>
    Nfce,

    /// <summary>
    /// Tunisian e-invoice TEIF 1.8.8 of Tunisie TradeNet (El Fatoora), written without the XAdES signature. Written independently of version and profile.
    /// </summary>
    Teif,

    /// <summary>
    /// Thai e-Tax Invoice of ETDA (version 2.0): tax invoice and debit and credit notes, written without the XAdES signature. Written independently of version and profile.
    /// </summary>
    ThaiETax,

    /// <summary>
    /// Bolivian SIAT factura compra-venta of the SIN, electronic (without signature) or computerised; needs InvoiceFormatOptions.Siat. Written independently of version and profile.
    /// </summary>
    Siat,

    /// <summary>
    /// UN/EDIFACT INVOIC D.96A, the classic EDI invoice (also credit and debit notes); the envelope can be set with InvoiceFormatOptions.Edifact. Written independently of version and profile.
    /// </summary>
    Edifact,

    /// <summary>
    /// cXML InvoiceDetailRequest, the invoice of the procurement networks such as SAP Business Network (Ariba), also credit and debit memos; the envelope can be set with InvoiceFormatOptions.Cxml. Written independently of version and profile.
    /// </summary>
    Cxml,

    /// <summary>
    /// CamInvoice, the Cambodian e-invoice of the General Department of Taxation (UBL 2.1 invoice, credit note and debit note, with VAT, specific tax, public lighting tax and accommodation tax). Written independently of version and profile.
    /// </summary>
    CamInvoice,

    /// <summary>
    /// Digital Invoicing (DI) of the Federal Board of Revenue of Pakistan: the JSON sale invoice or debit note sent to the FBR API (postinvoicedata); the sandbox scenario can be set with InvoiceFormatOptions.FbrDi. Written independently of version and profile.
    /// </summary>
    FbrDi,

    /// <summary>
    /// Documento Tributario Electrónico (DTE) of El Salvador (Ministerio de Hacienda, JSON): factura, comprobante de crédito fiscal, nota de crédito and nota de débito (normativa 2.0); environment, establishment and point of sale can be set with InvoiceFormatOptions.DteSv. Written independently of version and profile.
    /// </summary>
    DteSv,

    /// <summary>
    /// Tax invoice (podatkova nakladna, form J1201016) of Ukraine as XML for the State Tax Service (DPS); tax office and signer are set with InvoiceFormatOptions.PnUa. Written independently of version and profile.
    /// </summary>
    PnUa,

    /// <summary>
    /// Core Invoice and Credit Note of the Digital Business Networks Alliance (DBNAlliance, United States): UBL 2.3 with X12 code lists for units, payment means and tax types; the business process can be set with InvoiceFormatOptions.Dbna. Written independently of version and profile.
    /// </summary>
    Dbna,

    /// <summary>
    /// Universal transfer document (UPD, format 5.03 of the Federal Tax Service) of Russia, seller file with the function SCHFDOP (invoice and transfer document), in windows-1251; signer and exchange ids are set with InvoiceFormatOptions.UpdRu. Written independently of version and profile.
    /// </summary>
    UpdRu
}
