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
/// Tests for the Czech e-invoice ISDOC
/// </summary>
[TestClass]
public class IsdocTests : TestBase
{
    private const string Ns = "http://isdoc.cz/namespace/2013";


    [TestMethod]
    public void TestDomesticInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateCzechInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("6.0.2", doc.DocumentElement!.GetAttribute("version"));
        Assert.AreEqual("1", _Value(doc, "/i:Invoice/i:DocumentType"));
        Assert.AreEqual("12345678", _Value(doc, "//i:AccountingSupplierParty//i:PartyIdentification/i:ID"));
        Assert.AreEqual("Na Příkopě", _Value(doc, "//i:AccountingSupplierParty//i:StreetName"));
        Assert.AreEqual("12/3", _Value(doc, "//i:AccountingSupplierParty//i:BuildingNumber"));
        Assert.AreEqual("CZK", _Value(doc, "/i:Invoice/i:LocalCurrencyCode"));
        Assert.AreEqual("12100.00", _Value(doc, "//i:LegalMonetaryTotal/i:TaxInclusiveAmount"));
        Assert.AreEqual("42", _Value(doc, "//i:Payment/i:PaymentMeansCode"));
        Assert.AreEqual("19-2000145399", _Value(doc, "//i:Payment/i:Details/i:ID"));
        Assert.AreEqual("0800", _Value(doc, "//i:Payment/i:Details/i:BankCode"));
        Assert.AreEqual("2026042", _Value(doc, "//i:Payment/i:Details/i:VariableSymbol"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("FV2026042", loaded.InvoiceNo);
        Assert.AreEqual(CurrencyCodes.CZK, loaded.Currency);
        Assert.AreEqual("Dodavatel s.r.o.", loaded.Seller.Name);
        Assert.AreEqual("Na Příkopě 12/3", loaded.Seller.Street);
        Assert.AreEqual("12345678", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual("CZ12345678", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(QuantityCodes.HUR, loaded.GetTradeLineItems()[0].UnitCode);
        Assert.AreEqual(100m, loaded.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(90m, loaded.GetTradeLineItems()[0].NetUnitPrice);
        Assert.AreEqual("SRV-1", loaded.GetTradeLineItems()[0].SellerAssignedID);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(TaxCategoryCodes.S, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.Taxes[1].CategoryCode);
        Assert.AreEqual("Osvobozeno podle § 57 zákona o DPH", loaded.Taxes[1].ExemptionReason);
        Assert.AreEqual(10000m, loaded.TaxBasisAmount);
        Assert.AreEqual(2100m, loaded.TaxTotalAmount);
        Assert.AreEqual(12100m, loaded.GrandTotalAmount);
        Assert.AreEqual(12100m, loaded.DuePayableAmount);
        Assert.AreEqual("CZ6508000000192000145399", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
        Assert.AreEqual("OBJ-5", loaded.OrderNo);
    } // !TestDomesticInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNoteHasPositiveAmountsAndOriginal()
    {
        var desc = _CreateCzechInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("FV2026040", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("2", _Value(doc, "/i:Invoice/i:DocumentType"));
        Assert.AreEqual("FV2026040", _Value(doc, "//i:OriginalDocumentReference/i:ID"));
        Assert.IsNull(_Value(doc, "/i:Invoice/i:TaxPointDate"));
        Assert.AreEqual("12100.00", _Value(doc, "//i:LegalMonetaryTotal/i:TaxInclusiveAmount"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("FV2026040", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(12100m, loaded.GrandTotalAmount);
    } // !TestCreditNoteHasPositiveAmountsAndOriginal()


    [TestMethod]
    public void TestForeignCurrencyWritesBothAmounts()
    {
        var desc = _CreateCzechInvoice();
        desc.Currency = CurrencyCodes.EUR;
        desc.TaxCurrency = CurrencyCodes.CZK;
        desc.TaxExchangeRate = 25m;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("CZK", _Value(doc, "/i:Invoice/i:LocalCurrencyCode"));
        Assert.AreEqual("EUR", _Value(doc, "/i:Invoice/i:ForeignCurrencyCode"));
        Assert.AreEqual("12100.00", _Value(doc, "//i:LegalMonetaryTotal/i:TaxInclusiveAmountCurr"));
        Assert.AreEqual("302500.00", _Value(doc, "//i:LegalMonetaryTotal/i:TaxInclusiveAmount"));
        Assert.AreEqual("9000.00", _Value(doc, "(//i:InvoiceLine)[1]/i:LineExtensionAmountCurr"));
        Assert.AreEqual("225000.00", _Value(doc, "(//i:InvoiceLine)[1]/i:LineExtensionAmount"));

        var loaded = _Reload(desc);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.Currency);
        Assert.AreEqual(CurrencyCodes.CZK, loaded.TaxCurrency);
        Assert.AreEqual(25m, loaded.TaxExchangeRate);
        Assert.AreEqual(12100m, loaded.GrandTotalAmount);
        Assert.AreEqual(90m, loaded.GetTradeLineItems()[0].NetUnitPrice);
    } // !TestForeignCurrencyWritesBothAmounts()


    [TestMethod]
    public void TestReverseChargeAndDocumentAllowance()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FV2026050", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.CZK);
        desc.SetSeller("Dodavatel s.r.o.", "110 00", "Praha", "Na Příkopě 12/3", CountryCodes.CZ);
        desc.AddSellerTaxRegistration("CZ12345678", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Stavby a.s.", "602 00", "Brno", "Husova 5", CountryCodes.CZ);
        desc.AddBuyerTaxRegistration("CZ87654321", TaxRegistrationSchemeID.VA);
        desc.AddTradeLineItem("Stavební práce", netUnitPrice: 50000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.AE, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.CZK, 5000m, "Sleva za objem", TaxTypes.VAT, TaxCategoryCodes.AE, 0m);
        desc.AddApplicableTradeTax(45000m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE);
        desc.SetTotals(lineTotalAmount: 50000m, allowanceTotalAmount: 5000m, taxBasisAmount: 45000m, taxTotalAmount: 0m, grandTotalAmount: 45000m, duePayableAmount: 45000m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("true", _Value(doc, "//i:TaxSubTotal/i:TaxCategory/i:LocalReverseChargeFlag"));
        Assert.AreEqual("Daň odvede zákazník", _Value(doc, "(//i:InvoiceLine)[1]/i:VATNote"));
        Assert.AreEqual("-5000.00", _Value(doc, "(//i:InvoiceLine)[2]/i:LineExtensionAmount"));

        var loaded = _Reload(desc);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(1, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(5000m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(45000m, loaded.TaxBasisAmount);
    } // !TestReverseChargeAndDocumentAllowance()


    [TestMethod]
    public void TestCreditNoteRequiresOriginal()
    {
        var desc = _CreateCzechInvoice();
        desc.Type = InvoiceType.CreditNote;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "OriginalDocumentReference");
    } // !TestCreditNoteRequiresOriginal()


    [TestMethod]
    public void TestSchemaDetectsMissingTotals()
    {
        var doc = _Save(_CreateCzechInvoice());
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("i", Ns);
        var total = doc.SelectSingleNode("//i:LegalMonetaryTotal/i:PayableAmount", ns)!;
        total.ParentNode!.RemoveChild(total);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaDetectsMissingTotals()


    [TestMethod]
    public void TestSameInvoiceGetsSameUuid()
    {
        Assert.AreEqual(_Value(_Save(_CreateCzechInvoice()), "/i:Invoice/i:UUID"), _Value(_Save(_CreateCzechInvoice()), "/i:Invoice/i:UUID"));
    } // !TestSameInvoiceGetsSameUuid()


    [TestMethod]
    public void TestGetVersion()
    {
        using var ms = new MemoryStream();
        _CreateCzechInvoice().Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Isdoc);
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));
    } // !TestGetVersion()


    private static InvoiceDescriptor _CreateCzechInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FV2026042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.CZK);
        desc.SetSeller("Dodavatel s.r.o.", "110 00", "Praha", "Na Příkopě 12/3", CountryCodes.CZ);
        desc.AddSellerTaxRegistration("CZ12345678", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Jana Nováková", phoneno: "+420222333444", emailAddress: "faktury@dodavatel.example");
        desc.SetBuyer("Odběratel a.s.", "602 00", "Brno", "Husova 5", CountryCodes.CZ);
        desc.AddBuyerTaxRegistration("CZ87654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyerOrderReferenceDocument("OBJ-5");
        desc.AddTradeLineItem("Programování", netUnitPrice: 90m, unitCode: QuantityCodes.HUR, billedQuantity: 100m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m, sellerAssignedID: "SRV-1");
        desc.AddTradeLineItem("Školení", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddApplicableTradeTax(9000m, 21m, 1890m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(1000m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReason: "Osvobozeno podle § 57 zákona o DPH");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("CZ6508000000192000145399", "GIBACZPX", bankName: "Česká spořitelna");
        desc.AddTradePaymentTerms("14 dní", new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 10000m, taxBasisAmount: 10000m, taxTotalAmount: 2100m, grandTotalAmount: 12100m, duePayableAmount: 12100m);
        return desc;
    } // !_CreateCzechInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Isdoc);
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Isdoc);
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("i", Ns);
        return doc.SelectSingleNode(xpath, ns)?.InnerText;
    } // !_Value()


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet();
        schemas.Add(Ns, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\isdoc\6.0.2\isdoc-invoice-6.0.2.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !IsdocTests
