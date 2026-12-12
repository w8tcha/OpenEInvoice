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

namespace OpenEInvoice.Test
{
    [TestClass]
    public class ReviewFixUBLWriterTests : TestBase
    {
        private static XmlDocument _SaveAsUBL(InvoiceDescriptor desc, out XmlNamespaceManager nsmgr)
        {
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var doc = new XmlDocument();
            doc.Load(ms);
            nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
            return doc;
        } // !_SaveAsUBL()


        [TestMethod]
        public void TestAddressLineIsWrittenDirectlyBeforeCountry()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Seller.AddressLine3 = "Building 7";
            desc.Seller.CountrySubdivisionName = "Bayern";

            var doc = _SaveAsUBL(desc, out var nsmgr);

            var address = doc.SelectSingleNode("//cac:AccountingSupplierParty/cac:Party/cac:PostalAddress", nsmgr);
            Assert.IsNotNull(address);

            var childNames = address.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.AreSequenceEqual(["StreetName", "CityName", "PostalZone", "CountrySubentity", "AddressLine", "Country"
            ], childNames);
            Assert.AreEqual("Building 7", address.SelectSingleNode("cac:AddressLine/cbc:Line", nsmgr)?.InnerText);
        } // !TestAddressLineIsWrittenDirectlyBeforeCountry()


        [TestMethod]
        public void TestCreditNoteWritesProjectReferenceAsAdditionalDocumentReference()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Type = InvoiceType.CreditNote;
            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject() { ID = "P1", Name = "Project 1" };

            var doc = _SaveAsUBL(desc, out var nsmgr);

            Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
            Assert.IsNull(doc.SelectSingleNode("//cac:ProjectReference", nsmgr));
            var references = doc.SelectNodes("/*/cac:AdditionalDocumentReference[cbc:DocumentTypeCode='50']", nsmgr)!;
            Assert.AreEqual(1, references.Count);
            Assert.AreEqual("P1", references[0]!.SelectSingleNode("cbc:ID", nsmgr)?.InnerText);

