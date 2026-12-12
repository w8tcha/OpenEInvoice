# E-invoice formats by country

Many countries prescribe the format of electronic invoices. This page lists the format each country uses or requires and whether OpenEInvoice can create it.

> [!NOTE]
> Status as of December 2026. Mandates and deadlines change often; check the linked official source before relying on a date.

**Support** means:

- **Yes**: OpenEInvoice reads and writes the format. The `Profile` to use, or for a national XML format the `ZUGFeRDFormats` value, is given in brackets.
- **Read**: the format is an EN 16931 UBL or CII invoice with national rules. OpenEInvoice reads its EN 16931 content (national extensions are ignored) and writes it only as Peppol BIS or XRechnung, without the national specification identifier.
- **No**: not supported yet. *API only* means that the tax authority receives the invoice data through its own interface and there is no invoice document that a library could create; *no public schema* means that the authority has not published a format to build on.

Most European formats are national specifications of the European standard EN 16931, so one invoice model covers them. Peppol BIS Billing 3.0 also contains the national rules of Germany, Denmark, Greece, Italy, the Netherlands, Norway, Slovakia and Sweden. OpenEInvoice writes the structure; the data has to meet those national rules.

## Europe

| Country | Format | Syntax | Where it is used | Support |
|---|---|---|---|---|
| Albania | [e-invoice (fiscalisation)](https://www.tatime.gov.al) | UBL 2.1 or CII based on EN 16931, cleared through the CIS | Required for B2B and B2G since 2021 | No |
| Austria | [ebInterface](https://www.erechnung.gv.at), Peppol BIS Billing 3.0 | own XML, UBL | Required for invoices to the federal government | Peppol: Yes (`Peppol`); ebInterface: Yes (`ZUGFeRDFormats.EbInterface`) |
| Belarus | [ESCHF (electronic VAT invoice)](https://www.nalog.gov.by) | own XML, uploaded to the portal of the tax ministry | Required for VAT payers since 2016 | No (no public schema) |
| Belgium | [Peppol BIS Billing 3.0](https://einvoice.belgium.be) | UBL | Required for B2B invoices since 1 January 2026, and for B2G | Yes (`Peppol`) |
| Bosnia and Herzegovina | Fiscalisation (Federation of BiH) | not yet defined | Law in force since February 2026, dates from 2027 still open | No (no public schema) |
| Bulgaria | B2B e-invoicing (draft) | not yet defined | Draft law published in September 2026, planned from 2028 | No (no public schema) |
| Croatia | [EN 16931 with Croatian rules (HR-CIUS)](https://porezna-uprava.gov.hr) | UBL, CII | Required for B2B and B2G under Fiscalization 2.0 since 1 January 2026 | UBL: Yes (`HRCIUS`); CII: Read |
| Czechia | [ISDOC](https://isdoc.cz) | own XML | Common national format, voluntary | Yes (`ZUGFeRDFormats.Isdoc`) |
| Denmark | [OIOUBL](https://www.nemhandel.dk), Peppol BIS Billing 3.0 | UBL | Required for B2G | Peppol: Yes (`Peppol`); OIOUBL: Yes (`ZUGFeRDFormats.OioUbl`) |
| Estonia | EN 16931, Peppol BIS Billing 3.0 | UBL | B2G; since July 2025 the buyer can demand an EN 16931 invoice | Yes (`Peppol`) |
| Finland | [Finvoice](https://www.finanssiala.fi/en/topics/finvoice/), Peppol BIS Billing 3.0 | own XML, UBL | B2G; B2B on the buyer's request | Peppol: Yes (`Peppol`); Finvoice: Yes (`ZUGFeRDFormats.Finvoice`) |
| France | [Factur-X](https://fnfe-mpe.org/factur-x/), UBL or CII with French rules, [e-reporting](https://www.impots.gouv.fr/professionnel/je-passe-la-facturation-electronique) | PDF/A-3 + CII, UBL, CII | Receiving required for all businesses since September 2026; issuing for large and mid-sized companies since September 2026, for small companies from September 2027 | Factur-X: Yes (`Minimum` to `Extended`); e-reporting: Yes (`EReporting`); French UBL/CII: Read |
| Germany | [XRechnung](https://xeinkauf.de/xrechnung/), [ZUGFeRD](https://www.ferd-net.de) | CII, UBL, PDF/A-3 + CII | Required for B2G; B2B: receiving since 2025, issuing from 2027 (turnover above EUR 800,000) and 2028 (all) | Yes (`XRechnung`, `Comfort`, `Extended`) |
| Greece | Peppol BIS Billing 3.0, [myDATA](https://www.aade.gr/mydata) | UBL, own XML (reporting) | Peppol for B2G; myDATA reporting for all invoices | Peppol: Yes (`Peppol`); myDATA: Yes, XML (`ZUGFeRDFormats.MyData`) |
| Hungary | [Online Számla](https://onlineszamla.nav.gov.hu) | own XML (reporting) | Real-time reporting of all invoices | Yes, XML (`ZUGFeRDFormats.NavOnlineInvoice`) |
| Ireland | Peppol BIS Billing 3.0 | UBL | B2G | Yes (`Peppol`) |
| Italy | [FatturaPA](https://www.fatturapa.gov.it) | own XML | Required for B2B, B2G and B2C through the SDI since 2019 | Yes (`ZUGFeRDFormats.FatturaPA`) |
| Latvia | EN 16931, Peppol BIS Billing 3.0 | UBL | B2G; B2B planned from 2028 | Yes (`Peppol`) |
| Lithuania | [E.sąskaita](https://www.esaskaita.eu), [i.SAF](https://www.vmi.lt) | UBL (EN 16931), own XML (reporting) | E-invoices for B2G; i.SAF reporting of the VAT invoice register | E-invoice: Yes (`Peppol`); i.SAF: No |
| Luxembourg | Peppol BIS Billing 3.0 | UBL | Required for B2G | Yes (`Peppol`) |
| Netherlands | [Peppol BIS Billing 3.0, NLCIUS](https://www.peppol.nl) | UBL, CII | Required for B2G | Yes (`Peppol`, `NLCIUS`) |
| North Macedonia | E-invoicing (draft) | expected to follow EN 16931 | Draft law of August 2026: voluntary first, then required from 2027 | No (no public schema) |
| Norway | [EHF / Peppol BIS Billing 3.0](https://anskaffelser.no) | UBL | Required for B2G | Yes (`Peppol`) |
| Poland | [KSeF, structure FA(3)](https://ksef.podatki.gov.pl) | own XML | Required for B2B since 2026: large companies from February, most others from April | Yes (`ZUGFeRDFormats.KsefFa3`) |
| Portugal | [CIUS-PT](https://www.espap.gov.pt) | UBL, CII | B2G | Yes (`CIUSPT`) |
| Romania | [RO e-Factura, CIUS-RO](https://www.anaf.ro) | UBL, CII | Required for B2B and B2G | Yes (`CIUSRO`) |
| Russia | [UPD (universal transfer document)](https://www.nalog.gov.ru) | own XML (FNS format 5.03), exchanged through EDI operators | Voluntary for B2B; required for goods subject to labelling and traceability | Yes (`UpdRu`, seller file СЧФДОП) |
| Serbia | [SEF, EN 16931 with Serbian rules](https://www.efaktura.gov.rs) | UBL | Required for B2B and B2G | Yes (`SRBDT`) |
| Slovakia | [Peppol BIS Billing 3.0](https://www.financnasprava.sk) | UBL | B2B e-invoicing being introduced over Peppol; Slovak rules were added in Peppol BIS 3.1.0 (November 2026) | Yes (`Peppol`) |
| Slovenia | [eSLOG 2.0](https://www.epos.si/eslog), Peppol BIS Billing 3.0 | own XML (EN 16931 with national extensions), UBL | Required for B2G through UJP; B2B e-invoicing announced | eSLOG: Yes, unsigned (`ZUGFeRDFormats.Eslog`); Peppol: Yes (`Peppol`) |
| Spain | [Facturae](https://www.facturae.gob.es) | own XML | Required for B2G through FACe; B2B e-invoicing announced | Yes (`ZUGFeRDFormats.Facturae`) |
| Spain | [VERI\*FACTU billing records](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu.html) | own XML, sent to the AEAT | Required for invoicing software (outside the SII, the Basque Country and Navarre), phased in from 2027 | Yes, records of issue (`ZUGFeRDFormats.Verifactu`) |
| Spain (Basque Country) | [TicketBAI](https://www.euskadi.eus/ticketbai) | own XML, signed with XAdES, sent to the provincial treasury | Required in Araba, Bizkaia and Gipuzkoa for every invoice | Yes, unsigned (`ZUGFeRDFormats.TicketBai`) |
| Sweden | [Peppol BIS Billing 3.0](https://www.digg.se) | UBL | Required for B2G | Yes (`Peppol`) |
| Turkey | [UBL-TR (e-Fatura, e-Arşiv)](https://ebelge.gib.gov.tr) | UBL with national extensions | Required above revenue thresholds | Yes, e-Fatura and e-Arşiv, unsigned (`ZUGFeRDFormats.UblTr`) |
| Ukraine | [Tax invoice (податкова накладна)](https://tax.gov.ua) | own XML (J1201016), registered in the ERPN | Required for VAT payers | Yes, XML (`ZUGFeRDFormats.PnUa`) |
| United Kingdom | Peppol BIS Billing 3.0 | UBL | No mandate; used e.g. by the NHS | Yes (`Peppol`) |

## Asia-Pacific

| Country | Format | Syntax | Where it is used | Support |
|---|---|---|---|---|
| Australia | [Peppol PINT A-NZ](https://www.ato.gov.au/businesses-and-organisations/einvoicing) | UBL | B2G | Yes (`PintAUNZ`) |
| Azerbaijan | [e-qaimə-faktura](https://www.taxes.gov.az/en/page/e-qaime-faktura) | own XML | Required for VAT payers since 2017 | No |
| Cambodia | [CamInvoice](https://caminvoice.mef.gov.kh) | UBL 2.1, cleared through CamInvoice | B2G since 2025, B2B phased in from 2026 | Yes, XML (`ZUGFeRDFormats.CamInvoice`) |
| China | [Fully digitalised e-fapiao](https://www.chinatax.gov.cn) | XML / OFD through the tax platform | All VAT invoices | No |
| India | [GST e-invoice](https://einvoice.gst.gov.in) | JSON, registered at an IRP | B2B above a turnover threshold | Yes, before registration (`ZUGFeRDFormats.IndiaGst`) |
| Indonesia | [Coretax e-Faktur](https://www.pajak.go.id) | XML import file (TaxInvoiceBulk) | Required for VAT-registered businesses since January 2025 | No (no official schema, only an Excel template) |
| Japan | [Peppol PINT JP](https://www.digital.go.jp) | UBL | Voluntary, used for qualified invoices | Yes (`PintJP`) |
| Kazakhstan | [Electronic invoice (ESF)](https://esf.gov.kz) | own XML (InvoiceV2), signed and uploaded to the IS ESF | Required for VAT payers and for certain goods | Yes, InvoiceV2 (`ZUGFeRDFormats.EsfKazakhstan`) |
| Malaysia | [MyInvois](https://www.hasil.gov.my) | UBL 2.1 (XML or JSON) | Required, phased in by revenue | Yes, XML, unsigned (`ZUGFeRDFormats.MyInvois`) |
| Malaysia | [Peppol PINT MY](https://docs.peppol.eu/poac/my/pint-my/) | UBL | Exchange over the Peppol network | Yes (`PintMY`) |
| Mongolia | [eBarimt](https://ebarimt.mn) | API (PosAPI 3.0) | Required for receipts and invoices | No (API only) |
| New Zealand | [Peppol PINT A-NZ](https://www.procurement.govt.nz) | UBL | B2G | Yes (`PintAUNZ`) |
| Pakistan | [FBR Digital Invoicing](https://www.fbr.gov.pk/technical-documentation-di/163085/173959) | JSON through an API | Required for sales tax registered persons, phased in | Yes, JSON (`ZUGFeRDFormats.FbrDi`) |
| Philippines | [EIS (Electronic Invoicing System)](https://eis-cert.bir.gov.ph) | JSON through an API, signed | Large taxpayers and e-commerce by the end of 2026 | No (API only) |
| Singapore | [InvoiceNow, Peppol PINT SG](https://www.imda.gov.sg/invoicenow) | UBL | B2G; GST-registered businesses being phased in | Yes (`PintSG`) |
| South Korea | [Electronic tax invoice](https://www.nts.go.kr) | XML (KEC standard 3.0, UN/CEFACT based) | Required for corporations since 2011 and for individuals above a threshold | No (schema only for certified providers) |
| Sri Lanka | [RAMIS web API](https://www.ird.gov.lk) | API | Being phased in | No (API only, specification not public) |
| Taiwan | [E-invoice (MIG 4.1)](https://www.einvoice.nat.gov.tw) | own XML, uploaded through the Turnkey | Required for B2B and B2C (uniform invoices) | Yes, F0401 and G0401 (`ZUGFeRDFormats.MigTaiwan`) |
| Thailand | [e-Tax Invoice](https://etax.rd.go.th) (ETDA, CII) | UN/CEFACT CII with Thai namespaces, signed (XAdES) | Voluntary, accepted by the Revenue Department instead of paper | Yes, tax invoice and debit/credit notes, unsigned (`ZUGFeRDFormats.ThaiETax`) |
| Uzbekistan | [Electronic invoice](https://soliq.uz) | own format through accredited operators | Required since 2020 | No (no public schema) |
| Vietnam | [E-invoice (hóa đơn điện tử)](https://hoadondientu.gdt.gov.vn) | own XML | Required since July 2022 (Decree 254/2026 since July 2026) | No (no public schema) |

## Middle East and Africa

| Country | Format | Syntax | Where it is used | Support |
|---|---|---|---|---|
| Algeria | E-invoicing platform | not yet defined | Voluntary B2G pilot; the start planned for 2026 was postponed | No (no public schema) |
| Côte d'Ivoire | [FNE (standardised e-invoice)](https://www.dgi.gouv.ci) | API of the tax platform | Required since June 2025 | No (API only) |
| Egypt | [ETA e-invoice](https://www.eta.gov.eg) | JSON or XML, signed | Required for B2B | Yes, JSON, unsigned (`ZUGFeRDFormats.Eta`) |
| Ghana | [E-VAT](https://gra.gov.gh) | API | Phased in since 2023 | No (API only) |
| Israel | [Invoices model, allocation numbers](https://www.gov.il/en/service/request-assignment-number-for-tax-invoice) | API (allocation number per invoice) | B2B invoices above NIS 5,000 since June 2026 | No (API only) |
| Jordan | [JoFotara](https://www.istd.gov.jo) | UBL 2.1, reported to the ISTD | Required, phased in | Yes, XML (`ZUGFeRDFormats.JoFotara`) |
| Kenya | [eTIMS](https://www.kra.go.ke) | API (OSCU, VSCU) | Required for all businesses | No (API only) |
| Morocco | E-invoicing (planned) | UBL 2.1 announced | Planned; decree not yet published | No (no public schema) |
| Nigeria | [FIRS e-invoicing (MBS)](https://einvoice.firs.gov.ng) | JSON based on UBL / Peppol BIS through an API | Large taxpayers since November 2025, others phased in | No (API only) |
| Oman | [Peppol PINT OM](https://docs.peppol.eu/poac/om/pint-om/) | UBL, reported to the Oman Tax Authority | Pilot from August 2026, then phased in from April 2027 | Yes (`PintOM`) |
| Rwanda | [EBM](https://www.rra.gov.rw) | API (VSDC) | Required | No (API only) |
| Saudi Arabia | [ZATCA FATOORA](https://zatca.gov.sa/en/E-Invoicing) | UBL 2.1, signed, with QR code | Required, phased in by revenue | Yes, unsigned (`ZUGFeRDFormats.Zatca`) |
| Tunisia | [TEIF, El Fatoora](https://www.tradenet.com.tn) | own XML, signed (XAdES), through Tunisie TradeNet | Required for B2G and some sectors, being extended to B2B | Yes, unsigned (`ZUGFeRDFormats.Teif`) |
| United Arab Emirates | [Peppol PINT AE](https://mof.gov.ae) | UBL | Being introduced from 2026/2027 | Yes (`PintAE`) |
| Zambia | [Smart Invoice](https://www.zra.org.zm) | API (VSDC) | Required for all sales | No (API only) |
| Zimbabwe | [FDMS fiscalisation](https://www.zimra.co.zw) | API | Required for VAT-registered businesses | No (API only) |

## Americas

| Country | Format | Syntax | Where it is used | Support |
|---|---|---|---|---|
| Argentina | [Factura electrónica](https://www.afip.gob.ar/fe/) | web service (WSFEv1 and others); the invoice itself is printed or a PDF | Required | No (API only) |
| Bolivia | [SIAT, facturación en línea](https://siatinfo.impuestos.gob.bo) | own XML, electronic (signed) or computerised, sent online to the SIN | Required, by groups of taxpayers | Yes, factura compra-venta, unsigned (`ZUGFeRDFormats.Siat`) |
| Brazil | [NF-e, NFC-e](https://www.nfe.fazenda.gov.br), [NFS-e Nacional](https://www.gov.br/nfse) | own XML, signed | Required | NF-e: Yes, unsigned (`ZUGFeRDFormats.Nfe`); NFC-e: Yes, unsigned, without QR code (`ZUGFeRDFormats.Nfce`); NFS-e: Yes, DPS 1.02, unsigned (`ZUGFeRDFormats.Nfse`) |
| Chile | [DTE, boleta electrónica](https://www.sii.cl) | own XML, signed | Required for invoices; boletas for sales to consumers | Yes, XML without stamp and signature (`ZUGFeRDFormats.SiiDte`) |
| Colombia | [DIAN e-invoice](https://www.dian.gov.co) | UBL 2.1 with extensions, signed | Required | Yes, unsigned (`ZUGFeRDFormats.Dian`) |
| Costa Rica | [Comprobantes electrónicos](https://www.hacienda.go.cr) | own XML, signed (XAdES) | Required | Yes, XML 4.4, unsigned (`ZUGFeRDFormats.HaciendaCR`) |
| Dominican Republic | [e-CF](https://dgii.gov.do/cicloContribuyente/facturacion/comprobantesFiscalesElectronicosE-CF/) | own XML, signed | Required (phased in for large, medium and small taxpayers) | Yes, XML, unsigned (`ZUGFeRDFormats.EcfDominicanRepublic`) |
| Ecuador | [Comprobantes electrónicos](https://www.sri.gob.ec) | own XML, signed (XAdES-BES) | Required | Yes, XML, unsigned (`ZUGFeRDFormats.SriEcuador`) |
| El Salvador | [DTE](https://factura.gob.sv) | JSON, signed | Required, phased in since 2023; version 2.0 since 1 December 2026 | Yes, JSON (`ZUGFeRDFormats.DteSv`) |
| Guatemala | [FEL](https://portal.sat.gob.gt/portal/factura-electronica-fel/) | own XML, signed and certified | Required | Yes, XML, unsigned and uncertified (`ZUGFeRDFormats.FelGuatemala`) |
| Honduras | E-invoicing (planned) | not yet defined | Electronic modality optional, mandate being designed | No (no public schema) |
| Mexico | [CFDI 4.0](https://www.sat.gob.mx) | own XML, stamped by a PAC | Required | Yes, unsigned, with payment receipts (`ZUGFeRDFormats.Cfdi`) |
| Panama | [Factura electrónica](https://dgi.mef.gob.pa) | own XML, signed, authorized by a PAC | Required (phased in by taxpayer groups) | Yes, XML, unsigned (`ZUGFeRDFormats.FePanama`) |
| Paraguay | [SIFEN (e-Kuatia)](https://www.dnit.gov.py/web/e-kuatia) | own XML, signed | Required (phased in by taxpayer groups) | Yes, XML, unsigned (`ZUGFeRDFormats.SifenParaguay`) |
| Peru | [SUNAT e-invoice](https://cpe.sunat.gob.pe) | UBL 2.1, signed | Required | Yes, XML, unsigned (`ZUGFeRDFormats.Sunat`) |
| United States | Peppol BIS Billing 3.0, [DBNAlliance](https://www.dbnalliance.org) | UBL | No mandate | Peppol: Yes (`Peppol`); DBNAlliance: Yes (`Dbna`) |
| Uruguay | [CFE](https://www.gub.uy/direccion-general-impositiva) | own XML, signed | Required | Yes, XML, unsigned (`ZUGFeRDFormats.CfeUruguay`) |
| Venezuela | Digital invoices by authorised printers | no structured format | Required for special taxpayers through authorised providers | No (no structured format) |

## Formats that need clearance

In Italy, Poland, Saudi Arabia, India, Egypt, Jordan, Tunisia, Turkey and most of Latin America, an invoice is only valid after a government platform has accepted it, and many formats have to be signed or carry a QR code. OpenEInvoice creates and reads the invoice XML; signing and sending it to the platform is left to your application or service provider.

## EDI between trading partners

Independent of the country, many retailers, carmakers and their suppliers exchange invoices as UN/EDIFACT INVOIC messages (EDIFACT D.96A or its GS1 subset EANCOM). OpenEInvoice writes and reads them as `ZUGFeRDFormats.Edifact`, see [Writing a UN/EDIFACT INVOIC](#writing-a-unedifact-invoic-edi). Suppliers of buyers that purchase through a procurement network such as SAP Business Network (Ariba) send cXML invoices instead, see [Writing a cXML invoice](#writing-a-cxml-invoice-procurement-networks). ANSI X12 (810), the EDI standard of North America, is not supported, because its specification is not freely available.

## Writing a Peppol invoice

```csharp
InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 11), CurrencyCodes.EUR);
// ... seller, buyer, lines ...
desc.ReferenceOrderNo = "PO-4711";                     // BT-10 buyer reference, or OrderNo (BT-13)
desc.SetSellerElectronicAddress("0123456789", ElectronicAddressSchemeIdentifiers.Unternehmensnummer);
desc.SetBuyerElectronicAddress("9876543210", ElectronicAddressSchemeIdentifiers.Unternehmensnummer);

desc.Save("invoice.xml", ZUGFeRDVersion.Version23, Profile.Peppol, ZUGFeRDFormats.UBL);
```

The output is checked against the official Peppol BIS Billing validation rules (releases 3.0.22 and 3.1.0) and the UBL 2.1 schema. Before saving, OpenEInvoice checks the Peppol rules that depend on your data: a buyer or order reference (PEPPOL-EN16931-R003), electronic addresses of seller and buyer (R010, R020), at most one note unless seller and buyer are German (R002), and a mandate reference for direct debit (R061). Invoices with the Peppol specification identifier, including national Peppol specifications such as EHF, are read with `Profile.Peppol`.

## Writing a national CIUS invoice

A national CIUS (core invoice usage specification) restricts EN 16931 for one country. OpenEInvoice writes it with the full EN 16931 data, as for the EN 16931 profile, and with the specification identifier of the country, in UBL and (except Serbia and Croatia) CII:

```csharp
desc.Save("invoice.xml", ZUGFeRDVersion.Version23, Profile.NLCIUS, ZUGFeRDFormats.UBL); // or ZUGFeRDFormats.CII
```

- **Netherlands (`NLCIUS`):** identifier `urn:cen.eu:en16931:2017#compliant#urn:fdc:nen.nl:nlcius:v1.0` (SI-UBL 2.0 in UBL). Before saving, OpenEInvoice checks the rules that depend on the data: an order line reference needs the purchase order reference (BR-NL-13), and for a Dutch seller a KVK (`GlobalIDSchemeIdentifiers.DutchChambersScheme`, 0106) or OIN (`Oin`, 0190) number as legal registration identifier (BR-NL-1), a buyer or order reference (BR-NL-2), a complete seller address (BR-NL-3), a KVK or OIN number for a Dutch buyer (BR-NL-10) and the payment means codes 30, 48, 49, 57, 58 or 59 (BR-NL-12). The output is checked against the [official validation artefacts](https://github.com/peppolautoriteit-nl/validation). Invoices for the Dutch government are usually sent through Peppol as `Peppol`, which contains the same Dutch rules.
- **Romania (`CIUSRO`):** identifier `urn:cen.eu:en16931:2017#compliant#urn:efactura.mfinante.ro:CIUS-RO:1.0.1`, for the e-Factura system. Before saving, OpenEInvoice checks: an invoice number with at least one digit (BR-RO-010), the invoice types 380, 381, 384, 389 and 751 (BR-RO-020), RON as VAT accounting currency (`TaxCurrency`) for invoices in another currency (BR-RO-030), seller street and city (BR-RO-081, BR-RO-091), a seller VAT or tax registration identifier and a buyer legal or VAT identifier (BR-RO-065, BR-RO-120), and a complete delivery address (BR-RO-180, BR-RO-211). Romanian addresses need the county as ISO 3166-2:RO code in `CountrySubdivisionName` (e.g. `"RO-CJ"`), and addresses in Bucharest (`"RO-B"`) the sector `"SECTOR1"` to `"SECTOR6"` as city (BR-RO-100, BR-RO-110). Length limits are checked by the official validator only. The UBL output is checked against the official rules of the Romanian Ministry of Finance (ro16931-ubl 1.0.9); CII is written with the same identifier. Submitting the invoice to ANAF (SPV) is not part of OpenEInvoice.
- **Portugal (`CIUSPT`):** identifier `urn:cen.eu:en16931:2017#compliant#urn:feap.gov.pt:CIUS-PT:2.1.1`. CIUS-PT uses the Portuguese tax categories `TaxCategoryCodes.NOR` (normal rate), `INT` (intermediate), `RED` (reduced), `ISE` (exempt), `OUT`, `IC` and `NA` next to the EN 16931 codes, the SAF-T PT document types `InvoiceType.InvoicePT` (FT), `SimplifiedInvoicePT` (FS), `InvoiceReceiptPT` (FR), `DebitNotePT` (ND), `CreditNotePT` (NC, written as UBL credit note) and the insurance types RP, RE, CS, LD and RA, and the exemption reason codes of the Portuguese tax authority `TaxExemptionReasonCodes.M01_PT` to `M99_PT` (the code may have at most five characters, so the VATEX codes do not fit). The exemption reason of an exempt line (`E`, `ISE`) is written as the item attributes that CIUS-PT defines for it and read back into `TaxExemptionReasonCode` and `TaxExemptionReason`. Before saving, OpenEInvoice checks the document type, the seller and buyer VAT identifiers (BR-CIUS-PT-01, -03), the seller address (BR-CIUS-PT-05 to -07), a delivery address (`ShipTo`) with street, city and post code (BR-CIUS-PT-66), the preceding invoice of credit and debit notes (BR-CIUS-PT-25, -65) and the exemption reason of exempt lines (BR-CIUS-PT-17). Payment terms are written on one line and quantities with three decimals. The UBL output is checked against the official CIUS-PT 2.1.1 rules; CII is written with the same identifier.
- **Serbia (`SRBDT`, UBL only):** identifier `urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.rs:srbdt:2022`, for the SEF system. Serbia does not allow the tax point date (BT-7); set the tax point date code `Tax.DueDateTypeCode` instead (`DeliveryDate` needs `ActualDeliveryDate`, `PaymentDate` a payment due date). Seller and buyer need a VAT identifier `RS` followed by 9 or 13 digits and the electronic address of the same number without `RS` under `ElectronicAddressSchemeIdentifiers.SerbiaVatNumber` (9948); the buyer needs a registration number (8 or 13 digits) as legal organization without scheme, the seller a tax registration with `TaxRegistrationSchemeID.FC`, which is written with the tax scheme `RS-VAT-STATUS`. The Serbian VAT categories `TaxCategoryCodes.R`, `OE`, `SS` and `N` are available. OpenEInvoice checks these rules before saving; the output is checked against the official Serbian rules and the EN 16931 rules. The SEF extension (`srbdtext`) and submitting the invoice to SEF are not supported.
- **Croatia (`HRCIUS`, UBL only):** HR-CIUS 2025 with the Croatian extension, identifier `urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.hr:cius-2025:1.0#conformant#urn:mfin.gov.hr:ext-2025:1.0`, for Fiscalization 2.0. Croatia requires the issue time `InvoiceIssueTime` as `hh:mm:ss`, the business process `BusinessProcess` (`P1` to `P12` or `P99:` with the buyer's process), the operator who issued the invoice in `OperatorName` and `OperatorID` (the operator's OIB, written as `cac:SellerContact`), the electronic addresses of seller and buyer, a payment due date when an amount is due, and a KPD product classification on every line (`AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CG, classCode: "62.20.30")`), except in prepayment invoices and credit notes. VAT identifiers of Croatian parties must be valid OIBs (checked with the ISO 7064 check digit). OpenEInvoice checks these rules before saving; the output is checked against the official HR-CIUS rules 1.0.4 and the EN 16931 rules. Whether a KPD code is on the official list is not checked. The Croatian tax totals of the extension (`HR:POVNAK` and other amounts outside the VAT base) are not supported, nor is sending the invoice to the tax authority.

## Writing a Peppol PINT invoice

Australia, New Zealand, Japan, Singapore, Malaysia and the United Arab Emirates use Peppol PINT, the international Peppol billing specification with national rules. It is written like Peppol BIS, with the profile of the country:

```csharp
desc.SetSellerElectronicAddress("53004085616", ElectronicAddressSchemeIdentifiers.AustralianBusinessNumberAbn);
desc.SetBuyerElectronicAddress("9429041535426", ElectronicAddressSchemeIdentifiers.EanLocationCode); // NZBN, scheme 0088

desc.Save("invoice.xml", ZUGFeRDVersion.Version23, Profile.PintAUNZ, ZUGFeRDFormats.UBL);
```

The business process (BT-23) defaults to `urn:peppol:bis:billing`. Before saving, OpenEInvoice checks the electronic addresses of seller and buyer (ibr-080, ibr-081). Unlike Peppol BIS, PINT does not require a buyer or order reference, and it is not limited to VAT:

- **Australia, New Zealand, Singapore:** use `TaxTypes.GST`. A tax identifier with `TaxRegistrationSchemeID.VA` is written with the tax scheme `GST`.
- **Singapore:** the GST categories have their own codes (`TaxCategoryCodes.SR`, `SRCA_S`, `ZR`, `ES33`, `OS` and so on), GIRO and PayNow are `PaymentMeansTypeCodes.GiroSG` and `PayNowSG`, and invoices in a foreign currency state the totals in SGD as `AdditionalReferencedDocumentTypeCode.SgdTotalExclGstSG` and `SgdTotalInclGstSG`. An invoice with GST needs the seller GST identifier and a `UniversallyUniqueIdentifier` (BR-105-GST-SG, BR-108-GST-SG).
- **Malaysia:** the tax categories are `TaxCategoryCodes.SA` (sales tax), `SE` (service tax), `HVG`, `LVG`, `E`, `O` and `TTX` (tourism tax, written without a rate). A line that carries a further tax, such as tourism tax on a hotel stay with service tax, keeps its main category in `TaxCategoryCode` and the further tax in `AdditionalTaxes`:

  ```csharp
  line.AdditionalTaxes.Add(new TradeLineItemTax
  {
      TypeCode = TaxTypes.AAL,
      CategoryCode = TaxCategoryCodes.TTX,
      PerUnitAmount = 10m, // per night; the amount is calculated from the billed quantity if TaxAmount is empty
      BaseUnitMeasure = QuantityCodes.DAY
  });
  ```

  It is written as a further classified tax category and as a line tax total (aligned-ibrp-ttx-09). The tourism tax must also be part of the document tax breakdown (`desc.AddApplicableTradeTax(...)` with `TaxTypes.AAL` and `TaxCategoryCodes.TTX`). Only PINT writes further line taxes; EN 16931 profiles allow one tax category per line.
- **Oman:** PINT OM adds the Omani business terms (BTOM) that are reported to the Oman Tax Authority. Required are the transaction type `TransactionTypeCode` (BTOM-001, 20 flags such as `"10000000000000000000"` for a full and `"01000000000000000000"` for a simplified tax invoice; written as the name of the invoice type code), a `UniversallyUniqueIdentifier` of version 5 (BTOM-002), `InvoiceIssueTime`, the seller address with `Street`, `Street2`, `AddressLine3`, `City` and `Postcode`, the seller phone and, for a full tax invoice, the buyer VAT identifier or identifier. VAT identifiers are `OM` followed by ten digits, the standard rate is 5 %, invoices in another currency need `TaxCurrency = CurrencyCodes.OMR`. Every line carries `NatureCode` `"G"` (goods) or `"S"` (services) and, as product classifications, the 6 digit ISIC code (list `CC`), for goods the 12 digit Oman HS code (list `HS`) and optionally the service type (list `MP`); a simplified tax invoice needs none of them. Exempt and zero rated breakdowns take the codes `TaxExemptionReasonCodes.VATEX_OM_01` to `_12` and `VATZR_OM_01` to `_16`. A credit or debit note gives `CreditNoteReasonCode` (`CAN`, `VAT`, `VAL`, `QTY` or `OTH`) and the preceding invoice with number, date and `UniversallyUniqueIdentifier`. Amounts keep three decimals (baisa) and every line its VAT amount, zero for exempt, zero rated and out of scope lines. These rules are checked before saving; the output is checked against the UBL 2.1 schema, and all 40 examples of the specification are read and written back with the same amounts and codes. The Schematron of PINT OM itself (XSLT 2.0) was not run.
- **United Arab Emirates:** PINT AE adds UAE business terms (BTAE). Required are the transaction type `TransactionTypeCode` (BTAE-02, eight flags such as `"00000000"`; checked before saving, ibr-154-ae) and `UniversallyUniqueIdentifier` (BTAE-07, ibr-193-ae). Optional: `CreditNoteReasonCode` (BTAE-03), `TaxExchangeRate` (BTAE-04), `ContractReferencedDocument.Description` (contract value, BTAE-05), `BillingFrequencyCode` (BTAE-06), `BeneficiaryID` (BTAE-01), `PrincipalID` (BTAE-14), `CustomsReferenceNumber` (BTAE-21), `ApplicableTradeDeliveryTermsCode` (Incoterms, BTAE-22), `AdditionalReferencedDocumentTypeCode.AedTotalInclVatAE` (BTAE-20), and on the legal organisation `RegistrationTypeCode` and `RegistrationAuthority` (BTAE-11/12, 15/16, 18/19). On the line: `ItemTypeCode` (BTAE-13), `NatureCode` (BTAE-09), `ServiceAccountingCode` (BTAE-17), `LotNumber` (BTAE-24), and `LineTotalAmountIncludingTax` and `LineTaxAmount` (BTAE-10, BTAE-08), which are calculated if left empty. The UAE categories include `TaxCategoryCodes.N` (standard rate additional VAT, margin scheme), the exemption reasons `TaxExemptionReasonCodes.DL8_46_1_AE` to `DL8_46_4_AE`, and the invoice type `InvoiceType.OutOfScopeOfVatInvoice` (480). Exempt lines are written without a rate and with their exemption reason.

`TaxRegistration.TaxSchemeID` keeps the tax scheme of a registration as it was read (Malaysia, for instance, gives the TIN with scheme `GST`), so it is written back unchanged.

The output is checked against the official PINT validation rules of each country. The invoice issue time (IBT-168) is kept in `InvoiceIssueTime` as written, e.g. `"07:54:00Z"`. Known limits: PINT business terms without an EN 16931 counterpart (such as line-level order and despatch references in Japan) are not read. In two official PINT AE examples the line exemption code `VATEX-AE-EDU` is lost on reading, because it is in neither the PINT AE nor the EN 16931 exemption code list.

## Writing a KSeF FA(3) invoice (Poland)

Poland's national e-invoicing system KSeF uses its own XML structure, FA(3). OpenEInvoice writes it from the same invoice model and reads it back; `InvoiceDescriptor.Load()` recognises an FA(3) file automatically. Version and profile are ignored for this format:

```csharp
desc.Save("faktura.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.KsefFa3);
```

The mapping:

- **Parties:** the seller needs a Polish NIP (10 digits, with or without `PL`) as tax registration. A buyer with a Polish NIP is written as `NIP`, one with an EU VAT identifier as `KodUE`/`NrVatUE`, any other tax number as `NrID`, otherwise as `BrakID`. Street goes to `AdresL1`, post code and city to `AdresL2`.
- **Tax rates:** category `S` with 23, 22, 8, 7, 5, 4 or 3%; `Z` is `0 KR`, `K` (intra-community supply) `0 WDT`, `G` (export) `0 EX`, `E` `zw` (the exemption reason is written as legal basis `P_19A`), `O` `np I`, and `AE` `oo` for a Polish buyer (domestic reverse charge) or `np II` for a foreign buyer. The totals per rate (`P_13_x`, `P_14_x`) come from the VAT breakdown.
- **Document types:** `Invoice` and `SelfBilledInvoice` are written as `VAT`, `CreditNote` and `Correction` as correction invoice `KOR` with the corrected invoice from `AddInvoiceReferencedDocument()` (number and date required). A credit note is written with negative amounts, as a KSeF correction shows the change, and read back as a credit note with positive amounts.
- **Other data:** delivery date or billing period (`P_6`, `OkresFa`), lines, notes and payment terms text (`DodatkowyOpis`), due dates, payment means and bank accounts (`Platnosc`), contract and order reference (`WarunkiTransakcji`), prepaid amount (`Rozliczenie`), and for a foreign currency the exchange rate `TaxExchangeRate` (`KursWalutyZ`, with the VAT in PLN).

The output is checked against the official FA(3) schema, and the reader against the sample invoices of the Polish Ministry of Finance. Not supported: prepayment and settlement invoices (`ZAL`, `ROZ`) and their corrections, the simplified invoice (`UPR`), third parties (`Podmiot3`), the split payment and margin scheme flags, new means of transport, attachments, and the KSeF number of a corrected invoice (corrections are written as referring to an invoice issued outside KSeF). Document level allowances and charges are written as lines with a negative or positive amount. Sending the invoice to KSeF and the KSeF QR code are not part of OpenEInvoice.

## Writing a FatturaPA invoice (Italy)

Italy exchanges all invoices as FatturaPA through the exchange system SdI. OpenEInvoice writes and reads FatturaPA 1.2.x; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Save("IT01234567890_00001.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FatturaPA);
```

The mapping:

- **Recipient:** the buyer's electronic address selects the SdI recipient. `ElectronicAddressSchemeIdentifiers.CodiceUnivocoIpa` (six characters) writes an invoice to a public administration (`FPA12`), `Coddest` (seven characters) a recipient code, `PostaElettronicaCertificata` a PEC address. Without one, the code is `0000000`, or `XXXXXXX` for a foreign buyer. The transmitter is the seller, and the progressive number is taken from the letters and digits of the invoice number.
- **Parties:** seller and buyer need a name, street, city and country, and an Italian address a five digit post code; the province goes in `CountrySubdivisionName`. The seller needs a VAT identifier with country prefix; an Italian buyer needs a VAT identifier or a fiscal code (`TaxRegistrationSchemeID.FC`). The seller's tax regime is `SellerTaxRegime` (`RegimeFiscale`, default `RF01`). Texts are restricted to the Latin-1 characters FatturaPA allows; other letters lose their accents.
- **VAT:** each VAT breakdown is a `DatiRiepilogo`. A rate of 0% needs a nature (`Natura`). Set an Italian nature code as exemption reason code, e.g. `TaxExemptionReasonCodes.N3_5_IT` for a declaration of intent; otherwise it follows from the category (`Z` N3.6, `E` N4, `AE` N6.9, `K` N3.2, `G` N3.1, `O` N2.2). The exemption reason text is written as `RiferimentoNormativo`.
- **Document types:** `Invoice` (TD01), `PrepaymentInvoice` (TD02), `CreditNote` (TD04, with positive amounts and the corrected invoice in `DatiFattureCollegate`) and `DebitNote` (TD05).
- **Other data:** lines with seller, buyer and standard item codes, line billing period, notes (`Causale`), order, contract and despatch references, rounding, payment means, due dates and the first bank account (`DatiPagamento`). Document level allowances and charges are written as discount (`SC`) and charge (`AC`) lines, as FatturaPA's VAT summary has to add up from the lines, and read back as allowances and charges.

The output is checked against the official FatturaPA 1.2.4 schema, and the official sample invoices are read and written back with the same VAT summary. Not supported: withholding tax (`DatiRitenuta`), stamp duty (`DatiBollo`), pension fund contributions (`DatiCassaPrevidenziale`), the other document types (TD06 and the self-billing and integration types TD16 to TD29), the split payment flag `EsigibilitaIVA`, CUP and CIG codes, transport data, attachments and files with several invoices (only the first is read). Sending the invoice to SdI and signing it are not part of OpenEInvoice.

## Writing a Facturae invoice (Spain)

Spanish public administrations receive invoices as Facturae through FACe, and Facturae is one of the formats allowed for B2B invoices. OpenEInvoice writes Facturae 3.2.2 and reads Facturae 3.2.x; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Save("F2026-0042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Facturae);
```

The mapping:

- **Parties:** seller and buyer need a name, street, city, country and a tax identifier, and a Spanish address a five digit post code; the province is `CountrySubdivisionName` (else the city). A Spanish VAT identifier is written as NIF without the `ES` prefix (residence `R`), EU VAT identifiers keep their prefix (`U`), others are written as given (`E`). Parties are written as legal entities.
- **Public administrations:** set the DIR3 codes of the buyer in `BuyerAccountingOffice` (oficina contable), `BuyerManagingBody` (órgano gestor) and `BuyerProcessingUnit` (unidad tramitadora); they are written as administrative centres with the roles 01, 02 and 03, which FACe requires.
- **VAT:** each VAT breakdown is a tax with type 01 (IVA). Lines without VAT get a special taxable event: exempt (`01`) for the categories `E`, `Z`, `K` and `G`, not subject (`02`) for `O` and `AE`, with the exemption reason as text. Exemption reasons are also written as legal literals.
- **Document types:** `Invoice` (class `OO`), and `CreditNote` and `Correction` as corrective invoices (`OR`) that need the corrected invoice (`AddInvoiceReferencedDocument()` with number and date). A credit note is written with negative amounts as correction by differences, a correction as complete correction. `CreditNoteReasonCode` takes the Facturae reason code (`01` to `16`, `80` to `85`); without one, `16` (taxable base) is used for credit notes and `10` for corrections.
- **Other data:** lines with seller item code, unit, line allowances and charges and billing period; document level allowances and charges, prepaid amount, order and contract reference, notes, and due dates with payment means and bank account.

The output is checked against the official Facturae 3.2.2 schema; there are no official sample invoices to read. Not supported: the XAdES signature that FACe requires (sign the file with a signing tool before sending it), withheld taxes (IRPF), equivalence surcharge, other taxes such as IGIC and IPSI, individuals as parties, batches with several invoices (only the first is read), factoring and attachments. Sending the invoice to FACe is not part of OpenEInvoice.

## Writing an ISDOC invoice (Czechia)

ISDOC is the common Czech e-invoice format, read by most Czech accounting systems. OpenEInvoice writes ISDOC 6.0.2 and reads ISDOC 6.0.x; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Save("FV2026042.isdoc", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Isdoc);
```

The mapping:

- **Parties:** seller and buyer need a name, street, post code, city and country. The house number is split from the street (`Na Příkopě 12/3`). The company identification number (IČO) is the party's legal organization id (`SpecifiedLegalOrganization`), else the number of a Czech VAT identifier with eight digits; tax registrations are written with the scheme VAT or TIN.
- **Currency:** an invoice in the local currency gives all amounts in it. For an invoice in a foreign currency, set `TaxCurrency` (e.g. CZK) and `TaxExchangeRate`: the amounts are written in both currencies, as ISDOC requires.
- **VAT:** each VAT breakdown is a tax subtotal; reverse charge (`AE`) sets the reverse charge flag. Lines without VAT get the exemption reason as VAT note, or a default text of the Czech VAT act. Supplies outside the scope of VAT (`O`) are written as not subject to VAT.
- **Document types:** `Invoice` (1), `CreditNote` (2) and `DebitNote` (3). Credit and debit notes need the corrected invoice (`AddInvoiceReferencedDocument()`); like all ISDOC documents, they have positive amounts.
- **Other data:** document level allowances and charges are written as lines, as ISDOC has none, and read back as allowances and charges. Order, delivery note and contract references (a contract needs a date), notes, payment means, due dates and the bank account are written too. For a Czech IBAN, the account number and bank code are derived from it. The variable symbol is the payment reference, or else the digits of the invoice number. The document UUID is derived from seller, number and date, so the same invoice always gets the same UUID.

The output is checked against the official ISDOC 6.0.2 schema and passes the official Schematron rules (after correcting two typos in them, see `documentation/isdoc`). Not supported: the ISDOCX package with attachments, signatures, tax deposits (advance invoices, document types 4 to 6), simplified tax documents, local reverse charge codes for goods under § 92a, store batches, and references from lines to orders and delivery notes.

## Writing an ebInterface invoice (Austria)

Austria's federal administration receives invoices as ebInterface or Peppol BIS through e-Rechnung.gv.at, and ebInterface is used between Austrian businesses too. OpenEInvoice writes ebInterface 6.1 and reads ebInterface 6.0 and 6.1; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Save("RE-2026-042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EbInterface);
```

The mapping:

- **Parties:** seller (`Biller`) and buyer (`InvoiceRecipient`) need a name, post code, city and country. A party without VAT identifier gets `00000000`, as ebInterface expects. The legal organization id is written as company register number (`FN`), a tax number (`FC`) as `FS`. The buyer's order number (`OrderNo`, else `ReferenceOrderNo`) is the order reference that the federal administration requires; the seller's order number is written to the biller.
- **VAT:** VAT categories are written as they are (UNCL 5305, including `AA` for the reduced rate), with the exemption reason as comment. With `TaxCurrency` and `TaxExchangeRate`, the exchange information and the VAT amounts in the accounting currency are written too.
- **Document types:** `Invoice`, `PartialInvoice`, `PrepaymentInvoice` (advance payment), `SelfBilledInvoice` (self-billing), `CreditNote` (credit memo) and `DebitNote` (subsequent debit); referenced invoices are related documents.
- **Other data:** lines with item codes, units, line allowances and charges, billing period and order line reference; document level reductions and surcharges, delivery date or period, prepaid and rounding amounts, notes, payment by transfer (all bank accounts), SEPA direct debit (creditor id, mandate, debtor account) or card, due date and cash discounts (`PaymentTermsType.Skonto`).

The output is checked against the official ebInterface 6.1 schema, and the official sample invoices are read and written back with the same totals. Not supported: the ordering party, line classifications, other taxes besides VAT (`OtherTax`, `OtherVATableTax`), below-the-line items, extensions and several item lists (they are read into one list). Sending the invoice to e-Rechnung.gv.at is not part of OpenEInvoice.

## Writing a Finvoice invoice (Finland)

Finvoice is the e-invoice of the Finnish banks and is used for business and consumer invoices; Finnish public bodies accept Finvoice and Peppol BIS. OpenEInvoice writes Finvoice 3.0 and reads Finvoice 1.3 to 3.0; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Save("LASKU-2026-42.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Finvoice);
```

The mapping follows the EN 16931 references of the official Finvoice data list:

- **Encoding and numbers:** the file is encoded in ISO-8859-15 as Finvoice requires; characters outside it are written as character references. Amounts use a decimal comma, dates the format `CCYYMMDD`. OpenEInvoice reads these files on all target frameworks; other software on .NET Core needs `System.Text.Encoding.CodePages` to load them with `XmlDocument.Load()`.
- **Parties:** the business ID (Y-tunnus) is the legal organization id; without one it is derived from a Finnish VAT ID (`FI12345678` becomes `1234567-8`). The VAT ID, contact, address and ship-to party are written as well.
- **Document types:** `CreditNote` is written as `INV02` with negative amounts and quantities, as Finvoice requires; every other type as `INV01`, with the UNTDID 1001 code in `InvoiceTypeCodeUN`. Referenced invoices, order, contract, buyer reference and project are written.
- **VAT:** VAT categories (`VatCode`) with rate, exemption reason and exemption reason code (`VatExemptionReasonCode`). Finnish rates such as 25.5 % are written as `25,5`.
- **Payment:** the seller's bank account is required (`EpiAccountID`). A numeric Finnish reference (for example `1232`) or an RF creditor reference in `PaymentReference` becomes the payment reference (`EpiRemittanceInfoIdentifier`). Also written: due date, cash discounts, SEPA direct debit and card payment.

The output is checked against the official Finvoice 3.0 schema. Finance Finland publishes no Finvoice 3.0 sample invoices. The official sample invoices (Finvoice 2.01) are read and written back as valid Finvoice 3.0 with the same totals. Not supported: the message transmission details for operators (`MessageTransmissionDetails`, so the electronic addresses are not written), sub rows (`SubInvoiceRow`, which are skipped when reading), attachments, factoring and consumer e-invoice details.

## Writing an OIOUBL invoice (Denmark)

OIOUBL is the Danish UBL format of the NemHandel network and is required for invoices to Danish public bodies, which also accept Peppol BIS. OpenEInvoice writes OIOUBL 2.1 (customization `OIOUBL-2.1`, profile `Procurement-BilSim-1.0`) and reads OIOUBL 2.0 and 2.1; `InvoiceDescriptor.Load()` tells OIOUBL apart from other UBL invoices by its customization ID. Version and profile are ignored for this format:

```csharp
desc.Save("F-2026-042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.OioUbl);
```

The Danish Business Authority has announced that NemHandel BIS 4 will replace OIOUBL 2.1 around 2028–2029; until then OIOUBL 2.1 remains in use. The mapping follows the official OIOUBL schematron:

- **Parties:** seller and buyer need an endpoint (`EndpointID`). It is taken from the electronic address when OIOUBL knows its scheme (GLN `0088`, CVR `0184`, SE `0198`, P number `0096`, the VAT number schemes and others), else from a GLN global id, else from the VAT ID. CVR and SE numbers are written as `DK12345678` and read back as eight digits. The seller also needs a legal ID (`PartyLegalEntity/CompanyID`): a CVR number, else the legal organization id or VAT ID.
- **Buyer reference:** OIOUBL requires a buyer contact ID. OpenEInvoice writes `ReferenceOrderNo` there, or the buyer contact's name when there is no reference.
- **Document types:** `CreditNote` is written as a `CreditNote` document with positive amounts. Invoice, proforma, factored and del credere invoices are written as `Invoice` with the type code; other types are rejected.
- **VAT:** categories `S` become `StandardRated`, `AE` becomes `ReverseCharge`, and all other categories (`Z`, `E`, `K`, `G`, `O`) are merged into one `ZeroRated` subtotal, so they are read back as `Z`, or as `E` when there is an exemption reason. OIOUBL allows one rate per category. In the totals, `TaxExclusiveAmount` holds the VAT total, as OIOUBL requires. Line allowances and charges are included in the net price, because OIOUBL checks the line amount against price × quantity.
- **Payment:** a Danish account (registration number in `Bankleitzahl` plus account number, or a Danish IBAN) is written as bank transfer `42`, any other IBAN with its BIC as `31`. A payment slip in `PaymentReference` (FIK, for example `+71<000000000012345+85123456<`) is written as `93`. Also written: direct debit with mandate, card, cash, NemKonto, due date and cash discount.
- **Units:** OIOUBL uses the 2001 edition of UN/ECE Recommendation 20, so `H87` (piece) and `XPP` are written as `EA`.

The output gives no errors in the official OIOUBL schematron (version 1.17.2) and is checked against the UBL 2.1 schema. The official sample invoice and credit note are read and written back with the same totals. Not supported: signatures and UBL extensions, attachments, delivery addresses, the other OIOUBL profiles (orders, catalogues) and line allowances as separate elements.

## Writing a CFDI invoice (Mexico)

CFDI (Comprobante Fiscal Digital por Internet) is required for every invoice in Mexico. The issuer signs the CFDI with its CSD certificate, and an authorised certification provider (PAC) validates and stamps it (`TimbreFiscalDigital`) before it is valid. OpenEInvoice writes the CFDI 4.0 XML that goes into signing and stamping, and reads CFDI 4.0 and 3.3, signed and stamped or not; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.SellerTaxRegime = "601";                         // RegimenFiscal
desc.BuyerTaxRegime = "603";                          // RegimenFiscalReceptor
desc.SellerCertificateNumber = "30001000000500003416"; // NoCertificado of the CSD
desc.SellerCertificate = certificateBase64;            // Certificado
desc.Save("A-1042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Cfdi);
```

Signing is not part of OpenEInvoice: the signature (`Sello`) is written empty, and the signing software computes it from the original string (cadena original) and fills it in. The mapping:

- **Parties:** the RFC of seller and buyer is their tax registration (VA or FC, an `MX` prefix is removed). The seller's postal code is the place of issue (`LugarExpedicion`), the buyer's the postal code of the tax address. `SellerTaxRegime`, `BuyerTaxRegime` and `BuyerInvoiceUse` (`UsoCFDI`, default `G03`) hold the SAT catalogue codes. A buyer outside Mexico without RFC is written with the generic RFC `XEXX010101000`, its country (`ResidenciaFiscal`), its tax number (`NumRegIdTrib`), regime 616 and use `S01`.
- **Document types:** `CreditNote` is written as type `E` (egreso) with positive amounts; the other supported types as `I` (ingreso). Referenced invoices whose ID is a fiscal folio (UUID) are written as related CFDIs: credit notes with relation `01`, debit notes `02`, corrections `04` (substitution).
- **Lines:** the product key (`ClaveProdServ`) is a product classification with list `TST` (UNSPSC, on which the SAT catalogue is based), else `01010101`; the unit code is written as `ClaveUnidad`. CFDI has no document level allowances and charges: allowances are spread over the lines with the same VAT category and rate as discount (`Descuento`), charges become lines of their own.
- **Taxes:** VAT (IVA) categories `S` and `Z` are written as rate (`Tasa`), `E` as exempt (`Exento`), `O` as not subject to tax (`ObjetoImp` 01), exports (`G`, `K`) with rate 0. Further line taxes (`TradeLineItem.AdditionalTaxes`) are IEPS (`TaxTypes.EXC`, as rate or as amount per unit) and, with `Withheld`, withheld VAT (`TaxTypes.VAT`) and income tax (ISR, `TaxTypes.IND`). Tax amounts are calculated per line, as CFDI requires, and summed up for the document. Withholdings reduce `Total`; when reading, they make `DuePayableAmount` lower than `GrandTotalAmount`.
- **Payment:** a payment due later than the invoice date is written as `PPD` with payment form `99`; otherwise `PUE` with the payment form of the payment means (cash 01, cheque 02, transfer 03, credit card 04, debit card 28). For a currency other than MXN the exchange rate to MXN (`TaxCurrency` MXN and `TaxExchangeRate`) is required as `TipoCambio`.

The output is checked against the official CFDI 4.0 schema with the SAT catalogues, and a stamped sample CFDI is read and written back with the same totals. The SAT checks done by the PAC beyond the schema (for example that the RFC and name match the tax register) are not checked. Not supported: signing and stamping, the global invoice for the general public (`InformacionGlobal`, RFC `XAXX010101000`), complements other than payment receipts (foreign trade, payroll), third parties (`ACuentaTerceros`), customs data and property tax accounts.

### Payment receipts (Complemento de pagos 2.0)

An invoice paid in instalments or after its issue (`PPD`) needs a payment receipt for every payment: a CFDI of type `P` with the payment supplement Pagos 2.0. OpenEInvoice writes it from an `InvoiceDescriptor` with `ReceivedPayments` and without lines; `PaidDocument.FromInvoice()` takes the paid share of the taxes from the invoice:

```csharp
var receipt = InvoiceDescriptor.CreateInvoice("P-17", DateTime.Today, CurrencyCodes.MXN);   // number (Folio) and date of the receipt
receipt.SetSeller("ESCUELA KEMPER URGATE", "42501", "Pachuca", "Av. Juárez 10", CountryCodes.MX);
receipt.AddSellerTaxRegistration("EKU9003173C9", TaxRegistrationSchemeID.VA);
receipt.SellerTaxRegime = "601";
receipt.SetBuyer("MUNICIPIO DE CUAUTITLAN IZCALLI", "54800", "Cuautitlán Izcalli", "Calle 1", CountryCodes.MX);
receipt.AddBuyerTaxRegistration("MCI7306249Y1", TaxRegistrationSchemeID.VA);
receipt.BuyerTaxRegime = "603";

var payment = new ReceivedPayment { Date = DateTime.Now, TypeCode = PaymentMeansTypeCodes.CreditTransferNonSEPA, OperationNo = "963852" };
payment.Documents.Add(PaidDocument.FromInvoice(invoice, "<folio fiscal (UUID) of the stamped invoice>", paidAmount: 580m, previousBalance: 1160m, instalment: 2));
receipt.ReceivedPayments.Add(payment);
receipt.Save("P-17.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Cfdi);
```

The receipt has the currency `XXX`, the totals 0, the use `CP01` and the single concept `84111506` (Pago). For every payment it writes the date, the payment form, the currency with the exchange rate to MXN, the amount (the sum of the paid amounts if `Amount` is empty), the bank accounts and the paid documents with instalment, previous balance, paid amount, remaining balance and their taxes (`ObjetoImpDR` 01 when a document has no taxes). A document in another currency than the payment needs its `Equivalence`. The taxes of each payment (`ImpuestosP`) and the totals in MXN (`Totales`) are calculated from those of the documents, as by the SAT rules. A payment receipt is read back into `ReceivedPayments`. The output is checked against the official schema Pagos20.xsd, and the payment examples of CfdiUtils (MIT) are read and written back with the same values and totals.

## Writing an NF-e (Brazil)

The NF-e (Nota Fiscal Eletrônica, model 55) is the Brazilian electronic invoice for goods. The issuer signs it with its ICP-Brasil certificate and sends it to the state tax authority (SEFAZ), which authorises it; the authorised NF-e is kept together with the protocol in an `nfeProc` envelope. OpenEInvoice writes the unsigned NF-e 4.00 and reads NF-e 4.00, also inside `nfeProc`; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
desc.Seller.CityCode = "3550308";          // IBGE municipality code (cMun)
desc.Seller.CountrySubdivisionName = "SP"; // state (UF)
desc.Seller.AddressLine3 = "Bela Vista";   // district (bairro)
desc.Save("NFe-1042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Nfe);
```

Signing, sending to SEFAZ and the DANFE are not part of OpenEInvoice; service invoices are written as NFS-e (see below). The mapping:

- **Number and key:** the invoice number is the NF-e number (up to nine digits), optionally with the series (`1-1042`). OpenEInvoice builds the 44 digit access key (`Id`) with a numeric code derived from the invoice and its check digit. `TestEnvironment` writes `tpAmb` 2 (homologação).
- **Parties:** CNPJ or CPF is the legal organization id or a tax registration `FC`, the state registration (IE) a tax registration `VA` (`ISENTO` for exempt buyers). Addresses need district (`AddressLine3`), IBGE municipality code (`Party.CityCode`), state and CEP; the house number is taken from the end of the street (`S/N` without one). A buyer outside Brazil is written with its foreign tax ID (`idEstrangeiro`) and the address `EXTERIOR`. `SellerTaxRegime` holds the tax regime (`CRT`): 1, 2 or 4 for Simples Nacional, otherwise the normal regime 3.
- **Items:** product code (`cProd`), GTIN or `SEM GTIN`, NCM (product classification with list `HS`, `00` without one) and CFOP (`TradeLineItem.FiscalOperationCode`; without one 5102, 6102 or 7102 for sales within the state, to another state or abroad, and 1202, 2202 or 3202 for returns). Line allowances and the document allowances are written as discount (`vDesc`), line and document charges as other costs (`vOutro`), spread over the items.
- **Taxes:** ICMS is the VAT category: `S` with its rate as `ICMS00` (Simples Nacional: `CSOSN` 102), `E` as exempt (CST 40), `Z`, `O` and exports as not taxed (CST 41). PIS, COFINS and IPI are further line taxes (`TradeLineItem.AdditionalTaxes` with `SchemeName` `PIS`, `COFINS` or `IPI` and a rate); without them PIS and COFINS are written as other operations without amount (CST 99). ICMS, PIS and COFINS are included in the prices; only IPI is added to the NF-e total (`vNF`). When reading, `GrandTotalAmount` is therefore `vNF`, and `TaxTotalAmount` holds the ICMS.
- **Document types:** `CreditNote` is written as a return (`finNFe` 4, inbound) referencing the original NF-e by its access key, `DebitNote` as a complementary NF-e (`finNFe` 2).
- **Payment:** the payment means as `tPag` (cash, cheque, card, bank transfer, otherwise other); payment terms with due dates as instalments (`cobr/dup`).

The output is checked against the official NF-e 4.00 schemas (package PL_010 v1.30) with a placeholder signature, as the schema requires a signature. The SEFAZ business rules beyond the schema (for example the check digits of CNPJ and IE or the tax calculation per state) are not checked. Not supported: ICMS tax substitution (ST), the interstate ICMS difference (DIFAL), the fields of the tax reform (IBS, CBS, IS), transport details, import declarations and the other ICMS situations.

### Consumer invoices (NFC-e, model 65)

Sales to final consumers in shops are documented with the NFC-e (Nota Fiscal de Consumidor Eletrônica, model 65) instead of a paper receipt. It has the layout of the NF-e and is written from the same descriptor with `ZUGFeRDFormats.Nfce`:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("1-2001", DateTime.Now, CurrencyCodes.BRL);           // series-number
// seller as for the NF-e; the consumer is optional
desc.SetBuyer("Maria da Silva", string.Empty, string.Empty, string.Empty, CountryCodes.BR);
desc.AddBuyerTaxRegistration("529.982.247-25", TaxRegistrationSchemeID.FC);                      // CPF, if the consumer asks for it
desc.AddTradeLineItem("Pao frances", netUnitPrice: 0.78m, unitCode: QuantityCodes.H87, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 0m);
desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
desc.Save("NFCe-2001.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Nfce);
```

The differences to the NF-e: model 65 in the header and the access key, the DANFE NFC-e as print format (`tpImp` 4), always a final consumer present in the shop (`indFinal` 1, `indPres` 1) and an operation within the state (`idDest` 1). The consumer is written only when it has a CPF, CNPJ or foreign id, without state registration and with its address only when it is complete. There are no instalments (`cobr`), and only sales (`Invoice`) are supported; returns are NF-e. In the test environment the first item is named as the SEFAZ requires. The QR code and the URL of the consultation (`infNFeSupl`) depend on the CSC token of the issuer and the state's web services and are not written. The output is checked against the NF-e 4.00 schema, and example NFC-e of the sped-nfe and sped-da projects (used locally only) are read and written back with the same values, apart from the approximate tax total (`vTotTrib`) and the loyalty points payment type.

## Writing a DIAN invoice (Colombia)

The Colombian electronic invoice (factura electrónica de venta) is a UBL 2.1 document with the DIAN extensions of the technical annex 1.9. The issuer signs it (XAdES-EPES), sends it to DIAN for validation before handing it to the buyer, and identifies it by the CUFE, a SHA-384 hash over the main data. OpenEInvoice writes the unsigned invoice and credit note and reads both; `InvoiceDescriptor.Load()` recognises them by the DIAN extensions. Version and profile are ignored for this format:

```csharp
desc.NumberingAuthorization = new NumberingAuthorization
{
    ID = "18760000001",                     // DIAN numbering resolution
    StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2027, 12, 31),
    Prefix = "SETP", From = 990000000, To = 995000000,
    TechnicalKey = "fc8eac422eba16e22ffd8c6f94b3f40a6e38162c"  // clave técnica, only used for the CUFE
};
desc.IssuingSoftware = new IssuingSoftware { ID = "56f2ae4e-...", ProviderID = "900373115", Pin = "12345" };
desc.Seller.CityCode = "11001";             // DANE municipality code
desc.SellerTaxRegime = "O-13";              // fiscal responsibilities (TaxLevelCode)
desc.Save("SETP990000042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Dian);
```

Signing, sending to DIAN, the graphic representation and the QR code image are not part of OpenEInvoice. The mapping:

- **Number and keys:** the invoice number is the prefix of the numbering resolution followed by a number of the authorized range. OpenEInvoice computes the CUFE (invoices, with the technical key) or CUDE (credit notes, with the software PIN), the software security code and the QR code text; technical key and PIN are not written. `TestEnvironment` writes the test environment (`ProfileExecutionID` 2).
- **Parties:** the NIT is a tax registration `FC` (with or without check digit), written with its check digit; a tax registration `VA` marks the party as responsible for IVA. Natural persons without NIT are identified by their cédula (legal organization id), buyers without any identification as final consumer (222222222222), foreign buyers by their tax number (type 50). Colombian addresses need the DANE municipality code (`Party.CityCode`). `SellerTaxRegime` and `BuyerTaxRegime` hold the fiscal responsibilities (`R-99-PN` when empty).
- **Taxes:** IVA is the VAT category: `S` with its rate, `Z` and exports as 0 %, `E` and `O` as excluded without IVA. Further taxes are line taxes (`TradeLineItem.AdditionalTaxes`) with `SchemeName` `INC`, `IC` or `ICA`; withholdings (`ReteIVA`, `ReteRenta`, `ReteICA`, or withheld VAT and income tax) are written as `WithholdingTaxTotal` and do not reduce the payable amount. Document level allowances and charges are spread over the lines with the same IVA rate.
- **Document types:** `Invoice` (type 01, export 02) and `CreditNote` (type 91) referencing the corrected invoice; foreign currency needs the exchange rate to COP (`TaxCurrency` COP and `TaxExchangeRate`).
- **Payment:** payment on credit when a payment term has a due date after the invoice date, otherwise cash; the payment means code is written as is.

The CUFE calculation is checked against the example of the technical annex, and the output against the UBL 2.1 schemas. DIAN publishes the validation rules of the technical annex but no schema of its own that was available for this implementation; the DIAN specific parts (extensions, code lists, rules) follow the technical annex 1.9 and are not checked against official DIAN validation tools. Not supported: debit notes, the support document (documento soporte), POS documents, payroll, the AIU and health sector fields and the other DIAN document types.

## Writing a ZATCA invoice (Saudi Arabia)

The Saudi electronic invoice (FATOORA) of the Zakat, Tax and Customs Authority (ZATCA) is a UBL 2.1 invoice according to the ZATCA XML implementation standard. In the integration phase the issuing device signs every invoice and chains it to the previous one by its hash; standard tax invoices (B2B) are cleared by ZATCA before they are handed to the buyer, simplified tax invoices (B2C) are reported within 24 hours. OpenEInvoice writes the unsigned invoice, credit note and debit note and reads them; `InvoiceDescriptor.Load()` recognises them by the profile `reporting:1.0`. Version and profile are ignored for this format:

```csharp
desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString();
desc.InvoiceCounter = 42;                        // ICV of the issuing device
desc.PreviousInvoiceHash = previousHash;         // PIH, empty for the first invoice
desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, "1010010000"); // commercial registration (CRN)
desc.Seller.BuildingNumber = "2322";             // national address
desc.Seller.AddressLine3 = "Al Olaya";           // district
desc.Save("INV-2026-0042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Zatca);
```

Signing (the cryptographic stamp and the UBL extensions), the invoice hash, clearance and reporting at ZATCA and the QR code image are not part of OpenEInvoice; the ZATCA SDK or the signing software of the device completes the invoice. The mapping:

- **Document:** `UniversallyUniqueIdentifier`, `InvoiceCounter` and `PreviousInvoiceHash` are required by ZATCA. A buyer with a VAT number or an identification makes a standard tax invoice (`01`), otherwise a simplified tax invoice (`02`); a standard invoice to a buyer outside Saudi Arabia is marked as export, `SelfBilledInvoice` as self-billing. `CreditNote` (381) and `DebitNote` (383) are written as `Invoice` with the referenced invoice and the first note as the reason; `PrepaymentInvoice` is written as 386. The QR code text holds the basic fields (seller, VAT number, time stamp, total, VAT); signing software adds the hash and signature fields.
- **Parties:** the VAT number is the tax registration `VA` (15 digits, starting and ending with 3). The seller needs its identification as legal organization id, with the scheme in `RegistrationTypeCode` (default `CRN`; for buyers `NAT` in Saudi Arabia, otherwise `OTH`). Saudi addresses need street, building number (`Party.BuildingNumber`, or four digits at the start or end of the street), district (`AddressLine3`), city and five digit postal code.
- **Taxes:** VAT categories `S` (15 % or 5 %), `Z`, `E` and `O`; the exemption reason is the `ExemptionReasonCode` of the VAT breakdown with the Saudi codes `TaxExemptionReasonCodes.VATEX_SA_...`, written with the text ZATCA requires. Zero rated exports default to `VATEX-SA-32`, category `O` to `VATEX-SA-OOS`. The VAT total is also written in SAR; for VAT in another currency `TaxExchangeRate` is required.

The output is checked against the UBL 2.1 schemas; generated invoices and the official samples of the ZATCA SDK 3.4.6 read and written again pass the EN 16931 and ZATCA rules shipped with the SDK, apart from the rules on the cryptographic stamp that signing fulfils. These rules are licensed under the LGPL and therefore not part of the repository. Not supported: prepayment deductions (prepaid amounts with the prepayment lines), summary, nominal and third party invoices, and the other ZATCA transaction flags.

## Writing a GST e-invoice (India)

The Indian GST e-invoice is a JSON document according to schema INV-01 (version 1.1). The supplier uploads it to an Invoice Registration Portal (IRP), which returns it signed with the invoice reference number (IRN) and a QR code. OpenEInvoice writes the JSON for upload and reads it; `InvoiceDescriptor.Load()` recognises it by its structure. Version and profile are ignored for this format:

```csharp
desc.AddSellerTaxRegistration("29AAACE1234A1Z5", TaxRegistrationSchemeID.VA);   // GSTIN
desc.AddBuyerTaxRegistration("27AABCS1234B1Z2", TaxRegistrationSchemeID.VA);
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "73181500"); // HSN or SAC
desc.Save("INV-2026-0042.json", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.IndiaGst);
```

Registration at the IRP (authentication, IRN, signed QR code) is not part of OpenEInvoice. The mapping:

- **Document:** `Invoice`, `CreditNote` and `DebitNote` as INV, CRN and DBN; the invoice number has up to 16 characters. The first note becomes the remark, referenced invoices the preceding documents, order and contract the contract references.
- **Parties:** the GSTIN is a tax registration `VA` (or `FC`); its first two digits give the state. The buyer must be registered, or be outside India (export, written as `URP` with place of supply 96). Without a GSTIN the state comes from `CountrySubdivisionName` (state code or name), for example for the ship-to party. Addresses need street, city and six digit PIN code.
- **Items:** every item needs its HSN code (goods) or SAC code (services, starting with 99) as product classification with list `HS`; units are converted to the GST unit codes (UQC, `OTH` for others). Item allowances and the document allowances (spread over the items with the same rate) are written as item discounts; item charges cannot be expressed. Document charges without GST (category `O`) are written as other charges.
- **Taxes:** GST is the VAT category `S` with one of the GST rates; it is written as CGST and SGST (each half the rate) when supplier and place of supply are in the same state, otherwise as IGST. `Z`, `E`, `O` and exports (`G`) are written with rate 0. The compensation cess and a state cess are further item taxes (`TradeLineItem.AdditionalTaxes` with `SchemeName` `CESS` or `STATECESS` and a rate).
- **Currency:** the e-invoice is in INR; for another currency `TaxExchangeRate` converts the amounts, and the total in the foreign currency is added. When reading, all amounts are INR.

The output is checked against a copy of the JSON schema 1.1 (the NIC portals that publish the official schema were not reachable). The IRP validations beyond the schema (for example GSTIN check digits, the active status of the parties or the tolerances of the calculations) are not checked. Not supported: reverse charge, supplies to SEZ units, deemed exports, e-commerce operators, B2C (no e-invoice), e-way bill details, batch and attribute details.

## Writing an ETA invoice (Egypt)

The Egyptian electronic invoice of the Egyptian Tax Authority (ETA) is a JSON (or XML) document of document type version 1.0. The issuer signs it (CAdES-BES) and submits it to the ETA, which validates it and assigns its UUID. OpenEInvoice writes the unsigned JSON document and reads it, also the first document of a submission (`{"documents": [...]}`); `InvoiceDescriptor.Load()` recognises it by its structure. Version and profile are ignored for this format:

```csharp
desc.SellerActivityCode = "4620";                 // taxpayer activity code
desc.Seller.BranchID = "0";                       // branch registered with the ETA, 0 = head office
desc.Seller.CountrySubdivisionName = "Giza";      // governorate
line.SellerAssignedID = "EG-100324932-SRV1";      // EGS code, or a GTIN as global id (GS1)
desc.Save("INV-2026-0042.json", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eta);
```

Signing, submission and the ETA UUID are not part of OpenEInvoice. The mapping:

- **Document:** `Invoice`, `CreditNote` and `DebitNote` as i, c and d; credit and debit notes reference the ETA UUIDs of the invoices (`AddInvoiceReferencedDocument`). The invoice number is the internal ID; the issue time (`InvoiceIssueTime`) is written as UTC.
- **Parties:** the issuer is a business with its nine digit tax registration number (tax registration `VA` or `FC`), branch, governorate, city, street and building number (`Party.BuildingNumber`, or the number at the start or end of the street). The receiver is a business (B) with a tax registration number, a person (P, national ID as legal organization id) or foreign (F, buyer outside Egypt).
- **Items:** every line needs its GS1 code (global id with scheme EAN) or its EGS code (seller assigned id starting with `EG-`); units must be in the ETA code table (UN/ECE recommendation 20, piece is written as `EA`). Line allowances and the document allowances (spread over the lines with the same rate) are written as line discounts; charges cannot be expressed. Amounts have five decimals; for another currency `TaxExchangeRate` converts the prices to EGP.
- **Taxes:** VAT (T1) by category: `S` with subtype V009 (14 %) or V010 (other rates), `E` as V003, `O` as V004, zero rated exports as V001 (foreign buyer) or V002. Withholding tax (T4) is a further line tax (`TradeLineItem.AdditionalTaxes`, `Withheld`, with the subtype W001 to W016 as `SchemeName` and a rate); it reduces the line total.

The output follows the structure and the calculation rules of the ETA SDK documentation (https://sdk.invoicing.eta.gov.eg); the ETA publishes no schema file, and the code tables (activity, GS1 and EGS codes) are checked by the ETA on submission. Not supported: table tax, stamping tax and the other fees (T2, T3, T5 to T20), value differences, items discounts after tax, the export document types, the XML variant and e-receipts.

## Writing a UBL-TR invoice (Turkey)

The Turkish electronic invoice of the Revenue Administration (Gelir İdaresi Başkanlığı, GIB) is UBL 2.1 with the Turkish customization UBL-TR 1.2. It is used for the e-Fatura between registered taxpayers and for the e-Arşiv invoice to everybody else; the issuer (or its integrator) adds the XAdES signature (mali mühür) and sends it through the GIB or an integrator. OpenEInvoice writes the unsigned invoice and reads it; `InvoiceDescriptor.Load()` recognises it by the customization id TR1.2. Version and profile are ignored for this format:

```csharp
desc.InvoiceNo = "ABC2026000000042";                    // three characters, the year and a nine digit sequence number
desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString(); // ETTN
desc.BusinessProcess = "TICARIFATURA";                  // scenario: TEMELFATURA (default), TICARIFATURA, EARSIVFATURA or KAMU
desc.Seller.TaxOffice = "Beşiktaş";                     // vergi dairesi
desc.Seller.AddressLine3 = "Beşiktaş";                  // district (ilçe), the city is the province (il)
desc.Save("ABC2026000000042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UblTr);
```

Signing and sending are not part of OpenEInvoice; the extension for the signature is written empty, the XSD of the GIB requires the signature in it. The mapping:

- **Document:** invoices and returns (credit notes, type `IADE`, which reference the returned invoice with number and date). The invoice type follows from the content: `TEVKIFAT` with withholdings, `ISTISNA` with exemptions, `IHRACKAYITLI` with the export registered exemptions 701 to 704, else `SATIS`. A return in the commercial scenario is written as basic invoice. Other currencies than TRY require the exchange rate (`TaxExchangeRate`).
- **Parties:** seller and buyer need their ten digit tax number (VKN) or, for persons, their eleven digit identity number (TCKN) as tax registration (`FC` or `VA`, with or without the prefix TR) or legal organization id. Persons are written with first and family name from the name. Building number (`Party.BuildingNumber`) and tax office (`Party.TaxOffice`) are written when given.
- **Taxes:** VAT (KDV, tax type 0015) per line. Lines without VAT need the GIB exemption reason code at the start of the exemption reason of the line or of the VAT breakdown, e.g. `"301 11/1-a Mal ihracatı"`. VAT withholding (KDV tevkifatı) is a further line tax (`TradeLineItem.AdditionalTaxes`, `Withheld`, with the GIB withholding code such as 613 as `SchemeName` and the withheld share of the VAT in percent, e.g. 90); it reduces the payable amount.
- **Allowances and charges** are written on the lines; document level allowances and charges are not supported.

The output is checked against the XSD and the schematron (`UBL-TR_Main_Schematron`) of the GIB UBL-TR 1.2.1 package. Not supported: the export and tax free scenarios to the customs administration (IHRACAT, YOLCUBERABERFATURA), the sector scenarios (HKS, ENERJI, ILAC_TIBBICIHAZ, YATIRIMTESVIK, IDIS, OZELFATURA), special base (OZELMATRAH), taxes other than VAT (ÖTV, ÖİV and others), the envelope (StandardBusinessDocument) and the despatch advice (e-İrsaliye).

## Writing a MyInvois invoice (Malaysia)

The Malaysian electronic invoice of the Inland Revenue Board (Lembaga Hasil Dalam Negeri Malaysia, LHDNM) is UBL 2.1, submitted to the MyInvois system as XML or JSON. Document version 1.1 is signed by the issuer. OpenEInvoice writes the unsigned XML of version 1.1 and reads versions 1.0 and 1.1; `InvoiceDescriptor.Load()` recognises it by the version of the invoice type code and the TIN of the parties. Version and profile are ignored for this format:

```csharp
desc.InvoiceIssueTime = "09:15:00";                      // UTC
desc.SellerActivityCode = "46510";                       // MSIC code
desc.Seller.Description = "Wholesale of computer hardware, software and peripherals";
desc.Seller.CountrySubdivisionName = "Kuala Lumpur";     // state name or MyInvois state code (14)
desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, "202001234567"); // BRN
desc.AddSellerTaxRegistration("C2584563222", TaxRegistrationSchemeID.FC);           // TIN
desc.AddSellerTaxRegistration("W10-1808-32000001", TaxRegistrationSchemeID.VA);     // SST registration
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "003"); // classification code
desc.Save("INV-2026-0042.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MyInvois);
```

Signing, submission and the validation by the LHDNM, which returns the MyInvois UUID, are not part of OpenEInvoice. The mapping:

- **Document:** invoices, credit notes and debit notes, also self-billed (types 01 to 03 and 11 to 13). Credit and debit notes need the corrected invoice with its number and its MyInvois UUID (`InvoiceReferencedDocument.UniversallyUniqueIdentifier`). Refund notes are read as credit notes. The payment reference is written as bill reference number. Other currencies than MYR require the exchange rate (`TaxExchangeRate`); all amounts are written in the invoice currency.
- **Parties:** seller and buyer need their TIN (tax registration `FC`), their registration or identification number (legal organization id, scheme `BRN`, `NRIC`, `PASSPORT` or `ARMY` in `RegistrationTypeCode`, default `BRN`), address with state and telephone number. SST registration numbers (`VA`, at most two) and the tourism tax registration (`Party.TourismTaxRegistration`) are written as `NA` when missing. The seller needs its MSIC activity code and description. For consolidated invoices to the public, the buyer has the general TIN `EI00000000010`, `NA` as registration number and telephone number, and no address.
- **Taxes:** per line, with the Malaysian tax categories of Peppol PINT MY: `TaxCategoryCodes.SA` (sales tax, 01), `SE` (service tax, 02), `HVG` (04), `LVG` (05), `O` (not applicable, 06) and `E` (exempt, with the exemption reason of the line or the tax breakdown). The general category `S` is written as sales tax at 5 or 10 % and as service tax at 6 or 8 %. A further tax of a line, such as the tourism tax (`TTX`, 03, a fixed amount per night), is given in `TradeLineItem.AdditionalTaxes` with a rate or `PerUnitAmount`.
- **Lines:** each line needs the MyInvois classification code (three digits, list `ZZZ`); a tariff code is written from a classification of list `HS`, the country of origin from `OriginTradeCountry`. Allowances and charges on the lines are written with their rate as factor. Document level allowances and charges are written without tax.

The output is checked against the UBL 2.1 schema and the structure, code lists and samples of the MyInvois SDK (https://sdk.myinvois.hasil.gov.my). Not supported: the JSON variant, refund notes, the export and customs fields (customs forms, free trade agreement, certified exporter), the shipping recipient and other charges.

## Writing a SUNAT invoice (Peru)

The Peruvian electronic invoice (comprobante de pago electrónico) of the tax administration SUNAT is UBL 2.1 with customization 2.0, signed by the issuer and sent to SUNAT or an OSE. OpenEInvoice writes and reads the factura (series F), the boleta de venta (series B), the credit note and the debit note; `InvoiceDescriptor.Load()` recognises them by UBL version 2.1 and customization 2.0. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("F001-1234", DateTime.Today, CurrencyCodes.PEN);
desc.SetSeller("Empresa Demo S.A.C.", null, "Lima", "Av. Javier Prado Este 123", CountryCodes.PE);
desc.Seller.CityCode = "150131";                             // ubigeo of the address
desc.AddSellerTaxRegistration("20100066603", TaxRegistrationSchemeID.FC);   // RUC
desc.SetBuyer("Cliente Ejemplo S.A.", null, "Lima", "Calle Las Begonias 456", CountryCodes.PE);
desc.AddBuyerTaxRegistration("20601234567", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Laptop", netUnitPrice: 2500m, unitCode: QuantityCodes.NIU, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
desc.AddTradePaymentTerms("30 días", DateTime.Today.AddDays(30));   // credit; without due date: cash
desc.Save("20100066603-01-F001-1234.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Sunat);
```

The document has an empty `ext:UBLExtensions` element and a `cac:Signature` reference for the signature (`#SignatureSP`); signing and sending to SUNAT or an OSE are not part of OpenEInvoice. The mapping:

- **Document:** the number is series and correlative (`F001-123`); series F is written as factura (01), series B as boleta de venta (03). The operation type (catalogue 51) is `BusinessProcess`, by default 0101 (internal sale) or 0200 (export of goods) when all lines are exports. A factura needs the RUC of the buyer except for exports. Credit and debit notes need the corrected document (`AddInvoiceReferencedDocument`), their type in `CreditNoteReasonCode` (catalogue 09 or 10) and the reason as first note.
- **Parties:** the RUC is the tax registration (FC or VA, eleven digits). A buyer without RUC is given by `SpecifiedLegalOrganization` with the identity document type of catalogue 06 in `RegistrationTypeCode` (eight digits without type are a DNI). The ubigeo is `Party.CityCode`, the establishment code `Party.BranchID` (default 0000), the district `AddressLine3`.
- **Taxes:** per line, IGV at 18 or 10 % (`S`), exonerated (`E`), unaffected (`O`) or export (`G`); every line has the unit price with IGV.
- **Payment:** the form of payment is written as cash (Contado), or as credit (Credito) with one instalment per payment term with due date; several instalments need their amounts.
- **Allowances and charges:** those of the lines affect the base of the IGV (codes 00 and 47), with their rate as factor; document level ones (02 and 49) only on invoices whose lines all bear IGV.

The output is checked against the UBL 2.1 schema and the validation rules of SUNAT (https://cpe.sunat.gob.pe). Not supported: free transfers, ISC, IVAP, the bag tax (ICBPER), detraction, perception, retention, advance payments; a despatch guide (guía de remisión) is only referenced.

## Writing a JoFotara invoice (Jordan)

The Jordanian national e-invoicing system JoFotara of the Income and Sales Tax Department (ISTD) takes UBL 2.1 invoices with the profile `reporting:1.0`, sent to its API, which returns the QR code. OpenEInvoice writes and reads the income, general sales tax and special tax invoices and their returns; `InvoiceDescriptor.Load()` recognises them by the profile and the three digit name of the type code. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("1001", DateTime.Today, CurrencyCodes.JOD);
desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString();
desc.InvoiceCounter = 17;                                     // ICV, the counter of your invoices
desc.SetSeller("شركة المثال للتجارة", null, "Amman", null, CountryCodes.JO);
desc.Seller.BranchID = "7654321";                             // income source sequence of the JoFotara portal
desc.AddSellerTaxRegistration("11223344", TaxRegistrationSchemeID.VA);   // registered for sales tax
desc.SetBuyer("Example Customer LLC", "11118", "Amman", null, CountryCodes.JO);
desc.AddBuyerTaxRegistration("99887766", TaxRegistrationSchemeID.VA);
desc.AddTradeLineItem("Office chair", netUnitPrice: 50m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m);
desc.Save("1001.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.JoFotara);
```

Sending to the JoFotara API (the XML as base64 with the client id and secret key) is not part of OpenEInvoice. The mapping:

- **Document:** invoice (388) or return (381, `InvoiceType.CreditNote`). The name of the type code is derived: cash (1) without payment terms, receivable (2) with payment terms; income (1) for a seller without sales tax registration (`VA`), general sales tax (2) for a registered seller, special tax (3) when a line has a special tax. Every document needs a new UUID and the invoice counter. A return needs the original invoice (`AddInvoiceReferencedDocument`) with its UUID (`UniversallyUniqueIdentifier`) and total (`TotalAmount`), and its reason as first note.
- **Parties:** the tax numbers are digits. The buyer is given by its tax number (TN), by `SpecifiedLegalOrganization` with `RegistrationTypeCode` NIN (national number, the default) or PN (personal number), or written as walk-in customer (TN 0). Receivable invoices and invoices above JOD 10,000 need the buyer name. The governorate (`JO-AM` and so on) is taken from `CountrySubdivisionName`.
- **Taxes:** per line, the general sales tax at 1, 2, 3, 4, 5, 7, 8, 10 or 16 % (`S`), exempt (`E`, written as JoFotara `Z`) or zero rated (`Z`, written as JoFotara `O`). A special tax is a `TradeLineItem.AdditionalTaxes` entry with its amount, rate or amount per unit; the sales tax is calculated on the line amount plus the special tax.
- **Amounts:** in JOD, written with three decimals and the currency `JO` as in the guide; quantities are written in pieces (`PCE`). Discounts are given on the lines and summed on the document; JoFotara has no charges and no document level allowances.

The output is checked against the UBL 2.1 schema and the structure of the ISTD technical guide for the JoFotara API (v1.4) as documented by the MIT-licensed jofotara-kit (https://github.com/balwahidi/jofotara-kit), whose 19 sample documents are rewritten with the same totals. The QR code returned by the system is not part of the invoice model.

## Writing a myDATA invoice (Greece)

Greek businesses report every invoice to myDATA, the platform of the Independent Authority for Public Revenue (AADE), which assigns it a registration number (MARK). OpenEInvoice writes and reads the `InvoicesDoc` XML of the myDATA REST API (v2.0.2) for sales and service invoices, credit invoices and retail documents; `InvoiceDescriptor.Load()` also reads the `RequestedDoc` that myDATA returns. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("A-17", DateTime.Today, CurrencyCodes.EUR);   // series A, number 17
desc.SetSeller("Demo A.E.", "10431", "Athens", "Ermou 1", CountryCodes.GR);
desc.AddSellerTaxRegistration("EL094014201", TaxRegistrationSchemeID.VA);              // AFM, with or without EL
desc.SetBuyer("Pelatis E.P.E.", "54624", "Thessaloniki", "Tsimiski 10", CountryCodes.GR);
desc.AddBuyerTaxRegistration("EL997000000", TaxRegistrationSchemeID.VA);
desc.AddTradeLineItem("Laptop", netUnitPrice: 450m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 24m);
desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
desc.Save("A-17.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MyData);
```

Sending the document to myDATA (`SendInvoices` with the user id and subscription key), the MARK, the QR code and the transmission through a certified provider are not part of OpenEInvoice. The mapping:

- **Document type:** set it with `BusinessProcess` (1.1 to 1.3, 2.1 to 2.3, 5.1, 5.2, 11.1 to 11.4) or let it be derived: a buyer without a tax number gets a retail receipt (11.1, 11.2 for services, 11.4 for a credit); otherwise a sales invoice (1.x), or a service invoice (2.x) when every line is classified `category1_3`, with x = 1 for Greece, 2 for another EU member state and 3 for a third country. A credit note is a correlated credit invoice (5.1) when `AddInvoiceReferencedDocument` gives the MARK of the original invoice, else 5.2.
- **Number:** the part of the invoice number before the last hyphen is the series, the rest the number (`A-17`); without a hyphen the series is `0`.
- **Parties:** the issuer is Greek and written with its AFM and branch (`Seller.BranchID`, else 0) only, as myDATA does not accept the name and address of Greek parties. A foreign counterpart needs its name, postcode and city.
- **VAT:** 24, 13, 6, 17, 9, 4 and 3 % become VAT categories 1 to 6 and 9. At 0 % the exemption category is taken from `TaxExemptionReason` when it is a number from 1 to 31, else from the category: `K` intra-community (14), `G` export (8), `AE` reverse charge (16), `O` outside the scope (1), `E` and `Z` other exemptions (27).
- **Income classification:** every line and the summary carry an income classification. Give it as a designated product classification with list `ZZZ`, either the category (`category1_3`) or the E3 code and the category (`E3_561_001 category1_1`). By default lines are goods (`category1_1`, services on 2.x and 11.2) with the E3 code of the document: wholesale (E3_561_001), retail (E3_561_003), intra-community (E3_561_005) or third country (E3_561_006).
- **Amounts:** two decimals, credit invoices with positive amounts. Line discounts and charges are included in the net value; myDATA has no document level allowances or charges. A currency other than EUR needs the exchange rate to the euro (`TaxExchangeRate`).
- **Payment:** the payment means become myDATA payment methods: cash (3), cheque (4), credit transfer to a Greek (1) or foreign (2) account, card / POS (7), online (6), on credit (5); the IBAN is the payment information.

Withholding taxes, fees, stamp duty and other taxes, delivery notes, self-billing and expense classifications are not written; on reading, `totalGrossValue` (after withholding) is the amount due. The output is checked against the AADE schema InvoicesDoc v2.0.2 as copied in the MIT-licensed firebed/aade-mydata (https://github.com/firebed/aade-mydata), whose sample invoice is read and rewritten with a valid schema.

## Writing a NAV Online Számla data report (Hungary)

Hungarian businesses report every invoice to the Online Számla system of the National Tax and Customs Administration (NAV). OpenEInvoice writes and reads the invoice data (`InvoiceData`, version 3.0) that is sent, base64 encoded, with `manageInvoice`; `InvoiceDescriptor.Load()` also reads the samples and the data returned by `queryInvoiceData`. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("2026/000123", DateTime.Today, CurrencyCodes.HUF);
desc.SetSeller("Értékesítő Kft", "1234", "Budapest", "Hármas utca 1", CountryCodes.HU);
desc.AddSellerTaxRegistration("99999999-2-41", TaxRegistrationSchemeID.FC);            // adószám
desc.SetBuyer("Beszerző Kft", "7600", "Pécs", "Északi sugárút 123", CountryCodes.HU);
desc.AddBuyerTaxRegistration("99887764-2-02", TaxRegistrationSchemeID.FC);
desc.ActualDeliveryDate = DateTime.Today;                                               // teljesítés dátuma
desc.AddTradeLineItem("Szalámi", netUnitPrice: 3000m, unitCode: QuantityCodes.KGM, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 27m);
desc.Save("2026-000123.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.NavOnlineInvoice);
```

The technical user, the request signature, the token exchange and the transmission (`manageInvoice`) are not part of OpenEInvoice. The mapping:

- **Documents:** an invoice is written as original invoice. A credit note, debit note or correction is a modification document: it refers to the original invoice (`AddInvoiceReferencedDocument`), carries the modification index (`InvoiceCounter`, 1 for the first modification) and adds lines that continue the line numbers of the invoice chain: give each line its number as line id (6, 7, ... after an invoice with five lines). Credit notes are written with negative amounts and read back with positive ones.
- **Parties:** the supplier needs its full tax number (`FC`, 12345678-2-41) and an address; its EU VAT number is derived from it. The customer is `DOMESTIC` with a Hungarian tax number, `OTHER` when foreign (with its EU VAT number or third country tax id) or an organisation without tax number (`SpecifiedLegalOrganization`), else `PRIVATE_PERSON`, whose name and address are not reported. Addresses are written as simple addresses with the street lines as address detail.
- **VAT:** 27, 18 and 5 % are VAT rates. Exemptions take a case: `E` is TAM, `K` KBAET (intra-Community supply, needs the customer's EU VAT number), `G` EAM (export), `O` ATK (outside the scope); `AE` is domestic reverse charge for a Hungarian customer, EUFAD37 for an EU customer and HO for a third country customer. Another case (AAM, KBAUK, NAM, EUFADE, EUE) and a reason can be given as `TaxExemptionReason`, e.g. `"AAM: Alanyi adómentes"`.
- **Amounts:** every amount is also written in forints, with the exchange rate (`TaxExchangeRate`, forints per unit, required for another currency); VAT in forints is rounded to whole forints. Line discounts are written as discount data; NAV has no line charges and no document level allowances or charges, add them as lines.
- **Other data:** delivery date and period, payment method and date, bank account, order, contract and delivery note numbers, customs tariff numbers (`HS` classification, written as VTSZ) and the seller's article number.

Simplified invoices are read as normal invoices and written as normal invoices; aggregate invoices, advance payments, product fees, margin schemes and modifications without lines are not written. The output is checked against the NAV schemas (invoiceData 3.0) from the MIT-licensed NAV repository https://github.com/nav-gov-hu/Online-Invoice, whose 30 sample invoices are read and rewritten; the rewritten documents are schema valid and have the totals of the samples, except where a sample's own totals do not add up or it uses product fees, a simplified invoice or a modification without lines.

## Writing a DTE (Chile)

Chilean businesses issue their invoices as electronic tax documents (Documento Tributario Electrónico, DTE) of the Servicio de Impuestos Internos (SII). OpenEInvoice writes and reads the DTE (schema DTE_v10) for the factura electrónica (33), the factura no afecta o exenta (34), the nota de débito (56) and the nota de crédito (61), and the boleta electrónica (39) and boleta exenta (41) of sales to consumers; `InvoiceDescriptor.Load()` also reads the first document of an `EnvioDTE`. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("1234", DateTime.Today, CurrencyCodes.CLP);      // the folio, from the folios authorised by the SII
desc.SetSeller("Empresa Demo SpA", null, "Santiago", "Av. Providencia 1234", CountryCodes.CL);
desc.Seller.AddressLine3 = "Providencia";                                                   // comuna
desc.Seller.Description = "Venta de artículos de oficina";                                  // giro
desc.SellerActivityCode = "479100";                                                         // Acteco, up to four separated by commas
desc.AddSellerTaxRegistration("76086428-5", TaxRegistrationSchemeID.FC);                    // RUT
desc.SetBuyer("Cliente Ejemplo Ltda.", null, "Santiago", "Moneda 970", CountryCodes.CL);
desc.Buyer.Description = "Comercio";
desc.AddBuyerTaxRegistration("81675600-6", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Silla", netUnitPrice: 89990m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
desc.Save("DTE-33-1234.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SiiDte);
```

The electronic stamp (TED, signed with the folio authorisation CAF), the XML signature, the envelope (`EnvioDTE`) and the transmission to the SII are not part of OpenEInvoice: add them before sending. The document is written in ISO-8859-1, as the SII requires. The mapping:

- **Documents:** the type is `BusinessProcess` (33, 34, 56 or 61), else 61 for a credit note, 56 for a debit note, 34 for an invoice with only exempt lines and 33 otherwise. The folio (`InvoiceNo`) is a number. A credit or debit note refers to the modified document (`AddInvoiceReferencedDocument` with folio and date); the reference code (`CreditNoteReasonCode`) is 1 to cancel the document, 2 to correct texts and 3 (default) to correct amounts, the first note is the reason. The order number is written as a reference of type 801.
- **Parties:** issuer and receiver need their RUT with a valid check digit (`FC` or `VA`, dots are removed), name, line of business (giro, `Description`), address and comuna (`AddressLine3`, else the city); the issuer also its economic activity code (`SellerActivityCode`) and, if any, its SII branch code (`BranchID`).
- **VAT:** lines are taxed at 19 % (`S`) or exempt (`E`, `Z`, `O`, `G` at 0 %, written with `IndExe`). Additional and retained taxes are not written.
- **Amounts:** whole pesos (CLP); export documents in other currencies are not written. Line discounts and charges are written as `DescuentoMonto` / `RecargoMonto`, document allowances and charges as global discounts and surcharges (`DscRcgGlobal`) on the taxable or, with an exempt tax category, the exempt amount. Credit notes have positive amounts.
- **Payment:** a due date after the invoice date makes the payment form credit (2), cash payment or a due date on the invoice date cash (1); the payment means become the medio de pago (cash EF, cheque CH, card TC, transfer PE, else OT).

On reading, `MntTotal` is the grand total and `VlrPagar`, if present, the amount due. The output is checked against the SII schema DTE_v10 (https://www.sii.cl/factura_electronica/factura_mercado/schema_dte.zip) except for the stamp and the signature, and real DTEs from the tests of the MIT-licensed cordada/lib-cl-sii-python (https://github.com/cordada/lib-cl-sii-python) are read and rewritten with the same totals.

### Boletas electrónicas (39, 41)

Sales to consumers are documented with a boleta electrónica (schema EnvioBOLETA_v11) instead of a factura. An invoice whose buyer has no RUT is written as boleta: 39 with taxable lines, 41 (boleta exenta) when all lines are exempt; `BusinessProcess` 39 or 41 makes a boleta also for a consumer with RUT. The differences to the factura:

- **Consumer:** optional. Without RUT the generic RUT `66666666-6` is written, with the consumer's name, contact and address only if it is named; giro and address are not required.
- **Issuer:** RUT and name (`RznSocEmisor`), optionally line of business, branch code and address; the economic activity code is not part of a boleta.
- **Amounts:** OpenEInvoice writes the lines with net amounts (`IndMntNeto` 2), so the totals are calculated as for the factura (19 % of the net amount); a boleta with gross line amounts (the usual form at the till) is read with its prices and discounts converted to net. The kind of service (`IndServicio`) is 3, sales and services. References and the payment form are not written.

Credit and debit notes for boletas are notas de crédito and débito (61, 56) as for facturas. The output is checked against the SII schema EnvioBOLETA_v11 (as mirrored by LibreDTE, used locally only) except for the stamp and the signature, and the totals agree with the boleta examples of LibreDTE, for net and for gross amounts.

## Writing a comprobante electrónico (Ecuador)

Ecuadorian businesses issue their invoices as electronic vouchers (comprobantes electrónicos) authorised by the Servicio de Rentas Internas (SRI). OpenEInvoice writes and reads the factura (01, version 1.1.0), the nota de crédito (04, version 1.1.0) and the nota de débito (05, version 1.0.0); `InvoiceDescriptor.Load()` also reads the voucher inside an `autorizacion` returned by the SRI. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("001-001-123", DateTime.Today, CurrencyCodes.USD);   // establecimiento, punto de emisión, secuencial
desc.SetSeller("Comercial Andina S.A.", null, "Quito", "Av. Amazonas N34-120", CountryCodes.EC);
desc.AddSellerTaxRegistration("1790012345001", TaxRegistrationSchemeID.FC);                    // RUC
desc.SetBuyer("Distribuidora del Pacífico Cía. Ltda.", null, "Guayaquil", "Av. 9 de Octubre 100", CountryCodes.EC);
desc.AddBuyerTaxRegistration("0990012345001", TaxRegistrationSchemeID.FC);
desc.TestEnvironment = true;                                                                    // ambiente 1 (pruebas)
desc.AddTradeLineItem("Laptop", netUnitPrice: 850m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);
desc.Save("001-001-000000123.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SriEcuador);
```

The XAdES-BES signature, the reception and authorisation web services of the SRI and the printed RIDE are not part of OpenEInvoice: sign the document before sending it. The mapping:

- **Documents:** an invoice is a factura, a credit note a nota de crédito and a debit note a nota de débito; both notes refer to the modified factura (`AddInvoiceReferencedDocument` with its number and date). The first note is the reason (`motivo`) of a credit note; the lines of a debit note become its reasons (`motivos`).
- **Number and access key:** the invoice number is establecimiento, punto de emisión and secuencial (001-001-123, the secuencial is padded to nine digits). The 49 digit access key (clave de acceso) is computed from the date, type, RUC, environment (`TestEnvironment`: 1 pruebas, else 2 producción), number and an eight digit numeric code with its modulo 11 check digit. Give your own numeric code, or the whole key, as `UniversallyUniqueIdentifier`; by default the code is the last eight digits of the secuencial. On reading, the key is put into `UniversallyUniqueIdentifier`.
- **Parties:** the issuer needs its RUC (13 digits ending in 001), name and address. The buyer is identified by RUC (04), cédula (05, 10 digits), passport (06, `Buyer.ID`) or, abroad, its identification (08); without any it is a final consumer (07, CONSUMIDOR FINAL, 9999999999999), which is allowed on facturas only.
- **VAT:** IVA at 15 % (code 4), 12 % (2), 14 % (3), 13 % (10) or 5 % (5) is category `S`; 0 % (`Z`, code 0), not subject (`O`, 6) and exempt (`E`, 7). ICE and other taxes are not written.
- **Amounts:** in US dollars with two decimals, quantities and prices with up to six. Line discounts are written as `descuento`; comprobantes have no line charges and no document allowances or charges. Credit notes have positive amounts.
- **Payment and additional data:** the payment means become the forma de pago (01 cash, 16 debit card, 19 credit card, 20 other through the financial system) with the term in days up to the due date. The buyer's e-mail and phone and the notes are written as additional fields (`campoAdicional`), the line description as additional line detail.

Withholdings, reimbursements, export data and `obligadoContabilidad` are not written. The output is checked against the SRI schemas factura_V1.1.0, NotaCredito_V1.1.0 and NotaDebito_V1.0.0, as copied in the MIT-licensed https://github.com/cuymo/facturacion-electronica-ec (the SRI site was not reachable from here), and the sample vouchers of the MIT-licensed https://github.com/nelsonmarro/go_ec_sri_invoice_signer and the Apache-licensed https://github.com/xprl-gjf/sri-efactura-core are read and rewritten with the same totals.

## Writing a comprobante electrónico (Costa Rica)

Costa Rican businesses issue their invoices as electronic vouchers (comprobantes electrónicos) validated by the Ministerio de Hacienda. OpenEInvoice writes and reads version 4.4 of the factura electrónica (01), nota de débito (02), nota de crédito (03) and tiquete electrónico (04). Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("001-00001-123", DateTime.Now, CurrencyCodes.CRC);  // branch, terminal, number
desc.SetSeller("Empresa Demo S.A.", "10101", "San José", "100 m norte del parque central", CountryCodes.CR);   // province, canton, district
desc.AddSellerTaxRegistration("3101234567", TaxRegistrationSchemeID.FC);                    // cédula jurídica
desc.SellerContact = new Contact { EmailAddress = "facturas@demo.cr" };
desc.SellerActivityCode = "620100";
desc.SetBuyer("Cliente Ejemplo S.R.L.", "40101", "Heredia", "Avenida 2, calle 5", CountryCodes.CR);
desc.AddBuyerTaxRegistration("3109876543", TaxRegistrationSchemeID.FC);
var line = desc.AddTradeLineItem("Consultoría en TI", netUnitPrice: 50000m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "8314100000100", "CABYS");
desc.Save("factura.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.HaciendaCR);
```

The XAdES signature, the reception API of Hacienda and the printed representation are not part of OpenEInvoice. The mapping:

- **Documents:** an invoice is a factura, or a tiquete (`BusinessProcess` 04, chosen automatically when the receiver has no identification); credit and debit notes refer to the modified voucher (`AddInvoiceReferencedDocument` with its 50 digit key or consecutive number and its date). The reference code is `CreditNoteReasonCode` (01 cancels, 06 return of goods, ...; 04 by default) and the first note is the reason.
- **Number and key:** the invoice number is branch, terminal and number (001-00001-123) or the 20 digit consecutive number. The 50 digit key (clave) is computed from the date, the issuer's identification, the consecutive number, the situation (1, normal) and an eight digit security code; give the code or the whole key as `UniversallyUniqueIdentifier` (by default the code is the last eight digits of the number). The voucher date is written in Costa Rican time (UTC−6).
- **Parties:** the identification type follows from the tax registration: cédula física (9 digits), cédula jurídica (10 digits starting with 3), DIMEX (11 or 12), NITE (other 10 digits); a foreign receiver is written as extranjero no domiciliado with its address. The location is the five digit postcode (province, canton, district: 10101) and the street. The issuer also needs its e-mail (`SellerContact`) and economic activity code (`SellerActivityCode`). The system provider (`ProveedorSistemas`) is `IssuingSoftware.ProviderID`, else the issuer itself.
- **Lines:** each line needs its 13 digit CABYS code as product classification. VAT is 13, 8, 4, 2, 1 or 0.5 % (`S`), 0 % (`Z`) or exempt (`E`). Hours, minutes and services (`E48`, `ACT`) are services in the summary, other units goods; units without equivalent are written as Otros with the UN/ECE code. Line discounts are commercial discounts; there are no line charges.
- **Amounts:** up to five decimals. A currency other than colones needs the exchange rate (`TaxExchangeRate`, colones per unit). Untaxed document charges are other charges (`OtrosCargos`); document allowances are not supported. Credit notes have positive amounts.
- **Payment:** a due date after the voucher date makes it a sale on credit with the term in days; the payment means become the medio de pago (cash 01, card 02, cheque 03, transfer 04, else 99).

Exonerations, specific taxes, export invoices and purchase invoices are not written. The output is checked against the official schemas of Hacienda (https://www.hacienda.go.cr/docs/FacturaElectronica_V4.4.xsd and the nota de crédito, nota de débito and tiquete schemas), and the sample vouchers of the MIT-licensed https://github.com/DojoCodingLabs/hacienda-cr, whose code lists were used, are read and rewritten with the same totals.

## Writing a CFE (Uruguay)

Uruguayan businesses issue their invoices as electronic tax receipts (comprobantes fiscales electrónicos, CFE) of the Dirección General Impositiva (DGI). OpenEInvoice writes and reads the e-Factura (111) and the e-Ticket (101) with their credit notes (112, 102) and debit notes (113, 103); `InvoiceDescriptor.Load()` also reads the first e-Factura or e-Ticket of an `EnvioCFE`. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("A-123", DateTime.Now, CurrencyCodes.UYU);       // series and number
desc.SetSeller("Comercial del Sur S.A.", null, "Montevideo", "Av. 18 de Julio 1234", CountryCodes.UY);
desc.Seller.BranchID = "1";                                                                  // DGI branch code
desc.Seller.CountrySubdivisionName = "Montevideo";                                           // departamento
desc.AddSellerTaxRegistration("219999830019", TaxRegistrationSchemeID.FC);                   // RUT
desc.SetBuyer("Cliente Ejemplo S.R.L.", "11300", "Montevideo", "Bulevar Artigas 500", CountryCodes.UY);
desc.AddBuyerTaxRegistration("214844360018", TaxRegistrationSchemeID.FC);
desc.NumberingAuthorization = new NumberingAuthorization { ID = "90122223768", From = 1, To = 1000, EndDate = new DateTime(2027, 12, 31) };   // CAE
desc.AddTradeLineItem("Silla", netUnitPrice: 2500m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
desc.Save("A-123.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CfeUruguay);
```

The signature, the envelope (`EnvioCFE`), the transmission to the DGI and the printed representation with its security code are not part of OpenEInvoice. The mapping:

- **Documents:** the type is `BusinessProcess` (101, 102, 103, 111, 112, 113), else an e-Factura for a receiver with a Uruguayan RUT and an e-Ticket otherwise; credit and debit notes refer to the modified CFE (`AddInvoiceReferencedDocument` with its series and number, A-123), the first note is the reason. Exports, remittances, receipts and the other CFE types are not written.
- **Number and authorization:** the invoice number is the series (one or two letters) and the number (up to seven digits). Every CFE carries the authorization of its number range by the DGI (CAE): `NumberingAuthorization` with the 11 digit CAE number (`ID`), the range (`From`, `To`) and its expiry (`EndDate`).
- **Parties:** the issuer needs its RUT (12 digits), name, DGI branch code (`BranchID`), address, city and departamento (`CountrySubdivisionName`, else the city). The receiver of an e-Factura is identified by RUT; on an e-Ticket a Uruguayan cédula (7 or 8 digits) or a foreign document is written, or no receiver at all. The order number is the purchase identifier (`CompraID`).
- **VAT:** lines and document allowances and charges are at the basic rate (22 %, indicator 3), the minimum rate (10 %, 2) or exempt (`E`, `Z`: 1); category `O` is not billable (6): it is not part of the total but of the amount to pay (`MontoNF`).
- **Amounts:** two decimals; a currency other than pesos needs the exchange rate (`TaxExchangeRate`, pesos per unit). Line discounts and charges and document allowances and charges are supported. Credit notes have positive amounts.
- **Payment:** a due date after the invoice date makes it a sale on credit; the payment means is written as payment description (Efectivo, Cheque, Tarjeta, Transferencia bancaria).

Withholdings and perceptions, VAT in suspense and the fiscal complement (third-party sales) are not written. The output is checked against the DGI schemas of version 1.44.2 (CFEDGI.xsd with CFEType.xsd and DGITypes.xsd), as copied unmodified in the MIT-licensed https://github.com/nicoribeiro/java_efactura_uy, whose sample CFEs are read and rewritten with a valid schema and the same totals, except where a test CFE's own totals do not match its lines.

## Writing a FEL DTE (Guatemala)

Guatemalan businesses issue their invoices as electronic tax documents (documento tributario electrónico, DTE) of the Superintendencia de Administración Tributaria (SAT) under the FEL regime: the issuer sends the signed DTE to a certifier, who adds the authorization number (a UUID), series and number. OpenEInvoice writes the DTE before signature and certification, as a factura (FACT), small-taxpayer invoice (FPEQ), nota de crédito (NCRE) or nota de débito (NDEB). It reads these and other DTEs, also certified ones. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("F-1", DateTime.Now, CurrencyCodes.GTQ);          // internal number, not written
desc.SetSeller("Comercial Maya S.A.", "01010", "Guatemala", "6a Avenida 10-20 Zona 1", CountryCodes.GT);   // city = municipio
desc.Seller.BranchID = "1";                                                                   // establishment code
desc.Seller.CountrySubdivisionName = "Guatemala";                                             // departamento
desc.AddSellerTaxRegistration("1234567-K", TaxRegistrationSchemeID.FC);                       // NIT
desc.SetBuyer("Cliente S.A.", null, "Mixco", "Calzada Roosevelt 1", CountryCodes.GT);
desc.AddBuyerTaxRegistration("76543210", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Silla", netUnitPrice: 250m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
desc.Save("dte.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FelGuatemala);
```

The signature, the certification and the printed representation are not part of OpenEInvoice. The mapping:

- **Number:** a DTE carries no number of its own; the certifier assigns it. When a certified DTE is read, the invoice number is its series and number (`DBB51AE2-979518519`) and `UniversallyUniqueIdentifier` its authorization number.
- **Parties:** the issuer needs its NIT (digits with check digit), name, establishment code (`BranchID`, 1 to 9999), address and municipio (`City`); the departamento is `CountrySubdivisionName`, else the city. The receiver is identified by NIT, by CUI (13-digit personal identification, `Buyer.ID` without scheme), by a foreign identification (a receiver outside Guatemala, TipoEspecial EXT) or as final consumer (CF) when no identification is given.
- **VAT:** prices in a DTE include the VAT of 12 %: OpenEInvoice multiplies the net amounts of the lines by 1.12 and writes the taxable amount and the VAT of every line. Exempt lines (`E`, `Z`) have taxable unit 2. When all lines are outside the scope (`O`), the issuer is a small taxpayer (pequeño contribuyente): the invoice becomes an FPEQ without VAT.
- **Phrases:** `BusinessProcess` gives the phrases as pairs of type and scenario (`"1-1 4-1"`). By default an invoice carries ISR on quarterly payments (1-1), or the small taxpayer regime (3-1), plus the exemption (4-1) when a line is exempt.
- **Notes:** credit and debit notes refer to the modified DTE: `AddInvoiceReferencedDocument` with its series and number (`SERIE-123`) and date, its authorization number as `UniversallyUniqueIdentifier`, and the first note as the reason.
- **Lines:** quantity, unit (UNI, KG, LT, M, HR, else the UN/ECE code), description, goods or service (by unit), unit price and line discounts. Line charges and document allowances and charges are not supported.

Exchange-bill invoices (FCAM), special invoices, exports and the other complements are not written. The output is checked against the SAT schemas GT_Documento-0.2.1.xsd and GT_Complemento_Referencia_Nota-0.1.0.xsd, as published in https://github.com/notificacioneselectfel/Catalogo-FEL. Certifier sample DTEs from https://github.com/totaldoc/totaldoc-samples are read and rewritten to a schema-valid document with the same totals.

## Writing an e-CF (Dominican Republic)

Dominican businesses issue their invoices as electronic tax vouchers (comprobantes fiscales electrónicos, e-CF) of the Dirección General de Impuestos Internos (DGII). OpenEInvoice writes and reads the factura de crédito fiscal (31), the factura de consumo (32), the nota de débito (33) and the nota de crédito (34), version 1.0. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("E310000000001", DateTime.Now, CurrencyCodes.DOP);   // e-NCF, or its sequence number
desc.SetSeller("Comercial Quisqueya SRL", null, "010101", "Av. Winston Churchill 100", CountryCodes.DO);   // city = municipio code
desc.Seller.CountrySubdivisionName = "010000";                                                   // provincia code
desc.AddSellerTaxRegistration("130862346", TaxRegistrationSchemeID.FC);                          // RNC
desc.SetBuyer("Cliente SA", null, null, "Calle El Conde 5", CountryCodes.DO);
desc.AddBuyerTaxRegistration("101672919", TaxRegistrationSchemeID.FC);
desc.NumberingAuthorization = new NumberingAuthorization { EndDate = new DateTime(2027, 12, 31) };  // expiry of the e-NCF sequence
desc.AddTradeLineItem("Silla", netUnitPrice: 2500m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
desc.Save("E310000000001.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EcfDominicanRepublic);
```

The signature, the transmission to the DGII (and the summary RFCE of consumer invoices below 250,000 pesos), the security code and the printed representation are not part of OpenEInvoice. `FechaHoraFirma` is written with the invoice date and time; the signer sets it before signing. The mapping:

- **Number and type:** the invoice number is the e-NCF (E, the type and 10 digits) or its sequence number, to which E and the type are added. The type is that of the e-NCF, else 34 for credit notes, 33 for debit notes, 31 for invoices to a buyer with RNC and 32 otherwise. Types 31 and 33 need the expiry of the authorized sequence (`NumberingAuthorization.EndDate`).
- **Parties:** the issuer needs its RNC (9 digits) or cédula (11 digits), name and address; `BranchID` is the branch. Municipio and provincia are written when `City` and `CountrySubdivisionName` hold the six-digit codes of the DGII. A crédito fiscal needs the buyer's RNC and name; a foreign buyer of a consumer invoice is written with its identification. The order number and date are those of the buyer's purchase order.
- **ITBIS:** prices are written without ITBIS. Lines and document allowances and charges are at 18 % (indicator 1) or 16 % (2), zero-rated (`Z`, 3) or exempt (`E`, 4); `O` is not billable (0). The totals hold the taxable amount per rate, the exempt amount and the ITBIS.
- **Currency:** the amounts are in pesos; a voucher in a currency the DGII lists (USD, EUR, ...) needs the exchange rate (`TaxExchangeRate`), and its amounts are also written in that currency (`OtraMoneda`).
- **Payment:** a due date after the invoice date makes it a sale on credit with its payment deadline; the payment means is written as payment form (cash, transfer or cheque, card, other).
- **Notes:** credit and debit notes refer to the modified voucher (`AddInvoiceReferencedDocument` with its NCF or e-NCF and date); `CreditNoteReasonCode` is the modification code (1 cancels, 2 corrects text, 3 corrects amounts, the default, 4 replaces a contingency voucher, 5 refers to a consumer invoice), the first note is the reason. A credit note more than 30 days after the invoice is marked as such.

The other e-CF types (purchases, minor expenses, special regimes, government, exports, payments abroad), withholdings and additional taxes are not written. The output is checked against the DGII schemas e-CF 31 to 34 version 1.0 (as mirrored in the MIT-licensed https://github.com/deuriib/dgii-ecf; the type 31 schema as published declares a type name with a leading space, corrected for the check only), and sample vouchers of https://github.com/RouxelDev/dgii-ecf-rd are read and rewritten to valid vouchers with the same totals.

## Writing a SIFEN DE (Paraguay)

Paraguayan businesses issue their invoices as electronic documents (documentos electrónicos, DE) of the Sistema Integrado de Facturación Electrónica Nacional (SIFEN, e-Kuatia) of the Dirección Nacional de Ingresos Tributarios (DNIT, formerly SET). OpenEInvoice writes and reads the factura electrónica, the nota de crédito and the nota de débito, version 150. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("001-001-0000001", DateTime.Now, CurrencyCodes.PYG);   // establishment, point of issue, number
desc.SetSeller("Empresa Demo S.A.", null, "ASUNCION (DISTRITO)", "Av. España 1234", CountryCodes.PY);
desc.Seller.CountrySubdivisionName = "1";                                                        // department (code or name)
desc.Seller.AddressLine3 = "1";                                                                  // city code of the SET
desc.Seller.Description = "Venta al por menor";                                                  // economic activity
desc.SellerActivityCode = "47111";
desc.AddSellerTaxRegistration("80069563-1", TaxRegistrationSchemeID.FC);                         // RUC with check digit
desc.SellerContact = new Contact { PhoneNo = "021123456", EmailAddress = "facturas@empresa.com.py" };
desc.SetBuyer("Cliente Demo S.A.", null, null, "Calle 14 de Mayo 567", CountryCodes.PY);
desc.AddBuyerTaxRegistration("80026165-8", TaxRegistrationSchemeID.FC);
desc.NumberingAuthorization = new NumberingAuthorization { ID = "12345678", StartDate = new DateTime(2026, 1, 1) };   // timbrado
desc.AddTradeLineItem("Producto", netUnitPrice: 454545.45m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
desc.Save("de.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SifenParaguay);
```

The signature, the QR code (`gCamFuFD`), the transmission to the SIFEN and the printed representation (KuDE) are not part of OpenEInvoice. The mapping:

- **Number and CDC:** the invoice number is establishment, point of issue and number (001-001-0000001). The DE carries its control code (CDC, 44 digits, with modulus 11 check digit) as `Id`. Its security code is that of the CDC in `UniversallyUniqueIdentifier`, so a DE that was already issued keeps its CDC; otherwise it is drawn at random. A DE that is read sets `UniversallyUniqueIdentifier` to its CDC.
- **Timbrado:** `NumberingAuthorization` with the 8-digit timbrado number (`ID`) and the start of its validity (`StartDate`).
- **Issuer:** RUC with check digit (calculated when only the number is given), name, address (a number at the end of the street is the house number), department (`CountrySubdivisionName`, code 1 to 20 or name), city (`City`) with the city code of the SET (`AddressLine3`), phone and e-mail (`SellerContact`) and economic activity (`SellerActivityCode`, several separated by commas, with `Seller.Description`). A RUC from 80000000 is a legal person. `BranchID` is the branch name.
- **Receiver:** a Paraguayan taxpayer by RUC, a person by cédula (`Buyer.ID` without scheme), a foreign receiver by its identification and country, or no receiver (innominado). Department and city codes of the receiver are written when given in the same way.
- **IVA:** prices in a DE include the IVA: OpenEInvoice multiplies the net prices by 1.10 or 1.05 and writes the taxable amount and IVA of every line. Lines are at 10 % or 5 % (category S), exonerated (`Z`) or exempt (`E`). Amounts in guaraníes have no decimals.
- **Discounts and rounding:** line discounts are written per unit. Document allowances and charges and line charges are not supported. A negative `RoundingAmount` is the rounding of the total (`dRedon`).
- **Currency:** a DE in another currency than guaraníes needs the exchange rate (`TaxExchangeRate`); the total is also written in guaraníes.
- **Payment:** a due date after the invoice date makes it a sale on credit with its term in days; otherwise a cash sale with its payment type (cash, also without payment means, card, transfer or other electronic payment).
- **Notes:** credit and debit notes refer to the CDC of the modified DE (`AddInvoiceReferencedDocument`); `CreditNoteReasonCode` 1 to 8 is the reason (1 return and price adjustment, the default of credit notes, 2 return, 3 discount, 4 bonus, 5 bad debt, 6 cost recovery, 7 expense recovery, 8 price adjustment, the default of debit notes).

Self-invoices, remission notes, partially taxed lines, ISC and the sector-specific groups are not written. The output is checked against the SET schemas of version 150 (siRecepDE_v150.xsd with DE_v150.xsd), as mirrored in the MIT-licensed https://github.com/kmee/sifen, and signed DEs from https://github.com/Juan804041/sifen are read and rewritten to valid DEs with the same totals.

## Writing a factura electrónica (Panama)

Panamanian businesses issue their invoices as electronic invoices (factura electrónica, FE) of the Dirección General de Ingresos (DGI), authorized by a qualified authorization provider (PAC) or the free invoicing facility of the DGI. OpenEInvoice writes and reads the factura de operación interna and the credit and debit notes that refer to an electronic invoice, format version 1.00. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("001-1", DateTime.Now, CurrencyCodes.USD);            // point of invoicing, number
desc.SetSeller("Empresa Demo S.A.", null, "Panama", "Calle 50, Edificio Demo", CountryCodes.PA);  // district in City
desc.Seller.CountrySubdivisionName = "Panama";                                                   // province
desc.Seller.AddressLine3 = "8-8-8";                                                              // location code of the DGI
desc.Seller.Street2 = "Pueblo Nuevo";                                                            // corregimiento
desc.Seller.Coordinates = "+8.9824,-79.5199";                                                    // latitude, longitude of the branch
desc.AddSellerTaxRegistration("155596713-2-2015 DV 59", TaxRegistrationSchemeID.FC);             // RUC with check digit
desc.SellerContact = new Contact { PhoneNo = "263-4567", EmailAddress = "facturas@empresa.com.pa" };
desc.SetBuyer("Cliente Demo S.A.", null, "Panama", "Via España 100", CountryCodes.PA);
desc.Buyer.CountrySubdivisionName = "Panama";
desc.Buyer.AddressLine3 = "8-8-1";
desc.AddBuyerTaxRegistration("8-123-456 DV 12", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Producto", netUnitPrice: 45.50m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
desc.Save("fe.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FePanama);
```

The signature, the QR code (`gNoFirm`), the authorization by a PAC and the printed representation (CAFE) are not part of OpenEInvoice. The mapping:

- **Number and CUFE:** the invoice number is the point of invoicing and the number of up to 10 digits (001-0000000001; point 001 when only the number is given). The FE carries its unique code (CUFE, 66 characters, with the Luhn check digit of the DGI) as `dId`. Its security code is that of the CUFE in `UniversallyUniqueIdentifier`, so an FE that was already issued keeps its CUFE; otherwise it is drawn at random. A read FE sets `UniversallyUniqueIdentifier` to its CUFE. `TestEnvironment` writes the FE for the test environment of the DGI.
- **Issuer:** RUC with its two-digit check digit after "DV" (a cédula-style RUC such as 8-123-456 is a natural person, else a legal person), name, branch code (`BranchID`, 0000 for the head office), coordinates of the branch (`Coordinates`), address with the location code of the DGI (`AddressLine3`, province-district-corregimiento), province (`CountrySubdivisionName`), district (`City`) and corregimiento (`Street2`, else the district), phone of 7 or 8 digits and e-mail (`SellerContact`).
- **Receiver:** a taxpayer by RUC with check digit (its address and location are then required), a foreign receiver (a country other than Panama) by its identification, else a final consumer, also without buyer.
- **ITBMS:** lines are at 7 %, 10 % or 15 % (category S) or exempt (`E` or `Z` at 0 %). Prices are net; every line carries its ITBMS.
- **Discounts:** line discounts are written per unit. Document allowances and charges and line charges are not supported.
- **Payment:** a due date after the invoice date makes it a sale on credit with that instalment date; otherwise an immediate payment with its form (cash, also without payment means, credit card, debit card, transfer, cheque or other).
- **Notes:** credit and debit notes refer to the CUFE and date of the modified electronic invoice (`AddInvoiceReferencedDocument`). The order number (`OrderNo`, up to 12 characters) and the notes are written as well.

Imports, exports, free zone and reimbursement invoices, ISC and other taxes, notes to paper invoices and the sector-specific groups (vehicles, medicines) are not written. The output is checked against the DGI schema FE_v1.00.xsd, as mirrored in https://github.com/JSL-Technology/virtex, and a signed FE of the DGI test environment is read and rewritten to the same totals and CUFE.

## Writing an NFS-e DPS (Brazil)

Brazilian service providers issue their service invoices (Nota Fiscal de Serviço eletrônica, NFS-e) in the national standard (NFS-e Nacional): the provider sends a signed declaration of the service (Declaração de Prestação de Serviço, DPS) to the Sefin Nacional, which generates, signs and keeps the NFS-e. OpenEInvoice writes the unsigned DPS of version 1.02 (NT 009) and reads DPS of versions 1.00 to 1.02 and authorized NFS-e, also signed; `InvoiceDescriptor.Load()` recognises them automatically. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("900-31", DateTime.Now, CurrencyCodes.BRL);           // series, number of the DPS
desc.SetSeller("Empresa Demo Ltda", null, "São Paulo", "Av. Paulista, 1000", CountryCodes.BR);
desc.Seller.CityCode = "3550308";                                                                // IBGE code of the issuing municipality
desc.AddSellerTaxRegistration("11.222.333/0001-81", TaxRegistrationSchemeID.FC);                 // CNPJ or CPF
desc.AddSellerTaxRegistration("12345678", TaxRegistrationSchemeID.VA);                           // inscrição municipal
desc.SetBuyer("Cliente Demo S.A.", "20040-002", "Rio de Janeiro", "Av. Rio Branco, 123", CountryCodes.BR);
desc.Buyer.CityCode = "3304557";
desc.Buyer.AddressLine3 = "Centro";                                                              // bairro
desc.AddBuyerTaxRegistration("39847728000199", TaxRegistrationSchemeID.FC);
var line = desc.AddTradeLineItem("Desenvolvimento de sistemas", netUnitPrice: 10000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "010101");     // código de tributação nacional
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "115021000");  // NBS
desc.Save("dps.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Nfse);
```

The signature, the transmission to the Sefin Nacional, the events (cancellation, substitution) and the DANFSe are not part of OpenEInvoice. The mapping:

- **Number and Id:** the invoice number is the series (1 when not given) and the number of the DPS (900-31). The `Id` of the DPS is built from the issuing municipality, the CNPJ or CPF, the series and the number. An authorized NFS-e that is read sets `UniversallyUniqueIdentifier` to its access key (50 digits).
- **Provider:** CNPJ or CPF (legal organization id or tax registration `FC`), the municipal registration (inscrição municipal) as tax registration `VA`, the IBGE code of its municipality (`Seller.CityCode`), phone and e-mail. Name and address are not written, as the Sefin Nacional takes them from the national register when the provider issues the DPS. `SellerTaxRegime` holds the regime as for the NF-e: 4 MEI, 1 ME/EPP with the ISSQN in the Simples Nacional, 2 ME/EPP with the ISSQN outside it, otherwise not opting. A DPS whose ME/EPP pays federal taxes and ISSQN outside the Simples Nacional (`regApTribSN` 3) is read as 2.
- **Taker:** a Brazilian buyer with CNPJ or CPF, with its address when municipality code, CEP, street and district (`AddressLine3`) are given; without one the DPS has no taker. Exports of services are not supported.
- **Service:** a DPS declares one service: the national tax code (6 digits) and the NBS code (9 digits) are product classifications of the lines, which all need the same national tax code. The description is the line, or one row per line with its quantity. The place of the service is the municipality of `ShipTo.CityCode`, else that of the provider; the date of the service (`ActualDeliveryDate`, else the invoice date) is the competence. Order number and notes are written as complementary information.
- **Values and ISSQN:** the value of the service is the sum of the lines before their discounts; line discounts and document allowances are written as unconditional discount. Charges are not supported. The ISSQN is the VAT category: `S` taxable, `O` not subject to ISSQN (não incidência); it is included in the prices, not withheld, and its rate comes from the parameters of the municipality, so `pAliq` is not written. For ME/EPP the rate of the lines is the approximate rate of the Simples Nacional (`pTotTribSN`); otherwise no approximate taxes are given (`indTotTrib` 0). When reading an NFS-e, `TaxTotalAmount` is the ISSQN and the line rate the applied rate.

PIS, COFINS and the withheld federal taxes, IBS and CBS of the tax reform, construction works, events, intermediaries and municipalities whose rate must be given in the DPS are not written. The output is checked against the national schemas of version 1.02 (NT 009), as mirrored in the MIT-licensed https://github.com/Fm-s/open-nfse, and DPS and an NFS-e from the MIT-licensed https://github.com/nfse-nacional/nfse-php are read and rewritten to valid DPS with the same values.

## Writing a Taiwanese e-invoice (Taiwan)

Taiwanese businesses issue uniform invoices (統一發票) as e-invoices of the Ministry of Finance, uploaded to the e-invoice platform with the Turnkey software or a value-added center. OpenEInvoice writes and reads the invoice (F0401) and, for credit notes, the allowance (折讓證明單, G0401) of MIG 4.1, and reads MIG 4.0 as well; `InvoiceDescriptor.Load()` recognises them automatically. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("KZ10000101", DateTime.Now, CurrencyCodes.TWD);       // track and number assigned by the Ministry of Finance
desc.SetSeller("示範股份有限公司", null, "台北市", "中正區重慶南路一段122號", CountryCodes.TW);
desc.AddSellerTaxRegistration("12345675", TaxRegistrationSchemeID.VA);                           // business administration number (統一編號)
desc.SetBuyer("買方股份有限公司", null, "新北市", "板橋區中山路一段161號", CountryCodes.TW);
desc.AddBuyerTaxRegistration("04595257", TaxRegistrationSchemeID.VA);                            // none for a consumer
desc.AddTradeLineItem("鉛筆", netUnitPrice: 25m, unitCode: QuantityCodes.C62, billedQuantity: 100m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
desc.Save("F0401.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MigTaiwan);
```

The envelope and signature of the Turnkey, the upload, the cancellation messages (F0501, G0501), carriers, donations and the printed proof are not part of OpenEInvoice. The mapping:

- **Number:** an invoice number is the track of two letters and eight digits (KZ10000101) from the numbers allocated by the Ministry of Finance; an allowance number has up to 16 characters. The anti-counterfeit random number is that in `UniversallyUniqueIdentifier` when it has four digits, else drawn at random; a read invoice sets it there.
- **Parties:** the business administration number (eight digits) is a tax registration or legal organization id. The seller needs its name and address (city and street), the person in charge, phone and e-mail come from `SellerContact`. A buyer with a business administration number is a business (B2B); otherwise the invoice is for a consumer (B2C) with the identifier 0000000000.
- **Business tax:** lines are taxable at 5 % (category S), zero-rated (`Z`) or exempt (`E`); different types give the mixed tax type 9. For businesses the prices are net and the tax of 5 % of the taxable sales is rounded to whole dollars; for consumers the prices include the tax and the tax amount is 0, as the law requires. Zero-rated invoices need the reason (71 to 79) as `TaxExemptionReason` of the zero-rated lines; reason 71 (export of goods) is marked as cleared through customs.
- **Discounts:** line discounts are part of the unit price. Document allowances and charges and line charges are not supported.
- **Allowances:** a credit note is an allowance issued by the seller; it refers to the e-invoice it reduces (`AddInvoiceReferencedDocument` with its number and date) and is written with net amounts and the tax per line, also for consumers.
- **Further fields:** the notes are the main remark, the order number the related number, and the seller's article number of a line its related number.

Only invoices in New Taiwan dollars are written; special tax rates (type 4), foreign currency amounts, bonded area marks and the B2B exchange messages (A0101) are not. The 4.1 schemas are not published outside the e-invoice platform: the output is checked against the MIG 4.0 schemas with the 4.1 namespace, as mirrored in the MIT-licensed https://github.com/uxb2bralph/EIVO2025, and the official MIG 4.1 sample files are read and rewritten to the same totals and line amounts.

## Writing a Kazakh electronic invoice (Kazakhstan)

VAT payers in Kazakhstan issue electronic invoices (электронный счёт-фактура, ESF) in the information system ESF of the State Revenue Committee. OpenEInvoice writes and reads the invoice of version 2 (InvoiceV2) in the import container of the IS ESF, which the portal imports and the SOAP API of the SDK uploads after signing; `InvoiceDescriptor.Load()` recognises it automatically. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("1001", DateTime.Now, CurrencyCodes.KZT);              // the seller's own number, up to 30 digits
desc.SellerContact = new Contact { Name = "Иванов Иван Иванович" };                                 // the operator who issues the ESF
desc.SetSeller("ТОО \"Пример\"", "010000", "Астана", "ул. Кошкарбаева, 66", CountryCodes.KZ);
desc.AddSellerTaxRegistration("123456789021", TaxRegistrationSchemeID.VA);                          // BIN or IIN, twelve digits
desc.SetBuyer("ИП Покупатель", "050000", "Алматы", "пр. Абая, 1", CountryCodes.KZ);
desc.AddBuyerTaxRegistration("123456789011", TaxRegistrationSchemeID.VA);
desc.AddTradeLineItem("Консультационные услуги", netUnitPrice: 15000m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
desc.Save("esf.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EsfKazakhstan);
```

The GOST signature, the session and upload through the SOAP API, the registration number assigned by the IS ESF and the accompanying invoice for goods (СНТ) are not part of OpenEInvoice. The mapping:

- **Document:** an invoice is an ordinary ESF; a credit or debit note is an additional ESF (`ADDITIONAL_INVOICE`) that refers to the ESF it changes (`AddInvoiceReferencedDocument` with its number and date). A credit note lowers the turnover with negative quantities and amounts. The turnover date is the actual delivery date, else the invoice date; the notes are the additional information.
- **Parties:** the BIN or IIN (twelve digits) is a tax registration or legal organization id, a leading KZ is dropped. The seller's account (IIK, 20 characters) with BIC and bank name comes from the first creditor account. A buyer outside Kazakhstan is written as non-resident with its country and without a BIN.
- **Lines:** a line with a TN VED code (`DesignatedProductClassificationClassCodes.HS`, up to ten digits) is goods (origin sign 5), every other line a work or service (origin sign 6). The unit of measure follows the IS ESF classifier (piece 796, kilogram 166, hour 356 and others). Line discounts are deducted from the turnover; document allowances and charges and line charges are not supported.
- **VAT:** the rate of a line is a whole percentage (category S, for example 12 % or 16 %), zero-rated lines (`Z`, `G` or `K`) are written with rate 0 and exempt lines (`E`) without a rate. The VAT is computed and rounded per line.
- **Currency:** an ESF in another currency than tenge needs the exchange rate (`TaxExchangeRate`).
- **Contract:** the contract reference (`ContractReferencedDocument`) gives the contract number and date of the delivery terms.

Excise goods, the participants of joint activities, agents, consignors and consignees, the corrected ESF (`FIXED_INVOICE`, read as a correction) and the ESF of version 1 are not written. The output is checked against the XSD schemas and read and rewritten against the XML templates of the official ESF SDK of the State Revenue Committee (https://kgd.gov.kz/sites/default/files/ftpdata/ESF/esf-sdk-2025.zip).

## Writing a VERI\*FACTU billing record (Spain)

Under the Spanish regulation of invoicing systems (Real Decreto 1007/2023), the software that issues an invoice generates a billing record (registro de facturación) chained to the previous record by its fingerprint (huella), and in VERI\*FACTU mode sends it to the tax agency (AEAT). OpenEInvoice writes the record of issue (RegistroAlta) of an invoice, credit note or debit note as the message RegFactuSistemaFacturacion of the AEAT schemas, and reads it again; `InvoiceDescriptor.Load()` recognises it automatically. The invoicing system and the previous record of the chain are passed in the options, and the record written last is returned for the next one:

```csharp
var settings = new VerifactuSettings
{
    ProducerName = "Software Ejemplo SL", ProducerTaxId = "B12345674",                          // the producer of the invoicing system
    SystemName = "Facturador", SystemId = "FX", SystemVersion = "1.0.0", InstallationNumber = "1",
    PreviousRecord = null                                                                         // null for the first record of the system
};
var options = InvoiceOptionsBuilder.Create().UseVerifactu(settings).Build();

var desc = InvoiceDescriptor.CreateInvoice("A-2026-1", DateTime.Now, CurrencyCodes.EUR);
desc.SetSeller("Empresa Ejemplo SL", "28001", "Madrid", "Calle Mayor 1", CountryCodes.ES);
desc.AddSellerTaxRegistration("ESB87654321", TaxRegistrationSchemeID.VA);                        // the NIF, with or without ES
desc.SetBuyer("Cliente SA", "08001", "Barcelona", "Gran Via 2", CountryCodes.ES);
desc.AddBuyerTaxRegistration("A11223344", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Consultoría", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m);
desc.Save("registro.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Verifactu, options);

settings.PreviousRecord = settings.LastRecord;                                                    // chain the next record to this one
```

The SOAP envelope, the sending to the AEAT, the electronic signature of records not sent (NO VERI\*FACTU mode), the QR code on the invoice, records of cancellation (RegistroAnulacion), event records and the keeping of the chain are not part of OpenEInvoice: the application stores `LastRecord` and passes it as `PreviousRecord` of the next record. The mapping:

- **Record:** the issuer is the seller with its NIF (nine characters, a tax registration or legal organization id; a leading ES is dropped). The fingerprint is the SHA-256 of the fields the AEAT specification lists, checked against its examples. `GeneratedAt` sets the time of generation, else the current time is used.
- **Invoice type:** an invoice is F1, or F2 (simplified invoice) without a buyer; credit and debit notes are corrective invoices by differences (R1, or R5 without a buyer) that refer to the corrected invoices (`AddInvoiceReferencedDocument` with number and date). A credit note is written with negative amounts.
- **Recipient:** a Spanish buyer with its NIF; a foreign buyer with its country and its VAT number (type 02) or another identification (legal organization id, type 04).
- **Breakdown:** the amounts are grouped by tax treatment and rate, at most twelve: standard rated lines (S) are subject and not exempt (S1) with their rate, reverse charge (AE) is S2, lines not subject (O) are N1 or, for a foreign buyer, N2. Exempt lines (E) are E1, exports (G) E2 with the regime 02 and intra-community supplies (K) E5; a `TaxExemptionReason` E1 to E8 on the line sets another cause. Line and document allowances and charges are part of the bases.
- **Description:** the notes, else the names of the lines, are the description of the operation; the actual delivery date is the date of the operation when it differs from the issue date.

Only VAT in euro is written: IGIC (Canary Islands), IPSI (Ceuta and Melilla), the equivalence surcharge, substitutive corrective invoices and invoices issued by third parties or recipients are not. The Basque TicketBAI and the Navarre system are separate formats. The output is checked against the schemas SuministroLR.xsd and SuministroInformacion.xsd of the AEAT (https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tikeV1.0/cont/ws/SuministroLR.xsd), and the fingerprints against the examples of its specification.

## Writing a TicketBAI invoice (Spain, Basque Country)

In the Basque provinces Araba, Bizkaia and Gipuzkoa every invoice is issued as a signed TicketBAI file that is chained to the previous invoice and sent to the provincial treasury (in Bizkaia within the BATUZ system). OpenEInvoice writes and reads the TicketBAI invoice of version 1.2 (`urn:ticketbai:emision`); `InvoiceDescriptor.Load()` recognises it automatically. The software and the previous invoice of the chain are passed in the options:

```csharp
var settings = new TicketBaiSettings
{
    License = "TBAIGIPRE00000000501", DeveloperTaxId = "P2000000F",                            // licence and developer of the software
    SoftwareName = "FAKTURABAI", SoftwareVersion = "1.0",
    PreviousInvoice = null                                                                         // or the number, date and signature value of the previous invoice
};
var options = InvoiceOptionsBuilder.Create().UseTicketBai(settings).Build();

var desc = InvoiceDescriptor.CreateInvoice("TB-2026/1", DateTime.Now, CurrencyCodes.EUR);       // series/number
desc.SetSeller("Empresa Ejemplo SL", "48001", "Bilbao", "Gran Via 1", CountryCodes.ES);
desc.AddSellerTaxRegistration("ESB95000000", TaxRegistrationSchemeID.VA);
desc.SetBuyer("Cliente SA", "20001", "Donostia", "Calle Mayor 2", CountryCodes.ES);
desc.AddBuyerTaxRegistration("A20000000", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("Consultoría", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m);
desc.Save("ticketbai.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.TicketBai, options);
```

The file is written without the XAdES signature that the schema requires: sign it with the certificate of the issuer, and keep the signature value for the chain of the next invoice. The signature, the TBAI identifier and QR code derived from it, the sending to the treasury, cancellations and the Bizkaia LROE are not part of OpenEInvoice. The mapping:

- **Number:** an invoice number of the form series/number is split at its last slash into series and number (up to 20 characters each); the issue time is that of the invoice date. Referenced and previous invoices are split the same way.
- **Parties:** the issuer is the seller with its NIF; a Spanish buyer is identified by its NIF, a foreign buyer by its country and VAT number (type 02) or another identification (type 04), with postcode and address. Without a buyer the invoice is simplified.
- **Lines:** the details carry quantity, net unit price, discount and the total including VAT, as in the official examples. Credit notes and debit notes are corrective invoices by differences (R1, or R5 when simplified) with the corrected invoices; a credit note is written with negative amounts.
- **Breakdown:** standard rated lines (S, subject and not exempt S1) are grouped by rate, reverse charge (AE) is S2, exempt lines are E1 (E), E2 for exports (G, regime 02) and E5 for intra-community supplies (K) unless a `TaxExemptionReason` E1 to E6 says otherwise, and lines not subject (O) have the cause OT. For a foreign buyer the breakdown is split into services and deliveries of goods: a line is goods when it has a customs tariff number (`DesignatedProductClassificationClassCodes.HS`) or is an export or intra-community supply; not subject lines then have the cause RL.
- **Reading:** the lines take the category of the breakdown group that matches their rate, or for lines without tax the untaxed group whose base they fit.

The equivalence surcharge, substitutive corrective invoices, invoices issued by third parties and several recipients are not written. The output is checked against the official schema ticketBaiV1-2-2.xsd (https://www.batuz.eus/fitxategiak/batuz/ticketbai/ticketBaiV1-2-2.xsd), which reports only the missing signature, and the official example invoices are read and rewritten to the same values.

## Writing an eSLOG 2.0 invoice (Slovenia)

eSLOG 2.0 is the Slovenian e-invoice of the Chamber of Commerce (GZS): the EN 16931 invoice in an XML form of the EDIFACT message INVOIC D.01B, extended by a few national fields. It is prescribed for invoices to the public sector, which are received by the UJP. OpenEInvoice writes and reads eSLOG 2.0 (`urn:eslog:2.00`, version of August 2020); `InvoiceDescriptor.Load()` recognises it automatically. The invoice is built as for the other EN 16931 formats, with totals and VAT breakdown:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("2026-1", DateTime.Today, CurrencyCodes.EUR);
desc.SetSeller("Prodajalec d.o.o.", "1000", "Ljubljana", "Dunajska 1", CountryCodes.SI);
desc.AddSellerTaxRegistration("SI12345678", TaxRegistrationSchemeID.VA);
desc.AddCreditorFinancialAccount("SI56 1910 0000 0123 438", "BAKOSI2X");
desc.SetBuyer("Kupec d.d.", "2000", "Maribor", "Glavni trg 2", CountryCodes.SI);
desc.AddBuyerTaxRegistration("87654321", TaxRegistrationSchemeID.FC);                            // the tax number (davčna številka)
desc.AddTradePaymentTerms("Plačilo v 30 dneh", DateTime.Today.AddDays(30));
desc.AddTradeLineItem("1", "Svetovanje", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, lineTotalAmount: 200m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
desc.AddApplicableTradeTax(200m, 22m, 44m, TaxTypes.VAT, TaxCategoryCodes.S);
desc.SetTotals(lineTotalAmount: 200m, taxBasisAmount: 200m, taxTotalAmount: 44m, grandTotalAmount: 244m, duePayableAmount: 244m);
desc.Save("eslog.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eslog);
```

The file is written without the XAdES signature that the public sector expects: sign it with the certificate of the issuer. The sending through the UJP or an exchange service is not part of OpenEInvoice. The mapping:

- **Header:** invoice number in UNH and BGM, type 380, 381, 386 or 325, the dates 137 (issue), 35 (delivery) and 167/168 (billing period), notes (GEN), payment terms (AAB) and the specification identifier `urn:cen.eu:en16931:2017`. The national payment method (PAI, NBT-041) is 0 (to be paid), 1 for a direct debit or 2 when the invoice is fully prepaid.
- **Parties:** buyer (BY), seller (SE), payee (PE), deliver-to (DP) and tax representative (LC) with address, global and legal identifier, contact and the seller's account (FII RB). The VAT number is written as VA, and the tax number (FC registration, or the VAT number) as AHP; for a Slovenian buyer the tax number (NBT-013) is mandatory. The buyer reference, SEPA mandate and creditor identifier are references of the buyer.
- **Lines, allowances and charges:** each line has its net amount (203), the amount including VAT (38, NBT-031), the net and gross price, the VAT category and rate with base and VAT amount, and its allowances and charges; document level allowances and charges carry their VAT category.
- **Totals:** the totals 79, 259, 260, 389, 176, 388, 113, 366 and 9, and per VAT breakdown the base (125) and amount (124); exemption reasons are written as AGM texts.

The national fields for fiscal verification, the payment purpose code, the reverse charge under article 76a and the VAT in accounting currency are not written. The output is checked against the official schema eSLOG20_INVOIC_v200.xsd (https://epos.si/assets/docs/e-SLOG-2.0-08-2020-EN.zip), and the official example invoices are read and rewritten to the same values.

## Writing a TEIF invoice (Tunisia)

TEIF (Tunisian Electronic Invoice Format) is the e-invoice of Tunisie TradeNet (TTN), which receives, validates and keeps the invoices on its platform El Fatoora; an invoice is valid once TTN has accepted it with its XAdES signature. OpenEInvoice writes and reads TEIF version 1.8.8 for invoices (I-11) and credit notes (factures d'avoir, I-12). Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("FAC-2026-001", DateTime.Today, CurrencyCodes.TND);
desc.SetSeller("TechnoSoft SARL", "1082", "Tunis", "15 Rue de la Liberté", CountryCodes.TN);
desc.AddSellerTaxRegistration("1234567/A/P/M/000", TaxRegistrationSchemeID.FC);           // matricule fiscal
desc.SetBuyer("DataCorp SA", "3000", "Sfax", "Zone Industrielle", CountryCodes.TN);
desc.AddBuyerTaxRegistration("7654321BDM000", TaxRegistrationSchemeID.FC);
desc.AddTradeLineItem("1", "Développement", netUnitPrice: 500m, unitCode: QuantityCodes.DAY, billedQuantity: 15m,
    categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
desc.AddTradeCharge(null, CurrencyCodes.TND, 1m, "Droit de timbre", TaxTypes.BOL, TaxCategoryCodes.O, 0m);   // stamp duty
desc.Save("TEIF-FAC-2026-001.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Teif);
```

The XAdES signature, the transmission to TTN and the TTN reference with its QR code are not part of OpenEInvoice. The mapping:

- **Parties:** the seller (I-62) needs its name and its matricule fiscal (tax registration `FC` or `VA`; slashes, dots and the prefix `TN` are removed), which TTN accepts for the main establishment `000` only. The buyer (I-64) is identified by its matricule fiscal (I-01), the national identity card CIN (8 digits, I-02), the residence permit (9 digits, I-03) or a foreign tax number (I-04); a person with CIN or residence permit is written with the name type `Physical`. Both are also the sender and receiver of the message. Address, contacts (telephone, fax, email) and the trade register number (`SpecifiedLegalOrganization`, I-815) are written.
- **Lines:** item code (`SellerAssignedID`, else the line number), name, quantity with the UN/ECE unit, VAT rate, unit price (I-183) and net amount (I-171); line allowances are written as one discount (I-151) with its percentage. Line charges are not supported.
- **Taxes and totals:** amounts in TND with three decimals (millimes). VAT (I-1602) per rate with basis (I-177) and amount (I-178); the stamp duty (droit de timbre, I-1601) is a document charge with tax type `BOL`. The totals are net (I-176), taxable basis (I-182), taxes (I-181) and total including taxes and stamp duty (I-180). Document allowances and other charges are not supported.
- **References and dates:** referenced invoices (I-89), order (I-83) and despatch advice (I-84) with their dates; invoice date (I-31), billing period (I-36) and due date (I-32) in the format ddMMyy.
- **Payment:** payment terms, the payment means (cash I-131, cheque I-132, certified cheque I-133, direct debit I-134, transfer I-135, else I-137) and the seller's account (a Tunisian IBAN is written as its 20-digit RIB) with the BIC.

On reading, sellers (I-62, I-63, I-66) and buyers (I-64, I-61, I-65) are recognised, the stamp duty becomes a charge, and invoices that give the line amount before the discount or swap the VAT basis and amount are corrected; a VAT amount calculated by the issuer from prices including VAT is kept when the invoice is written again. The other taxes (FODEC, consumption duty, withholding tax) and sub-lines are not supported. The output is checked against the official TTN schema TEIF 1.8.8 (an XSD 1.1 schema, in its XSD 1.0 form from the MIT-licensed tn-einvoice-validator, https://github.com/ayoubgaouet/tn-einvoice-validator), and the TTN sample invoice is read and written back with the same totals.

## Writing a Thai e-Tax Invoice (Thailand)

The Thai e-Tax Invoice follows the ETDA standard ขมธอ. 3-2560 (version 2.0), the UN/CEFACT Cross Industry Invoice with Thai namespaces and rules; signed with XAdES, it replaces the paper tax invoice before the Revenue Department. OpenEInvoice writes and reads the tax invoice (ใบกำกับภาษี, 388) and the debit and credit notes (ใบเพิ่มหนี้ 80, ใบลดหนี้ 81). Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("IV2026-1", DateTime.Today, CurrencyCodes.THB);
desc.SetSeller("Stream I.T. Consulting Ltd.", "10120", "Bangkok", "11 South Sathorn Rd.", CountryCodes.TH);
desc.Seller.AddressLine3 = "102803";                                  // TISI code of the subdistrict
desc.AddSellerTaxRegistration("0105541069237", TaxRegistrationSchemeID.VA);
desc.SetBuyer("Thai Company Ltd.", "10120", "Bangkok", "15 Nonsi Rd.", CountryCodes.TH);
desc.AddBuyerTaxRegistration("0105551056901", TaxRegistrationSchemeID.VA);
desc.Buyer.BranchID = "3";                                            // branch 00003, else the head office 00000
desc.AddTradeLineItem("1", "Inkjet Printer", netUnitPrice: 2000m, unitCode: QuantityCodes.H87, billedQuantity: 2m,
    categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
desc.Save("IV2026-1.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.ThaiETax);
```

The XAdES signature, the PDF/A-3 with the embedded XML and the sending to the Revenue Department are not part of OpenEInvoice. The mapping:

- **Parties:** the tax identification number (13 digits, tax registration `VA` or `FC`) is written as TXID with the branch (`BranchID`, five digits, 00000 for the head office). The seller needs its Thai address with the structured codes the schema requires: the street starts with the house number (`BuildingNumber`), the postcode has five digits and `AddressLine3` holds the TISI code of the subdistrict, whose first four digits are the district (`CityName`) and first two the province (`CountrySubDivisionID`); the city name is written as second address line. A buyer without Thai tax number is written as `OTHR` / `N/A`. Phone numbers are written as +66-21234567.
- **Lines:** product code, name and description, unit price, quantity with the UN/ECE unit, VAT rate with basis and amount, line allowances and charges, and the net amount with and without VAT.
- **Taxes and totals:** VAT per rate (7 % and 0 %; zero-rated and exempt lines are both written with rate 0 and read as zero-rated); document allowances and charges are written with their total and reduce or increase the basis of their rate. Amounts are rounded to two decimals.
- **Debit and credit notes:** refer to the tax invoice they correct (`AddInvoiceReferencedDocument`) with its amount before VAT in `TotalAmount`, which is written as `OriginalInformationAmount`; the lines give the difference (`DifferenceInformationAmount`) and the corrected amount follows from both. The purpose code (`CreditNoteReasonCode`, e.g. CDNG01 or DBNS02) is written if valid, else CDNG99 / DBNG99 with the first note as reason (`Purpose`).

On reading, lines without their own tax get the rate of the document, and document allowances and charges get the rate whose basis differs from its lines. The receipt, the invoice, the abbreviated tax invoice and the cancellation note of the standard are not supported. The output is checked against the ETDA schemas of version 2.0 (from https://github.com/ETDA/XMLValidation, used locally only), and the ETDA sample tax invoices and debit notes are read and written back with the same totals.

## Writing a SIAT invoice (Bolivia)

Bolivian taxpayers invoice through the online invoicing system SIAT of the Servicio de Impuestos Nacionales (SIN): every invoice is sent to the SIN and identified by its CUF. OpenEInvoice writes and reads the factura compra-venta (document sector 1) in both modalities: electronic (`facturaElectronicaCompraVenta`, which the issuer signs) and computerised (`facturaComputarizadaCompraVenta`, without signature). The codes of the SIN come with the options; version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("15", DateTime.Today, CurrencyCodes.BOB);
desc.InvoiceIssueTime = "16:03:48";
desc.SetSeller("Carlos Loza", null, "La Paz", "AV. JORGE LOPEZ #123", CountryCodes.BO);   // City is the municipality
desc.AddSellerTaxRegistration("1003579028", TaxRegistrationSchemeID.FC);                 // NIT
desc.SellerActivityCode = "451010";
desc.SetBuyer("Mi razon social", null, "La Paz", null, CountryCodes.BO);
desc.AddBuyerTaxRegistration("5115889", TaxRegistrationSchemeID.FC);
var line = desc.AddTradeLineItem("1", "Jugo de naranja", netUnitPrice: 88.495575m, unitCode: QuantityCodes.H87,
    billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
line.NetUnitPriceIncludingVAT = 100m;                                                     // the price on the invoice
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "49111");   // codigoProductoSin
var options = InvoiceOptionsBuilder.Create().UseSiat(new SiatSettings
{
    Cufd = "BQUE+QytqQUDBKVUFOSVRPQkxVRFZNVFVJBMDAwMDAwM",   // from solicitudCufd
    ControlCode = "A19E23EF34124CD",                        // codigoControl of the CUFD
    Legend = "Ley N° 453: ...",                             // from the SIN catalogue of legends
    User = "pperez",
    Modality = SiatModality.Computerized
}).Build();
desc.Save("factura-15.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Siat, options);
```

The signature of the electronic invoice, the codes of the SIN (CUIS, CUFD, the catalogues of products, activities and legends) and the sending to the SIN are not part of OpenEInvoice. The mapping:

- **CUF:** calculated as the SIN describes it (NIT, date and time with milliseconds, branch, modality, emission type, invoice type 1, document sector 01, invoice number and point of sale, with the module 11 check digit, in base 16) followed by the control code of the CUFD; `SiatSettings.Cuf` takes a CUF calculated elsewhere. Branch, point of sale, emission type, CAFC and exception code are set in the settings as well.
- **Amounts:** in bolivianos (BOB); prices and amounts include the IVA of 13 %, which every line has to carry. The prices including IVA are `NetUnitPriceIncludingVAT` and `LineTotalAmountIncludingTax` if given, else they are calculated from the net amounts; line allowances become the discount of the line (`montoDescuento`) and document allowances the additional discount (`descuentoAdicional`). Charges are not supported.
- **Parties:** the seller with NIT, name, municipality (`City`), address and phone; the buyer with NIT (document type 5, tax registration) or identity card (type 1, `Buyer.ID`), name and client code (`Buyer.ID`, else the document number).
- **Lines:** activity (`SellerActivityCode`, the first code), SIN product code (product classification with list `ZZZ`), product code (`SellerAssignedID`), description, quantity and the SIN unit, mapped from the UN/ECE unit (e.g. H87 and C62 to 57 UNIDAD (BIENES), E48 to 58 UNIDAD (SERVICIOS), KGM to 22, else 62 OTRO).
- **Payment:** cash (1), card with its masked number (2), cheque (3), bank transfer (7), else other (5).

On reading, the net prices and amounts are calculated back from the prices including IVA, which are kept for writing the invoice again unchanged. The output is checked against the official schemas of the SIN (https://siatinfo.impuestos.gob.bo, factura compra-venta) except for the signature, the CUF against the example of the SIN, and the official sample invoices are read and written back with the same amounts. Not supported: the other document sectors, the notas de crédito-débito and foreign currencies.

## Writing a CamInvoice (Cambodia)

CamInvoice, the e-invoicing network of the General Department of Taxation (GDT) of Cambodia, takes UBL 2.1 invoices, credit notes and debit notes with the fields of its invoice structure. OpenEInvoice writes and reads them; `InvoiceDescriptor.Load()` recognises them as UBL documents without customization id from a CamInvoice member (`KHUID` endpoint) or with a Cambodian address. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("INV-0000002", new DateTime(2024, 6, 8), CurrencyCodes.KHR);
desc.Type = InvoiceType.TaxInvoice;                              // 388; Invoice writes 380 (commercial invoice)
desc.Seller = new Party
{
    ID = new GlobalID(null, "KHUID00001234"),                    // CamInvoice ID (EndpointID)
    Name = "Angkar Battambong",                                  // name registered with the Ministry of Commerce
    City = "Battambang",
    Country = CountryCodes.KH,
    SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "0005000002"), TradingBusinessName = "អង្ករបាត់ដំបង" }
};
desc.AddSellerTaxRegistration("K008-0000002", TaxRegistrationSchemeID.VA);   // VATTIN
desc.Buyer = new Party { Name = "Nom Pang Siem Ream", City = "Siem Reap", Country = CountryCodes.KH };
var line = desc.AddTradeLineItem("Cigarettes", 10000m, QuantityCodes.H87, billedQuantity: 50m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "SP", Percent = 10m });   // specific tax
line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "PLT", Percent = 5m });   // public lighting tax
desc.Save("INV-0000002.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CamInvoice);
```

Submitting the document to the CamInvoice API (OAuth 2.0, through a connected service provider) is not part of OpenEInvoice. The mapping:

- **Documents:** `Invoice` and `TaxInvoice` are written as UBL `Invoice` (type 380 or 388), `CreditNote` and `DebitNote` as UBL `CreditNote` and `DebitNote` with positive amounts. A credit or debit note needs the original invoice (`AddInvoiceReferencedDocument`, with its UUID when known) and its reason as note; notes of an invoice are not written, as the CamInvoice invoice has no note.
- **Parties:** the CamInvoice ID is `Party.ID` (else the electronic address), the registered name `Party.Name`, the Khmer business name `SpecifiedLegalOrganization.TradingBusinessName`, the Ministry of Commerce single ID `SpecifiedLegalOrganization.ID` (written as `0000` when missing, e.g. for consumers) and the VATTIN the tax registration `VA` (or `FC`). The seller needs its CamInvoice ID, name and VATTIN, the buyer its name.
- **Taxes:** VAT per line is standard rated (`S`) or zero rated (`Z`). The other taxes of a line are `TradeLineItem.AdditionalTaxes` entries with `SchemeName` `SP` (specific tax), `PLT` (public lighting tax) or `AT` (accommodation tax) and a rate, amount or amount per unit; as in the CamInvoice sample, VAT is charged on the line amount plus these taxes. The tax total holds the VAT subtotals first, then the other taxes.
- **Amounts:** an invoice in another currency than riel needs the riel rate of the National Bank of Cambodia (`TaxExchangeRate`), written as `TaxExchangeRate` to KHR. Allowances and charges are possible on the lines and on the document; a document allowance or charge changes the VAT basis of its category and rate.
- **Other:** the first due date and the payment terms text, additional documents with an embedded attachment or a link, the seller's item id, a standard item id (e.g. a GTIN) and the country of origin.

The output follows the invoice structure published at https://doc-caminv.netlify.app and is checked against the UBL 2.1 schemas; the invoice, credit note and debit note samples of that documentation are read and rewritten with the same totals. Other fields of the UBL schema are not written.

## Writing an FBR Digital Invoicing document (Pakistan)

Digital Invoicing (DI) of the Federal Board of Revenue (FBR) takes sale invoices and debit notes as JSON, posted by the seller's ERP to the DI API, which returns the FBR invoice number. OpenEInvoice writes and reads that JSON (technical specification v1.12); `InvoiceDescriptor.Load()` recognises it by its fields. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("1", new DateTime(2025, 4, 21), CurrencyCodes.PKR);
desc.Seller = new Party { Name = "Company 8", CountrySubdivisionName = "Sindh", City = "Karachi" };
desc.AddSellerTaxRegistration("0786909", TaxRegistrationSchemeID.FC);         // NTN (7 digits) or CNIC (13 digits)
desc.Buyer = new Party { Name = "FERTILIZER MANUFAC IRS NEW", CountrySubdivisionName = "Sindh", City = "Karachi" };
desc.AddBuyerTaxRegistration("1000000000000", TaxRegistrationSchemeID.FC);    // none for an unregistered buyer
var line = desc.AddTradeLineItem("product Description", 1000m, QuantityCodes.H87, billedQuantity: 1m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "0101.2100");
line.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "FurtherTax", TaxAmount = 120m });

var options = InvoiceOptionsBuilder.Create().UseFbrDi(new FbrDiSettings { ScenarioId = "SN001" }).Build();   // sandbox only
desc.Save("invoice.json", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FbrDi, options);
```

Posting to the DI API (with the security token issued by PRAL) and the reference APIs are not part of OpenEInvoice. The mapping:

- **Documents:** `Invoice` and `TaxInvoice` are written as `Sale Invoice`, `DebitNote` as `Debit Note` with the FBR invoice number of the original invoice (`AddInvoiceReferencedDocument`). The document has no number of the seller; the FBR invoice number is returned by the API. Amounts are in PKR.
- **Parties:** NTN or CNIC (tax registration `FC`, else `VA`), name, province (`CountrySubdivisionName`, as in the reference API, e.g. `Sindh`) and address (street and city). A buyer without NTN or CNIC is written as unregistered.
- **Lines:** the HS code (`DesignatedProductClassificationClassCodes.HS`), the description, the quantity and the value excluding sales tax (quantity times price less the line discount). The rate is written as `18%` (or `Exempt` for category `E`) and the sale type is derived from category and rate (standard, reduced, zero rated, exempt goods). The unit is written by its DI name for pieces (`H87`, `C62`), `KGM` and `MTK`.
- **Other DI fields:** product characteristics of the line named after the JSON field override or add values: `saleType`, `rate`, `uoM` (needed for other units), `sroScheduleNo`, `sroItemSerialNo` and `fixedNotifiedValueOrRetailPrice`. Reading keeps these fields the same way.
- **Taxes:** sales tax is calculated per line. Further tax, extra tax and federal excise duty are `TradeLineItem.AdditionalTaxes` entries with `SchemeName` `FurtherTax`, `ExtraTax` or `FED`; sales tax withheld at source is an entry with `Withheld = true`. Each needs an amount, a rate or an amount per unit. There are no charges and no document level allowances.

The output follows the field descriptions and samples of the DI technical specification v1.12 (https://www.fbr.gov.pk/technical-documentation-di/163085/173959); its sample invoice is read with the same amounts. The reference API values (provinces, units, rates, sale types, SRO lists) are not checked.

## Writing a DTE (El Salvador)

The Documento Tributario Electrónico (DTE) of the Ministerio de Hacienda of El Salvador is a JSON document, signed and transmitted to the Ministry, which returns the reception stamp. OpenEInvoice writes and reads the factura (01, schema version 2), the comprobante de crédito fiscal (03), the nota de crédito (05) and the nota de débito (06) (schema version 4) of the DTE normativa 2.0; `InvoiceDescriptor.Load()` recognises them by the control number. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("11178", new DateTime(2026, 12, 10, 18, 30, 50), CurrencyCodes.USD);
desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString();       // código de generación
desc.Seller = new Party { Name = "COMERCIAL EJEMPLO S.A. DE C.V.", Street = "Calle Arce 1234",
    CountrySubdivisionName = "06", CityCode = "20", DistrictCode = "14" };   // department, municipality, district codes
desc.SellerContact = new Contact { PhoneNo = "22223333", EmailAddress = "ventas@example.com" };
desc.SellerActivityCode = "47411";
desc.SellerActivityDescription = "Venta al por menor de computadoras";
desc.AddSellerTaxRegistration("06142803901121", TaxRegistrationSchemeID.FC);  // NIT
desc.AddSellerTaxRegistration("2676964", TaxRegistrationSchemeID.VA);         // NRC
// a buyer with NRC gets a comprobante de crédito fiscal, any other buyer a factura
desc.AddTradeLineItem("Computadora portatil", 500m, QuantityCodes.H87, billedQuantity: 2m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);

var options = InvoiceOptionsBuilder.Create().UseDteSv(new DteSvSettings { Environment = "00", Establishment = "M001", PointOfSale = "P001" }).Build();
desc.Save("dte.json", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.DteSv, options);
```

Signing (JWS with the certificate of the Ministry) and transmission are not part of OpenEInvoice. The mapping:

- **Documents:** an invoice to a buyer with NRC (tax registration `VA`) is written as comprobante de crédito fiscal (03), any other invoice as factura (01); `CreditNote` and `DebitNote` as notes (05, 06) that refer to the comprobantes de crédito fiscal they correct (`AddInvoiceReferencedDocument` with generation code and date). The invoice number is the control number (`DTE-01-M001P001-000000000000001`) or its sequence, completed with establishment and point of sale from `DteSvSettings`; the generation code is `UniversallyUniqueIdentifier`, and the time of issue is the time of `InvoiceDate`. Amounts are in USD.
- **Parties:** NIT (`FC`, 9 or 14 digits) and NRC (`VA`); the economic activity (`SellerActivityCode`, `SellerActivityDescription`, `BuyerActivityCode`, `BuyerActivityDescription`); the address with the catalogue codes of department (`CountrySubdivisionName`), municipality (`CityCode`) and district (`DistrictCode`) and the street as complement; the trade name `SpecifiedLegalOrganization.TradingBusinessName`. The buyer of a factura or note without NIT is identified by the legal organization id with its document type (`RegistrationTypeCode` 13 DUI, 02, 03 or 37).
- **Lines:** taxed at 13 % (`S`), exempt (`E`) or not subject (`O`). In a factura the price, discount and taxed sale include IVA and `ivaItem` is the IVA contained; in the other documents prices are net and IVA is the tribute 20. A line discount is `montoDescu`; IVA withheld (1 %) is a `TradeLineItem.AdditionalTaxes` entry with `Withheld = true` and is deducted from the amount payable. The unit is 59 (unit) for pieces, else 99; product characteristics `uniMedida` and `tipoItem` (1 goods, 2 services, 3 both, 4 other) override the defaults.
- **Other:** notes are written as observations; payment terms make the operation a credit sale (`condicionOperacion` 2). Contingency, third party sales, appendix, related documents of a factura, payments and the amount in words are written empty (null).

The output is checked locally against the JSON schemas of the DTE normativa 2.0 of the Ministerio de Hacienda (factura v2, comprobante de crédito fiscal, nota de crédito and nota de débito v4), published at https://factura.gob.sv. The catalogue codes (departments, municipalities, districts, activities, units) are not checked.

## Writing a tax invoice (Ukraine)

The tax invoice (податкова накладна) of Ukraine is an XML document in the form J1201016 of the State Tax Service (DPS), encoded in windows-1251, signed and registered in the Unified Register of Tax Invoices (ERPN). OpenEInvoice writes and reads it and its correction (розрахунок коригування, form J1201216); `InvoiceDescriptor.Load()` recognises them by their form code. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("125", new DateTime(2026, 12, 10), CurrencyCodes.UAH);
desc.Seller = new Party { Name = "ТОВ «Приклад»",
    SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "12345678") } };  // EDRPOU
desc.AddSellerTaxRegistration("123456789012", TaxRegistrationSchemeID.VA);                     // VAT payer number (IPN)
desc.SellerContact = new Contact { Name = "Іваненко Галина" };                                  // who draws it up
desc.Buyer = new Party { Name = "ПП «Покупець»",
    SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "87654321") } };
desc.AddBuyerTaxRegistration("210987654321", TaxRegistrationSchemeID.VA);
var line = desc.AddTradeLineItem("Ноутбук", 25000m, QuantityCodes.H87, billedQuantity: 2m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 20m);
line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "8471300000");  // UKTZED

var options = InvoiceOptionsBuilder.Create().UsePnUa(new PnUaSettings { TaxOfficeCode = "2650", SignerTaxNumber = "2345678901" }).Build();
desc.Save("J1201016.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.PnUa, options);
```

Signing and registration in the ERPN are not part of OpenEInvoice. The mapping:

- **Document:** the invoice number is the number of the tax invoice (up to seven digits, optionally with a special code, e.g. `125/7`), the invoice date is its date and the reporting period. Amounts are in UAH. The tax office (`TaxOfficeCode`) and the tax number of the person who draws up the tax invoice (`SignerTaxNumber`, ten digits) are set in `PnUaSettings`; the name of that person is `SignerName` or the seller contact.
- **Parties:** the VAT payer number (IPN, tax registration `VA`, twelve digits) and the EDRPOU code or tax number (`SpecifiedLegalOrganization.ID`). A buyer without IPN gets the tax invoice that is not given to the buyer, reason 02, with the name «Неплатник» and the conditional number 100000000000; an export (category `G`) gets reason 07 with 300000000000 and the contract (`SetContractReferencedDocument`).
- **Lines:** VAT at 20 %, 7 % or 14 % (category `S`), 0 % in Ukraine (`Z`, rate code 902), export (`G`, 901) or exempt (`E`, 903, with the benefit code 99999999 unless the product characteristic `benefitCode` gives one, and `TaxExemptionReason` as the legal basis). The UKTZED code is the HS classification, the DKPP code of a service the product characteristic `DKPP`. Common units are written with their KSPOVO code (piece 2009, kilogram 0301, litre 0138, hour 0175 and others); for other units give the product characteristics `KSPOVO` and `unitName`. Line discounts reduce the amount of the line; charges and document level allowances or charges are not supported.
- **Corrections:** a `CreditNote` or `DebitNote` is written as correction J1201216 of the tax invoice in its first `AddInvoiceReferencedDocument` (number and date). The lines carry the differences as positive amounts; the form shows them negative for a credit note. The reason of a line is 103 (return) for a credit note and 102 (change of quantity) for a debit note, or the product characteristic `reasonCode`; with 101 (change of price) the price of the line is the change of the price for its quantity. The row of the corrected tax invoice is the line id of an invoice referenced by the line (`TradeLineItem.AddInvoiceReferencedDocument(..., lineID)`), else the position of the line. A decrease to a VAT payer is registered by the buyer, any other correction by the seller.

The output is checked locally against the XSDs J1201016, J1201216 and `common_types.xsd` of the DPS (https://tax.gov.ua, structure of electronic documents).

## Writing a DBNAlliance invoice (United States)

The Digital Business Networks Alliance (DBNAlliance) runs the US business e-invoicing network. Its Core Invoice and Credit Note are UBL 2.3 documents that use X12 code lists for units of measure, payment means and tax types. OpenEInvoice writes and reads both; `InvoiceDescriptor.Load()` recognises them by their customization id. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("INV-10004", new DateTime(2026, 12, 10), CurrencyCodes.USD);
desc.Seller = new Party { Name = "Gadgets R Us, Inc.", Street = "24 Willie Mays Plz", City = "San Francisco",
    Postcode = "94107", CountrySubdivisionName = "CA", Country = CountryCodes.US };
desc.AddSellerTaxRegistration("22-4466889", TaxRegistrationSchemeID.FC);         // EIN
desc.Buyer = new Party { Name = "ACME Corp.", City = "Cleveland", CountrySubdivisionName = "OH", Country = CountryCodes.US,
    GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "9977554433221") };
desc.AddTradePaymentTerms("Net 30", new DateTime(2027, 1, 9));
var line = desc.AddTradeLineItem("Widget", 25m, QuantityCodes.H87, billedQuantity: 10m,
    taxType: TaxTypes.SIT, categoryCode: TaxCategoryCodes.S, taxPercent: 6.25m);    // state sales tax
line.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "LT", Percent = 1.5m }); // local sales tax

desc.Save("invoice.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Dbna);
```

Sending the document through a DBNAlliance access point is not part of OpenEInvoice. The mapping:

- **Documents:** an invoice (`Invoice`, `TaxInvoice`) is written as Core Invoice, a `CreditNote` as Credit Note with its invoice as billing reference. The business process (ProfileID) is `bdx:noprocess` unless `DbnaSettings.ProfileID` sets another.
- **Parties:** the identifier is the global id with scheme DUNS, GLN or LEI, else the federal employer identification number (tax registration `FC`, written as `US:EIN` without dashes). The legal entity carries the legal organization id or the EIN; the trading name of the legal organization is the party name. Every party needs its address with country.
- **Taxes:** the tax of a taxed line (category `S`) is written with its X12 tax type: `SIT` state sales tax as ST, `LOC` local sales tax as LT, `FET` as FT, `VAT` as VA, `GST` as GS, `OTH` as OT. Further taxes of the line are `TradeLineItem.AdditionalTaxes` with the X12 code as `SchemeName` (e.g. CT county tax) and a rate or amount. Lines without tax (`E`, `O`, `Z`) carry no tax total. The tax category is written with the scheme `X12TaxType`, because the profile names none.
- **Other:** units are converted from UN/ECE to X12 (piece EA, hour HR, kilogram KG, pound LB, gallon GA and others; other units are written without unit code). Payment means keep their UN/ECE code where the profile's list has it, else ZZ; the account number and the routing number (`Bankleitzahl`, else BIC) form the payee account. Document allowances and charges are written without tax.

The output is checked locally against the UBL 2.3 schemas of OASIS and the code lists of the DBNAlliance schematron (https://github.com/dbnalliance/published-documents). Its list of tax types separates the codes with non-breaking spaces, so the optional `TaxTypeCode` is not written.

## Writing a universal transfer document (Russia)

The universal transfer document (УПД, универсальный передаточный документ) of Russia combines the invoice (счёт-фактура) and the transfer document for goods, work and services. It is an XML document in format 5.03 of the Federal Tax Service (order ЕД-7-26/970@), encoded in windows-1251, signed and exchanged through an operator of electronic document exchange (EDO). OpenEInvoice writes the seller's file with the function СЧФДОП (invoice and transfer document) and reads the seller's files with the functions СЧФ, СЧФДОП and ДОП; `InvoiceDescriptor.Load()` recognises them by the file id. Version and profile are ignored for this format:

```csharp
var desc = InvoiceDescriptor.CreateInvoice("125", new DateTime(2026, 12, 10), CurrencyCodes.RUB);
desc.Seller = new Party { Name = "ООО «Пример»", Postcode = "123456", City = "Москва",
    Street = "ул. Тверская, д. 1", Country = CountryCodes.RU };
desc.AddSellerTaxRegistration("7712345678", TaxRegistrationSchemeID.VA);   // INN
desc.AddSellerTaxRegistration("771201001", TaxRegistrationSchemeID.FC);    // KPP
desc.SellerContact = new Contact { Name = "Иванов Иван Иванович" };        // signer, surname first
desc.Buyer = new Party { Name = "АО «Покупатель»", City = "Мытищи", Street = "ул. Мира, 3", Country = CountryCodes.RU };
desc.AddBuyerTaxRegistration("5012345678", TaxRegistrationSchemeID.VA);
desc.AddTradeLineItem("Ноутбук", 50000m, QuantityCodes.H87, billedQuantity: 2m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);

var options = InvoiceOptionsBuilder.Create().UseUpdRu(new UpdRuSettings { SignerPosition = "Генеральный директор",
    SenderId = "2BM-7712345678-771201001-...", RecipientId = "2BM-5012345678-501201001-..." }).Build();
desc.Save("upd.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UpdRu, options);
```

The file has to be named after its file id (attribute `ИдФайл`, plus `.xml`), which is built from the EDO participant ids of the recipient and the sender (`UpdRuSettings.RecipientId`, `SenderId`; without them the INN and KPP of the buyer and the seller), the invoice date and a GUID (`UniversallyUniqueIdentifier` if it is one, else a new one). Signing and the exchange through the operator are not part of OpenEInvoice. The mapping:

- **Document:** the invoice number and date are the number and date of the document; the date and time the file was drawn up are the invoice date and `InvoiceIssueTime` (else 00.00.00). The transfer date is the actual delivery date, else the billing period, else the invoice date; the contract (`SetContractReferencedDocument`) is the basis of the transfer. Notes are written as additional information (Примечание).
- **Parties:** the INN is tax registration `VA` (10 digits for an organisation, 12 for an individual entrepreneur, whose name is written as surname, name and patronymic), the KPP tax registration `FC`. A foreign buyer without INN is written with its name and country. Addresses are written as text with the OKSM country code; the countries of the EAEU and CIS and the main trading partners are supported. The seller's first bank account (account number as `ID`, the BIK as BIC) and the phone and e-mail of the contacts are written.
- **Lines:** VAT at 22 %, 20 %, 10 %, 7 %, 5 % or 0 % (category `S`, or `Z` for 0 %), or without VAT (`E`, `O`). Prices and quantities must be positive; line discounts reduce the amount of the line, charges and document level allowances or charges are not supported. Common units are written with their OKEI code (piece 796, kilogram 166, litre 112, hour 356 and others); for other units give the product characteristics `OKEI` and `unitName`. The seller's item id is the product code, a GTIN is written with 14 digits and a 10-digit HS classification as the TN VED code. Excise is written as «без акциза».
- **Signer:** the name is `UpdRuSettings.SignerName` or the seller contact, the position `SignerPosition`; the authority is confirmed by the qualified electronic signature unless `AuthorityMethod` says otherwise.

Credit and debit notes are adjustment documents (УКД, a separate format) and are not supported. The output is checked locally against the XSD `ON_NSCHFDOPPR_1_997_01_05_03_05.xsd` of the Federal Tax Service (https://www.nalog.gov.ru); the conditions of its embedded Schematron that apply to the written elements are met by construction.

## Writing a UN/EDIFACT INVOIC (EDI)

Many retailers, carmakers and their suppliers exchange invoices by EDI rather than as e-invoices of a country: UN/EDIFACT INVOIC messages, most often of directory D.96A and its GS1 subset EANCOM. OpenEInvoice writes the INVOIC message of directory D.96A (syntax UNOC, version 3, ISO 8859-1) in an interchange and reads the first INVOIC message of an interchange, also EANCOM and other directories. Version and profile are ignored for this format; the interchange header comes from the options:

```csharp
var options = InvoiceOptionsBuilder.Create().UseEdifact(new EdifactSettings
{
    SenderId = "4000001123452", SenderQualifier = "14",        // default: the GLN of the seller
    RecipientId = "4000001987658", RecipientQualifier = "14",  // default: the GLN of the buyer
    ControlReference = "4711",                                 // default: the invoice number
    Test = false
}).Build();
desc.Save("invoice.edi", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Edifact, options);
```

The mapping:

- **Header:** document type in BGM (380, 381, 383, 384, 386, 389 and the others of the invoice types), invoice date (DTM 137), delivery date (DTM 35), billing period (DTM 263), notes (FTX with the subject code, else AAI), payment terms text (FTX AAB).
- **References:** order (RFF ON), seller order (VN), buyer reference (CR), contract (CT), despatch advice (AAK), preceding invoices (IV) and payment reference (PQ), each with its date in DTM 171.
- **Parties:** seller (NAD SU), buyer (BY), ship-to (DP), invoicee (IV) and payee (PE) with GLN (agency 9) or ID, name, address and country; VAT and tax numbers (RFF VA, FC), legal registration (XA), contact (CTA, COM) and the bank account of the seller (FII RB with IBAN and BIC).
- **Lines:** GTIN (LIN, EN), seller and buyer item numbers (PIA SA, IN), name (IMD), quantity and unit (QTY 47), line amount (MOA 203), net and gross price (PRI AAA, AAB) with the basis quantity, order line (RFF ON), VAT (TAX 7) and allowances and charges (ALC with PCD and MOA).
- **Totals:** line total (MOA 79), allowances (260), charges (259), taxable amount (125), VAT (176), invoice amount (77), prepaid (113), rounding (165) and the amount due (9), and the VAT breakdown (TAX 7 with MOA 125 and 124).

Codes are written as the library has them. D.96A is older than EN 16931, so its code lists lack a few codes; reverse charge (`AE`), for example, is written as AE, while B (transferred VAT) of D.96A is read as AE. Your trading partners usually prescribe a subset (a message implementation guideline) with their own rules on which segments to send; check the output against it. The writer releases the separators with `?` and replaces characters outside of ISO 8859-1 with a space. The output was checked by writing and reading it again; sample INVOIC interchanges of suppliers (EANCOM, D.96A) are read with their parties, lines, line charges and totals. Not supported: other messages (ORDERS, DESADV), several messages in one interchange on reading, the structured addresses and dates of other directories, and the transfer by AS2 or VAN.

## Writing a cXML invoice (procurement networks)

Buyers that purchase through a procurement network such as SAP Business Network (Ariba) or Coupa often receive invoices as cXML `InvoiceDetailRequest`. OpenEInvoice writes it in cXML version 1.2.069 and reads it in all 1.2 versions, at line level and at header level. Version and profile are ignored for this format; the envelope of the document comes from the options:

```csharp
var options = InvoiceOptionsBuilder.Create().UseCxml(new CxmlSettings
{
    FromIdentity = "AN01000000001",   // the network ID of the supplier, default its GLN or VAT ID
    ToIdentity = "AN01000000002",     // the network ID of the buyer
    SharedSecret = "...",             // if the network requires it
    Test = false                      // deploymentMode test or production
}).Build();
desc.OrderNo = "PO-4711";             // a cXML invoice refers to the purchase order
desc.Save("invoice.xml", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Cxml, options);
```

The mapping:

- **Header:** invoice number and date, purpose `standard` for invoices (self-billed ones with `isERS`), `lineLevelCreditMemo` for credit notes, which carry negative quantities and amounts, and `lineLevelDebitMemo` for debit notes; the preceding invoice (`InvoiceIDInfo`), payment terms in days with the cash discount, the billing period, notes (`Comments`) and the payment reference (`IdReference` creditorRefID).
- **Partners:** seller (`from`), bank account (`remitTo` with ibanID, swiftID and accountName), buyer (`billTo`, or `soldTo` next to an invoicee as `billTo`), each with address, e-mail, phone, GLN (`addressID` in domain ILN), VAT ID (vatID) and tax number (supplierTaxID); ship-from and ship-to with the delivery date (`InvoiceDetailShipping`).
- **Orders and lines:** the lines are grouped by their purchase order (`OrderIDInfo`, the order of the invoice or of the line); per line quantity, unit, price with its basis quantity, the order line, supplier and buyer part number, name and description, GTIN (`EANID`), subtotal, tax and allowances and charges (`InvoiceItemModifications`).
- **Taxes:** VAT per line and in the summary as `TaxDetail` with rate, taxable and tax amount; exempt (E) and zero-rated (Z) categories with `exemptDetail`, reverse charge (AE), intra-community supplies (K), exports (G) and outside the scope (O) as exempt with the VATEX code of the category in `TaxExemption`.
- **Summary:** subtotal, tax, document allowances and charges (`InvoiceHeaderModifications` with their tax), total charges and allowances, amount without tax, total (`NetAmount`), deposit and the amount due.

On reading, invoices at header level become one line per order, and a tax given only as total amount yields its rate; shipping and special handling become charges and the discount an allowance if the total contains them, and a difference between the amount due and the total is read as rounding. Networks prescribe further rules of their own (for example which identifiers and extrinsics a buyer expects); check the output against them. The output is checked against the DTD of cXML 1.2.069 (http://xml.cxml.org/schemas/cXML/1.2.069/InvoiceDetail.dtd, apart from its signature part), and the examples of the cXML specification and sample invoices of an e-invoicing service provider are read with consistent totals and written again valid. Not supported: the signature, attachments, accounting distributions, the industry extensions apart from the GTIN, and other cXML documents (orders, ship notices).
