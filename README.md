# OpenEInvoice

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/w8tcha/OpenEInvoice/master/docs/images/openeinvoice-banner-dark.png">
  <img alt="OpenEInvoice" src="https://raw.githubusercontent.com/w8tcha/OpenEInvoice/master/docs/images/openeinvoice-banner-light.png" width="640">
</picture>

[![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice)
[![Downloads](https://img.shields.io/nuget/dt/OpenEInvoice.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice)
[![Release](https://github.com/w8tcha/OpenEInvoice/actions/workflows/release.yml/badge.svg)](https://github.com/w8tcha/OpenEInvoice/actions/workflows/release.yml)
[![build dotnet](https://github.com/w8tcha/OpenEInvoice/actions/workflows/dotnet.yml/badge.svg)](https://github.com/w8tcha/OpenEInvoice/actions/workflows/dotnet.yml)
[![Documentation](https://img.shields.io/badge/docs-w8tcha.github.io-blue)](https://w8tcha.github.io/OpenEInvoice/)
[![License](https://img.shields.io/badge/license-Apache%202.0-blue)](https://github.com/w8tcha/OpenEInvoice/blob/master/LICENSE.txt)

OpenEInvoice is an open-source .NET library for reading and writing electronic invoices: ZUGFeRD, Factur-X and XRechnung as CII or UBL XML or embedded in PDF/A-3, Peppol, and the national e-invoice formats of more than 50 countries. One object model, `InvoiceDescriptor`, is written to every format, and reading detects the format by itself.

OpenEInvoice is a community-maintained fork of [ZUGFeRD-csharp](https://github.com/stephanstapel/ZUGFeRD-csharp) by Stephan Stapel and is not affiliated with STwo Industries GmbH. Coming from ZUGFeRD-csharp? See [Migrating from ZUGFeRD-csharp](https://w8tcha.github.io/OpenEInvoice/articles/migration.html).

## Features

- **ZUGFeRD / Factur-X / XRechnung:** ZUGFeRD 1.0, 2.0 and 2.x / Factur-X 1.x (current: ZUGFeRD 2.6 / Factur-X 1.10) with the profiles MINIMUM, BASIC WL, BASIC, EN 16931, EXTENDED and XRECHNUNG; XRechnung 1.2 to 3.0.x in CII and UBL.
- **Peppol and EN 16931 variants:** Peppol BIS Billing 3.0, Peppol PINT (A-NZ, JP, SG, MY, AE, OM), NLCIUS, CIUS-RO, CIUS-PT, SRBDT, HR-CIUS.
- **National formats:**
  - Europe: KSeF FA(3), FatturaPA, Facturae, VERI\*FACTU, TicketBAI, ISDOC, ebInterface, Finvoice, OIOUBL, myDATA, NAV Online Számla, eSLOG.
  - Americas: CFDI 4.0 (including payment complement), NF-e, NFC-e, NFS-e, DIAN, SUNAT, SII DTE, SRI, Hacienda Costa Rica, CFE Uruguay, FEL Guatemala, e-CF, SIFEN, FE Panama, SIAT, DTE El Salvador, DBNAlliance.
  - Asia, Middle East and Africa: ZATCA, GST e-invoice (India), ETA (Egypt), UBL-TR, MyInvois, JoFotara, Taiwan MIG, ESF Kazakhstan, e-Tax (Thailand), TEIF (Tunisia), CamInvoice, FBR Digital Invoicing, tax invoice of Ukraine, UPD (Russia).
- **EDI:** UN/EDIFACT INVOIC D.96A and cXML.
- **Checks:** saving checks the data the chosen profile or format requires and rejects unknown codes, so invalid data fails early instead of producing a rejected invoice; `InvoiceValidator.Validate()` also checks the calculation rules of EN 16931.
- **Validation:** `OpenEInvoice.Validator` checks XML files and ZUGFeRD / Factur-X PDFs against the official schemas and Schematron rules of EN 16931, XRechnung, Peppol BIS Billing 3.0 and the Factur-X profiles (.NET Framework 4.6.2+, .NET 10+). `PdfAValidator` checks the PDF/A-3 conformance of hybrid PDFs, with built-in checks and optionally veraPDF.
- **Add-ons:** hybrid PDF/A-3 invoices, a PDF view of any invoice, also as complete ZUGFeRD PDF from an XRechnung, PAdES signatures (`OpenEInvoice.Pdf`), and Excel export with calculation checks (`OpenEInvoice.Excel`).

OpenEInvoice writes and reads the documents and signs PDFs (PAdES). The signatures national formats require in the XML (e.g. XAdES), QR codes and the submission to government platforms are not part of it. [Formats by country](https://w8tcha.github.io/OpenEInvoice/articles/formats-by-country.html) lists which format each country requires and how far it is supported.

## Comparison

ZUGFeRD-csharp, the library OpenEInvoice continues, was archived with release 18.0.1; its author now sells [FactoorSharp](https://www.factoorsharp.de/en/Home/Index) as commercial successor. In short (FactoorSharp as stated on its website on 15 December 2026):

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| License | Apache-2.0, free | Apache-2.0, free | Commercial subscription, from 399 EUR per year |
| Maintenance | Maintained | Archived since 30 November 2026 | During the subscription |
| ZUGFeRD / Factur-X | 1.0 to 2.6 / Factur-X 1.10 | 1.0 to 2.3 | 2.0, 2.4, 2.5 / Factur-X 1.09 |
| XRechnung (CII and UBL) | Yes | Yes | Yes |
| Peppol BIS Billing 3.0 | Yes | No | Yes |
| National formats of more than 50 countries | Read and write | No | Validation of Facturae, FatturaPA, ebInterface |
| Hybrid PDF/A-3 invoices | Yes, built-in PDF engine | Yes, PDFsharp-extended | Yes |
| Render an invoice | PDF | HTML | PDF or HTML |
| Digital PDF signature | Yes, PAdES B-B | No | Yes, PAdES |
| Validation against the official Schematron rules | Yes, offline | No | Yes, offline and online |
| Excel export | Yes | Not on NuGet | Not stated |
| .NET | .NET Standard 2.0 and 2.1, .NET Framework 4.8, .NET 10, .NET 11 | .NET Standard 2.0 and 2.1, .NET Framework 4.6.1 and 4.8, .NET 8 | .NET 6+, .NET Framework 4.6 and 4.8 |

The [full comparison](https://w8tcha.github.io/OpenEInvoice/articles/comparison.html) lists all features with sources.

## Installation

| Package | Version | Downloads | Content |
|---|---|---|---|
| [OpenEInvoice](https://www.nuget.org/packages/OpenEInvoice) | [![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice) | [![Downloads](https://img.shields.io/nuget/dt/OpenEInvoice.svg?style=flat)](https://www.nuget.org/packages/OpenEInvoice) | Reading and writing invoices |
| [OpenEInvoice.Pdf](https://www.nuget.org/packages/OpenEInvoice.Pdf) | [![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.Pdf.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice.Pdf) | [![Downloads](https://img.shields.io/nuget/dt/OpenEInvoice.Pdf.svg?style=flat)](https://www.nuget.org/packages/OpenEInvoice.Pdf) | Hybrid PDF/A-3 invoices (ZUGFeRD / Factur-X), PDF rendering of an invoice |
| [OpenEInvoice.Validator](https://www.nuget.org/packages/OpenEInvoice.Validator) | [![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.Validator.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice.Validator) | [![Downloads](https://img.shields.io/nuget/dt/OpenEInvoice.Validator.svg?style=flat)](https://www.nuget.org/packages/OpenEInvoice.Validator) | Validation against the official schemas and Schematron rules (.NET Framework 4.6.2+, .NET 10+) |
| [OpenEInvoice.Excel](https://www.nuget.org/packages/OpenEInvoice.Excel) | [![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.Excel.svg?style=flat&logo=nuget)](https://www.nuget.org/packages/OpenEInvoice.Excel) | [![Downloads](https://img.shields.io/nuget/dt/OpenEInvoice.Excel.svg?style=flat)](https://www.nuget.org/packages/OpenEInvoice.Excel) | Export of an invoice to an Excel workbook |

```
dotnet add package OpenEInvoice
dotnet add package OpenEInvoice.Pdf         # only for hybrid PDF invoices and PDF rendering
dotnet add package OpenEInvoice.Validator   # only for validation against the official rules (.NET Framework 4.6.2+, .NET 10+)
dotnet add package OpenEInvoice.Excel       # only for the Excel export
```

The library targets .NET Standard 2.0 and 2.1, .NET Framework 4.8, .NET 10 and .NET 11.

## Quick start

```csharp
using OpenEInvoice;

var desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 12), CurrencyCodes.EUR);
desc.SetSeller("Lieferant GmbH", "80333", "München", "Lieferantenstraße 20", CountryCodes.DE);
desc.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
desc.SetSellerElectronicAddress("DE123456789", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
desc.SetBuyer("Kunden AG", "69876", "Frankfurt", "Kundenstraße 15", CountryCodes.DE);
desc.SetBuyerElectronicAddress("DE234567890", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
desc.ReferenceOrderNo = "PO-2026-17";
desc.AddTradeLineItem("Trennblätter A4", 9.90m, QuantityCodes.H87, billedQuantity: 20m,
    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
desc.AddApplicableTradeTax(198.00m, 19m, 37.62m, TaxTypes.VAT, TaxCategoryCodes.S);
desc.SetTotals(lineTotalAmount: 198.00m, taxBasisAmount: 198.00m, taxTotalAmount: 37.62m,
    grandTotalAmount: 235.62m, duePayableAmount: 235.62m);
desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
desc.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001");

// ZUGFeRD / Factur-X (EN 16931) as CII
desc.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);

// the same invoice as Peppol BIS Billing 3.0 (UBL)
desc.Save("peppol.xml", ZUGFeRDVersion.Version23, Profile.Peppol, ZUGFeRDFormats.UBL);

// reading detects the format
var invoice = InvoiceDescriptor.Load("factur-x.xml");
Console.WriteLine($"{invoice.InvoiceNo}: {invoice.GrandTotalAmount} {invoice.Currency}");
```

To embed the invoice into the PDF of the invoice as hybrid ZUGFeRD / Factur-X invoice:

```csharp
using OpenEInvoice.Pdf;

InvoicePdfProcessor.SaveToPdf("invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort,
    ZUGFeRDFormats.CII, "invoice-visual.pdf", desc);
```

## Documentation

The guide and the API reference are published at **https://w8tcha.github.io/OpenEInvoice/**:

- [Getting started](https://w8tcha.github.io/OpenEInvoice/articles/getting-started.html): create, save and load an invoice
- [Migrating from ZUGFeRD-csharp](https://w8tcha.github.io/OpenEInvoice/articles/migration.html)
- [Comparison with ZUGFeRD-csharp and FactoorSharp](https://w8tcha.github.io/OpenEInvoice/articles/comparison.html)
- [Profiles and formats](https://w8tcha.github.io/OpenEInvoice/articles/profiles-and-formats.html): which versions, profiles and formats can be read and written
- [Formats by country](https://w8tcha.github.io/OpenEInvoice/articles/formats-by-country.html): the format each country requires, with an example for each supported one
- [Working with ZUGFeRD PDF files](https://w8tcha.github.io/OpenEInvoice/articles/pdf-invoices.html): create and read hybrid PDF/A-3 invoices, render an invoice as PDF
- [Validating invoices](https://w8tcha.github.io/OpenEInvoice/articles/validation.html): check XML and PDF invoices against the official rules
- [Excel export](https://w8tcha.github.io/OpenEInvoice/articles/excel-export.html): convert an invoice into a workbook that recalculates the totals
- [ZUGFeRD details](https://w8tcha.github.io/OpenEInvoice/articles/zugferd-details.html)
- [API reference](https://w8tcha.github.io/OpenEInvoice/api/OpenEInvoice.html)

## Building from source

The repository needs the .NET 11 SDK.

```
dotnet build OpenEInvoice.slnx
dotnet test OpenEInvoice.slnx
```

| Folder | Content |
|---|---|
| `src/` | The libraries `OpenEInvoice`, `OpenEInvoice.Pdf`, `OpenEInvoice.Excel` and `OpenEInvoice.Validator` |
| `tests/` | The unit tests |
| `samples/` | Console program: Excel conversion |
| `demodata/` | Sample invoices used by the tests |
| `documentation/` | Official schemas and specifications the tests validate against |
| `docs/` | The documentation site (docfx) |

Bug reports and pull requests are welcome on [GitHub](https://github.com/w8tcha/OpenEInvoice/issues).

## License

OpenEInvoice is licensed under the [Apache License 2.0](https://github.com/w8tcha/OpenEInvoice/blob/master/LICENSE.txt). It is based on ZUGFeRD-csharp by Stephan Stapel, also licensed under the Apache License 2.0.
