# OpenEInvoice.Benchmarks

[BenchmarkDotNet](https://benchmarkdotnet.org/) benchmarks of OpenEInvoice. Where the upstream library has the same
feature, the upstream packages [ZUGFeRD-csharp](https://www.nuget.org/packages/ZUGFeRD-csharp) and
[ZUGFeRD.PDF-csharp](https://www.nuget.org/packages/ZUGFeRD.PDF-csharp) 18.0.1 (the version OpenEInvoice was forked
from) are the baseline, so the `Ratio` column shows OpenEInvoice relative to upstream.

| Class                 | Measures                                                                  | Compared with           |
|-----------------------|---------------------------------------------------------------------------|-------------------------|
| `XmlReadBenchmarks`   | `InvoiceDescriptor.Load` of demo XML (CII, UBL, Extended) and generated invoices with 100 / 1000 lines | ZUGFeRD-csharp     |
| `XmlWriteBenchmarks`  | `InvoiceDescriptor.Save` as CII EN 16931, XRechnung CII / UBL, Extended, 10 / 1000 lines | ZUGFeRD-csharp          |
| `PdfReadBenchmarks`   | `InvoicePdfProcessor.LoadFromPdf` of the ZUGFeRD 2.3 demo PDFs            | ZUGFeRD.PDF-csharp      |
| `PdfWriteBenchmarks`  | `InvoicePdfProcessor.SaveToPdf` into an existing PDF (PDF/A-3 conversion) | ZUGFeRD.PDF-csharp      |
| `PdfRenderBenchmarks` | `InvoicePdfRenderer.Render` and `SaveToPdf` without source PDF            | – (OpenEInvoice only)   |

All input is held in memory, so disk access is not measured. The write benchmarks give both libraries the same
invoice, read from the same generated XML.

## Running

Always in Release, from the repository root:

```
# pick benchmarks interactively
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks

# everything (takes a while)
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks -- --filter "*"

# one class, or a category (Xml, Pdf, Read, Write, Render)
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks -- --filter "*XmlRead*"
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks -- --anyCategories Xml

# quick numbers while working on an optimization
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks -- --filter "*XmlRead*" --job Short

# smoke test: every benchmark runs once (timings meaningless)
dotnet run -c Release --project benchmarks/OpenEInvoice.Benchmarks -- --filter "*" --job Dry
```

Results are written to `BenchmarkDotNet.Artifacts/results` (Markdown, CSV, HTML); the folder is ignored by git.
To profile a benchmark, add e.g. `--profiler ETW` (Windows); see
`--help` for all options.

BenchmarkDotNet 0.16 (preview) is needed, since 0.15 does not recognise .NET 11.
