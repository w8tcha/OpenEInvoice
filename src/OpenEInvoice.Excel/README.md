# OpenEInvoice.Excel

![OpenEInvoice](https://raw.githubusercontent.com/w8tcha/OpenEInvoice/master/docs/images/openeinvoice-banner-light.png)

Excel export for [OpenEInvoice](https://www.nuget.org/packages/OpenEInvoice): converts an e-invoice into an Excel workbook (.xlsx) that recalculates the invoice totals with formulas, so differences between the amounts stated in the invoice and the computed ones are visible at a glance. Useful to check a received invoice or to analyse a rejected one.

Every format OpenEInvoice reads can be converted: ZUGFeRD, Factur-X, XRechnung (CII and UBL), Peppol and the national formats. Based on [ClosedXML](https://www.nuget.org/packages/ClosedXML) (MIT license), no Excel installation needed.

## Installation

```
dotnet add package OpenEInvoice.Excel
```

Targets .NET Standard 2.0.

## Quick start

```csharp
using OpenEInvoice;
using OpenEInvoice.Excel;

// read an invoice file in any format OpenEInvoice reads and write the workbook
InvoiceConverter.ToExcel("xrechnung.xml", "xrechnung.xlsx");

// or convert an invoice you already have in memory, e.g. one read from a ZUGFeRD PDF
InvoiceDescriptor invoice = InvoiceDescriptor.Load("factur-x.xml");
InvoiceConverter.ToExcel(invoice, "factur-x.xlsx");
```

An existing output file is replaced. The workbook has two worksheets:

- **Positions:** one row per line item with number, name, seller assigned id, net and gross unit price, billed quantity, line total, the allowances and charges per unit (allowances negative) and the referenced invoice. Formulas add up the allowances and charges of each line and the line totals of all lines.
- **Head:** the document level allowances and charges, the tax breakdown and the totals (line total, charges, allowances, tax basis, tax total, grand total). Next to the values stated in the invoice, a green column recalculates them from the lines, the allowances and the taxes.

To read a hybrid PDF, load it with `InvoicePdfProcessor.LoadFromPdf()` from [OpenEInvoice.Pdf](https://www.nuget.org/packages/OpenEInvoice.Pdf) and pass the descriptor to `ToExcel()`.

## Documentation

- [Excel export](https://w8tcha.github.io/OpenEInvoice/articles/excel-export.html)
- [API reference](https://w8tcha.github.io/OpenEInvoice/api/OpenEInvoice.Excel.html)
- [Source code and issues](https://github.com/w8tcha/OpenEInvoice)

## License

Apache License 2.0. OpenEInvoice is a community-maintained fork of ZUGFeRD-csharp by Stephan Stapel and is not affiliated with STwo Industries GmbH.
