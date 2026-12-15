# Working with ZUGFeRD PDF files

`OpenEInvoice.Pdf` embeds the invoice XML into a PDF/A-3 file and reads it back, renders any invoice as PDF, and signs PDFs. It reads and writes the PDF files with its own built-in PDF engine and has no dependency on a PDF library, so it works next to any version of PDFsharp, PdfSharpCore, MigraDoc, QuestPDF or another PDF library your project uses to create the visual invoice.

```
dotnet add package OpenEInvoice.Pdf
```

[![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.Pdf?color=blue)](https://www.nuget.org/packages/OpenEInvoice.Pdf/)

The package targets .NET Standard 2.0 and 2.1, .NET Framework 4.6.2 and 4.8, .NET 10 and .NET 11. All types are in the namespace `OpenEInvoice.Pdf`.

## Creating a hybrid invoice

A hybrid invoice is the PDF your application creates for people, with the XML for machines embedded as PDF/A-3 attachment. Fill an `InvoiceDescriptor` as shown in [Getting started](getting-started.md) and pass it together with the visual PDF:

```csharp
using OpenEInvoice;
using OpenEInvoice.Pdf;

InvoiceDescriptor descriptor = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 12), CurrencyCodes.EUR);
// ... fill the descriptor

await InvoicePdfProcessor.SaveToPdfAsync("zugferd-invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, "input-invoice.pdf", descriptor);

// alternatively, you can invoke the function in synchronous manner:
InvoicePdfProcessor.SaveToPdf("zugferd-invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, "input-invoice.pdf", descriptor);
```

Every overload also exists for streams, e.g. when the visual PDF is created in memory and the result is returned from a web API:

```csharp
byte[] visualPdf = CreateVisualPdf(); // your own PDF, e.g. from QuestPDF or MigraDoc

using var source = new MemoryStream(visualPdf);
using var target = new MemoryStream();
InvoicePdfProcessor.SaveToPdf(target, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, source, descriptor);
byte[] hybridPdf = target.ToArray();
```

If the source PDF is password protected, pass its user or owner password as `password`. The password only opens the source: the ZUGFeRD PDF itself is written without encryption, since PDF/A does not allow encryption.

Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded. `Peppol`, the PINT profiles and the national CIUS profiles such as `NLCIUS` are exchanged as plain XML, so saving one to a PDF throws an `UnsupportedException`. If the PDF cannot be created, for example because the source is not a readable PDF, a `SaveFailedException` is thrown. The name of the embedded file depends on the version and profile, see [Profiles and formats](profiles-and-formats.md).

## Reading a hybrid invoice

```csharp
InvoiceDescriptor desc = await InvoicePdfProcessor.LoadFromPdfAsync("invoice.pdf");

// alternatively, you can invoke the function in synchronous manner:
InvoiceDescriptor desc = InvoicePdfProcessor.LoadFromPdf("invoice.pdf");
```

To keep the XML exactly as it is stored, for archiving or to validate it, extract it without reading it into an `InvoiceDescriptor`:

```csharp
using var pdf = File.OpenRead("invoice.pdf");
byte[] xml = InvoicePdfProcessor.ExtractInvoiceXml(pdf); // null if the PDF contains no invoice
if (xml != null)
{
    File.WriteAllBytes("invoice.xml", xml);
}
```

## Rendering an invoice as PDF

Without a visual PDF of your own, OpenEInvoice.Pdf renders the invoice itself: letterhead, address window (DIN 5008), invoice details, lines, totals, tax notes and payment information on A4 pages. The texts are German for cultures with the language German and English for all others; numbers and dates follow the culture. The fonts (Lato, SIL Open Font License) are embedded as subsets, so the text stays searchable.

```csharp
// a printable PDF of any invoice OpenEInvoice reads, e.g. a received XRechnung
InvoiceDescriptor invoice = InvoiceDescriptor.Load("xrechnung.xml");
InvoicePdfRenderer.Render(invoice, "invoice.pdf", new InvoiceRenderOptions
{
    Culture = CultureInfo.GetCultureInfo("en-GB"),
    Logo = File.ReadAllBytes("logo.png") // JPEG or PNG, optional
});

// or in memory
byte[] pdf = InvoicePdfRenderer.Render(invoice);
```

Without options, the PDF is German (de-DE) and has no logo.

## Turning an XML invoice into a ZUGFeRD PDF

The `SaveToPdf` overloads without source PDF render the invoice and embed it as XML in one step, giving a PDF/A-3 hybrid invoice. This turns an XRechnung into a ZUGFeRD PDF, for example:

```csharp
InvoiceDescriptor invoice = InvoiceDescriptor.Load("xrechnung.xml");
InvoicePdfProcessor.SaveToPdf("zugferd-invoice.pdf", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, invoice,
    new InvoiceRenderOptions { Culture = CultureInfo.GetCultureInfo("en-GB") });
```

## Signing a PDF

`InvoicePdfProcessor.SignPdf` signs a PDF, for example a hybrid invoice from `SaveToPdf`, with a PAdES baseline B-B signature (ETSI EN 319 142-1, SubFilter `ETSI.CAdES.detached`). The signature is put into an invisible signature field and appended as incremental update, so the original bytes stay unchanged: a PDF/A-3 stays PDF/A-3, and signatures already in the file stay valid. A PDF can be signed several times, e.g. by the creator and by an approver.

```csharp
using System.Security.Cryptography.X509Certificates;

// the signer's certificate with its private key, e.g. from a PFX file or the certificate store
using X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", "password");

using MemoryStream unsigned = new MemoryStream();
InvoicePdfProcessor.SaveToPdf(unsigned, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, invoice);
unsigned.Position = 0;

using FileStream target = File.Create("signed-invoice.pdf");
InvoicePdfProcessor.SignPdf(unsigned, target, new PdfSignatureOptions(certificate)
{
    Reason = "Invoice approved",  // optional, shown by PDF viewers
    Location = "Berlin"           // optional
});
```

On .NET Framework, which has no `X509CertificateLoader`, load the certificate with `new X509Certificate2("signer.pfx", "password")`. RSA and ECDSA keys are supported, with SHA-256 (default), SHA-384 or SHA-512 (`PdfSignatureOptions.DigestAlgorithm`). The certificate chain the certificate store can build is embedded without the root; certificates the store does not know go into `PdfSignatureOptions.AdditionalCertificates`.

`InvoicePdfProcessor.GetSignatures` lists the signatures of a PDF. `IsIntact` tells whether a signature is valid and the bytes it covers are unchanged, `CoversWholeFile` whether anything was appended after it:

```csharp
foreach (PdfSignatureInfo signature in InvoicePdfProcessor.GetSignatures(File.OpenRead("signed-invoice.pdf")))
{
    Console.WriteLine($"{signature.FieldName}: {signature.SignerName}, intact: {signature.IsIntact}, whole file: {signature.CoversWholeFile}");
}
```

Whether the signer's certificate is trusted is not checked: build an `X509Chain` on `PdfSignatureInfo.Certificate` with your trust policy for that. A trusted timestamp (PAdES B-T) and long-term validation data (B-LT, B-LTA) are not added, and the signature has no visible appearance on the page. A signature does not replace the e-invoice rules: in Germany and under EN 16931, hybrid invoices need no signature.

## Checking the result

`PdfAValidator` in `OpenEInvoice.Validator` checks the PDF/A-3 conformance of a hybrid invoice, and `EInvoiceValidator` checks the embedded XML against the official rules. See [Validating invoices](validation.md).
