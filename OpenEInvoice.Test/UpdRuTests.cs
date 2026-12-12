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
using System.Xml;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the universal transfer document (УПД, format 5.03) of Russia
/// </summary>
[TestClass]
public class UpdRuTests : TestBase
{
    private static readonly InvoiceFormatOptions _Options = InvoiceOptionsBuilder.Create().UseUpdRu(new UpdRuSettings { SignerPosition = "Генеральный директор" }).Build();


    [TestMethod]
    public void TestTransferDocument()
    {
        var bytes = _Bytes(_CreateInvoice());
        var file = _File(bytes);
        var document = file.SelectSingleNode("Документ")!;

        Assert.AreEqual("<?xml version=\"1.0\" encoding=\"windows-1251\"?>", Encoding.ASCII.GetString(bytes, 0, 45));
        Assert.AreEqual("ON_NSCHFDOPPR_5012345678501201001_7712345678771201001_20261210_3f2b8a4e-1c2d-4e5f-9a8b-7c6d5e4f3a2b", _Attribute(file, "ИдФайл"));
        Assert.AreEqual("5.03", _Attribute(file, "ВерсФорм"));
        Assert.AreEqual("1115131", _Attribute(document, "КНД"));
        Assert.AreEqual("СЧФДОП", _Attribute(document, "Функция"));
        Assert.AreEqual("10.12.2026", _Attribute(document, "ДатаИнфПр"));
        Assert.AreEqual("14.05.30", _Attribute(document, "ВремИнфПр"));
        Assert.AreEqual("УПД-125", _Attribute(document.SelectSingleNode("СвСчФакт")!, "НомерДок"));

        var seller = document.SelectSingleNode("СвСчФакт/СвПрод/ИдСв/СвЮЛУч")!;
        Assert.AreEqual("7712345678", _Attribute(seller, "ИННЮЛ"));
        Assert.AreEqual("771201001", _Attribute(seller, "КПП"));
        Assert.AreEqual("643", _Attribute(document.SelectSingleNode("СвСчФакт/СвПрод/Адрес/АдрИнф")!, "КодСтр"));
        Assert.AreEqual("044525225", _Attribute(document.SelectSingleNode("СвСчФакт/СвПрод/БанкРекв/СвБанк")!, "БИК"));
        Assert.AreEqual("5012345678", _Attribute(document.SelectSingleNode("СвСчФакт/СвПокуп/ИдСв/СвЮЛУч")!, "ИННЮЛ"));
        Assert.AreEqual("643", _Attribute(document.SelectSingleNode("СвСчФакт/ДенИзм")!, "КодОКВ"));

        var first = document.SelectSingleNode("ТаблСчФакт/СведТов[@НомСтр='1']")!;
        Assert.AreEqual("796", _Attribute(first, "ОКЕИ_Тов"));
        Assert.AreEqual("99000.00", _Attribute(first, "СтТовБезНДС"), "2 x 50000 less a discount of 1000");
        Assert.AreEqual("22%", _Attribute(first, "НалСт"));
        Assert.AreEqual("21780.00", first.SelectSingleNode("СумНал/СумНал")!.InnerText);
        Assert.AreEqual("04006381333931", _Attribute(first.SelectSingleNode("ДопСведТов")!, "ГТИН"));
        var second = document.SelectSingleNode("ТаблСчФакт/СведТов[@НомСтр='2']")!;
        Assert.AreEqual("299.44", _Attribute(second, "СтТовБезНДС"));
        Assert.AreEqual("29.94", second.SelectSingleNode("СумНал/СумНал")!.InnerText);
        var third = document.SelectSingleNode("ТаблСчФакт/СведТов[@НомСтр='3']")!;
        Assert.AreEqual("без НДС", _Attribute(third, "НалСт"));
        Assert.AreEqual("без НДС", third.SelectSingleNode("СумНал/БезНДС")!.InnerText);
        Assert.AreEqual("539", _Attribute(third, "ОКЕИ_Тов"));

        var totals = document.SelectSingleNode("ТаблСчФакт/ВсегоОпл")!;
        Assert.AreEqual("100799.44", _Attribute(totals, "СтТовБезНДСВсего"));
        Assert.AreEqual("122609.38", _Attribute(totals, "СтТовУчНалВсего"));
        Assert.AreEqual("21809.94", totals.SelectSingleNode("СумНалВсего/СумНал")!.InnerText);

        var transfer = document.SelectSingleNode("СвПродПер/СвПер")!;
        Assert.AreEqual("09.12.2026", _Attribute(transfer, "ДатаПер"));
        Assert.AreEqual("Д-17", _Attribute(transfer.SelectSingleNode("ОснПер")!, "РеквНомерДок"));
        Assert.AreEqual("Иванович", _Attribute(document.SelectSingleNode("Подписант/ФИО")!, "Отчество"));
    } // !TestTransferDocument()


