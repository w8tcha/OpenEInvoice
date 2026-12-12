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
/// Tests for the Kazakh electronic invoice (ESF, InvoiceV2)
/// </summary>
[TestClass]
public class EsfTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice("1001", InvoiceType.Invoice));

        Assert.AreEqual("invoiceContainer", doc.DocumentElement!.LocalName);
        Assert.AreEqual("esf", doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("20.11.2026", _Value(doc, "//v2:invoice/date"));
        Assert.AreEqual("ORDINARY_INVOICE", _Value(doc, "//v2:invoice/invoiceType"));
        Assert.AreEqual("1001", _Value(doc, "//v2:invoice/num"));
        Assert.AreEqual("Иванов Иван Иванович", _Value(doc, "//v2:invoice/operatorFullname"));
        Assert.AreEqual("19.11.2026", _Value(doc, "//v2:invoice/turnoverDate"));
        Assert.IsNull(_Value(doc, "//v2:invoice/relatedInvoice/num"));
        Assert.AreEqual("123456789011", _Value(doc, "//customer/tin"));
        Assert.AreEqual("050000, Алматы, пр. Абая, 1", _Value(doc, "//customer/address"));
        Assert.AreEqual("true", _Value(doc, "//deliveryTerm/hasContract"));
        Assert.AreEqual("517", _Value(doc, "//deliveryTerm/contractNum"));
        Assert.AreEqual("123456789021", _Value(doc, "//seller/tin"), "the BIN without the country prefix");
        Assert.AreEqual("KZ32914398914BC31725", _Value(doc, "//seller/iik"));
        Assert.AreEqual("SABRKZKA", _Value(doc, "//seller/bik"));

        // goods with their TN VED code, a discounted service and an exempt service
        Assert.AreEqual("5", _Value(doc, "//product[1]/truOriginCode"));
        Assert.AreEqual("3004200002", _Value(doc, "//product[1]/unitCode"));
        Assert.AreEqual("796", _Value(doc, "//product[1]/unitNomenclature"));
        Assert.AreEqual("936", _Value(doc, "//product[1]/ndsAmount"));
        Assert.AreEqual("6", _Value(doc, "//product[2]/truOriginCode"), "works and services");
        Assert.AreEqual("356", _Value(doc, "//product[2]/unitNomenclature"));
        Assert.AreEqual("43500", _Value(doc, "//product[2]/priceWithoutTax"), "the line discount is deducted");
        Assert.AreEqual("14500", _Value(doc, "//product[2]/unitPrice"));
        Assert.AreEqual("48720", _Value(doc, "//product[2]/priceWithTax"));
        Assert.IsNull(_Value(doc, "//product[3]/ndsRate"), "exempt");
        Assert.AreEqual("0", _Value(doc, "//product[3]/ndsAmount"));
        Assert.AreEqual("6156", _Value(doc, "//productSet/totalNdsAmount"));
        Assert.AreEqual("56300", _Value(doc, "//productSet/totalPriceWithoutTax"));
        Assert.AreEqual("62456", _Value(doc, "//productSet/totalPriceWithTax"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripOfInvoiceAndAdditionalInvoice()
    {
        var doc = _Save(_CreateInvoice("1001", InvoiceType.Invoice));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("1001", loaded.InvoiceNo);
        Assert.AreEqual(6156m, loaded.TaxTotalAmount);
        Assert.AreEqual(62456m, loaded.GrandTotalAmount);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the invoice is written again unchanged");

        doc = _Save(_CreateInvoice("1002", InvoiceType.CreditNote));
        Assert.AreEqual("ADDITIONAL_INVOICE", _Value(doc, "//v2:invoice/invoiceType"));
        Assert.AreEqual("1001", _Value(doc, "//relatedInvoice/num"));
        Assert.AreEqual("01.11.2026", _Value(doc, "//relatedInvoice/date"));
        Assert.AreEqual("-2", _Value(doc, "//product[1]/quantity"), "the reduction is negative");
        Assert.AreEqual("-7800", _Value(doc, "//product[1]/priceWithoutTax"));
        Assert.AreEqual("-6156", _Value(doc, "//productSet/totalNdsAmount"));
        loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(56300m, loaded.TaxBasisAmount, "positive amounts");
        Assert.AreEqual("1001", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);

        var debit = _CreateInvoice("1003", InvoiceType.DebitNote);
        loaded = _Load(_Save(debit));
        Assert.AreEqual(InvoiceType.DebitNote, loaded.Type);
    } // !TestRoundTripOfInvoiceAndAdditionalInvoice()


    [TestMethod]
    public void TestExportInForeignCurrency()
    {
        var export = _CreateInvoice("1004", InvoiceType.Invoice);
        export.Buyer = new Party { Name = "Muster GmbH", City = "Berlin", Country = CountryCodes.DE };
        export.BuyerTaxRegistration.Clear();
        export.Currency = CurrencyCodes.EUR;
        export.TaxExchangeRate = 540.12m;
        foreach (var line in export.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.Z;
            line.TaxPercent = 0m;
        }

        var doc = _Save(export);
        Assert.AreEqual("DE", _Value(doc, "//customer/countryCode"));
        Assert.AreEqual("NONRESIDENT", _Value(doc, "//customer/statuses/status"));
        Assert.IsNull(_Value(doc, "//customer/tin"));
        Assert.AreEqual("EUR", _Value(doc, "//productSet/currencyCode"));
        Assert.AreEqual("540.12", _Value(doc, "//productSet/currencyRate"));
        Assert.AreEqual("0", _Value(doc, "//product[1]/ndsRate"), "zero-rated");
        Assert.AreEqual("0", _Value(doc, "//productSet/totalNdsAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.Currency);
        Assert.AreEqual(540.12m, loaded.TaxExchangeRate);
        Assert.AreEqual(CountryCodes.DE, loaded.Buyer.Country);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.GetTradeLineItems()[0].TaxCategoryCode);
    } // !TestExportInForeignCurrency()


    [TestMethod]
    public void TestMissingDataIsRejected()
    {
        var number = _CreateInvoice("A-1", InvoiceType.Invoice);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(number), "digits only");

        var withoutBin = _CreateInvoice("1", InvoiceType.Invoice);
        withoutBin.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutBin));

        var buyerWithoutBin = _CreateInvoice("1", InvoiceType.Invoice);
        buyerWithoutBin.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(buyerWithoutBin), "a Kazakh buyer needs its BIN");

        var withoutRate = _CreateInvoice("1", InvoiceType.Invoice);
        withoutRate.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutRate), "exchange rate");

        var fraction = _CreateInvoice("1", InvoiceType.Invoice);
        fraction.GetTradeLineItems()[0].TaxPercent = 12.5m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(fraction));

        var documentAllowance = _CreateInvoice("1", InvoiceType.Invoice);
        documentAllowance.AddTradeAllowance(1000m, CurrencyCodes.KZT, 100m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentAllowance));

        var withoutOriginal = _CreateInvoice("2", InvoiceType.CreditNote);
        withoutOriginal.GetInvoiceReferencedDocuments().Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutOriginal));

        var other = _CreateInvoice("1", InvoiceType.Invoice);
        other.Type = InvoiceType.SelfBilledInvoice;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(other));
    } // !TestMissingDataIsRejected()


    private static InvoiceDescriptor _CreateInvoice(string no, InvoiceType type)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.KZT);
        desc.Type = type;
        desc.ActualDeliveryDate = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Unspecified);
        desc.SellerContact = new Contact { Name = "Иванов Иван Иванович" };
        desc.SetSeller("ТОО \"Пример\"", "010000", "Астана", "ул. Кошкарбаева, 66", CountryCodes.KZ);
        desc.AddSellerTaxRegistration("KZ123456789021", TaxRegistrationSchemeID.VA);
        desc.AddCreditorFinancialAccount("KZ32914398914BC31725", "SABRKZKA", bankName: "АО Банк");
        desc.SetBuyer("ИП Покупатель", "050000", "Алматы", "пр. Абая, 1", CountryCodes.KZ);
        desc.AddBuyerTaxRegistration("123456789011", TaxRegistrationSchemeID.VA);
        desc.ContractReferencedDocument = new ContractReferencedDocument { ID = "517", IssueDateTime = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Unspecified) };
        var goods = desc.AddTradeLineItem("Раствор питьевой 25 мл", netUnitPrice: 3900m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        goods.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "3004200002");
        var service = desc.AddTradeLineItem("Консультационные услуги", netUnitPrice: 15000m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        service.AddSpecifiedTradeAllowance(CurrencyCodes.KZT, 45000m, 1500m, "Скидка", AllowanceReasonCodes.Discount);
        desc.AddTradeLineItem("Медицинские услуги", netUnitPrice: 5000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        if (type != InvoiceType.Invoice)
        {
            desc.AddInvoiceReferencedDocument("1001", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        }
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EsfKazakhstan);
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


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var manager = new XmlNamespaceManager(doc.NameTable);
        manager.AddNamespace("v2", "v2.esf");
        return doc.SelectSingleNode(xpath, manager)?.InnerText;
    } // !_Value()
} // !EsfTests
