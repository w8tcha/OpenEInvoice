# Supported formats and profiles

## Standards and syntaxes

| Standard | `ZUGFeRDVersion` | Syntax (`ZUGFeRDFormats`) | Read | Write |
|---|---|---|---|---|
| ZUGFeRD 1.0 | `Version1` | `CII` (ZUGFeRD 1.0 schema) | yes | yes |
| ZUGFeRD 2.0 | `Version20` | `CII` | yes | yes |
| ZUGFeRD 2.1 to 2.6 / Factur-X 1.0 to 1.10 | `Version23` | `CII` | yes | yes, validated against ZUGFeRD 2.6 / Factur-X 1.10 |
| XRechnung 1.2 to 3.0.x | `Version23` | `CII` | yes | XRechnung 3.0 (rules of 3.0.2) and XRechnung 1.2 |
| XRechnung 3.0.x | `Version23` | `UBL` | yes | yes, invoice and credit note |
| Peppol BIS Billing 3.0, including national Peppol specifications such as EHF | `Version23` | `UBL` | yes | yes, invoice and credit note |
| Peppol PINT A-NZ, JP, SG, MY and AE | `Version23` | `UBL` | yes | yes, invoice and credit note |
| National CIUS of EN 16931: NLCIUS (Netherlands), CIUS-RO (Romania), CIUS-PT (Portugal); SRBDT (Serbia), HR-CIUS (Croatia), UBL only | `Version23` | `UBL`, `CII` | yes | yes, invoice and credit note |
| KSeF FA(3) (Poland) | any (ignored) | `KsefFa3` | yes | yes, invoice, self-billed invoice and correction (KOR) |
| FatturaPA 1.2.x (Italy), to public administrations (FPA12) and businesses (FPR12) | any (ignored) | `FatturaPA` | yes, the first invoice of a file | yes, invoice (TD01), prepayment (TD02), credit note (TD04) and debit note (TD05) |
| Facturae 3.2.2 (Spain), unsigned | any (ignored) | `Facturae` | yes, Facturae 3.2.x, the first invoice of a file | yes, invoice and corrective invoice (credit note, correction) |
| ISDOC 6.0.2 (Czechia), the XML document without ISDOCX package | any (ignored) | `Isdoc` | yes, ISDOC 6.0.x | yes, invoice, credit note and debit note |
| ebInterface 6.1 (Austria) | any (ignored) | `EbInterface` | yes, ebInterface 6.0 and 6.1 | yes, invoice, partial and advance payment invoice, self-billing, credit memo and subsequent debit |
| Finvoice 3.0 (Finland) | any (ignored) | `Finvoice` | yes, Finvoice 1.3 to 3.0 | yes, all invoice types (credit notes as INV02 with negative amounts) |
| OIOUBL 2.1 (Denmark) | any (ignored) | `OioUbl` | yes, OIOUBL 2.0 and 2.1 | yes, invoice, proforma, factored and del credere invoice and credit note |
| CFDI 4.0 (Mexico), written unsigned | any (ignored) | `Cfdi` | yes, CFDI 3.3 and 4.0, payment receipts (P, Pagos 2.0) | yes, invoice (I), credit note (E) and payment receipt (P) |
| NF-e 4.00 (Brazil), written unsigned | any (ignored) | `Nfe` | yes, NF-e 4.00 and nfeProc | yes, invoice, return (credit note) and complementary NF-e (debit note) |
| NFC-e 4.00 (Brazil, model 65), written unsigned | any (ignored) | `Nfce` | yes, read like NF-e | yes, sales to consumers, without QR code |
| DIAN invoice (Colombia, UBL 2.1 with the DIAN extensions), written unsigned | any (ignored) | `Dian` | yes, invoice and credit note | yes, invoice, export invoice and credit note |
| ZATCA invoice (Saudi Arabia, FATOORA UBL 2.1), written unsigned | any (ignored) | `Zatca` | yes, invoice, credit note and debit note | yes, standard and simplified invoice, credit note, debit note, prepayment and self-billed invoice |
| GST e-invoice (India, JSON schema INV-01 1.1), written before registration | any (ignored) | `IndiaGst` | yes | yes, invoice, credit note and debit note |
| ETA invoice (Egypt, JSON document type version 1.0), written unsigned | any (ignored) | `Eta` | yes, also from a submission | yes, invoice, credit note and debit note |
| UBL-TR invoice (Turkey, UBL-TR 1.2, e-Fatura and e-Arşiv), written unsigned | any (ignored) | `UblTr` | yes | yes, invoice and return (credit note) |
| MyInvois e-invoice (Malaysia, UBL 2.1 XML, document version 1.1), written unsigned | any (ignored) | `MyInvois` | yes, versions 1.0 and 1.1; refund notes are read as credit notes | yes, invoice, credit note and debit note, also self-billed |
| SUNAT e-invoice (Peru, UBL 2.1, customization 2.0), written unsigned | any (ignored) | `Sunat` | yes, factura, boleta de venta, credit and debit note | yes, factura, boleta de venta, credit and debit note |
| JoFotara e-invoice (Jordan, UBL 2.1, profile reporting:1.0) | any (ignored) | `JoFotara` | yes, income, general sales tax and special tax invoices and returns | yes, income, general sales tax and special tax invoices and returns |
| myDATA invoice (Greece, AADE InvoicesDoc v2.0.2) | any (ignored) | `MyData` | yes, also a RequestedDoc; the first invoice | yes, sales and service invoices, credit invoices and retail documents |
| NAV Online Számla invoice data (Hungary, InvoiceData 3.0) | any (ignored) | `NavOnlineInvoice` | yes, also simplified invoices and modifications; of a batch the first invoice | yes, invoices and, as modification documents, credit notes, debit notes and corrections |
| DTE (Chile, SII DTE_v10, without stamp and signature) | any (ignored) | `SiiDte` | yes, also the first document of an EnvioDTE; ISO-8859-1 and Windows-1252 | yes, factura (33), factura exenta (34), nota de débito (56), nota de crédito (61), boleta (39) and boleta exenta (41) |
| SRI comprobantes electrónicos (Ecuador: factura 1.1.0, nota de crédito 1.1.0, nota de débito 1.0.0) | any (ignored) | `SriEcuador` | yes, also inside an SRI autorizacion | yes, invoices, credit notes and debit notes, unsigned |
| Hacienda comprobantes electrónicos (Costa Rica, version 4.4) | any (ignored) | `HaciendaCR` | yes, factura, tiquete, nota de crédito and nota de débito | yes, the same, unsigned |
| CFE (Uruguay, DGI schemas 1.44) | any (ignored) | `CfeUruguay` | yes, e-Factura and e-Ticket with their notes, also the first of an EnvioCFE | yes, the same, unsigned |
| FEL DTE (Guatemala, SAT schema 0.2.1) | any (ignored) | `FelGuatemala` | yes, FACT, FPEQ, NCRE, NDEB and other DTEs, also certified | yes, FACT, FPEQ, NCRE and NDEB, unsigned and uncertified |
| e-CF (Dominican Republic, DGII 1.0) | any (ignored) | `EcfDominicanRepublic` | yes, types 31 to 34 | yes, the same, unsigned |
| SIFEN DE (Paraguay, version 150) | any (ignored) | `SifenParaguay` | yes, factura, nota de crédito and nota de débito, also signed | yes, the same, unsigned and without QR code |
| Factura electrónica (Panama, DGI version 1.00) | any (ignored) | `FePanama` | yes, factura de operación interna, credit and debit note, also signed | yes, the same, unsigned and without QR code |
| NFS-e Nacional (Brazil, DPS version 1.02) | any (ignored) | `Nfse` | yes, DPS 1.00 to 1.02 and authorized NFS-e, also signed | yes, DPS 1.02, unsigned |
| E-invoice (Taiwan, MIG 4.1) | any (ignored) | `MigTaiwan` | yes, F0401 and G0401 of MIG 4.0 and 4.1 | yes, F0401 for invoices and G0401 for credit notes |
| ESF (Kazakhstan, InvoiceV2) | any (ignored) | `EsfKazakhstan` | yes, the first InvoiceV2 of an import container | yes, ordinary and additional ESF (credit and debit notes) |
| VERI\*FACTU billing record (Spain) | any (ignored) | `Verifactu` | yes, the first record of issue (RegistroAlta) | yes, records of issue with the fingerprint; needs `InvoiceFormatOptions.Verifactu` |
| TicketBAI 1.2 (Spain, Basque Country), unsigned | any (ignored) | `TicketBai` | yes, invoices and corrective invoices | yes, invoices, credit and debit notes; needs `InvoiceFormatOptions.TicketBai` |
| eSLOG 2.0 (Slovenia), unsigned | any (ignored) | `Eslog` | yes, invoices, credit notes, prepayment and proforma invoices | yes, the same; a Slovenian buyer needs its tax number |
| TEIF 1.8.8 (Tunisia), unsigned | any (ignored) | `Teif` | yes, invoices and credit notes; also signed TEIF | yes, the same in TND; stamp duty as charge with tax type BOL |
| Thai e-Tax Invoice (ETDA 2.0), unsigned | any (ignored) | `ThaiETax` | yes, tax invoices (388, T02 to T04) and debit and credit notes | yes, tax invoices and debit and credit notes; the seller needs the TISI address codes |
| SIAT factura compra-venta (Bolivia), electronic unsigned or computerised | any (ignored) | `Siat` | yes, electronic and computerised | yes, with `SiatSettings` (CUFD, legend, user) |
| UN/EDIFACT INVOIC D.96A (EDI, also EANCOM on reading) | any (ignored) | `Edifact` | yes, the first INVOIC message of an interchange | yes, invoices, credit and debit notes in an interchange; `EdifactSettings` for its header |
| cXML InvoiceDetailRequest (procurement networks such as SAP Business Network) | any (ignored) | `Cxml` | yes, versions 1.2, line and header level | yes, version 1.2.069, invoices and line-level credit and debit memos; `CxmlSettings` for its header |
| CamInvoice (Cambodia, UBL 2.1) | any (ignored) | `CamInvoice` | yes, invoices, credit and debit notes | yes, invoices, credit and debit notes with VAT, specific, public lighting and accommodation tax |
| FBR Digital Invoicing (Pakistan, JSON) | any (ignored) | `FbrDi` | yes, sale invoices and debit notes | yes, sale invoices and debit notes (specification v1.12); `FbrDiSettings` for the sandbox scenario |
| DTE (El Salvador, JSON) | any (ignored) | `DteSv` | yes, factura, comprobante de crédito fiscal, notas de crédito and débito | yes, factura (v2), comprobante de crédito fiscal, notas de crédito and débito (v4); `DteSvSettings` for environment, establishment and point of sale |
| Tax invoice J1201016 and correction J1201216 (Ukraine, windows-1251) | any (ignored) | `PnUa` | yes, tax invoice and correction | yes, tax invoice incl. non-payer (02) and export (07), correction for credit and debit notes; `PnUaSettings` for tax office and signer |
| DBNAlliance Core Invoice and Credit Note (United States, UBL 2.3) | any (ignored) | `Dbna` | yes, invoice and credit note | yes, invoice and credit note with X12 units, payment means and tax types; `DbnaSettings` for the business process |
| Universal transfer document UPD 5.03 (Russia, windows-1251) | any (ignored) | `UpdRu` | yes, seller file СЧФ, СЧФДОП and ДОП | yes, СЧФДОП with OKEI units and OKSM countries; `UpdRuSettings` for exchange ids and signer; no adjustment document (УКД) |
| Other UBL 2.1 invoices and credit notes based on EN 16931 | – | `UBL` | yes | written as Peppol BIS or XRechnung UBL |
| Factur-X e-reporting (France) | `Version23` | `CII` | yes | yes |

