---
_layout: landing
---

# OpenEInvoice

OpenEInvoice is a .NET library for reading and writing electronic invoices in the
formats ZUGFeRD, Factur-X and XRechnung, as CII or UBL XML or embedded in PDF/A-3 files.

- **Formats:** ZUGFeRD 1.0, 2.0 and 2.x / Factur-X 1.x (current: ZUGFeRD 2.6 / Factur-X 1.10), XRechnung 3.0.x (current: 3.0.2), Peppol BIS UBL
- **Profiles:** MINIMUM, BASIC WL, BASIC, EN 16931 (COMFORT), EXTENDED, XRECHNUNG
- **Packages:** `OpenEInvoice` (XML), `OpenEInvoice.Pdf` (PDF/A-3 embedding and extraction), `OpenEInvoice.Excel` (export to Excel), `OpenEInvoice.Render` (HTML view of an invoice)

## Where to start

- [Getting started](articles/getting-started.md): create, save and load an invoice
- [Profiles and formats](articles/profiles-and-formats.md): choose the version, profile and syntax
- [API reference](api/OpenEInvoice.yml): all public types and members

## Quick example

```csharp
var desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 1), CurrencyCodes.EUR);
// ... seller, buyer, line items, taxes and totals ...
desc.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);

var loaded = InvoiceDescriptor.Load("factur-x.xml");
```

OpenEInvoice is licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
