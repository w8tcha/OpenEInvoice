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

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Core Invoice and the Credit Note of the DBNAlliance (United States, UBL 2.3)
/// </summary>
[TestClass]
public class DbnaTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestCoreInvoice()
    {
        var (root, ns) = _Parse(_Text(_CreateInvoice()));

        Assert.AreEqual("Invoice", root.LocalName);
        Assert.AreEqual("2.3", _Value(root, ns, "cbc:UBLVersionID"));
        Assert.AreEqual("urn:oasis:names:specification:ubl:schema:xsd:Invoice-2::Invoice##DBNAlliance-1.0-data-Core", _Value(root, ns, "cbc:CustomizationID"));
        Assert.AreEqual("bdx:noprocess", _Value(root, ns, "cbc:ProfileID"));
        Assert.AreEqual("2027-01-09", _Value(root, ns, "cbc:DueDate"));
        Assert.AreEqual("224466889", _Value(root, ns, "cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='US:EIN']"));
        Assert.AreEqual("9977554433221", _Value(root, ns, "cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='GLN']"));
        Assert.AreEqual("CA", _Value(root, ns, "cac:AccountingSupplierParty/cac:Party/cac:PostalAddress/cbc:CountrySubentityCode"));
        Assert.AreEqual("30", _Value(root, ns, "cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("054001725", _Value(root, ns, "cac:PaymentMeans/cac:PayeeFinancialAccount/cac:FinancialInstitutionBranch/cbc:ID"));
        Assert.AreEqual("Net 30", _Value(root, ns, "cac:PaymentTerms/cbc:Note"));

        Assert.AreEqual("18.60", _Value(root, ns, "cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("15.00", _Value(root, ns, "cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='ST']/cbc:TaxAmount"));
        Assert.AreEqual("3.60", _Value(root, ns, "cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='LT']/cbc:TaxAmount"));
        Assert.AreEqual("TAX", _Value(root, ns, "cac:TaxTotal/cac:TaxSubtotal[1]/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("615.00", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("516.00", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("534.60", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("100.00", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount"));
        Assert.AreEqual("1.00", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:ChargeTotalAmount"));
        Assert.AreEqual("534.60", _Value(root, ns, "cac:LegalMonetaryTotal/cbc:PayableAmount"));

        Assert.AreEqual("EA", root.SelectSingleNode("cac:InvoiceLine[1]/cbc:InvoicedQuantity/@unitCode", ns)!.Value);
        Assert.AreEqual("HR", root.SelectSingleNode("cac:InvoiceLine[2]/cbc:InvoicedQuantity/@unitCode", ns)!.Value);
        Assert.AreEqual("240.00", _Value(root, ns, "cac:InvoiceLine[1]/cbc:LineExtensionAmount"));
        Assert.AreEqual("00012345600012", _Value(root, ns, "cac:InvoiceLine[1]/cac:Item/cac:StandardItemIdentification/cbc:ID[@schemeID='GTIN']"));
        Assert.IsNull(root.SelectSingleNode("cac:InvoiceLine[2]/cac:TaxTotal", ns), "an exempt line has no tax");
    } // !TestCoreInvoice()


    [TestMethod]
    public void TestReadAndWriteAgain()
    {
        var first = _Text(_CreateInvoice());
        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(first)));

        Assert.AreEqual(InvoiceType.Invoice, read.Type);
        Assert.AreEqual("INV-10004", read.InvoiceNo);
        Assert.AreEqual("224466889", read.SellerTaxRegistration[0].No);
        Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, read.Buyer.GlobalID.SchemeID);
        Assert.AreEqual(TaxTypes.SIT, read.GetTradeLineItems()[0].TaxType);
        Assert.AreEqual(6.25m, read.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual("LT", read.GetTradeLineItems()[0].AdditionalTaxes[0].SchemeName);
        Assert.AreEqual(615m, read.LineTotalAmount);
        Assert.AreEqual(18.6m, read.TaxTotalAmount);
        Assert.AreEqual(534.6m, read.DuePayableAmount);

        Assert.AreEqual(first, _Text(read), "reading and writing again gives the same document");
    } // !TestReadAndWriteAgain()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("INV-10003");
        var options = InvoiceOptionsBuilder.Create().UseDbna(new DbnaSettings { ProfileID = "urn:dbnalliance:process:invoice" }).Build();
        var text = _Text(desc, options);
        var (root, ns) = _Parse(text);

        Assert.AreEqual("CreditNote", root.LocalName);
        Assert.AreEqual("urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2::CreditNote##DBNAlliance-1.0-data-Core", _Value(root, ns, "cbc:CustomizationID"));
        Assert.AreEqual("urn:dbnalliance:process:invoice", _Value(root, ns, "cbc:ProfileID"));
        Assert.AreEqual("INV-10003", _Value(root, ns, "cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        Assert.IsNull(root.SelectSingleNode("cbc:DueDate", ns));
        Assert.AreEqual("10", _Value(root, ns, "cac:CreditNoteLine[1]/cbc:CreditedQuantity"));

        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual(text, _Text(read, options));
    } // !TestCreditNote()


    [TestMethod]
    public void TestRejects()
    {
        var noId = _CreateInvoice();
        noId.SellerTaxRegistration.Clear();
        _AssertRejected(noId, "DUNS");

        var noCountry = _CreateInvoice();
        noCountry.Buyer.Country = null;
        _AssertRejected(noCountry, "country");

        var debit = _CreateInvoice();
        debit.Type = InvoiceType.DebitNote;
        _AssertRejected(debit, "credit note");

        var tax = _CreateInvoice();
        tax.GetTradeLineItems()[0].AdditionalTaxes[0].Withheld = true;
        _AssertRejected(tax, "withheld");
    } // !TestRejects()


    private static void _AssertRejected(InvoiceDescriptor desc, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Dbna));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    /// <summary>
    /// A line with state and local sales tax, a discount and a GTIN, an exempt service, a document allowance and charge
    /// </summary>
    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("INV-10004", new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.USD);
        desc.AddNote("This is an example");
        desc.OrderNo = "PO-4300022";
        desc.Seller = new Party { Name = "Gadgets R Us, Inc.", Street = "24 Willie Mays Plz", City = "San Francisco", Postcode = "94107", CountrySubdivisionName = "CA", Country = CountryCodes.US };
        desc.AddSellerTaxRegistration("22-4466889", TaxRegistrationSchemeID.FC);
        desc.SellerContact = new Contact { Name = "Joe Supplier", PhoneNo = "+1 713-456-7890" };
        desc.Buyer = new Party
        {
            Name = "ACME Corp.", Street = "1100 E 9th St.", City = "Cleveland", Postcode = "44114", CountrySubdivisionName = "OH", Country = CountryCodes.US,
            GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "9977554433221")
        };
        desc.ShipTo = new Party { Name = "ACME Warehouse", Street = "1 Dock Rd", City = "Cleveland", Postcode = "44114", CountrySubdivisionName = "OH", Country = CountryCodes.US };
        desc.ActualDeliveryDate = new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Unspecified);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddCreditorFinancialAccount(null, null, "1234567890123", "054001725");
        desc.AddTradePaymentTerms("Net 30", new DateTime(2027, 1, 9, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddTradeAllowance(null, CurrencyCodes.USD, 100m, "Returning customer's discount", TaxTypes.SIT, TaxCategoryCodes.O, 0m);
        desc.AddTradeCharge(null, CurrencyCodes.USD, 1m, "Plastic bag", TaxTypes.SIT, TaxCategoryCodes.O, 0m);
        var widget = desc.AddTradeLineItem("Widget", 25m, QuantityCodes.H87, billedQuantity: 10m, taxType: TaxTypes.SIT, categoryCode: TaxCategoryCodes.S, taxPercent: 6.25m, sellerAssignedID: "W-1");
        widget.AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "LT", Percent = 1.5m });
        widget.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.EAN, "00012345600012");
        widget.AddSpecifiedTradeAllowance(CurrencyCodes.USD, null, 10m, "Promo");
        desc.AddTradeLineItem("Consulting", 150m, QuantityCodes.HUR, billedQuantity: 2.5m, taxType: TaxTypes.SIT, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        return desc;
    } // !_CreateInvoice()


    private static string _Text(InvoiceDescriptor desc, InvoiceFormatOptions? options = null)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Dbna, options);
        return Encoding.UTF8.GetString(stream.ToArray());
    } // !_Text()


    private static (XmlElement Root, XmlNamespaceManager Ns) _Parse(string text)
    {
        var doc = new XmlDocument();
        doc.LoadXml(text);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        return (doc.DocumentElement!, ns);
    } // !_Parse()


    private static string? _Value(XmlNode root, XmlNamespaceManager ns, string xpath) => root.SelectSingleNode(xpath, ns)?.InnerText;
} // !DbnaTests
