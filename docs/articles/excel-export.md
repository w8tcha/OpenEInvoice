# Excel export

`OpenEInvoice.Excel` converts an invoice into an Excel workbook (.xlsx). Next to the values stated in the invoice, the workbook recalculates the totals with formulas, so differences between the stated and the computed amounts are visible at a glance. This helps to check a received invoice or to find out why an invoice was rejected for a calculation rule such as BR-CO-10 or BR-CO-15.

```
dotnet add package OpenEInvoice.Excel
```

[![NuGet](https://img.shields.io/nuget/v/OpenEInvoice.Excel?color=blue)](https://www.nuget.org/packages/OpenEInvoice.Excel/)

The package targets .NET Standard 2.0 and uses [ClosedXML](https://www.nuget.org/packages/ClosedXML) (MIT license). Excel does not need to be installed.

## Converting an invoice

```csharp
using OpenEInvoice;
using OpenEInvoice.Excel;

// read an invoice file in any format InvoiceDescriptor.Load() reads and write the workbook
InvoiceConverter.ToExcel("xrechnung.xml", "xrechnung.xlsx");

// or convert an invoice you already have in memory
InvoiceDescriptor invoice = InvoiceDescriptor.Load("factur-x.xml");
InvoiceConverter.ToExcel(invoice, "factur-x.xlsx");
```

An existing output file is replaced. If it cannot be deleted, for example because it is open in Excel, an `IOException` is thrown.

A hybrid PDF is read with [OpenEInvoice.Pdf](pdf-invoices.md) first:

```csharp
using OpenEInvoice.Pdf;

InvoiceDescriptor invoice = InvoicePdfProcessor.LoadFromPdf("zugferd-invoice.pdf");
InvoiceConverter.ToExcel(invoice, "zugferd-invoice.xlsx");
```

## The workbook

The workbook has two worksheets. Formulas are shown in green.

**Positions** has one row per line item:

| Column | Content |
|---|---|
| A | Line id |
| B | Name (or the first line note if the line has no name) |
| C | Seller assigned id |
| D, E | Net and gross unit price |
| F | Billed quantity |
| G | Line total amount as stated in the invoice |
| H, I, J | Allowances (negative) and charges (positive) per unit; J also holds the sum of all further ones |
| K | Formula: allowances and charges of the line times quantity |
| L | Referenced invoice (reference type IV) |

Below the lines, formulas add up the line totals (G) and the allowances and charges (K). The sheet has an auto filter and a frozen header row.

**Head** has three sections, each with the values stated in the invoice in column B and the recalculation in column C:

- **Allowances and charges** at document level: base amount, amount (allowances negative) and tax percent; their sum.
- **Tax:** base amount, percent and tax amount per tax category; the sum of the tax amounts.
- **Totals:** line total amount (from the Positions sheet), charge total, allowance total, tax basis amount (line total plus allowances and charges), tax total amount and grand total amount (tax basis plus tax total).
