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
/// Tests for the Colombian electronic invoice of DIAN
/// </summary>
[TestClass]
public class DianTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private const string _Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    private const string _Sts = "dian:gov:co:facturaelectronica:Structures-2-1";


    [TestMethod]
    public void TestCufeOfTheTechnicalAnnexExample()
    {
        // example of the DIAN technical annex: invoice 323200000129 with 1,500,000.00 plus 19 % IVA
        var desc = InvoiceDescriptor.CreateInvoice("323200000129", new DateTime(2019, 1, 16, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.COP);
        desc.InvoiceIssueTime = "10:53:10";
        desc.NumberingAuthorization = new NumberingAuthorization
        {
            ID = "18760000001", StartDate = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), EndDate = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Unspecified),
            From = 1, To = 999999999999, TechnicalKey = "693ff6f2a553c3646a063436fd4dd9ded0311471"
        };
        desc.IssuingSoftware = new IssuingSoftware { ID = "56f2ae4e-9812-4fad-9255-08fcfcd5ccb0", ProviderID = "700085371", Pin = "12345" };
        desc.SetSeller("Proveedor SAS", "110111", "Bogotá", "Calle 1 # 2-3", CountryCodes.CO);
        desc.Seller.CityCode = "11001";
        desc.AddSellerTaxRegistration("700085371", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Cliente SA", "110111", "Bogotá", "Carrera 7 # 8-9", CountryCodes.CO);
        desc.Buyer.CityCode = "11001";
        desc.AddBuyerTaxRegistration("800199436", TaxRegistrationSchemeID.FC);
        desc.AddTradeLineItem("Servicio", netUnitPrice: 1500000m, unitCode: QuantityCodes.E48, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        var doc = _Save(desc);

        Assert.AreEqual("8bb918b19ba22a694f1da11c643b5e9de39adf60311cf179179e9b33381030bcd4c3c3f156c506ed5908f9276f5bd9b4", _Value(doc, "/*/cbc:UUID"));
        Assert.AreEqual("1785000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
    } // !TestCufeOfTheTechnicalAnnexExample()


    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateColombianInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("UBL 2.1", _Value(doc, "/*/cbc:UBLVersionID"));
        Assert.AreEqual("10", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("DIAN 2.1: Factura Electrónica de Venta", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("2", _Value(doc, "/*/cbc:ProfileExecutionID"));
        Assert.AreEqual("CUFE-SHA384", _Value(doc, "/*/cbc:UUID/@schemeName"));
        Assert.AreEqual(96, _Value(doc, "/*/cbc:UUID")!.Length);
        Assert.AreEqual("10:15:00-05:00", _Value(doc, "/*/cbc:IssueTime"));
        Assert.AreEqual("01", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("18760000001", _Value(doc, "//sts:InvoiceControl/sts:InvoiceAuthorization"));
        Assert.AreEqual("SETP", _Value(doc, "//sts:InvoiceControl/sts:AuthorizedInvoices/sts:Prefix"));
        Assert.AreEqual(InvoiceDescriptorDianWriter.Sha384("56f2ae4e-9812-4fad-9255-08fcfcd5ccb0" + "12345" + "SETP990000042"), _Value(doc, "//sts:SoftwareSecurityCode"));
        Assert.AreEqual("4", _Value(doc, "//sts:AuthorizationProvider/sts:AuthorizationProviderID/@schemeID"));
        StringAssert.StartsWith(_Value(doc, "//sts:QRCode"), "https://catalogo-vpfe-hab.dian.gov.co/document/searchqr?documentkey=");
        Assert.AreEqual("900373115", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID"));
        Assert.AreEqual("3", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID/@schemeID"), "check digit of the NIT");
        Assert.AreEqual("O-13", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cbc:TaxLevelCode"));
        Assert.AreEqual("11001", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PhysicalLocation/cac:Address/cbc:ID"));
        Assert.AreEqual("11", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PhysicalLocation/cac:Address/cbc:CountrySubentityCode"));
        Assert.AreEqual("2", _Value(doc, "//cac:AccountingCustomerParty/cbc:AdditionalAccountID"), "a natural person with cédula");
        Assert.AreEqual("13", _Value(doc, "//cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeName"));
        Assert.AreEqual("2", _Value(doc, "/*/cac:PaymentMeans/cbc:ID"), "payment on credit");
        Assert.AreEqual("42", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        // the document allowance is spread over the IVA 19 % lines: 1,000,000 and 200,000 less 60,000
        Assert.AreEqual("50000.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:AllowanceCharge/cbc:Amount"));
        Assert.AreEqual("950000.00", _Value(doc, "/*/cac:InvoiceLine[1]/cbc:LineExtensionAmount"));
        Assert.AreEqual("180500.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("05", _Value(doc, "/*/cac:InvoiceLine[1]/cac:WithholdingTaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("27075.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:WithholdingTaxTotal/cbc:TaxAmount"), "ReteIVA: 15 % of the IVA");
        Assert.AreEqual("04", _Value(doc, "/*/cac:InvoiceLine[3]/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.IsNull(_Value(doc, "/*/cac:InvoiceLine[4]/cac:TaxTotal"), "excluded from IVA");
        Assert.AreEqual("01", _Value(doc, "/*/cac:TaxTotal[1]/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("216600.00", _Value(doc, "/*/cac:TaxTotal[1]/cbc:TaxAmount"));
        Assert.AreEqual("8000.00", _Value(doc, "/*/cac:TaxTotal[2]/cbc:TaxAmount"));
        Assert.AreEqual("1240000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("1240000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("1464600.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("SETP990000042", loaded.InvoiceNo);
        Assert.AreEqual("10:15:00", loaded.InvoiceIssueTime);
        Assert.IsTrue(loaded.TestEnvironment);
        Assert.AreEqual("18760000001", loaded.NumberingAuthorization.ID);
        Assert.AreEqual(990000000L, loaded.NumberingAuthorization.From);
        Assert.AreEqual("56f2ae4e-9812-4fad-9255-08fcfcd5ccb0", loaded.IssuingSoftware.ID);
        Assert.AreEqual("900373115", loaded.SellerTaxRegistration.First(t => t.SchemeID == TaxRegistrationSchemeID.FC).No);
        Assert.AreEqual("O-13", loaded.SellerTaxRegime);
        Assert.AreEqual("11001", loaded.Seller.CityCode);
        Assert.AreEqual("1020304050", loaded.Buyer.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual(4, loaded.GetTradeLineItems().Count);
        var line = loaded.GetTradeLineItems()[0];
        Assert.AreEqual(950000m, line.LineTotalAmount);
        Assert.AreEqual(50000m, line.SpecifiedTradeAllowanceCharges[0].ActualAmount);
        Assert.AreEqual("7702001000017", line.GlobalID.ID);
        Assert.IsTrue(line.AdditionalTaxes.Single().Withheld);
        Assert.AreEqual("ReteIVA", line.AdditionalTaxes.Single().SchemeName);
        Assert.AreEqual("INC", loaded.GetTradeLineItems()[2].AdditionalTaxes.Single().SchemeName);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[3].TaxCategoryCode);
        Assert.AreEqual(1240000m, loaded.LineTotalAmount);
        Assert.AreEqual(224600m, loaded.TaxTotalAmount);
        Assert.AreEqual(1464600m, loaded.DuePayableAmount);
        Assert.AreEqual(new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);

        // written again with the technical key, the invoice has the same CUFE
        loaded.NumberingAuthorization.TechnicalKey = desc.NumberingAuthorization.TechnicalKey;
        loaded.IssuingSoftware.Pin = desc.IssuingSoftware.Pin;
        var rewritten = _Save(loaded);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(_Value(doc, "/*/cbc:UUID"), _Value(rewritten, "/*/cbc:UUID"));
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateColombianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.InvoiceNo = "NC-15";
        desc.AddInvoiceReferencedDocument("SETP990000040", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
        Assert.AreEqual("20", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("91", _Value(doc, "/*/cbc:CreditNoteTypeCode"));
        Assert.AreEqual("CUDE-SHA384", _Value(doc, "/*/cbc:UUID/@schemeName"));
        Assert.AreEqual("SETP990000040", _Value(doc, "/*/cac:DiscrepancyResponse/cbc:ReferenceID"));
        Assert.AreEqual("SETP990000040", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        Assert.IsNull(doc.SelectSingleNode("//sts:InvoiceControl", _Namespaces(doc)), "credit notes have no numbering resolution");
        Assert.IsNull(doc.SelectSingleNode("//cac:WithholdingTaxTotal", _Namespaces(doc)));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("SETP990000040", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(4, loaded.GetTradeLineItems().Count);
    } // !TestCreditNote()


    [TestMethod]
    public void TestExportInForeignCurrency()
    {
        var desc = _CreateColombianInvoice();
        desc.Currency = CurrencyCodes.USD;
        desc.TaxCurrency = CurrencyCodes.COP;
        desc.TaxExchangeRate = 4012.5m;
        desc.Buyer = new Party { Name = "Example Corp", City = "Austin", Postcode = "73301", Street = "1 Main Street", Country = CountryCodes.US };
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("12-3456789", TaxRegistrationSchemeID.VA);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("02", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("50", _Value(doc, "//cac:AccountingCustomerParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID/@schemeName"));
        Assert.AreEqual("123456789", _Value(doc, "//cac:AccountingCustomerParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID"));
        Assert.AreEqual("4012.50", _Value(doc, "/*/cac:PaymentExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("USD", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount/@currencyID"));

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(4012.5m, loaded.TaxExchangeRate);
        Assert.AreEqual(CountryCodes.US, loaded.Buyer.Country);
    } // !TestExportInForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatDianCannotExpress()
    {
        var noResolution = _CreateColombianInvoice();
        noResolution.NumberingAuthorization = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noResolution));

        var outOfRange = _CreateColombianInvoice();
        outOfRange.InvoiceNo = "SETP995000001";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(outOfRange));

        var noSoftware = _CreateColombianInvoice();
        noSoftware.IssuingSoftware = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noSoftware));

        var noCityCode = _CreateColombianInvoice();
        noCityCode.Buyer.CityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCityCode));

        var debitNote = _CreateColombianInvoice();
        debitNote.Type = InvoiceType.DebitNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(debitNote));

        var unknownTax = _CreateColombianInvoice();
        unknownTax.GetTradeLineItems()[0].AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "Sobretasa", Percent = 1m });
        Assert.ThrowsExactly<MissingDataException>(() => _Save(unknownTax));
    } // !TestRejectsWhatDianCannotExpress()


    [TestMethod]
    public void TestNitCheckDigitAndPlainUblIsNotTakenForDian()
    {
        Assert.AreEqual("3", InvoiceDescriptorDianWriter.CheckDigit("900373115"));
        Assert.AreEqual("4", InvoiceDescriptorDianWriter.CheckDigit("800197268"));
        Assert.AreEqual("900373115", InvoiceDescriptorDianWriter.Nit("900.373.115-3"));

        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc + "\"><cbc:CustomizationID>urn:cen.eu:en16931:2017</cbc:CustomizationID><cbc:ID>1</cbc:ID></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorDianReader().IsReadableByThisReaderVersion(ubl));
    } // !TestNitCheckDigitAndPlainUblIsNotTakenForDian()


    private static InvoiceDescriptor _CreateColombianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("SETP990000042", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.COP);
        desc.InvoiceIssueTime = "10:15:00";
        desc.TestEnvironment = true;
        desc.NumberingAuthorization = new NumberingAuthorization
        {
            ID = "18760000001", StartDate = new DateTime(2019, 1, 19, 0, 0, 0, DateTimeKind.Unspecified), EndDate = new DateTime(2030, 1, 19, 0, 0, 0, DateTimeKind.Unspecified),
            Prefix = "SETP", From = 990000000, To = 995000000, TechnicalKey = "fc8eac422eba16e22ffd8c6f94b3f40a6e38162c"
        };
        desc.IssuingSoftware = new IssuingSoftware { ID = "56f2ae4e-9812-4fad-9255-08fcfcd5ccb0", ProviderID = "900373115-3", Pin = "12345" };
        desc.SetSeller("Proveedor de Pruebas SAS", "110111", "Bogotá, D.C.", "Calle 100 # 10-20", CountryCodes.CO);
        desc.Seller.CityCode = "11001";
        desc.Seller.CountrySubdivisionName = "Bogotá";
        desc.AddSellerTaxRegistration("900.373.115-3", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("CO900373115", TaxRegistrationSchemeID.VA);
        desc.SellerTaxRegime = "O-13";
        desc.SetSellerContact(emailAddress: "facturacion@proveedor.example");
        desc.SetBuyer("Cliente Persona Natural", "050021", "Medellín", "Carrera 43A # 1-50", CountryCodes.CO);
        desc.Buyer.CityCode = "05001";
        desc.Buyer.CountrySubdivisionName = "Antioquia";
        desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, "1020304050");
        var laptop = desc.AddTradeLineItem("Portátil", netUnitPrice: 1000000m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m,
            id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "7702001000017"));
        laptop.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, Withheld = true, Percent = 15m });
        desc.AddTradeLineItem("Soporte", netUnitPrice: 200000m, unitCode: QuantityCodes.E48, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        var meal = desc.AddTradeLineItem("Almuerzo", netUnitPrice: 100000m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.O, taxPercent: 0m);
        meal.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "INC", Percent = 8m });
        desc.AddTradeLineItem("Libro", netUnitPrice: 0m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 0m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.COP, 60000m, "Descuento comercial", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.PaymentToBankAccount);
        desc.AddTradePaymentTerms("30 días", new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddApplicableTradeTax(1140000m, 19m, 216600m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetTotals(lineTotalAmount: 1300000m, allowanceTotalAmount: 60000m, taxBasisAmount: 1240000m, taxTotalAmount: 216600m, grandTotalAmount: 1456600m, duePayableAmount: 1456600m);
        return desc;
    } // !_CreateColombianInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Dian);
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


    private static XmlNamespaceManager _Namespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        ns.AddNamespace("ext", _Ext);
        ns.AddNamespace("sts", _Sts);
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var node = doc.SelectSingleNode(xpath, _Namespaces(doc));
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        var file = doc.DocumentElement!.LocalName == "CreditNote" ? "UBL-CreditNote-2.1.xsd" : "UBL-Invoice-2.1.xsd";
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\oioubl\2.1\xsd\maindoc\" + file));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !DianTests