`ZUGFeRDVersion.Version23` covers all ZUGFeRD 2.x / Factur-X 1.x releases, because they share the same XML namespaces. `InvoiceDescriptor.Load()` detects the version, syntax and profile of a file by itself.

Which format a country requires is listed under [formats by country](formats-by-country.md).

## Profiles

Which profile can be written with which version and syntax:

| `Profile` | Name in the standard | ZUGFeRD 1.0 | ZUGFeRD 2.0 | ZUGFeRD 2.x / Factur-X (CII) | UBL |
|---|---|:-:|:-:|:-:|:-:|
| `Minimum` | MINIMUM | – | yes | yes | – |
| `BasicWL` | BASIC WL | – | yes | yes | – |
| `Basic` | BASIC | yes | yes | yes | – |
| `Comfort` | EN 16931 (COMFORT in ZUGFeRD 1.0) | yes | yes | yes | – |
| `Extended` | EXTENDED | yes | yes | yes | – |
| `XRechnung` | XRECHNUNG (XRechnung 3.0) | – | – | yes | yes |
| `XRechnung1` | XRECHNUNG (XRechnung 1.2) | – | – | yes | – |
| `EReporting` | Factur-X e-reporting | – | – | yes | – |
| `Peppol` | Peppol BIS Billing 3.0 | – | – | – | yes |
| `PintAUNZ` | Peppol PINT A-NZ (Australia, New Zealand) | – | – | – | yes |
| `PintJP` | Peppol PINT JP (Japan) | – | – | – | yes |
| `PintSG` | Peppol PINT SG (Singapore) | – | – | – | yes |
| `PintMY` | Peppol PINT MY (Malaysia) | – | – | – | yes |
| `PintAE` | Peppol PINT AE (United Arab Emirates) | – | – | – | yes |
| `PintOM` | Peppol PINT OM (Oman) | – | – | – | yes |
| `NLCIUS` | NLCIUS (Netherlands) | – | – | yes | yes |
| `CIUSRO` | CIUS-RO (Romania, e-Factura) | – | – | yes | yes |
| `CIUSPT` | CIUS-PT (Portugal) | – | – | yes | yes |
| `SRBDT` | SRBDT (Serbia, SEF) | – | – | – | yes |
| `HRCIUS` | HR-CIUS 2025 (Croatia, Fiscalization 2.0) | – | – | – | yes |

