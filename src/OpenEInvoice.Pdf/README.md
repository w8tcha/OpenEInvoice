# OpenEInvoice.Pdf

![OpenEInvoice](https://raw.githubusercontent.com/w8tcha/OpenEInvoice/master/docs/images/openeinvoice-banner-light.png)

PDF support for [OpenEInvoice](https://www.nuget.org/packages/OpenEInvoice):

- **Hybrid invoices:** embeds the XML of a ZUGFeRD, Factur-X or XRechnung (CII) invoice into a PDF/A-3 file, and reads it back.
- **Rendering:** renders any invoice OpenEInvoice reads as a PDF (A4, DIN 5008 address window, German or English texts), for example a printable view of a received XRechnung.
- **Both in one step:** turns an XML invoice into a complete ZUGFeRD PDF without a visual PDF of your own.
- **Signatures:** signs a PDF with a PAdES baseline B-B signature (ETSI.CAdES.detached) as incremental update, so a PDF/A-3 stays PDF/A-3, and checks the signatures of a PDF.

It uses its own built-in PDF engine and has no dependency on a PDF library, so it works next to any version of PDFsharp, MigraDoc, QuestPDF or another library you use to create the visual invoice. The Lato font (SIL Open Font License 1.1) is included and embedded as subset.

## Installation

```
dotnet add package OpenEInvoice.Pdf
```

Targets .NET Standard 2.0 and 2.1, .NET Framework 4.6.2 and 4.8, .NET 10 and .NET 11.

## Quick start

### Embed the invoice into your own PDF

```csharp
using OpenEInvoice;
using OpenEInvoice.Pdf;

InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 12), CurrencyCodes.EUR);
// ... fill the invoice, see the OpenEInvoice package

// invoice-visual.pdf is the PDF your application created; the result is a PDF/A-3 hybrid invoice
InvoicePdfProcessor.SaveToPdf("invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort,
    ZUGFeRDFormats.CII, "invoice-visual.pdf", desc);

// async and stream overloads are available as well
await using var target = File.Create("invoice.pdf");
await using var source = File.OpenRead("invoice-visual.pdf");
await InvoicePdfProcessor.SaveToPdfAsync(target, ZUGFeRDVersion.Version23, Profile.Comfort,
    ZUGFeRDFormats.CII, source, desc);
```

If the source PDF is password protected, pass its password as `password`. The hybrid PDF itself is written without encryption, as PDF/A requires.

### Read a ZUGFeRD / Factur-X PDF

```csharp
InvoiceDescriptor invoice = InvoicePdfProcessor.LoadFromPdf("invoice.pdf");
Console.WriteLine($"{invoice.InvoiceNo}: {invoice.GrandTotalAmount} {invoice.Currency}");

// the embedded XML exactly as stored, e.g. for archiving or validation; null if there is none
using var pdf = File.OpenRead("invoice.pdf");
byte[] xml = InvoicePdfProcessor.ExtractInvoiceXml(pdf);
```

### Render an invoice as PDF

```csharp
using System.Globalization;

InvoiceDescriptor invoice = InvoiceDescriptor.Load("xrechnung.xml");
InvoicePdfRenderer.Render(invoice, "invoice-view.pdf", new InvoiceRenderOptions
{
    Culture = CultureInfo.GetCultureInfo("en-GB"),   // German texts for "de" cultures, English for all others
    Logo = File.ReadAllBytes("logo.png")             // JPEG or PNG, optional
});
```

### Turn an XRechnung into a ZUGFeRD PDF

The `SaveToPdf` overloads without source PDF render the invoice and embed the XML in one step:

```csharp
InvoiceDescriptor invoice = InvoiceDescriptor.Load("xrechnung.xml");
InvoicePdfProcessor.SaveToPdf("zugferd.pdf", ZUGFeRDVersion.Version23, Profile.XRechnung,
    ZUGFeRDFormats.CII, invoice);
```

Only CII can be embedded. Peppol, the PINT profiles and the national CIUS profiles are exchanged as plain XML; saving them to a PDF throws an `UnsupportedException`. To check the PDF/A conformance of the result, use `PdfAValidator` from [OpenEInvoice.Validator](https://www.nuget.org/packages/OpenEInvoice.Validator).

### Sign a PDF

```csharp
using X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", "password");
InvoicePdfProcessor.SignPdf("zugferd.pdf", "zugferd-signed.pdf", new PdfSignatureOptions(certificate)
{
    Reason = "Invoice approved"
});

foreach (PdfSignatureInfo signature in InvoicePdfProcessor.GetSignatures(File.OpenRead("zugferd-signed.pdf")))
{
    Console.WriteLine($"{signature.SignerName}: intact {signature.IsIntact}");
}
```

RSA and ECDSA keys, SHA-256, SHA-384 or SHA-512. No trusted timestamp (B-T) and no visible signature appearance; the trust in the certificate is up to the caller.

## Documentation

- [Working with ZUGFeRD PDF files](https://w8tcha.github.io/OpenEInvoice/articles/pdf-invoices.html)
- [Profiles and formats](https://w8tcha.github.io/OpenEInvoice/articles/profiles-and-formats.html)
- [API reference](https://w8tcha.github.io/OpenEInvoice/api/OpenEInvoice.Pdf.html)
- [Source code and issues](https://github.com/w8tcha/OpenEInvoice)

## License

Apache License 2.0. OpenEInvoice is a community-maintained fork of ZUGFeRD-csharp by Stephan Stapel and is not affiliated with STwo Industries GmbH.
