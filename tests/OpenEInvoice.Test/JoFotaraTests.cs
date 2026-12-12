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
/// Tests for the Jordanian JoFotara e-invoice (UBL 2.1, profile reporting:1.0)
/// </summary>
[TestClass]
public class JoFotaraTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private const string _Uuid = "8d5d3e2a-6b1f-4c7e-9a43-2f1e0c9b7a10";


    [TestMethod]
    public void TestSalesInvoiceFollowsTheGuide()
    {
        var doc = _Save(_CreateSalesInvoice());

        Assert.AreEqual("reporting:1.0", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual(_Uuid, _Value(doc, "/*/cbc:UUID"));
        Assert.AreEqual("388", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("022", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "receivable general sales invoice");
        Assert.AreEqual("JOD", _Value(doc, "/*/cbc:TaxCurrencyCode"));
        Assert.AreEqual("17", _Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='ICV']/cbc:UUID"));
        Assert.AreEqual("11223344", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID"));
        Assert.AreEqual("TN", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeID"));
        Assert.AreEqual("JO-AM", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PostalAddress/cbc:CountrySubentityCode"));
        Assert.AreEqual("7654321", _Value(doc, "/*/cac:SellerSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID"), "income source sequence");
        Assert.AreEqual("JO", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount/@currencyID"));

        // 2 × 50 less 10 at 16 %, 20 zero rated, 5 exempt
        Assert.AreEqual("10.000", _Value(doc, "/*/cac:AllowanceCharge/cbc:Amount"), "sum of the line discounts");
        Assert.AreEqual("14.400", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("125.000", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"), "before discounts");
        Assert.AreEqual("10.000", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount"));
        Assert.AreEqual("129.400", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("129.400", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        const string line = "/*/cac:InvoiceLine[1]";
        Assert.AreEqual("PCE", _Value(doc, line + "/cbc:InvoicedQuantity/@unitCode"));
        Assert.AreEqual("90.000", _Value(doc, line + "/cbc:LineExtensionAmount"));
        Assert.AreEqual("14.400", _Value(doc, line + "/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("104.400", _Value(doc, line + "/cac:TaxTotal/cbc:RoundingAmount"));
        Assert.AreEqual("16.00", _Value(doc, line + "/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:Percent"));
        Assert.AreEqual("50.000", _Value(doc, line + "/cac:Price/cbc:PriceAmount"));
        Assert.AreEqual("10.000", _Value(doc, line + "/cac:Price/cac:AllowanceCharge/cbc:Amount"));
        Assert.AreEqual("O", _Value(doc, "/*/cac:InvoiceLine[2]/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"), "zero rated");
        Assert.AreEqual("Z", _Value(doc, "/*/cac:InvoiceLine[3]/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"), "exempt");
    } // !TestSalesInvoiceFollowsTheGuide()


    [TestMethod]
    public void TestRoundTrip()
    {
        var written = _Save(_CreateSalesInvoice());

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(_Uuid, loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual(17L, loaded.InvoiceCounter);
        Assert.AreEqual("7654321", loaded.Seller.BranchID);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(14.4m, loaded.TaxTotalAmount);
        Assert.AreEqual(129.4m, loaded.DuePayableAmount);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestSalesReturn()
    {
        var credit = _CreateSalesInvoice();
        credit.Type = InvoiceType.CreditNote;
        credit.InvoiceNo = "R-1001";
        credit.UniversallyUniqueIdentifier = "1b4e28ba-2fa1-41d2-883f-0016d3cca427";
        credit.GetTradeLineItems().RemoveRange(1, 2);
        credit.AddNote("Damaged goods");
        credit.AddInvoiceReferencedDocument("1001");
        credit.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = _Uuid;
        credit.GetInvoiceReferencedDocuments()[0].TotalAmount = 129.4m;

        var doc = _Save(credit);
        Assert.AreEqual("381", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("022", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"));
        Assert.AreEqual(_Uuid, _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:UUID"));
        Assert.AreEqual("129.400", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentDescription"));
        Assert.AreEqual("Damaged goods", _Value(doc, "/*/cac:PaymentMeans/cbc:InstructionNote"));
        Assert.AreEqual("90.000", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cbc:TaxableAmount"));
        Assert.AreEqual("0.000", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PrepaidAmount"));
        Assert.AreEqual("1", _Value(doc, "/*/cac:InvoiceLine/cac:Price/cbc:BaseQuantity"));
        Assert.AreEqual("90.000", _Value(doc, "/*/cac:InvoiceLine/cac:TaxTotal/cac:TaxSubtotal/cbc:TaxableAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(129.4m, loaded.GetInvoiceReferencedDocuments()[0].TotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestSalesReturn()


    [TestMethod]
    public void TestIncomeAndSpecialTaxInvoices()
    {
        var income = InvoiceDescriptor.CreateInvoice("5001", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.JOD);
        _SetSeller(income);
        income.SellerTaxRegistration.Clear();
        income.AddSellerTaxRegistration("11223344", TaxRegistrationSchemeID.FC);
        income.AddTradeLineItem("Consulting", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, taxPercent: 0m);
        var doc = _Save(income);
        Assert.AreEqual("011", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "cash income invoice");
        Assert.IsNull(_Value(doc, "/*/cac:TaxTotal"), "income invoices have no tax");
        Assert.IsNull(_Value(doc, "/*/cac:InvoiceLine/cac:TaxTotal"));
        Assert.AreEqual("0", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID"), "walk-in customer");
        Assert.AreEqual("300.000", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);

        var special = InvoiceDescriptor.CreateInvoice("6001", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.JOD);
        _SetSeller(special);
        var phone = special.AddTradeLineItem("Mobile phone", netUnitPrice: 200m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m);
        phone.AdditionalTaxes.Add(new TradeLineItemTax { CategoryCode = TaxCategoryCodes.S, TaxAmount = 52m });
        doc = _Save(special);
        Assert.AreEqual("013", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "cash special tax invoice");
        Assert.AreEqual("52.000", _Value(doc, "/*/cac:InvoiceLine/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='OTH']/cbc:TaxAmount"));
        Assert.AreEqual("40.320", _Value(doc, "/*/cac:InvoiceLine/cac:TaxTotal/cbc:TaxAmount"), "16 % on price and special tax");
        Assert.AreEqual("292.320", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);
    } // !TestIncomeAndSpecialTaxInvoices()


    [TestMethod]
    public void TestRejectsWhatJoFotaraCannotExpress()
    {
        var noUuid = _CreateSalesInvoice();
        noUuid.UniversallyUniqueIdentifier = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noUuid));

        var noCounter = _CreateSalesInvoice();
        noCounter.InvoiceCounter = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCounter));

        var euro = _CreateSalesInvoice();
        euro.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(euro));

        var wrongRate = _CreateSalesInvoice();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 15m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var documentDiscount = _CreateSalesInvoice();
        documentDiscount.AddTradeAllowance(null, CurrencyCodes.JOD, 5m, null, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 16m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentDiscount));

        var returnWithoutTotal = _CreateSalesInvoice();
        returnWithoutTotal.Type = InvoiceType.CreditNote;
        returnWithoutTotal.AddNote("Return");
        returnWithoutTotal.AddInvoiceReferencedDocument("1000");
        returnWithoutTotal.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = _Uuid;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(returnWithoutTotal));

        var receivableWithoutName = _CreateSalesInvoice();
        receivableWithoutName.BuyerTaxRegistration.Clear();
        receivableWithoutName.Buyer.Name = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(receivableWithoutName));
    } // !TestRejectsWhatJoFotaraCannotExpress()


    [TestMethod]
    public void TestOtherUblIsNotTakenForJoFotara()
    {
        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc
            + "\"><cbc:ProfileID>reporting:1.0</cbc:ProfileID><cbc:InvoiceTypeCode name=\"0100000\">388</cbc:InvoiceTypeCode></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorJoFotaraReader().IsReadableByThisReaderVersion(ubl), "ZATCA uses seven digit names");
    } // !TestOtherUblIsNotTakenForJoFotara()


    private static void _SetSeller(InvoiceDescriptor desc)
    {
        desc.UniversallyUniqueIdentifier = _Uuid;
        desc.InvoiceCounter = 17;
        desc.SetSeller("شركة المثال للتجارة", null, "Amman", null, CountryCodes.JO);
        desc.Seller.BranchID = "7654321";
        desc.AddSellerTaxRegistration("11223344", TaxRegistrationSchemeID.VA);
    } // !_SetSeller()


    private static InvoiceDescriptor _CreateSalesInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("1001", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.JOD);
        _SetSeller(desc);
        desc.SetBuyer("Example Customer LLC", "11118", "Amman", null, CountryCodes.JO);
        desc.Buyer.CountrySubdivisionName = "JO-AM";
        desc.AddBuyerTaxRegistration("99887766", TaxRegistrationSchemeID.VA);
        var item = desc.AddTradeLineItem("Office chair", netUnitPrice: 50m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m);
        item.AddSpecifiedTradeAllowance(CurrencyCodes.JOD, 100m, 10m, 10m, "Discount");
        desc.AddTradeLineItem("Medicine", netUnitPrice: 20m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddTradeLineItem("Bread", netUnitPrice: 5m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradePaymentTerms("30 days", new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        return desc;
    } // !_CreateSalesInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.JoFotara);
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
} // !JoFotaraTests
