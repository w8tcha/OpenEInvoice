/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */

using System.Globalization;
using System.Runtime.InteropServices;
using ClosedXML.Excel;

namespace OpenEInvoice.Excel.UnitTest;

/// <summary>
/// Checks the content of the generated workbook for different invoice layouts
/// </summary>
[TestClass]
public class InvoiceConverterContentTests
{
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly List<string> _files = [];


    [TestInitialize]
    public void TestInitialize()
    {
        _originalCulture = CultureInfo.CurrentCulture;
    } // !TestInitialize()


    [TestCleanup]
    public void TestCleanup()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        foreach (var file in _files.Where(File.Exists))
        {
            File.Delete(file);
        }
    } // !TestCleanup()


    private string _NewPath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-excel-{Guid.NewGuid():N}.xlsx");
        _files.Add(path);
        return path;
    } // !_NewPath()


    private XLWorkbook _Convert(InvoiceDescriptor desc)
    {
        var path = _NewPath();
        InvoiceConverter.ToExcel(desc, path);
        return new XLWorkbook(path);
    } // !_Convert()


    private static InvoiceDescriptor _EmptyInvoice()
    {
        return InvoiceDescriptor.CreateInvoice("INV-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
    } // !_EmptyInvoice()


    /// <summary>
    /// Returns the cell right of the first cell in column A with the given label, or the analysis cell (column C)
    /// </summary>
    private static IXLCell _HeadValue(IXLWorksheet head, string label, int column = 2, int occurrence = 0)
    {
        var labelCell = head.Column(1).CellsUsed(c => c.Value.IsText && c.Value.GetText() == label).ElementAt(occurrence);
        return head.Cell(labelCell.Address.RowNumber, column);
    } // !_HeadValue()


    private static void _AssertNoFormulaErrors(XLWorkbook workbook)
    {
        foreach (var sheet in workbook.Worksheets)
        {
            foreach (var cell in sheet.CellsUsed(c => c.HasFormula))
            {
                Assert.IsFalse(cell.Value.IsError, $"{sheet.Name}!{cell.Address} '{cell.FormulaA1}' -> {cell.Value}");
            }
        }
    } // !_AssertNoFormulaErrors()


    [TestMethod]
    public void EmptyInvoiceProducesBothSheetsWithZeroTotals()
    {
        using var workbook = _Convert(_EmptyInvoice());

        var positions = workbook.Worksheet("Positions");
        var head = workbook.Worksheet("Head");
        _AssertNoFormulaErrors(workbook);

        // header row only, no positions
        Assert.AreEqual("No", positions.Cell("A1").GetText());
        Assert.AreEqual("Reference", positions.Cell("L1").GetText());
        Assert.IsTrue(positions.Cell("A2").IsEmpty());

        // line total and allowance totals of the positions evaluate to zero and do not include the header row
        var totals = positions.CellsUsed(c => c.HasFormula).ToList();
        Assert.HasCount(2, totals);
        foreach (var total in totals)
        {
            Assert.AreEqual(0.0, total.Value.GetNumber());
            var lastRow = int.Parse(System.Text.RegularExpressions.Regex.Match(total.FormulaA1, @":[A-Z]+(\d+)\)").Groups[1].Value);
            Assert.IsGreaterThanOrEqualTo(2, lastRow, total.FormulaA1);
        }

        // missing amounts stay empty instead of being written as zero
        Assert.IsTrue(_HeadValue(head, "Grand total amount").IsEmpty());
        Assert.AreEqual(0.0, _HeadValue(head, "Grand total amount", column: 3).Value.GetNumber());
    } // !EmptyInvoiceProducesBothSheetsWithZeroTotals()


    [TestMethod]
    public void MultipleTaxRatesAreListedAndSummedUp()
    {
        var desc = _EmptyInvoice();
        desc.AddTradeLineItem(name: "A", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 2m, lineTotalAmount: 200m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        desc.AddTradeLineItem(name: "B", netUnitPrice: 50m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 50m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        desc.AddTradeLineItem(name: "C", netUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 10m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddApplicableTradeTax(200m, 19m, 38m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(50m, 7m, 3.5m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(10m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        desc.SetTotals(260m, 0m, 0m, 260m, 41.5m, 301.5m, 0m, 301.5m);

        using var workbook = _Convert(desc);
        var head = workbook.Worksheet("Head");
        var positions = workbook.Worksheet("Positions");
        _AssertNoFormulaErrors(workbook);

        Assert.AreEqual(19.0, _HeadValue(head, "Tax percent", occurrence: 0).GetDouble());
        Assert.AreEqual(7.0, _HeadValue(head, "Tax percent", occurrence: 1).GetDouble());
        Assert.AreEqual(0.0, _HeadValue(head, "Tax percent", occurrence: 2).GetDouble());
        Assert.AreEqual(50.0, _HeadValue(head, "Base Amount", occurrence: 1).GetDouble());
        Assert.AreEqual(3.5, _HeadValue(head, "Tax amount", occurrence: 1).GetDouble());

        // analysis column recomputes the totals from the details
        Assert.AreEqual(41.5, _HeadValue(head, "Tax total amount", column: 3).Value.GetNumber(), 1e-9);
        Assert.AreEqual(260.0, _HeadValue(head, "Line total amount", column: 3).Value.GetNumber(), 1e-9);
        Assert.AreEqual(301.5, _HeadValue(head, "Grand total amount", column: 3).Value.GetNumber(), 1e-9);
        Assert.AreEqual(301.5, _HeadValue(head, "Grand total amount").GetDouble());

        // three positions in rows 2 to 4
        Assert.AreEqual("A", positions.Cell("B2").GetText());
        Assert.AreEqual("C", positions.Cell("B4").GetText());
        Assert.AreEqual(260.0, positions.Cell("G7").Value.GetNumber(), 1e-9);
    } // !MultipleTaxRatesAreListedAndSummedUp()


    [TestMethod]
    public void DocumentLevelAllowancesAndChargesAreSignedAndAnalysed()
    {
        var desc = _EmptyInvoice();
        desc.AddTradeLineItem(name: "A", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 100m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        desc.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, "discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.AddTradeCharge(100m, CurrencyCodes.EUR, 5m, "freight", TaxTypes.VAT, TaxCategoryCodes.S, 7m);
        desc.AddApplicableTradeTax(95m, 19m, 18.05m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetTotals(100m, 5m, 10m, 95m, 18.05m, 113.05m, 0m, 113.05m);

        using var workbook = _Convert(desc);
        var head = workbook.Worksheet("Head");
        _AssertNoFormulaErrors(workbook);

        Assert.AreEqual(-10.0, _HeadValue(head, "Allowance amount").GetDouble());
        Assert.AreEqual(5.0, _HeadValue(head, "Charge amount").GetDouble());
        Assert.AreEqual(19.0, _HeadValue(head, "Tax percent", occurrence: 0).GetDouble());
        Assert.AreEqual(7.0, _HeadValue(head, "Tax percent", occurrence: 1).GetDouble());

        // tax basis = line total - allowances + charges
        Assert.AreEqual(95.0, _HeadValue(head, "Tax basis amount", column: 3).Value.GetNumber(), 1e-9);
        Assert.AreEqual(113.05, _HeadValue(head, "Grand total amount", column: 3).Value.GetNumber(), 1e-9);
    } // !DocumentLevelAllowancesAndChargesAreSignedAndAnalysed()


    [TestMethod]
    public void DocumentLevelAllowanceWithoutTaxIsWritten()
    {
        var desc = _EmptyInvoice();
        desc.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, "discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.TradeAllowanceCharges[0].Tax = null;

        using var workbook = _Convert(desc);
        var head = workbook.Worksheet("Head");
        _AssertNoFormulaErrors(workbook);

        Assert.AreEqual(-10.0, _HeadValue(head, "Allowance amount").GetDouble());
        Assert.IsTrue(_HeadValue(head, "Tax percent").IsEmpty());
    } // !DocumentLevelAllowanceWithoutTaxIsWritten()


    [TestMethod]
    public void LineAllowancesAndChargesAreMultipliedWithQuantity()
    {
        var desc = _EmptyInvoice();
        var item = desc.AddTradeLineItem(name: "A", netUnitPrice: 8m, grossUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 3m, lineTotalAmount: 24m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 2.5m, "discount");
        item.AddTradeCharge(CurrencyCodes.EUR, 10m, 0.5m, "packaging");

        using var workbook = _Convert(desc);
        var positions = workbook.Worksheet("Positions");
        _AssertNoFormulaErrors(workbook);

        Assert.AreEqual(10.0, positions.Cell("E2").GetDouble());
        Assert.AreEqual(-2.5, positions.Cell("H2").GetDouble());
        Assert.AreEqual(0.5, positions.Cell("I2").GetDouble());
        Assert.AreEqual(0.0, positions.Cell("J2").GetDouble());
        Assert.AreEqual(-6.0, positions.Cell("K2").Value.GetNumber(), 1e-9);
        Assert.AreEqual(-6.0, positions.Cell("K5").Value.GetNumber(), 1e-9);
    } // !LineAllowancesAndChargesAreMultipliedWithQuantity()


    [TestMethod]
    public void MoreThanThreeLineAllowancesAreNotLost()
    {
        var desc = _EmptyInvoice();
        var item = desc.AddTradeLineItem(name: "A", netUnitPrice: 0m, grossUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 2m, lineTotalAmount: 0m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, "first");
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 2m, "second");
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 3m, "third");
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 4m, "fourth");

        using var workbook = _Convert(desc);
        var positions = workbook.Worksheet("Positions");
        _AssertNoFormulaErrors(workbook);

        Assert.AreEqual(-1.0, positions.Cell("H2").GetDouble());
        Assert.AreEqual(-2.0, positions.Cell("I2").GetDouble());
        Assert.AreEqual(-7.0, positions.Cell("J2").GetDouble());
        // (1 + 2 + 3 + 4) per unit for two units
        Assert.AreEqual(-20.0, positions.Cell("K2").Value.GetNumber(), 1e-9);
    } // !MoreThanThreeLineAllowancesAreNotLost()


    [TestMethod]
    public void LineItemDetailsAreWritten()
    {
        var desc = _EmptyInvoice();
        var item = desc.AddTradeLineItem(name: "With reference", netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        item.AddAdditionalReferencedDocument("REF-4711", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.IV);
        item.AddAdditionalReferencedDocument("OTHER", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.ON);
        desc.AddTradeLineCommentItem("Only a comment");

        using var workbook = _Convert(desc);
        var positions = workbook.Worksheet("Positions");
        _AssertNoFormulaErrors(workbook);

        // only invoice references (IV) are shown
        Assert.AreEqual("REF-4711", positions.Cell("L2").GetText());

        // without a line total amount the cell stays empty
        Assert.IsTrue(positions.Cell("G2").IsEmpty());

        // the comment line has no name, so the comment is shown instead
        Assert.AreEqual("2", positions.Cell("A3").GetText());
        Assert.AreEqual("Only a comment", positions.Cell("B3").GetText());
    } // !LineItemDetailsAreWritten()


    [TestMethod]
    [DataRow("Müller & Söhne <GmbH> \"Spezial\" 'ß' €")]
    [DataRow("=SUM(1,2)")]
    [DataRow("+49 89 1234")]
    [DataRow("Line 1\nLine 2")]
    [DataRow("0815")]
    public void TextIsWrittenLiterally(string text)
    {
        var desc = _EmptyInvoice();
        desc.AddTradeLineItem(name: text, netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1m, sellerAssignedID: text, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        using var workbook = _Convert(desc);
        var positions = workbook.Worksheet("Positions");

        foreach (var address in new[] { "B2", "C2" })
        {
            var cell = positions.Cell(address);
            Assert.IsFalse(cell.HasFormula, $"{address} must not become a formula");
            Assert.IsTrue(cell.Value.IsText);
            Assert.AreEqual(text, cell.GetText());
        }
    } // !TextIsWrittenLiterally()


    [TestMethod]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    [DataRow("en-US")]
    public void AmountsAreCultureIndependentNumbers(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var desc = _EmptyInvoice();
        desc.AddTradeLineItem(name: "A", netUnitPrice: 1234.5678m, unitCode: QuantityCodes.H87, billedQuantity: 1.5m, lineTotalAmount: 1851.85m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        using var workbook = _Convert(desc);
        var positions = workbook.Worksheet("Positions");

        Assert.AreEqual(1234.5678, positions.Cell("D2").GetDouble(), 1e-9);
        Assert.AreEqual(1.5, positions.Cell("F2").GetDouble(), 1e-9);
        Assert.AreEqual(1851.85, positions.Cell("G2").GetDouble(), 1e-9);
        Assert.AreEqual("#,##0.00", positions.Cell("G2").Style.NumberFormat.Format);
    } // !AmountsAreCultureIndependentNumbers()


    [TestMethod]
    public void ConvertsInvoiceFile()
    {
        var input = Path.GetFullPath(Path.Combine("..", "..", "..", "..", "..", "demodata", "zugferd22", "zugferd_2p2_EXTENDED_Fremdwaehrung-factur-x.xml"));
        var expected = InvoiceDescriptor.Load(input);
        var path = _NewPath();

        InvoiceConverter.ToExcel(input, path);

        using var workbook = new XLWorkbook(path);
        _AssertNoFormulaErrors(workbook);
        var positions = workbook.Worksheet("Positions");
        var items = expected.GetTradeLineItems();
        Assert.IsNotEmpty(items);
        Assert.AreEqual(items[0].Name, positions.Cell("B2").GetText());
        Assert.AreEqual((double)expected.GrandTotalAmount!.Value, _HeadValue(workbook.Worksheet("Head"), "Grand total amount").GetDouble(), 1e-9);
    } // !ConvertsInvoiceFile()


    [TestMethod]
    public void ExistingOutputFileIsReplaced()
    {
        var path = _NewPath();
        File.WriteAllText(path, "not an excel file");

        InvoiceConverter.ToExcel(_EmptyInvoice(), path);

        using var workbook = new XLWorkbook(path);
        Assert.IsTrue(workbook.Worksheets.Contains("Positions"));
    } // !ExistingOutputFileIsReplaced()


    [TestMethod]
    public void LockedOutputFileIsReported()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Inconclusive("Open files can only be protected against deletion on Windows");
        }

        var path = _NewPath();
        File.WriteAllText(path, "locked");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var ex = Assert.ThrowsExactly<IOException>(() => InvoiceConverter.ToExcel(_EmptyInvoice(), path));
            StringAssert.Contains(ex.Message, "could not be deleted");
        }
        Assert.AreEqual("locked", File.ReadAllText(path));
    } // !LockedOutputFileIsReported()
}
