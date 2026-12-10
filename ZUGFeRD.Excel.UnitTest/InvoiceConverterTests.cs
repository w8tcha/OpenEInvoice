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
using OfficeOpenXml;

namespace s2industries.ZUGFeRD.Excel.UnitTest;

[TestClass]
public class InvoiceConverterTests
{
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly List<string> _files = [];


    [ClassInitialize]
    public static void ClassInitialize(TestContext _)
    {
        // EPPlus refuses to work without a license; tests run under the noncommercial license
        // unless one is configured through the EPPlusLicense environment variable
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EPPlusLicense")))
        {
            ExcelPackage.License.SetNonCommercialOrganization("ZUGFeRD-csharp unit tests");
        }
    } // !ClassInitialize()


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


    private static InvoiceDescriptor _createInvoice(bool withAllowance, bool withTax, bool withTotals)
    {
        var desc = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2024, 1, 1), CurrencyCodes.EUR);
        desc.AddTradeLineItem(name: "Item", netUnitPrice: 9.90m, unitCode: QuantityCodes.H87, billedQuantity: 20m,
            lineTotalAmount: 198m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, sellerAssignedID: "0815");
        if (withAllowance)
        {
            desc.AddTradeAllowance(198m, CurrencyCodes.EUR, 10m, "discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        }

        if (withTax)
        {
            desc.AddApplicableTradeTax(198m, 19m, 37.62m, TaxTypes.VAT, TaxCategoryCodes.S);
        }

        if (withTotals)
        {
            desc.SetTotals(198m, 0m, withAllowance ? 10m : 0m, 1234567.89m, 37.62m, 1234567.89m, 0m, 1234567.89m);
        }
        else
        {
            desc.LineTotalAmount = 198m;
        }

        return desc;
    } // !_createInvoice()


    private string _convert(InvoiceDescriptor desc)
    {
        var path = Path.Combine(Path.GetTempPath(), $"zugferd-excel-{Guid.NewGuid():N}.xlsx");
        _files.Add(path);
        InvoiceConverter.ToExcel(desc, path);
        return path;
    } // !_convert()


    [TestMethod]
    [DataRow("en-US", true, true, true)]
    [DataRow("en-US", false, true, true)]
    [DataRow("en-US", true, false, true)]
    [DataRow("en-US", false, false, true)]
    [DataRow("en-US", true, true, false)]
    [DataRow("en-US", false, false, false)]
    [DataRow("de-DE", false, false, false)]
    [DataRow("", false, false, false)]
    public void TestToExcelFormulasEvaluateWithoutErrors(string culture, bool withAllowance, bool withTax, bool withTotals)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        var path = _convert(_createInvoice(withAllowance, withTax, withTotals));

        using var package = new ExcelPackage(new FileInfo(path));
        var head = package.Workbook.Worksheets["Head"];
        head.Calculate();
        foreach (var cell in head.Cells[head.Dimension.Address].Where(c => !string.IsNullOrEmpty(c.Formula)))
        {
            Assert.IsNotInstanceOfType<ExcelErrorValue>(cell.Value, $"Head!{cell.Address} '{cell.Formula}' -> {cell.Value}");
        }
    } // !TestToExcelFormulasEvaluateWithoutErrors()


    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("")]
    public void TestToExcelWritesNumbersAsNumbersAndIdentifiersAsText(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        var path = _convert(_createInvoice(true, true, true));

        using var package = new ExcelPackage(new FileInfo(path));
        var positions = package.Workbook.Worksheets["Positions"];
        var head = package.Workbook.Worksheets["Head"];

        Assert.AreEqual(9.90, Convert.ToDouble(positions.Cells["D2"].Value, CultureInfo.InvariantCulture), 1e-9);
        Assert.IsNotInstanceOfType<string>(positions.Cells["D2"].Value);
        Assert.AreEqual(20.0, Convert.ToDouble(positions.Cells["F2"].Value, CultureInfo.InvariantCulture), 1e-9);
        Assert.AreEqual("#,##0.00", positions.Cells["D2"].Style.Numberformat.Format);

        // identifiers keep leading zeros
        Assert.AreEqual("0815", positions.Cells["C2"].Value);
        Assert.AreEqual("1", positions.Cells["A2"].Value);

        // SUM formulas see real numbers
        positions.Calculate();
        Assert.AreEqual(198.0, Convert.ToDouble(positions.Cells["G5"].Value, CultureInfo.InvariantCulture), 1e-9);

        // large amounts are not rounded through float (Excel stores doubles, so expect the nearest double)
        object? grandTotal = null;
        foreach (var cell in head.Cells["A1:A40"])
        {
            if (cell.Value as string == "Grand total amount")
            {
                grandTotal = head.Cells[cell.Start.Row, 2].Value;
            }
        }
        Assert.IsNotNull(grandTotal);
        Assert.AreEqual(1234567.89, Convert.ToDouble(grandTotal, CultureInfo.InvariantCulture));
    } // !TestToExcelWritesNumbersAsNumbersAndIdentifiersAsText()
}
