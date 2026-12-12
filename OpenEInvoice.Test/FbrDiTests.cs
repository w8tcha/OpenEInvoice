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
using System.Text;
using System.Text.Json;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for Pakistani FBR Digital Invoicing (JSON)
/// </summary>
[TestClass]
public class FbrDiTests : TestBase
{
    [TestMethod]
    public void TestSaleInvoiceOfTheSpecification()
    {
        var options = InvoiceOptionsBuilder.Create().UseFbrDi(new FbrDiSettings { ScenarioId = "SN001" }).Build();
        using var json = JsonDocument.Parse(_Text(_CreateInvoice(), options));
        var root = json.RootElement;

        Assert.AreEqual("Sale Invoice", root.GetProperty("invoiceType").GetString());
        Assert.AreEqual("2025-04-21", root.GetProperty("invoiceDate").GetString());
        Assert.AreEqual("0786909", root.GetProperty("sellerNTNCNIC").GetString());
        Assert.AreEqual("Company 8", root.GetProperty("sellerBusinessName").GetString());
        Assert.AreEqual("Sindh", root.GetProperty("sellerProvince").GetString());
        Assert.AreEqual("Karachi", root.GetProperty("sellerAddress").GetString());
        Assert.AreEqual("1000000000000", root.GetProperty("buyerNTNCNIC").GetString());
        Assert.AreEqual("Registered", root.GetProperty("buyerRegistrationType").GetString());
        Assert.AreEqual("SN001", root.GetProperty("scenarioId").GetString());
        Assert.IsFalse(root.TryGetProperty("invoiceRefNo", out _));

        var item = root.GetProperty("items")[0];
        Assert.AreEqual("0101.2100", item.GetProperty("hsCode").GetString());
        Assert.AreEqual("product Description", item.GetProperty("productDescription").GetString());
        Assert.AreEqual("18%", item.GetProperty("rate").GetString());
        Assert.AreEqual("Numbers, pieces, units", item.GetProperty("uoM").GetString());
        Assert.AreEqual(1m, item.GetProperty("quantity").GetDecimal());
        Assert.AreEqual(1000m, item.GetProperty("valueSalesExcludingST").GetDecimal());
        Assert.AreEqual(180m, item.GetProperty("salesTaxApplicable").GetDecimal());
        Assert.AreEqual(120m, item.GetProperty("furtherTax").GetDecimal());
        Assert.AreEqual(0m, item.GetProperty("salesTaxWithheldAtSource").GetDecimal());
        Assert.AreEqual(1300m, item.GetProperty("totalValues").GetDecimal());
        Assert.AreEqual("Goods at standard rate (default)", item.GetProperty("saleType").GetString());
    } // !TestSaleInvoiceOfTheSpecification()


