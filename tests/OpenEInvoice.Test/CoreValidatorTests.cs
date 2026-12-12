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

namespace OpenEInvoice.Test;

[TestClass]
public class CoreValidatorTests
{
    private static InvoiceDescriptor CreateBalancedInvoice()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-1", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddTradeLineItem(
            name: "Item",
            netUnitPrice: 100m,
            unitCode: QuantityCodes.H87,
            billedQuantity: 2m,
            lineTotalAmount: 200m,
            taxType: TaxTypes.VAT,
            categoryCode: TaxCategoryCodes.S,
            taxPercent: 19m);
        descriptor.AddApplicableTradeTax(200m, 19m, 38m, TaxTypes.VAT, TaxCategoryCodes.S);
        descriptor.SetTotals(200m, 0m, 0m, 200m, 38m, 238m, 0m, 238m);
        return descriptor;
    }


    [TestMethod]
    public void BalancedInvoiceIsValidForEveryVersion()
    {
        foreach (var version in new[] { ZUGFeRDVersion.Version1, ZUGFeRDVersion.Version20, ZUGFeRDVersion.Version23 })
        {
            var result = InvoiceValidator.Validate(CreateBalancedInvoice(), version);
            Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
            Assert.Contains("1;Item;200", result.Messages);
        }
    }


    [TestMethod]
    public void NullDescriptorIsInvalid()
    {
        var result = InvoiceValidator.Validate(null!, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        CollectionAssert.AreEqual(new[] { "Invalid invoice descriptor" }, result.Messages);
    }


    [TestMethod]
    public void DeclaredLineTotalWithMoreThanTwoDecimalsIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.GetTradeLineItems()[0].LineTotalAmount = 200.004m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(m => m.StartsWith("BR-DEC-23:", StringComparison.Ordinal), result.Messages);
        // within the rounding tolerance, so no BT-131 message
        Assert.DoesNotContain(m => m.StartsWith("BT-131:", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void DeclaredLineTotalThatDoesNotMatchPriceTimesQuantityIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.GetTradeLineItems()[0].LineTotalAmount = 210m;
        descriptor.SetTotals(210m, 0m, 0m, 210m, 39.90m, 249.90m, 0m, 249.90m);
        descriptor.GetApplicableTradeTaxes()[0].BasisAmount = 210m;
        descriptor.GetApplicableTradeTaxes()[0].TaxAmount = 39.90m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(m => m.StartsWith("BT-131:", StringComparison.Ordinal), result.Messages);
        // the declared line total is used for the document totals
        Assert.Contains(m => m.Contains("lineTotal Message: Berechneter Wert ist wie vorhanden", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void LineWithoutDeclaredTotalIsRecalculated()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.GetTradeLineItems()[0].LineTotalAmount = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void MissingTaxTotalIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.TaxTotalAmount = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(m => m.Contains("Kein TaxTotalAmount vorhanden", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void WrongTaxTotalIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.TaxTotalAmount = 37m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(m => m.StartsWith("trade.settlement.monetarySummation.taxTotal Message: Berechneter Wert ist[", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void WrongLineTotalIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.LineTotalAmount = 150m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(m => m.StartsWith("trade.settlement.monetarySummation.lineTotal Message: Berechneter Wert ist[", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void MissingOrWrongGrandTotalIsReported()
    {
        var missing = CreateBalancedInvoice();
        missing.GrandTotalAmount = null;
        var wrong = CreateBalancedInvoice();
        wrong.GrandTotalAmount = 240m;
        wrong.DuePayableAmount = 240m;

        var missingResult = InvoiceValidator.Validate(missing, ZUGFeRDVersion.Version23);
        var wrongResult = InvoiceValidator.Validate(wrong, ZUGFeRDVersion.Version23);

        Assert.IsFalse(missingResult.IsValid);
        Assert.Contains(m => m.Contains("Kein GrandTotalAmount vorhanden", StringComparison.Ordinal), missingResult.Messages);
        // without a grand total the due payable amount cannot be checked
        Assert.DoesNotContain(m => m.StartsWith("trade.settlement.monetarySummation.duePayable", StringComparison.Ordinal), missingResult.Messages);

        Assert.IsFalse(wrongResult.IsValid);
        Assert.Contains(m => m.StartsWith("trade.settlement.monetarySummation.grandTotal Message: Berechneter Wert ist[", StringComparison.Ordinal), wrongResult.Messages);
    }


    [TestMethod]
    public void DocumentLevelAllowancesAndChargesAreIncludedInTheTotals()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.AddTradeAllowance(200m, CurrencyCodes.EUR, 20m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.AddTradeCharge(200m, CurrencyCodes.EUR, 10m, "Freight", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.GetApplicableTradeTaxes()[0].BasisAmount = 190m;
        descriptor.GetApplicableTradeTaxes()[0].TaxAmount = 36.10m;
        descriptor.SetTotals(200m, 10m, 20m, 190m, 36.10m, 226.10m, 0m, 226.10m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.Contains(m => m.StartsWith("==> subtracted", StringComparison.Ordinal), result.Messages);
        Assert.Contains(m => m.StartsWith("==> added", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void AllowancesAndChargesWithoutTaxDoNotCrashTheValidator()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.AddTradeAllowance(200m, CurrencyCodes.EUR, 20m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.AddTradeCharge(200m, CurrencyCodes.EUR, 20m, "Freight", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        // Charge.Tax is publicly settable
        descriptor.GetTradeAllowances()[0].Tax = null!;
        descriptor.GetTradeCharges()[0].Tax = null!;
        descriptor.SetTotals(200m, 20m, 20m, 200m, 38m, 238m, 0m, 238m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.Contains(m => m.StartsWith("==> added", StringComparison.Ordinal), result.Messages);
        Assert.Contains(m => m.StartsWith("==> subtracted", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void ValidateAndPrintWritesMessagesToFileAndConsole()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-validation-{Guid.NewGuid():N}.txt");
        var previousOut = Console.Out;
        using var console = new StringWriter();
        try
        {
            Console.SetOut(console);
            InvoiceValidator.ValidateAndPrint(CreateBalancedInvoice(), ZUGFeRDVersion.Version23, path);
            InvoiceValidator.ValidateAndPrint(CreateBalancedInvoice(), ZUGFeRDVersion.Version23);
        }
        finally
        {
            Console.SetOut(previousOut);
        }

        try
        {
            var expected = InvoiceValidator.Validate(CreateBalancedInvoice(), ZUGFeRDVersion.Version23).Messages;
            Assert.AreEqual(string.Join("\n", expected), File.ReadAllText(path));
            var printed = console.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            CollectionAssert.AreEqual(expected.Concat(expected).ToArray(), printed);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
