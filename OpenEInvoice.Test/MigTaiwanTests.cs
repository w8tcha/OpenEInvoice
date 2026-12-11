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
using System.Xml;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Taiwanese e-invoice (MIG 4.1, F0401 and G0401)
/// </summary>
[TestClass]
public class MigTaiwanTests : TestBase
{
    private const string _InvoiceNs = "urn:GEINV:eInvoiceMessage:F0401:4.1";
    private const string _AllowanceNs = "urn:GEINV:eInvoiceMessage:G0401:4.1";


    [TestMethod]
    public void TestBusinessInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual(_InvoiceNs, doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("KZ10000101", _Value(doc, "//t:Main/t:InvoiceNumber"));
        Assert.AreEqual("20261211", _Value(doc, "//t:Main/t:InvoiceDate"));
        Assert.AreEqual("10:30:00", _Value(doc, "//t:Main/t:InvoiceTime"));
        Assert.AreEqual("12345675", _Value(doc, "//t:Seller/t:Identifier"));
        Assert.AreEqual("台北市中正區重慶南路一段122號", _Value(doc, "//t:Seller/t:Address"), "city and street");
        Assert.AreEqual("王小明", _Value(doc, "//t:Seller/t:PersonInCharge"));
        Assert.AreEqual("04595257", _Value(doc, "//t:Buyer/t:Identifier"));
        Assert.AreEqual("買方股份有限公司", _Value(doc, "//t:Buyer/t:Name"));
        Assert.AreEqual("備註", _Value(doc, "//t:Main/t:MainRemark"));
        Assert.AreEqual("PO-77", _Value(doc, "//t:Main/t:RelateNumber"));
        Assert.AreEqual("07", _Value(doc, "//t:Main/t:InvoiceType"));
        Assert.AreEqual("0", _Value(doc, "//t:Main/t:DonateMark"));
        Assert.AreEqual("Y", _Value(doc, "//t:Main/t:PrintMark"));
        Assert.AreEqual("4321", _Value(doc, "//t:Main/t:RandomNumber"), "the given random number");

        // net prices for a business buyer: 100 × 25 less 100, 3 × 75 at 5 %, 300 exempt
        Assert.AreEqual("24", _Value(doc, "//t:ProductItem[1]/t:UnitPrice"), "the discount is part of the unit price");
        Assert.AreEqual("2400", _Value(doc, "//t:ProductItem[1]/t:Amount"));
        Assert.AreEqual("001", _Value(doc, "//t:ProductItem[1]/t:SequenceNumber"));
        Assert.AreEqual("P-01", _Value(doc, "//t:ProductItem[1]/t:RelateNumber"));
        Assert.AreEqual("1", _Value(doc, "//t:ProductItem[1]/t:TaxType"));
        Assert.AreEqual("3", _Value(doc, "//t:ProductItem[3]/t:TaxType"), "exempt");
        Assert.AreEqual("2625", _Value(doc, "//t:Invoice/t:Amount/t:SalesAmount"));
        Assert.AreEqual("300", _Value(doc, "//t:Invoice/t:Amount/t:FreeTaxSalesAmount"));
        Assert.AreEqual("0", _Value(doc, "//t:Invoice/t:Amount/t:ZeroTaxSalesAmount"));
        Assert.AreEqual("9", _Value(doc, "//t:Invoice/t:Amount/t:TaxType"), "mixed");
        Assert.AreEqual("0.05", _Value(doc, "//t:Invoice/t:Amount/t:TaxRate"));
        Assert.AreEqual("131", _Value(doc, "//t:Invoice/t:Amount/t:TaxAmount"), "rounded to whole dollars");
        Assert.AreEqual("3056", _Value(doc, "//t:Invoice/t:Amount/t:TotalAmount"));
    } // !TestBusinessInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripOfBusinessAndConsumerInvoices()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("KZ10000101", loaded.InvoiceNo);
        Assert.AreEqual("4321", loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("04595257", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(131m, loaded.TaxTotalAmount);
        Assert.AreEqual(3056m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the invoice is written again unchanged");

        var consumer = _CreateBase("KZ10000102");
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        consumer.AddTradeLineItem("咖啡", netUnitPrice: 61.9047619m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        doc = _Save(consumer);
        Assert.AreEqual("0000000000", _Value(doc, "//t:Buyer/t:Identifier"), "consumer");
        Assert.AreEqual("消費者", _Value(doc, "//t:Buyer/t:Name"));
        Assert.AreEqual("65", _Value(doc, "//t:ProductItem/t:UnitPrice"), "consumer prices include the tax");
        Assert.AreEqual("130", _Value(doc, "//t:ProductItem/t:Amount"));
        Assert.AreEqual("130", _Value(doc, "//t:Invoice/t:Amount/t:SalesAmount"));
        Assert.AreEqual("0", _Value(doc, "//t:Invoice/t:Amount/t:TaxAmount"));
        Assert.AreEqual("130", _Value(doc, "//t:Invoice/t:Amount/t:TotalAmount"));
        loaded = _Load(doc);
        Assert.AreEqual(0, loaded.BuyerTaxRegistration.Count);
        Assert.AreEqual(6m, loaded.TaxTotalAmount, "the tax included in 130");
        Assert.AreEqual(130m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTripOfBusinessAndConsumerInvoices()


    [TestMethod]
    public void TestZeroRateAndAllowance()
    {
        var zero = _CreateBase("KZ10000103");
        zero.AddTradeLineItem("外銷機械", netUnitPrice: 100000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m)
            .TaxExemptionReason = "71";
        var doc = _Save(zero);
        Assert.AreEqual("2", _Value(doc, "//t:Main/t:CustomsClearanceMark"), "exported through customs");
        Assert.AreEqual("71", _Value(doc, "//t:Main/t:ZeroTaxRateReason"));
        Assert.AreEqual("2", _Value(doc, "//t:Invoice/t:Amount/t:TaxType"));
        Assert.AreEqual("0", _Value(doc, "//t:Invoice/t:Amount/t:TaxRate"));
        Assert.AreEqual("100000", _Value(doc, "//t:Invoice/t:Amount/t:ZeroTaxSalesAmount"));
        Assert.AreEqual("71", _Load(doc).GetTradeLineItems()[0].TaxExemptionReason);

        var allowance = _CreateBase("ALW1");
        allowance.Type = InvoiceType.CreditNote;
        allowance.AddInvoiceReferencedDocument("KZ10000101", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        allowance.AddTradeLineItem("鉛筆", netUnitPrice: 2m, unitCode: QuantityCodes.C62, billedQuantity: 100m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        doc = _Save(allowance);
        Assert.AreEqual("Allowance", doc.DocumentElement!.LocalName);
        Assert.AreEqual(_AllowanceNs, doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("ALW1", _Value(doc, "//g:Main/g:AllowanceNumber", _AllowanceNs));
        Assert.AreEqual("2", _Value(doc, "//g:Main/g:AllowanceType", _AllowanceNs), "issued by the seller");
        Assert.AreEqual("KZ10000101", _Value(doc, "//g:ProductItem/g:OriginalInvoiceNumber", _AllowanceNs));
        Assert.AreEqual("20261211", _Value(doc, "//g:ProductItem/g:OriginalInvoiceDate", _AllowanceNs));
        Assert.AreEqual("200", _Value(doc, "//g:ProductItem/g:Amount", _AllowanceNs));
        Assert.AreEqual("10", _Value(doc, "//g:ProductItem/g:Tax", _AllowanceNs));
        Assert.AreEqual("10", _Value(doc, "//g:Allowance/g:Amount/g:TaxAmount", _AllowanceNs));
        Assert.AreEqual("200", _Value(doc, "//g:Allowance/g:Amount/g:TotalAmount", _AllowanceNs), "without the tax");
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("KZ10000101", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(210m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestZeroRateAndAllowance()


    [TestMethod]
    public void TestRejectsWhatThePlatformDoesNotAccept()
    {
        var number = _CreateInvoice();
        number.InvoiceNo = "12345";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(number), "two letters and eight digits");

        var dollars = _CreateInvoice();
        dollars.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(dollars));

        var withoutBan = _CreateInvoice();
        withoutBan.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutBan));

        var otherRate = _CreateBase("KZ10000109");
        otherRate.AddTradeLineItem("餐點", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var zeroWithoutReason = _CreateBase("KZ10000110");
        zeroWithoutReason.AddTradeLineItem("外銷", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(zeroWithoutReason));

        var documentAllowance = _CreateInvoice();
        documentAllowance.AddTradeAllowance(2625m, CurrencyCodes.TWD, 25m, "折扣", TaxTypes.VAT, TaxCategoryCodes.S, 5m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentAllowance));

        var withoutOriginal = _CreateBase("ALW2");
        withoutOriginal.Type = InvoiceType.CreditNote;
        withoutOriginal.AddTradeLineItem("鉛筆", netUnitPrice: 2m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutOriginal));

        var debit = _CreateInvoice();
        debit.Type = InvoiceType.DebitNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(debit));
    } // !TestRejectsWhatThePlatformDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.TWD);
        desc.SetSeller("示範股份有限公司", null, "台北市", "中正區重慶南路一段122號", CountryCodes.TW);
        desc.AddSellerTaxRegistration("12345675", TaxRegistrationSchemeID.VA);
        desc.SellerContact = new Contact { Name = "王小明", PhoneNo = "02-2311-3731", EmailAddress = "invoice@demo.com.tw" };
        desc.SetBuyer("買方股份有限公司", null, "新北市", "板橋區中山路一段161號", CountryCodes.TW);
        desc.AddBuyerTaxRegistration("04595257", TaxRegistrationSchemeID.VA);
        desc.UniversallyUniqueIdentifier = "4321";
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("KZ10000101");
        var line = desc.AddTradeLineItem("鉛筆", netUnitPrice: 25m, unitCode: QuantityCodes.C62, billedQuantity: 100m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m, sellerAssignedID: "P-01");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.TWD, 2500m, 100m, null, "折扣");
        desc.AddTradeLineItem("鋼筆", netUnitPrice: 75m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        desc.AddTradeLineItem("書籍", netUnitPrice: 300m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.OrderNo = "PO-77";
        desc.AddNote("備註");
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MigTaiwan);
        var doc = new XmlDocument();
        doc.Load(stream);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Load(XmlDocument doc)
    {
        using var stream = new MemoryStream();
        doc.Save(stream);
        stream.Position = 0;
        return InvoiceDescriptor.Load(stream);
    } // !_Load()


    private static string? _Value(XmlDocument doc, string xpath, string ns = _InvoiceNs)
    {
        var manager = new XmlNamespaceManager(doc.NameTable);
        manager.AddNamespace("t", _InvoiceNs);
        manager.AddNamespace("g", ns);
        return doc.SelectSingleNode(xpath, manager)?.InnerText;
    } // !_Value()
} // !MigTaiwanTests
