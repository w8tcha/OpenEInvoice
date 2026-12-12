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
/// Tests for the Thai e-Tax Invoice of ETDA (version 2.0)
/// </summary>
[TestClass]
public class ThaiETaxTests : TestBase
{
    private const string _Prefix = "urn:etda:uncefact:data:standard:";


    [TestMethod]
    public void TestTaxInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_Create("IV2026-1", InvoiceType.Invoice));

        Assert.AreEqual("TaxInvoice_CrossIndustryInvoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual(_Prefix + "TaxInvoice_CrossIndustryInvoice:2", doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("ER3-2560", _Value(doc, "//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID"));
        Assert.AreEqual("388", _Value(doc, "//rsm:ExchangedDocument/ram:TypeCode"));
        Assert.AreEqual("ใบกำกับภาษี", _Value(doc, "//rsm:ExchangedDocument/ram:Name"));
        Assert.AreEqual("2026-12-01T00:00:00", _Value(doc, "//rsm:ExchangedDocument/ram:IssueDateTime"));
        Assert.AreEqual("010554106923700000", _Value(doc, "//ram:SellerTradeParty/ram:SpecifiedTaxRegistration/ram:ID"), "tax ID and head office");
        Assert.AreEqual("TXID", _Value(doc, "//ram:SellerTradeParty/ram:SpecifiedTaxRegistration/ram:ID/@schemeID"));
        Assert.AreEqual("010555105690100003", _Value(doc, "//ram:BuyerTradeParty/ram:SpecifiedTaxRegistration/ram:ID"), "tax ID and branch 3");
        Assert.AreEqual("+66-21234567", _Value(doc, "//ram:SellerTradeParty/ram:DefinedTradeContact/ram:TelephoneUniversalCommunication/ram:CompleteNumber"));
        Assert.AreEqual("1028", _Value(doc, "//ram:SellerTradeParty/ram:PostalTradeAddress/ram:CityName"), "the district of the subdistrict 102803");
        Assert.AreEqual("102803", _Value(doc, "//ram:SellerTradeParty/ram:PostalTradeAddress/ram:CitySubDivisionName"));
        Assert.AreEqual("10", _Value(doc, "//ram:SellerTradeParty/ram:PostalTradeAddress/ram:CountrySubDivisionID"));
        Assert.AreEqual("11", _Value(doc, "//ram:SellerTradeParty/ram:PostalTradeAddress/ram:BuildingNumber"));
        Assert.AreEqual("THB", _Value(doc, "//ram:InvoiceCurrencyCode"));

        // 2 x 2000 at 7 %, 500 at 0 %, a discount of 100 on the taxable amount
        Assert.AreEqual("3900.00", _Value(doc, "//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax[ram:CalculatedRate='7']/ram:BasisAmount"));
        Assert.AreEqual("273.00", _Value(doc, "//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax[ram:CalculatedRate='7']/ram:CalculatedAmount"));
        Assert.AreEqual("4500.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:LineTotalAmount"));
        Assert.AreEqual("100.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:AllowanceTotalAmount"));
        Assert.AreEqual("4400.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TaxBasisTotalAmount"));
        Assert.AreEqual("4673.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:GrandTotalAmount"));
        Assert.AreEqual("2000.00", _Value(doc, "//ram:IncludedSupplyChainTradeLineItem[1]//ram:GrossPriceProductTradePrice/ram:ChargeAmount"));
        Assert.AreEqual("4280.00", _Value(doc, "//ram:IncludedSupplyChainTradeLineItem[1]//ram:NetIncludingTaxesLineTotalAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual("0105541069237", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("00003", loaded.Buyer.BranchID);
        Assert.AreEqual("102803", loaded.Seller.AddressLine3);
        Assert.AreEqual(7m, loaded.GetTradeAllowances()[0].Tax.Percent, "the discount is on the taxable amount");
        Assert.AreEqual(4673m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the tax invoice is written again unchanged");
    } // !TestTaxInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestCreditAndDebitNotes()
    {
        var credit = _Create("CN2026-1", InvoiceType.CreditNote);
        credit.CreditNoteReasonCode = "CDNG01";
        credit.AddInvoiceReferencedDocument("IV2026-1", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        credit.GetInvoiceReferencedDocuments()[0].TotalAmount = 10000m;
        var doc = _Save(credit);
        Assert.AreEqual("DebitCreditNote_CrossIndustryInvoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("81", _Value(doc, "//rsm:ExchangedDocument/ram:TypeCode"));
        Assert.AreEqual("CDNG01", _Value(doc, "//rsm:ExchangedDocument/ram:PurposeCode"));
        Assert.AreEqual("IV2026-1", _Value(doc, "//ram:AdditionalReferencedDocument/ram:IssuerAssignedID"));
        Assert.AreEqual("388", _Value(doc, "//ram:AdditionalReferencedDocument/ram:ReferenceTypeCode"));
        Assert.AreEqual("10000.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:OriginalInformationAmount"));
        Assert.AreEqual("5600.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:LineTotalAmount"), "the corrected amount");
        Assert.AreEqual("4400.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:DifferenceInformationAmount"));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(10000m, loaded.GetInvoiceReferencedDocuments()[0].TotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the credit note is written again unchanged");

        var debit = _Create("DN2026-1", InvoiceType.DebitNote);
        debit.AddNote("Price increase");
        debit.AddInvoiceReferencedDocument("IV2026-1", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        debit.GetInvoiceReferencedDocuments()[0].TotalAmount = 10000m;
        doc = _Save(debit);
        Assert.AreEqual("80", _Value(doc, "//rsm:ExchangedDocument/ram:TypeCode"));
        Assert.AreEqual("DBNG99", _Value(doc, "//rsm:ExchangedDocument/ram:PurposeCode"));
        Assert.AreEqual("Price increase", _Value(doc, "//rsm:ExchangedDocument/ram:Purpose"));
        Assert.AreEqual("14400.00", _Value(doc, "//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:LineTotalAmount"));
    } // !TestCreditAndDebitNotes()


    [TestMethod]
    public void TestRejectsWhatEtdaDoesNotAccept()
    {
        var noCode = _Create("IV2026-2", InvoiceType.Invoice);
        noCode.Seller.AddressLine3 = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCode), "the seller needs the TISI code of its subdistrict");

        var note = _Create("CN2026-2", InvoiceType.CreditNote);
        note.AddInvoiceReferencedDocument("IV2026-1");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(note), "a credit note needs the original amount");

        var reason = _Create("CN2026-3", InvoiceType.CreditNote);
        reason.AddInvoiceReferencedDocument("IV2026-1");
        reason.GetInvoiceReferencedDocuments()[0].TotalAmount = 1000m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(reason), "without purpose code the reason is needed");

        var noTaxId = _Create("IV2026-3", InvoiceType.Invoice);
        noTaxId.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noTaxId));
    } // !TestRejectsWhatEtdaDoesNotAccept()


    private static InvoiceDescriptor _Create(string no, InvoiceType type)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.THB);
        desc.Type = type;
        desc.SetSeller("Stream I.T. Consulting Ltd.", "10120", "Bangkok", "11 South Sathorn Rd.", CountryCodes.TH);
        desc.Seller.AddressLine3 = "102803";
        desc.AddSellerTaxRegistration("0105541069237", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Somchai", emailAddress: "billing@example.co.th", phoneno: "02 123 4567");
        desc.SetBuyer("Thai Company Ltd.", "10120", "Bangkok", "15 Nonsi Rd.", CountryCodes.TH);
        desc.AddBuyerTaxRegistration("0105551056901", TaxRegistrationSchemeID.VA);
        desc.Buyer.BranchID = "3";
        desc.AddTradeLineItem("1", "Inkjet Printer", netUnitPrice: 2000m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m, sellerAssignedID: "HW-04");
        desc.AddTradeLineItem("2", "Export service", netUnitPrice: 500m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddTradeAllowance(4000m, CurrencyCodes.THB, 100m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 7m);
        desc.AddTradePaymentTerms("30 days", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        return desc;
    } // !_Create()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.ThaiETax);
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
        var root = doc.DocumentElement!.LocalName.Replace("_CrossIndustryInvoice", string.Empty);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("rsm", doc.DocumentElement.NamespaceURI);
        ns.AddNamespace("ram", _Prefix + root + "_ReusableAggregateBusinessInformationEntity:2");
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !ThaiETaxTests
