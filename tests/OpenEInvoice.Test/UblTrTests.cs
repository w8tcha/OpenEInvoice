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
/// Tests for the Turkish electronic invoice of the GIB (UBL-TR 1.2)
/// </summary>
[TestClass]
public class UblTrTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestInvoiceFollowsTheGibRules()
    {
        var doc = _Save(_CreateTurkishInvoice());

        Assert.AreEqual("2.1", _Value(doc, "/*/cbc:UBLVersionID"));
        Assert.AreEqual("TR1.2", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("TEMELFATURA", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("false", _Value(doc, "/*/cbc:CopyIndicator"));
        Assert.AreEqual("f47ac10b-58cc-4372-a567-0e02b2c3d479", _Value(doc, "/*/cbc:UUID"));
        Assert.AreEqual("SATIS", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("2", _Value(doc, "/*/cbc:LineCountNumeric"));
        Assert.IsNotNull(doc.SelectSingleNode("/*/*[local-name()='UBLExtensions']/*/*[local-name()='ExtensionContent']"), "place for the signature");
        Assert.AreEqual("1288331521", _Value(doc, "/*/cac:Signature/cbc:ID[@schemeID='VKN_TCKN']"));
        Assert.AreEqual("1288331521", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='VKN']"));
        Assert.AreEqual("9205121120", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='VKN']"), "without the country prefix");
        Assert.AreEqual("Beşiktaş", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PostalAddress/cbc:CitySubdivisionName"));
        Assert.AreEqual("Türkiye", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PostalAddress/cac:Country/cbc:Name"));
        Assert.AreEqual("Beşiktaş", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cac:TaxScheme/cbc:Name"), "tax office");
        Assert.AreEqual("0015", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[1]/cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode"));
        Assert.AreEqual("9501.50", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("47650.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("57151.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual("47500.00", _Value(doc, "/*/cac:InvoiceLine[1]/cbc:LineExtensionAmount"), "after the line discount");
        Assert.AreEqual("0.05", _Value(doc, "/*/cac:InvoiceLine[1]/cac:AllowanceCharge/cbc:MultiplierFactorNumeric"));
        Assert.AreEqual("9500.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("20", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cac:TaxSubtotal/cbc:Percent"));
    } // !TestInvoiceFollowsTheGibRules()


    [TestMethod]
    public void TestRoundTrip()
    {
        var desc = _CreateTurkishInvoice();
        desc.BusinessProcess = "TICARIFATURA";
        var written = _Save(desc);

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("TICARIFATURA", loaded.BusinessProcess);
        Assert.AreEqual("ABC2026000000042", loaded.InvoiceNo);
        Assert.AreEqual("f47ac10b-58cc-4372-a567-0e02b2c3d479", loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("1288331521", loaded.SellerTaxRegistration.Single().No);
        Assert.AreEqual("Çankaya", loaded.Buyer.TaxOffice);
        Assert.AreEqual("75/A", loaded.Buyer.BuildingNumber);
        Assert.AreEqual(20m, loaded.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual(TaxCategoryCodes.S, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(9501.5m, loaded.TaxTotalAmount);
        Assert.AreEqual(57151.5m, loaded.DuePayableAmount);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestWithholding()
    {
        var desc = _CreateTurkishInvoice();
        var service = desc.AddTradeLineItem("Temizlik hizmeti", netUnitPrice: 10000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 20m);
        service.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, Withheld = true, SchemeName = "613", Percent = 90m });
        var doc = _Save(desc);

        Assert.AreEqual("TEVKIFAT", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("1800.00", _Value(doc, "/*/cac:WithholdingTaxTotal/cbc:TaxAmount"), "90 % of the VAT");
        Assert.AreEqual("2000.00", _Value(doc, "/*/cac:WithholdingTaxTotal/cac:TaxSubtotal/cbc:TaxableAmount"));
        Assert.AreEqual("613", _Value(doc, "/*/cac:WithholdingTaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode"));
        Assert.AreEqual("613", _Value(doc, "/*/cac:InvoiceLine[3]/cac:WithholdingTaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode"));
        Assert.AreEqual("69151.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("67351.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        var loaded = _Load(doc);
        var tax = loaded.GetTradeLineItems()[2].AdditionalTaxes.Single();
        Assert.IsTrue(tax.Withheld);
        Assert.AreEqual("613", tax.SchemeName);
        Assert.AreEqual(90m, tax.Percent);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestWithholding()


    [TestMethod]
    public void TestExemptionAndReturn()
    {
        var exempt = _CreateTurkishInvoice();
        exempt.AddTradeLineItem("Diplomatik teslim", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m)
            .TaxExemptionReason = "301 11/1-a Mal ihracatı";
        var doc = _Save(exempt);
        Assert.AreEqual("ISTISNA", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("301", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cbc:Percent='0']/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("11/1-a Mal ihracatı", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cbc:Percent='0']/cac:TaxCategory/cbc:TaxExemptionReason"));
        var loaded = _Load(doc);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);

        var registeredExport = _CreateTurkishInvoice();
        registeredExport.AddTradeLineItem("İhraç kayıtlı teslim", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m)
            .TaxExemptionReason = "701 3065 G.39/1-a";
        Assert.AreEqual("IHRACKAYITLI", _Value(_Save(registeredExport), "/*/cbc:InvoiceTypeCode"));

        var credit = _CreateTurkishInvoice();
        credit.Type = InvoiceType.CreditNote;
        credit.BusinessProcess = "TICARIFATURA";
        credit.AddInvoiceReferencedDocument("ABC2026000000041", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));
        doc = _Save(credit);
        Assert.AreEqual("IADE", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("TEMELFATURA", _Value(doc, "/*/cbc:ProfileID"), "no returns in the commercial invoice");
        Assert.AreEqual("IADE", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentTypeCode"));
        Assert.AreEqual("ABC2026000000041", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("ABC2026000000041", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestExemptionAndReturn()


    [TestMethod]
    public void TestArchiveInvoiceToAPersonInForeignCurrency()
    {
        var desc = _CreateTurkishInvoice();
        desc.BusinessProcess = "EARSIVFATURA";
        desc.Buyer.Name = "Ali Yılmaz";
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("12345678901", TaxRegistrationSchemeID.FC);
        desc.Currency = CurrencyCodes.USD;
        desc.TaxExchangeRate = 42.1234m;
        var doc = _Save(desc);

        Assert.AreEqual("EARSIVFATURA", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("12345678901", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='TCKN']"));
        Assert.AreEqual("Ali", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:Person/cbc:FirstName"));
        Assert.AreEqual("Yılmaz", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:Person/cbc:FamilyName"));
        Assert.AreEqual("42.1234", _Value(doc, "/*/cac:PricingExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("TRY", _Value(doc, "/*/cac:PricingExchangeRate/cbc:TargetCurrencyCode"));
        Assert.AreEqual("USD", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount/@currencyID"));

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(42.1234m, loaded.TaxExchangeRate);
        Assert.AreEqual("Ali Yılmaz", loaded.Buyer.Name);
    } // !TestArchiveInvoiceToAPersonInForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatUblTrCannotExpress()
    {
        var wrongNumber = _CreateTurkishInvoice();
        wrongNumber.InvoiceNo = "INV-42";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongNumber));

        var noUuid = _CreateTurkishInvoice();
        noUuid.UniversallyUniqueIdentifier = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noUuid));

        var noTaxNumber = _CreateTurkishInvoice();
        noTaxNumber.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noTaxNumber));

        var exemptWithoutCode = _CreateTurkishInvoice();
        exemptWithoutCode.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.E;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(exemptWithoutCode));

        var documentAllowance = _CreateTurkishInvoice();
        documentAllowance.AddTradeAllowance(null, CurrencyCodes.TRY, 100m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 20m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentAllowance));

        var wrongWithholding = _CreateTurkishInvoice();
        wrongWithholding.GetTradeLineItems()[0].AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, Withheld = true, SchemeName = "613", Percent = 50m });
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongWithholding));

        var creditWithoutReference = _CreateTurkishInvoice();
        creditWithoutReference.Type = InvoiceType.CreditNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));

        var foreignWithoutRate = _CreateTurkishInvoice();
        foreignWithoutRate.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignWithoutRate));
    } // !TestRejectsWhatUblTrCannotExpress()


    [TestMethod]
    public void TestPlainUblIsNotTakenForUblTr()
    {
        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc
            + "\"><cbc:CustomizationID>urn:cen.eu:en16931:2017</cbc:CustomizationID></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorUblTrReader().IsReadableByThisReaderVersion(ubl));
    } // !TestPlainUblIsNotTakenForUblTr()


    private static InvoiceDescriptor _CreateTurkishInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("ABC2026000000042", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.TRY);
        desc.InvoiceIssueTime = "14:42:00";
        desc.UniversallyUniqueIdentifier = "f47ac10b-58cc-4372-a567-0e02b2c3d479";
        desc.SetSeller("Örnek Ticaret A.Ş.", "34100", "İstanbul", "Papatya Caddesi Yasemin Sokak", CountryCodes.TR);
        desc.Seller.BuildingNumber = "21";
        desc.Seller.AddressLine3 = "Beşiktaş";
        desc.Seller.TaxOffice = "Beşiktaş";
        desc.AddSellerTaxRegistration("1288331521", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Alıcı Limited Şirketi", "06100", "Ankara", "Ihlamur Mahallesi Selvi Caddesi", CountryCodes.TR);
        desc.Buyer.BuildingNumber = "75/A";
        desc.Buyer.AddressLine3 = "Çankaya";
        desc.Buyer.TaxOffice = "Çankaya";
        desc.AddBuyerTaxRegistration("TR9205121120", TaxRegistrationSchemeID.VA);
        var notebook = desc.AddTradeLineItem("Dizüstü bilgisayar", netUnitPrice: 25000m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 20m,
            sellerAssignedID: "NB-1");
        notebook.AddSpecifiedTradeAllowance(CurrencyCodes.TRY, 50000m, 2500m, 5m, "İskonto");
        desc.AddTradeLineItem("Ekmek", netUnitPrice: 10m, unitCode: QuantityCodes.KGM, billedQuantity: 15m, categoryCode: TaxCategoryCodes.S, taxPercent: 1m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.PaymentToBankAccount);
        desc.AddCreditorFinancialAccount("TR330006100519786457841326", null);
        desc.AddTradePaymentTerms("30 gün vadeli", new DateTime(2027, 1, 9, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddNote("Teşekkür ederiz.");
        return desc;
    } // !_CreateTurkishInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UblTr);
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
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !UblTrTests
