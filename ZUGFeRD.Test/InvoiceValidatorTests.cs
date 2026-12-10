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

namespace s2industries.ZUGFeRD.Test;

[TestClass]
public class InvoiceValidatorTests
{
    private static InvoiceDescriptor CreateBalancedInvoice(decimal lineAllowance = 0m, decimal lineCharge = 0m,
        decimal prepaidAmount = 0m, decimal roundingAmount = 0m)
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-4711", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        var lineItem = descriptor.AddTradeLineItem(
            name: "Test item",
            netUnitPrice: 100m,
            unitCode: QuantityCodes.H87,
            billedQuantity: 2m,
            lineTotalAmount: 200m,
            taxType: TaxTypes.VAT,
            categoryCode: TaxCategoryCodes.S,
            taxPercent: 19m);

        if (lineAllowance != 0m)
        {
            lineItem.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 200m, lineAllowance, "Quantity discount");
        }
        if (lineCharge != 0m)
        {
            lineItem.AddSpecifiedTradeCharge(CurrencyCodes.EUR, 200m, lineCharge, "Line charge");
        }

        var lineTotal = 200m - lineAllowance + lineCharge;
        var taxTotal = lineTotal * 19m / 100m;
        var grandTotal = lineTotal + taxTotal;
        lineItem.LineTotalAmount = lineTotal;
        descriptor.AddApplicableTradeTax(lineTotal, 19m, taxTotal, TaxTypes.VAT, TaxCategoryCodes.S);
        descriptor.SetTotals(
            lineTotalAmount: lineTotal,
            chargeTotalAmount: 0m,
            allowanceTotalAmount: 0m,
            taxBasisAmount: lineTotal,
            taxTotalAmount: taxTotal,
            grandTotalAmount: grandTotal,
            totalPrepaidAmount: prepaidAmount,
            duePayableAmount: grandTotal - prepaidAmount + roundingAmount,
            roundingAmount: roundingAmount);
        return descriptor;
    }


    private static void AddTaxGroup(InvoiceDescriptor descriptor, string name, decimal basisAmount,
        decimal taxPercent, decimal taxAmount, TaxCategoryCodes categoryCode)
    {
        descriptor.AddTradeLineItem(
            name: name,
            netUnitPrice: basisAmount,
            unitCode: QuantityCodes.H87,
            billedQuantity: 1m,
            lineTotalAmount: basisAmount,
            taxType: TaxTypes.VAT,
            categoryCode: categoryCode,
            taxPercent: taxPercent);
        descriptor.AddApplicableTradeTax(basisAmount, taxPercent, taxAmount, TaxTypes.VAT, categoryCode);
    }


    private static InvoiceDescriptor CreateInvoiceWithPriceBaseQuantity(decimal netQuantity)
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-PRICE-BASE", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        var lineItem = descriptor.AddTradeLineItem(
            name: "Test item",
            netUnitPrice: 100m,
            unitCode: QuantityCodes.H87,
            billedQuantity: 2m,
            lineTotalAmount: 20m,
            taxType: TaxTypes.VAT,
            categoryCode: TaxCategoryCodes.S,
            taxPercent: 19m);
        lineItem.NetQuantity = netQuantity;
        descriptor.AddApplicableTradeTax(20m, 19m, 3.80m, TaxTypes.VAT, TaxCategoryCodes.S);
        descriptor.SetTotals(20m, 0m, 0m, 20m, 3.80m, 23.80m, 0m, 23.80m);
        return descriptor;
    }


    [TestMethod]
    public void ValidTaxBasisAmountIsAccepted()
    {
        var descriptor = InvoiceProvider.CreateInvoice();

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void LogisticsServiceChargeIsPartOfChargeTotal()
    {
        // line total 200 + logistics service charge 10 = tax basis 210 (as in the official EXTENDED sample)
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-4712", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddTradeLineItem(
            name: "Test item",
            netUnitPrice: 100m,
            unitCode: QuantityCodes.H87,
            billedQuantity: 2m,
            lineTotalAmount: 200m,
            taxType: TaxTypes.VAT,
            categoryCode: TaxCategoryCodes.S,
            taxPercent: 19m);
        descriptor.AddLogisticsServiceCharge(10m, "Transport", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.AddApplicableTradeTax(210m, 19m, 39.90m, TaxTypes.VAT, TaxCategoryCodes.S);
        descriptor.SetTotals(
            lineTotalAmount: 200m,
            chargeTotalAmount: 10m,
            allowanceTotalAmount: 0m,
            taxBasisAmount: 210m,
            taxTotalAmount: 39.90m,
            grandTotalAmount: 249.90m,
            totalPrepaidAmount: 0m,
            duePayableAmount: 249.90m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.DoesNotContain(message => message.Contains("BR-CO-12", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void MissingTaxBasisAmountIsReported()
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        descriptor.TaxBasisAmount = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("Kein TaxBasisAmount vorhanden", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void InvalidTaxBasisAmountIsReported()
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        descriptor.TaxBasisAmount = 472m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("taxBasisTotal", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void ConsistentlyWrongTaxBasisIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.Taxes[0].BasisAmount = 190m;
        descriptor.Taxes[0].TaxAmount = 36.10m;
        descriptor.TaxBasisAmount = 190m;
        descriptor.TaxTotalAmount = 36.10m;
        descriptor.GrandTotalAmount = 236.10m;
        descriptor.DuePayableAmount = 236.10m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-CO-13", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void DeclaredAllowanceTotalDeviationIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.AllowanceTotalAmount = 15m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-CO-11", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void DeclaredChargeTotalDeviationIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.ChargeTotalAmount = 20m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-CO-12", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void MissingLineTotalAmountIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.LineTotalAmount = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("Kein LineTotalAmount vorhanden", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void PriceBaseQuantityIsApplied()
    {
        var descriptor = CreateInvoiceWithPriceBaseQuantity(10m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void ZeroPriceBaseQuantityIsReported()
    {
        var descriptor = CreateInvoiceWithPriceBaseQuantity(0m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BT-149", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void ValidInvoiceWithLineAllowanceIsAccepted()
    {
        var descriptor = CreateBalancedInvoice(lineAllowance: 10m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void ValidInvoiceWithLineChargeIsAccepted()
    {
        var descriptor = CreateBalancedInvoice(lineCharge: 10m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void PriceAllowanceIsNotSubtractedTwice()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.TradeLineItems[0].AddTradeAllowance(CurrencyCodes.EUR, 110m, 10m, "Price allowance");

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void ValidInvoiceWithPrepaidAmountIsAccepted()
    {
        var descriptor = CreateBalancedInvoice(prepaidAmount: 50m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void ValidInvoiceWithRoundingAmountIsAccepted()
    {
        var descriptor = CreateBalancedInvoice(roundingAmount: 0.05m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void MissingDuePayableAmountIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.DuePayableAmount = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("Kein DuePayableAmount vorhanden", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void InvalidDuePayableAmountIsReported()
    {
        var descriptor = CreateBalancedInvoice(prepaidAmount: 50m, roundingAmount: 0.05m);
        descriptor.DuePayableAmount = descriptor.GrandTotalAmount;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("duePayable", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void DuePayableUsesDeclaredGrandTotalAmount()
    {
        var descriptor = CreateBalancedInvoice(prepaidAmount: 50m);
        descriptor.GrandTotalAmount += 1m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains(
            "monetarySummation.duePayable Message: Berechneter Wert ist[", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void TaxAmountsAreRoundedPerTaxGroup()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-ROUND-GROUPS", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Group 19", 0.03m, 19m, 0.01m, TaxCategoryCodes.S);
        AddTaxGroup(descriptor, "Group 7", 0.08m, 7m, 0.01m, TaxCategoryCodes.S);
        AddTaxGroup(descriptor, "Group 5", 0.11m, 5m, 0.01m, TaxCategoryCodes.S);
        descriptor.SetTotals(0.22m, 0m, 0m, 0.22m, 0.03m, 0.25m, 0m, 0.25m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void UnroundedTaxAmountIsReported()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-ROUND-INVALID", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Unrounded group", 0.03m, 19m, 0.0057m, TaxCategoryCodes.S);
        descriptor.SetTotals(0.03m, 0m, 0m, 0.03m, 0.0057m, 0.0357m, 0m, 0.0357m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-DEC-20", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void TaxAmountWithinBRCO17ToleranceIsAcceptedAndLogged()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-TOLERANCE-OK", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Standard rate", 100m, 19m, 19.50m, TaxCategoryCodes.S);
        descriptor.SetTotals(100m, 0m, 0m, 100m, 19.50m, 119.50m, 0m, 119.50m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.Contains(message => message.Contains("BR-CO-17 tolerance", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void ExactFacturXBRCO17BoundaryIsAcceptedAndLogged()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-TOLERANCE-BOUNDARY", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Standard rate", 100m, 19m, 20.00m, TaxCategoryCodes.S);
        descriptor.SetTotals(100m, 0m, 0m, 100m, 20.00m, 120.00m, 0m, 120.00m);

        // Validation is profile-independent, so preserve the inclusive Factur-X 1.08/1.09 boundary here.
        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.Contains(message => message.Contains("BR-CO-17 tolerance", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void TaxAmountBeyondBRCO17ToleranceIsReported()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-TOLERANCE-FAIL", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Standard rate", 100m, 19m, 20.50m, TaxCategoryCodes.S);
        descriptor.SetTotals(100m, 0m, 0m, 100m, 20.50m, 120.50m, 0m, 120.50m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-CO-17:", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void NegativeMidpointTaxAmountIsRoundedAwayFromZero()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-ROUND-NEGATIVE", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Negative midpoint", -0.025m, 20m, -0.01m, TaxCategoryCodes.S);
        descriptor.SetTotals(-0.025m, 0m, 0m, -0.025m, -0.01m, -0.035m, 0m, -0.035m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void NonVatTaxDoesNotAffectVatTotals()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.AddApplicableTradeTax(200m, 5m, 10m, TaxTypes.AAA, TaxCategoryCodes.S);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void MissingTaxTypeIsReported()
    {
        var descriptor = CreateBalancedInvoice();
        descriptor.Taxes[0].TypeCode = null;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("Tax type code is required", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void TaxAmountDeviationsWithinSameRateAreReported()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-ROUND-CATEGORY", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        AddTaxGroup(descriptor, "Standard rate", 100m, 7m, 9.00m, TaxCategoryCodes.S);
        AddTaxGroup(descriptor, "Lower rate", 100m, 7m, 5.00m, TaxCategoryCodes.AA);
        descriptor.SetTotals(200m, 0m, 0m, 200m, 14.00m, 214.00m, 0m, 214.00m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(2, result.Messages.Count(message => message.Contains("BR-CO-17", StringComparison.Ordinal)));
    }
}
