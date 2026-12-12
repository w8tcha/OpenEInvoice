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

using ClosedXML.Excel;

namespace OpenEInvoice.Excel.UnitTest;

[TestClass]
public class ExcelCellTests
{
    [TestMethod]
    public void CellAddressConstructorTargetsTheGivenCell()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");

        var cell = new ExcelCell(sheet, "AB123").setText("x");

        Assert.AreEqual("x", sheet.Cell("AB123").GetText());
        Assert.AreEqual("Data!AB123", cell.getCellAddress());
    } // !CellAddressConstructorTargetsTheGivenCell()


    [TestMethod]
    public void JoinColumnsMergesWithinTheRowOfTheCell()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");

        new ExcelCell(sheet, "B12").setText("merged").joinColumns("D");
        new ExcelCell(sheet, "A", 3).joinColumns("C");

        var ranges = sheet.MergedRanges.Select(r => r.RangeAddress.ToString()).OrderBy(r => r, StringComparer.Ordinal).ToList();
        Assert.AreSequenceEqual(["A3:C3", "B12:D12"], ranges);
    } // !JoinColumnsMergesWithinTheRowOfTheCell()


    [TestMethod]
    public void SetTextKeepsTextAndTreatsNullAsEmpty()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");

        new ExcelCell(sheet, "A", 1).setText("000123");
        new ExcelCell(sheet, "A", 2).setText(null);

        Assert.IsTrue(sheet.Cell("A1").Value.IsText);
        Assert.AreEqual("000123", sheet.Cell("A1").GetText());
        Assert.AreEqual(string.Empty, sheet.Cell("A2").GetText());
    } // !SetTextKeepsTextAndTreatsNullAsEmpty()


    [TestMethod]
    public void SetFormulaWritesNormalAndArrayFormulas()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");
        sheet.Cell("A1").Value = 2;
        sheet.Cell("A2").Value = 3;

        new ExcelCell(sheet, "B1").setFormula("=SUM(A1:A2)");
        new ExcelCell(sheet, "C1").setFormula("SUM(A1:A2*2)", isArrayFormula: true);

        Assert.AreEqual(5.0, sheet.Cell("B1").Value.GetNumber());
        Assert.IsTrue(sheet.Cell("C1").HasArrayFormula);
        Assert.AreEqual(10.0, sheet.Cell("C1").Value.GetNumber());
    } // !SetFormulaWritesNormalAndArrayFormulas()


    [TestMethod]
    public void StyleSettersChangeTheCellStyle()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");

        new ExcelCell(sheet, "A1")
            .setBold()
            .setItalic()
            .setFontSize(14)
            .setIndent(3)
            .setAlignRight()
            .setBorderTop()
            .setColor(ExcelColors.Green)
            .setBackground(ExcelColors.Yellow)
            .formatWithDecimals();
        new ExcelCell(sheet, "B1").setBold().setBold(false).setAlignCenter().setBorder(top: false, left: false);
        new ExcelCell(sheet, "C1").setBorder();

        var a1 = sheet.Cell("A1").Style;
        Assert.IsTrue(a1.Font.Bold);
        Assert.IsTrue(a1.Font.Italic);
        Assert.AreEqual(14.0, a1.Font.FontSize);
        Assert.AreEqual(3, a1.Alignment.Indent);
        Assert.AreEqual(XLAlignmentHorizontalValues.Right, a1.Alignment.Horizontal);
        Assert.AreEqual(XLBorderStyleValues.Thin, a1.Border.TopBorder);
        Assert.AreEqual(XLBorderStyleValues.None, a1.Border.BottomBorder);
        Assert.AreEqual(XLColor.FromArgb(0, 128, 0), a1.Font.FontColor);
        Assert.AreEqual(XLFillPatternValues.Solid, a1.Fill.PatternType);
        Assert.AreEqual(XLColor.FromArgb(255, 192, 0), a1.Fill.BackgroundColor);
        Assert.AreEqual("#,##0.00", a1.NumberFormat.Format);

        var b1 = sheet.Cell("B1").Style;
        Assert.IsFalse(b1.Font.Bold);
        Assert.AreEqual(XLAlignmentHorizontalValues.Center, b1.Alignment.Horizontal);
        Assert.AreEqual(XLBorderStyleValues.None, b1.Border.TopBorder);
        Assert.AreEqual(XLBorderStyleValues.Thin, b1.Border.RightBorder);
        Assert.AreEqual(XLBorderStyleValues.Thin, b1.Border.BottomBorder);
        Assert.AreEqual(XLBorderStyleValues.None, b1.Border.LeftBorder);

        var c1 = sheet.Cell("C1").Style.Border;
        Assert.AreEqual(XLBorderStyleValues.Thin, c1.TopBorder);
        Assert.AreEqual(XLBorderStyleValues.Thin, c1.RightBorder);
        Assert.AreEqual(XLBorderStyleValues.Thin, c1.BottomBorder);
        Assert.AreEqual(XLBorderStyleValues.Thin, c1.LeftBorder);
    } // !StyleSettersChangeTheCellStyle()
}
