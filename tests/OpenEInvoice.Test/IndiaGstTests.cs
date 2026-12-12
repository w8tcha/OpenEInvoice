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
/// Tests for the Indian GST e-invoice (JSON, schema INV-01 1.1)
/// </summary>
[TestClass]
public class IndiaGstTests : TestBase
{
    [TestMethod]
    public void TestInterStateInvoice()
    {
        var json = _Save(_CreateIndianInvoice());
        var root = json.RootElement;

        Assert.AreEqual("1.1", root.GetProperty("Version").GetString());
        Assert.AreEqual("GST", root.GetProperty("TranDtls").GetProperty("TaxSch").GetString());
        Assert.AreEqual("B2B", root.GetProperty("TranDtls").GetProperty("SupTyp").GetString());
        Assert.AreEqual("INV", root.GetProperty("DocDtls").GetProperty("Typ").GetString());
        Assert.AreEqual("INV/2026/0042", root.GetProperty("DocDtls").GetProperty("No").GetString());
        Assert.AreEqual("10/12/2026", root.GetProperty("DocDtls").GetProperty("Dt").GetString());
        Assert.AreEqual("29", root.GetProperty("SellerDtls").GetProperty("Stcd").GetString(), "state from the GSTIN");
        Assert.AreEqual(560001, root.GetProperty("SellerDtls").GetProperty("Pin").GetInt32());
        Assert.AreEqual("27", root.GetProperty("BuyerDtls").GetProperty("Pos").GetString());

        var items = root.GetProperty("ItemList");
        Assert.AreEqual(3, items.GetArrayLength());
        var bolts = items[0];
        Assert.AreEqual("73181500", bolts.GetProperty("HsnCd").GetString());
        Assert.AreEqual("N", bolts.GetProperty("IsServc").GetString());
        Assert.AreEqual("PCS", bolts.GetProperty("Unit").GetString());
        Assert.AreEqual(5000m, bolts.GetProperty("TotAmt").GetDecimal());
        Assert.AreEqual(311.29m, bolts.GetProperty("Discount").GetDecimal(), "item discount and the share of the document allowance");
        Assert.AreEqual(4688.71m, bolts.GetProperty("AssAmt").GetDecimal());
        Assert.AreEqual(843.97m, bolts.GetProperty("IgstAmt").GetDecimal(), "IGST between states");
        Assert.AreEqual(0m, bolts.GetProperty("CgstAmt").GetDecimal());
        Assert.AreEqual("Y", items[1].GetProperty("IsServc").GetString(), "SAC code of a service");
        Assert.AreEqual(250m, items[2].GetProperty("CesAmt").GetDecimal());

        var totals = root.GetProperty("ValDtls");
        Assert.AreEqual(12650m, totals.GetProperty("AssVal").GetDecimal());
        Assert.AreEqual(1627m, totals.GetProperty("IgstVal").GetDecimal());
        Assert.AreEqual(250m, totals.GetProperty("CesVal").GetDecimal());
        Assert.AreEqual(14527m, totals.GetProperty("TotInvVal").GetDecimal());
        Assert.AreEqual(30, root.GetProperty("PayDtls").GetProperty("CrDay").GetInt32());
        Assert.AreEqual("PO-7781", root.GetProperty("RefDtls").GetProperty("ContrDtls")[0].GetProperty("PORefr").GetString());
    } // !TestInterStateInvoice()


    [TestMethod]
    public void TestIntraStateInvoiceSplitsCgstAndSgst()
    {
        var desc = _CreateIndianInvoice();
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("29AABCS1234B1Z2", TaxRegistrationSchemeID.VA);

        var root = _Save(desc).RootElement;

        var bolts = root.GetProperty("ItemList")[0];
        Assert.AreEqual(0m, bolts.GetProperty("IgstAmt").GetDecimal());
        Assert.AreEqual(421.98m, bolts.GetProperty("CgstAmt").GetDecimal());
        Assert.AreEqual(421.98m, bolts.GetProperty("SgstAmt").GetDecimal());
        Assert.AreEqual(813.5m, root.GetProperty("ValDtls").GetProperty("CgstVal").GetDecimal());
        Assert.AreEqual(813.5m, root.GetProperty("ValDtls").GetProperty("SgstVal").GetDecimal());
        Assert.AreEqual(14527m, root.GetProperty("ValDtls").GetProperty("TotInvVal").GetDecimal());
    } // !TestIntraStateInvoiceSplitsCgstAndSgst()


    [TestMethod]
    public void TestRoundTrip()
    {
        var desc = _CreateIndianInvoice();
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.IndiaGst);
        var written = stream.ToArray();

