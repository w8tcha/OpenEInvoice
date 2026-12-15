# Comparison with ZUGFeRD-csharp and FactoorSharp

OpenEInvoice continues the open-source library [ZUGFeRD-csharp](https://github.com/stephanstapel/ZUGFeRD-csharp), whose maintenance ended on 30 November 2026 with release 18.0.1. Its author now offers the commercial library [FactoorSharp](https://www.factoorsharp.de/en/Home/Index) as successor. This page compares the three.

The ZUGFeRD-csharp column describes release 18.0.1. The FactoorSharp column only repeats what the vendor's website states (version 21.1, read on 15 December 2026); "not stated" means the website does not say, not that the feature is missing. The vendor's pages are linked in [Sources](#sources). If something is outdated or wrong, please [open an issue](https://github.com/w8tcha/OpenEInvoice/issues).

## License and support

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| License | Apache-2.0, free | Apache-2.0, free | Commercial subscription per company: 399 to 1,099 EUR per year plus VAT, by company size |
| Maintenance | Maintained | Ended on 30 November 2026, repository archived | Updates during the subscription |
| Support | Community, [GitHub issues](https://github.com/w8tcha/OpenEInvoice/issues) | None | Technical support during the subscription, consulting on request |
| Use after the subscription | (no subscription) | (no subscription) | Last version may still be used, without updates |
| Licence check | None | None | The library contacts the vendor's server to check the licence key |
| Source code | Open | Open | Not stated |

## Platforms

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| Core library | .NET Standard 2.0 and 2.1, .NET Framework 4.8, .NET 10, .NET 11 | .NET Standard 2.0 and 2.1, .NET Framework 4.6.1 and 4.8, .NET 8 | .NET 6 and later, .NET Framework 4.6 and 4.8 |
| PDF library | Built-in PDF engine, no third-party PDF library | PDFsharp-extended 1.3.0 | Not stated |

## Formats

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| ZUGFeRD / Factur-X | 1.0, 2.0, 2.1 to 2.6 / Factur-X 1.0 to 1.10 | 1.0, 2.0, 2.1 to 2.3 | 2.0, 2.4 (Factur-X 1.08), 2.5 (Factur-X 1.09); 2.3 no longer offered |
| Profiles | MINIMUM, BASIC WL, BASIC, EN 16931, EXTENDED, XRECHNUNG | MINIMUM, BASIC WL, BASIC, EN 16931, EXTENDED, XRECHNUNG | MINIMUM, BASIC WL, EN 16931, EXTENDED, XRECHNUNG (BASIC not named) |
| XRechnung | 1.2 to 3.0.x, CII and UBL | CII and UBL | "All versions", CII and UBL |
| Peppol BIS Billing 3.0 | Read and write | No | Read and write |
| Peppol PINT and EN 16931 CIUS (NLCIUS, CIUS-RO, CIUS-PT, SRBDT, HR-CIUS) | Read and write | No | Not stated |
| National formats outside the EN 16931 family | Read and write, more than 50 countries, e.g. KSeF, FatturaPA, Facturae, CFDI, NF-e, ZATCA, see [Formats by country](formats-by-country.md) | No | Validation of Facturae, FatturaPA and ebInterface; creation not stated |
| UN/EDIFACT INVOIC and cXML | Read and write | No | Not stated |
| Peppol network transport (AS4, SMP) | No | No | No |

## PDF

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| Embed the XML into a PDF/A-3 (hybrid invoice) | Yes | Yes | Yes |
| Read the XML from a hybrid PDF | Yes | Yes | Yes |
| Render an invoice | PDF, German or English; also a complete ZUGFeRD PDF from XML only, e.g. from an XRechnung | HTML (ZUGFeRD.Render) | PDF or HTML, German, English or French |
| Keep the tags of a tagged source PDF, repair damaged PDFs | Yes | No | Not stated |
| Digital signature (PAdES) | Yes, baseline B-B, invisible, as incremental update; checking intact signatures | No | Yes |
| Extract text, merge, split PDFs | No | No | Yes |

## Validation

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| Checks while saving | Required data of the profile or format, unknown codes | Partly | Not stated |
| Calculation rules of EN 16931 | Yes | Yes | Yes |
| Official schemas and Schematron rules | Yes, offline: EN 16931, XRechnung, Peppol BIS Billing 3.0, Factur-X profiles, with KoSIT scenarios (`OpenEInvoice.Validator`); the Factur-X rules are downloaded from FeRD or FNFE after a free registration | No | Yes, offline checks; extended online validation (Mustang, veraPDF, Valitool) with a yearly quota, more as paid add-on |
| PDF/A-3 conformance | Built-in checks, optionally veraPDF (`PdfAValidator`) | No | PDF/A analysis; veraPDF in the online validation |
| Validation report | Findings with rule id, message and location | List of messages | HTML report, KoSIT-style grading |

## Other

| | OpenEInvoice | ZUGFeRD-csharp 18.0.1 | FactoorSharp |
|---|---|---|---|
| Excel export | Yes, with calculation checks (`OpenEInvoice.Excel`, ClosedXML) | Source only, not on NuGet (EPPlus, needs a licence setting) | Not stated |
| Migration from ZUGFeRD-csharp | Rename the packages and namespaces, type names stay, see [Migrating from ZUGFeRD-csharp](migration.md) | | Renamed types, e.g. `FacturXInvoice` instead of `InvoiceDescriptor`, and a licence key |

## Sources

FactoorSharp, read on 15 December 2026:

- [Home page](https://www.factoorsharp.de/en/Home/Index): features, prices, FAQ
- [Versions](https://www.factoorsharp.de/en/Home/Versions): release notes up to version 21.1
- [Migration from ZUGFeRD-csharp](https://www.factoorsharp.de/en/Home/Migration): supported versions and target frameworks, renamed types
- [Getting started](https://www.factoorsharp.de/en/Home/GettingStarted): target frameworks
- [Peppol](https://www.factoorsharp.de/en/Home/PeppolDotNet): Peppol BIS Billing 3.0 scope
- [Licence terms](https://www.factoorsharp.de/en/License/Index): subscription, licence check

ZUGFeRD-csharp 18.0.1: the [archived repository](https://github.com/stephanstapel/ZUGFeRD-csharp) and its NuGet packages.

OpenEInvoice is not affiliated with STwo Industries GmbH, the provider of FactoorSharp.