            // must be placed before the seller party (CreditNote sequence)
            var names = doc.DocumentElement.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.IsLessThan(names.IndexOf("AccountingSupplierParty"), names.LastIndexOf("AdditionalDocumentReference"));
        } // !TestCreditNoteWritesProjectReferenceAsAdditionalDocumentReference()


        [TestMethod]
        public void TestCreditNoteProjectReferenceIsNotDuplicated()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Type = InvoiceType.CreditNote;
            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject() { ID = "P1", Name = "Project 1" };
            desc.AddAdditionalReferencedDocument("P1", AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse);

            var doc = _SaveAsUBL(desc, out var nsmgr);

            Assert.AreEqual(1, doc.SelectNodes("/*/cac:AdditionalDocumentReference[cbc:DocumentTypeCode='50']", nsmgr)!.Count);
        } // !TestCreditNoteProjectReferenceIsNotDuplicated()


        [TestMethod]
        public void TestInvoiceStillWritesProjectReference()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject() { ID = "P1", Name = "Project 1" };

            var doc = _SaveAsUBL(desc, out var nsmgr);

            Assert.AreEqual("P1", doc.SelectSingleNode("/*/cac:ProjectReference/cbc:ID", nsmgr)?.InnerText);
            Assert.IsNull(doc.SelectSingleNode("/*/cac:AdditionalDocumentReference[cbc:DocumentTypeCode='50']", nsmgr));
        } // !TestInvoiceStillWritesProjectReference()


        [TestMethod]
        public void TestCategoryONoPercentOnLinesAndAllowanceCharges()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.Clear();
            desc.Taxes.Clear();
            desc.AddTradeLineItem(name: "Not taxable item",
                unitCode: QuantityCodes.H87,
                netUnitPrice: 10m,
                billedQuantity: 1m,
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.O,
                taxPercent: 0m);
            desc.AddTradeAllowance(null, CurrencyCodes.EUR, 1m, null, "Discount", TaxTypes.VAT, TaxCategoryCodes.O, 0m);
            desc.AddApplicableTradeTax(basisAmount: 9m, percent: 0m, taxAmount: 0m, typeCode: TaxTypes.VAT, categoryCode: TaxCategoryCodes.O);

            var doc = _SaveAsUBL(desc, out var nsmgr);

            var lineTaxCategory = doc.SelectSingleNode("//cac:InvoiceLine/cac:Item/cac:ClassifiedTaxCategory", nsmgr);
            Assert.IsNotNull(lineTaxCategory);
            Assert.AreEqual("O", lineTaxCategory.SelectSingleNode("cbc:ID", nsmgr)?.InnerText);
            Assert.IsNull(lineTaxCategory.SelectSingleNode("cbc:Percent", nsmgr), "BR-O-05");

            var allowanceTaxCategory = doc.SelectSingleNode("/*/cac:AllowanceCharge/cac:TaxCategory", nsmgr);
            Assert.IsNotNull(allowanceTaxCategory);
            Assert.AreEqual("O", allowanceTaxCategory.SelectSingleNode("cbc:ID", nsmgr)?.InnerText);
            Assert.IsNull(allowanceTaxCategory.SelectSingleNode("cbc:Percent", nsmgr), "BR-O-06");

            // other categories still carry the rate
            var standard = InvoiceProvider.CreateInvoice();
            var standardDoc = _SaveAsUBL(standard, out nsmgr);
            Assert.IsNotNull(standardDoc.SelectSingleNode("//cac:InvoiceLine/cac:Item/cac:ClassifiedTaxCategory/cbc:Percent", nsmgr));
        } // !TestCategoryONoPercentOnLinesAndAllowanceCharges()


        [TestMethod]
        public void TestDebitorAccountWithoutPaymentMeansDoesNotThrow()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.PaymentMeans = null;
            desc.AddDebitorFinancialAccount("DE02120300000000202051", "BYLADEM1001");

            var doc = _SaveAsUBL(desc, out var nsmgr);

            var mandate = doc.SelectSingleNode("//cac:PaymentMeans/cac:PaymentMandate", nsmgr);
            Assert.IsNotNull(mandate);
            Assert.IsNull(mandate.SelectSingleNode("cbc:ID", nsmgr));
            Assert.AreEqual("DE02120300000000202051", mandate.SelectSingleNode("cac:PayerFinancialAccount/cbc:ID", nsmgr)?.InnerText);
        } // !TestDebitorAccountWithoutPaymentMeansDoesNotThrow()


        [TestMethod]
        public void TestExternalDocumentLocationIsWrittenAndRead()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.AdditionalReferencedDocuments.Clear();
            desc.AddAdditionalReferencedDocument("LINK-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, name: "Timesheet", uriID: "https://example.com/timesheet.pdf");
            desc.AddAdditionalReferencedDocument("BOTH-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, attachmentBinaryObject:
                [1, 2, 3], filename: "data.pdf", uriID: "https://example.com/data.pdf");

            var doc = _SaveAsUBL(desc, out var nsmgr);

            // BT-124 follows BT-125 within cac:Attachment
            var linkOnly = doc.SelectSingleNode("//cac:AdditionalDocumentReference[cbc:ID='LINK-1']/cac:Attachment", nsmgr);
            Assert.IsNotNull(linkOnly);
            Assert.IsNull(linkOnly.SelectSingleNode("cbc:EmbeddedDocumentBinaryObject", nsmgr));
            Assert.AreEqual("https://example.com/timesheet.pdf", linkOnly.SelectSingleNode("cac:ExternalReference/cbc:URI", nsmgr)?.InnerText);
            var both = doc.SelectSingleNode("//cac:AdditionalDocumentReference[cbc:ID='BOTH-1']/cac:Attachment", nsmgr);
            Assert.AreEqual("cbc:EmbeddedDocumentBinaryObject,cac:ExternalReference", string.Join(",", both!.ChildNodes.Cast<XmlNode>().Select(n => n.Name)));

            var ms = new MemoryStream();
            doc.Save(ms);
            ms.Position = 0;
            var loaded = InvoiceDescriptor.Load(ms);
            var linkDocument = loaded.AdditionalReferencedDocuments.Single(d => d.ID == "LINK-1");
            Assert.AreEqual("https://example.com/timesheet.pdf", linkDocument.URIID);
            Assert.IsNull(linkDocument.AttachmentBinaryObject);
            var bothDocument = loaded.AdditionalReferencedDocuments.Single(d => d.ID == "BOTH-1");
            Assert.AreEqual("https://example.com/data.pdf", bothDocument.URIID);
            Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, bothDocument.AttachmentBinaryObject);
        } // !TestExternalDocumentLocationIsWrittenAndRead()
    }
}
