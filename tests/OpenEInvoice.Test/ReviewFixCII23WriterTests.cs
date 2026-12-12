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
/// Regression tests for fixes in InvoiceDescriptor23CIIWriter
/// </summary>
[TestClass]
public class ReviewFixCII23WriterTests : TestBase
{
    private static XmlDocument _SaveAndLoadXml(InvoiceDescriptor desc, Profile profile, out XmlNamespaceManager nsmgr)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        ms.Seek(0, SeekOrigin.Begin);

        var doc = new XmlDocument();
        doc.Load(ms);
        nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
        nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
        nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");
        nsmgr.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
        return doc;
    } // !_SaveAndLoadXml()


    private static string _GetSchemaPath(Profile profile)
    {
        var folder = profile switch
        {
            Profile.Minimum => @"0. Factur-X_1.10.0_MINIMUM\Factur-X_1.10.0_MINIMUM.xsd",
            Profile.BasicWL => @"1. Factur-X_1.10.0_BASICWL\Factur-X_1.10.0_BASICWL.xsd",
            Profile.Basic => @"2. Factur-X_1.10.0_BASIC\Factur-X_1.10.0_BASIC.xsd",
            Profile.Extended => @"4. Factur-X_1.10.0_EXTENDED\Factur-X_1.10.0_EXTENDED.xsd",
            _ => @"3. Factur-X_1.10.0_EN16931\Factur-X_1.10.0_EN16931.xsd"
        };
        return _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\zugferd26de\Schema\" + folder);
    } // !_GetSchemaPath()


    private static List<string> _ValidateAgainstSchema(XmlDocument doc, Profile profile)
    {
        var schemas = new XmlSchemaSet
        {
            XmlResolver = new XmlUrlResolver()
        };
        schemas.Add(null, _GetSchemaPath(profile));
        doc.Schemas = schemas;
        var validationErrors = new List<string>();
        doc.Validate((sender, args) => validationErrors.Add(args.Message));
        return validationErrors;
    } // !_ValidateAgainstSchema()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    [DataRow(Profile.XRechnung)]
    public void TestEmptyApplicableHeaderTradeDeliveryIsWritten(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ActualDeliveryDate = null;
        desc.ShipTo = null;
        desc.DeliveryNoteReferencedDocument = null;

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);

        var deliveryNode = doc.SelectSingleNode("/rsm:CrossIndustryInvoice/rsm:SupplyChainTradeTransaction/ram:ApplicableHeaderTradeDelivery", nsmgr);
        Assert.IsNotNull(deliveryNode);
        Assert.IsFalse(deliveryNode.HasChildNodes);

        // must be located between agreement and settlement
        Assert.AreEqual("ApplicableHeaderTradeAgreement", deliveryNode.PreviousSibling?.LocalName);
        Assert.AreEqual("ApplicableHeaderTradeSettlement", deliveryNode.NextSibling?.LocalName);

        var loadedInvoice = InvoiceDescriptor.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.OuterXml)));
        Assert.IsNull(loadedInvoice.ActualDeliveryDate);
        Assert.IsNull(loadedInvoice.ShipTo);
    } // !TestEmptyApplicableHeaderTradeDeliveryIsWritten()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestEmptyApplicableHeaderTradeDeliveryValidatesAgainstSchema(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ActualDeliveryDate = null;

        var doc = _SaveAndLoadXml(desc, profile, out _);
        var validationErrors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));
    } // !TestEmptyApplicableHeaderTradeDeliveryValidatesAgainstSchema()

    [TestMethod]
    public void TestMinimumProfileValidatesAgainstSchema()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetContractReferencedDocument("CONTRACT-1", new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SellerTaxRepresentative = new Party { Name = "Tax Rep", Country = CountryCodes.DE };
        desc.AddSellerTaxRepresentativeTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        desc.TotalPrepaidAmount = 0m;

        var doc = _SaveAndLoadXml(desc, Profile.Minimum, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, Profile.Minimum);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        // still contains the minimum information
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:Name", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:PostalTradeAddress/ram:CountryID", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:SpecifiedTaxRegistration", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:DuePayableAmount", nsmgr));

        // full information is still written for other profiles
        doc = _SaveAndLoadXml(desc, Profile.Comfort, out nsmgr);
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:GlobalID", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:URIUniversalCommunication", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTradeParty/ram:PostalTradeAddress/ram:CityName", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ActualDeliverySupplyChainEvent", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:ContractReferencedDocument", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SellerTaxRepresentativeTradeParty", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:TotalPrepaidAmount", nsmgr));
    } // !TestMinimumProfileValidatesAgainstSchema()

    [TestMethod]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.XRechnung)]
    public void TestLogisticsServiceChargeIsWrittenAsTradeChargeOutsideExtended(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddLogisticsServiceCharge(10m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        if (profile != Profile.XRechnung)
        {
            var validationErrors = _ValidateAgainstSchema(doc, profile);
            Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));
        }

        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedLogisticsServiceCharge", nsmgr));
        var chargeNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeAllowanceCharge[ram:Reason='Fracht']", nsmgr);
        Assert.IsNotNull(chargeNode);
        Assert.AreEqual("true", chargeNode.SelectSingleNode("ram:ChargeIndicator/udt:Indicator", nsmgr)?.InnerText);
        Assert.AreEqual("10.00", chargeNode.SelectSingleNode("ram:ActualAmount", nsmgr)?.InnerText);
        Assert.AreEqual("S", chargeNode.SelectSingleNode("ram:CategoryTradeTax/ram:CategoryCode", nsmgr)?.InnerText);
        Assert.AreEqual("19.00", chargeNode.SelectSingleNode("ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr)?.InnerText);

        var loadedInvoice = InvoiceDescriptor.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.OuterXml)));
        Assert.IsEmpty(loadedInvoice.GetLogisticsServiceCharges());
        var loadedCharge = loadedInvoice.GetTradeCharges().Single(c => c.Reason == "Fracht");
        Assert.AreEqual(10m, loadedCharge.ActualAmount);
    } // !TestLogisticsServiceChargeIsWrittenAsTradeChargeOutsideExtended()


    [TestMethod]
    public void TestLogisticsServiceChargeInExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddLogisticsServiceCharge(10m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedLogisticsServiceCharge", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedTradeAllowanceCharge[ram:Reason='Fracht']", nsmgr));
    } // !TestLogisticsServiceChargeInExtended()

    [TestMethod]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    public void TestMultiplePaymentTermsAreMergedOutsideExtended(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.AddTradePaymentTerms("2% Skonto 10 Tage");
        desc.AddTradePaymentTerms("30 Tage netto", new DateTime(2018, 4, 4, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        var paymentTermsNodes = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradePaymentTerms", nsmgr);
        Assert.AreEqual(1, paymentTermsNodes?.Count);
        Assert.AreEqual("20180404", paymentTermsNodes![0]!.SelectSingleNode("ram:DueDateDateTime/udt:DateTimeString", nsmgr)?.InnerText);

        var loadedInvoice = InvoiceDescriptor.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.OuterXml)));
        Assert.HasCount(1, loadedInvoice.GetTradePaymentTerms());
        Assert.AreEqual("2% Skonto 10 Tage\n30 Tage netto", loadedInvoice.GetTradePaymentTerms()[0].Description.Replace("\r\n", "\n"));
        Assert.AreEqual(new DateTime(2018, 4, 4, 0, 0, 0, DateTimeKind.Unspecified), loadedInvoice.GetTradePaymentTerms()[0].DueDate);
    } // !TestMultiplePaymentTermsAreMergedOutsideExtended()


    [TestMethod]
    public void TestSEPAMandateWithoutPaymentTermsIsWrittenOutsideExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "REF-123");

        var doc = _SaveAndLoadXml(desc, Profile.Comfort, out var nsmgr);
        Assert.AreEqual("REF-123", doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:DirectDebitMandateID", nsmgr)?.InnerText);
    } // !TestSEPAMandateWithoutPaymentTermsIsWrittenOutsideExtended()

    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestAdditionalReferencedDocumentElementOrder(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        var data = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4 dummy");
        desc.AddAdditionalReferencedDocument("OBJ1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, null, null, ReferenceTypeCodes.AAB, data, "a.pdf");
        desc.TradeLineItems[0].AddAdditionalReferencedDocument("REF1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, null, "Some name", ReferenceTypeCodes.AAB, data, "b.pdf");

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        var headerDoc = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument[ram:IssuerAssignedID='OBJ1']", nsmgr);
        Assert.IsNotNull(headerDoc);
        Assert.AreEqual("AAB", headerDoc.SelectSingleNode("ram:ReferenceTypeCode", nsmgr)?.InnerText);
        Assert.AreEqual("AttachmentBinaryObject", headerDoc.SelectSingleNode("ram:ReferenceTypeCode", nsmgr)?.PreviousSibling?.LocalName);

        if (profile == Profile.Extended)
        {
            var lineDoc = doc.SelectSingleNode("//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument[ram:IssuerAssignedID='REF1']", nsmgr);
            Assert.IsNotNull(lineDoc);
            Assert.AreEqual("Some name", lineDoc.SelectSingleNode("ram:Name", nsmgr)?.InnerText);
            Assert.AreEqual("AttachmentBinaryObject", lineDoc.SelectSingleNode("ram:ReferenceTypeCode", nsmgr)?.PreviousSibling?.LocalName);
        }

        var loadedInvoice = InvoiceDescriptor.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.OuterXml)));
        var loadedDoc = loadedInvoice.AdditionalReferencedDocuments.Single(d => d.ID == "OBJ1");
        Assert.AreEqual(ReferenceTypeCodes.AAB, loadedDoc.ReferenceTypeCode);
        CollectionAssert.AreEqual(data, loadedDoc.AttachmentBinaryObject);
    } // !TestAdditionalReferencedDocumentElementOrder()

    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.XRechnung)]
    [DataRow(Profile.Extended)]
    public void TestNoRateApplicablePercentForCategoryOAllowancesAndCharges(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 5m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.O, 0m);
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 3m, "Zuschlag", TaxTypes.VAT, TaxCategoryCodes.O, 0m);
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 2m, "Zuschlag S", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.AddLogisticsServiceCharge(1m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.O, 0m);

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        if (profile != Profile.XRechnung)
        {
            var validationErrors = _ValidateAgainstSchema(doc, profile);
            Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));
        }

        Assert.IsNull(doc.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeAllowanceCharge/ram:CategoryTradeTax[ram:CategoryCode='O']/ram:RateApplicablePercent", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedLogisticsServiceCharge/ram:AppliedTradeTax[ram:CategoryCode='O']/ram:RateApplicablePercent", nsmgr));
        Assert.AreEqual("19.00", doc.SelectSingleNode("//ram:SpecifiedTradeAllowanceCharge[ram:Reason='Zuschlag S']/ram:CategoryTradeTax/ram:RateApplicablePercent", nsmgr)?.InnerText);

        var loadedInvoice = InvoiceDescriptor.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.OuterXml)));
        var allowance = loadedInvoice.GetTradeAllowances().Single(a => a.Reason == "Rabatt");
        Assert.AreEqual(TaxCategoryCodes.O, allowance.Tax.CategoryCode);
        Assert.AreEqual(0m, allowance.Tax.Percent);
        var charge = loadedInvoice.GetTradeCharges().Single(a => a.Reason == "Zuschlag");
        Assert.AreEqual(TaxCategoryCodes.O, charge.Tax.CategoryCode);
        Assert.AreEqual(0m, charge.Tax.Percent);
    } // !TestNoRateApplicablePercentForCategoryOAllowancesAndCharges()

    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version23, ZUGFeRDFormats.CII, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version23, ZUGFeRDFormats.UBL, Profile.XRechnung)]
    [DataRow(ZUGFeRDVersion.Version20, ZUGFeRDFormats.CII, Profile.Comfort)]
    public void TestDatesAreWrittenWithGregorianCalendar(ZUGFeRDVersion version, ZUGFeRDFormats format, Profile profile)
    {
        var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
        var ms = new MemoryStream();
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("th-TH"); // Buddhist calendar
            var desc = InvoiceProvider.CreateInvoice();
            desc.Save(ms, version, profile, format);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = originalCulture;
        }

        var xml = System.Text.Encoding.UTF8.GetString(ms.ToArray());
        Assert.DoesNotContain("2561", xml);

        ms.Seek(0, SeekOrigin.Begin);
        var loadedInvoice = InvoiceDescriptor.Load(ms);
        Assert.AreEqual(new DateTime(2018, 03, 05, 0, 0, 0, DateTimeKind.Unspecified), loadedInvoice.InvoiceDate);
    } // !TestDatesAreWrittenWithGregorianCalendar()

    [TestMethod]
    [DataRow(Profile.BasicWL, 1)]
    [DataRow(Profile.Basic, 1)]
    [DataRow(Profile.Comfort, 1)]
    [DataRow(Profile.Extended, 2)]
    public void TestReceivableSpecifiedTradeAccountingAccountCardinality(Profile profile, int expectedCount)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddReceivableSpecifiedTradeAccountingAccount("4711");
        desc.AddReceivableSpecifiedTradeAccountingAccount("4712");

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        var nodes = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr);
        Assert.AreEqual(expectedCount, nodes?.Count);
        Assert.AreEqual("4711", nodes![0]!.SelectSingleNode("ram:ID", nsmgr)?.InnerText);
    } // !TestReceivableSpecifiedTradeAccountingAccountCardinality()

    [TestMethod]
    public void TestNoGrossPriceProductTradePriceWithoutGrossPriceInExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].GrossUnitPrice = null;
        desc.TradeLineItems[0].AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, "Rabatt");

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var validationErrors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

        // every written gross price must contain the mandatory ChargeAmount
        Assert.IsNull(doc.SelectSingleNode("//ram:GrossPriceProductTradePrice[not(ram:ChargeAmount)]", nsmgr));
    } // !TestNoGrossPriceProductTradePriceWithoutGrossPriceInExtended()


    [TestMethod]
    public void TestGrossPriceProductTradePriceWithGrossPriceInExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].GrossUnitPrice = 11m;
        desc.TradeLineItems[0].AddTradeAllowance(CurrencyCodes.EUR, 11m, 1m, "Rabatt");

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var grossPriceNode = doc.SelectSingleNode("(//ram:IncludedSupplyChainTradeLineItem)[1]//ram:GrossPriceProductTradePrice", nsmgr);
        Assert.IsNotNull(grossPriceNode);
        Assert.AreEqual("11.00", grossPriceNode.SelectSingleNode("ram:ChargeAmount", nsmgr)?.InnerText);
        Assert.IsNotNull(grossPriceNode.SelectSingleNode("ram:AppliedTradeAllowanceCharge[ram:Reason='Rabatt']", nsmgr));
    } // !TestGrossPriceProductTradePriceWithGrossPriceInExtended()


    /// <summary>
    /// PersonName and DepartmentName are both the contact point (BT-41 / BT-56): outside EXTENDED only one may be written (CII-SR-465 / CII-SR-466)
    /// </summary>
    [TestMethod]
    [DataRow(Profile.XRechnung, "Erika Musterfrau", "Einkauf", "Erika Musterfrau", null)]
    [DataRow(Profile.Comfort, "Erika Musterfrau", "Einkauf", "Erika Musterfrau", null)]
    [DataRow(Profile.XRechnung, "", "Einkauf", null, "Einkauf")]
    [DataRow(Profile.Extended, "Erika Musterfrau", "Einkauf", "Erika Musterfrau", "Einkauf")]
    public void TestContactPointIsWrittenOnceOutsideExtended(Profile profile, string name, string orgUnit, string? expectedPersonName, string? expectedDepartmentName)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetBuyerContact(name, orgUnit, "erika@kunde.de", "+49691234567");
        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);

        var contact = doc.SelectSingleNode("//ram:BuyerTradeParty/ram:DefinedTradeContact", nsmgr);
        Assert.IsNotNull(contact);
        Assert.AreEqual(expectedPersonName, contact.SelectSingleNode("ram:PersonName", nsmgr)?.InnerText);
        Assert.AreEqual(expectedDepartmentName, contact.SelectSingleNode("ram:DepartmentName", nsmgr)?.InnerText);
        Assert.IsEmpty(_ValidateAgainstSchema(doc, profile));
    } // !TestContactPointIsWrittenOnceOutsideExtended()
}
