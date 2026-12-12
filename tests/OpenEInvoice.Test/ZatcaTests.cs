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
/// Tests for the Saudi electronic invoice of ZATCA
/// </summary>
[TestClass]
public class ZatcaTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestStandardInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateSaudiInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("reporting:1.0", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("3cf5ee18-ee25-44ea-a444-2c37ba7f28be", _Value(doc, "/*/cbc:UUID"));
        Assert.AreEqual("388", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("0100000", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "standard tax invoice");
        Assert.AreEqual("SAR", _Value(doc, "/*/cbc:TaxCurrencyCode"));
        Assert.AreEqual("42", _Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='ICV']/cbc:UUID"));
        Assert.AreEqual("NWZlY2ViNjZmZmM4NmYzOGQ5NTI3ODZjNmQ2OTZjNzljMmRiYzIzOWRkNGU5MWI0NjcyOWQ3M2EyN2ZiNTdlOQ==",
            _Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='PIH']/cac:Attachment/cbc:EmbeddedDocumentBinaryObject"), "hash of the first invoice");
        Assert.AreEqual("urn:oasis:names:specification:ubl:dsig:enveloped:xades", _Value(doc, "/*/cac:Signature/cbc:SignatureMethod"));
        Assert.AreEqual("CRN", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeID"));
        Assert.AreEqual("King Fahd Road", _Value(doc, "//cac:AccountingSupplierParty//cac:PostalAddress/cbc:StreetName"));
        Assert.AreEqual("2322", _Value(doc, "//cac:AccountingSupplierParty//cac:PostalAddress/cbc:BuildingNumber"), "taken from the street");
        Assert.AreEqual("Al Olaya", _Value(doc, "//cac:AccountingSupplierParty//cac:PostalAddress/cbc:CitySubdivisionName"));
        Assert.AreEqual("399999999900003", _Value(doc, "//cac:AccountingSupplierParty//cac:PartyTaxScheme/cbc:CompanyID"));
        Assert.AreEqual("2026-12-10", _Value(doc, "/*/cac:Delivery/cbc:ActualDeliveryDate"));
        Assert.AreEqual("42", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("ZZZ", _Value(doc, "/*/cac:AllowanceCharge[cbc:ChargeIndicator='true']/cbc:AllowanceChargeReasonCode"));
        Assert.AreEqual("880.50", _Value(doc, "/*/cac:TaxTotal[not(cac:TaxSubtotal)]/cbc:TaxAmount"));
        Assert.AreEqual("SAR", _Value(doc, "/*/cac:TaxTotal[not(cac:TaxSubtotal)]/cbc:TaxAmount/@currencyID"));
        Assert.AreEqual("5870.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='S']/cbc:TaxableAmount"));
        Assert.AreEqual("VATEX-SA-35", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='Z']/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("Medicines and medical equipment", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='Z']/cac:TaxCategory/cbc:TaxExemptionReason"));
        Assert.AreEqual("VATEX-SA-29", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='E']/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("6220.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("7100.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual("885.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("6785.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cbc:RoundingAmount"), "line amount with VAT");

        var loaded = _Load(doc);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("INV-2026-0042", loaded.InvoiceNo);
        Assert.AreEqual(42L, loaded.InvoiceCounter);
        Assert.AreEqual("3cf5ee18-ee25-44ea-a444-2c37ba7f28be", loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("2322", loaded.Seller.BuildingNumber);
        Assert.AreEqual("Al Olaya", loaded.Seller.AddressLine3);
        Assert.AreEqual("1010010000", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual("CRN", loaded.Seller.SpecifiedLegalOrganization.RegistrationTypeCode);
        Assert.AreEqual(0, loaded.AdditionalReferencedDocuments.Count, "ICV, PIH and QR are no attachments");
        Assert.AreEqual(3, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(7100.50m, loaded.DuePayableAmount);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_SA_35, loaded.GetApplicableTradeTaxes().Single(t => t.CategoryCode == TaxCategoryCodes.Z).ExemptionReasonCode);

        var rewritten = _Save(loaded);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(_Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"), _Value(rewritten, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual(_Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='QR']//cbc:EmbeddedDocumentBinaryObject"),
            _Value(rewritten, "/*/cac:AdditionalDocumentReference[cbc:ID='QR']//cbc:EmbeddedDocumentBinaryObject"));
    } // !TestStandardInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestQrCodeContent()
    {
        var doc = _Save(_CreateSaudiInvoice());

        var tlv = Convert.FromBase64String(_Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='QR']//cbc:EmbeddedDocumentBinaryObject")!);
        var values = new List<string>();
        for (int i = 0; i < tlv.Length; i += 2 + tlv[i + 1])
        {
            Assert.AreEqual(values.Count + 1, tlv[i]);
            values.Add(System.Text.Encoding.UTF8.GetString(tlv, i + 2, tlv[i + 1]));
        }
        CollectionAssert.AreEqual(new[] { "Example Trading Co. LTD", "399999999900003", "2026-12-10T10:15:00", "7100.50", "880.50" }, values);
    } // !TestQrCodeContent()


    [TestMethod]
    public void TestSimplifiedInvoice()
    {
        var desc = _CreateSaudiInvoice();
        desc.Buyer = new Party { Name = "Walk-in customer" };
        desc.BuyerTaxRegistration.Clear();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("0200000", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"));
        Assert.IsNull(_Value(doc, "//cac:AccountingCustomerParty//cac:PostalAddress"));
        Assert.AreEqual("Walk-in customer", _Value(doc, "//cac:AccountingCustomerParty//cbc:RegistrationName"));
    } // !TestSimplifiedInvoice()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateSaudiInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.InvoiceNo = "CN-7";
        desc.AddNote("Returned goods");
        desc.AddInvoiceReferencedDocument("INV-2026-0040", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName, "ZATCA writes credit notes as Invoice");
        Assert.AreEqual("381", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("Returned goods", _Value(doc, "/*/cac:PaymentMeans/cbc:InstructionNote"));
        Assert.AreEqual("INV-2026-0040", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("Returned goods", loaded.Notes[0].Content);
        Assert.AreEqual("INV-2026-0040", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNote()


    [TestMethod]
    public void TestExportInForeignCurrency()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-2026-0043", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.USD);
        var saudi = _CreateSaudiInvoice();
        desc.InvoiceIssueTime = "11:00:00";
        desc.UniversallyUniqueIdentifier = "8d487816-70b8-4ade-a618-9d620b73814a";
        desc.InvoiceCounter = 43;
        desc.Seller = saudi.Seller;
        desc.AddSellerTaxRegistration("399999999900003", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Example Corp", "73301", "Austin", "1 Main Street", CountryCodes.US);
        desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, "US123456789");
        desc.TaxCurrency = CurrencyCodes.SAR;
        desc.TaxExchangeRate = 3.75m;
        desc.AddTradeLineItem("Printing equipment", netUnitPrice: 1000m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddTradeLineItem("Installation", netUnitPrice: 200m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("0100100", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "export");
        Assert.AreEqual("OTH", _Value(doc, "//cac:AccountingCustomerParty//cac:PartyIdentification/cbc:ID/@schemeID"));
        Assert.AreEqual("VATEX-SA-32", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='Z']/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("60.00", _Value(doc, "/*/cac:TaxTotal[cac:TaxSubtotal]/cbc:TaxAmount"));
        Assert.AreEqual("225.00", _Value(doc, "/*/cac:TaxTotal[not(cac:TaxSubtotal)]/cbc:TaxAmount"), "VAT in SAR");
        Assert.AreEqual("3.75", _Value(doc, "/*/cac:TaxExchangeRate/cbc:CalculationRate"));

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(3.75m, loaded.TaxExchangeRate);
        Assert.AreEqual(CountryCodes.US, loaded.Buyer.Country);
    } // !TestExportInForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatZatcaCannotExpress()
    {
        var noCounter = _CreateSaudiInvoice();
        noCounter.InvoiceCounter = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCounter));

        var noUuid = _CreateSaudiInvoice();
        noUuid.UniversallyUniqueIdentifier = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noUuid));

        var wrongVat = _CreateSaudiInvoice();
        wrongVat.SellerTaxRegistration.Clear();
        wrongVat.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongVat));

        var noBuildingNumber = _CreateSaudiInvoice();
        noBuildingNumber.Seller.Street = "King Fahd Road";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noBuildingNumber));

        var wrongRate = _CreateSaudiInvoice();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 19m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var creditWithoutReason = _CreateSaudiInvoice();
        creditWithoutReason.Type = InvoiceType.CreditNote;
        creditWithoutReason.AddInvoiceReferencedDocument("INV-1");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReason));

        var reverseCharge = _CreateSaudiInvoice();
        reverseCharge.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.AE;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(reverseCharge));
    } // !TestRejectsWhatZatcaCannotExpress()


    [TestMethod]
    public void TestPlainUblIsNotTakenForZatca()
    {
        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc
            + "\"><cbc:CustomizationID>urn:cen.eu:en16931:2017</cbc:CustomizationID><cbc:ProfileID>urn:fdc:peppol.eu:2017:poacc:billing:01:1.0</cbc:ProfileID></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorZatcaReader().IsReadableByThisReaderVersion(ubl));
    } // !TestPlainUblIsNotTakenForZatca()


    private static InvoiceDescriptor _CreateSaudiInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-2026-0042", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.SAR);
        desc.InvoiceIssueTime = "10:15:00";
        desc.UniversallyUniqueIdentifier = "3cf5ee18-ee25-44ea-a444-2c37ba7f28be";
        desc.InvoiceCounter = 42;
        desc.SetSeller("Example Trading Co. LTD", "12345", "Riyadh", "King Fahd Road 2322", CountryCodes.SA);
        desc.Seller.AddressLine3 = "Al Olaya";
        desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, "1010010000");
        desc.AddSellerTaxRegistration("399999999900003", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Sample Buyer Co.", "12222", "Riyadh", "Salah Al-Din Street", CountryCodes.SA);
        desc.Buyer.BuildingNumber = "1111";
        desc.Buyer.AddressLine3 = "Al Murooj";
        desc.AddBuyerTaxRegistration("399999999800003", TaxRegistrationSchemeID.VA);
        var laptop = desc.AddTradeLineItem("Laptop", netUnitPrice: 3000m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m, sellerAssignedID: "LP-1");
        laptop.AddSpecifiedTradeAllowance(CurrencyCodes.SAR, 6000m, 100m, "Volume discount");
        desc.AddTradeLineItem("Medicine", netUnitPrice: 50m, unitCode: QuantityCodes.H87, billedQuantity: 3m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddTradeLineItem("Insurance", netUnitPrice: 200m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.SAR, 50m, "Loyalty discount", TaxTypes.VAT, TaxCategoryCodes.S, 15m);
        desc.AddTradeCharge(null, CurrencyCodes.SAR, 20m, "Delivery", TaxTypes.VAT, TaxCategoryCodes.S, 15m);
        desc.AddApplicableTradeTax(5870m, 15m, 880.5m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(150m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z, exemptionReasonCode: TaxExemptionReasonCodes.VATEX_SA_35);
        desc.AddApplicableTradeTax(200m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReasonCode: TaxExemptionReasonCodes.VATEX_SA_29);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.PaymentToBankAccount);
        return desc;
    } // !_CreateSaudiInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Zatca);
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


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\oioubl\2.1\xsd\maindoc\UBL-Invoice-2.1.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !ZatcaTests
