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

namespace OpenEInvoice.Test;

/// <summary>
/// Regression tests for reader bugs found during code review
/// </summary>
[TestClass]
public class ReviewFixReaderTests : TestBase
{
    private static InvoiceDescriptor _roundTrip(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        return _load(_save(desc, version, profile, format));
    } // !_roundTrip()


    private static string _save(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        using MemoryStream ms = new();
        desc.Save(ms, version, profile, format);
        return Encoding.UTF8.GetString(ms.ToArray());
    } // !_save()


    private static InvoiceDescriptor _load(string xml)
    {
        using MemoryStream ms = new(Encoding.UTF8.GetBytes(xml));
        return InvoiceDescriptor.Load(ms);
    } // !_load()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void TestMissingAllowanceChargeReasonCodeStaysNull(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 10m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 5m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.TradeLineItems[0].AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 100m, 10m, "Line allowance");
        desc.TradeLineItems[0].AddSpecifiedTradeCharge(CurrencyCodes.EUR, 100m, 5m, "Line charge");

        var xml = _save(desc, version, profile, format);
        var loaded = _load(xml);

        Assert.AreEqual(1, loaded.GetTradeAllowances().Count);
        Assert.IsNull(loaded.GetTradeAllowances()[0].ReasonCode);
        Assert.AreEqual(1, loaded.GetTradeCharges().Count);
        Assert.IsNull(loaded.GetTradeCharges()[0].ReasonCode);

        if (version != ZUGFeRDVersion.Version20) // ZUGFeRD 2.0 has no line-level SpecifiedTradeAllowanceCharge
        {
            Assert.AreEqual(1, loaded.TradeLineItems[0].GetSpecifiedTradeAllowances().Count);
            Assert.IsNull(loaded.TradeLineItems[0].GetSpecifiedTradeAllowances()[0].ReasonCode);
            Assert.AreEqual(1, loaded.TradeLineItems[0].GetSpecifiedTradeCharges().Count);
            Assert.IsNull(loaded.TradeLineItems[0].GetSpecifiedTradeCharges()[0].ReasonCode);
        }

