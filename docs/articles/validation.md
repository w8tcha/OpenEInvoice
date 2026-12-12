# Validating invoices

`OpenEInvoice.Validator` checks an e-invoice against the official XML schemas and Schematron rules. It works with XML files and with ZUGFeRD / Factur-X PDFs, read from a file or from a stream. It runs the compiled Schematron files that the publishers release, the same files the KoSIT validator uses. The rules are not reimplemented.

```
dotnet add package OpenEInvoice.Validator
```

The package targets .NET Framework 4.6.2 and 4.8, .NET 10 and .NET 11. It needs an XSLT 3.0 engine to run the official Schematron rules, because .NET itself only supports XSLT 1.0: on .NET Framework it uses [Saxon-HE 10](https://www.nuget.org/packages/Saxon-HE), on .NET 10 and later [SaxonCS-HE](https://www.nuget.org/packages/SaxonCS-HE) (both Mozilla Public License 2.0). Both run the same rule files and give the same results. There is no Saxon build for .NET Standard, so applications on .NET 8 or 9 cannot use the validator.

## Checks in the main package

`OpenEInvoice` itself checks two things without the validator package, on every target framework:

- **When saving**, the data the chosen version, profile and format require. Missing data throws a `MissingDataException`, and a code or element the format cannot express throws an `UnsupportedException`, so an invalid invoice fails before it is sent.
- **`InvoiceValidator.Validate()`** recalculates the line totals, the tax amounts and the totals and compares them with the amounts stated in the invoice:

```csharp
using OpenEInvoice;

InvoiceDescriptor invoice = InvoiceDescriptor.Load("invoice.xml");

ValidationResult result = InvoiceValidator.Validate(invoice, ZUGFeRDVersion.Version23);
if (!result.IsValid)
{
    foreach (string message in result.Messages)   // the steps of the recalculation and the differences found
    {
        Console.WriteLine(message);
    }
}

// or print the messages directly, optionally also to a file
InvoiceValidator.ValidateAndPrint(invoice, ZUGFeRDVersion.Version23, "validation.txt");
```

Neither replaces the official rules. The rest of this page describes `OpenEInvoice.Validator`, which runs them.

## What is checked

The rules are chosen from the specification identifier (BT-24) of the invoice:

| Specification identifier | Schema | Rules | Rule pack |
|---|---|---|---|
| XRechnung 3.0 (standard, extension, CVD), CII and UBL | CII D16B / UBL 2.1 | EN 16931 + XRechnung | `XRechnung` |
| `urn:cen.eu:en16931:2017`, UBL | UBL 2.1 | EN 16931 | `XRechnung` |
| Peppol BIS Billing 3.0, UBL | UBL 2.1 | EN 16931 + Peppol | `PeppolBis` |
| Factur-X / ZUGFeRD 2.x MINIMUM, BASIC WL, BASIC, EN 16931, EXTENDED | Factur-X profile schema | Factur-X profile | `FacturX` |
| another EN 16931 CIUS | CII D16B / UBL 2.1 | EN 16931 only, with a `COVERAGE` hint | `XRechnung` |
| anything else in CII or UBL | CII D16B / UBL 2.1 | none: status `NotCovered` | `XRechnung` |

A plain CII invoice with `urn:cen.eu:en16931:2017` is checked against the Factur-X EN 16931 profile if the Factur-X pack is installed. If it is not installed, the invoice is checked against the EN 16931 rules only.

For XRechnung, EN 16931 and Peppol, the scenarios come from the `scenarios.xml` of the KoSIT configuration. The severity overrides there (`customLevel`) are applied too. For example, the XRechnung extension accepts third-party payments (BR-CO-16 becomes information), and XRechnung CII treats a second seller contact point as an error (CII-SR-465).

As in the KoSIT validator, a schema error stops the validation, and the Schematron rules are not run. ZUGFeRD 1.0 and the national formats are not covered.

## Installing the rule packs

The rule files are not part of the package. The validator does not access the network on its own. Install the packs once:

```csharp
using OpenEInvoice.Validator;

var store = new RulePackStore();      // %LOCALAPPDATA%/OpenEInvoice/rules, or the folder in OPENEINVOICE_RULES
await store.RestoreAsync();           // downloads XRechnung and Peppol from the KoSIT releases on GitHub

// Factur-X / ZUGFeRD is only handed out after a registration at FNFE-MPE or FeRD:
// download the package and import the zip file (or its unpacked folder)
store.Import(RulePackId.FacturX, @"C:\Downloads\Factur-X_1.10.0.zip");
```

| Pack | Version | Source |
|---|---|---|
| `XRechnung` | XRechnung 3.0.2, configuration 2026-08-31 (CEN rules 1.3.16, XRechnung Schematron 2.6.0) | [itplr-kosit/validator-configuration-xrechnung](https://github.com/itplr-kosit/validator-configuration-xrechnung/releases) |
| `PeppolBis` | Peppol BIS Billing 3.0.21 | [itplr-kosit/validator-configuration-bis](https://github.com/itplr-kosit/validator-configuration-bis/releases) |
| `FacturX` | Factur-X 1.10.0 / ZUGFeRD 2.6.0 | [FNFE-MPE](https://fnfe-mpe.org/factur-x/) or [FeRD](https://www.ferd-net.de/) |

Every file of a pack is checked against a SHA-256 hash pinned in `RulePackCatalog`. This happens when the pack is installed and again before it is used for the first time. A download whose hash does not match is rejected, and so is a changed file. `RulePackStore.Verify()` lists the differences. `Import()` finds the files by name anywhere in the zip file or folder, so the German, English and French packages can all be used.

## Validating

```csharp
var validator = new EInvoiceValidator(store);   // compile caches are kept: create it once and reuse it

ValidationReport report = validator.Validate("invoice.pdf");   // or .xml, or a Stream
if (!report.IsValid)
{
    foreach (var finding in report.Errors)
    {
        Console.WriteLine($"{finding.RuleId}: {finding.Message} ({finding.Location})");
    }
}
```

PDF is recognised by its content, not by the file extension. A stream is read from its current position. `ValidateAsync()` runs the validation on a worker thread. The validator is thread-safe.

The report contains:

- `Status`: `Valid`, `Invalid` (schema error, rule with level error or fatal, unreadable XML or PDF), or `NotCovered` (schema valid, but no rules for the specification identifier)
- `Syntax`, `Specification`, `SpecificationIdentifier`, `ScenarioName` and `FromPdf`
- `Steps`: the schema and Schematron files that were run, with their pack and version
- `Findings` (and `Errors`, `Warnings`): severity, rule id (e.g. `BR-CO-10`, `BR-DE-15`, `XSD`), message, XPath location, the failed test, and the line and column for schema errors

Ids the validator uses itself: `XML` (not well-formed or DTD), `XSD`, `PDF-READ`, `PDF-NO-XML`, `UNSUPPORTED-SYNTAX`, `COVERAGE`, `SCHEMATRON-ERROR`.

The validator checks the XML only. For the PDF itself, use `PdfAValidator` (see below).

## Security

The invoice is parsed with DTDs prohibited and without resolving external resources. Schema imports are resolved only inside the rule pack. Documents larger than `MaxDocumentSize` (64 MiB) are rejected.

## PDF/A conformance of hybrid invoices

`PdfAValidator` checks the PDF of a ZUGFeRD / Factur-X invoice, separately from the XML:

```csharp
var pdfA = new PdfAValidator();                       // or new PdfAValidator(new PdfAValidatorOptions { VeraPdfPath = ... })
PdfAReport report = await pdfA.ValidateAsync("invoice.pdf");

Console.WriteLine(report);                             // e.g. "Valid: PDF/A-3b, veraPDF Compliant, 0 errors, 0 warnings"
foreach (var finding in report.Errors)
{
    Console.WriteLine($"{finding.Step} {finding.RuleId}: {finding.Message}");
}
```

It has two parts:

- **Built-in checks**, which always run without extra software. They cover what a hybrid invoice needs:
  - the PDF/A identification in the XMP metadata (PDF/A-3, conformance A, B or U);
  - the Factur-X / ZUGFeRD XMP properties and their declaration as a PDF/A extension schema;
  - the embedded XML: associated file (`/AF`), `AFRelationship`, MIME type, modification date, the embedded files name tree, and a conformance level that matches the specification identifier of the XML;
  - the output intent, encryption, the file identifier, JavaScript and embedded fonts.

  This is only a subset of PDF/A-3, not a full conformance check.
- **veraPDF**, the reference PDF/A validator, for the complete check. veraPDF is a Java program (MPL-2.0 / GPL-3.0) that you install yourself from [verapdf.org](https://verapdf.org/software/). Nothing is bundled. The validator finds it through `PdfAValidatorOptions.VeraPdfPath`, the environment variable `OPENEINVOICE_VERAPDF`, or `PATH`. It runs `verapdf --format xml --defaultflavour 3b` on a temporary copy of the file. Each failed veraPDF rule becomes a finding, with the ISO 19005 clause as rule id (e.g. `6.2.11.4.1-1`).

If veraPDF is not found, the report contains a `VERAPDF-MISSING` hint and `report.VeraPdf` is `NotRun`. If veraPDF cannot check the file, for example on a parse error or a timeout, the report contains a `VERAPDF-FAILED` warning. Set `RequireVeraPdf = true` to turn both into errors. Use this when a valid result must mean "checked by veraPDF".

Ids of the built-in checks: `PDF-READ`, `PDF-ENCRYPTED`, `PDFA-XMP`, `PDFA-ID`, `PDFA-FILE-ID`, `PDFA-OUTPUTINTENT`, `PDFA-JAVASCRIPT`, `PDFA-ACTIONS`, `PDFA-FONT`, `FX-XMP`, `FX-XMP-EXTENSION`, `FX-XMP-DOCUMENTTYPE`, `FX-XMP-FILENAME`, `FX-XMP-VERSION`, `FX-XMP-CONFORMANCE`, `FX-AF`, `FX-AF-RELATIONSHIP`, `FX-FILESPEC`, `FX-EMBEDDED`, `FX-EMBEDDED-SUBTYPE`, `FX-EMBEDDED-MODDATE`, `FX-EMBEDDED-XML`, `FX-NAMES`.
