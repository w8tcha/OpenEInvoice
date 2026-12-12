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
/// Regression tests for schema problems in the ZUGFeRD 1.0 and 2.0 writers.
/// The generated XML is validated against the XSDs bundled in documentation/.
/// </summary>
[TestClass]
public class ReviewFixLegacyWriterTests : TestBase
{
    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Extended)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended)]
    public void TestDefaultInvoiceIsSchemaValid(ZUGFeRDVersion version, Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        var doc = _save(desc, version, profile);
        _assertSchemaValid(doc, version, profile);
    } // !TestDefaultInvoiceIsSchemaValid()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20DeliveryNoteReferencedDocument(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetDeliveryNoteReferenceDocument("DN-1", new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var lineItem = desc.GetTradeLineItems()[0];
        lineItem.SetDeliveryNoteReferencedDocument("DN-LINE-1", new DateTime(2018, 3, 2, 0, 0, 0, DateTimeKind.Unspecified), "7");
        lineItem.ActualDeliveryDate = new DateTime(2018, 3, 3, 0, 0, 0, DateTimeKind.Unspecified);

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var nsmgr = _createNamespaceManager(doc);
        var headerNode = doc.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument", nsmgr);
        var lineNode = doc.SelectSingleNode("//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument", nsmgr);
        if (profile != Profile.Extended)
        {
            Assert.IsNull(headerNode);
            Assert.IsNull(lineNode);
            return;
        }

        Assert.IsNotNull(headerNode);
        Assert.AreEqual("DN-1", headerNode.SelectSingleNode("ram:IssuerAssignedID", nsmgr)?.InnerText);
        Assert.AreEqual("20180301", headerNode.SelectSingleNode("ram:FormattedIssueDateTime/qdt:DateTimeString[@format='102']", nsmgr)?.InnerText);

        Assert.IsNotNull(lineNode);
        Assert.AreEqual("DN-LINE-1", lineNode.SelectSingleNode("ram:IssuerAssignedID", nsmgr)?.InnerText);
        Assert.AreEqual("7", lineNode.SelectSingleNode("ram:LineID", nsmgr)?.InnerText);
        Assert.AreEqual("20180302", lineNode.SelectSingleNode("ram:FormattedIssueDateTime/qdt:DateTimeString[@format='102']", nsmgr)?.InnerText);
    } // !TestVersion20DeliveryNoteReferencedDocument()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20LineAdditionalReferencedDocument(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradeLineItems()[0].AddAdditionalReferencedDocument("LADD-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.AAB, new DateTime(2018, 3, 3, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var nsmgr = _createNamespaceManager(doc);
        var node = doc.SelectSingleNode("//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        if (profile != Profile.Extended)
        {
            Assert.IsNull(node);
            return;
        }

        Assert.IsNotNull(node);
        Assert.IsNull(node.SelectSingleNode("ram:LineID", nsmgr));
        Assert.AreEqual("20180303", node.SelectSingleNode("ram:FormattedIssueDateTime/qdt:DateTimeString[@format='102']", nsmgr)?.InnerText);

        var loadedItem = InvoiceDescriptor.Load(_toStream(doc)).GetTradeLineItems()[0];
        Assert.HasCount(1, loadedItem.AdditionalReferencedDocuments);
        Assert.AreEqual("LADD-1", loadedItem.AdditionalReferencedDocuments[0].ID);
        Assert.AreEqual(ReferenceTypeCodes.AAB, loadedItem.AdditionalReferencedDocuments[0].ReferenceTypeCode);
        Assert.AreEqual(new DateTime(2018, 3, 3, 0, 0, 0, DateTimeKind.Unspecified), loadedItem.AdditionalReferencedDocuments[0].IssueDateTime);
    } // !TestVersion20LineAdditionalReferencedDocument()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20HeaderAdditionalReferencedDocumentOrder(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        byte[] data = [0x25, 0x50, 0x44, 0x46];
        desc.AddAdditionalReferencedDocument("ADD-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, new DateTime(2018, 3, 2, 0, 0, 0, DateTimeKind.Unspecified),
            referenceTypeCode: ReferenceTypeCodes.AAB, attachmentBinaryObject: data, filename: "a.pdf");

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var nsmgr = _createNamespaceManager(doc);
        var node = doc.SelectSingleNode("//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        Assert.IsNotNull(node);
        var childNames = node.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
        var expected = new List<string> { "IssuerAssignedID", "TypeCode", "AttachmentBinaryObject", "ReferenceTypeCode" };
        if (profile == Profile.Extended)
        {
            expected.Add("FormattedIssueDateTime");
        }
        CollectionAssert.AreEqual(expected, childNames);

        var loaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.HasCount(1, loaded.AdditionalReferencedDocuments);
        Assert.AreEqual("ADD-1", loaded.AdditionalReferencedDocuments[0].ID);
        Assert.AreEqual(ReferenceTypeCodes.AAB, loaded.AdditionalReferencedDocuments[0].ReferenceTypeCode);
        CollectionAssert.AreEqual(data, loaded.AdditionalReferencedDocuments[0].AttachmentBinaryObject);
    } // !TestVersion20HeaderAdditionalReferencedDocumentOrder()


    [TestMethod]
    public void TestVersion20ComfortTypedPaymentTerms()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ClearTradePaymentTerms();
        desc.AddTradePaymentTerms("3% Skonto", new DateTime(2018, 3, 15, 0, 0, 0, DateTimeKind.Unspecified), PaymentTermsType.Skonto, 10, 3m, 529.87m);
        desc.AddTradePaymentTerms(null, null, PaymentTermsType.Verzug, 30, 5m);
        desc.AddTradePaymentTerms("30 Tage netto");

        var doc = _save(desc, ZUGFeRDVersion.Version20, Profile.Comfort);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, Profile.Comfort);

        var nsmgr = _createNamespaceManager(doc);
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:ApplicableTradePaymentDiscountTerms", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:ApplicableTradePaymentPenaltyTerms", nsmgr));
        var description = doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:Description", nsmgr)?.InnerText;
        Assert.IsNotNull(description);
        StringAssert.Contains(description, "3% Skonto");
        StringAssert.Contains(description, "#VERZUG#TAGE=30#PROZENT=5.00#");
        StringAssert.Contains(description, "30 Tage netto");
        Assert.AreEqual("20180315", doc.SelectSingleNode("//ram:SpecifiedTradePaymentTerms/ram:DueDateDateTime/udt:DateTimeString", nsmgr)?.InnerText);
    } // !TestVersion20ComfortTypedPaymentTerms()


    [TestMethod]
    public void TestVersion20ExtendedSellerTaxRepresentativeBeforeDeliveryTerms()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ApplicableTradeDeliveryTermsCode = TradeDeliveryTermCodes.FCA;
        desc.SellerTaxRepresentative = new Party
        {
            Name = "Steuervertreter GmbH",
            Street = "Hauptstraße 1",
            Postcode = "80333",
            City = "München",
            Country = CountryCodes.DE
        };
        desc.AddSellerTaxRepresentativeTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);

        var doc = _save(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, Profile.Extended);

        var loaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual(TradeDeliveryTermCodes.FCA, loaded.ApplicableTradeDeliveryTermsCode);
        Assert.AreEqual("Steuervertreter GmbH", loaded.SellerTaxRepresentative?.Name);
    } // !TestVersion20ExtendedSellerTaxRepresentativeBeforeDeliveryTerms()


    [TestMethod]
    [DataRow(Profile.Basic, false)]
    [DataRow(Profile.Comfort, true)]
    [DataRow(Profile.Extended, true)]
    public void TestVersion20ShipToTradeParty(Profile profile, bool expected)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ShipTo = new Party
        {
            ID = new GlobalID(null, "SHIP-1"),
            Name = "Lager Süd",
            ContactName = "Max Mustermann",
            Street = "Münchnerstr. 55",
            Postcode = "83022",
            City = "Rosenheim",
            Country = CountryCodes.DE
        };

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        if (profile != Profile.Basic)
        {
            _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);
        }

        var nsmgr = _createNamespaceManager(doc);
        Assert.AreEqual(expected, doc.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ShipToTradeParty", nsmgr) != null);

        var loaded = InvoiceDescriptor.Load(_toStream(doc));
        if (expected)
        {
            Assert.AreEqual("Lager Süd", loaded.ShipTo?.Name);
            Assert.AreEqual("Rosenheim", loaded.ShipTo?.City);
        }
        else
        {
            Assert.IsNull(loaded.ShipTo);
        }
    } // !TestVersion20ShipToTradeParty()


    [TestMethod]
    public void TestVersion20ExtendedGrossPriceOnlyWithChargeAmount()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var withoutGrossPrice = desc.GetTradeLineItems()[0];
        withoutGrossPrice.GrossUnitPrice = null;
        withoutGrossPrice.AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, "Rabatt");
        var withGrossPrice = desc.GetTradeLineItems()[1];
        withGrossPrice.GrossUnitPrice = 6m;
        withGrossPrice.AddTradeAllowance(CurrencyCodes.EUR, 6m, 0.5m, "Rabatt");

        var doc = _save(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, Profile.Extended);

        var nsmgr = _createNamespaceManager(doc);
        var lines = doc.SelectNodes("//ram:IncludedSupplyChainTradeLineItem", nsmgr)!;
        Assert.IsNull(lines[0]!.SelectSingleNode(".//ram:GrossPriceProductTradePrice", nsmgr));
        Assert.AreEqual("6.00", lines[1]!.SelectSingleNode(".//ram:GrossPriceProductTradePrice/ram:ChargeAmount", nsmgr)?.InnerText);
        Assert.IsNotNull(lines[1]!.SelectSingleNode(".//ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge", nsmgr));
    } // !TestVersion20ExtendedGrossPriceOnlyWithChargeAmount()


    [TestMethod]
    public void TestVersion1HeaderAdditionalReferencedDocumentOrder()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddAdditionalReferencedDocument("ADD-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, new DateTime(2018, 3, 2, 0, 0, 0, DateTimeKind.Unspecified), referenceTypeCode: ReferenceTypeCodes.AAB);

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Comfort);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Comfort);

        var nsmgr = _createNamespaceManager(doc);
        var node = doc.SelectSingleNode("//ram:ApplicableSupplyChainTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        Assert.IsNotNull(node);
        CollectionAssert.AreEqual(new[] { "IssueDateTime", "TypeCode", "ID", "ReferenceTypeCode" }, node.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToArray());
        Assert.AreEqual("ADD-1", node.SelectSingleNode("ram:ID", nsmgr)?.InnerText);
    } // !TestVersion1HeaderAdditionalReferencedDocumentOrder()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1PaymentReferenceFirst(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.PaymentReference = "Verwendungszweck 471102";

        var doc = _save(desc, ZUGFeRDVersion.Version1, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, profile);

        var nsmgr = _createNamespaceManager(doc);
        var settlement = doc.SelectSingleNode("//ram:ApplicableSupplyChainTradeSettlement", nsmgr);
        Assert.IsNotNull(settlement);
        Assert.AreEqual("PaymentReference", settlement.ChildNodes.OfType<XmlElement>().First().LocalName);

        var loaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual("Verwendungszweck 471102", loaded.PaymentReference);
    } // !TestVersion1PaymentReferenceFirst()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1LineAllowanceCalculationPercentWithoutCurrency(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradeLineItems()[0].AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, 10m, "Rabatt");

        var doc = _save(desc, ZUGFeRDVersion.Version1, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, profile);

        var nsmgr = _createNamespaceManager(doc);
        var node = doc.SelectSingleNode("//ram:GrossPriceProductTradePrice/ram:AppliedTradeAllowanceCharge/ram:CalculationPercent", nsmgr) as XmlElement;
        Assert.IsNotNull(node);
        Assert.AreEqual("10.00", node.InnerText);
        Assert.IsFalse(node.HasAttribute("currencyID"));

        var loaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].GetTradeAllowanceCharges()[0].ChargePercentage);
    } // !TestVersion1LineAllowanceCalculationPercentWithoutCurrency()


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TestVersion1ExtendedWithoutDirectDebitMandateID(bool withPaymentTerms)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "MANDATE1");
        if (!withPaymentTerms)
        {
            desc.ClearTradePaymentTerms();
        }

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Extended);

        var nsmgr = _createNamespaceManager(doc);
        Assert.IsNull(doc.SelectSingleNode("//ram:DirectDebitMandateID", nsmgr));
        Assert.AreEqual(withPaymentTerms ? 1 : 0, doc.SelectNodes("//ram:SpecifiedTradePaymentTerms", nsmgr)!.Count);

        // the mandate is still carried in the payment means
        var idNode = doc.SelectSingleNode("//ram:SpecifiedTradeSettlementPaymentMeans/ram:ID", nsmgr) as XmlElement;
        Assert.IsNotNull(idNode);
        Assert.AreEqual("MANDATE1", idNode.InnerText);
        Assert.AreEqual("DE98ZZZ09999999999", idNode.GetAttribute("schemeAgencyID"));
    } // !TestVersion1ExtendedWithoutDirectDebitMandateID()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20EmptyApplicableHeaderTradeDeliveryIsWritten(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ActualDeliveryDate = null;
        desc.ShipTo = null;
        desc.DeliveryNoteReferencedDocument = null;

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var nsmgr = _createNamespaceManager(doc);
        var deliveryNode = doc.SelectSingleNode("/rsm:CrossIndustryInvoice/rsm:SupplyChainTradeTransaction/ram:ApplicableHeaderTradeDelivery", nsmgr);
        Assert.IsNotNull(deliveryNode);
        Assert.AreEqual("ApplicableHeaderTradeAgreement", deliveryNode.PreviousSibling?.LocalName);
        Assert.AreEqual("ApplicableHeaderTradeSettlement", deliveryNode.NextSibling?.LocalName);
    } // !TestVersion20EmptyApplicableHeaderTradeDeliveryIsWritten()


    [TestMethod]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1EmptyApplicableSupplyChainTradeDeliveryIsWritten(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ActualDeliveryDate = null;
        desc.ShipTo = null;
        desc.DeliveryNoteReferencedDocument = null;

        var doc = _save(desc, ZUGFeRDVersion.Version1, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, profile);

        var nsmgr = _createNamespaceManager(doc);
        var deliveryNode = doc.SelectSingleNode("/rsm:CrossIndustryDocument/rsm:SpecifiedSupplyChainTradeTransaction/ram:ApplicableSupplyChainTradeDelivery", nsmgr);
        Assert.IsNotNull(deliveryNode);
        Assert.AreEqual("ApplicableSupplyChainTradeAgreement", deliveryNode.PreviousSibling?.LocalName);
        Assert.AreEqual("ApplicableSupplyChainTradeSettlement", deliveryNode.NextSibling?.LocalName);
    } // !TestVersion1EmptyApplicableSupplyChainTradeDeliveryIsWritten()


    private static MemoryStream _toStream(XmlDocument doc)
    {
        var stream = new MemoryStream();
        doc.Save(stream);
        stream.Position = 0;
        return stream;
    } // !_toStream()


    private static XmlDocument _save(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, version, profile);
        stream.Position = 0;
        var doc = new XmlDocument();
        doc.Load(stream);
        return doc;
    } // !_save()


    private static XmlNamespaceManager _createNamespaceManager(XmlDocument doc)
    {
        var nsmgr = new XmlNamespaceManager(doc.NameTable);
        foreach (var prefix in new[] { "rsm", "ram", "udt", "qdt" })
        {
            var ns = doc.DocumentElement!.GetNamespaceOfPrefix(prefix);
            if (!string.IsNullOrEmpty(ns))
            {
                nsmgr.AddNamespace(prefix, ns);
            }
        }
        return nsmgr;
    } // !_createNamespaceManager()


    private static void _assertSchemaValid(XmlDocument doc, ZUGFeRDVersion version, Profile profile)
    {
        string schemaPath = version switch
        {
            ZUGFeRDVersion.Version1 => @"..\..\..\..\..\documentation\zugferd10\Schema\ZUGFeRD1p0.xsd",
            ZUGFeRDVersion.Version20 when profile == Profile.Extended => @"..\..\..\..\..\documentation\zugferd20\Schema\EXTENDED\zugferd2p0_extended.xsd",
            ZUGFeRDVersion.Version20 when profile == Profile.Comfort => @"..\..\..\..\..\documentation\zugferd20\Schema\EN16931\zugferd2p0_en16931.xsd",
            _ => throw new NotSupportedException($"No schema for {version}")
        };

        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(schemaPath));
        doc.Schemas = schemas;

        var errors = new List<string>();
        doc.Validate((_, args) => errors.Add($"{args.Severity}: {args.Message}"));
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    } // !_assertSchemaValid()
}
