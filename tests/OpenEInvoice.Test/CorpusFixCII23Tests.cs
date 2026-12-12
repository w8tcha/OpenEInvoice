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
/// Regression tests for round trip losses of the CII 2.3 reader/writer found with the sample corpus
/// </summary>
[TestClass]
public class CorpusFixCII23Tests : TestBase
{
    private static MemoryStream _Save(InvoiceDescriptor desc, Profile profile)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        ms.Seek(0, SeekOrigin.Begin);
        return ms;
    } // !_Save()


    private static InvoiceDescriptor _RoundTrip(InvoiceDescriptor desc, Profile profile)
    {
        return InvoiceDescriptor.Load(_Save(desc, profile));
    } // !_RoundTrip()


    private static XmlDocument _SaveAndLoadXml(InvoiceDescriptor desc, Profile profile, out XmlNamespaceManager nsmgr)
    {
        var doc = new XmlDocument();
        doc.Load(_Save(desc, profile));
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
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.XRechnung1)]
    [DataRow(Profile.Extended)]
    public void TestGrossUnitPriceWithoutPriceAllowancesIsKept(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].GrossUnitPrice = 9.9m;
        desc.TradeLineItems[0].GrossQuantity = 1m;
        Assert.IsEmpty(desc.TradeLineItems[0].GetTradeAllowanceCharges());

        var doc = _SaveAndLoadXml(desc, profile, out _);
        var errors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, profile);
        Assert.AreEqual(9.9m, loaded.TradeLineItems[0].GrossUnitPrice);
        Assert.AreEqual(1m, loaded.TradeLineItems[0].GrossQuantity);
    } // !TestGrossUnitPriceWithoutPriceAllowancesIsKept()


    [TestMethod]
    public void TestGrossUnitPriceWithoutPriceAllowancesIsDroppedForXRechnung()
    {
        // PEPPOL-EN16931-R046 (XRechnung 3) cannot be satisfied with a gross price but without price allowance
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].GrossUnitPrice = 9.9m;

        var loaded = _RoundTrip(desc, Profile.XRechnung);
        Assert.IsNull(loaded.TradeLineItems[0].GrossUnitPrice);
    } // !TestGrossUnitPriceWithoutPriceAllowancesIsDroppedForXRechnung()


    [TestMethod]
    [DataRow(null)]
    [DataRow(5)]
    public void TestXRechnungGrossBasisQuantityMatchesNetBasisQuantity(int? grossQuantity)
    {
        // BR-TMP-3 (XRechnung schematron 2.5.0+): BT-149/BT-150 must be identical in gross and net price
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.TradeLineItems[0];
        item.GrossUnitPrice = item.NetUnitPrice + 1m;
        item.GrossQuantity = grossQuantity;
        item.NetQuantity = 1m;
        item.AddTradeAllowance(CurrencyCodes.EUR, item.GrossUnitPrice, 1m, "Rabatt");

        var doc = _SaveAndLoadXml(desc, Profile.XRechnung, out var nsmgr);
        var lineAgreement = "//ram:IncludedSupplyChainTradeLineItem[1]/ram:SpecifiedLineTradeAgreement";
        var gross = doc.SelectSingleNode($"{lineAgreement}/ram:GrossPriceProductTradePrice/ram:BasisQuantity", nsmgr) as XmlElement;
        var net = doc.SelectSingleNode($"{lineAgreement}/ram:NetPriceProductTradePrice/ram:BasisQuantity", nsmgr) as XmlElement;

        Assert.IsNotNull(gross);
        Assert.IsNotNull(net);
        Assert.AreEqual(net.InnerText, gross.InnerText);
        Assert.AreEqual(net.GetAttribute("unitCode"), gross.GetAttribute("unitCode"));
    } // !TestXRechnungGrossBasisQuantityMatchesNetBasisQuantity()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.XRechnung1)]
    [DataRow(Profile.XRechnung)]
    [DataRow(Profile.Extended)]
    public void TestHeaderAdditionalReferencedDocumentAttachmentIsKept(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        byte[] data = [0x25, 0x50, 0x44, 0x46];
        desc.AddAdditionalReferencedDocument("Abrechnung 2010", AdditionalReferencedDocumentTypeCode.ReferenceDocument,
            name: "Betriebskostenabrechnung", attachmentBinaryObject: data, filename: "Betriebskostenabrechnung.pdf");

        var loaded = _RoundTrip(desc, profile);
        Assert.HasCount(1, loaded.AdditionalReferencedDocuments);
        var doc = loaded.AdditionalReferencedDocuments[0];
        Assert.AreEqual("Abrechnung 2010", doc.ID);
        Assert.AreEqual("Betriebskostenabrechnung", doc.Name);
        Assert.AreEqual("Betriebskostenabrechnung.pdf", doc.Filename);
        Assert.AreEqual("application/pdf", doc.MimeType);
        CollectionAssert.AreEqual(data, doc.AttachmentBinaryObject);
    } // !TestHeaderAdditionalReferencedDocumentAttachmentIsKept()


    [TestMethod]
    public void TestEmptyAttachmentBinaryObjectKeepsFilename()
    {
        // taken from EN16931_Betriebskostenabrechnung.xml: empty attachment with filename and mime code
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd233\EN16931_Betriebskostenabrechnung.xml");
        var desc = InvoiceDescriptor.Load(path);
        Assert.AreEqual("Betriebskostenabrechnung.pdf", desc.AdditionalReferencedDocuments[0].Filename);
        Assert.IsNotNull(desc.AdditionalReferencedDocuments[0].AttachmentBinaryObject);

        var doc = _SaveAndLoadXml(desc, Profile.Comfort, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Comfort);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        var node = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument/ram:AttachmentBinaryObject", nsmgr);
        Assert.IsNotNull(node);
        Assert.AreEqual("Betriebskostenabrechnung.pdf", node.Attributes!["filename"]?.Value);
        Assert.AreEqual("application/pdf", node.Attributes["mimeCode"]?.Value);
    } // !TestEmptyAttachmentBinaryObjectKeepsFilename()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestSellerFiscalTaxRegistrationIsWrittenInAllProfiles(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice(); // contains seller FC and VA registrations

        var doc = _SaveAndLoadXml(desc, profile, out _);
        var errors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, profile);
        Assert.HasCount(2, loaded.SellerTaxRegistration);
        Assert.IsTrue(loaded.SellerTaxRegistration.Any(t => t.SchemeID == TaxRegistrationSchemeID.FC && t.No == "201/113/40209"));
        Assert.IsTrue(loaded.SellerTaxRegistration.Any(t => t.SchemeID == TaxRegistrationSchemeID.VA && t.No == "DE123456789"));
    } // !TestSellerFiscalTaxRegistrationIsWrittenInAllProfiles()


    [TestMethod]
    public void TestEReportingKeepsSellerAndBuyer()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd21\zugferd_2p1_EREPORTING-factur-x.xml");
        var desc = InvoiceDescriptor.Load(path);
        Assert.AreEqual(Profile.EReporting, desc.Profile);

        var doc = _SaveAndLoadXml(desc, Profile.EReporting, out var nsmgr);
        Assert.AreEqual("urn.cpro.gouv.fr:1p0:ereporting", doc.SelectSingleNode("//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)?.InnerText);
        var errors = _ValidateAgainstSchema(doc, Profile.Minimum); // EReporting uses the Minimum element set
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, Profile.EReporting);
        Assert.AreEqual(Profile.EReporting, loaded.Profile);
        Assert.AreEqual("Lieferant GmbH", loaded.Seller?.Name);
        Assert.AreEqual(CountryCodes.DE, loaded.Seller?.Country);
        Assert.AreEqual("Kunden AG Frankreich", loaded.Buyer?.Name);
        Assert.AreEqual(CountryCodes.FR, loaded.Buyer?.Country);
        Assert.HasCount(2, loaded.SellerTaxRegistration);
        Assert.AreEqual(235.62m, loaded.GrandTotalAmount);
    } // !TestEReportingKeepsSellerAndBuyer()


    [TestMethod]
    public void TestTaxApplicableTradeCurrencyExchangeIsReadAndWritten()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd233\EXTENDED_Fremdwaehrung.xml");
        var desc = InvoiceDescriptor.Load(path);
        Assert.IsNotNull(desc.TaxApplicableTradeCurrencyExchange);
        Assert.AreEqual(CurrencyCodes.GBP, desc.TaxApplicableTradeCurrencyExchange.SourceCurrency);
        Assert.AreEqual(CurrencyCodes.EUR, desc.TaxApplicableTradeCurrencyExchange.TargetCurrency);
        Assert.AreEqual(1.12244m, desc.TaxApplicableTradeCurrencyExchange.ConversionRate);
        Assert.AreEqual(new DateTime(2018, 10, 31, 0, 0, 0, DateTimeKind.Unspecified), desc.TaxApplicableTradeCurrencyExchange.ConversionRateTimestamp);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        Assert.AreEqual("1.12244", doc.SelectSingleNode("//ram:TaxApplicableTradeCurrencyExchange/ram:ConversionRate", nsmgr)?.InnerText);

        var loaded = _RoundTrip(desc, Profile.Extended);
        Assert.AreEqual(CurrencyCodes.GBP, loaded.TaxApplicableTradeCurrencyExchange?.SourceCurrency);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.TaxApplicableTradeCurrencyExchange?.TargetCurrency);
        Assert.AreEqual(1.12244m, loaded.TaxApplicableTradeCurrencyExchange?.ConversionRate);
        Assert.AreEqual(new DateTime(2018, 10, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.TaxApplicableTradeCurrencyExchange?.ConversionRateTimestamp);

        // not part of the other profiles
        var comfortDoc = _SaveAndLoadXml(desc, Profile.Comfort, out var comfortNsmgr);
        Assert.IsNull(comfortDoc.SelectSingleNode("//ram:TaxApplicableTradeCurrencyExchange", comfortNsmgr));
    } // !TestTaxApplicableTradeCurrencyExchangeIsReadAndWritten()


    [TestMethod]
    public void TestTaxApplicableTradeCurrencyExchangeWithoutDate()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TaxApplicableTradeCurrencyExchange = new TradeCurrencyExchange(CurrencyCodes.EUR, CurrencyCodes.CHF, 0.93m);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        Assert.IsNull(doc.SelectSingleNode("//ram:TaxApplicableTradeCurrencyExchange/ram:ConversionRateDateTime", nsmgr));

        var loaded = _RoundTrip(desc, Profile.Extended);
        Assert.AreEqual(CurrencyCodes.CHF, loaded.TaxApplicableTradeCurrencyExchange?.TargetCurrency);
        Assert.AreEqual(0.93m, loaded.TaxApplicableTradeCurrencyExchange?.ConversionRate);
        Assert.IsNull(loaded.TaxApplicableTradeCurrencyExchange?.ConversionRateTimestamp);
    } // !TestTaxApplicableTradeCurrencyExchangeWithoutDate()


    [TestMethod]
    public void TestShipToElectronicAddressIsReadAndWrittenInExtended()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd233\EXTENDED_Fremdwaehrung.xml");
        var desc = InvoiceDescriptor.Load(path);
        Assert.AreEqual("999999999", desc.ShipToElectronicAddress?.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.DunsNumber, desc.ShipToElectronicAddress?.ElectronicAddressSchemeID);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        var uriNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty/ram:URIUniversalCommunication/ram:URIID", nsmgr);
        Assert.AreEqual("999999999", uriNode?.InnerText);
        Assert.AreEqual("0060", uriNode?.Attributes?["schemeID"]?.Value);

        // EN16931 marks ShipToTradeParty/URIUniversalCommunication as not used
        var comfortDoc = _SaveAndLoadXml(desc, Profile.Comfort, out var comfortNsmgr);
        Assert.IsNotNull(comfortDoc.SelectSingleNode("//ram:ShipToTradeParty", comfortNsmgr));
        Assert.IsNull(comfortDoc.SelectSingleNode("//ram:ShipToTradeParty/ram:URIUniversalCommunication", comfortNsmgr));
    } // !TestShipToElectronicAddressIsReadAndWrittenInExtended()


    [TestMethod]
    public void TestLineAgreementInvoiceDataSheetKeepsLineIDAndNameInExtended()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd24\ZUGFeRD_Extended__Abschlagsrechnung_SubInvoiceLine_u_LV_Nr_.xml");
        var desc = InvoiceDescriptor.Load(path);
        var item = desc.TradeLineItems.First(t => t.AdditionalReferencedDocuments.Count > 0);
        Assert.AreEqual("LV000001.1", item.AdditionalReferencedDocuments[0].LineID);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        var node = doc.SelectSingleNode("//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument[ram:LineID='LV000001.1']", nsmgr);
        Assert.IsNotNull(node);
        Assert.AreEqual("130", node.SelectSingleNode("ram:TypeCode", nsmgr)?.InnerText);
        Assert.AreEqual("Leistungsverzeichnis", node.SelectSingleNode("ram:Name", nsmgr)?.InnerText);
        // note: ReferenceTypeCode BD is not part of the ReferenceTypeCodes enum and therefore not kept
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedLineTradeSettlement/ram:AdditionalReferencedDocument[ram:IssuerAssignedID='LV 1.1.1.1.1.']", nsmgr));

        var loaded = _RoundTrip(desc, Profile.Extended);
        var loadedItem = loaded.TradeLineItems.First(t => t.AdditionalReferencedDocuments.Count > 0);
        Assert.HasCount(1, loadedItem.AdditionalReferencedDocuments);
        Assert.AreEqual("LV000001.1", loadedItem.AdditionalReferencedDocuments[0].LineID);
        Assert.AreEqual("Leistungsverzeichnis", loadedItem.AdditionalReferencedDocuments[0].Name);
    } // !TestLineAgreementInvoiceDataSheetKeepsLineIDAndNameInExtended()


    [TestMethod]
    public void TestPlainLineInvoiceDataSheetStaysInSettlement()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].AddAdditionalReferencedDocument("OBJ-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.AAB);

        foreach (var profile in new[] { Profile.Comfort, Profile.Extended })
        {
            var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
            Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedLineTradeSettlement/ram:AdditionalReferencedDocument[ram:IssuerAssignedID='OBJ-1']", nsmgr), profile.ToString());
            Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument", nsmgr), profile.ToString());
        }
    } // !TestPlainLineInvoiceDataSheetStaysInSettlement()


    [TestMethod]
    [DataRow(TaxCategoryCodes.E)]
    [DataRow(TaxCategoryCodes.AE)]
    [DataRow(TaxCategoryCodes.Z)]
    public void TestNoLineTaxExemptionReasonIsInvented(TaxCategoryCodes categoryCode)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].TaxCategoryCode = categoryCode;
        desc.TradeLineItems[0].TaxExemptionReason = null;
        desc.TradeLineItems[1].TaxCategoryCode = categoryCode;
        desc.TradeLineItems[1].TaxExemptionReason = "Kleinunternehmer gemäß § 19 UStG";

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var lines = doc.SelectNodes("//ram:IncludedSupplyChainTradeLineItem", nsmgr);
        Assert.IsNull(lines![0]!.SelectSingleNode("ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:ExemptionReason", nsmgr));
        Assert.AreEqual("Kleinunternehmer gemäß § 19 UStG", lines[1]!.SelectSingleNode("ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:ExemptionReason", nsmgr)?.InnerText);
    } // !TestNoLineTaxExemptionReasonIsInvented()


    [TestMethod]
    public void TestXRechnungPlainPaymentTermsHaveNoTrailingLineBreak()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.AddTradePaymentTerms("Zahlbar sofort rein netto");

        var doc = _SaveAndLoadXml(desc, Profile.XRechnung, out var nsmgr);
        Assert.AreEqual("Zahlbar sofort rein netto", doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:Description", nsmgr)?.InnerText);

        var loaded = _RoundTrip(desc, Profile.XRechnung);
        Assert.AreEqual("Zahlbar sofort rein netto", loaded.GetTradePaymentTerms()[0].Description);
    } // !TestXRechnungPlainPaymentTermsHaveNoTrailingLineBreak()


    [TestMethod]
    public void TestXRechnungSkontoPaymentTermsEndWithLineBreak()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen", paymentTermsType: PaymentTermsType.Skonto, dueDays: 14, percentage: 2m);

        var doc = _SaveAndLoadXml(desc, Profile.XRechnung, out var nsmgr);
        var text = doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:Description", nsmgr)?.InnerText.Replace("\r\n", "\n");
        StringAssert.EndsWith(text, "#SKONTO#TAGE=14#PROZENT=2.00#\n"); // BR-DE-18
    } // !TestXRechnungSkontoPaymentTermsEndWithLineBreak()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestDocumentLevelAllowanceChargeOrderIsKept(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeAllowanceCharges.Clear();
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 5m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 2m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 1m, "Verpackung", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

        var loaded = _RoundTrip(desc, profile);
        CollectionAssert.AreEqual(new[] { "Fracht", "Rabatt", "Verpackung" }, loaded.TradeAllowanceCharges.Select(t => t.Reason).ToArray());
        Assert.IsInstanceOfType<TradeCharge>(loaded.TradeAllowanceCharges[0]);
        Assert.IsInstanceOfType<TradeAllowance>(loaded.TradeAllowanceCharges[1]);
    } // !TestDocumentLevelAllowanceChargeOrderIsKept()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    public void TestSaveToFileSupportsAllFacturXProfiles(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        var filename = Path.Combine(Path.GetTempPath(), $"cii23_{profile}_{Guid.NewGuid():N}.xml");
        try
        {
            desc.Save(filename, ZUGFeRDVersion.Version23, profile);
            var loaded = InvoiceDescriptor.Load(filename);
            Assert.AreEqual(profile, loaded.Profile);
            Assert.AreEqual("471102", loaded.InvoiceNo);
        }
        finally
        {
            File.Delete(filename);
        }
    } // !TestSaveToFileSupportsAllFacturXProfiles()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    public void TestNoLineItemsInMinimumAndBasicWL(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        Assert.IsNull(doc.SelectSingleNode("//ram:IncludedSupplyChainTradeLineItem", nsmgr));
        var errors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    } // !TestNoLineItemsInMinimumAndBasicWL()


    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    }


    [TestMethod]
    public void TestSaveToNonSeekableStreamThrows()
    {
        var desc = InvoiceProvider.CreateInvoice();
        Assert.ThrowsExactly<IllegalStreamException>(() => desc.Save(new NonSeekableStream(new MemoryStream()), ZUGFeRDVersion.Version23, Profile.Comfort));
    } // !TestSaveToNonSeekableStreamThrows()


    [TestMethod]
    public void TestExtendedPaymentTermsWithDiscountAndPenaltyRoundTrip()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.AddTradePaymentTerms("3% Skonto", dueDate: new DateTime(2018, 4, 4, 0, 0, 0, DateTimeKind.Unspecified), paymentTermsType: PaymentTermsType.Skonto, dueDays: 10,
            percentage: 3m, baseAmount: 100m, actualAmount: 3m, maturityDate: new DateTime(2018, 3, 15, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddTradePaymentTerms("Verzugszinsen", paymentTermsType: PaymentTermsType.Verzug, dueDays: 30,
            percentage: 5m, baseAmount: 200m, actualAmount: 10m, maturityDate: new DateTime(2018, 5, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out _);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, Profile.Extended);
        var terms = loaded.GetTradePaymentTerms();
        Assert.HasCount(2, terms);
        var skonto = terms.Single(t => t.PaymentTermsType == PaymentTermsType.Skonto);
        Assert.AreEqual(10, skonto.DueDays);
        Assert.AreEqual(3m, skonto.Percentage);
        Assert.AreEqual(100m, skonto.BaseAmount);
        Assert.AreEqual(3m, skonto.ActualAmount);
        Assert.AreEqual(new DateTime(2018, 3, 15, 0, 0, 0, DateTimeKind.Unspecified), skonto.MaturityDate);
        Assert.AreEqual(new DateTime(2018, 4, 4, 0, 0, 0, DateTimeKind.Unspecified), skonto.DueDate);
        var verzug = terms.Single(t => t.PaymentTermsType == PaymentTermsType.Verzug);
        Assert.AreEqual(30, verzug.DueDays);
        Assert.AreEqual(5m, verzug.Percentage);
        Assert.AreEqual(200m, verzug.BaseAmount);
        Assert.AreEqual(10m, verzug.ActualAmount);
        Assert.AreEqual(new DateTime(2018, 5, 1, 0, 0, 0, DateTimeKind.Unspecified), verzug.MaturityDate);
    } // !TestExtendedPaymentTermsWithDiscountAndPenaltyRoundTrip()


    [TestMethod]
    public void TestXRechnungPenaltyTermsWithBaseAmountRoundTrip()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradePaymentTerms().Clear();
        desc.AddTradePaymentTerms("Verzug", paymentTermsType: PaymentTermsType.Verzug, dueDays: 30, percentage: 5m, baseAmount: 123.45m);

        var doc = _SaveAndLoadXml(desc, Profile.XRechnung, out var nsmgr);
        StringAssert.Contains(doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:Description", nsmgr)?.InnerText, "#VERZUG#TAGE=30#PROZENT=5.00#BASISBETRAG=123.45#");

        var loaded = _RoundTrip(desc, Profile.XRechnung);
        var verzug = loaded.GetTradePaymentTerms().Single(t => t.PaymentTermsType == PaymentTermsType.Verzug);
        Assert.AreEqual(30, verzug.DueDays);
        Assert.AreEqual(5m, verzug.Percentage);
        Assert.AreEqual(123.45m, verzug.BaseAmount);
    } // !TestXRechnungPenaltyTermsWithBaseAmountRoundTrip()


    [TestMethod]
    public void TestExtendedPriceChargeAndLineChargeReasonCodesRoundTrip()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.TradeLineItems[0];
        item.GrossUnitPrice = 9.9m;
        item.AddTradeCharge(CurrencyCodes.EUR, 9.9m, 0.5m, 5m, "Zuschlag", ChargeReasonCodes.Miscellaneous);
        item.AddSpecifiedTradeCharge(CurrencyCodes.EUR, 198m, 2m, "Fracht", ChargeReasonCodes.Miscellaneous);
        item.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 198m, 1m, "Rabatt", AllowanceReasonCodes.Discount);

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        var applied = doc.SelectSingleNode("(//ram:IncludedSupplyChainTradeLineItem)[1]//ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge", nsmgr);
        Assert.AreEqual("true", applied?.SelectSingleNode("ram:ChargeIndicator/udt:Indicator", nsmgr)?.InnerText);
        Assert.AreEqual("5.00", applied?.SelectSingleNode("ram:CalculationPercent", nsmgr)?.InnerText);
        Assert.AreEqual("ABK", applied?.SelectSingleNode("ram:ReasonCode", nsmgr)?.InnerText);

        var loaded = _RoundTrip(desc, Profile.Extended);
        var loadedItem = loaded.TradeLineItems[0];
        var priceCharge = loadedItem.GetTradeAllowanceCharges().Single();
        Assert.IsInstanceOfType<TradeCharge>(priceCharge);
        Assert.AreEqual(0.5m, priceCharge.ActualAmount);
        Assert.AreEqual(5m, priceCharge.ChargePercentage);
        Assert.AreEqual("Zuschlag", priceCharge.Reason);
        Assert.AreEqual(ChargeReasonCodes.Miscellaneous, loadedItem.GetSpecifiedTradeCharges().Single().ReasonCode);
        Assert.AreEqual(AllowanceReasonCodes.Discount, loadedItem.GetSpecifiedTradeAllowances().Single().ReasonCode);
    } // !TestExtendedPriceChargeAndLineChargeReasonCodesRoundTrip()


    [TestMethod]
    public void TestPaymentCardWithoutFinancialAccountRoundTrip()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.CreditorBankAccounts.Clear();
        desc.SetPaymentMeans(PaymentMeansTypeCodes.BankCard, "Kreditkarte");
        desc.PaymentMeans.FinancialCard = new FinancialCard { Id = "1234", CardholderName = "Max Mustermann" };

        var doc = _SaveAndLoadXml(desc, Profile.Comfort, out _);
        var errors = _ValidateAgainstSchema(doc, Profile.Comfort);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, Profile.Comfort);
        Assert.AreEqual(PaymentMeansTypeCodes.BankCard, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("Kreditkarte", loaded.PaymentMeans.Information);
        Assert.AreEqual("1234", loaded.PaymentMeans.FinancialCard?.Id);
        Assert.AreEqual("Max Mustermann", loaded.PaymentMeans.FinancialCard?.CardholderName);
    } // !TestPaymentCardWithoutFinancialAccountRoundTrip()


    [TestMethod]
    public void TestHeaderDeliveryNoteWithDateInExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetDeliveryNoteReferenceDocument("LS-4711", new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out _);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        var loaded = _RoundTrip(desc, Profile.Extended);
        Assert.AreEqual("LS-4711", loaded.DeliveryNoteReferencedDocument?.ID);
        Assert.AreEqual(new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified), loaded.DeliveryNoteReferencedDocument?.IssueDateTime);

        // not part of Comfort
        var comfortDoc = _SaveAndLoadXml(desc, Profile.Comfort, out var comfortNsmgr);
        Assert.IsNull(comfortDoc.SelectSingleNode("//ram:DeliveryNoteReferencedDocument", comfortNsmgr));
    } // !TestHeaderDeliveryNoteWithDateInExtended()


    [TestMethod]
    public void TestLineAccountingAccountsAndClassificationsAreFiltered()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.TradeLineItems[0];
        item.AddReceivableSpecifiedTradeAccountingAccount("", AccountingAccountTypeCodes.Financial); // skipped
        item.AddReceivableSpecifiedTradeAccountingAccount("4711", AccountingAccountTypeCodes.Financial);
        item.DesignatedProductClassifications.Add(new DesignatedProductClassification { ListID = null, ClassCode = "skipped" }); // skipped: no list id
        item.AddAdditionalReferencedDocument("", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.AAB); // skipped: no ID

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        var line = doc.SelectSingleNode("(//ram:IncludedSupplyChainTradeLineItem)[1]", nsmgr);
        var accounts = line!.SelectNodes(".//ram:ReceivableSpecifiedTradeAccountingAccount", nsmgr);
        Assert.AreEqual(1, accounts!.Count);
        Assert.AreEqual("4711", accounts[0]!.SelectSingleNode("ram:ID", nsmgr)?.InnerText);
        Assert.AreEqual("1", accounts[0]!.SelectSingleNode("ram:TypeCode", nsmgr)?.InnerText);
        Assert.IsNull(line.SelectSingleNode(".//ram:DesignatedProductClassification", nsmgr));
        Assert.IsNull(line.SelectSingleNode(".//ram:AdditionalReferencedDocument", nsmgr));
    } // !TestLineAccountingAccountsAndClassificationsAreFiltered()


    [TestMethod]
    public void TestInvalidAdvancePaymentsAreRejected()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddAdvancePayment(100m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(desc, Profile.Extended)); // no included trade tax

        desc = InvoiceProvider.CreateInvoice();
        desc.AddAdvancePayment(100m).AddIncludedTradeTax(new Tax { TypeCode = TaxTypes.VAT, CategoryCode = null });
        Assert.ThrowsExactly<MissingDataException>(() => _Save(desc, Profile.Extended)); // no category code

        desc = InvoiceProvider.CreateInvoice();
        var advancePayment = desc.AddAdvancePayment(100m);
        advancePayment.PaidAmount = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(desc, Profile.Extended)); // no paid amount
    } // !TestInvalidAdvancePaymentsAreRejected()


    private static void _SaveToTempFile(InvoiceDescriptor desc, Profile profile, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        var filename = Path.Combine(Path.GetTempPath(), $"cii23_validate_{Guid.NewGuid():N}.xml");
        try
        {
            desc.Save(filename, ZUGFeRDVersion.Version23, profile, format);
        }
        finally
        {
            File.Delete(filename);
        }
    } // !_SaveToTempFile()


    [TestMethod]
    public void TestValidateRejectsNonVatTaxTypesOutsideExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.TradeLineItems[0].TaxType = TaxTypes.AAA;
        Assert.ThrowsExactly<UnsupportedException>(() => _SaveToTempFile(desc, Profile.Comfort));
        _SaveToTempFile(desc, Profile.Extended); // allowed in Extended
    } // !TestValidateRejectsNonVatTaxTypesOutsideExtended()


    [TestMethod]
    [DataRow("contact")]
    [DataRow("email")]
    [DataRow("phone")]
    [DataRow("name")]
    public void TestValidateRequiresXRechnungSellerContact(string missing)
    {
        var desc = InvoiceProvider.CreateInvoice();
        switch (missing)
        {
            case "contact": desc.SellerContact = null; break;
            case "email": desc.SellerContact.EmailAddress = null; break;
            case "phone": desc.SellerContact.PhoneNo = null; break;
            case "name": desc.SellerContact.Name = null; desc.SellerContact.OrgUnit = null; break;
        }
        Assert.ThrowsExactly<MissingDataException>(() => _SaveToTempFile(desc, Profile.XRechnung));
        Assert.ThrowsExactly<MissingDataException>(() => _SaveToTempFile(desc, Profile.XRechnung1));
    } // !TestValidateRequiresXRechnungSellerContact()


    [TestMethod]
    public void TestValidateRejectsXRechnungInvoiceTypeOutsideBRDE17()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.DebitNote;
        Assert.ThrowsExactly<UnsupportedException>(() => _SaveToTempFile(desc, Profile.XRechnung));
    } // !TestValidateRejectsXRechnungInvoiceTypeOutsideBRDE17()


    [TestMethod]
    public void TestUblIsOnlySupportedForXRechnung()
    {
        var desc = InvoiceProvider.CreateInvoice();
        Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UBL));
    } // !TestUblIsOnlySupportedForXRechnung()


    [TestMethod]
    public void TestHeaderAccountingAccountWithoutTypeCodeStaysWithoutTypeCode()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddReceivableSpecifiedTradeAccountingAccount("H-100");

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
        var loaded = InvoiceDescriptor.Load(ms);

        // BT-X-290 is optional: a missing type code must not become the undefined value 0
        Assert.IsNull(loaded.GetReceivableSpecifiedTradeAccountingAccounts()[0].TradeAccountTypeCode);

        var resaved = new MemoryStream();
        loaded.Save(resaved, ZUGFeRDVersion.Version23, Profile.Extended);
        StringAssert.DoesNotMatch(System.Text.Encoding.UTF8.GetString(resaved.ToArray()), new System.Text.RegularExpressions.Regex("<ram:TypeCode>0</ram:TypeCode>"));
    } // !TestHeaderAccountingAccountWithoutTypeCodeStaysWithoutTypeCode()


    [TestMethod]
    public void TestHeaderDeliveryNoteLineIdIsWrittenAndRead()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument { ID = "DN-1", LineID = "7", IssueDateTime = new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified) };

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        Assert.AreEqual("7", doc.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:LineID", nsmgr)?.InnerText);

        var ms = new MemoryStream();
        doc.Save(ms);
        ms.Position = 0;
        var loaded = InvoiceDescriptor.Load(ms);
        Assert.AreEqual("DN-1", loaded.DeliveryNoteReferencedDocument?.ID);
        Assert.AreEqual("7", loaded.DeliveryNoteReferencedDocument?.LineID);
    } // !TestHeaderDeliveryNoteLineIdIsWrittenAndRead()
}
