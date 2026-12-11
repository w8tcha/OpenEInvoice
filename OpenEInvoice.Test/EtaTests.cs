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
using System.Text.Json;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Egyptian electronic invoice of the ETA (JSON, document type version 1.0)
/// </summary>
[TestClass]
public class EtaTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheEtaCalculationRules()
    {
        var root = _Save(_CreateEgyptianInvoice()).RootElement;

        Assert.AreEqual("i", root.GetProperty("documentType").GetString());
        Assert.AreEqual("1.0", root.GetProperty("documentTypeVersion").GetString());
        Assert.AreEqual("2026-12-10T08:30:00Z", root.GetProperty("dateTimeIssued").GetString());
        Assert.AreEqual("4620", root.GetProperty("taxpayerActivityCode").GetString());
        Assert.AreEqual("INV-2026-0042", root.GetProperty("internalID").GetString());
        Assert.AreEqual("B", root.GetProperty("issuer").GetProperty("type").GetString());
        Assert.AreEqual("100324932", root.GetProperty("issuer").GetProperty("id").GetString());
        Assert.AreEqual("0", root.GetProperty("issuer").GetProperty("address").GetProperty("branchID").GetString(), "head office");
        Assert.AreEqual("17", root.GetProperty("issuer").GetProperty("address").GetProperty("buildingNumber").GetString(), "from the street");
        Assert.AreEqual("B", root.GetProperty("receiver").GetProperty("type").GetString());

        var lines = root.GetProperty("invoiceLines");
        Assert.AreEqual(3, lines.GetArrayLength());
        Assert.AreEqual("GS1", lines[0].GetProperty("itemType").GetString());
        Assert.AreEqual("EA", lines[0].GetProperty("unitType").GetString());
        Assert.AreEqual("EGS", lines[1].GetProperty("itemType").GetString());
        Assert.AreEqual("V003", _Tax(lines[2], "T1").GetProperty("subType").GetString(), "exempt");
        Assert.AreEqual("W010", _Tax(lines[1], "T4").GetProperty("subType").GetString());

        // the validation equations of the ETA
        decimal totalSales = 0m, totalDiscount = 0m, net = 0m, vat = 0m, withholding = 0m, total = 0m;
        foreach (var line in lines.EnumerateArray())
        {
            var sales = line.GetProperty("salesTotal").GetDecimal();
            var discount = line.GetProperty("discount").GetProperty("amount").GetDecimal();
            var netTotal = line.GetProperty("netTotal").GetDecimal();
            var t1 = _Tax(line, "T1");
            var t4 = line.GetProperty("taxableItems").EnumerateArray().Where(t => t.GetProperty("taxType").GetString() == "T4").ToList();
            Assert.AreEqual(Math.Round(line.GetProperty("quantity").GetDecimal() * line.GetProperty("unitValue").GetProperty("amountEGP").GetDecimal(), 5), sales);
            Assert.AreEqual(sales - discount, netTotal);
            Assert.AreEqual(Math.Round(netTotal * t1.GetProperty("rate").GetDecimal() / 100m, 5, MidpointRounding.AwayFromZero), t1.GetProperty("amount").GetDecimal());
            foreach (var w in t4)
            {
                Assert.AreEqual(Math.Round(netTotal * w.GetProperty("rate").GetDecimal() / 100m, 5, MidpointRounding.AwayFromZero), w.GetProperty("amount").GetDecimal());
            }
            var lineWithholding = t4.Sum(w => w.GetProperty("amount").GetDecimal());
            Assert.AreEqual(netTotal + t1.GetProperty("amount").GetDecimal() - lineWithholding, line.GetProperty("total").GetDecimal());
            totalSales += sales;
            totalDiscount += discount;
            net += netTotal;
            vat += t1.GetProperty("amount").GetDecimal();
            withholding += lineWithholding;
            total += line.GetProperty("total").GetDecimal();
        }
        Assert.AreEqual(totalSales, root.GetProperty("totalSalesAmount").GetDecimal());
        Assert.AreEqual(totalDiscount, root.GetProperty("totalDiscountAmount").GetDecimal());
        Assert.AreEqual(net, root.GetProperty("netAmount").GetDecimal());
        Assert.AreEqual(vat, root.GetProperty("taxTotals")[0].GetProperty("amount").GetDecimal());
        Assert.AreEqual(withholding, root.GetProperty("taxTotals")[1].GetProperty("amount").GetDecimal());
        Assert.AreEqual(total, root.GetProperty("totalAmount").GetDecimal());

        Assert.AreEqual(2200m, totalSales);
        Assert.AreEqual(150m, totalDiscount, "line discount and the document allowance");
        Assert.AreEqual(259m, vat);
        Assert.AreEqual(2261.5641m, total);
    } // !TestInvoiceFollowsTheEtaCalculationRules()


    [TestMethod]
    public void TestRoundTrip()
    {
        var desc = _CreateEgyptianInvoice();
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eta);
        var written = System.Text.Encoding.UTF8.GetString(stream.ToArray());

        stream.Position = 0;
        var loaded = InvoiceDescriptor.Load(stream);

        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("INV-2026-0042", loaded.InvoiceNo);
        Assert.AreEqual("08:30:00", loaded.InvoiceIssueTime);
        Assert.AreEqual("4620", loaded.SellerActivityCode);
        Assert.AreEqual("0", loaded.Seller.BranchID);
        Assert.AreEqual("100324932", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual(3, loaded.GetTradeLineItems().Count);
        Assert.AreEqual("6224000000017", loaded.GetTradeLineItems()[0].GlobalID.ID);
        Assert.AreEqual("EG-100324932-SRV1", loaded.GetTradeLineItems()[1].SellerAssignedID);
        Assert.IsTrue(loaded.GetTradeLineItems()[1].AdditionalTaxes.Single().Withheld);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(259m, loaded.TaxTotalAmount);
        Assert.AreEqual(2261.5641m, loaded.DuePayableAmount);

        using var again = new MemoryStream();
        loaded.Save(again, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eta);
        Assert.AreEqual(written, System.Text.Encoding.UTF8.GetString(again.ToArray()));
    } // !TestRoundTrip()


    [TestMethod]
    public void TestCreditNoteToAForeignBuyerInForeignCurrency()
    {
        var desc = _CreateEgyptianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.InvoiceNo = "CN-7";
        desc.AddInvoiceReferencedDocument("Q2VEGW1ZPF7FMT7EYP2WSGMF10");
        desc.Currency = CurrencyCodes.USD;
        desc.TaxCurrency = CurrencyCodes.EGP;
        desc.TaxExchangeRate = 48.5m;
        desc.SetBuyer("Example Corp", "73301", "Austin", "1 Main Street", CountryCodes.US);
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("US123456789", TaxRegistrationSchemeID.VA);

        var root = _Save(desc).RootElement;

        Assert.AreEqual("c", root.GetProperty("documentType").GetString());
        Assert.AreEqual("Q2VEGW1ZPF7FMT7EYP2WSGMF10", root.GetProperty("references")[0].GetString());
        Assert.AreEqual("F", root.GetProperty("receiver").GetProperty("type").GetString());
        Assert.AreEqual("US123456789", root.GetProperty("receiver").GetProperty("id").GetString());
        var unitValue = root.GetProperty("invoiceLines")[0].GetProperty("unitValue");
        Assert.AreEqual("USD", unitValue.GetProperty("currencySold").GetString());
        Assert.AreEqual(100m, unitValue.GetProperty("amountSold").GetDecimal());
        Assert.AreEqual(4850m, unitValue.GetProperty("amountEGP").GetDecimal());
        Assert.AreEqual(48.5m, unitValue.GetProperty("currencyExchangeRate").GetDecimal());

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"documents\":[" + root.GetRawText() + "]}"));
        var loaded = InvoiceDescriptor.Load(stream);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type, "read from a submission");
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(100m, loaded.GetTradeLineItems()[0].NetUnitPrice);
        Assert.AreEqual("Q2VEGW1ZPF7FMT7EYP2WSGMF10", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteToAForeignBuyerInForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatEtaCannotExpress()
    {
        var noActivity = _CreateEgyptianInvoice();
        noActivity.SellerActivityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noActivity));

        var noItemCode = _CreateEgyptianInvoice();
        noItemCode.AddTradeLineItem("Uncoded", netUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 14m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noItemCode));

        var unknownUnit = _CreateEgyptianInvoice();
        unknownUnit.GetTradeLineItems()[0].UnitCode = QuantityCodes.XBX;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(unknownUnit));

        var creditWithoutReference = _CreateEgyptianInvoice();
        creditWithoutReference.Type = InvoiceType.CreditNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));

        var documentCharge = _CreateEgyptianInvoice();
        documentCharge.AddTradeCharge(null, CurrencyCodes.EGP, 10m, "Freight", TaxTypes.VAT, TaxCategoryCodes.S, 14m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentCharge));
    } // !TestRejectsWhatEtaCannotExpress()


    private static InvoiceDescriptor _CreateEgyptianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-2026-0042", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EGP);
        desc.InvoiceIssueTime = "08:30:00";
        desc.SellerActivityCode = "4620";
        desc.SetSeller("Example Trading SAE", "12611", "Dokki", "Nabil Al Wakad 17", CountryCodes.EG);
        desc.Seller.CountrySubdivisionName = "Giza";
        desc.AddSellerTaxRegistration("100-324-932", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Sample Buyer LLC", "11511", "Cairo", "Tahrir Street", CountryCodes.EG);
        desc.Buyer.CountrySubdivisionName = "Cairo";
        desc.Buyer.BuildingNumber = "5";
        desc.AddBuyerTaxRegistration("200000001", TaxRegistrationSchemeID.VA);
        var goods = desc.AddTradeLineItem("Water heater", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 14m,
            id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "6224000000017"));
        goods.AddSpecifiedTradeAllowance(CurrencyCodes.EGP, 1000m, 50m, "Volume discount");
        var service = desc.AddTradeLineItem("Installation", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 14m,
            sellerAssignedID: "EG-100324932-SRV1");
        service.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.IND, Withheld = true, SchemeName = "W010", Percent = 5m });
        desc.AddTradeLineItem("Bread", netUnitPrice: 20m, unitCode: QuantityCodes.KGM, billedQuantity: 10m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m,
            id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "6224000000024"));
        desc.AddTradeAllowance(null, CurrencyCodes.EGP, 100m, "Loyalty discount", TaxTypes.VAT, TaxCategoryCodes.S, 14m);
        return desc;
    } // !_CreateEgyptianInvoice()


    private static JsonElement _Tax(JsonElement line, string type) => line.GetProperty("taxableItems").EnumerateArray().First(t => t.GetProperty("taxType").GetString() == type);


    private static JsonDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eta);
        return JsonDocument.Parse(stream.ToArray());
    } // !_Save()
} // !EtaTests
