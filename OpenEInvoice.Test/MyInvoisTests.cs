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
/// Tests for the Malaysian electronic invoice of the LHDNM (MyInvois, UBL 2.1 document version 1.1)
/// </summary>
[TestClass]
public class MyInvoisTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestInvoiceFollowsTheMyInvoisStructure()
    {
        var doc = _Save(_CreateMalaysianInvoice());

        Assert.AreEqual("01", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("1.1", _Value(doc, "/*/cbc:InvoiceTypeCode/@listVersionID"));
        Assert.AreEqual("09:15:00Z", _Value(doc, "/*/cbc:IssueTime"));
        Assert.AreEqual("MYR", _Value(doc, "/*/cbc:TaxCurrencyCode"));
        Assert.AreEqual("urn:oasis:names:specification:ubl:signature:Invoice", _Value(doc, "/*/cac:Signature/cbc:ID"));

        const string seller = "/*/cac:AccountingSupplierParty/cac:Party";
        Assert.AreEqual("46510", _Value(doc, seller + "/cbc:IndustryClassificationCode"));
        Assert.AreEqual("Wholesale of computer hardware, software and peripherals", _Value(doc, seller + "/cbc:IndustryClassificationCode/@name"));
        Assert.AreEqual("C2584563222", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID[@schemeID='TIN']"));
        Assert.AreEqual("202001234567", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID[@schemeID='BRN']"));
        Assert.AreEqual("W10-1808-32000001", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID[@schemeID='SST']"));
        Assert.AreEqual("NA", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID[@schemeID='TTX']"));
        Assert.AreEqual("14", _Value(doc, seller + "/cac:PostalAddress/cbc:CountrySubentityCode"), "Kuala Lumpur");
        Assert.AreEqual("MYS", _Value(doc, seller + "/cac:PostalAddress/cac:Country/cbc:IdentificationCode"));
        Assert.AreEqual("Persiaran Jaya", _Value(doc, seller + "/cac:PostalAddress/cac:AddressLine[3]/cbc:Line"));
        Assert.AreEqual("+60312345678", _Value(doc, seller + "/cac:Contact/cbc:Telephone"));
        Assert.AreEqual("10", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PostalAddress/cbc:CountrySubentityCode"), "Selangor");
        Assert.AreEqual("NA", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='SST']"));
        Assert.AreEqual("03", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));

        // sales tax 10 % on 5400, service tax 8 % on 1500, exemption on 200
        Assert.AreEqual("660.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("540.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='01']/cbc:TaxAmount"));
        Assert.AreEqual("1500.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='02']/cbc:TaxableAmount"));
        Assert.AreEqual("200.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='E']/cbc:TaxableAmount"));
        Assert.AreEqual("OTH", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[1]/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("UN/ECE 5153", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[1]/cac:TaxCategory/cac:TaxScheme/cbc:ID/@schemeID"));
        Assert.AreEqual("7100.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("7100.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("7760.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("7760.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        const string laptop = "/*/cac:InvoiceLine[1]";
        Assert.AreEqual("5400.00", _Value(doc, laptop + "/cbc:LineExtensionAmount"));
        Assert.AreEqual("0.1", _Value(doc, laptop + "/cac:AllowanceCharge/cbc:MultiplierFactorNumeric"), "rate as a factor");
        Assert.AreEqual("600.00", _Value(doc, laptop + "/cac:AllowanceCharge/cbc:Amount"));
        Assert.AreEqual("10.00", _Value(doc, laptop + "/cac:TaxTotal/cac:TaxSubtotal/cbc:Percent"));
        Assert.AreEqual("003", _Value(doc, laptop + "/cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode[@listID='CLASS']"));
        Assert.AreEqual("8471.30.1000", _Value(doc, laptop + "/cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode[@listID='PTC']"));
        Assert.AreEqual("MYS", _Value(doc, laptop + "/cac:Item/cac:OriginCountry/cbc:IdentificationCode"));
        Assert.AreEqual("6000.00", _Value(doc, laptop + "/cac:ItemPriceExtension/cbc:Amount"), "subtotal before the discount");
        Assert.AreEqual("Exempted under the Sales Tax (Goods Exempted From Tax) Order 2022",
            _Value(doc, "/*/cac:InvoiceLine[3]/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:TaxExemptionReason"));
    } // !TestInvoiceFollowsTheMyInvoisStructure()


    [TestMethod]
    public void TestRoundTrip()
    {
        var written = _Save(_CreateMalaysianInvoice());

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("INV-2026-0042", loaded.InvoiceNo);
        Assert.AreEqual("46510", loaded.SellerActivityCode);
        Assert.AreEqual("C2584563222", loaded.SellerTaxRegistration.Single(r => r.SchemeID == TaxRegistrationSchemeID.FC).No);
        Assert.AreEqual("BRN", loaded.Seller.SpecifiedLegalOrganization.RegistrationTypeCode);
        Assert.AreEqual("Wilayah Persekutuan Kuala Lumpur", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual(CountryCodes.MY, loaded.Buyer.Country);
        Assert.AreEqual(TaxCategoryCodes.SA, loaded.GetTradeLineItems()[0].TaxCategoryCode, "sales tax");
        Assert.AreEqual(TaxCategoryCodes.SE, loaded.GetTradeLineItems()[1].TaxCategoryCode, "service tax");
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].SpecifiedTradeAllowanceCharges[0].ChargePercentage);
        Assert.AreEqual(660m, loaded.TaxTotalAmount);
        Assert.AreEqual(7760m, loaded.DuePayableAmount);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestTourismTax()
    {
        var desc = _CreateMalaysianInvoice();
        desc.Seller.TourismTaxRegistration = "141-1234-56789012";
        var room = desc.AddTradeLineItem("Deluxe room", netUnitPrice: 300m, unitCode: QuantityCodes.DAY, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 8m);
        room.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "022");
        room.AdditionalTaxes.Add(new TradeLineItemTax { CategoryCode = TaxCategoryCodes.TTX, PerUnitAmount = 10m });

        var doc = _Save(desc);
        const string line = "/*/cac:InvoiceLine[4]";
        Assert.AreEqual("102.00", _Value(doc, line + "/cac:TaxTotal/cbc:TaxAmount"), "8 % of 900 plus 3 nights of 10");
        Assert.AreEqual("03", _Value(doc, line + "/cac:TaxTotal/cac:TaxSubtotal[2]/cac:TaxCategory/cbc:ID"));
        Assert.AreEqual("3", _Value(doc, line + "/cac:TaxTotal/cac:TaxSubtotal[2]/cbc:BaseUnitMeasure"));
        Assert.AreEqual("10.00", _Value(doc, line + "/cac:TaxTotal/cac:TaxSubtotal[2]/cbc:PerUnitAmount"));
        Assert.AreEqual("30.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='03']/cbc:TaxAmount"));
        Assert.AreEqual("141-1234-56789012", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='TTX']"));
        Assert.AreEqual("762.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[3].AdditionalTaxes.Single().PerUnitAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestTourismTax()


    [TestMethod]
    public void TestCreditNoteInForeignCurrency()
    {
        var desc = _CreateMalaysianInvoice();
        desc.Type = InvoiceType.SelfBilledCreditNote;
        desc.Currency = CurrencyCodes.USD;
        desc.TaxExchangeRate = 4.4m;
        desc.AddInvoiceReferencedDocument("INV-2026-0001");
        desc.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = "F9D425P6DS7D8IU";

        var doc = _Save(desc);
        Assert.AreEqual("12", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("USD", _Value(doc, "/*/cbc:DocumentCurrencyCode"));
        Assert.AreEqual("4.4", _Value(doc, "/*/cac:TaxExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("MYR", _Value(doc, "/*/cac:TaxExchangeRate/cbc:TargetCurrencyCode"));
        Assert.AreEqual("INV-2026-0001", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        Assert.AreEqual("F9D425P6DS7D8IU", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:UUID"));
        Assert.AreEqual("USD", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount/@currencyID"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.SelfBilledCreditNote, loaded.Type);
        Assert.AreEqual(4.4m, loaded.TaxExchangeRate);
        Assert.AreEqual("F9D425P6DS7D8IU", loaded.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier);

        // a refund note is read as a credit note
        doc.SelectSingleNode("/*/*[local-name()='InvoiceTypeCode']")!.InnerText = "04";
        Assert.AreEqual(InvoiceType.CreditNote, _Load(doc).Type);
    } // !TestCreditNoteInForeignCurrency()


    [TestMethod]
    public void TestConsolidatedInvoiceToTheGeneralPublic()
    {
        var desc = _CreateMalaysianInvoice();
        desc.Buyer = new Party { Name = "General Public", SpecifiedLegalOrganization = new LegalOrganization(null, "NA") };
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("EI00000000010", TaxRegistrationSchemeID.FC);
        desc.SetBuyerContact(null, phoneno: "NA");

        var doc = _Save(desc);
        const string address = "/*/cac:AccountingCustomerParty/cac:Party/cac:PostalAddress";
        Assert.AreEqual("NA", _Value(doc, address + "/cac:AddressLine/cbc:Line"));
        Assert.AreEqual(string.Empty, _Value(doc, address + "/cbc:CityName"));
        Assert.AreEqual(string.Empty, _Value(doc, address + "/cac:Country/cbc:IdentificationCode"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);
    } // !TestConsolidatedInvoiceToTheGeneralPublic()


    [TestMethod]
    public void TestRejectsWhatMyInvoisCannotExpress()
    {
        var noTin = _CreateMalaysianInvoice();
        noTin.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noTin));

        var noActivity = _CreateMalaysianInvoice();
        noActivity.SellerActivityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noActivity));

        var noClassification = _CreateMalaysianInvoice();
        noClassification.AddTradeLineItem("Cable", netUnitPrice: 10m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noClassification));

        var unknownRate = _CreateMalaysianInvoice();
        unknownRate.GetTradeLineItems()[0].TaxPercent = 7m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(unknownRate));

        var noState = _CreateMalaysianInvoice();
        noState.Buyer.CountrySubdivisionName = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noState));

        var creditWithoutUuid = _CreateMalaysianInvoice();
        creditWithoutUuid.Type = InvoiceType.CreditNote;
        creditWithoutUuid.AddInvoiceReferencedDocument("INV-2026-0001");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutUuid));

        var foreignWithoutRate = _CreateMalaysianInvoice();
        foreignWithoutRate.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignWithoutRate));

        var taxedAllowance = _CreateMalaysianInvoice();
        taxedAllowance.AddTradeAllowance(null, CurrencyCodes.MYR, 100m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(taxedAllowance));
    } // !TestRejectsWhatMyInvoisCannotExpress()


    [TestMethod]
    public void TestOtherUblIsNotTakenForMyInvois()
    {
        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc
            + "\"><cbc:CustomizationID>urn:peppol:pint:billing-1@my-1</cbc:CustomizationID><cbc:InvoiceTypeCode>380</cbc:InvoiceTypeCode></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorMyInvoisReader().IsReadableByThisReaderVersion(ubl));
    } // !TestOtherUblIsNotTakenForMyInvois()


    private static InvoiceDescriptor _CreateMalaysianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-2026-0042", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.MYR);
        desc.InvoiceIssueTime = "09:15:00";
        desc.SellerActivityCode = "46510";
        desc.SetSeller("Syarikat Contoh Sdn. Bhd.", "50480", "Kuala Lumpur", "Lot 66", CountryCodes.MY);
        desc.Seller.Street2 = "Bangunan Merdeka";
        desc.Seller.AddressLine3 = "Persiaran Jaya";
        desc.Seller.CountrySubdivisionName = "Kuala Lumpur";
        desc.Seller.Description = "Wholesale of computer hardware, software and peripherals";
        desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, "202001234567");
        desc.AddSellerTaxRegistration("C2584563222", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("W10-1808-32000001", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact(phoneno: "+60312345678", emailAddress: "billing@contoh.example");
        desc.SetBuyer("Hebat Group Sdn. Bhd.", "46000", "Petaling Jaya", "No. 8, Jalan 14/22", CountryCodes.MY);
        desc.Buyer.CountrySubdivisionName = "Selangor";
        desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, "201901234567");
        desc.AddBuyerTaxRegistration("C2584563200", TaxRegistrationSchemeID.FC);
        desc.SetBuyerContact(null, phoneno: "+60376543210");

        var laptop = desc.AddTradeLineItem("Laptop", netUnitPrice: 3000m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        laptop.AddSpecifiedTradeAllowance(CurrencyCodes.MYR, 6000m, 600m, 10m, "Volume discount");
        laptop.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "003");
        laptop.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "8471.30.1000");
        laptop.OriginTradeCountry = CountryCodes.MY;
        var setup = desc.AddTradeLineItem("Installation service", netUnitPrice: 1500m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 8m);
        setup.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "022");
        var reader = desc.AddTradeLineItem("E-book reader", netUnitPrice: 200m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        reader.TaxExemptionReason = "Exempted under the Sales Tax (Goods Exempted From Tax) Order 2022";
        reader.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "022");

        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddCreditorFinancialAccount(string.Empty, null, id: "1234567890123");
        desc.AddTradePaymentTerms("Payment within 30 days");
        return desc;
    } // !_CreateMalaysianInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MyInvois);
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
} // !MyInvoisTests