    [TestMethod]
    public void TestReadWrittenDocument()
    {
        var bytes = _Bytes(_CreateInvoice());
        var read = InvoiceDescriptor.Load(new MemoryStream(bytes));

        Assert.AreEqual("УПД-125", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate);
        Assert.AreEqual("ООО «Пример»", read.Seller.Name);
        Assert.AreEqual(CountryCodes.RU, read.Buyer.Country);
        Assert.AreEqual(3, read.GetTradeLineItems().Count);
        Assert.AreEqual(1000m, read.GetTradeLineItems()[0].GetSpecifiedTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(100799.44m, read.LineTotalAmount);
        Assert.AreEqual(21809.94m, read.TaxTotalAmount);
        Assert.AreEqual(122609.38m, read.GrandTotalAmount);
        CollectionAssert.AreEqual(bytes, _Bytes(read), "reading and writing again gives the same document");
    } // !TestReadWrittenDocument()


    [TestMethod]
    public void TestEntrepreneurAndForeignBuyer()
    {
        var entrepreneur = _CreateInvoice();
        entrepreneur.Buyer = new Party { Name = "Петров Пётр Петрович", City = "Санкт-Петербург", Street = "Невский пр., 5", Country = CountryCodes.RU };
        entrepreneur.BuyerTaxRegistration.Clear();
        entrepreneur.AddBuyerTaxRegistration("781234567890", TaxRegistrationSchemeID.VA);
        var buyer = _File(_Bytes(entrepreneur)).SelectSingleNode("Документ/СвСчФакт/СвПокуп/ИдСв/СвИП")!;
        Assert.AreEqual("781234567890", _Attribute(buyer, "ИННФЛ"));
        Assert.AreEqual("Пётр", _Attribute(buyer.SelectSingleNode("ФИО")!, "Имя"));

        var foreign = _CreateInvoice();
        foreign.Buyer = new Party { Name = "ТОО Казах", City = "Алматы", Street = "пр. Абая, 10", Country = CountryCodes.KZ };
        foreign.BuyerTaxRegistration.Clear();
        var file = _File(_Bytes(foreign));
        var other = file.SelectSingleNode("Документ/СвСчФакт/СвПокуп/ИдСв/СвИнНеУч")!;
        Assert.AreEqual("398", _Attribute(other, "КодСтр"));
        Assert.AreEqual("Казахстан", _Attribute(other, "НаимСтран"));
        StringAssert.StartsWith(_Attribute(file, "ИдФайл"), "ON_NSCHFDOPPR_0_7712345678771201001_");
    } // !TestEntrepreneurAndForeignBuyer()


    [TestMethod]
    public void TestRejects()
    {
        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        _AssertRejected(credit, "УКД");

        var noInn = _CreateInvoice();
        noInn.SellerTaxRegistration.Clear();
        _AssertRejected(noInn, "INN");

        var rate = _CreateInvoice();
        rate.GetTradeLineItems()[1].TaxPercent = 19m;
        _AssertRejected(rate, "VAT rate");

        var currency = _CreateInvoice();
        currency.Currency = CurrencyCodes.SEK;
        _AssertRejected(currency, "OKV");

        var signer = _CreateInvoice();
        signer.SellerContact = new Contact { Name = "Иванов" };
        _AssertRejected(signer, "signer");
    } // !TestRejects()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("УПД-125", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.RUB);
        desc.InvoiceIssueTime = "14:05:30";
        desc.UniversallyUniqueIdentifier = "3f2b8a4e-1c2d-4e5f-9a8b-7c6d5e4f3a2b";
        desc.Seller = new Party { Name = "ООО «Пример»", Postcode = "123456", City = "Москва", Street = "ул. Тверская, д. 1", Country = CountryCodes.RU };
        desc.AddSellerTaxRegistration("7712345678", TaxRegistrationSchemeID.VA);
        desc.AddSellerTaxRegistration("771201001", TaxRegistrationSchemeID.FC);
        desc.SellerContact = new Contact { Name = "Иванов Иван Иванович", PhoneNo = "+7 495 123-45-67", EmailAddress = "info@example.ru" };
        desc.AddCreditorFinancialAccount(null, "044525225", "40702810900000000001", bankName: "ПАО Банк");
        desc.Buyer = new Party { Name = "АО «Покупатель»", Postcode = "141000", CountrySubdivisionName = "Московская обл.", City = "Мытищи", Street = "ул. Мира, 3", Country = CountryCodes.RU };
        desc.AddBuyerTaxRegistration("5012345678", TaxRegistrationSchemeID.VA);
        desc.AddBuyerTaxRegistration("501201001", TaxRegistrationSchemeID.FC);
        desc.SetContractReferencedDocument("Д-17", new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified));
        desc.ActualDeliveryDate = new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Unspecified);
        desc.AddNote("Оплата в течение 10 дней");
        var laptop = desc.AddTradeLineItem("1", "Ноутбук", netUnitPrice: 50000m, unitCode: QuantityCodes.H87, billedQuantity: 2m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 22m,
            sellerAssignedID: "NB-01", id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4006381333931"));
        laptop.AddSpecifiedTradeAllowance(CurrencyCodes.RUB, null, 1000m, null, null);
        desc.AddTradeLineItem("2", "Сахар", netUnitPrice: 85.555m, unitCode: QuantityCodes.KGM, billedQuantity: 3.5m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        var training = desc.AddTradeLineItem("3", "Обучение", netUnitPrice: 1500m, unitCode: QuantityCodes.C62, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        training.AddApplicableProductCharacteristic("OKEI", "539");
        training.AddApplicableProductCharacteristic("unitName", "чел.ч");
        return desc;
    } // !_CreateInvoice()


    private static void _AssertRejected(InvoiceDescriptor desc, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UpdRu, _Options));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    private static byte[] _Bytes(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UpdRu, _Options);
        return stream.ToArray();
    } // !_Bytes()


    private static XmlNode _File(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var text = Encoding.GetEncoding(1251).GetString(bytes);
        var doc = new XmlDocument();
        doc.LoadXml(text.Substring(text.IndexOf("<Файл", StringComparison.Ordinal)));
        return doc.DocumentElement!;
    } // !_File()


    private static string _Attribute(XmlNode node, string name) => ((XmlElement)node).GetAttribute(name);
} // !UpdRuTests
