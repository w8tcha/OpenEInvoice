---
_layout: landing
---

<h1 class="visually-hidden">OpenEInvoice</h1>

<img class="oei-banner oei-banner-light" src="images/openeinvoice-banner-light.png" alt="OpenEInvoice">
<img class="oei-banner oei-banner-dark" src="images/openeinvoice-banner-dark.png" alt="OpenEInvoice">

OpenEInvoice is a .NET library for reading and writing electronic invoices in the
formats ZUGFeRD, Factur-X and XRechnung, as CII or UBL XML or embedded in PDF/A-3 files.

- **Formats:** ZUGFeRD 1.0, 2.0 and 2.x / Factur-X 1.x (current: ZUGFeRD 2.6 / Factur-X 1.10), XRechnung 1.2 to 3.0.x (current: 3.0.2) in CII and XRechnung 3.0.x in UBL, Peppol BIS Billing 3.0 and Peppol PINT A-NZ, JP, SG, MY, AE and OM (UBL), NLCIUS, CIUS-RO and CIUS-PT (UBL and CII), SRBDT and HR-CIUS (UBL), KSeF FA(3) (Poland), FatturaPA (Italy), Facturae (Spain), ISDOC (Czechia), ebInterface (Austria), Finvoice (Finland), OIOUBL (Denmark), CFDI (Mexico), NF-e and NFC-e (Brazil), DIAN (Colombia), ZATCA (Saudi Arabia), GST e-invoice (India, JSON), ETA (Egypt, JSON), UBL-TR (Turkey), MyInvois (Malaysia), SUNAT (Peru), JoFotara (Jordan), myDATA (Greece), NAV Online Számla (Hungary), DTE and boleta (Chile), SRI comprobantes (Ecuador), Hacienda comprobantes (Costa Rica), CFE (Uruguay), FEL (Guatemala), e-CF (Dominican Republic), SIFEN (Paraguay), Factura electrónica (Panama), NFS-e Nacional (Brazil), MIG e-invoice (Taiwan), ESF (Kazakhstan), VERI\*FACTU (Spain), TicketBAI (Basque Country), eSLOG 2.0 (Slovenia), TEIF (Tunisia), e-Tax Invoice (Thailand), SIAT (Bolivia), CamInvoice (Cambodia), FBR Digital Invoicing (Pakistan, JSON), DTE (El Salvador, JSON), tax invoice J1201016 (Ukraine), DBNAlliance Core Invoice (United States), Russian universal transfer document UPD 5.03, UN/EDIFACT INVOIC D.96A (EDI), cXML (procurement networks), Factur-X e-reporting
- **Profiles:** MINIMUM, BASIC WL, BASIC, EN 16931 (COMFORT), EXTENDED, XRECHNUNG, PEPPOL, PINT, NLCIUS, CIUS-RO, CIUS-PT, SRBDT, HR-CIUS, see [supported formats and profiles](articles/profiles-and-formats.md) for which combinations can be read and written
- **Packages:** `OpenEInvoice` (XML), `OpenEInvoice.Pdf` (PDF/A-3 embedding and extraction, PDF rendering of an invoice), `OpenEInvoice.Excel` (export to Excel), `OpenEInvoice.Validator` (validation)

## Where to start

- [Getting started](articles/getting-started.md): create, save and load an invoice
- [Migrating from ZUGFeRD-csharp](articles/migration.md): switch an application from ZUGFeRD-csharp 18.x
- [Comparison with ZUGFeRD-csharp and FactoorSharp](articles/comparison.md): features, platforms and license side by side
- [Profiles and formats](articles/profiles-and-formats.md): choose the version, profile and syntax
- [Formats by country](articles/formats-by-country.md): which format each country requires, and whether OpenEInvoice supports it
- [Working with ZUGFeRD PDF files](articles/pdf-invoices.md): hybrid PDF/A-3 invoices and PDF rendering (`OpenEInvoice.Pdf`)
- [Validating invoices](articles/validation.md): the official schemas and Schematron rules (`OpenEInvoice.Validator`)
- [Excel export](articles/excel-export.md): a workbook that recalculates the totals (`OpenEInvoice.Excel`)
- [API reference](api/OpenEInvoice.yml): all public types and members

## Quick example

```csharp
var desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 1), CurrencyCodes.EUR);
// ... seller, buyer, line items, taxes and totals ...
desc.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);

var loaded = InvoiceDescriptor.Load("factur-x.xml");
```

OpenEInvoice is licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
