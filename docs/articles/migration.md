# Migrating from ZUGFeRD-csharp

OpenEInvoice is a community-maintained fork of [ZUGFeRD-csharp](https://github.com/stephanstapel/ZUGFeRD-csharp) by Stephan Stapel. It continues from release 18.0.1, the last release before the maintenance of ZUGFeRD-csharp ended on 30 November 2026. As a new set of packages, OpenEInvoice starts its own version numbering: OpenEInvoice 1.0.0 is based on ZUGFeRD-csharp 18.0.1. OpenEInvoice is not affiliated with STwo Industries GmbH.

The object model, the class names and almost all method names are unchanged, so most applications migrate by replacing the packages and the namespaces. The few API and behaviour changes are listed below; check them before you switch.

## 1. Replace the packages

| ZUGFeRD-csharp | OpenEInvoice | Content |
|---|---|---|
| `ZUGFeRD-csharp` | `OpenEInvoice` | Reading and writing invoices |
| `ZUGFeRD.PDF-csharp` | `OpenEInvoice.Pdf` | Hybrid PDF/A-3 invoices (ZUGFeRD / Factur-X) |
| ZUGFeRD.Excel | `OpenEInvoice.Excel` | Conversion of an invoice to an Excel workbook |
| ZUGFeRD.Render | none | The HTML rendering is replaced by `InvoicePdfRenderer` in `OpenEInvoice.Pdf`, which renders an invoice as PDF |

```
dotnet remove package ZUGFeRD-csharp
dotnet remove package ZUGFeRD.PDF-csharp
dotnet add package OpenEInvoice
dotnet add package OpenEInvoice.Pdf
```

The assemblies are renamed accordingly (`s2industries.ZUGFeRD.dll` becomes `OpenEInvoice.dll`, `s2industries.ZUGFeRD.PDF.dll` becomes `OpenEInvoice.Pdf.dll`, and so on). Update binding redirects, configuration files and code that loads the assemblies or their types by name.

## 2. Replace the namespaces

| ZUGFeRD-csharp | OpenEInvoice |
|---|---|
| `s2industries.ZUGFeRD` | `OpenEInvoice` |
| `s2industries.ZUGFeRD.PDF` | `OpenEInvoice.Pdf` |
| `s2industries.ZUGFeRD.Excel` | `OpenEInvoice.Excel` |

A search and replace of `s2industries.ZUGFeRD.PDF` with `OpenEInvoice.Pdf`, then of `s2industries.ZUGFeRD` with `OpenEInvoice`, covers the `using` directives and fully qualified names. The type names themselves stay the same: `InvoiceDescriptor`, `ZUGFeRDVersion`, `Profile`, `ZUGFeRDFormats`, `InvoicePdfProcessor` and all code lists keep their names and values.

## 3. Check the target framework

| Library | ZUGFeRD-csharp 18.0.1 | OpenEInvoice 1.0.0 |
|---|---|---|
| OpenEInvoice | .NET Standard 2.0 and 2.1, .NET Framework 4.6.1 and 4.8, .NET 8 | .NET Standard 2.0 and 2.1, .NET Framework 4.8, .NET 10, .NET 11 |
| OpenEInvoice.Pdf | .NET Standard 2.0 and 2.1, .NET Framework 4.6.2 and 4.8, .NET 8 | .NET Standard 2.0 and 2.1, .NET Framework 4.6.2 and 4.8, .NET 10, .NET 11 |
| OpenEInvoice.Excel | .NET Standard 2.0 | .NET Standard 2.0 |
| OpenEInvoice.Validator | (new) | .NET Framework 4.6.2 and 4.8, .NET 10, .NET 11 |

Applications on .NET 8 or 9 use the .NET Standard 2.1 build and applications on .NET Framework 4.6.1 to 4.7.2 the .NET Standard 2.0 build; .NET Framework 4.8 is recommended.

## 4. Adapt the changed API

These changes either fail to compile, so the compiler points to them, or are marked as silent below:

- **`AddTradeeCharge()`** (misspelt) is removed. Call `AddTradeCharge()` with the same arguments.
- **`AddTradeLineCommentItem(lineID, comment, name, sellerAssignedID)`**, the overload with an explicit line id, is now **`AddTradeLineCommentItemWithLineID()`**. With all four arguments the old call no longer compiles. **Silent:** with two or three arguments it still compiles, but against `AddTradeLineCommentItem(comment, name, sellerAssignedID)`, so the line id becomes the comment and the comment the name. Search for every call of `AddTradeLineCommentItem` with more than one argument.
- **`new LegalOrganization(...)`** requires the scheme of the id as first argument; pass `null` if there is none. The parameterless constructor is unchanged.
- **`ExcelCell`** (OpenEInvoice.Excel) takes a ClosedXML `IXLWorksheet` instead of an EPPlus `ExcelWorksheet`: OpenEInvoice.Excel uses ClosedXML (MIT license) instead of EPPlus, which needs a commercial or non-commercial license setting. `InvoiceConverter.ToExcel()` is unchanged.
- **`FontInfoProvider`** (OpenEInvoice.Pdf) is internal; it had no public members.
- Several `Add...()` methods return the object they add instead of `void`, e.g. `AddTradeAllowance()`, `AddTradeCharge()`, `AddLogisticsServiceCharge()` and `AddDebitorFinancialAccount()`. Existing calls compile unchanged.

## 5. Check the changed behaviour

These changes compile without errors but can change the result:

- **Reading from a stream starts at its current position.** ZUGFeRD-csharp rewound the stream to position 0 in `InvoiceDescriptor.Load(Stream)` and `GetVersion(Stream)`; OpenEInvoice reads from where the stream stands, so an invoice can be read from the middle of a stream. Set `stream.Position = 0` before loading a stream you have read from or written to. `Save()` already resets the stream to the position it had before writing, so loading directly after saving works.
- **`Save(Stream)` validates the invoice** like `Save(string)`: data that does not fit the profile throws an exception (e.g. `MissingDataException`) instead of producing an invalid file.
- **Unknown codes are read as `Unknown`.** A document with a currency, invoice type or tax scheme that is not in the code lists is read as `CurrencyCodes.Unknown`, `InvoiceType.Unknown`, `TaxRegistrationSchemeID.Unknown` (or `null` for optional codes). Saving an invoice with an unknown type or currency throws.
- **ZUGFeRD 2.0:** the invoicer party (`InvoicerTradeParty`) is still read but no longer written. The profiles Minimum and Basic WL only allow the type 751; the validation reports other types instead of changing them.
- **Hybrid PDFs declare PDF/A-3b** (`pdfaid:conformance` B instead of A), because the PDF is not tagged and so does not meet level A.

## 6. What is new

Beyond ZUGFeRD, Factur-X and XRechnung, OpenEInvoice writes and reads many national formats, such as Peppol BIS Billing and PINT, FatturaPA, KSeF, CFDI and NF-e. They are written with the same `Save()` call and a further `ZUGFeRDFormats` value, and `InvoiceDescriptor.Load()` recognises them when reading; see [Profiles and formats](profiles-and-formats.md) and [Formats by country](formats-by-country.md).