Combinations marked with "–" throw an `UnsupportedException` when saving.

MINIMUM and BASIC WL contain no invoice lines and are not complete invoices under EN 16931; they only serve as booking aids. In Germany, B2B invoices have to use EN 16931 or a profile above it.

## PDF/A-3 (OpenEInvoice.Pdf)

`InvoicePdfProcessor` embeds the XML of any of the combinations above in a PDF/A-3 file and extracts it again. The exceptions are `Peppol`, the PINT profiles and the national CIUS profiles such as `NLCIUS`: these invoices are exchanged as plain XML, so saving one to a PDF throws an `UnsupportedException`. The embedded file is named `ZUGFeRD-invoice.xml` (ZUGFeRD 1.0), `zugferd-invoice.xml` (ZUGFeRD 2.0), `xrechnung.xml` (XRechnung profiles) or `factur-x.xml` (all other ZUGFeRD 2.x / Factur-X profiles).



# Support for ZUGFeRD 1.x, ZUGFeRD 2.x

In order to load ZUGFeRD files, you call `InvoiceDescriptor.Load()`, passing a file path like this:



```csharp

InvoiceDescriptor descriptor = InvoiceDescriptor.Load("zugferd.xml");

```



alternatively, you can pass an open stream object:



```csharp

Stream stream = new FileStream("zugferd.xml", FileMode.Open, FileAccess.Read);

InvoiceDescriptor descriptor = InvoiceDescriptor.Load(stream);

```