        // re-saving must not invent a reason code
        var resaved = _save(loaded, version, profile, format);
        Assert.IsFalse(resaved.Contains("ReasonCode>"));
    } // !TestMissingAllowanceChargeReasonCodeStaysNull()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void TestLineAllowanceChargeCurrencyFallsBackToInvoiceCurrency(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Currency = CurrencyCodes.USD;
        desc.TradeLineItems[0].AddTradeAllowance(CurrencyCodes.USD, null, 1m, "Price discount");
        if (version == ZUGFeRDVersion.Version23) // line-level SpecifiedTradeAllowanceCharge does not exist in 1.0 and 2.0
        {
            desc.TradeLineItems[1].AddSpecifiedTradeCharge(CurrencyCodes.USD, null, 2m, "Line charge");
        }

        var loaded = _roundTrip(desc, version, profile, format);

        var priceAllowance = loaded.TradeLineItems[0].GetTradeAllowances().Single();
        Assert.AreEqual(CurrencyCodes.USD, priceAllowance.Currency);
        Assert.IsNull(priceAllowance.BasisAmount);
        if (version == ZUGFeRDVersion.Version23) // line-level SpecifiedTradeAllowanceCharge does not exist in 1.0 and 2.0
        {
            Assert.AreEqual(CurrencyCodes.USD, loaded.TradeLineItems[1].GetSpecifiedTradeCharges().Single().Currency);
        }
    } // !TestLineAllowanceChargeCurrencyFallsBackToInvoiceCurrency()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version20)]
    [DataRow(ZUGFeRDVersion.Version23)]
    public void TestTaxCurrencyAedIsKept(ZUGFeRDVersion version)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Currency = CurrencyCodes.USD;
        desc.TaxCurrency = CurrencyCodes.AED;
        desc.TaxTotalAmountInAccountingCurrency = 200m;

        var loaded = _roundTrip(desc, version, Profile.Extended);

        Assert.AreEqual(CurrencyCodes.AED, loaded.TaxCurrency);
        Assert.AreEqual(200m, loaded.TaxTotalAmountInAccountingCurrency);
    } // !TestTaxCurrencyAedIsKept()


    [TestMethod]
    public void TestUblSellerIdIsKeptWithSepaCreditorIdentifier()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Seller.ID = new GlobalID(null, "SELLER-123");
        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "REF A-123");
        desc.AddDebitorFinancialAccount(iban: "DE21860000000086001055", bic: null);

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

        Assert.AreEqual("SELLER-123", loaded.Seller.ID.ID);
        Assert.IsNull(loaded.Seller.ID.SchemeID);
        Assert.AreEqual("DE98ZZZ09999999999", loaded.PaymentMeans.SEPACreditorIdentifier);
    } // !TestUblSellerIdIsKeptWithSepaCreditorIdentifier()


    [TestMethod]
    public void TestUblLineDocumentReferenceStaysOnItsLine()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].AddAdditionalReferencedDocument("OBJ-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.AAB);

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

        Assert.AreEqual(1, loaded.TradeLineItems[0].AdditionalReferencedDocuments.Count);
        Assert.AreEqual("OBJ-1", loaded.TradeLineItems[0].AdditionalReferencedDocuments[0].ID);
        Assert.AreEqual(0, loaded.TradeLineItems[1].AdditionalReferencedDocuments.Count);
    } // !TestUblLineDocumentReferenceStaysOnItsLine()


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TestUblCreditNoteWithOtherRootPrefix(bool leadingComment)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        var xml = _save(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

        // move the root element to an arbitrary prefix
        xml = System.Text.RegularExpressions.Regex.Replace(xml, @"<(\w+:)?CreditNote ", "<cn:CreditNote xmlns:cn=\"urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2\" ");
        xml = System.Text.RegularExpressions.Regex.Replace(xml, @"</(\w+:)?CreditNote>", "</cn:CreditNote>");
        Assert.Contains("<cn:CreditNote ", xml);
        if (leadingComment)
        {
            var rootIndex = xml.IndexOf("<cn:CreditNote ", StringComparison.Ordinal);
            xml = xml.Insert(rootIndex, $"<!--{new string('x', 2048)}-->");
        }

        var loaded = _load(xml);

        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("471102", loaded.InvoiceNo);
        Assert.AreEqual(2, loaded.TradeLineItems.Count);
        Assert.AreEqual(2, loaded.Notes.Count);
    } // !TestUblCreditNoteWithOtherRootPrefix()


    [TestMethod]
    public void TestZugferd20DeliveryNoteReferencedDocumentIsRead()
    {
        // written by this library
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetDeliveryNoteReferenceDocument("DN-1", new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified));
        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.IsNotNull(loaded.DeliveryNoteReferencedDocument);
        Assert.AreEqual("DN-1", loaded.DeliveryNoteReferencedDocument.ID);
        Assert.AreEqual(new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified), loaded.DeliveryNoteReferencedDocument.IssueDateTime);

        // schema conform D16B structure
        var xml = _save(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        xml = System.Text.RegularExpressions.Regex.Replace(xml,
            @"<ram:DeliveryNoteReferencedDocument>.*?</ram:DeliveryNoteReferencedDocument>",
            "<ram:DeliveryNoteReferencedDocument><ram:IssuerAssignedID>DN-2</ram:IssuerAssignedID><ram:FormattedIssueDateTime><qdt:DateTimeString format=\"102\">20240305</qdt:DateTimeString></ram:FormattedIssueDateTime></ram:DeliveryNoteReferencedDocument>",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.Contains("DN-2", xml);
        loaded = _load(xml);
        Assert.AreEqual("DN-2", loaded.DeliveryNoteReferencedDocument.ID);
        Assert.AreEqual(new DateTime(2024, 3, 5, 0, 0, 0, DateTimeKind.Unspecified), loaded.DeliveryNoteReferencedDocument.IssueDateTime);

        // official demo file
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_EXTENDED_Warenrechnung.xml");
        var demo = InvoiceDescriptor.Load(path);
        Assert.AreEqual("L87654321012345", demo.DeliveryNoteReferencedDocument?.ID);
    } // !TestZugferd20DeliveryNoteReferencedDocumentIsRead()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestZugferd1SepaCreditorIdentifierAndMandateReference(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "REF A-123");

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version1, profile);

        Assert.AreEqual("DE98ZZZ09999999999", loaded.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual("REF A-123", loaded.PaymentMeans.SEPAMandateReference);
    } // !TestZugferd1SepaCreditorIdentifierAndMandateReference()


    [TestMethod]
    public void TestZugferd1NoteWithoutCodes()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Notes.Clear();
        desc.AddNote("plain");
        desc.AddNote("coded", SubjectCodes.REG, ContentCodes.EEV);

        var xml = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        var loaded = _load(xml);

        Assert.AreEqual(2, loaded.Notes.Count);
        Assert.AreEqual("plain", loaded.Notes[0].Content);
        Assert.IsNull(loaded.Notes[0].SubjectCode);
        Assert.IsNull(loaded.Notes[0].ContentCode);
        Assert.AreEqual(SubjectCodes.REG, loaded.Notes[1].SubjectCode);
        Assert.AreEqual(ContentCodes.EEV, loaded.Notes[1].ContentCode);

        // re-saving must not add codes to the plain note
        var resaved = _save(loaded, ZUGFeRDVersion.Version1, Profile.Extended);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(resaved, "<ram:SubjectCode>").Count);
    } // !TestZugferd1NoteWithoutCodes()


    [TestMethod]
    public void TestZugferd23LineAdditionalReferencedDocumentsInTradeAgreement()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].AddAdditionalReferencedDocument("REF-916", AdditionalReferencedDocumentTypeCode.ReferenceDocument, code: null);
        desc.TradeLineItems[0].AddAdditionalReferencedDocument("OBJ-130", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.AAB);

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version23, Profile.Extended);

        var documents = loaded.TradeLineItems[0].AdditionalReferencedDocuments;
        Assert.AreEqual(2, documents.Count);
        Assert.IsTrue(documents.Any(d => d.ID == "REF-916" && d.TypeCode == AdditionalReferencedDocumentTypeCode.ReferenceDocument));
        Assert.IsTrue(documents.Any(d => d.ID == "OBJ-130" && d.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet));
        Assert.AreEqual(0, loaded.TradeLineItems[1].AdditionalReferencedDocuments.Count);
    } // !TestZugferd23LineAdditionalReferencedDocumentsInTradeAgreement()


    [TestMethod]
    [DataRow(Profile.Extended, 2)]
    [DataRow(Profile.Comfort, 1)]
    public void TestZugferd23MultipleLineAccountingAccounts(Profile profile, int expectedCount)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].AddReceivableSpecifiedTradeAccountingAccount("ACC1");
        desc.TradeLineItems[0].AddReceivableSpecifiedTradeAccountingAccount("ACC2");

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version23, profile);

        var accounts = loaded.TradeLineItems[0].ReceivableSpecifiedTradeAccountingAccounts;
        Assert.AreEqual(expectedCount, accounts.Count);
        Assert.AreEqual("ACC1", accounts[0].TradeAccountID);
        if (expectedCount > 1)
        {
            Assert.AreEqual("ACC2", accounts[1].TradeAccountID);
        }
    } // !TestZugferd23MultipleLineAccountingAccounts()


    [TestMethod]
    public void TestZugferd20BasicWLProfileIsRecognized()
    {
        var desc = InvoiceProvider.CreateInvoice();

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version20, Profile.BasicWL);
        Assert.AreEqual(Profile.BasicWL, loaded.Profile);

        // must be writable again with the loaded profile
        _save(loaded, ZUGFeRDVersion.Version20, loaded.Profile);

        var xml = _save(desc, ZUGFeRDVersion.Version20, Profile.Comfort)
            .Replace(">urn:cen.eu:en16931:2017<", ">urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:comfort<");
        Assert.Contains("urn:zugferd.de:2p0:comfort", xml);
        Assert.AreEqual(Profile.Comfort, _load(xml).Profile);
    } // !TestZugferd20BasicWLProfileIsRecognized()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1HeaderAdditionalReferencedDocumentsAreRead(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AdditionalReferencedDocuments.Clear();
        desc.AddAdditionalReferencedDocument("ADD-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, new DateTime(2018, 3, 4, 0, 0, 0, DateTimeKind.Unspecified), referenceTypeCode: ReferenceTypeCodes.AAB);
        desc.AddAdditionalReferencedDocument("ADD-2", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet);

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version1, profile);

        var docs = loaded.GetAdditionalReferencedDocuments();
        Assert.HasCount(2, docs);
        Assert.AreEqual("ADD-1", docs[0].ID);
        Assert.AreEqual(AdditionalReferencedDocumentTypeCode.ReferenceDocument, docs[0].TypeCode);
        Assert.AreEqual(ReferenceTypeCodes.AAB, docs[0].ReferenceTypeCode);
        Assert.AreEqual(new DateTime(2018, 3, 4, 0, 0, 0, DateTimeKind.Unspecified), docs[0].IssueDateTime);
        Assert.AreEqual("ADD-2", docs[1].ID);
        Assert.AreEqual(AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, docs[1].TypeCode);
        Assert.IsNull(docs[1].IssueDateTime);

        // line-level documents must not be picked up as header documents
        Assert.IsTrue(docs.TrueForAll(d => d.ID != null && d.ID.StartsWith("ADD-")));
    } // !TestVersion1HeaderAdditionalReferencedDocumentsAreRead()


    [TestMethod]
    public void TestUBLCreditNoteProjectReferenceIsReadAsProject()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.SpecifiedProcuringProject = new SpecifiedProcuringProject() { ID = "P1", Name = "Project 1" };
        int documentCount = desc.AdditionalReferencedDocuments.Count;

        var xml = _save(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.Contains("<cbc:DocumentTypeCode>50</cbc:DocumentTypeCode>", xml);

        var loaded = _load(xml);
        Assert.AreEqual("P1", loaded.SpecifiedProcuringProject?.ID);
        Assert.HasCount(documentCount, loaded.AdditionalReferencedDocuments);
        Assert.IsFalse(loaded.AdditionalReferencedDocuments.Exists(d => d.ID == "P1"));

        // saving again must still produce exactly one project reference
        var resaved = _save(loaded, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(resaved, "<cbc:DocumentTypeCode>50</cbc:DocumentTypeCode>").Count);
    } // !TestUBLCreditNoteProjectReferenceIsReadAsProject()


    [TestMethod]
    public void TestUBLInvoiceAdditionalDocumentWithTypeCode50IsKept()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddAdditionalReferencedDocument("DOC50", AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse);

        var loaded = _roundTrip(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.IsTrue(loaded.AdditionalReferencedDocuments.Exists(d => d.ID == "DOC50"));
        Assert.AreNotEqual("DOC50", loaded.SpecifiedProcuringProject?.ID);
    } // !TestUBLInvoiceAdditionalDocumentWithTypeCode50IsKept()
}
