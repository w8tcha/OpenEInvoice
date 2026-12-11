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
using static OpenEInvoice.Test.PeppolTests;

namespace OpenEInvoice.Test;

/// <summary>
/// UBL details found by validating round-tripped Peppol PINT examples, they apply to every UBL profile
/// </summary>
[TestClass]
public class UblRoundTripTests : TestBase
{
    [TestMethod]
    [DataRow(Profile.XRechnung)]
    [DataRow(Profile.Peppol)]
    public void TestUnitCodesOfRecommendation20AreKept(Profile profile)
    {
        var desc = _CreateInvoice(profile);
        desc.GetTradeLineItems()[0].UnitCode = QuantityCodes._1I; // fixed rate
        desc.GetTradeLineItems()[1].UnitCode = QuantityCodes.E99; // hundred page

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual("1I", _Value(doc, "(//cac:InvoiceLine)[1]/cbc:InvoicedQuantity/@unitCode"));
        Assert.AreEqual("E99", _Value(doc, "(//cac:InvoiceLine)[2]/cbc:InvoicedQuantity/@unitCode"));
        Assert.AreEqual(QuantityCodes._1I, loaded.GetTradeLineItems()[0].UnitCode);
        Assert.AreEqual(QuantityCodes.E99, loaded.GetTradeLineItems()[1].UnitCode);
    } // !TestUnitCodesOfRecommendation20AreKept()


    [TestMethod]
    public void TestEmptyCityAndPostcodeAreNotWritten()
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.Buyer.City = null;
        desc.Buyer.Postcode = "";

        var doc = _SaveAsUbl(desc);

