# OpenEInvoice.Validator

![OpenEInvoice](https://raw.githubusercontent.com/w8tcha/OpenEInvoice/master/docs/images/openeinvoice-banner-light.png)

Validation for [OpenEInvoice](https://www.nuget.org/packages/OpenEInvoice): checks an e-invoice XML file or a ZUGFeRD / Factur-X PDF against the XML schema and the official Schematron rules, the same rules the KoSIT validator and the receiving platforms apply.

- **XML rules:** EN 16931 (CII and UBL), XRechnung, Peppol BIS Billing 3.0 and the Factur-X / ZUGFeRD profiles, run with Saxon-HE 10 on .NET Framework and SaxonCS-HE on .NET 10 and later. The rule set is chosen from the specification identifier of the invoice.
- **PDF/A conformance:** `PdfAValidator` checks the PDF of a hybrid invoice: XMP metadata, the embedded XML, output intent, fonts, encryption; optionally the full check with veraPDF.
- **Rule packs on demand:** the rule files are not bundled. They are downloaded once (or imported) and checked against pinned SHA-256 hashes. The validator does not access the network on its own.

## Installation

```
dotnet add package OpenEInvoice.Validator
```

Targets .NET Framework 4.6.2 and 4.8 (with Saxon-HE 10), .NET 10 and .NET 11 (with SaxonCS-HE). .NET 8 and 9 are not supported, because no Saxon build runs on them.

## Quick start

### Install the rule packs once

```csharp
using OpenEInvoice.Validator;

var store = new RulePackStore();   // %LOCALAPPDATA%/OpenEInvoice/rules, or the folder in OPENEINVOICE_RULES
await store.RestoreAsync();        // downloads XRechnung and Peppol BIS from the KoSIT releases on GitHub

// Factur-X / ZUGFeRD rules are only handed out after a registration at FNFE-MPE or FeRD:
// download the package and import the zip file (or its unpacked folder)
store.Import(RulePackId.FacturX, @"C:\Downloads\Factur-X_1.10.0.zip");
```

### Validate an invoice

```csharp
var validator = new EInvoiceValidator(store);   // thread-safe; create it once and reuse it

ValidationReport report = validator.Validate("invoice.xml");   // XML or ZUGFeRD / Factur-X PDF, path or Stream
Console.WriteLine($"{report.Status}: {report.Specification}");

foreach (var finding in report.Errors)
{
    Console.WriteLine($"{finding.RuleId}: {finding.Message} ({finding.Location})");
}
```

`Status` is `Valid`, `Invalid` or `NotCovered` (schema valid, but no rules for the specification identifier). `ValidateAsync()` runs the validation on a worker thread.

### Check the PDF/A conformance of a hybrid invoice

```csharp
var pdfA = new PdfAValidator();   // finds veraPDF via PdfAValidatorOptions.VeraPdfPath, OPENEINVOICE_VERAPDF or PATH
PdfAReport pdfReport = await pdfA.ValidateAsync("invoice.pdf");

Console.WriteLine(pdfReport);     // e.g. "Valid: PDF/A-3b, veraPDF Compliant, 0 errors, 0 warnings"
foreach (var finding in pdfReport.Errors)
{
    Console.WriteLine($"{finding.Step} {finding.RuleId}: {finding.Message}");
}
```

Without veraPDF only the built-in checks run, a subset of PDF/A-3 that covers what a hybrid invoice needs. Set `RequireVeraPdf = true` in `PdfAValidatorOptions` if a valid result must mean "checked by veraPDF".

## Documentation

- [Validating invoices](https://w8tcha.github.io/OpenEInvoice/articles/validation.html): rule pack versions, report contents, rule ids, security
- [API reference](https://w8tcha.github.io/OpenEInvoice/api-validator/OpenEInvoice.Validator.html)
- [Source code and issues](https://github.com/w8tcha/OpenEInvoice)

## License

Apache License 2.0. Uses Saxon-HE 10 and SaxonCS-HE (both MPL-2.0). OpenEInvoice is a community-maintained fork of ZUGFeRD-csharp by Stephan Stapel and is not affiliated with STwo Industries GmbH.
