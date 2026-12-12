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
/// Tests for the tax invoice (podatkova nakladna, J1201016) of Ukraine
/// </summary>
[TestClass]
public class PnUaTests : TestBase
{
    private static readonly InvoiceFormatOptions _Options = InvoiceOptionsBuilder.Create().UsePnUa(new PnUaSettings { TaxOfficeCode = "2650", SignerTaxNumber = "2345678901" }).Build();


    [TestMethod]
    public void TestTaxInvoice()
    {
        var bytes = _Bytes(_CreateInvoice());
        var body = _Body(bytes);

        Assert.AreEqual("<?xml version=\"1.0\" encoding=\"windows-1251\"?>", Encoding.ASCII.GetString(bytes, 0, 45));
        // Київ in windows-1251
        Assert.IsTrue(_Contains(bytes, [0xCA, 0xE8, 0xBF, 0xE2]));
        var head = body.OwnerDocument!.DocumentElement!.SelectSingleNode("DECLARHEAD")!;
        Assert.AreEqual("12345678", head.SelectSingleNode("TIN")!.InnerText);
        Assert.AreEqual("J12", head.SelectSingleNode("C_DOC")!.InnerText);
        Assert.AreEqual("26", head.SelectSingleNode("C_REG")!.InnerText);
        Assert.AreEqual("50", head.SelectSingleNode("C_RAJ")!.InnerText);
        Assert.AreEqual("10122026", head.SelectSingleNode("D_FILL")!.InnerText);

        Assert.AreEqual("125", body.SelectSingleNode("HNUM")!.InnerText);
        Assert.IsNull(body.SelectSingleNode("HORIG1"));
        Assert.AreEqual("123456789012", body.SelectSingleNode("HKSEL")!.InnerText);
        Assert.AreEqual("210987654321", body.SelectSingleNode("HKBUY")!.InnerText);
        Assert.AreEqual("1", body.SelectSingleNode("HKB")!.InnerText);
        Assert.AreEqual("60533.49", body.SelectSingleNode("R04G11")!.InnerText);
        Assert.AreEqual("9812.66", body.SelectSingleNode("R03G11")!.InnerText);
        Assert.AreEqual("9800.00", body.SelectSingleNode("R03G7")!.InnerText);
        Assert.AreEqual("12.66", body.SelectSingleNode("R03G109")!.InnerText);
        Assert.AreEqual("180.83", body.SelectSingleNode("R01G109")!.InnerText);
        Assert.AreEqual("40.00", body.SelectSingleNode("R01G8")!.InnerText);
        Assert.AreEqual("1500.00", body.SelectSingleNode("R01G10")!.InnerText);

        Assert.AreEqual("8471300000", body.SelectSingleNode("RXXXXG4[@ROWNUM='1']")!.InnerText);
        Assert.AreEqual("2009", body.SelectSingleNode("RXXXXG105_2S[@ROWNUM='1']")!.InnerText);
        Assert.AreEqual("кг", body.SelectSingleNode("RXXXXG4S[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("120.555", body.SelectSingleNode("RXXXXG6[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("12.6581", body.SelectSingleNode("RXXXXG11_10[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("903", body.SelectSingleNode("RXXXXG008[@ROWNUM='3']")!.InnerText);
        Assert.AreEqual("99999999", body.SelectSingleNode("RXXXXG009[@ROWNUM='3']")!.InnerText);
        Assert.AreEqual("85.59.19", body.SelectSingleNode("RXXXXG33[@ROWNUM='3']")!.InnerText);
        Assert.AreEqual("49000.00", body.SelectSingleNode("RXXXXG010[@ROWNUM='1']")!.InnerText);
        Assert.AreEqual("Іваненко Галина", body.SelectSingleNode("HBOS")!.InnerText);
        Assert.AreEqual("п. 197.1.3 ПКУ", body.SelectSingleNode("R003G10S")!.InnerText);
    } // !TestTaxInvoice()


    [TestMethod]
    public void TestReadAndWriteAgain()
    {
        var first = _Bytes(_CreateInvoice());
        var read = InvoiceDescriptor.Load(new MemoryStream(first));

        Assert.AreEqual("125", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate);
        Assert.AreEqual(CurrencyCodes.UAH, read.Currency);
        Assert.AreEqual("ТОВ «Приклад», Київ", read.Seller.Name);
        Assert.AreEqual(4, read.GetTradeLineItems().Count);
        Assert.AreEqual(50720.83m, read.LineTotalAmount);
        Assert.AreEqual(9812.66m, read.TaxTotalAmount);
        Assert.AreEqual(60533.49m, read.GrandTotalAmount);
        Assert.AreEqual(4, read.Taxes.Count);
        Assert.AreEqual(1000m, read.GetTradeLineItems()[0].GetSpecifiedTradeAllowances()[0].ActualAmount);

        CollectionAssert.AreEqual(first, _Bytes(read), "reading and writing again gives the same document");
    } // !TestReadAndWriteAgain()


    [TestMethod]
    public void TestNonPayerAndExport()
    {
        var nonPayer = _CreateInvoice();
        nonPayer.BuyerTaxRegistration.Clear();
        nonPayer.Buyer.Name = null;
        var body = _Body(_Bytes(nonPayer));
        Assert.AreEqual("1", body.SelectSingleNode("HORIG1")!.InnerText);
        Assert.AreEqual("02", body.SelectSingleNode("HTYPR")!.InnerText);
        Assert.AreEqual("Неплатник", body.SelectSingleNode("HNAMEBUY")!.InnerText);
        Assert.AreEqual("100000000000", body.SelectSingleNode("HKBUY")!.InnerText);
        Assert.IsNull(body.SelectSingleNode("HTINBUY"));

        var export = InvoiceDescriptor.CreateInvoice("126/7", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.UAH);
        _SetParties(export);
        export.Buyer.Name = "Buyer GmbH";
        export.SetContractReferencedDocument("EX-7", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        export.AddTradeLineItem("Зерно", 9000m, QuantityCodes.TNE, billedQuantity: 20m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.G, taxPercent: 0m);
        var bytes = _Bytes(export);
        body = _Body(bytes);
        Assert.AreEqual("07", body.SelectSingleNode("HTYPR")!.InnerText);
        Assert.AreEqual("300000000000", body.SelectSingleNode("HKBUY")!.InnerText);
        Assert.AreEqual("Buyer GmbH", body.SelectSingleNode("HNAMEBUY")!.InnerText);
        Assert.AreEqual("7", body.SelectSingleNode("HNUM1")!.InnerText);
        Assert.AreEqual("01112026", body.SelectSingleNode("R001G1D")!.InnerText);
        Assert.AreEqual("180000.00", body.SelectSingleNode("R01G9")!.InnerText);
        Assert.AreEqual("0.00", body.SelectSingleNode("R03G11")!.InnerText);

        var read = InvoiceDescriptor.Load(new MemoryStream(bytes));
        Assert.AreEqual("126/7", read.InvoiceNo);
        Assert.AreEqual(TaxCategoryCodes.G, read.GetTradeLineItems()[0].TaxCategoryCode);
        CollectionAssert.AreEqual(bytes, _Bytes(read));
    } // !TestNonPayerAndExport()


    [TestMethod]
    public void TestRejects()
    {
        var euro = _CreateInvoice();
        euro.Currency = CurrencyCodes.EUR;
        _AssertRejected(euro, _Options, "UAH");

        var number = _CreateInvoice();
        number.InvoiceNo = "INV-1";
        _AssertRejected(number, _Options, "seven digits");

        _AssertRejected(_CreateInvoice(), null, "TaxOfficeCode");

        var rate = _CreateInvoice();
        rate.GetTradeLineItems()[0].TaxPercent = 19m;
        _AssertRejected(rate, _Options, "20 %");

        var unit = _CreateInvoice();
        unit.GetTradeLineItems()[0].UnitCode = QuantityCodes.XPK;
        _AssertRejected(unit, _Options, "KSPOVO");

        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        _AssertRejected(credit, _Options, "tax invoice it corrects");

        var reason = _CreateCorrection(InvoiceType.CreditNote);
        reason.GetTradeLineItems()[1].AddApplicableProductCharacteristic("reasonCode", "price");
        _AssertRejected(reason, _Options, "reasonCode");
    } // !TestRejects()


    [TestMethod]
    public void TestCreditNoteCorrection()
    {
        var bytes = _Bytes(_CreateCorrection(InvoiceType.CreditNote));
        var head = _Body(bytes).OwnerDocument!.DocumentElement!.SelectSingleNode("DECLARHEAD")!;
        var body = _Body(bytes);

        Assert.AreEqual("012", head.SelectSingleNode("C_DOC_SUB")!.InnerText);
        Assert.AreEqual("1", body.SelectSingleNode("HERPN")!.InnerText, "a decrease to a VAT payer is registered by the buyer");
        Assert.IsNull(body.SelectSingleNode("HERPN0"));
        Assert.AreEqual("130", body.SelectSingleNode("HNUM")!.InnerText);
        Assert.AreEqual("10122026", body.SelectSingleNode("HPODFILL")!.InnerText);
        Assert.AreEqual("125", body.SelectSingleNode("HPODNUM")!.InnerText);
        Assert.AreEqual("7", body.SelectSingleNode("HPODNUM1")!.InnerText);
        Assert.AreEqual("-9812.66", body.SelectSingleNode("R001G03")!.InnerText);
        Assert.AreEqual("-9800.00", body.SelectSingleNode("R02G9")!.InnerText);
        Assert.AreEqual("-12.66", body.SelectSingleNode("R02G111")!.InnerText);
        Assert.AreEqual("-49000.00", body.SelectSingleNode("R01G9")!.InnerText);
        Assert.AreEqual("-40.00", body.SelectSingleNode("R007G03")!.InnerText);
        Assert.AreEqual("-1500.00", body.SelectSingleNode("R01G11")!.InnerText);
        Assert.IsNull(body.SelectSingleNode("R04G11"));

        Assert.AreEqual("103", body.SelectSingleNode("RXXXXG21[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("2", body.SelectSingleNode("RXXXXG22[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("-1.5", body.SelectSingleNode("RXXXXG5[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("120.555", body.SelectSingleNode("RXXXXG6[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("-180.83", body.SelectSingleNode("RXXXXG010[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("-12.6581", body.SelectSingleNode("RXXXXG11_10[@ROWNUM='2']")!.InnerText);

        // a price change of the first line, which is row 4 of the corrected tax invoice
        Assert.AreEqual("4", body.SelectSingleNode("RXXXXG001[@ROWNUM='1']")!.InnerText);
        Assert.AreEqual("101", body.SelectSingleNode("RXXXXG21[@ROWNUM='1']")!.InnerText);
        Assert.IsNull(body.SelectSingleNode("RXXXXG5[@ROWNUM='1']"));
        Assert.AreEqual("-25000", body.SelectSingleNode("RXXXXG7[@ROWNUM='1']")!.InnerText);
        Assert.AreEqual("2", body.SelectSingleNode("RXXXXG8[@ROWNUM='1']")!.InnerText);

        var read = InvoiceDescriptor.Load(new MemoryStream(bytes));
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual("125/7", read.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(50720.83m, read.LineTotalAmount);
        Assert.AreEqual(9812.66m, read.TaxTotalAmount);
        CollectionAssert.AreEqual(bytes, _Bytes(read), "reading and writing again gives the same document");
    } // !TestCreditNoteCorrection()


    [TestMethod]
    public void TestDebitNoteCorrection()
    {
        var bytes = _Bytes(_CreateCorrection(InvoiceType.DebitNote));
        var body = _Body(bytes);

        Assert.AreEqual("1", body.SelectSingleNode("HERPN0")!.InnerText, "an increase is registered by the seller");
        Assert.AreEqual("9812.66", body.SelectSingleNode("R001G03")!.InnerText);
        Assert.AreEqual("102", body.SelectSingleNode("RXXXXG21[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("1.5", body.SelectSingleNode("RXXXXG5[@ROWNUM='2']")!.InnerText);
        Assert.AreEqual("25000", body.SelectSingleNode("RXXXXG7[@ROWNUM='1']")!.InnerText);

        var read = InvoiceDescriptor.Load(new MemoryStream(bytes));
        Assert.AreEqual(InvoiceType.DebitNote, read.Type);
        CollectionAssert.AreEqual(bytes, _Bytes(read));
    } // !TestDebitNoteCorrection()


    /// <summary>
    /// A correction of tax invoice 125/7: the lines of the test invoice, the first one as a price change of row 4
    /// </summary>
    private static InvoiceDescriptor _CreateCorrection(InvoiceType type)
    {
        var desc = _CreateInvoice();
        desc.Type = type;
        desc.InvoiceNo = "130";
        desc.AddInvoiceReferencedDocument("125/7", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified));
        var first = desc.GetTradeLineItems()[0];
        first.AddApplicableProductCharacteristic("reasonCode", "101");
        first.AddInvoiceReferencedDocument("125/7", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), null, "4");
        return desc;
    } // !_CreateCorrection()


    private static void _AssertRejected(InvoiceDescriptor desc, InvoiceFormatOptions? options, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.PnUa, options));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    private static void _SetParties(InvoiceDescriptor desc)
    {
        desc.Seller = new Party { Name = "ТОВ «Приклад», Київ", SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "12345678") } };
        desc.AddSellerTaxRegistration("123456789012", TaxRegistrationSchemeID.VA);
        desc.SellerContact = new Contact { Name = "Іваненко Галина" };
        desc.Buyer = new Party { Name = "ПП «Покупець»", SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "87654321") } };
    } // !_SetParties()


    /// <summary>
    /// A VAT payer buyer; lines at 20 % with discount, 7 %, exempt and 0 % with a unit given by its KSPOVO code
    /// </summary>
    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("125", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.UAH);
        _SetParties(desc);
        desc.AddBuyerTaxRegistration("UA210987654321", TaxRegistrationSchemeID.VA);
        var computer = desc.AddTradeLineItem("Ноутбук", 25000m, QuantityCodes.H87, billedQuantity: 2m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 20m);
        computer.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "8471300000");
        computer.AddSpecifiedTradeAllowance(CurrencyCodes.UAH, null, 1000m, null, "Знижка");
        desc.AddTradeLineItem("Ліки", 120.555m, QuantityCodes.KGM, billedQuantity: 1.5m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        var course = desc.AddTradeLineItem("Послуга навчання", 500m, QuantityCodes.HUR, billedQuantity: 3m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        course.TaxExemptionReason = "п. 197.1.3 ПКУ";
        course.AddApplicableProductCharacteristic("DKPP", "85.59.19");
        var box = desc.AddTradeLineItem("Коробка", 10m, QuantityCodes.XBX, billedQuantity: 4m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        box.AddApplicableProductCharacteristic("KSPOVO", "2009");
        box.AddApplicableProductCharacteristic("unitName", "кор");
        return desc;
    } // !_CreateInvoice()


    private static byte[] _Bytes(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.PnUa, _Options);
        return stream.ToArray();
    } // !_Bytes()


    private static XmlNode _Body(byte[] bytes)
    {
        // the test reads the windows-1251 text through the reader of the library, which decodes it
        var text = Encoding.UTF8.GetString(_Recode(bytes));
        var doc = new XmlDocument();
        doc.LoadXml(text.Substring(text.IndexOf("<DECLAR", StringComparison.Ordinal)));
        return doc.DocumentElement!.SelectSingleNode("DECLARBODY")!;
    } // !_Body()


    /// <summary>
    /// windows-1251 to UTF-8 for the Cyrillic letters, the quotes and dashes used here
    /// </summary>
    private static byte[] _Recode(byte[] bytes)
    {
        var text = new StringBuilder();
        foreach (var b in bytes)
        {
            text.Append(b switch
            {
                >= 0xC0 => (char)(0x410 + b - 0xC0),
                0xB2 => 'І',
                0xB3 => 'і',
                0xAF => 'Ї',
                0xBF => 'ї',
                0xAA => 'Є',
                0xBA => 'є',
                0xA5 => 'Ґ',
                0xB4 => 'ґ',
                0xAB => '«',
                0xBB => '»',
                _ => (char)b
            });
        }
        return Encoding.UTF8.GetBytes(text.ToString());
    } // !_Recode()


    private static bool _Contains(byte[] bytes, byte[] part)
    {
        for (var i = 0; i + part.Length <= bytes.Length; i++)
        {
            if (bytes.Skip(i).Take(part.Length).SequenceEqual(part))
            {
                return true;
            }
        }
        return false;
    } // !_Contains()
} // !PnUaTests
