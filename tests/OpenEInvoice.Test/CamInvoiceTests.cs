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
using System.Xml;
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Cambodian CamInvoice e-invoice (UBL 2.1)
/// </summary>
[TestClass]
public class CamInvoiceTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestTaxInvoiceWithSpecificAndPublicLightingTax()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("2.1", _Value(doc, "/*/cbc:UBLVersionID"));
        Assert.AreEqual("388", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("2024-07-05", _Value(doc, "/*/cbc:DueDate"));
        Assert.AreEqual("KHR", _Value(doc, "/*/cbc:DocumentCurrencyCode"));
        Assert.AreEqual("KHUID00001234", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID"));
        Assert.AreEqual("អង្ករបាត់ដំបង", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyName/cbc:Name"));
        Assert.AreEqual("K008-0000002", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID"));
        Assert.AreEqual("Angkar Battambong", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyLegalEntity/cbc:RegistrationName"));
        Assert.AreEqual("0005000002", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyLegalEntity/cbc:CompanyID"));
        Assert.AreEqual("+8550934534433", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:Telephone"));
        Assert.AreEqual("0000", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyLegalEntity/cbc:CompanyID"), "a buyer without registration");
        Assert.AreEqual("Payment due within 30 days.", _Value(doc, "/*/cac:PaymentTerms/cbc:Note"));
        Assert.IsNull(doc.SelectSingleNode("/*/cac:TaxExchangeRate", _Namespaces(doc)), "riel needs no exchange rate");

        // the amounts of the CamInvoice sample: VAT on the line amount plus specific and public lighting tax
        Assert.AreEqual("195700.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("1207000.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxableAmount"));
        Assert.AreEqual("120700.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxAmount"));
        Assert.AreEqual("50000.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='SP']/cbc:TaxAmount"));
        Assert.AreEqual("25000.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='PLT']/cbc:TaxAmount"));
        Assert.AreEqual("5", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='PLT']/cac:TaxCategory/cbc:Percent"));
        Assert.AreEqual("1132000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("1132000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("1327700.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("1327700.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual("132500.00", _Value(doc, "/*/cac:InvoiceLine[2]/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("575000.00", _Value(doc, "/*/cac:InvoiceLine[2]/cac:TaxTotal/cac:TaxSubtotal[3]/cbc:TaxableAmount"));
        Assert.AreEqual("VAT", _Value(doc, "/*/cac:InvoiceLine[2]/cac:TaxTotal/cac:TaxSubtotal[3]/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("6320.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:Price/cbc:PriceAmount"));
        Assert.AreEqual("H87", _Value(doc, "/*/cac:InvoiceLine[1]/cbc:InvoicedQuantity/@unitCode"));
    } // !TestTaxInvoiceWithSpecificAndPublicLightingTax()


    [TestMethod]
    public void TestReadAndWriteAgain()
    {
        var first = _Text(_CreateInvoice());
        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(first)));

        Assert.AreEqual(InvoiceType.TaxInvoice, read.Type);
        Assert.AreEqual(CurrencyCodes.KHR, read.Currency);
        Assert.AreEqual("KHUID00001234", read.Seller.ID.ID);
        Assert.AreEqual("អង្ករបាត់ដំបង", read.Seller.SpecifiedLegalOrganization.TradingBusinessName);
        Assert.AreEqual("K008-0000002", read.SellerTaxRegistration[0].No);
        Assert.IsNull(read.Buyer.SpecifiedLegalOrganization?.ID);
        Assert.AreEqual(1327700m, read.DuePayableAmount);
        Assert.AreEqual(195700m, read.TaxTotalAmount);
        var lines = read.GetTradeLineItems();
        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(2, lines[1].AdditionalTaxes.Count);
        Assert.AreEqual("SP", lines[1].AdditionalTaxes[0].SchemeName);
        Assert.AreEqual(50000m, lines[1].AdditionalTaxes[0].TaxAmount);
        Assert.AreEqual(10m, lines[1].TaxPercent);
        Assert.AreEqual(1, read.Taxes.Count);
        Assert.AreEqual(1207000m, read.Taxes[0].BasisAmount);

        Assert.AreEqual(first, _Text(read), "reading and writing again gives the same document");
    } // !TestReadAndWriteAgain()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddNote("Wrong number of items");
        desc.AddInvoiceReferencedDocument("INV-0000002");
        desc.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = "b29bf297-96bc-4268-9ff2-fb6e283e4eef";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
        Assert.AreEqual("Wrong number of items", _Value(doc, "/*/cbc:Note"));
        Assert.AreEqual("INV-0000002", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        Assert.AreEqual("b29bf297-96bc-4268-9ff2-fb6e283e4eef", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:UUID"));
        Assert.AreEqual("100", _Value(doc, "/*/cac:CreditNoteLine[1]/cbc:CreditedQuantity"));
        Assert.IsNull(doc.SelectSingleNode("/*/cbc:DueDate", _Namespaces(doc)));

        var read = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual("Wrong number of items", read.Notes[0].Content);
        Assert.AreEqual("b29bf297-96bc-4268-9ff2-fb6e283e4eef", read.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier);
        Assert.AreEqual(1327700m, read.DuePayableAmount);
    } // !TestCreditNote()


    [TestMethod]
    public void TestDebitNote()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.DebitNote;
        desc.AddNote("Additional delivery");
        desc.AddInvoiceReferencedDocument("INV-0000002");
        desc.AddTradeCharge(null, CurrencyCodes.KHR, 10000m, "Transport", TaxTypes.VAT, TaxCategoryCodes.S, 10m);

        var doc = _Save(desc);

        Assert.AreEqual("DebitNote", doc.DocumentElement!.LocalName);
        var ns = _Namespaces(doc);
        var names = doc.DocumentElement.ChildNodes.Cast<XmlNode>().Select(n => n.LocalName).Distinct().ToList();
        Assert.IsTrue(names.IndexOf("AllowanceCharge") < names.IndexOf("PaymentTerms"), "a debit note has the allowances and charges before the payment terms");
        Assert.AreEqual("50", _Value(doc, "/*/cac:DebitNoteLine[2]/cbc:DebitedQuantity"));
        Assert.AreEqual("10000.00", _Value(doc, "/*/cac:RequestedMonetaryTotal/cbc:ChargeTotalAmount"));
        Assert.AreEqual("1142000.00", _Value(doc, "/*/cac:RequestedMonetaryTotal/cbc:TaxExclusiveAmount"));
        // the charge raises the VAT basis
        Assert.AreEqual("1217000.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxableAmount"));
        Assert.AreEqual("196700.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("1338700.00", _Value(doc, "/*/cac:RequestedMonetaryTotal/cbc:PayableAmount"));
        Assert.IsNotNull(doc.SelectSingleNode("/*/cac:BillingReference", ns));

        var read = _Load(doc);
        Assert.AreEqual(InvoiceType.DebitNote, read.Type);
        Assert.AreEqual(10000m, read.GetTradeCharges()[0].ActualAmount);
        Assert.AreEqual(1338700m, read.DuePayableAmount);
    } // !TestDebitNote()


    [TestMethod]
    public void TestDollarInvoiceWithExchangeRateDiscountAndPrepayment()
    {
        var desc = _CreateInvoice();
        desc.Currency = CurrencyCodes.USD;
        desc.TaxExchangeRate = 4100m;
        desc.Type = InvoiceType.Invoice;
        desc.AddTradeAllowance(null, CurrencyCodes.USD, 32000m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 10m);
        desc.TotalPrepaidAmount = 100000m;
        desc.GetTradeLineItems()[0].AddSpecifiedTradeAllowance(CurrencyCodes.USD, null, 2000m, null, "Loyalty");

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("380", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("USD", _Value(doc, "/*/cac:TaxExchangeRate/cbc:SourceCurrencyCode"));
        Assert.AreEqual("KHR", _Value(doc, "/*/cac:TaxExchangeRate/cbc:TargetCurrencyCode"));
        Assert.AreEqual("4100", _Value(doc, "/*/cac:TaxExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("USD", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount/@currencyID"));
        Assert.AreEqual("630000.00", _Value(doc, "/*/cac:InvoiceLine[1]/cbc:LineExtensionAmount"));
        Assert.AreEqual("Loyalty", _Value(doc, "/*/cac:InvoiceLine[1]/cac:AllowanceCharge/cbc:AllowanceChargeReason"));
        // lines 1130000, discount 32000: VAT on 1173000 (1098000 + 75000 other taxes)
        Assert.AreEqual("1173000.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxableAmount"));
        Assert.AreEqual("117300.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxAmount"));
        Assert.AreEqual("32000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount"));
        Assert.AreEqual("1098000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("1290300.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("100000.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PrepaidAmount"));
        Assert.AreEqual("1190300.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        var read = _Load(doc);
        Assert.AreEqual(4100m, read.TaxExchangeRate);
        Assert.AreEqual(32000m, read.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(100000m, read.TotalPrepaidAmount);
        Assert.AreEqual(1190300m, read.DuePayableAmount);
        Assert.AreEqual(2000m, read.GetTradeLineItems()[0].GetSpecifiedTradeAllowances()[0].ActualAmount);
    } // !TestDollarInvoiceWithExchangeRateDiscountAndPrepayment()


    [TestMethod]
    public void TestRejects()
    {
        var noEndpoint = _CreateInvoice();
        noEndpoint.Seller.ID = null;
        _AssertRejected(noEndpoint, "CamInvoice ID");

        var noVatNumber = _CreateInvoice();
        noVatNumber.SellerTaxRegistration.Clear();
        _AssertRejected(noVatNumber, "VAT number");

        var noRate = _CreateInvoice();
        noRate.Currency = CurrencyCodes.USD;
        _AssertRejected(noRate, "National Bank of Cambodia");

        var exempt = _CreateInvoice();
        exempt.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.E;
        _AssertRejected(exempt, "zero rated");

        var unknownTax = _CreateInvoice();
        unknownTax.GetTradeLineItems()[1].AdditionalTaxes[0].SchemeName = "XYZ";
        _AssertRejected(unknownTax, "SchemeName");

        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        credit.AddNote("Return");
        _AssertRejected(credit, "original invoice");

        var partial = _CreateInvoice();
        partial.Type = InvoiceType.PartialInvoice;
        _AssertRejected(partial, "not PartialInvoice");
    } // !TestRejects()


    private static void _AssertRejected(InvoiceDescriptor desc, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CamInvoice));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    /// <summary>
    /// The invoice of the CamInvoice sample: rice with VAT, cigarettes with specific tax, public lighting tax and VAT
    /// </summary>
    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-0000002", new DateTime(2024, 6, 8, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.KHR);
        desc.Type = InvoiceType.TaxInvoice;
        desc.Seller = new Party
        {
            ID = new GlobalID(null, "KHUID00001234"),
            Name = "Angkar Battambong",
            Street = "Battambong",
            City = "Battambang",
            Country = CountryCodes.KH,
            SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "0005000002"), TradingBusinessName = "អង្ករបាត់ដំបង" }
        };
        desc.SellerContact = new Contact { PhoneNo = "+8550934534433", EmailAddress = "sales@example.com" };
        desc.AddSellerTaxRegistration("K008-0000002", TaxRegistrationSchemeID.VA);
        desc.Buyer = new Party
        {
            ID = new GlobalID(null, "KHUID00004321"),
            Name = "Nom Pang Siem Ream",
            Street = "Siem Reap",
            City = "Siem Reap",
            Country = CountryCodes.KH
        };
        desc.AddBuyerTaxRegistration("K008-0000001", TaxRegistrationSchemeID.VA);
        desc.AddTradePaymentTerms("Payment due within 30 days.", new DateTime(2024, 7, 5, 0, 0, 0, DateTimeKind.Unspecified));

        desc.AddTradeLineItem("Rice", 6320m, QuantityCodes.H87, billedQuantity: 100m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        var cigarettes = desc.AddTradeLineItem("Cigarettes", 10000m, QuantityCodes.H87, billedQuantity: 50m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        cigarettes.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "SP", Percent = 10m });
        cigarettes.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "PLT", Percent = 5m });
        return desc;
    } // !_CreateInvoice()


    private static string _Text(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CamInvoice);
        return Encoding.UTF8.GetString(stream.ToArray());
    } // !_Text()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        var doc = new XmlDocument();
        doc.LoadXml(_Text(desc));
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
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath, _Namespaces(doc))?.InnerText;


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        var folder = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\oioubl\2.1\xsd\maindoc\");
        schemas.Add(null, Path.Combine(folder, doc.DocumentElement!.LocalName == "CreditNote" ? "UBL-CreditNote-2.1.xsd" : "UBL-Invoice-2.1.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !CamInvoiceTests