The library will automatically detect the ZUGFeRD version of the file and parse accordingly. It will automatically be chosen which XRechnung version to use depending on the current date.

The lifecycle of the stream is not influenced by the ZUGFeRD library, i.e. the library expects an open stream and will not close if after reading from it.



For saving ZUGFeRD files, use `InvoiceDescriptor.Save()`. Here, you can also pass a stream object:



```csharp

InvoiceDescriptor descriptor = InvoiceDescriptor.CreateInvoice(......);



// fill attributes and structures



FileStream stream = new FileStream(filename, FileMode.Create, FileAccess.Write);

descriptor.Save(stream, ZUGFeRDVersion.Version1, Profile.Basic);

stream.Flush();

stream.Close();            

```



As you see, the library does not influence the lifecycle of the stream, i.e. it is not automatically closed by the library. Just as opening the stream, flushing and closing is the duty of the calling function.



Alternatively, you can pass a file path:



```csharp

InvoiceDescriptor descriptor = InvoiceDescriptor.CreateInvoice(......);



// fill attributes and structures



descriptor.Save("zugferd.xml", ZUGFeRDVersion.Version1, Profile.Basic);          

```



Optionally, you can pass the ZUGFeRD version to use. Currently, the default version is 1.x, e.g.:



```csharp

InvoiceDescriptor descriptor = InvoiceDescriptor.CreateInvoice(......);



// fill attributes and structures





descriptor.Save("zugferd-v1.xml", ZUGFeRDVersion.Version1, Profile.Basic); // save as version 1.x

descriptor.Save("zugferd-v20.xml", ZUGFeRDVersion.Version20, Profile.Basic); // save as version 2.0

descriptor.Save("zugferd-v23.xml", ZUGFeRDVersion.Version23, Profile.Basic); // save as version 2.3

```



For reading and writing XRechnung invoices, please see below.



# Support for XRechnung

In general, creating XRechnung files is straight forward and just like creating any other ZUGFeRD version and profile:



