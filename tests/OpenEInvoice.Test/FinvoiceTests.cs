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
using System.Globalization;
using System.Xml;
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Finnish e-invoice Finvoice
/// </summary>
[TestClass]
public class FinvoiceTests : TestBase
{
    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateFinnishInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("3.0", doc.DocumentElement!.GetAttribute("Version"));
        Assert.AreEqual("INV01", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTypeCode"));
        Assert.AreEqual("1234567-8", _Value(doc, "/Finvoice/SellerPartyDetails/SellerPartyIdentifier"));
        Assert.AreEqual("0037", _Value(doc, "/Finvoice/SellerPartyDetails/SellerPartyIdentifier/@SchemeID"));
        Assert.AreEqual("FI12345678", _Value(doc, "/Finvoice/SellerPartyDetails/SellerOrganisationTaxCode"));
        Assert.AreEqual("20261201", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceDate"));
        Assert.AreEqual("1218,40", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount"));
        Assert.AreEqual("25,5", _Value(doc, "/Finvoice/InvoiceDetails/VatSpecificationDetails[1]/VatRatePercent"));
        Assert.AreEqual("100", _Value(doc, "/Finvoice/InvoiceRow[1]/InvoicedQuantity"));
        Assert.AreEqual("H87", _Value(doc, "/Finvoice/InvoiceRow[1]/InvoicedQuantity/@QuantityUnitCodeUN"));
        Assert.AreEqual("900,00", _Value(doc, "/Finvoice/InvoiceRow[1]/RowVatExcludedAmount"));
        Assert.AreEqual("1232", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiRemittanceInfoIdentifier"));
        Assert.AreEqual("SPY", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiRemittanceInfoIdentifier/@IdentificationSchemeName"));
        Assert.AreEqual("FI2112345600000785", _Value(doc, "/Finvoice/EpiDetails/EpiPartyDetails/EpiBeneficiaryPartyDetails/EpiAccountID"));
        Assert.AreEqual("20261231", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiDateOptionDate"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("LASKU-2026-42", loaded.InvoiceNo);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.Currency);
        Assert.AreEqual("Toimittaja Oy", loaded.Seller.Name);
        Assert.AreEqual("1234567-8", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual(GlobalIDSchemeIdentifiers.LyTunnus, loaded.Seller.SpecifiedLegalOrganization.ID.SchemeID);
        Assert.AreEqual("FI12345678", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("Mannerheimintie 1", loaded.Seller.Street);
        Assert.AreEqual(CountryCodes.FI, loaded.Seller.Country);
        Assert.AreEqual("Liisa Virtanen", loaded.SellerContact.Name);
        Assert.AreEqual("FI87654321", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual("PO-77", loaded.OrderNo);
        Assert.AreEqual("OSASTO-5", loaded.ReferenceOrderNo);
        Assert.AreEqual(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified), loaded.ActualDeliveryDate);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        var line = loaded.GetTradeLineItems()[0];
        Assert.AreEqual("ART-1", line.SellerAssignedID);
        Assert.AreEqual(QuantityCodes.H87, line.UnitCode);
        Assert.AreEqual(100m, line.BilledQuantity);
        Assert.AreEqual(10m, line.NetUnitPrice);
        Assert.AreEqual(900m, line.LineTotalAmount);
        Assert.AreEqual(25.5m, line.TaxPercent);
        Assert.AreEqual(1, line.SpecifiedTradeAllowanceCharges.Count);
        Assert.AreEqual(100m, line.SpecifiedTradeAllowanceCharges[0].ActualAmount);
        Assert.AreEqual(14m, loaded.GetTradeLineItems()[1].TaxPercent);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(224.40m, loaded.Taxes[0].TaxAmount);
        Assert.AreEqual(1, loaded.GetTradeAllowances().Count);
        Assert.AreEqual(20m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(1000m, loaded.LineTotalAmount);
        Assert.AreEqual(980m, loaded.TaxBasisAmount);
        Assert.AreEqual(238.40m, loaded.TaxTotalAmount);
        Assert.AreEqual(1218.40m, loaded.GrandTotalAmount);
        Assert.AreEqual(1218.40m, loaded.DuePayableAmount);
        Assert.AreEqual(PaymentMeansTypeCodes.SEPACreditTransfer, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("FI2112345600000785", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual("NDEAFIHH", loaded.CreditorBankAccounts[0].BIC);
        Assert.AreEqual("1232", loaded.PaymentReference);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
        var skonto = loaded.GetTradePaymentTerms().Single(t => t.PaymentTermsType == PaymentTermsType.Skonto);
        Assert.AreEqual(2m, skonto.Percentage);
        Assert.AreEqual(new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), skonto.MaturityDate);
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestEncodingIsIso885915()
    {
        var desc = _CreateFinnishInvoice();
        desc.AddNote("Hinta 5 € – kiitos tilauksesta, Šibenik");

        var data = _SaveBytes(desc);

        var head = System.Text.Encoding.ASCII.GetString(data, 0, 60);
        StringAssert.StartsWith(head, "<?xml version=\"1.0\" encoding=\"ISO-8859-15\"?>");
        CollectionAssert.Contains(data, (byte)0xA4); // €
        CollectionAssert.Contains(data, (byte)0xA6); // Š
        StringAssert.Contains(System.Text.Encoding.ASCII.GetString(data), "&#x2013;"); // en dash is not part of ISO-8859-15
        Assert.AreEqual("Hinta 5 € – kiitos tilauksesta, Šibenik", InvoiceDescriptor.Load(new MemoryStream(data)).Notes[0].Content);
    } // !TestEncodingIsIso885915()


    [TestMethod]
    public void TestCreditNoteHasNegativeAmounts()
    {
        var desc = _CreateFinnishInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("LASKU-2026-40", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("INV02", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTypeCode"));
        Assert.AreEqual("381", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTypeCodeUN"));
        Assert.AreEqual("-1218,40", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount"));
        Assert.AreEqual("-1218,40", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiInstructedAmount"));
        Assert.AreEqual("-100", _Value(doc, "/Finvoice/InvoiceRow[1]/InvoicedQuantity"));
        Assert.AreEqual("10,00", _Value(doc, "/Finvoice/InvoiceRow[1]/UnitPriceNetAmount"));
        Assert.AreEqual("LASKU-2026-40", _Value(doc, "/Finvoice/InvoiceDetails/OriginalInvoiceReference/InvoiceNumber"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(1218.40m, loaded.GrandTotalAmount);
        Assert.AreEqual(100m, loaded.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(900m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual(224.40m, loaded.Taxes[0].TaxAmount);
        Assert.AreEqual(20m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual("LASKU-2026-40", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteHasNegativeAmounts()


    [TestMethod]
    public void TestReverseChargeAndDirectDebit()
    {
        var desc = _CreateFinnishInvoice();
        desc.Taxes.Clear();
        foreach (var line in desc.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.AE;
            line.TaxPercent = 0m;
        }
        desc.GetTradeAllowances()[0].Tax.CategoryCode = TaxCategoryCodes.AE;
        desc.GetTradeAllowances()[0].Tax.Percent = 0m;
        desc.AddApplicableTradeTax(980m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE, exemptionReasonCode: TaxExemptionReasonCodes.VATEX_EU_AE, exemptionReason: "Käännetty verovelvollisuus");
        desc.TaxTotalAmount = 0m;
        desc.GrandTotalAmount = 980m;
        desc.DuePayableAmount = 980m;
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPADirectDebit, "", "FI12ZZZ12345678", "MANDAATTI-7");
        desc.AddDebitorFinancialAccount("FI4950009420028730", "OKOYFIHH");

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("AE", _Value(doc, "/Finvoice/InvoiceDetails/VatSpecificationDetails/VatCode"));
        Assert.AreEqual("VATEX-EU-AE", _Value(doc, "/Finvoice/InvoiceDetails/VatSpecificationDetails/VatExemptionReasonCode"));
        Assert.AreEqual("MANDAATTI-7", _Value(doc, "/Finvoice/DirectDebitInfo/MandateReference"));
        Assert.AreEqual("59", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiPaymentMeansCode"));

        var loaded = _Reload(desc);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_AE, loaded.Taxes[0].ExemptionReasonCode);
        Assert.AreEqual("Käännetty verovelvollisuus", loaded.Taxes[0].ExemptionReason);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(PaymentMeansTypeCodes.SEPADirectDebit, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("FI12ZZZ12345678", loaded.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual("MANDAATTI-7", loaded.PaymentMeans.SEPAMandateReference);
        Assert.AreEqual("FI4950009420028730", loaded.DebitorBankAccounts[0].IBAN);
    } // !TestReverseChargeAndDirectDebit()


    [TestMethod]
    public void TestForeignCurrencyAndCreditorReference()
    {
        var desc = _CreateFinnishInvoice();
        desc.Currency = CurrencyCodes.SEK;
        desc.TaxCurrency = CurrencyCodes.EUR;
        desc.TaxExchangeRate = 0.087m;
        desc.PaymentReference = "RF18539007547034";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("SEK", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount/@AmountCurrencyIdentifier"));
        Assert.AreEqual("20,74", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTotalVatAccountingAmount"));
        Assert.AreEqual("EUR", _Value(doc, "/Finvoice/InvoiceDetails/InvoiceTotalVatAccountingAmount/@AmountCurrencyIdentifier"));
        Assert.AreEqual("0,087", _Value(doc, "/Finvoice/InvoiceDetails/ExchangeRate"));
        Assert.AreEqual("ISO", _Value(doc, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiRemittanceInfoIdentifier/@IdentificationSchemeName"));

        var loaded = _Reload(desc);
        Assert.AreEqual(CurrencyCodes.SEK, loaded.Currency);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.TaxCurrency);
        Assert.AreEqual(0.087m, loaded.TaxExchangeRate);
        Assert.AreEqual("RF18539007547034", loaded.PaymentReference);
    } // !TestForeignCurrencyAndCreditorReference()


    [TestMethod]
    public void TestRejectsMissingBankAccountAndLongInvoiceNumber()
    {
        var desc = _CreateFinnishInvoice();
        desc.CreditorBankAccounts.Clear();
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "EpiAccountID");

        desc = _CreateFinnishInvoice();
        desc.InvoiceNo = "LASKU-2026-0000000042";
        ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "20 characters");
    } // !TestRejectsMissingBankAccountAndLongInvoiceNumber()


    [TestMethod]
    public void TestSchemaDetectsMissingPaymentDetails()
    {
        var doc = _Save(_CreateFinnishInvoice());
        var epi = doc.SelectSingleNode("/Finvoice/EpiDetails")!;
        epi.ParentNode!.RemoveChild(epi);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaDetectsMissingPaymentDetails()


    [TestMethod]
    [DataRow("Haltija_omavastuu.xml")]
    [DataRow("Omavastuu.xml")]
    [DataRow("Rahoitusyhtio_rahoitus.xml")]
    [DataRow("Vakuutusyhtio.xml")]
    [DataRow("Vakuutusyhtio_ALV.xml")]
    [DataRow("Vakuutusyhtio_rahoitus.xml")]
    [DataRow("Yritys_ALV.xml")]
    public void TestOfficialSamplesAreReadAndRewritten(string file)
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\finvoice\3.0\samples\" + file);
        var original = new XmlDocument();
        original.LoadXml(Iso885915.DecodeXml(File.ReadAllBytes(path)));

        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(_Value(original, "/Finvoice/InvoiceDetails/InvoiceNumber"), desc.InvoiceNo);
        Assert.AreEqual(original.SelectNodes("/Finvoice/InvoiceRow[not(SubInvoiceRow)]")!.Count, desc.GetTradeLineItems().Count);
        Assert.AreEqual(_Number(_Value(original, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount")), desc.GrandTotalAmount);
        Assert.AreEqual(original.SelectNodes("/Finvoice/InvoiceDetails/VatSpecificationDetails")!.Count, desc.Taxes.Count);
        Assert.AreEqual(_Value(original, "/Finvoice/SellerPartyDetails/SellerOrganisationName"), desc.Seller.Name);
        Assert.AreEqual(_Value(original, "/Finvoice/EpiDetails/EpiPartyDetails/EpiBeneficiaryPartyDetails/EpiAccountID"), desc.CreditorBankAccounts[0].IBAN);

        var rewritten = _Save(desc);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(_Number(_Value(original, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount")), _Number(_Value(rewritten, "/Finvoice/InvoiceDetails/InvoiceTotalVatIncludedAmount")));
        Assert.AreEqual(_Number(_Value(original, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiInstructedAmount")), _Number(_Value(rewritten, "/Finvoice/EpiDetails/EpiPaymentInstructionDetails/EpiInstructedAmount")));
    } // !TestOfficialSamplesAreReadAndRewritten()


    [TestMethod]
    public void TestGetVersion()
    {
        using var ms = new MemoryStream(_SaveBytes(_CreateFinnishInvoice()));
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));
    } // !TestGetVersion()


    private static InvoiceDescriptor _CreateFinnishInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("LASKU-2026-42", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Toimittaja Oy", "00100", "Helsinki", "Mannerheimintie 1", CountryCodes.FI);
        desc.AddSellerTaxRegistration("FI12345678", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Liisa Virtanen", phoneno: "+358 9 123456", emailAddress: "laskutus@toimittaja.example");
        desc.SetBuyer("Asiakas Oy", "33100", "Tampere", "Hämeenkatu 2", CountryCodes.FI);
        desc.AddBuyerTaxRegistration("FI87654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyerOrderReferenceDocument("PO-77", new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Unspecified));
        desc.ReferenceOrderNo = "OSASTO-5";
        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        var line = desc.AddTradeLineItem("Ruuvit", netUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 100m, lineTotalAmount: 900m, categoryCode: TaxCategoryCodes.S, taxPercent: 25.5m, sellerAssignedID: "ART-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 1000m, 100m, 10m, "Määräalennus");
        desc.AddTradeLineItem("Kahvi", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 14m);
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 20m, "Kanta-asiakasalennus", TaxTypes.VAT, TaxCategoryCodes.S, 25.5m);
        desc.AddApplicableTradeTax(880m, 25.5m, 224.40m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(100m, 14m, 14m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("FI2112345600000785", "NDEAFIHH", bankName: "Nordea");
        desc.PaymentReference = "1232";
        desc.AddTradePaymentTerms("14 päivää netto", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, null, 2m, null, null, new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 1000m, allowanceTotalAmount: 20m, taxBasisAmount: 980m, taxTotalAmount: 238.40m, grandTotalAmount: 1218.40m, duePayableAmount: 1218.40m);
        return desc;
    } // !_CreateFinnishInvoice()


    private static byte[] _SaveBytes(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Finvoice);
        return ms.ToArray();
    } // !_SaveBytes()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        var doc = new XmlDocument();
        doc.LoadXml(Iso885915.DecodeXml(_SaveBytes(desc)));
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream(_SaveBytes(desc));
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath)?.InnerText;


    private static decimal? _Number(string? value) => value == null ? null : decimal.Parse(value.Replace(',', '.'), CultureInfo.InvariantCulture);


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet();
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\finvoice\3.0\Finvoice3.0.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !FinvoiceTests
