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
public class ReviewFixModelTests
{
    private static InvoiceDescriptor CreateBalancedVersion1Invoice()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-V1", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.SetBuyer("Buyer", "12345", "City", "Street 1", CountryCodes.DE);
        descriptor.SetSeller("Seller", "54321", "Town", "Road 2", CountryCodes.DE);
        descriptor.AddTradeLineItem(
            name: "Test item",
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
    public void Version1ValidationAcceptsPartiesWithoutGlobalID()
    {
        var descriptor = CreateBalancedVersion1Invoice();

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version1);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
        Assert.DoesNotContain(message => message.Contains("Global identifier scheme", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void Version1ValidationAcceptsSupportedGlobalIDScheme()
    {
        var descriptor = CreateBalancedVersion1Invoice();
        descriptor.Seller.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452");
        descriptor.ShipTo = new Party { Name = "Recipient", GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.DUNS, "123456789") };

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version1);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void Version1ValidationReportsUnsupportedSellerSchemeWithSellersOwnScheme()
    {
        var descriptor = CreateBalancedVersion1Invoice();
        descriptor.Buyer.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452");
        descriptor.Seller.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.Sirene, "123456789");

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version1);

        Assert.IsFalse(result.IsValid);
        Assert.Contains($"Global identifier scheme {GlobalIDSchemeIdentifiers.Sirene} is not supported for sellers in ZUGFeRD 1.0", result.Messages);
        Assert.DoesNotContain(message => message.Contains("for buyers", StringComparison.Ordinal), result.Messages);
    }


    private static InvoiceDescriptor CreateInvoiceWithFourDecimalUnitPrices(decimal declaredLineTotal = 0.33m)
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("RE-ROUND-LINES", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        for (var i = 0; i < 4; i++)
        {
            descriptor.AddTradeLineItem(
                name: $"Item {i + 1}",
                netUnitPrice: 0.3333m,
                unitCode: QuantityCodes.H87,
                billedQuantity: 1m,
                lineTotalAmount: i == 0 ? declaredLineTotal : 0.33m,
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19m);
        }
        descriptor.AddApplicableTradeTax(1.32m, 19m, 0.25m, TaxTypes.VAT, TaxCategoryCodes.S);
        descriptor.SetTotals(1.32m, 0m, 0m, 1.32m, 0.25m, 1.57m, 0m, 1.57m);
        return descriptor;
    }


    [TestMethod]
    public void RoundedLineTotalsWithFourDecimalUnitPricesAreAccepted()
    {
        var descriptor = CreateInvoiceWithFourDecimalUnitPrices();

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Messages));
    }


    [TestMethod]
    public void DeclaredLineTotalDeviatingFromRecalculationIsReported()
    {
        var descriptor = CreateInvoiceWithFourDecimalUnitPrices(declaredLineTotal: 0.35m);
        descriptor.SetTotals(1.34m, 0m, 0m, 1.34m, 0.25m, 1.59m, 0m, 1.59m);
        descriptor.Taxes[0].BasisAmount = 1.34m;

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BT-131", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void DeclaredLineTotalWithMoreThanTwoDecimalsIsReported()
    {
        var descriptor = CreateInvoiceWithFourDecimalUnitPrices(declaredLineTotal: 0.3333m);

        var result = InvoiceValidator.Validate(descriptor, ZUGFeRDVersion.Version23);

        Assert.IsFalse(result.IsValid);
        Assert.Contains(message => message.Contains("BR-DEC-23", StringComparison.Ordinal), result.Messages);
    }


    [TestMethod]
    public void GetDesignatedProductClassificationsByClassCodeIgnoresClassificationsWithoutClassCode()
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        var item = descriptor.TradeLineItems[0];
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS);
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, classCode: "1234");

        var result = item.GetDesignatedProductClassificationsByClassCode("1234");

        Assert.HasCount(1, result);
        Assert.AreEqual("1234", result[0].ClassCode);
    }
}