```csharp

descriptor.Save("xrechnung.xml", ZUGFeRDVersion.Version23, Profile.XRechnung);

```



This will save the invoice as XRechnung 3.0.x (currently 3.0.2).



Make sure to also add a business process which is required starting with XRechnung 3.0:



```csharp

desc.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";

```



Furthermore, XRechnung comes with some special features. One of these features is the ability to embed binary files as attachments to the `xrechnung.xml` document:



```csharp

InvoiceDescriptor desc = _createInvoice();

byte[] data = System.IO.File.ReadAllBytes("my-calculation.xlsx");

desc.AddAdditionalReferencedDocument(

&#x20;   id: "calculation-sheet",

&#x20;   typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,

&#x20;   name: "Calculation as the basis for the invoice",

&#x20;   attachmentBinaryObject: data,

&#x20;   filename: "my-calculation.xlsx");



desc.Save("xrechnung.xml", ZUGFeRDVersion.Version23, Profile.XRechnung);            

```



The resulting `xrechnung.xml` file will then contain the calculation file content. As this is not standardized, the decision was to encode the attachments in base64.

Please note that there are only few mime-types supported by the XRechnung standard. The supported mime-types are defined in BG-24 and BT-125. At the time of writing this tutorial, those are also listed in the discussion you find over here: https://projekte.kosit.org/xrechnung/xrechnung/-/issues/59



- application/pdf

- image/png

- image/jpeg

- text/csv

- application/vnd.openxmlformats-officedocument.spreadsheetml.sheet

- application/vnd.oasis.opendocument.spreadsheet

- application/xml



# Support for E-Reporting

For french companies, a dedicated profile exists called E-Reporting. This profile is implemented on top of XRechnung/ Factur-X. It is used when transactions are done to customers who don't make use of VAT. One example are private customers (in B2C scenarios). The other example is when selling to entities beyond France.

More information can be found here: https://www.impots.gouv.fr/professionnel/je-passe-la-facturation-electronique (French)

And here: https://www.gtai.de/de/trade/frankreich/recht/digitale-rechnung-und-umsatzmeldung-2007618 (german)



Thanks to [@Athilla](https://github.com/Athilla), this profile is also supported by OpenEInvoice.



The information that is written into the invoice descriptor is identical to standard XRechnung/ Factur-X invoices, you just need to adjust the profile:



```csharp

descriptor.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.EReporting);

```



This information needs to be sent to the tax authorities. Different due dates apply for implementation for different sizes of companies.



# Saving with a version and profile

`ZUGFeRDVersion.Version23` stands for all ZUGFeRD 2.x / Factur-X 1.x releases, which share the same XML namespaces. The output is validated against the schemas of the current release, ZUGFeRD 2.6 / Factur-X 1.10 (valid from 4 January 2027). Elements that were added in ZUGFeRD 2.5 and 2.6 are only written in the EXTENDED profile, e.g. prices and allowances including VAT, old/new prices (`TradeLineItem.AdditionalGrossPrices`, `AdditionalNetPrices`), the effective net price, the manufacturer of an item, a different seller per line (`TradeLineItem.ItemSeller`), references to preceding invoices per line (`TradeLineItem.AddInvoiceReferencedDocument()`), non-VAT taxes as charges (`TradeCharge.NonVATTaxCode`), coded item attributes (`ApplicableProductCharacteristic.TypeCode` and `TypeCodeListID`), charges collected on behalf of a third party (`InvoiceDescriptor.AddFinancialAdjustment()`) and the debtor's BIC and account name.



Please note that version 1 implementation of the library is not strict, i.e. it will output all information available into the invoice xml, regardless of the profiles that is used. Reading various files with different profiles will generate the correct output.



If you want to write the invoice xml with a certain ZUGFeRD version and a certain profile, make sure to use the parameters of the Save method:



```csharp

descriptor.Save("zugferd-v1.xml", ZUGFeRDVersion.Version1, Profile.Basic); // save as version 1.x, profile Basic

descriptor.Save("zugferd-v20.xml", ZUGFeRDVersion.Version20, Profile.Basic); // save as version 2.0, profile Basic

descriptor.Save("zugferd-v23.xml", ZUGFeRDVersion.Version23, Profile.Basic); // save as version 2.3, profile Basic

descriptor.Save("zugferd-v23-xrechnung.xml", ZUGFeRDVersion.Version23, Profile.XRechnung); // save as version 2.3, profile XRechnung

```

