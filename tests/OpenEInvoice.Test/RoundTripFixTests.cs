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
/// Regression tests for data lost or made invalid when the official samples are read, saved (as XML or PDF)
/// and validated again
/// </summary>
[TestClass]
public class RoundTripFixTests : TestBase
{
    private const string Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";


    private static XmlDocument _SaveXml(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, out XmlNamespaceManager nsmgr)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, version, profile, format);
        ms.Seek(0, SeekOrigin.Begin);
        var doc = new XmlDocument();
        doc.Load(ms);
        nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("rsm", Rsm);
        nsmgr.AddNamespace("ram", Ram);
        nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
        nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
        return doc;
    } // !_SaveXml()


    private static InvoiceDescriptor _Load(XmlDocument doc)
    {
        using var ms = new MemoryStream();
        doc.Save(ms);
        ms.Seek(0, SeekOrigin.Begin);
        return InvoiceDescriptor.Load(ms);
    } // !_Load()


    [TestMethod]
    public void TestPriceAllowanceWithoutChargeIndicatorIsReadAsAllowance()
    {
        // zugferd_2p0_EN16931_Rabatte: the price discount (BT-147) comes without ChargeIndicator. It was read as a
        // charge, which Comfort cannot write on price level, so it was lost on saving.
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.TradeLineItems[0];
        item.GrossUnitPrice = item.NetUnitPrice + 1m;
        item.AddTradeAllowance(CurrencyCodes.EUR, item.GrossUnitPrice, 1m, "Rabatt");

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, out var nsmgr);
        var indicators = doc.SelectNodes("//ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge/ram:ChargeIndicator", nsmgr)!;
        Assert.AreEqual(1, indicators.Count);
        indicators[0]!.ParentNode!.RemoveChild(indicators[0]!);

        var loaded = _Load(doc);
        var allowance = loaded.TradeLineItems[0].TradeAllowanceCharges.Single();
        Assert.IsInstanceOfType<TradeAllowance>(allowance);
        Assert.AreEqual(1m, allowance.ActualAmount);

        var resaved = _SaveXml(loaded, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, out nsmgr);
        Assert.AreEqual("false", resaved.SelectSingleNode("//ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge/ram:ChargeIndicator/*", nsmgr)?.InnerText);
    } // !TestPriceAllowanceWithoutChargeIndicatorIsReadAsAllowance()


    [TestMethod]
    public void TestHeaderBillingPeriodIsWrittenInZUGFeRD1()
    {
        // ZUGFeRD_1p0_COMFORT_Kraftfahrversicherung_Bruttopreise: the 1.0 reader read the header billing period,
        // the 1.0 writer never wrote it
        var desc = InvoiceProvider.CreateInvoice();
        desc.BillingPeriodStart = new DateTime(2014, 4, 1, 0, 0, 0, DateTimeKind.Unspecified);
        desc.BillingPeriodEnd = new DateTime(2014, 6, 30, 0, 0, 0, DateTimeKind.Unspecified);

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII, out _);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12");
        ns.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:15");
        Assert.AreEqual("20140401", doc.SelectSingleNode("//ram:ApplicableSupplyChainTradeSettlement/ram:BillingSpecifiedPeriod/ram:StartDateTime/udt:DateTimeString", ns)?.InnerText);
        // schema order: BillingSpecifiedPeriod follows ApplicableTradeTax
        Assert.AreEqual("ApplicableTradeTax", doc.SelectSingleNode("//ram:ApplicableSupplyChainTradeSettlement/ram:BillingSpecifiedPeriod", ns)?.PreviousSibling?.LocalName);

        var loaded = _Load(doc);
        Assert.AreEqual(desc.BillingPeriodStart, loaded.BillingPeriodStart);
        Assert.AreEqual(desc.BillingPeriodEnd, loaded.BillingPeriodEnd);
    } // !TestHeaderBillingPeriodIsWrittenInZUGFeRD1()


    [TestMethod]
    public void TestSupportingDocumentWithReferenceTypeCodeKeepsItsName()
    {
        // zugferd_2p0_EN16931_Betriebskostenabrechnung: a supporting document (916) with a reference type code was
        // written as invoiced object (BT-18), which has no name, so BT-123 was lost
        var desc = InvoiceProvider.CreateInvoice();
        desc.AdditionalReferencedDocuments.Clear();
        desc.AddAdditionalReferencedDocument("Abrechnung 2010", AdditionalReferencedDocumentTypeCode.ReferenceDocument,
            name: "Betriebskostenabrechnung", referenceTypeCode: ReferenceTypeCodes.AAA);

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, out var nsmgr);
        var node = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        Assert.AreEqual("Betriebskostenabrechnung", node?.SelectSingleNode("ram:Name", nsmgr)?.InnerText);
        Assert.IsNull(node?.SelectSingleNode("ram:ReferenceTypeCode", nsmgr)); // CII-DT-024: only for the invoiced object
        Assert.AreEqual("Betriebskostenabrechnung", _Load(doc).AdditionalReferencedDocuments.Single().Name);
    } // !TestSupportingDocumentWithReferenceTypeCodeKeepsItsName()


    [TestMethod]
    public void TestInvoicedObjectKeepsItsReferenceTypeCode()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AdditionalReferencedDocuments.Clear();
        desc.AddAdditionalReferencedDocument("Objekt-4711", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, referenceTypeCode: ReferenceTypeCodes.AAA);

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, out var nsmgr);
        Assert.AreEqual("AAA", doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument/ram:ReferenceTypeCode", nsmgr)?.InnerText);
    } // !TestInvoicedObjectKeepsItsReferenceTypeCode()


    [TestMethod]
    public void TestSellerGlobalIDWithoutSchemeIsKeptAsSellerIdentifier()
    {
        // xRechnung CII.xml: the only seller identifier is a GlobalID without scheme. It was dropped, so the
        // saved invoice failed BR-CO-26.
        var desc = InvoiceProvider.CreateInvoice();
        desc.Seller.ID = null;
        desc.Seller.GlobalID = new GlobalID(null, "Lieferant-42");
        desc.Seller.SpecifiedLegalOrganization = null;
        desc.SellerTaxRegistration.Clear();

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, out var nsmgr);
        Assert.AreEqual("Lieferant-42", doc.SelectSingleNode("//ram:SellerTradeParty/ram:ID", nsmgr)?.InnerText);
        Assert.IsNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:GlobalID", nsmgr));
        Assert.AreEqual("Lieferant-42", _Load(doc).Seller.ID?.ID);
    } // !TestSellerGlobalIDWithoutSchemeIsKeptAsSellerIdentifier()


    [TestMethod]
    public void TestDebitedAccountIsOnlyWrittenWithDirectDebitInXRechnung()
    {
        // zugferd_23_namespace: with payment means ZZZ the creditor ID (BT-90) and the mandate (BT-89) were left
        // out but the debited account (BT-91) was written, an incomplete BG-19 (BR-DE-30, BR-DE-31)
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetPaymentMeans(PaymentMeansTypeCodes.MutuallyDefined, "Nach Vereinbarung", "DE98ZZZ09999999999", "REF A-123");
        desc.AddDebitorFinancialAccount("DE21860000000086001055", null);

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, out var nsmgr);
        Assert.IsNull(doc.SelectSingleNode("//ram:CreditorReferenceID", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:DirectDebitMandateID", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:PayerPartyDebtorFinancialAccount", nsmgr));

        // with a direct debit all three are written
        desc.PaymentMeans.TypeCode = PaymentMeansTypeCodes.SEPADirectDebit;
        doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, out nsmgr);
        Assert.AreEqual("DE98ZZZ09999999999", doc.SelectSingleNode("//ram:CreditorReferenceID", nsmgr)?.InnerText);
        Assert.AreEqual("REF A-123", doc.SelectSingleNode("//ram:DirectDebitMandateID", nsmgr)?.InnerText);
        Assert.AreEqual("DE21860000000086001055", doc.SelectSingleNode("//ram:PayerPartyDebtorFinancialAccount/ram:IBANID", nsmgr)?.InnerText);

        // outside XRechnung the debited account is kept
        desc.PaymentMeans.TypeCode = PaymentMeansTypeCodes.MutuallyDefined;
        doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, out nsmgr);
        Assert.IsNotNull(doc.SelectSingleNode("//ram:PayerPartyDebtorFinancialAccount", nsmgr));
    } // !TestDebitedAccountIsOnlyWrittenWithDirectDebitInXRechnung()


    [TestMethod]
    public void TestUblWriterSkipsTaxRegistrationWithoutNumber()
    {
        // ubl-cn-br-de-17-test-557: PartyTaxScheme without CompanyID was written back as an empty CompanyID
        // (PEPPOL-EN16931-R008)
        var desc = InvoiceProvider.CreateInvoice();
        desc.SellerTaxRegistration.Add(new TaxRegistration { No = "", SchemeID = TaxRegistrationSchemeID.FC });

        var doc = _SaveXml(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL, out var nsmgr);
        var companyIDs = doc.SelectNodes("//cac:AccountingSupplierParty//cac:PartyTaxScheme/cbc:CompanyID", nsmgr)!;
        Assert.IsTrue(companyIDs.Count > 0);
        foreach (XmlNode companyID in companyIDs)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(companyID.InnerText));
        }
    } // !TestUblWriterSkipsTaxRegistrationWithoutNumber()
}