    [TestMethod]
    public void TestReadAndWriteAgain()
    {
        var desc = _CreateInvoice();
        var exempt = desc.AddTradeLineItem("Wheat", 50m, QuantityCodes.KGM, billedQuantity: 40m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        exempt.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "1001.9900");
        exempt.AddApplicableProductCharacteristic("sroScheduleNo", "6th Schedule");
        exempt.AddApplicableProductCharacteristic("sroItemSerialNo", "12");
        var bags = desc.AddTradeLineItem("Cement", 1000m, QuantityCodes.C62, billedQuantity: 3m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
        bags.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "2523.2900");
        bags.AddApplicableProductCharacteristic("uoM", "Bag");
        bags.AddApplicableProductCharacteristic("saleType", "Cement /Concrete Block");
        bags.AddSpecifiedTradeAllowance(CurrencyCodes.PKR, null, 100m, null, null);
        bags.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "SalesTaxWithheld", Percent = 18m, Withheld = true });
        var first = _Text(desc);

        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(first)));

        Assert.AreEqual(InvoiceType.Invoice, read.Type);
        Assert.AreEqual(CurrencyCodes.PKR, read.Currency);
        Assert.AreEqual("0786909", read.SellerTaxRegistration[0].No);
        Assert.AreEqual("Sindh", read.Seller.CountrySubdivisionName);
        var lines = read.GetTradeLineItems();
        Assert.AreEqual(3, lines.Count);
        Assert.AreEqual(TaxCategoryCodes.E, lines[1].TaxCategoryCode);
        Assert.AreEqual(QuantityCodes.KGM, lines[1].UnitCode);
        Assert.AreEqual("6th Schedule", lines[1].ApplicableProductCharacteristics.Single(c => c.Description == "sroScheduleNo").Value);
        Assert.AreEqual("Bag", lines[2].ApplicableProductCharacteristics.Single(c => c.Description == "uoM").Value);
        Assert.AreEqual(2900m, lines[2].LineTotalAmount);
        Assert.AreEqual(1000m, lines[2].NetUnitPrice);
        // 1000 + 2000 + 2900 excluding tax; 180 + 522 sales tax and 120 further tax; 522 withheld
        Assert.AreEqual(5900m, read.LineTotalAmount);
        Assert.AreEqual(822m, read.TaxTotalAmount);
        Assert.AreEqual(6722m, read.GrandTotalAmount);
        Assert.AreEqual(6200m, read.DuePayableAmount);
        Assert.AreEqual(2, read.Taxes.Count, "18 % standard rate and exempt");

        Assert.AreEqual(first, _Text(read), "reading and writing again gives the same document");
    } // !TestReadAndWriteAgain()


    [TestMethod]
    public void TestDebitNoteToUnregisteredBuyer()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.DebitNote;
        desc.BuyerTaxRegistration.Clear();
        desc.AddInvoiceReferencedDocument("7327556DI1744111990654");

        using var json = JsonDocument.Parse(_Text(desc));
        var root = json.RootElement;

        Assert.AreEqual("Debit Note", root.GetProperty("invoiceType").GetString());
        Assert.AreEqual("7327556DI1744111990654", root.GetProperty("invoiceRefNo").GetString());
        Assert.AreEqual("Unregistered", root.GetProperty("buyerRegistrationType").GetString());
        Assert.IsFalse(root.TryGetProperty("buyerNTNCNIC", out _));
        Assert.IsFalse(root.TryGetProperty("scenarioId", out _), "no scenario in production");

        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(root.GetRawText())));
        Assert.AreEqual(InvoiceType.DebitNote, read.Type);
        Assert.AreEqual("7327556DI1744111990654", read.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(0, read.BuyerTaxRegistration.Count);
    } // !TestDebitNoteToUnregisteredBuyer()


    [TestMethod]
    public void TestRejects()
    {
        var noNtn = _CreateInvoice();
        noNtn.SellerTaxRegistration.Clear();
        noNtn.AddSellerTaxRegistration("12345", TaxRegistrationSchemeID.FC);
        _AssertRejected(noNtn, "7 or 13 digits");

        var noProvince = _CreateInvoice();
        noProvince.Buyer.CountrySubdivisionName = null;
        _AssertRejected(noProvince, "province");

        var noHs = _CreateInvoice();
        noHs.GetTradeLineItems()[0].DesignatedProductClassifications.Clear();
        _AssertRejected(noHs, "HS code");

        var unknownUnit = _CreateInvoice();
        unknownUnit.GetTradeLineItems()[0].UnitCode = QuantityCodes.LTR;
        _AssertRejected(unknownUnit, "uoM");

        var euro = _CreateInvoice();
        euro.Currency = CurrencyCodes.EUR;
        _AssertRejected(euro, "PKR");

        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        _AssertRejected(credit, "not CreditNote");

        var debit = _CreateInvoice();
        debit.Type = InvoiceType.DebitNote;
        _AssertRejected(debit, "original invoice");

        var allowance = _CreateInvoice();
        allowance.AddTradeAllowance(null, CurrencyCodes.PKR, 10m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 18m);
        _AssertRejected(allowance, "document level");
    } // !TestRejects()


    private static void _AssertRejected(InvoiceDescriptor desc, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FbrDi));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    /// <summary>
    /// The sale invoice of the DI technical specification v1.12
    /// </summary>
    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("1", new DateTime(2025, 4, 21, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.PKR);
        desc.Seller = new Party { Name = "Company 8", CountrySubdivisionName = "Sindh", City = "Karachi", Country = CountryCodes.PK };
        desc.AddSellerTaxRegistration("0786909", TaxRegistrationSchemeID.FC);
        desc.Buyer = new Party { Name = "FERTILIZER MANUFAC IRS NEW", CountrySubdivisionName = "Sindh", City = "Karachi", Country = CountryCodes.PK };
        desc.AddBuyerTaxRegistration("1000000000000", TaxRegistrationSchemeID.FC);
        var line = desc.AddTradeLineItem("product Description", 1000m, QuantityCodes.H87, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "0101.2100");
        line.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "FurtherTax", TaxAmount = 120m });
        return desc;
    } // !_CreateInvoice()


    private static string _Text(InvoiceDescriptor desc, InvoiceFormatOptions? options = null)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FbrDi, options);
        return Encoding.UTF8.GetString(stream.ToArray());
    } // !_Text()
} // !FbrDiTests
