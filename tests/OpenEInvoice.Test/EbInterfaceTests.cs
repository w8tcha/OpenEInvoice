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
/// Tests for the Austrian e-invoice ebInterface
/// </summary>
[TestClass]
public class EbInterfaceTests : TestBase
{
    private const string Ns = "http://www.ebinterface.at/schema/6p1/";


    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateAustrianInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("Invoice", doc.DocumentElement!.GetAttribute("DocumentType"));
        Assert.AreEqual("ATU12345678", _Value(doc, "/e:Invoice/e:Biller/e:VATIdentificationNumber"));
        Assert.AreEqual("123456a", _Value(doc, "/e:Invoice/e:Biller/e:FurtherIdentification[@IdentificationType='FN']"));
        Assert.AreEqual("4500012345", _Value(doc, "/e:Invoice/e:InvoiceRecipient/e:OrderReference/e:OrderID"));
        Assert.AreEqual("S", _Value(doc, "(//e:ListLineItem)[1]/e:TaxItem/e:TaxPercent/@TaxCategoryCode"));
        Assert.AreEqual("1166.00", _Value(doc, "/e:Invoice/e:TotalGrossAmount"));
        Assert.AreEqual("AT611904300234573201", _Value(doc, "//e:UniversalBankTransaction/e:BeneficiaryAccount/e:IBAN"));
        Assert.AreEqual("2026-12-31", _Value(doc, "/e:Invoice/e:PaymentConditions/e:DueDate"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("RE-2026-042", loaded.InvoiceNo);
        Assert.AreEqual("Lieferant GmbH", loaded.Seller.Name);
        Assert.AreEqual("123456a", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual("ATU12345678", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("4500012345", loaded.OrderNo);
        Assert.AreEqual(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified), loaded.ActualDeliveryDate);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual("ART-1", loaded.GetTradeLineItems()[0].SellerAssignedID);
        Assert.AreEqual(1, loaded.GetTradeLineItems()[0].SpecifiedTradeAllowanceCharges.Count);
        Assert.AreEqual(900m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual(TaxCategoryCodes.AA, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(980m, loaded.TaxBasisAmount);
        Assert.AreEqual(186m, loaded.TaxTotalAmount);
        Assert.AreEqual(1166m, loaded.GrandTotalAmount);
        Assert.AreEqual(1, loaded.GetTradeAllowances().Count);
        Assert.AreEqual(20m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(PaymentMeansTypeCodes.SEPACreditTransfer, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("AT611904300234573201", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditMemoAndRelatedInvoice()
    {
        var desc = _CreateAustrianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("RE-2026-040", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("CreditMemo", doc.DocumentElement!.GetAttribute("DocumentType"));
        Assert.AreEqual("RE-2026-040", _Value(doc, "/e:Invoice/e:RelatedDocument/e:InvoiceNumber"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("RE-2026-040", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(1166m, loaded.GrandTotalAmount);
    } // !TestCreditMemoAndRelatedInvoice()


    [TestMethod]
    public void TestReverseChargeAndDirectDebit()
    {
        var desc = _CreateAustrianInvoice();
        desc.Taxes.Clear();
        foreach (var line in desc.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.AE;
            line.TaxPercent = 0m;
        }
        desc.GetTradeAllowances()[0].Tax.CategoryCode = TaxCategoryCodes.AE;
        desc.GetTradeAllowances()[0].Tax.Percent = 0m;
        desc.AddApplicableTradeTax(980m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE, exemptionReason: "Übergang der Steuerschuld");
        desc.TaxTotalAmount = 0m;
        desc.GrandTotalAmount = 980m;
        desc.DuePayableAmount = 980m;
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPADirectDebit, "", "AT12ZZZ00000000001", "MANDAT-7");
        desc.AddDebitorFinancialAccount("AT483200000012345864", "RLNWATWW");

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("AE", _Value(doc, "/e:Invoice/e:Tax/e:TaxItem/e:TaxPercent/@TaxCategoryCode"));
        Assert.AreEqual("MANDAT-7", _Value(doc, "//e:SEPADirectDebit/e:MandateReference"));

        var loaded = _Reload(desc);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual("Übergang der Steuerschuld", loaded.Taxes[0].ExemptionReason);
        Assert.AreEqual(PaymentMeansTypeCodes.SEPADirectDebit, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("AT12ZZZ00000000001", loaded.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual("AT483200000012345864", loaded.DebitorBankAccounts[0].IBAN);
    } // !TestReverseChargeAndDirectDebit()


    [TestMethod]
    public void TestRecipientWithoutVatID()
    {
        var desc = _CreateAustrianInvoice();
        desc.BuyerTaxRegistration.Clear();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("00000000", _Value(doc, "/e:Invoice/e:InvoiceRecipient/e:VATIdentificationNumber"));
        Assert.AreEqual(0, _Reload(desc).BuyerTaxRegistration.Count);
    } // !TestRecipientWithoutVatID()


    [TestMethod]
    public void TestRejectsUnsupportedType()
    {
        var desc = _CreateAustrianInvoice();
        desc.Type = InvoiceType.Correction;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        Assert.Contains("ebInterface supports", ex.Message);
    } // !TestRejectsUnsupportedType()


    [TestMethod]
    public void TestSchemaDetectsMissingTotals()
    {
        var doc = _Save(_CreateAustrianInvoice());
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("e", Ns);
        var total = doc.SelectSingleNode("/e:Invoice/e:PayableAmount", ns)!;
        total.ParentNode!.RemoveChild(total);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaDetectsMissingTotals()


    [TestMethod]
    [DataRow("ebinterface_6p1_sample_dokumentation.xml")]
    [DataRow("ebinterface_6p1_sample_ecosio.xml")]
    [DataRow("ebinterface_6p1_sample_more_consistent.xml")]
    [DataRow("ebinterface_6p1_sample_ph1.xml")]
    public void TestOfficialSamplesAreReadAndRewritten(string file)
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\ebinterface\6.1\samples\" + file);
        var original = new XmlDocument();
        original.Load(path);

        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(_Value(original, "/e:Invoice/e:InvoiceNumber"), desc.InvoiceNo);
        Assert.AreEqual(original.SelectNodes("//*[local-name()='ListLineItem']")!.Count, desc.GetTradeLineItems().Count);
        Assert.AreEqual(decimal.Parse(_Value(original, "/e:Invoice/e:TotalGrossAmount")!, System.Globalization.CultureInfo.InvariantCulture), desc.GrandTotalAmount);
        Assert.AreEqual(original.SelectNodes("/*[local-name()='Invoice']/*[local-name()='Tax']/*[local-name()='TaxItem']")!.Count, desc.Taxes.Count);

        var rewritten = _Save(desc);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(decimal.Parse(_Value(original, "/e:Invoice/e:TotalGrossAmount")!, System.Globalization.CultureInfo.InvariantCulture), decimal.Parse(_Value(rewritten, "/e:Invoice/e:TotalGrossAmount")!, System.Globalization.CultureInfo.InvariantCulture));
    } // !TestOfficialSamplesAreReadAndRewritten()


    [TestMethod]
    public void TestNationalAccountNumberIsKeptNextToTheIban()
    {
        // ebInterface allows BankAccountNr and IBAN in the same BeneficiaryAccount
        var desc = _CreateAustrianInvoice();
        desc.CreditorBankAccounts[0].ID = "234573201";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("234573201", _Value(doc, "//e:BeneficiaryAccount/e:BankAccountNr"));
        Assert.AreEqual("AT611904300234573201", _Value(doc, "//e:BeneficiaryAccount/e:IBAN"));
        var loaded = _Reload(desc);
        Assert.AreEqual("234573201", loaded.CreditorBankAccounts[0].ID);
        Assert.AreEqual("AT611904300234573201", loaded.CreditorBankAccounts[0].IBAN);
    } // !TestNationalAccountNumberIsKeptNextToTheIban()


    [TestMethod]
    public void TestPaymentCommentOfAnInvoiceWithNothingToPayIsKept()
    {
        // with nothing to pay the writer uses NoPayment; its Comment must survive the round trip
        var desc = _CreateAustrianInvoice();
        desc.SetPaymentMeans(PaymentMeansTypeCodes.MutuallyDefined, "Abrechnung im Zuge des Rahmenvertrags.");
        desc.TotalPrepaidAmount = 1166m;
        desc.DuePayableAmount = 0m;

        var doc = _Save(desc);
        Assert.IsNotNull(_Value(doc, "/e:Invoice/e:PaymentMethod/e:NoPayment"));

        var loaded = _Reload(desc);
        Assert.AreEqual("Abrechnung im Zuge des Rahmenvertrags.", loaded.PaymentMeans?.Information);
        Assert.IsNotNull(_Value(_Save(loaded), "/e:Invoice/e:PaymentMethod/e:NoPayment"));
    } // !TestPaymentCommentOfAnInvoiceWithNothingToPayIsKept()


    [TestMethod]
    public void TestGetVersion()
    {
        using var ms = new MemoryStream();
        _CreateAustrianInvoice().Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EbInterface);
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));
    } // !TestGetVersion()


    private static InvoiceDescriptor _CreateAustrianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("RE-2026-042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Lieferant GmbH", "1010", "Wien", "Stephansplatz 1", CountryCodes.AT, legalOrganization: new LegalOrganization(null, "123456a"));
        desc.AddSellerTaxRegistration("ATU12345678", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Maria Huber", phoneno: "+43 1 234567", emailAddress: "rechnung@lieferant.example");
        desc.SetBuyer("Kunde AG", "8010", "Graz", "Herrengasse 2", CountryCodes.AT);
        desc.AddBuyerTaxRegistration("ATU87654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyerOrderReferenceDocument("4500012345", new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Unspecified));
        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        var line = desc.AddTradeLineItem("Schrauben", netUnitPrice: 10m, unitCode: QuantityCodes.H87, billedQuantity: 100m, lineTotalAmount: 900m, categoryCode: TaxCategoryCodes.S, taxPercent: 20m, sellerAssignedID: "ART-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 1000m, 100m, 10m, "Mengenrabatt");
        desc.AddTradeLineItem("Handbuch", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.AA, taxPercent: 10m);
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 20m, "Treuerabatt", TaxTypes.VAT, TaxCategoryCodes.S, 20m);
        desc.AddApplicableTradeTax(880m, 20m, 176m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(100m, 10m, 10m, TaxTypes.VAT, TaxCategoryCodes.AA);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("AT611904300234573201", "BKAUATWW", bankName: "Bank Austria");
        desc.AddTradePaymentTerms("30 Tage netto", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 1000m, allowanceTotalAmount: 20m, taxBasisAmount: 980m, taxTotalAmount: 186m, grandTotalAmount: 1166m, duePayableAmount: 1166m);
        return desc;
    } // !_CreateAustrianInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EbInterface);
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EbInterface);
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("e", Ns);
        return doc.SelectSingleNode(xpath, ns)?.InnerText;
    } // !_Value()


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet();
        schemas.Add(Ns, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\ebinterface\6.1\Invoice.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !EbInterfaceTests
