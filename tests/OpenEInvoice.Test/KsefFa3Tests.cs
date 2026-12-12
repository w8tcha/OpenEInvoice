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
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Polish structured invoice KSeF FA(3)
/// </summary>
[TestClass]
public class KsefFa3Tests : TestBase
{
    private const string Fa = "http://crd.gov.pl/wzor/2025/06/25/13775/";


    [TestMethod]
    public void TestDomesticInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreatePolishInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("FA", _Value(doc, "/fa:Faktura/fa:Naglowek/fa:KodFormularza"));
        Assert.AreEqual("5260250274", _Value(doc, "//fa:Podmiot1/fa:DaneIdentyfikacyjne/fa:NIP"));
        Assert.AreEqual("7010012345", _Value(doc, "//fa:Podmiot2/fa:DaneIdentyfikacyjne/fa:NIP"));
        Assert.AreEqual("1000.00", _Value(doc, "//fa:Fa/fa:P_13_1"));
        Assert.AreEqual("230.00", _Value(doc, "//fa:Fa/fa:P_14_1"));
        Assert.AreEqual("200.00", _Value(doc, "//fa:Fa/fa:P_13_2"));
        Assert.AreEqual("16.00", _Value(doc, "//fa:Fa/fa:P_14_2"));
        Assert.AreEqual("1446.00", _Value(doc, "//fa:Fa/fa:P_15"));
        Assert.AreEqual("VAT", _Value(doc, "//fa:Fa/fa:RodzajFaktury"));
        Assert.AreEqual("23", _Value(doc, "(//fa:FaWiersz)[1]/fa:P_12"));
        Assert.AreEqual("6", _Value(doc, "//fa:Platnosc/fa:FormaPlatnosci"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("FV/2026/12/001", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual(CurrencyCodes.PLN, loaded.Currency);
        Assert.AreEqual("Dostawca Sp. z o.o.", loaded.Seller.Name);
        Assert.AreEqual("00-950", loaded.Seller.Postcode);
        Assert.AreEqual("Warszawa", loaded.Seller.City);
        Assert.AreEqual("ul. Marszałkowska 1", loaded.Seller.Street);
        Assert.AreEqual("PL5260250274", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("PL7010012345", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(TaxCategoryCodes.S, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(8m, loaded.GetTradeLineItems()[1].TaxPercent);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(1446m, loaded.GrandTotalAmount);
        Assert.AreEqual(246m, loaded.TaxTotalAmount);
        Assert.AreEqual(1200m, loaded.TaxBasisAmount);
        Assert.AreEqual(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
        Assert.AreEqual("Płatność w terminie 14 dni", loaded.GetTradePaymentTerms()[0].Description);
        Assert.AreEqual("PL61109010140000071219812874", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual("ZAM-2026-77", loaded.OrderNo);
    } // !TestDomesticInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNoteIsWrittenAsNegativeCorrection()
    {
        var desc = _CreatePolishInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("FV/2026/11/100", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("KOR", _Value(doc, "//fa:Fa/fa:RodzajFaktury"));
        Assert.AreEqual("FV/2026/11/100", _Value(doc, "//fa:DaneFaKorygowanej/fa:NrFaKorygowanej"));
        Assert.AreEqual("-1446.00", _Value(doc, "//fa:Fa/fa:P_15"));
        Assert.AreEqual("-1000.00", _Value(doc, "(//fa:FaWiersz)[1]/fa:P_11"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(1446m, loaded.GrandTotalAmount);
        Assert.AreEqual(1000m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual("FV/2026/11/100", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteIsWrittenAsNegativeCorrection()


    [TestMethod]
    public void TestIntraCommunitySupplyToGermanBuyer()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FV/2026/12/002", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        _SetSeller(desc);
        desc.SetBuyer("Käufer GmbH", "10115", "Berlin", "Invalidenstraße 1", CountryCodes.DE);
        desc.AddBuyerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        desc.AddTradeLineItem("Maszyna", netUnitPrice: 500m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.K, taxPercent: 0m);
        desc.AddApplicableTradeTax(1000m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.K);
        desc.TaxExchangeRate = 4.25m;
        desc.SetTotals(lineTotalAmount: 1000m, taxBasisAmount: 1000m, taxTotalAmount: 0m, grandTotalAmount: 1000m, duePayableAmount: 1000m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("PL", _Value(doc, "//fa:Podmiot1/fa:PrefiksPodatnika"));
        Assert.AreEqual("DE", _Value(doc, "//fa:Podmiot2/fa:DaneIdentyfikacyjne/fa:KodUE"));
        Assert.AreEqual("123456789", _Value(doc, "//fa:Podmiot2/fa:DaneIdentyfikacyjne/fa:NrVatUE"));
        Assert.AreEqual("1000.00", _Value(doc, "//fa:Fa/fa:P_13_6_2"));
        Assert.AreEqual("0 WDT", _Value(doc, "//fa:FaWiersz/fa:P_12"));
        Assert.AreEqual("4.25", _Value(doc, "//fa:Fa/fa:KursWalutyZ"));

        var loaded = _Reload(desc);
        Assert.AreEqual("DE123456789", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(TaxCategoryCodes.K, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(4.25m, loaded.TaxExchangeRate);
    } // !TestIntraCommunitySupplyToGermanBuyer()


    [TestMethod]
    public void TestExemptAndReverseChargeAnnotations()
    {
        var desc = _CreatePolishInvoice();
        desc.Taxes.Clear();
        foreach (var line in desc.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.E;
            line.TaxPercent = 0m;
        }
        desc.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.AE;
        desc.AddApplicableTradeTax(1000m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReason: "art. 43 ust. 1 pkt 37 ustawy o VAT");
        desc.AddApplicableTradeTax(200m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE);
        desc.SetTotals(lineTotalAmount: 1200m, taxBasisAmount: 1200m, taxTotalAmount: 0m, grandTotalAmount: 1200m, duePayableAmount: 1200m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("1", _Value(doc, "//fa:Adnotacje/fa:Zwolnienie/fa:P_19"));
        Assert.AreEqual("art. 43 ust. 1 pkt 37 ustawy o VAT", _Value(doc, "//fa:Adnotacje/fa:Zwolnienie/fa:P_19A"));
        Assert.AreEqual("1", _Value(doc, "//fa:Adnotacje/fa:P_18"));
        Assert.AreEqual("1000.00", _Value(doc, "//fa:Fa/fa:P_13_7"));
        Assert.AreEqual("200.00", _Value(doc, "//fa:Fa/fa:P_13_10"));

        var loaded = _Reload(desc);
        Assert.AreEqual("art. 43 ust. 1 pkt 37 ustawy o VAT", loaded.Taxes.First(t => t.CategoryCode == TaxCategoryCodes.E).ExemptionReason);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.GetTradeLineItems()[1].TaxCategoryCode);
    } // !TestExemptAndReverseChargeAnnotations()


    [TestMethod]
    public void TestSchemaCheckDetectsMissingTotal()
    {
        var doc = _Save(_CreatePolishInvoice());
        var total = doc.SelectSingleNode("//*[local-name()='P_15']")!;
        total.ParentNode!.RemoveChild(total);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaCheckDetectsMissingTotal()


    [TestMethod]
    public void TestRejectsSellerWithoutNip()
    {
        var desc = _CreatePolishInvoice();
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "NIP");
    } // !TestRejectsSellerWithoutNip()


    [TestMethod]
    public void TestRejectsUnknownPolishRate()
    {
        var desc = _CreatePolishInvoice();
        desc.GetTradeLineItems()[0].TaxPercent = 19m;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "19");
    } // !TestRejectsUnknownPolishRate()


    [TestMethod]
    public void TestCorrectionNeedsCorrectedInvoice()
    {
        var desc = _CreatePolishInvoice();
        desc.Type = InvoiceType.CreditNote;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "DaneFaKorygowanej");
    } // !TestCorrectionNeedsCorrectedInvoice()


    [TestMethod]
    public void TestVersionIsDetected()
    {
        var desc = _CreatePolishInvoice();
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.KsefFa3);

        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));
    } // !TestVersionIsDetected()


    private static InvoiceDescriptor _CreatePolishInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FV/2026/12/001", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.PLN);
        _SetSeller(desc);
        desc.SetBuyer("Nabywca S.A.", "30-001", "Kraków", "ul. Floriańska 2", CountryCodes.PL);
        desc.AddBuyerTaxRegistration("PL7010012345", TaxRegistrationSchemeID.VA);
        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        desc.SetBuyerOrderReferenceDocument("ZAM-2026-77", new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddTradeLineItem("Usługa doradcza", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 23m, sellerAssignedID: "USL-1");
        desc.AddTradeLineItem("Książka", netUnitPrice: 50m, unitCode: QuantityCodes.H87, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 8m);
        desc.AddApplicableTradeTax(1000m, 23m, 230m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(200m, 8m, 16m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddCreditorFinancialAccount("PL61109010140000071219812874", "WBKPPLPP", bankName: "Santander Bank Polska");
        desc.AddTradePaymentTerms("Płatność w terminie 14 dni", new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 1200m, taxBasisAmount: 1200m, taxTotalAmount: 246m, grandTotalAmount: 1446m, duePayableAmount: 1446m);
        return desc;
    } // !_CreatePolishInvoice()


    private static void _SetSeller(InvoiceDescriptor desc)
    {
        desc.SetSeller("Dostawca Sp. z o.o.", "00-950", "Warszawa", "ul. Marszałkowska 1", CountryCodes.PL);
        desc.SetSellerContact(emailAddress: "biuro@dostawca.example", phoneno: "+48221234567");
        desc.AddSellerTaxRegistration("PL5260250274", TaxRegistrationSchemeID.VA);
    } // !_SetSeller()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.KsefFa3);
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.KsefFa3);
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("fa", Fa);
        return doc.SelectSingleNode(xpath, nsmgr)?.InnerText;
    } // !_Value()


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(Fa, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\ksef\FA3\schemat.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !KsefFa3Tests