        stream.Position = 0;
        var loaded = InvoiceDescriptor.Load(stream);

        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("INV/2026/0042", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("29AAACE1234A1Z5", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("Karnataka", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual(3, loaded.GetTradeLineItems().Count);
        Assert.AreEqual("73181500", loaded.GetTradeLineItems()[0].GetDesignatedProductClassifications()[0].ClassCode);
        Assert.AreEqual(4688.71m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual("CESS", loaded.GetTradeLineItems()[2].AdditionalTaxes.Single().SchemeName);
        Assert.AreEqual(1877m, loaded.TaxTotalAmount);
        Assert.AreEqual(14527m, loaded.DuePayableAmount);
        Assert.AreEqual(new DateTime(2027, 1, 9, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);

        using var again = new MemoryStream();
        loaded.Save(again, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.IndiaGst);
        Assert.AreEqual(System.Text.Encoding.UTF8.GetString(written), System.Text.Encoding.UTF8.GetString(again.ToArray()));
    } // !TestRoundTrip()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateIndianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.InvoiceNo = "CN/2026/7";
        desc.AddNote("Returned goods");
        desc.AddInvoiceReferencedDocument("INV/2026/0040", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var root = _Save(desc).RootElement;

        Assert.AreEqual("CRN", root.GetProperty("DocDtls").GetProperty("Typ").GetString());
        Assert.AreEqual("Returned goods", root.GetProperty("RefDtls").GetProperty("InvRm").GetString());
        Assert.AreEqual("INV/2026/0040", root.GetProperty("RefDtls").GetProperty("PrecDocDtls")[0].GetProperty("InvNo").GetString());
        Assert.AreEqual("01/12/2026", root.GetProperty("RefDtls").GetProperty("PrecDocDtls")[0].GetProperty("InvDt").GetString());
    } // !TestCreditNote()


    [TestMethod]
    public void TestExportInForeignCurrency()
    {
        var desc = _CreateIndianInvoice(false);
        desc.Currency = CurrencyCodes.USD;
        desc.TaxCurrency = CurrencyCodes.INR;
        desc.TaxExchangeRate = 83.25m;
        desc.SetBuyer("Example Corp", "73301", "Austin", "1 Main Street", CountryCodes.US);
        desc.BuyerTaxRegistration.Clear();
        foreach (var line in desc.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.G;
            line.TaxPercent = 0m;
            line.AdditionalTaxes.Clear();
        }

        var root = _Save(desc).RootElement;

        Assert.AreEqual("EXPWOP", root.GetProperty("TranDtls").GetProperty("SupTyp").GetString());
        Assert.AreEqual("URP", root.GetProperty("BuyerDtls").GetProperty("Gstin").GetString());
        Assert.AreEqual("96", root.GetProperty("BuyerDtls").GetProperty("Pos").GetString());
        Assert.AreEqual(999999, root.GetProperty("BuyerDtls").GetProperty("Pin").GetInt32());
        Assert.AreEqual(1040.625m, root.GetProperty("ItemList")[0].GetProperty("UnitPrice").GetDecimal(), "price in INR");
        Assert.AreEqual(1082250m, root.GetProperty("ValDtls").GetProperty("TotInvVal").GetDecimal());
        Assert.AreEqual(13000m, root.GetProperty("ValDtls").GetProperty("TotInvValFc").GetDecimal());
        Assert.AreEqual("USD", root.GetProperty("ExpDtls").GetProperty("ForCur").GetString());
        Assert.AreEqual("US", root.GetProperty("ExpDtls").GetProperty("CntCode").GetString());
    } // !TestExportInForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatTheGstInvoiceCannotExpress()
    {
        var noHsn = _CreateIndianInvoice();
        noHsn.AddTradeLineItem("Unclassified", netUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noHsn));

        var unregisteredBuyer = _CreateIndianInvoice();
        unregisteredBuyer.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(unregisteredBuyer));

        var wrongRate = _CreateIndianInvoice();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 19m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var itemCharge = _CreateIndianInvoice();
        itemCharge.GetTradeLineItems()[0].AddSpecifiedTradeCharge(CurrencyCodes.INR, 5000m, 50m, "Packing");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(itemCharge));

        var longNumber = _CreateIndianInvoice();
        longNumber.InvoiceNo = "INVOICE-2026-000000042";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(longNumber));
    } // !TestRejectsWhatTheGstInvoiceCannotExpress()


    [TestMethod]
    public void TestXmlIsNotTakenForTheGstInvoice()
    {
        using var xml = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice><TranDtls/><DocDtls/><ItemList/></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorIndiaGstReader().IsReadableByThisReaderVersion(xml));
    } // !TestXmlIsNotTakenForTheGstInvoice()


    private static InvoiceDescriptor _CreateIndianInvoice(bool allowances = true)
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV/2026/0042", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.INR);
        desc.SetSeller("Example Traders Private Limited", "560001", "Bengaluru", "12 MG Road", CountryCodes.IN);
        desc.Seller.CountrySubdivisionName = "Karnataka";
        desc.AddSellerTaxRegistration("29AAACE1234A1Z5", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact(phoneno: "9876543210", emailAddress: "billing@traders.example");
        desc.SetBuyer("Sample Buyer Industries Ltd", "400001", "Mumbai", "45 Marine Drive", CountryCodes.IN);
        desc.AddBuyerTaxRegistration("27AABCS1234B1Z2", TaxRegistrationSchemeID.VA);
        var bolts = desc.AddTradeLineItem("Steel bolts", netUnitPrice: 12.5m, unitCode: QuantityCodes.H87, billedQuantity: 400m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
        bolts.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "73181500");
        var service = desc.AddTradeLineItem("Installation service", netUnitPrice: 1500m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m);
        service.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "998719");
        var coal = desc.AddTradeLineItem("Coal", netUnitPrice: 5000m, unitCode: QuantityCodes.TNE, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        coal.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "2701");
        coal.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "CESS", Percent = 5m });
        if (allowances)
        {
            bolts.AddSpecifiedTradeAllowance(CurrencyCodes.INR, 5000m, 250m, "Volume discount");
            desc.AddTradeAllowance(null, CurrencyCodes.INR, 100m, "Loyalty discount", TaxTypes.VAT, TaxCategoryCodes.S, 18m);
        }
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddTradePaymentTerms("30 days", new DateTime(2027, 1, 9, 0, 0, 0, DateTimeKind.Unspecified));
        desc.OrderNo = "PO-7781";
        return desc;
    } // !_CreateIndianInvoice()


    private static JsonDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.IndiaGst);
        return JsonDocument.Parse(stream.ToArray());
    } // !_Save()
} // !IndiaGstTests