        Assert.IsNull(_Value(doc, "//cac:AccountingCustomerParty//cac:PostalAddress/cbc:CityName"));
        Assert.IsNull(_Value(doc, "//cac:AccountingCustomerParty//cac:PostalAddress/cbc:PostalZone"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestEmptyCityAndPostcodeAreNotWritten()


    [TestMethod]
    public void TestCardIsWrittenOnceWithNetwork()
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.SetPaymentMeansBankCard("123456******1234", "Max Mustermann");
        desc.AddCreditorFinancialAccount(iban: "DE75512108001245126199", bic: "SOGEDEFFXXX");

        var doc = _SaveAsUbl(desc);
        var nsmgr = _NamespaceManager(doc);

        Assert.AreEqual(2, doc.SelectNodes("//cac:PaymentMeans", nsmgr)!.Count);
        Assert.AreEqual(1, doc.SelectNodes("//cac:CardAccount", nsmgr)!.Count);
        Assert.AreEqual("NA", _Value(doc, "//cac:CardAccount/cbc:NetworkID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestCardIsWrittenOnceWithNetwork()


    [TestMethod]
    public void TestCardNetworkIsKept()
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.SetPaymentMeansBankCard("123456******1234", "Max Mustermann");
        desc.PaymentMeans.FinancialCard.NetworkID = "VISA";

        var loaded = _Reload(desc);

        Assert.AreEqual("VISA", loaded.PaymentMeans.FinancialCard.NetworkID);
    } // !TestCardNetworkIsKept()


    [TestMethod]
    public void TestMandateStaysWithItsPaymentMeans()
    {
        var desc = _CreateInvoice(Profile.XRechnung);
        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "REF A-123");
        desc.GetCreditorFinancialAccounts().Clear();
        desc.AddCreditorFinancialAccount(iban: "DE02120300000000202051", bic: "BYLADEM1001");
        desc.AddDebitorFinancialAccount(iban: "DB02120300000000202051", bic: "DBBYLADEM1001");

        var doc = _SaveAsUbl(desc);
        var nsmgr = _NamespaceManager(doc);

        Assert.AreEqual(1, doc.SelectNodes("//cac:PaymentMeans", nsmgr)!.Count);
        Assert.AreEqual("DE02120300000000202051", _Value(doc, "//cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:ID"));
        Assert.AreEqual("DB02120300000000202051", _Value(doc, "//cac:PaymentMeans/cac:PaymentMandate/cac:PayerFinancialAccount/cbc:ID"));
    } // !TestMandateStaysWithItsPaymentMeans()


    [TestMethod]
    public void TestTaxPointDateIsKept()
    {
        var desc = _CreateInvoice(Profile.XRechnung);
        desc.Taxes.ForEach(t => t.TaxPointDate = new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual("2018-03-01", _Value(doc, "/*/cbc:TaxPointDate"));
        Assert.IsTrue(loaded.Taxes.All(t => t.TaxPointDate == new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified)));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestTaxPointDateIsKept()


    [TestMethod]
    [DataRow(DateTypeCodes.InvoiceDate, "3")]
    [DataRow(DateTypeCodes.DeliveryDate, "35")]
    [DataRow(DateTypeCodes.PaymentDate, "432")]
    public void TestTaxPointDateCodeIsKept(DateTypeCodes code, string ublCode)
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.BillingPeriodStart = null;
        desc.BillingPeriodEnd = null;
        desc.Taxes.ForEach(t => t.DueDateTypeCode = code);

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual(ublCode, _Value(doc, "/*/cac:InvoicePeriod/cbc:DescriptionCode"));
        Assert.IsTrue(loaded.Taxes.All(t => t.DueDateTypeCode == code));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestTaxPointDateCodeIsKept()


    [TestMethod]
    public void TestOriginCountryIsKept()
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.GetTradeLineItems()[0].OriginTradeCountry = CountryCodes.NZ;

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual("NZ", _Value(doc, "(//cac:InvoiceLine)[1]/cac:Item/cac:OriginCountry/cbc:IdentificationCode"));
        Assert.AreEqual(CountryCodes.NZ, loaded.GetTradeLineItems()[0].OriginTradeCountry);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestOriginCountryIsKept()


    [TestMethod]
    public void TestAllowancePercentageKeepsFourDecimals()
    {
        var desc = _CreateInvoice(Profile.Peppol);
        desc.GetTradeLineItems()[0].AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 900m, 39.91m, 4.434325m, "Line discount");

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("4.4343", _Value(doc, "(//cac:InvoiceLine)[1]/cac:AllowanceCharge/cbc:MultiplierFactorNumeric"));
    } // !TestAllowancePercentageKeepsFourDecimals()


    [TestMethod]
    public void TestNoProjectReferenceIsReadAsNone()
    {
        var desc = _CreateInvoice(Profile.XRechnung);
        desc.SpecifiedProcuringProject = null;

        Assert.IsNull(_Reload(desc).SpecifiedProcuringProject);
    } // !TestNoProjectReferenceIsReadAsNone()


    [TestMethod]
    public void TestCiiWritesTaxPointDateOnce()
    {
        var desc = _CreateInvoice(Profile.Comfort);
        foreach (var tax in desc.Taxes)
        {
            tax.TaxPointDate = new DateTime(2018, 03, 05, 0, 0, 0, DateTimeKind.Unspecified);
        }
        Assert.IsTrue(desc.Taxes.Count > 1);

        var doc = _SaveAsCii(desc);

        // BT-7 applies to the whole invoice, CII allows it once (CII-SR-461)
        Assert.AreEqual(1, doc.SelectNodes("//*[local-name()='ApplicableHeaderTradeSettlement']/*[local-name()='ApplicableTradeTax']/*[local-name()='TaxPointDate']")!.Count);
    } // !TestCiiWritesTaxPointDateOnce()


    [TestMethod]
    public void TestCiiSupportingDocumentWithoutTypeCode()
    {
        var desc = _CreateInvoice(Profile.Comfort);
        desc.AdditionalReferencedDocuments.Clear();
        desc.AddAdditionalReferencedDocument("ts12345", null, name: "Technical specification", uriID: "www.techspec.example");

        var doc = _SaveAsCii(desc);

        // a URI is only allowed on a supporting document with type code 916 (CII-DT-015)
        var document = doc.SelectSingleNode("//*[local-name()='ApplicableHeaderTradeAgreement']/*[local-name()='AdditionalReferencedDocument']")!;
        Assert.AreEqual("916", document.SelectSingleNode("*[local-name()='TypeCode']")?.InnerText);
        Assert.AreEqual("www.techspec.example", document.SelectSingleNode("*[local-name()='URIID']")?.InnerText);
    } // !TestCiiSupportingDocumentWithoutTypeCode()


    private static XmlDocument _SaveAsCii(InvoiceDescriptor desc)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, desc.Profile, ZUGFeRDFormats.CII);
        ms.Position = 0;
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_SaveAsCii()


    private static InvoiceDescriptor _CreateInvoice(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = profile;
        return desc;
    } // !_CreateInvoice()
}
