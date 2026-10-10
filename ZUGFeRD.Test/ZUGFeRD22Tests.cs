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
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace s2industries.ZUGFeRD.Test
{
    [TestClass]
    public class ZUGFeRD22Tests : TestBase
    {
        private readonly InvoiceProvider _InvoiceProvider = new();

        [TestMethod]
        [DataRow(Profile.Minimum, false)]
        [DataRow(Profile.BasicWL, false)]
        [DataRow(Profile.Basic, false)]
        [DataRow(Profile.Comfort, true)]
        [DataRow(Profile.Extended, true)]
        [DataRow(Profile.XRechnung1, true)]
        [DataRow(Profile.XRechnung, true)]
        public void TestReceivingAdviceReferencedDocumentProfileBoundaries(Profile profile, bool expected)
        {
            var descriptor = _InvoiceProvider.CreateInvoice();
            descriptor.SetReceivingAdviceReferencedDocument("RECEIPT-23", new DateTime(2026, 8, 15));

            using var stream = new MemoryStream();
            descriptor.Save(stream, ZUGFeRDVersion.Version23, profile);
            stream.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(stream);
            Assert.AreEqual(expected, loadedInvoice.ReceivingAdviceReferencedDocument != null);
            if (expected)
            {
                var expectedDate = profile == Profile.Extended ? new DateTime(2026, 8, 15) : (DateTime?)null;
                var receivingAdvice = loadedInvoice.ReceivingAdviceReferencedDocument;
                Assert.IsNotNull(receivingAdvice);
                Assert.AreEqual("RECEIPT-23", receivingAdvice.ID);
                Assert.AreEqual(expectedDate, receivingAdvice.IssueDateTime);
            }
        } // !TestReceivingAdviceReferencedDocumentProfileBoundaries()


        [TestMethod]
        public void TestReceivingAdviceReferencedDocumentOrder()
        {
            var descriptor = _InvoiceProvider.CreateInvoice();
            descriptor.SetDespatchAdviceReferencedDocument("DESPATCH-23");
            descriptor.SetReceivingAdviceReferencedDocument("RECEIPT-23");
            descriptor.SetDeliveryNoteReferenceDocument("DELIVERY-23");

            using var stream = new MemoryStream();
            descriptor.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended);
            stream.Position = 0;

            var document = new XmlDocument();
            document.Load(stream);
            var namespaceManager = new XmlNamespaceManager(document.NameTable);
            namespaceManager.AddNamespace("ram", document.DocumentElement.GetNamespaceOfPrefix("ram"));
            var despatchAdviceNode = document.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:DespatchAdviceReferencedDocument", namespaceManager);
            var receivingAdviceNode = document.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:ReceivingAdviceReferencedDocument", namespaceManager);
            var deliveryNoteNode = document.SelectSingleNode("//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument", namespaceManager);

            Assert.IsNotNull(despatchAdviceNode);
            Assert.IsNotNull(receivingAdviceNode);
            Assert.IsNotNull(deliveryNoteNode);
            Assert.IsNotNull(receivingAdviceNode.ParentNode);
            var deliveryChildren = receivingAdviceNode.ParentNode.ChildNodes.Cast<XmlNode>().ToList();
            Assert.IsLessThan(deliveryChildren.IndexOf(receivingAdviceNode), deliveryChildren.IndexOf(despatchAdviceNode));
            Assert.IsLessThan(deliveryChildren.IndexOf(deliveryNoteNode), deliveryChildren.IndexOf(receivingAdviceNode));
        } // !TestReceivingAdviceReferencedDocumentOrder()




        [TestMethod]
        public void TestComment()
        {
            var desc = new InvoiceProvider().CreateInvoice();
            desc.TradeLineItems.Clear();
            desc.AddTradeLineItem(
                name: "Trennblätter A4",
                billedQuantity: 1m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 9.9m,
                lineTotalAmount: 9.9m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            desc.AddTradeLineCommentItem(comment: "Dies ist ein Kommentar", name: "Note");

            desc.Taxes.Clear();
            desc.AddApplicableTradeTax(9.9m, 19, 9.9m * 0.19m, TaxTypes.VAT, TaxCategoryCodes.S);

            desc.LineTotalAmount = 9.9m;
            desc.TaxBasisAmount = 9.9m;
            desc.TaxTotalAmount = 9.9m * 0.19m;
            desc.GrandTotalAmount = 9.9m * 1.19m;
            desc.DuePayableAmount = 9.9m * 1.19m;
        }



        [TestMethod]
        public void TestLineStatusCode()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            desc.TradeLineItems.Clear();

            desc.AddTradeLineItem(
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 9.9m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT)
            .SetLineStatus(LineStatusCodes.New, LineStatusReasonCodes.DETAIL);

            desc.AddTradeLineItem(
                name: "Joghurt Banane",
                billedQuantity: 50m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 5.5m,
                grossUnitPrice: 5.5m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 7.0m,
                taxType: TaxTypes.VAT);

            desc.AddTradeLineItem(
                name: "Abschlagsrechnung vom 01.01.2024",
                billedQuantity: -1m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: 500,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT)
            .SetLineStatus(LineStatusCodes.DocumentationClaim, LineStatusReasonCodes.INFORMATION);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.HasCount(3, loadedInvoice.TradeLineItems);
            Assert.AreEqual(LineStatusCodes.New, loadedInvoice.TradeLineItems[0].AssociatedDocument.LineStatusCode);
            Assert.AreEqual(LineStatusReasonCodes.DETAIL, loadedInvoice.TradeLineItems[0].AssociatedDocument.LineStatusReasonCode);
            Assert.IsNull(loadedInvoice.TradeLineItems[1].AssociatedDocument.LineStatusCode);
            Assert.IsNull(loadedInvoice.TradeLineItems[1].AssociatedDocument.LineStatusReasonCode);
            Assert.AreEqual(LineStatusCodes.DocumentationClaim, loadedInvoice.TradeLineItems[2].AssociatedDocument.LineStatusCode);
            Assert.AreEqual(LineStatusReasonCodes.INFORMATION, loadedInvoice.TradeLineItems[2].AssociatedDocument.LineStatusReasonCode);
        } // !TestLineStatusCode()


        [TestMethod]
        public void TestTotalAllowanceChargeAmountWriterProfiles()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems[0].TotalAllowanceChargeAmount = 12.5m;

            using MemoryStream extendedStream = new();
            desc.Save(extendedStream, ZUGFeRDVersion.Version23, Profile.Extended);
            extendedStream.Position = 0;

            XmlDocument extendedDocument = new();
            extendedDocument.Load(extendedStream);
            XmlNamespaceManager extendedNamespaceManager = new(extendedDocument.NameTable);
            extendedNamespaceManager.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            var extendedAmountNode = extendedDocument.SelectSingleNode("//ram:SpecifiedTradeSettlementLineMonetarySummation/ram:TotalAllowanceChargeAmount", extendedNamespaceManager);

            Assert.IsNotNull(extendedAmountNode);
            Assert.AreEqual("12.50", extendedAmountNode.InnerText);

            using MemoryStream comfortStream = new();
            desc.Save(comfortStream, ZUGFeRDVersion.Version23, Profile.Comfort);
            comfortStream.Position = 0;

            XmlDocument comfortDocument = new();
            comfortDocument.Load(comfortStream);
            XmlNamespaceManager comfortNamespaceManager = new(comfortDocument.NameTable);
            comfortNamespaceManager.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            var comfortAmountNode = comfortDocument.SelectSingleNode("//ram:SpecifiedTradeSettlementLineMonetarySummation/ram:TotalAllowanceChargeAmount", comfortNamespaceManager);

            Assert.IsNull(comfortAmountNode);
        } // !TestTotalAllowanceChargeAmountWriterProfiles()


        [TestMethod]
        public void TestTotalAllowanceChargeAmountReader()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            using MemoryStream invoiceStream = new();
            desc.Save(invoiceStream, ZUGFeRDVersion.Version23, Profile.Extended);
            invoiceStream.Position = 0;

            XmlDocument invoiceDocument = new();
            invoiceDocument.Load(invoiceStream);
            const string ramNamespace = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
            XmlNamespaceManager namespaceManager = new(invoiceDocument.NameTable);
            namespaceManager.AddNamespace("ram", ramNamespace);
            var monetarySummationNode = invoiceDocument.SelectSingleNode("//ram:SpecifiedTradeSettlementLineMonetarySummation", namespaceManager);
            Assert.IsNotNull(monetarySummationNode);

            var totalAllowanceChargeAmountElement = invoiceDocument.CreateElement("ram", "TotalAllowanceChargeAmount", ramNamespace);
            totalAllowanceChargeAmountElement.InnerText = "12.50";
            monetarySummationNode.AppendChild(totalAllowanceChargeAmountElement);

            using MemoryStream modifiedInvoiceStream = new();
            invoiceDocument.Save(modifiedInvoiceStream);
            modifiedInvoiceStream.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(modifiedInvoiceStream);
            Assert.AreEqual(12.5m, loadedInvoice.TradeLineItems[0].TotalAllowanceChargeAmount);
        } // !TestTotalAllowanceChargeAmountReader()


        [TestMethod]
        public void TestAdvancePayment()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var advancePayment = desc.AddAdvancePayment(2975m, new DateTime(2025, 6, 7));
            advancePayment.AddIncludedTradeTax(new Tax
            {
                TaxAmount = 1900m,
                TypeCode = TaxTypes.VAT,
                CategoryCode = TaxCategoryCodes.S,
                Percent = 19m
            });
            advancePayment.SetInvoiceReferencedDocument("R202506-01", new DateTime(2025, 6, 1), InvoiceType.PartialInvoice);

            using var stream = new MemoryStream();
            desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended);
            stream.Seek(0, SeekOrigin.Begin);

            var document = new XmlDocument();
            document.Load(stream);
            var namespaceManager = new XmlNamespaceManager(document.NameTable);
            namespaceManager.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            namespaceManager.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");

            var advancePaymentNode = document.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedAdvancePayment", namespaceManager);
            Assert.IsNotNull(advancePaymentNode);
            Assert.AreEqual("2975.00", advancePaymentNode.SelectSingleNode("./ram:PaidAmount", namespaceManager)?.InnerText);
            Assert.AreEqual("20250607", advancePaymentNode.SelectSingleNode("./ram:FormattedReceivedDateTime/qdt:DateTimeString", namespaceManager)?.InnerText);
            Assert.AreEqual("102", advancePaymentNode.SelectSingleNode("./ram:FormattedReceivedDateTime/qdt:DateTimeString", namespaceManager)?.Attributes?["format"]?.Value);
            Assert.AreEqual("1900.00", advancePaymentNode.SelectSingleNode("./ram:IncludedTradeTax/ram:CalculatedAmount", namespaceManager)?.InnerText);
            Assert.AreEqual("VAT", advancePaymentNode.SelectSingleNode("./ram:IncludedTradeTax/ram:TypeCode", namespaceManager)?.InnerText);
            Assert.AreEqual("S", advancePaymentNode.SelectSingleNode("./ram:IncludedTradeTax/ram:CategoryCode", namespaceManager)?.InnerText);
            Assert.AreEqual("19.00", advancePaymentNode.SelectSingleNode("./ram:IncludedTradeTax/ram:RateApplicablePercent", namespaceManager)?.InnerText);
            Assert.AreEqual("R202506-01", advancePaymentNode.SelectSingleNode("./ram:InvoiceSpecifiedReferencedDocument/ram:IssuerAssignedID", namespaceManager)?.InnerText);
            Assert.AreEqual("326", advancePaymentNode.SelectSingleNode("./ram:InvoiceSpecifiedReferencedDocument/ram:TypeCode", namespaceManager)?.InnerText);
            Assert.AreEqual("20250601", advancePaymentNode.SelectSingleNode("./ram:InvoiceSpecifiedReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", namespaceManager)?.InnerText);

            var schemaPath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\documentation\zugferd23de\Schema\4. Factur-X_1.07.2_EXTENDED\Factur-X_1.07.2_EXTENDED.xsd");
            var schemas = new XmlSchemaSet
            {
                XmlResolver = new XmlUrlResolver()
            };
            schemas.Add(null, schemaPath);
            document.Schemas.Add(schemas);
            var validationErrors = new List<string>();
            document.Validate((sender, args) => validationErrors.Add(args.Message));
            Assert.IsEmpty(validationErrors, string.Join(Environment.NewLine, validationErrors));

            stream.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(stream);
            Assert.HasCount(1, loadedInvoice.AdvancePayments);
            var loadedAdvancePayment = loadedInvoice.AdvancePayments[0];
            Assert.AreEqual(2975m, loadedAdvancePayment.PaidAmount);
            Assert.AreEqual(new DateTime(2025, 6, 7), loadedAdvancePayment.FormattedReceivedDateTime);
            Assert.HasCount(1, loadedAdvancePayment.IncludedTradeTaxes);
            Assert.AreEqual(1900m, loadedAdvancePayment.IncludedTradeTaxes[0].TaxAmount);
            Assert.AreEqual(TaxTypes.VAT, loadedAdvancePayment.IncludedTradeTaxes[0].TypeCode);
            Assert.AreEqual(TaxCategoryCodes.S, loadedAdvancePayment.IncludedTradeTaxes[0].CategoryCode);
            Assert.AreEqual(19m, loadedAdvancePayment.IncludedTradeTaxes[0].Percent);
            Assert.IsNotNull(loadedAdvancePayment.InvoiceSpecifiedReferencedDocument);
            Assert.AreEqual("R202506-01", loadedAdvancePayment.InvoiceSpecifiedReferencedDocument.ID);
            Assert.AreEqual(InvoiceType.PartialInvoice, loadedAdvancePayment.InvoiceSpecifiedReferencedDocument.TypeCode);
            Assert.AreEqual(new DateTime(2025, 6, 1), loadedAdvancePayment.InvoiceSpecifiedReferencedDocument.IssueDateTime);
        } // !TestAdvancePayment()


        [TestMethod]
        public void TestAdvancePaymentRequiresIncludedTradeTax()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.AddAdvancePayment(2975m, new DateTime(2025, 6, 7));

            using var stream = new MemoryStream();
            var exception = Assert.ThrowsExactly<MissingDataException>(
                () => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended));

            Assert.Contains("included trade tax", exception.Message);
        } // !TestAdvancePaymentRequiresIncludedTradeTax()


        [TestMethod]
        public void TestAdvancePaymentReaderRejectsMissingMandatoryData()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var advancePayment = desc.AddAdvancePayment(2975m, new DateTime(2025, 6, 7));
            advancePayment.AddIncludedTradeTax(new Tax
            {
                TaxAmount = 1900m,
                TypeCode = TaxTypes.VAT,
                CategoryCode = TaxCategoryCodes.S,
                Percent = 19m
            });
            advancePayment.SetInvoiceReferencedDocument("R202506-01", new DateTime(2025, 6, 1));

            using var stream = new MemoryStream();
            desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended);
            stream.Seek(0, SeekOrigin.Begin);

            var document = new XmlDocument();
            document.Load(stream);
            var namespaceManager = new XmlNamespaceManager(document.NameTable);
            namespaceManager.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");

            var missingTaxAmountDocument = (XmlDocument)document.CloneNode(true);
            var taxAmountNode = missingTaxAmountDocument.SelectSingleNode("//ram:SpecifiedAdvancePayment/ram:IncludedTradeTax/ram:CalculatedAmount", namespaceManager);
            Assert.IsNotNull(taxAmountNode?.ParentNode);
            taxAmountNode!.ParentNode!.RemoveChild(taxAmountNode);
            var taxException = Assert.ThrowsExactly<MissingDataException>(() => LoadInvoice(missingTaxAmountDocument));
            Assert.Contains("tax amount", taxException.Message);

            var missingReferenceIdDocument = (XmlDocument)document.CloneNode(true);
            var referenceIdNode = missingReferenceIdDocument.SelectSingleNode("//ram:SpecifiedAdvancePayment/ram:InvoiceSpecifiedReferencedDocument/ram:IssuerAssignedID", namespaceManager);
            Assert.IsNotNull(referenceIdNode?.ParentNode);
            referenceIdNode!.ParentNode!.RemoveChild(referenceIdNode);
            var referenceException = Assert.ThrowsExactly<MissingDataException>(() => LoadInvoice(missingReferenceIdDocument));
            Assert.Contains("reference ID", referenceException.Message);

            static void LoadInvoice(XmlDocument invoiceDocument)
            {
                using var invalidStream = new MemoryStream();
                invoiceDocument.Save(invalidStream);
                invalidStream.Seek(0, SeekOrigin.Begin);
                InvoiceDescriptor.Load(invalidStream);
            }
        } // !TestAdvancePaymentReaderRejectsMissingMandatoryData()


        [TestMethod]
        public void TestAdvancePaymentIsNotWrittenOutsideExtendedProfile()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var advancePayment = desc.AddAdvancePayment(2975m, new DateTime(2025, 6, 7));
            advancePayment.AddIncludedTradeTax(new Tax
            {
                TaxAmount = 1900m,
                TypeCode = TaxTypes.VAT,
                CategoryCode = TaxCategoryCodes.S,
                Percent = 19m
            });

            using var stream = new MemoryStream();
            desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort);
            stream.Seek(0, SeekOrigin.Begin);

            var document = new XmlDocument();
            document.Load(stream);
            var namespaceManager = new XmlNamespaceManager(document.NameTable);
            namespaceManager.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");

            Assert.IsNull(document.SelectSingleNode("//ram:SpecifiedAdvancePayment", namespaceManager));
        } // !TestAdvancePaymentIsNotWrittenOutsideExtendedProfile()


        [TestMethod]
        public void TestExtendedInvoiceWithIncludedItems()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            desc.TradeLineItems.Clear();

            desc.AddTradeLineItem(
                lineID: "1",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 9.9m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT)
            .AddIncludedReferencedProduct("Test", 1, QuantityCodes.C62)
            .AddIncludedReferencedProduct("Test2");

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.TradeLineItems);
            Assert.HasCount(2, loadedInvoice.TradeLineItems[0].IncludedReferencedProducts);
            Assert.AreEqual("Test", loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[0].Name);
            Assert.AreEqual(1, loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[0].UnitQuantity);
            Assert.AreEqual(QuantityCodes.C62, loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[0].UnitCode);
            Assert.AreEqual("Test2", loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[1].Name);
            Assert.IsFalse(loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[1].UnitQuantity.HasValue);
            Assert.IsNull(loadedInvoice.TradeLineItems[0].IncludedReferencedProducts[1].UnitCode);
        } // !TestExtendedInvoiceWithIncludedItems()


        /// <summary>
        /// Roundtrip test for TradeLineItem product identification fields added in PR #863:
        /// IndustryAssignedID, ModelID, BatchID, BrandName, ModelName
        /// These fields are Extended profile only (CII 2.3).
        /// </summary>
        [TestMethod]
        public void TestTradeLineItemProductFieldsRoundtrip()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            desc.TradeLineItems.Clear();

            var lineItem = desc.AddTradeLineItem(
                lineID: "1",
                name: "Test Product",
                billedQuantity: 10m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 5.0m,
                grossUnitPrice: 5.0m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            lineItem.SellerAssignedID = "SELLER-001";
            lineItem.BuyerAssignedID = "BUYER-001";
            lineItem.IndustryAssignedID = "IND-12345";
            lineItem.ModelID = "MDL-67890";
            lineItem.BatchID = "BATCH-2025-001";
            lineItem.BrandName = "TestBrand";
            lineItem.ModelName = "TestModel Pro";

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.TradeLineItems);
            var loadedLineItem = loadedInvoice.TradeLineItems[0];
            Assert.AreEqual("Test Product", loadedLineItem.Name);
            Assert.AreEqual("SELLER-001", loadedLineItem.SellerAssignedID);
            Assert.AreEqual("BUYER-001", loadedLineItem.BuyerAssignedID);
            Assert.AreEqual("IND-12345", loadedLineItem.IndustryAssignedID);
            Assert.AreEqual("MDL-67890", loadedLineItem.ModelID);
            Assert.AreEqual("BATCH-2025-001", loadedLineItem.BatchID);
            Assert.AreEqual("TestBrand", loadedLineItem.BrandName);
            Assert.AreEqual("TestModel Pro", loadedLineItem.ModelName);
        } // !TestTradeLineItemProductFieldsRoundtrip()


        /// <summary>
        /// Roundtrip test for IncludedReferencedProduct fields added in PR #863:
        /// GlobalID, SellerAssignedID, BuyerAssignedID, IndustryAssignedID, Description
        /// </summary>
        [TestMethod]
        public void TestIncludedReferencedProductFieldsRoundtrip()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            desc.TradeLineItems.Clear();

            var lineItem = desc.AddTradeLineItem(
                lineID: "1",
                name: "Main Product",
                billedQuantity: 5m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 20.0m,
                grossUnitPrice: 20.0m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            // Add included product with all new fields set
            lineItem.IncludedReferencedProducts.Add(new IncludedReferencedProduct()
            {
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345999999"),
                SellerAssignedID = "SEL-REF-001",
                BuyerAssignedID = "BUY-REF-001",
                IndustryAssignedID = "IND-REF-001",
                Name = "Included Part A",
                Description = "Description of included part A",
                UnitQuantity = 2,
                UnitCode = QuantityCodes.C62
            });

            // Add a second included product with minimal fields
            lineItem.IncludedReferencedProducts.Add(new IncludedReferencedProduct()
            {
                Name = "Included Part B",
                Description = "Description of included part B"
            });

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.TradeLineItems);
            var loadedLineItem = loadedInvoice.TradeLineItems[0];
            Assert.HasCount(2, loadedLineItem.IncludedReferencedProducts);

            // Verify first included product (all fields)
            var product1 = loadedLineItem.IncludedReferencedProducts[0];
            Assert.AreEqual(GlobalIDSchemeIdentifiers.EAN, product1.GlobalID.SchemeID);
            Assert.AreEqual("4012345999999", product1.GlobalID.ID);
            Assert.AreEqual("SEL-REF-001", product1.SellerAssignedID);
            Assert.AreEqual("BUY-REF-001", product1.BuyerAssignedID);
            Assert.AreEqual("IND-REF-001", product1.IndustryAssignedID);
            Assert.AreEqual("Included Part A", product1.Name);
            Assert.AreEqual("Description of included part A", product1.Description);
            Assert.AreEqual(2m, product1.UnitQuantity);
            Assert.AreEqual(QuantityCodes.C62, product1.UnitCode);

            // Verify second included product (minimal fields)
            var product2 = loadedLineItem.IncludedReferencedProducts[1];
            Assert.AreEqual("Included Part B", product2.Name);
            Assert.AreEqual("Description of included part B", product2.Description);
            Assert.AreEqual("", product2.SellerAssignedID);
            Assert.AreEqual("", product2.BuyerAssignedID);
            Assert.AreEqual("", product2.IndustryAssignedID);
            Assert.IsFalse(product2.UnitQuantity.HasValue);
            Assert.IsNull(product2.UnitCode);
        } // !TestIncludedReferencedProductFieldsRoundtrip()


        [TestMethod]
        public void TestReferenceEReportingFacturXInvoice()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EREPORTING-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.EReporting, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("471102", desc.InvoiceNo);
            Assert.IsEmpty(desc.TradeLineItems);
            Assert.IsNull(desc.LineTotalAmount); // not present in file
            Assert.AreEqual(198.0m, desc.TaxBasisAmount);
            Assert.IsFalse(desc.IsTest); // not present in file
        } // !TestReferenceEReportingFacturXInvoice()


        [TestMethod]
        public void TestReferenceBasicFacturXInvoice()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_BASIC_Einfach-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.Basic, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("471102", desc.InvoiceNo);
            Assert.HasCount(1, desc.TradeLineItems);
            Assert.AreEqual(198.0m, desc.LineTotalAmount);
        } // !TestReferenceBasicFacturXInvoice()


        [TestMethod]
        public void TestStoringReferenceBasicFacturXInvoice()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_BASIC_Einfach-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var originalDesc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.Basic, originalDesc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, originalDesc.Type);
            Assert.AreEqual("471102", originalDesc.InvoiceNo);
            Assert.HasCount(1, originalDesc.TradeLineItems);
            Assert.IsTrue(originalDesc.TradeLineItems.TrueForAll(x => x.BillingPeriodStart == null));
            Assert.IsTrue(originalDesc.TradeLineItems.TrueForAll(x => x.BillingPeriodEnd == null));
            Assert.IsTrue(originalDesc.TradeLineItems.TrueForAll(x => x.ApplicableProductCharacteristics.Count == 0));
            Assert.AreEqual(198.0m, originalDesc.LineTotalAmount);
            Assert.AreEqual(37.62m, originalDesc.Taxes[0].TaxAmount);
            Assert.AreEqual(19.0m, originalDesc.Taxes[0].Percent);
            originalDesc.IsTest = false;

            Stream ms = new MemoryStream();
            originalDesc.Save(ms, ZUGFeRDVersion.Version23, Profile.Basic);
            originalDesc.Save(@"zugferd_2p1_BASIC_Einfach-factur-x_Result.xml", ZUGFeRDVersion.Version23);

            var desc = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(Profile.Basic, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("471102", desc.InvoiceNo);
            Assert.HasCount(1, desc.TradeLineItems);
            Assert.IsTrue(desc.TradeLineItems.TrueForAll(x => x.BillingPeriodStart == null));
            Assert.IsTrue(desc.TradeLineItems.TrueForAll(x => x.BillingPeriodEnd == null));
            Assert.IsTrue(desc.TradeLineItems.TrueForAll(x => x.ApplicableProductCharacteristics.Count == 0));
            Assert.AreEqual(198.0m, desc.LineTotalAmount);
            Assert.AreEqual(37.62m, desc.Taxes[0].TaxAmount);
            Assert.AreEqual(19.0m, desc.Taxes[0].Percent);
        } // !TestStoringReferenceBasicFacturXInvoice()


        [TestMethod]
        public void TestReferenceBasicWLInvoice()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_BASIC-WL_Einfach-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.BasicWL, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("471102", desc.InvoiceNo);
            Assert.IsEmpty(desc.TradeLineItems);
            Assert.AreEqual(624.90m, desc.LineTotalAmount);
        } // !TestReferenceBasicWLInvoice()


        [TestMethod]
        public void TestReferenceExtendedInvoice()
        {
            var path = @"..\..\..\..\documentation\zugferd240en\Examples\4. EXTENDED\EXTENDED_Warenrechnung\EXTENDED_Warenrechnung.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.Extended, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("R87654321012345", desc.InvoiceNo);
            Assert.HasCount(6, desc.TradeLineItems);
            Assert.AreEqual(457.20m, desc.LineTotalAmount);

            IList<TradeAllowance> tradeAllowances = desc.GetTradeAllowances();
            foreach (var allowance in tradeAllowances)
            {
                Assert.AreEqual(TaxTypes.VAT, allowance.Tax.TypeCode);
                Assert.AreEqual(TaxCategoryCodes.S, allowance.Tax.CategoryCode);
            }

            Assert.HasCount(4, tradeAllowances);
            Assert.AreEqual(19m, tradeAllowances[0].Tax.Percent);
            Assert.AreEqual(7m, tradeAllowances[1].Tax.Percent);
            Assert.AreEqual(19m, tradeAllowances[2].Tax.Percent);
            Assert.AreEqual(7m, tradeAllowances[3].Tax.Percent);

            Assert.HasCount(1, desc.GetLogisticsServiceCharges());
            Assert.AreEqual(TaxTypes.VAT, desc.GetLogisticsServiceCharges()[0].Tax.TypeCode);
            Assert.AreEqual(TaxCategoryCodes.S, desc.GetLogisticsServiceCharges()[0].Tax.CategoryCode);
            Assert.AreEqual(19m, desc.GetLogisticsServiceCharges()[0].Tax.Percent);
        } // !TestReferenceExtendedInvoice()


        [TestMethod]
        public void TestReferenceMinimumInvoice()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_MINIMUM_Rechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(Profile.Minimum, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("471102", desc.InvoiceNo);
            Assert.IsEmpty(desc.TradeLineItems);
            Assert.IsNull(desc.LineTotalAmount); // not present in file
            Assert.AreEqual(198.0m, desc.TaxBasisAmount);
        } // !TestReferenceMinimumInvoice()


        [TestMethod]
        public void TestReferenceXRechnung1CII()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xRechnung CII.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.XRechnung1, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("0815-99-1-a", desc.InvoiceNo);
            Assert.HasCount(2, desc.TradeLineItems);
            Assert.AreEqual(1445.98m, desc.LineTotalAmount);
        } // !TestReferenceXRechnung1CII()

        [TestMethod]
        public void TestElectronicAddress()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.SetSellerElectronicAddress("DE123456789", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
            desc.SetBuyerElectronicAddress("LU987654321", ElectronicAddressSchemeIdentifiers.LuxemburgVatNumber);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual("DE123456789", desc.SellerElectronicAddress.Address);
            Assert.AreEqual(ElectronicAddressSchemeIdentifiers.GermanyVatNumber, desc.SellerElectronicAddress.ElectronicAddressSchemeID);
            Assert.AreEqual("LU987654321", desc.BuyerElectronicAddress.Address);
            Assert.AreEqual(ElectronicAddressSchemeIdentifiers.LuxemburgVatNumber, desc.BuyerElectronicAddress.ElectronicAddressSchemeID);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual("DE123456789", loadedInvoice.SellerElectronicAddress.Address);
            Assert.AreEqual(ElectronicAddressSchemeIdentifiers.GermanyVatNumber, loadedInvoice.SellerElectronicAddress.ElectronicAddressSchemeID);
            Assert.AreEqual("LU987654321", loadedInvoice.BuyerElectronicAddress.Address);
            Assert.AreEqual(ElectronicAddressSchemeIdentifiers.LuxemburgVatNumber, loadedInvoice.BuyerElectronicAddress.ElectronicAddressSchemeID);
        } // !TestElectronicAddress()


        [TestMethod]
        public void TestMinimumInvoice()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.Invoicee = new Party() // this information will not be stored in the output file since it is available in Extended profile only
            {
                Name = "Invoicee"
            };
            desc.Seller = new Party()
            {
                Name = "Seller",
                SpecifiedLegalOrganization = new LegalOrganization()
                {
                    TradingBusinessName = "Trading business name for seller party"
                }
            };
            desc.TaxBasisAmount = 73; // this information will not be stored in the output file since it is available in Extended profile only
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNull(loadedInvoice.Invoicee);
            Assert.IsNotNull(loadedInvoice.Seller);
            Assert.IsNull(loadedInvoice.Seller.SpecifiedLegalOrganization);
        } // !TestMinimumInvoice()


        [TestMethod]
        public void TestInvoiceWithAttachmentXRechnung()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename = "myrandomdata.bin";
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                name: "Ausführbare Datei",
                attachmentBinaryObject: data,
                filename: filename);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.AdditionalReferencedDocuments);

            foreach (var document in loadedInvoice.AdditionalReferencedDocuments)
            {
                if (document.ID == "My-File")
                {
                    Assert.AreSequenceEqual(document.AttachmentBinaryObject, data);
                    Assert.AreEqual(document.Filename, filename);
                    break;
                }
            }
        } // !TestInvoiceWithAttachmentXRechnung()


        [TestMethod]
        public void TestInvoiceWithAttachmentExtended()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename = "myrandomdata.bin";
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                name: "Ausführbare Datei",
                attachmentBinaryObject: data,
                filename: filename);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.AdditionalReferencedDocuments);

            foreach (var document in loadedInvoice.AdditionalReferencedDocuments)
            {
                if (document.ID == "My-File")
                {
                    Assert.AreSequenceEqual(document.AttachmentBinaryObject, data);
                    Assert.AreEqual(document.Filename, filename);
                    break;
                }
            }
        } // !TestInvoiceWithAttachmentExtended()


        [TestMethod]
        public void TestInvoiceWithAttachmentComfort()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename = "myrandomdata.bin";
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                name: "Ausführbare Datei",
                attachmentBinaryObject: data,
                filename: filename);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(1, loadedInvoice.AdditionalReferencedDocuments);

            foreach (var document in loadedInvoice.AdditionalReferencedDocuments)
            {
                if (document.ID == "My-File")
                {
                    Assert.AreSequenceEqual(document.AttachmentBinaryObject, data);
                    Assert.AreEqual(document.Filename, filename);
                    break;
                }
            }
        } // !TestInvoiceWithAttachmentComfort()


        [TestMethod]
        public void TestInvoiceWithAttachmentBasic()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename = "myrandomdata.bin";
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                name: "Ausführbare Datei",
                attachmentBinaryObject: data,
                filename: filename);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Basic);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsEmpty(loadedInvoice.AdditionalReferencedDocuments);
        } // !TestInvoiceWithAttachmentBasic()


        [TestMethod]
        public void TestXRechnung1()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung1);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(Profile.XRechnung1, desc.Profile);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(Profile.XRechnung1, loadedInvoice.Profile);
        } // !TestXRechnung1()


        [TestMethod]
        public void TestXRechnung2()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            Assert.AreEqual(Profile.XRechnung, desc.Profile);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(Profile.XRechnung, loadedInvoice.Profile);
        } // !TestXRechnung2()


        [TestMethod]
        public void TestCreateInvoice_WithProfileEReporting()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.EReporting);
            Assert.AreEqual(Profile.EReporting, desc.Profile);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(Profile.EReporting, loadedInvoice.Profile);
        } // !TestCreateInvoice_WithProfileEReporting()


        [TestMethod]
        public void TestBuyerOrderReferencedDocumentWithExtended()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var orderDate = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.SetBuyerOrderReferenceDocument(uuid, orderDate);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(Profile.Extended, desc.Profile);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(loadedInvoice.OrderNo, uuid);
            Assert.AreEqual(loadedInvoice.OrderDate, orderDate); // explicitly not to be set in XRechnung, see separate test case
        } // !TestBuyerOrderReferencedDocumentWithExtended()


        [TestMethod]
        public void TestBuyerOrderReferencedDocumentWithXRechnung()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var orderDate = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.SetBuyerOrderReferenceDocument(uuid, orderDate);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(Profile.XRechnung, desc.Profile);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(loadedInvoice.OrderNo, uuid);
            Assert.IsNull(loadedInvoice.OrderDate); // explicitly not to be set in XRechnung, see separate test case
        } // !TestBuyerOrderReferencedDocumentWithXRechnung()


        [TestMethod]
        public void TestContractReferencedDocumentWithXRechnung()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = uuid,
                IssueDateTime = issueDateTime
            };


            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(Profile.XRechnung, desc.Profile);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(loadedInvoice.ContractReferencedDocument.ID, uuid);
            Assert.IsNull(loadedInvoice.ContractReferencedDocument.IssueDateTime); // explicitly not to be set in XRechnung
        } // !TestContractReferencedDocumentWithXRechnung()


        [TestMethod]
        public void TestContractReferencedDocumentWithExtended()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.ContractReferencedDocument = new ContractReferencedDocument()
            {
                ID = uuid,
                IssueDateTime = issueDateTime
            };


            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(Profile.Extended, desc.Profile);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(loadedInvoice.ContractReferencedDocument.ID, uuid);
            Assert.AreEqual(loadedInvoice.ContractReferencedDocument.IssueDateTime, issueDateTime); // explicitly not to be set in XRechnung, see separate test case
        } // !TestContractReferencedDocumentWithExtended()


        [TestMethod]
        public void TestTotalRoundingExtended()
        {
            var uuid = Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = _InvoiceProvider.CreateInvoice();
            desc.ContractReferencedDocument = new ContractReferencedDocument
            {
                ID = uuid,
                IssueDateTime = issueDateTime
            };
            desc.SetTotals(1.99m, 0m, 0m, 0m, 0m, 2m, 0m, 2m, 0.01m);

            var msExtended = new MemoryStream();
            desc.Save(msExtended, ZUGFeRDVersion.Version23, Profile.Extended);
            msExtended.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(msExtended);
            Assert.AreEqual(0.01m, loadedInvoice.RoundingAmount);

            var msBasic = new MemoryStream();
            desc.Save(msBasic, ZUGFeRDVersion.Version23);
            msBasic.Seek(0, SeekOrigin.Begin);

            loadedInvoice = InvoiceDescriptor.Load(msBasic);
            Assert.IsNull(loadedInvoice.RoundingAmount);
        } // !TestTotalRoundingExtended()


        [TestMethod]
        public void TestTotalRoundingXRechnung()
        {
            var uuid = Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = _InvoiceProvider.CreateInvoice();
            desc.ContractReferencedDocument = new ContractReferencedDocument
            {
                ID = uuid,
                IssueDateTime = issueDateTime
            };
            desc.SetTotals(1.99m, 0m, 0m, 0m, 0m, 2m, 0m, 2m, 0.01m);

            var msExtended = new MemoryStream();
            desc.Save(msExtended, ZUGFeRDVersion.Version23, Profile.XRechnung);
            msExtended.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(msExtended);
            Assert.AreEqual(0.01m, loadedInvoice.RoundingAmount);

            var msBasic = new MemoryStream();
            desc.Save(msBasic, ZUGFeRDVersion.Version23);
            msBasic.Seek(0, SeekOrigin.Begin);

            loadedInvoice = InvoiceDescriptor.Load(msBasic);
            Assert.IsNull(loadedInvoice.RoundingAmount);
        } // !TestTotalRoundingExtended()



        [TestMethod]
        public void TestMissingPropertiesAreNull()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_BASIC_Einfach-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);

            Assert.IsTrue(invoiceDescriptor.TradeLineItems.TrueForAll(x => x.BillingPeriodStart == null));
            Assert.IsTrue(invoiceDescriptor.TradeLineItems.TrueForAll(x => x.BillingPeriodEnd == null));
        }

        [TestMethod]
        public void TestMissingPropertiesAreEmpty()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_BASIC_Einfach-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);

            Assert.IsTrue(invoiceDescriptor.TradeLineItems.TrueForAll(x => x.ApplicableProductCharacteristics.Count == 0));
        }

        [TestMethod]
        public void TestReadTradeLineBillingPeriod()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement data.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);

            var tradeLineItem = invoiceDescriptor.TradeLineItems.Single();
            Assert.AreEqual(new DateTime(2021, 01, 01), tradeLineItem.BillingPeriodStart);
            Assert.AreEqual(new DateTime(2021, 01, 31), tradeLineItem.BillingPeriodEnd);
        }

        [TestMethod]
        public void TestReadTradeLineLineID()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement data.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);
            var tradeLineItem = invoiceDescriptor.TradeLineItems.Single();
            Assert.AreEqual("2", tradeLineItem.AssociatedDocument.LineID);
        }

        [TestMethod]
        public void TestReadTradeLineProductCharacteristics()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement data.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);
            var tradeLineItem = invoiceDescriptor.TradeLineItems.Single();

            var firstProductCharacteristic = tradeLineItem.ApplicableProductCharacteristics[0];
            Assert.AreEqual("METER_LOCATION", firstProductCharacteristic.Description);
            Assert.AreEqual("DE213410213", firstProductCharacteristic.Value);

            var secondProductCharacteristic = tradeLineItem.ApplicableProductCharacteristics[1];
            Assert.AreEqual("METER_NUMBER", secondProductCharacteristic.Description);
            Assert.AreEqual("123", secondProductCharacteristic.Value);
        }


        [TestMethod]
        public void TestWriteTradeLineProductCharacteristics()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var fileStream = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(fileStream);
            fileStream.Close();

            // Modifiy trade line settlement data
            var item0 = originalInvoiceDescriptor.AddTradeLineItem(name: string.Empty, 20.0m, QuantityCodes.C62);

            item0.AddApplicableProductCharacteristic("Description_1_1", "Value_1_1");
            item0.AddApplicableProductCharacteristic("Description_1_2", "Value_1_2");

            var item1 = originalInvoiceDescriptor.AddTradeLineItem(name: string.Empty, 30.0m, QuantityCodes.C62);
            item1.AddApplicableProductCharacteristic("Description_2_1", "Value_2_1");
            item1.AddApplicableProductCharacteristic("Description_2_2", "Value_2_2");

            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Basic);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(memoryStream);

            var firstTradeLineItem = invoiceDescriptor.TradeLineItems[0];
            Assert.AreEqual("Description_1_1", firstTradeLineItem.ApplicableProductCharacteristics[0].Description);
            Assert.AreEqual("Value_1_1", firstTradeLineItem.ApplicableProductCharacteristics[0].Value);
            Assert.AreEqual("Description_1_2", firstTradeLineItem.ApplicableProductCharacteristics[1].Description);
            Assert.AreEqual("Value_1_2", firstTradeLineItem.ApplicableProductCharacteristics[1].Value);

            var secondTradeLineItem = invoiceDescriptor.TradeLineItems[1];
            Assert.AreEqual("Description_2_1", secondTradeLineItem.ApplicableProductCharacteristics[0].Description);
            Assert.AreEqual("Value_2_1", secondTradeLineItem.ApplicableProductCharacteristics[0].Value);
            Assert.AreEqual("Description_2_2", secondTradeLineItem.ApplicableProductCharacteristics[1].Description);
            Assert.AreEqual("Value_2_2", secondTradeLineItem.ApplicableProductCharacteristics[1].Value);
        }

        [TestMethod]
        public void TestWriteTradeLineBillingPeriod()
        {
            // Read XRechnung
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(s);
            s.Close();

            // Modifiy trade line settlement data
            originalInvoiceDescriptor.AddTradeLineItem(
                name: string.Empty,
                netUnitPrice: 0m,
                QuantityCodes.C62,
                billingPeriodStart: new DateTime(2020, 1, 1),
                billingPeriodEnd: new DateTime(2021, 1, 1));

            originalInvoiceDescriptor.AddTradeLineItem(
                name: string.Empty,
                netUnitPrice: 0m,
                QuantityCodes.C62,
                billingPeriodStart: new DateTime(2021, 1, 1),
                billingPeriodEnd: new DateTime(2022, 1, 1));

            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Basic);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(memoryStream);

            var firstTradeLineItem = invoiceDescriptor.TradeLineItems[0];
            Assert.AreEqual(new DateTime(2020, 1, 1), firstTradeLineItem.BillingPeriodStart);
            Assert.AreEqual(new DateTime(2021, 1, 1), firstTradeLineItem.BillingPeriodEnd);

            var secondTradeLineItem = invoiceDescriptor.TradeLineItems[1];
            Assert.AreEqual(new DateTime(2021, 1, 1), secondTradeLineItem.BillingPeriodStart);
            Assert.AreEqual(new DateTime(2022, 1, 1), secondTradeLineItem.BillingPeriodEnd);
        } // !TestWriteTradeLineBillingPeriod()


        [TestMethod]
        public void TestWriteTradeLineBilledQuantity()
        {
            // Read XRechnung
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var fileStream = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(fileStream);
            fileStream.Close();

            // Modifiy trade line settlement data
            originalInvoiceDescriptor.AddTradeLineItem(
                name: string.Empty,
                netUnitPrice: 0m,
                QuantityCodes.C62,
                billedQuantity: 10);

            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Basic);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(memoryStream);
            Assert.AreEqual(10, invoiceDescriptor.TradeLineItems[0].BilledQuantity);
        } // !TestWriteTradeLineBilledQuantity()


        [TestMethod]
        public void TestWriteTradeLineChargeFreePackage()
        {
            // Read XRechnung
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var fileStream = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(fileStream);
            fileStream.Close();

            // Modifiy trade line settlement data
            originalInvoiceDescriptor.AddTradeLineItem(name: string.Empty, netUnitPrice: 0m, QuantityCodes.C62)
                .SetChargeFreeQuantity(10, QuantityCodes.C62)
                .SetPackageQuantity(20, QuantityCodes.C62);

            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Extended);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23, Profile.Extended);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(memoryStream);
            Assert.AreEqual(10, invoiceDescriptor.TradeLineItems[0].ChargeFreeQuantity);
            Assert.AreEqual(QuantityCodes.C62, invoiceDescriptor.TradeLineItems[0].ChargeFreeUnitCode);
            Assert.AreEqual(20, invoiceDescriptor.TradeLineItems[0].PackageQuantity);
            Assert.AreEqual(QuantityCodes.C62, invoiceDescriptor.TradeLineItems[0].PackageUnitCode);
        } // !TestWriteTradeLineChargeFreePackage()


        [TestMethod]
        public void TestWriteTradeLineNetUnitPrice()
        {
            // Read XRechnung
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var fileStream = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(fileStream);
            fileStream.Close();

            // Modifiy trade line settlement data
            originalInvoiceDescriptor.AddTradeLineItem(name: string.Empty, netUnitPrice: 25, QuantityCodes.C62);

            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Basic);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(memoryStream);
            Assert.AreEqual(25, invoiceDescriptor.TradeLineItems[0].NetUnitPrice);
        } // !TestWriteTradeLineNetUnitPrice()


        [TestMethod]
        public void TestWriteTradeLineLineID()
        {
            // Read XRechnung
            var path = @"..\..\..\..\demodata\xRechnung\xrechnung with trade line settlement empty.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var fileStream = File.Open(path, FileMode.Open);
            var originalInvoiceDescriptor = InvoiceDescriptor.Load(fileStream);
            fileStream.Close();

            // Modifiy trade line settlement data
            originalInvoiceDescriptor.TradeLineItems.RemoveAll(_ => true);

            originalInvoiceDescriptor.AddTradeLineCommentItem(lineID: "2", comment: "Comment_2");
            originalInvoiceDescriptor.AddTradeLineCommentItem(lineID: "3", comment: "Comment_3");
            originalInvoiceDescriptor.IsTest = false;

            using var memoryStream = new MemoryStream();
            originalInvoiceDescriptor.Save(memoryStream, ZUGFeRDVersion.Version23, Profile.Basic);
            originalInvoiceDescriptor.Save(@"xrechnung with trade line settlement filled.xml", ZUGFeRDVersion.Version23);

            // Load Invoice and compare to expected
            var invoiceDescriptor = InvoiceDescriptor.Load(@"xrechnung with trade line settlement filled.xml");

            var firstTradeLineItem = invoiceDescriptor.TradeLineItems[0];
            Assert.AreEqual("2", firstTradeLineItem.AssociatedDocument.LineID);

            var secondTradeLineItem = invoiceDescriptor.TradeLineItems[1];
            Assert.AreEqual("3", secondTradeLineItem.AssociatedDocument.LineID);
        }

        // BR-DE-13
        [TestMethod]
        public void TestLoadingSepaPreNotification()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EN16931_SEPA_Prenotification.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoiceDescriptor = InvoiceDescriptor.Load(path);
            Assert.AreEqual(Profile.Comfort, invoiceDescriptor.Profile);
            Assert.AreEqual(InvoiceType.Invoice, invoiceDescriptor.Type);

            Assert.AreEqual("DE98ZZZ09999999999", invoiceDescriptor.PaymentMeans.SEPACreditorIdentifier);
            Assert.AreEqual("REF A-123", invoiceDescriptor.PaymentMeans.SEPAMandateReference);
            Assert.AreEqual(PaymentMeansTypeCodes.SEPADirectDebit, invoiceDescriptor.PaymentMeans.TypeCode);
            Assert.HasCount(1, invoiceDescriptor.DebitorBankAccounts);
            Assert.AreEqual("DE21860000000086001055", invoiceDescriptor.DebitorBankAccounts[0].IBAN);

            Assert.AreEqual("Der Betrag in Höhe von EUR 529,87 wird am 20.03.2018 von Ihrem Konto per SEPA-Lastschrift eingezogen.",
                invoiceDescriptor.GetTradePaymentTerms().FirstOrDefault().Description.Trim());
        } // !TestLoadingSepaPreNotification()


        [TestMethod]
        public void TestStoringSepaPreNotification()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5)
            };
            d.AddTradeLineItem(
                lineID: "1",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
                sellerAssignedID: "TB100A4",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 9.9m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            d.AddTradeLineItem(
                lineID: "2",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4000050986428"),
                sellerAssignedID: "ARNR2",
                name: "Joghurt Banane",
                billedQuantity: 50m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 5.5m,
                grossUnitPrice: 5.5m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 7.0m,
                taxType: TaxTypes.VAT);
            d.SetSeller(
                id: null,
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                name: "Lieferant GmbH",
                postcode: "80333",
                city: "München",
                street: "Lieferantenstraße 20",
                country: CountryCodes.DE,
                legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"));
            d.SetBuyer(
                id: "GE2020211",
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658"),
                name: "Kunden AG Mitte",
                postcode: "69876",
                city: "Frankfurt",
                street: "Kundenstraße 15",
                country: CountryCodes.DE);
            d.SetPaymentMeansSepaDirectDebit(
                "DE98ZZZ09999999999",
                "REF A-123");
            d.AddDebitorFinancialAccount(
                "DE21860000000086001055",
                null);
            d.AddTradePaymentTerms(
                "Der Betrag in Höhe von EUR 529,87 wird am 20.03.2018 von Ihrem Konto per SEPA-Lastschrift eingezogen.");
            d.SetTotals(
                473.00m,
                0.00m,
                0.00m,
                473.00m,
                56.87m,
                529.87m,
                0.00m,
                529.87m);
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.FC,
                    No = "201/113/40209"
                });
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.VA,
                    No = "DE123456789"
                });
            d.AddApplicableTradeTax(
                275.00m,
                7.00m,
                275.00m / 100m * 7.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);
            d.AddApplicableTradeTax(
                198.00m,
                19.00m,
                198.00m / 100m * 19.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort);

            stream.Seek(0, SeekOrigin.Begin);

            var d2 = InvoiceDescriptor.Load(stream);
            Assert.AreEqual(CurrencyCodes.EUR, d2.Currency);
            Assert.AreEqual("DE98ZZZ09999999999", d2.PaymentMeans.SEPACreditorIdentifier);
            Assert.AreEqual("REF A-123", d2.PaymentMeans.SEPAMandateReference);
            Assert.HasCount(1, d2.DebitorBankAccounts);
            Assert.AreEqual("DE21860000000086001055", d2.DebitorBankAccounts[0].IBAN);
            Assert.IsTrue(d.Seller.SpecifiedLegalOrganization.ID.SchemeID.HasValue);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, d.Seller.SpecifiedLegalOrganization.ID.SchemeID.Value);
            Assert.AreEqual("4000001123452", d.Seller.SpecifiedLegalOrganization.ID.ID);
            Assert.AreEqual("Lieferant GmbH", d.Seller.SpecifiedLegalOrganization.TradingBusinessName);
        } // !TestStoringSepaPreNotification()


        [TestMethod]
        public void TestValidTaxTypes()
        {
            var invoice = _InvoiceProvider.CreateInvoice();
            invoice.TradeLineItems.ForEach(i => i.TaxType = TaxTypes.VAT);

            var ms = new MemoryStream();
            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Basic);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.BasicWL);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Comfort);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Extended);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.XRechnung1);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            invoice.TradeLineItems.ForEach(i => i.TaxType = TaxTypes.AAA);
            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.XRechnung);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            // extended profile supports other tax types as well:
            invoice.TradeLineItems.ForEach(i => i.TaxType = TaxTypes.AAA);
            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Extended);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }
        } // !TestValidTaxTypes()


        [TestMethod]
        public void TestInvalidTaxTypes()
        {
            var invoice = _InvoiceProvider.CreateInvoice();
            invoice.TradeLineItems.ForEach(i => i.TaxType = TaxTypes.AAA);

            var ms = new MemoryStream();
            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Basic);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.BasicWL);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Comfort);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.Comfort);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            // allowed in extended profile

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.XRechnung1);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }

            try
            {
                invoice.Save(ms, version: ZUGFeRDVersion.Version23, profile: Profile.XRechnung);
            }
            catch (UnsupportedException)
            {
                Assert.Fail();
            }
        } // !TestInvalidTaxTypes()


        [TestMethod]
        public void TestAdditionalReferencedDocument()
        {
            var id = Guid.NewGuid().ToString();
            var uriID = Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            // BG-24
            desc.AddAdditionalReferencedDocument(
                id: id,
                typeCode: AdditionalReferencedDocumentTypeCode.InvoiceDataSheet,
                issueDateTime: issueDateTime,
                name: "Invoice Data Sheet",
                uriID: uriID);
            desc.AddAdditionalReferencedDocument(
                id: $"{id}2",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                referenceTypeCode: ReferenceTypeCodes.PP,
                issueDateTime: issueDateTime);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.HasCount(2, loadedInvoice.AdditionalReferencedDocuments);
            // checks for 1st document
            Assert.AreEqual("Invoice Data Sheet", loadedInvoice.AdditionalReferencedDocuments[0].Name);
            Assert.AreEqual(issueDateTime, loadedInvoice.AdditionalReferencedDocuments[0].IssueDateTime);
            Assert.AreEqual(id, loadedInvoice.AdditionalReferencedDocuments[0].ID);
            Assert.AreEqual(uriID, loadedInvoice.AdditionalReferencedDocuments[0].URIID);
            Assert.IsNull(loadedInvoice.AdditionalReferencedDocuments[0].LineID);
            Assert.IsNull(loadedInvoice.AdditionalReferencedDocuments[0].ReferenceTypeCode);
            Assert.AreEqual(AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, loadedInvoice.AdditionalReferencedDocuments[0].TypeCode);
            // checks for 2nd document
            Assert.AreEqual("", loadedInvoice.AdditionalReferencedDocuments[1].Name);
            Assert.AreEqual(issueDateTime, loadedInvoice.AdditionalReferencedDocuments[1].IssueDateTime);
            Assert.AreEqual($"{id}2", loadedInvoice.AdditionalReferencedDocuments[1].ID);
            Assert.IsNull(loadedInvoice.AdditionalReferencedDocuments[1].URIID);
            Assert.IsNull(loadedInvoice.AdditionalReferencedDocuments[1].LineID);
            Assert.IsNull(loadedInvoice.AdditionalReferencedDocuments[1].ReferenceTypeCode);
        } // !TestAdditionalReferencedDocument()


        [TestMethod]
        public void TestPartyExtensions()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.Invoicee = new Party() // most of this information will NOT be stored in the output file
            {
                Name = "Invoicee",
                ContactName = "Max Mustermann",
                Postcode = "83022",
                City = "Rosenheim",
                Street = "Münchnerstraße 123",
                AddressLine3 = "EG links",
                CountrySubdivisionName = "Bayern",
                Country = CountryCodes.DE
            };

            desc.Payee = new Party() // most of this information will NOT be stored in the output file
            {
                Name = "Payee",
                ContactName = "Max Mustermann",
                Postcode = "83022",
                City = "Rosenheim",
                Street = "Münchnerstraße 123",
                AddressLine3 = "EG links",
                CountrySubdivisionName = "Bayern",
                Country = CountryCodes.DE
            };

            var ms = new MemoryStream();

            // test with Comfort
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNull(loadedInvoice.Invoicee);
            Assert.IsNotNull(loadedInvoice.Seller);
            Assert.IsNotNull(loadedInvoice.Payee);

            Assert.AreEqual("Lieferant GmbH", loadedInvoice.Seller.Name);
            Assert.AreEqual("Lieferantenstraße 20", loadedInvoice.Seller.Street);
            Assert.AreEqual("München", loadedInvoice.Seller.City);
            Assert.AreEqual("80333", loadedInvoice.Seller.Postcode);

            Assert.AreEqual("Payee", loadedInvoice.Payee.Name);
            Assert.IsNull(loadedInvoice.Payee.ContactName);
            Assert.AreEqual(loadedInvoice.Payee.Postcode, string.Empty);
            Assert.AreEqual(loadedInvoice.Payee.City, string.Empty);
            Assert.AreEqual(loadedInvoice.Payee.Street, string.Empty);
            Assert.AreEqual(loadedInvoice.Payee.AddressLine3, string.Empty);
            Assert.AreEqual(loadedInvoice.Payee.CountrySubdivisionName, string.Empty);
            Assert.IsNull(loadedInvoice.Payee.Country);


            // test with Extended
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual("Invoicee", loadedInvoice.Invoicee.Name);
            Assert.AreEqual("Max Mustermann", loadedInvoice.Invoicee.ContactName);
            Assert.AreEqual("83022", loadedInvoice.Invoicee.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.Invoicee.City);
            Assert.AreEqual("Münchnerstraße 123", loadedInvoice.Invoicee.Street);
            Assert.AreEqual("EG links", loadedInvoice.Invoicee.AddressLine3);
            Assert.AreEqual("Bayern", loadedInvoice.Invoicee.CountrySubdivisionName);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Invoicee.Country);

            Assert.AreEqual("Lieferant GmbH", loadedInvoice.Seller.Name);
            Assert.AreEqual("Lieferantenstraße 20", loadedInvoice.Seller.Street);
            Assert.AreEqual("München", loadedInvoice.Seller.City);
            Assert.AreEqual("80333", loadedInvoice.Seller.Postcode);

            Assert.AreEqual("Payee", loadedInvoice.Payee.Name);
            Assert.AreEqual("Max Mustermann", loadedInvoice.Payee.ContactName);
            Assert.AreEqual("83022", loadedInvoice.Payee.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.Payee.City);
            Assert.AreEqual("Münchnerstraße 123", loadedInvoice.Payee.Street);
            Assert.AreEqual("EG links", loadedInvoice.Payee.AddressLine3);
            Assert.AreEqual("Bayern", loadedInvoice.Payee.CountrySubdivisionName);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Payee.Country);

            //
            // Check the output in the XML for Comfort.
            // REM: In Comfort only ID, GlobalID, Name, and SpecifiedLegalOrganization are allowed.

            desc.Payee = new Party()
            {
                ID = new GlobalID(null, "SL1001"),
                Name = "Max Mustermann"
                // Country is not set and should not be written into the XML
            };

            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);
            ms.Seek(0, SeekOrigin.Begin);

            var doc = XDocument.Load(ms);
            XNamespace rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
            XNamespace ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";

            Assert.AreEqual("SL1001", doc.Root
                ?.Element(rsm + "SupplyChainTradeTransaction")
                ?.Element(ram + "ApplicableHeaderTradeSettlement")
                ?.Element(ram + "PayeeTradeParty")
                ?.Element(ram + "ID")?.Value);
            Assert.AreEqual("Max Mustermann", doc.Root
                ?.Element(rsm + "SupplyChainTradeTransaction")
                ?.Element(ram + "ApplicableHeaderTradeSettlement")
                ?.Element(ram + "PayeeTradeParty")
                ?.Element(ram + "Name")?.Value);
            Assert.IsNull(doc.Root
                ?.Element(rsm + "SupplyChainTradeTransaction")
                ?.Element(ram + "ApplicableHeaderTradeSettlement")
                ?.Element(ram + "PayeeTradeParty")
                ?.Element(ram + "PostalTradeAddress")); // !!!

        } // !TestMinimumInvoice()


        [TestMethod]
        public void TestShipTo()
        {

            var desc = this._InvoiceProvider.CreateInvoice();

            desc.ShipTo = new Party()
            {
                ID = new GlobalID(null, "SL1001"),
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "MusterGLN"),
                Name = "AbKunden AG Mitte",
                Postcode = "12345",
                ContactName = "Einheit: 5.OG rechts",
                Street = "Verwaltung Straße 40",
                City = "Musterstadt",
                Country = CountryCodes.DE,
                CountrySubdivisionName = "Hessen"
            };

            // test minimum
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNull(loadedInvoice.ShipTo);

            // test basic
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Basic);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.AreEqual("SL1001", loadedInvoice.ShipTo.ID.ID);
            Assert.AreEqual("MusterGLN", loadedInvoice.ShipTo.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, loadedInvoice.ShipTo.GlobalID.SchemeID);
            Assert.AreEqual("AbKunden AG Mitte", loadedInvoice.ShipTo.Name);
            Assert.AreEqual("12345", loadedInvoice.ShipTo.Postcode);
            Assert.AreEqual("Einheit: 5.OG rechts", loadedInvoice.ShipTo.ContactName);
            Assert.AreEqual("Verwaltung Straße 40", loadedInvoice.ShipTo.Street);
            Assert.AreEqual("Musterstadt", loadedInvoice.ShipTo.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipTo.Country);
            Assert.AreEqual("Hessen", loadedInvoice.ShipTo.CountrySubdivisionName);

            // test basic wl
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.BasicWL);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.AreEqual("SL1001", loadedInvoice.ShipTo.ID.ID);
            Assert.AreEqual("MusterGLN", loadedInvoice.ShipTo.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, loadedInvoice.ShipTo.GlobalID.SchemeID);
            Assert.AreEqual("AbKunden AG Mitte", loadedInvoice.ShipTo.Name);
            Assert.AreEqual("12345", loadedInvoice.ShipTo.Postcode);
            Assert.AreEqual("Einheit: 5.OG rechts", loadedInvoice.ShipTo.ContactName);
            Assert.AreEqual("Verwaltung Straße 40", loadedInvoice.ShipTo.Street);
            Assert.AreEqual("Musterstadt", loadedInvoice.ShipTo.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipTo.Country);
            Assert.AreEqual("Hessen", loadedInvoice.ShipTo.CountrySubdivisionName);

            // test comfort
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.AreEqual("SL1001", loadedInvoice.ShipTo.ID.ID);
            Assert.AreEqual("MusterGLN", loadedInvoice.ShipTo.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, loadedInvoice.ShipTo.GlobalID.SchemeID);
            Assert.AreEqual("AbKunden AG Mitte", loadedInvoice.ShipTo.Name);
            Assert.AreEqual("12345", loadedInvoice.ShipTo.Postcode);
            Assert.AreEqual("Einheit: 5.OG rechts", loadedInvoice.ShipTo.ContactName);
            Assert.AreEqual("Verwaltung Straße 40", loadedInvoice.ShipTo.Street);
            Assert.AreEqual("Musterstadt", loadedInvoice.ShipTo.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipTo.Country);
            Assert.AreEqual("Hessen", loadedInvoice.ShipTo.CountrySubdivisionName);

            // test extended
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.AreEqual("SL1001", loadedInvoice.ShipTo.ID.ID);
            Assert.AreEqual("MusterGLN", loadedInvoice.ShipTo.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, loadedInvoice.ShipTo.GlobalID.SchemeID);
            Assert.AreEqual("AbKunden AG Mitte", loadedInvoice.ShipTo.Name);
            Assert.AreEqual("12345", loadedInvoice.ShipTo.Postcode);
            Assert.AreEqual("Einheit: 5.OG rechts", loadedInvoice.ShipTo.ContactName);
            Assert.AreEqual("Verwaltung Straße 40", loadedInvoice.ShipTo.Street);
            Assert.AreEqual("Musterstadt", loadedInvoice.ShipTo.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipTo.Country);
            Assert.AreEqual("Hessen", loadedInvoice.ShipTo.CountrySubdivisionName);
        }
        

        [TestMethod]
        public void TestParty_WithTaxRegistration()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            desc.ShipTo = new Party()
            {
                ID = new GlobalID(null, "SL1001"),
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "MusterGLN"),
                Name = "AbKunden AG Mitte",
                Postcode = "12345",
                ContactName = "Einheit: 5.OG rechts",
                Street = "Verwaltung Straße 40",
                City = "Musterstadt",
                Country = CountryCodes.DE,
                CountrySubdivisionName = "Hessen"
            };

            desc.AddShipToTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);

            desc.Invoicee = new Party()
            {
                Name = "Invoicee",
                ContactName = "Max Mustermann",
                Postcode = "83022",
                City = "Rosenheim",
                Street = "Münchnerstraße 123",
                AddressLine3 = "EG links",
                CountrySubdivisionName = "Bayern",
                Country = CountryCodes.DE
            };

            desc.AddInvoiceeTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.HasCount(1, loadedInvoice.GetShipToTaxRegistration());
            Assert.AreEqual("DE123456789", loadedInvoice.GetShipToTaxRegistration().First().No);

            Assert.IsNotNull(loadedInvoice.Invoicee);
            Assert.HasCount(1, loadedInvoice.GetInvoiceeTaxRegistration());
            Assert.AreEqual("DE987654321", loadedInvoice.GetInvoiceeTaxRegistration().First().No);
        }


        [TestMethod]
        public void TestBuyerFCTaxRegistrationFiltered()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            // CreateInvoice already adds Seller with FC + VA
            // Add both FC + VA for Buyer as well
            desc.AddBuyerTaxRegistration("99/999/99999", TaxRegistrationSchemeID.FC);
            desc.AddBuyerTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Seller: both FC + VA written (Extended allows FC for Seller)
            Assert.HasCount(2, loadedInvoice.SellerTaxRegistration,
                "Seller should have 2 TaxRegistrations (FC + VA)");

            // Buyer: only VA, FC was filtered out
            Assert.HasCount(1, loadedInvoice.BuyerTaxRegistration,
                "Buyer should have only 1 TaxRegistration (VA), FC is filtered");
            Assert.AreEqual(TaxRegistrationSchemeID.VA, loadedInvoice.BuyerTaxRegistration.First().SchemeID);
        }


        [TestMethod]
        public void TestUltimateShipToTradePartyOnItemLevel()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().UltimateShipTo = new Party()
            {
                Name = "ShipTo",
                City = "ShipToCity"
            };

            // test minimum
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.IsEmpty(loadedInvoice.TradeLineItems);

            // test basic
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Basic);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.IsNull(loadedInvoice.TradeLineItems.First().ShipTo);
            Assert.IsNull(loadedInvoice.TradeLineItems.First().UltimateShipTo);

            // test comfort
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.IsNull(loadedInvoice.TradeLineItems.First().ShipTo);
            Assert.IsNull(loadedInvoice.TradeLineItems.First().UltimateShipTo);

            // test extended
            ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.IsNull(loadedInvoice.TradeLineItems.First().ShipTo);
            Assert.IsNotNull(loadedInvoice.TradeLineItems.First().UltimateShipTo);

            Assert.AreEqual("ShipTo", loadedInvoice.TradeLineItems.First().UltimateShipTo.Name);
            Assert.AreEqual("ShipToCity", loadedInvoice.TradeLineItems.First().UltimateShipTo.City);
        } // !TestUltimateShipToTradePartyOnItemLevel()


        [TestMethod]
        public void TestMimetypeOfEmbeddedAttachment()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename1 = "myrandomdata.pdf";
            var filename2 = "myrandomdata.bin";
            var timestamp = DateTime.Now.Date;
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File-PDF",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                issueDateTime: timestamp,
                name: "EmbeddedPdf",
                attachmentBinaryObject: data,
                filename: filename1);

            desc.AddAdditionalReferencedDocument(
                id: "My-File-BIN",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                issueDateTime: timestamp.AddDays(-2),
                name: "EmbeddedPdf",
                attachmentBinaryObject: data,
                filename: filename2);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.HasCount(2, loadedInvoice.AdditionalReferencedDocuments);

            foreach (var document in loadedInvoice.AdditionalReferencedDocuments)
            {
                if (document.ID == "My-File-PDF")
                {
                    Assert.AreEqual(document.Filename, filename1);
                    Assert.AreEqual("application/pdf", document.MimeType);
                    Assert.AreEqual(timestamp, document.IssueDateTime);
                }

                if (document.ID == "My-File-BIN")
                {
                    Assert.AreEqual(document.Filename, filename2);
                    Assert.AreEqual("application/octet-stream", document.MimeType);
                    Assert.AreEqual(timestamp.AddDays(-2), document.IssueDateTime);
                }
            }
        } // !TestMimetypeOfEmbeddedAttachment()

        [TestMethod]
        public void TestOrderInformation()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var timestamp = DateTime.Now.Date;

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            desc.OrderDate = timestamp;
            desc.OrderNo = "12345";
            s.Close();

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.AreEqual(timestamp, loadedInvoice.OrderDate);
            Assert.AreEqual("12345", loadedInvoice.OrderNo);

        } // !TestOrderInformation()

        [TestMethod]
        public void TestSellerOrderReferencedDocument()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
            {
                ID = uuid,
                IssueDateTime = issueDateTime
            };

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(Profile.Extended, loadedInvoice.Profile);
            Assert.AreEqual(uuid, loadedInvoice.SellerOrderReferencedDocument.ID);
            Assert.AreEqual(issueDateTime, loadedInvoice.SellerOrderReferencedDocument.IssueDateTime);
        } // !TestSellerOrderReferencedDocument()

        [TestMethod]
        public void TestWriteAndReadBusinessProcess()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.BusinessProcess = "A1";

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual("A1", loadedInvoice.BusinessProcess);
        } // !TestWriteAndReadBusinessProcess

        /// <summary>
        /// This test ensure that Writer and Reader uses the same path and namespace for elements
        /// </summary>
        [TestMethod]
        public void TestWriteAndReadExtended()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var filename2 = "myrandomdata.bin";
            var timestamp = DateTime.Now.Date;
            var data = new byte[32768];
            new Random().NextBytes(data);

            desc.AddAdditionalReferencedDocument(
                id: "My-File-BIN",
                typeCode: AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                issueDateTime: timestamp.AddDays(-2),
                name: "EmbeddedPdf",
                attachmentBinaryObject: data,
                filename: filename2);

            desc.OrderNo = "12345";
            desc.OrderDate = timestamp;

            desc.SetContractReferencedDocument("12345", timestamp);

            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject { ID = "123", Name = "Project 123" };

            desc.ShipTo = new Party
            {
                ID = new GlobalID(null, "123"),
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.DUNS, "789"),
                Name = "Ship To",
                ContactName = "Max Mustermann",
                Street = "Münchnerstr. 55",
                Postcode = "83022",
                City = "Rosenheim",
                Country = CountryCodes.DE
            };

            desc.UltimateShipTo = new Party
            {
                ID = new GlobalID(null, "123"),
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.DUNS, "789"),
                Name = "Ultimate Ship To",
                ContactName = "Max Mustermann",
                Street = "Münchnerstr. 55",
                Postcode = "83022",
                City = "Rosenheim",
                Country = CountryCodes.DE
            };

            desc.ShipFrom = new Party
            {
                ID = new GlobalID(null, "123"),
                GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.DUNS, "789"),
                Name = "Ship From",
                ContactName = "Eva Musterfrau",
                Street = "Alpenweg 5",
                Postcode = "83022",
                City = "Rosenheim",
                Country = CountryCodes.DE
            };

            desc.PaymentMeans.SEPACreditorIdentifier = "SepaID";
            desc.PaymentMeans.SEPAMandateReference = "SepaMandat";
            desc.PaymentMeans.FinancialCard = new FinancialCard { Id = "123", CardholderName = "Mustermann" };

            desc.PaymentReference = "PaymentReference";

            desc.Invoicee = new Party()
            {
                Name = "Test",
                ContactName = "Max Mustermann",
                Postcode = "83022",
                City = "Rosenheim",
                Street = "Münchnerstraße 123",
                AddressLine3 = "EG links",
                CountrySubdivisionName = "Bayern",
                Country = CountryCodes.DE
            };

            desc.Payee = new Party() // this information will not be stored in the output file since it is available in Extended profile only
            {
                Name = "Test",
                ContactName = "Max Mustermann",
                Postcode = "83022",
                City = "Rosenheim",
                Street = "Münchnerstraße 123",
                AddressLine3 = "EG links",
                CountrySubdivisionName = "Bayern",
                Country = CountryCodes.DE
            };

            desc.AddDebitorFinancialAccount(iban: "DE02120300000000202052", bic: "BYLADEM1001", bankName: "Musterbank");
            desc.BillingPeriodStart = timestamp;
            desc.BillingPeriodEnd = timestamp.AddDays(14);

            desc.AddTradeCharge(5m, CurrencyCodes.EUR, 15m, "Reason for charge", TaxTypes.AAB, TaxCategoryCodes.AB, 19m, ChargeReasonCodes.HeatTreatment);
            desc.AddLogisticsServiceCharge(10m, "Logistics service charge", TaxTypes.AAC, TaxCategoryCodes.AC, 7m);

            desc.GetTradePaymentTerms().FirstOrDefault().DueDate = timestamp.AddDays(14);
            desc.AddInvoiceReferencedDocument("RE-12344", timestamp, InvoiceType.PartialInvoice);


            //set additional LineItem data
            var lineItem = desc.TradeLineItems.FirstOrDefault(i => i.SellerAssignedID == "TB100A4");
            Assert.IsNotNull(lineItem);
            lineItem.Description = "This is line item TB100A4";
            lineItem.BuyerAssignedID = "0815";
            lineItem.SetOrderReferencedDocument("12345", timestamp, "1");
            lineItem.SetDeliveryNoteReferencedDocument("12345", timestamp, "1");
            lineItem.SetContractReferencedDocument("12345", timestamp, "1");

            lineItem.AddAdditionalReferencedDocument("xyz", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.AAB, timestamp); // To align with PEPPOL-EN16931-R101, this shall be ignored
            lineItem.AddAdditionalReferencedDocument("abc", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, ReferenceTypeCodes.PP, timestamp);

            lineItem.NetQuantity = 3m;
            lineItem.ActualDeliveryDate = timestamp;

            lineItem.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic
            {
                Description = "Product characteristics",
                Value = "Product value"
            });

            lineItem.BillingPeriodStart = timestamp;
            lineItem.BillingPeriodEnd = timestamp.AddDays(10);

            lineItem.AddReceivableSpecifiedTradeAccountingAccount("987654");
            lineItem.AddTradeAllowance(CurrencyCodes.EUR, 10m, 50m, "Reason: UnitTest", AllowanceReasonCodes.SpecialRebate);


            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual("471102", loadedInvoice.InvoiceNo);
            Assert.AreEqual(new DateTime(2018, 03, 05), loadedInvoice.InvoiceDate);
            Assert.AreEqual(CurrencyCodes.EUR, loadedInvoice.Currency);
            Assert.Contains(n => n.Content == "Rechnung gemäß Bestellung vom 01.03.2018.", loadedInvoice.Notes);
            Assert.AreEqual("04011000-12345-34", loadedInvoice.ReferenceOrderNo);
            Assert.AreEqual("Lieferant GmbH", loadedInvoice.Seller.Name);
            Assert.AreEqual("80333", loadedInvoice.Seller.Postcode);
            Assert.AreEqual("München", loadedInvoice.Seller.City);

            Assert.AreEqual("Lieferantenstraße 20", loadedInvoice.Seller.Street);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Seller.Country);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, loadedInvoice.Seller.GlobalID.SchemeID);
            Assert.AreEqual("4000001123452", loadedInvoice.Seller.GlobalID.ID);
            Assert.AreEqual("Max Mustermann", loadedInvoice.SellerContact.Name);
            Assert.AreEqual("Muster-Einkauf", loadedInvoice.SellerContact.OrgUnit);
            Assert.AreEqual("Max@Mustermann.de", loadedInvoice.SellerContact.EmailAddress);
            Assert.AreEqual("+49891234567", loadedInvoice.SellerContact.PhoneNo);

            Assert.AreEqual("Kunden AG Mitte", loadedInvoice.Buyer.Name);
            Assert.AreEqual("69876", loadedInvoice.Buyer.Postcode);
            Assert.AreEqual("Frankfurt", loadedInvoice.Buyer.City);
            Assert.AreEqual("Kundenstraße 15", loadedInvoice.Buyer.Street);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Buyer.Country);
            Assert.AreEqual<string>("GE2020211", loadedInvoice.Buyer.ID.ID);

            Assert.AreEqual("12345", loadedInvoice.OrderNo);
            Assert.AreEqual(timestamp, loadedInvoice.OrderDate);

            Assert.AreEqual("12345", loadedInvoice.ContractReferencedDocument.ID);
            Assert.AreEqual(timestamp, loadedInvoice.ContractReferencedDocument.IssueDateTime);

            Assert.AreEqual("123", loadedInvoice.SpecifiedProcuringProject.ID);
            Assert.AreEqual("Project 123", loadedInvoice.SpecifiedProcuringProject.Name);

            Assert.AreEqual("Ultimate Ship To", loadedInvoice.UltimateShipTo.Name);
            /**
             * @todo we can add further asserts for the remainder of properties
             */

            Assert.AreEqual<string>("123", loadedInvoice.ShipTo.ID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.DUNS, loadedInvoice.ShipTo.GlobalID.SchemeID);
            Assert.AreEqual("789", loadedInvoice.ShipTo.GlobalID.ID);
            Assert.AreEqual("Ship To", loadedInvoice.ShipTo.Name);
            Assert.AreEqual("Max Mustermann", loadedInvoice.ShipTo.ContactName);
            Assert.AreEqual("Münchnerstr. 55", loadedInvoice.ShipTo.Street);
            Assert.AreEqual("83022", loadedInvoice.ShipTo.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.ShipTo.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipTo.Country);

            Assert.AreEqual<string>("123", loadedInvoice.ShipFrom.ID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.DUNS, loadedInvoice.ShipFrom.GlobalID.SchemeID);
            Assert.AreEqual("789", loadedInvoice.ShipFrom.GlobalID.ID);
            Assert.AreEqual("Ship From", loadedInvoice.ShipFrom.Name);
            Assert.AreEqual("Eva Musterfrau", loadedInvoice.ShipFrom.ContactName);
            Assert.AreEqual("Alpenweg 5", loadedInvoice.ShipFrom.Street);
            Assert.AreEqual("83022", loadedInvoice.ShipFrom.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.ShipFrom.City);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.ShipFrom.Country);


            Assert.AreEqual(new DateTime(2018, 03, 05), loadedInvoice.ActualDeliveryDate);
            Assert.AreEqual(PaymentMeansTypeCodes.SEPACreditTransfer, loadedInvoice.PaymentMeans.TypeCode);
            Assert.AreEqual("Zahlung per SEPA Überweisung.", loadedInvoice.PaymentMeans.Information);

            Assert.AreEqual("PaymentReference", loadedInvoice.PaymentReference);

            Assert.AreEqual("", loadedInvoice.PaymentMeans.SEPACreditorIdentifier);
            Assert.AreEqual("SepaMandat", loadedInvoice.PaymentMeans.SEPAMandateReference);
            Assert.AreEqual("123", loadedInvoice.PaymentMeans.FinancialCard.Id);
            Assert.AreEqual("Mustermann", loadedInvoice.PaymentMeans.FinancialCard.CardholderName);

            var bankAccount = loadedInvoice.CreditorBankAccounts.FirstOrDefault(a => a.IBAN == "DE02120300000000202051");
            Assert.IsNotNull(bankAccount);
            Assert.AreEqual("Kunden AG", bankAccount.Name);
            Assert.AreEqual("DE02120300000000202051", bankAccount.IBAN);
            Assert.AreEqual("BYLADEM1001", bankAccount.BIC);

            var debitorBankAccount = loadedInvoice.DebitorBankAccounts.FirstOrDefault(a => a.IBAN == "DE02120300000000202052");
            Assert.IsNotNull(debitorBankAccount);
            Assert.AreEqual("DE02120300000000202052", debitorBankAccount.IBAN);


            Assert.AreEqual("Test", loadedInvoice.Invoicee.Name);
            Assert.AreEqual("Max Mustermann", loadedInvoice.Invoicee.ContactName);
            Assert.AreEqual("83022", loadedInvoice.Invoicee.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.Invoicee.City);
            Assert.AreEqual("Münchnerstraße 123", loadedInvoice.Invoicee.Street);
            Assert.AreEqual("EG links", loadedInvoice.Invoicee.AddressLine3);
            Assert.AreEqual("Bayern", loadedInvoice.Invoicee.CountrySubdivisionName);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Invoicee.Country);

            Assert.AreEqual("Test", loadedInvoice.Payee.Name);
            Assert.AreEqual("Max Mustermann", loadedInvoice.Payee.ContactName);
            Assert.AreEqual("83022", loadedInvoice.Payee.Postcode);
            Assert.AreEqual("Rosenheim", loadedInvoice.Payee.City);
            Assert.AreEqual("Münchnerstraße 123", loadedInvoice.Payee.Street);
            Assert.AreEqual("EG links", loadedInvoice.Payee.AddressLine3);
            Assert.AreEqual("Bayern", loadedInvoice.Payee.CountrySubdivisionName);
            Assert.AreEqual(CountryCodes.DE, loadedInvoice.Payee.Country);


            var tax = loadedInvoice.Taxes.FirstOrDefault(t => t.BasisAmount == 275m);
            Assert.IsNotNull(tax);
            Assert.AreEqual(275m, tax.BasisAmount);
            Assert.AreEqual(7m, tax.Percent);
            Assert.AreEqual(TaxTypes.VAT, tax.TypeCode);
            Assert.AreEqual(TaxCategoryCodes.S, tax.CategoryCode);

            Assert.AreEqual(timestamp, loadedInvoice.BillingPeriodStart);
            Assert.AreEqual(timestamp.AddDays(14), loadedInvoice.BillingPeriodEnd);

            //TradeAllowanceCharges
            Assert.IsEmpty(loadedInvoice.GetTradeAllowances());
            var tradeAllowanceCharge = loadedInvoice.GetTradeCharges().FirstOrDefault(i => i.Reason == "Reason for charge");
            Assert.IsNotNull(tradeAllowanceCharge);
            Assert.IsTrue(tradeAllowanceCharge.ChargeIndicator);
            Assert.AreEqual("Reason for charge", tradeAllowanceCharge.Reason);
            Assert.AreEqual(5m, tradeAllowanceCharge.BasisAmount);
            Assert.AreEqual(15m, tradeAllowanceCharge.ActualAmount);
            Assert.AreEqual(CurrencyCodes.EUR, tradeAllowanceCharge.Currency);
            Assert.AreEqual(19m, tradeAllowanceCharge.Tax.Percent);
            Assert.AreEqual(TaxTypes.AAB, tradeAllowanceCharge.Tax.TypeCode);
            Assert.AreEqual(TaxCategoryCodes.AB, tradeAllowanceCharge.Tax.CategoryCode);

            //ServiceCharges
            var serviceCharge = desc.ServiceCharges.FirstOrDefault(i => i.Description == "Logistics service charge");
            Assert.IsNotNull(serviceCharge);
            Assert.AreEqual("Logistics service charge", serviceCharge.Description);
            Assert.AreEqual(10m, serviceCharge.Amount);
            Assert.AreEqual(7m, serviceCharge.Tax.Percent);
            Assert.AreEqual(TaxTypes.AAC, serviceCharge.Tax.TypeCode);
            Assert.AreEqual(TaxCategoryCodes.AC, serviceCharge.Tax.CategoryCode);

            //PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms().FirstOrDefault();
            Assert.IsNotNull(paymentTerms);
            Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018, 3% Skonto innerhalb 10 Tagen bis 15.03.2018", paymentTerms.Description);
            Assert.AreEqual(timestamp.AddDays(14), paymentTerms.DueDate);

            Assert.AreEqual(473.0m, loadedInvoice.LineTotalAmount);  // mandatory, even if 0!
            Assert.IsNull(loadedInvoice.ChargeTotalAmount);   // optional
            Assert.IsNull(loadedInvoice.AllowanceTotalAmount); // optional
            Assert.AreEqual(473.0m, loadedInvoice.TaxBasisAmount);
            Assert.AreEqual(56.87m, loadedInvoice.TaxTotalAmount);
            Assert.AreEqual(529.87m, loadedInvoice.GrandTotalAmount);
            Assert.IsNull(loadedInvoice.TotalPrepaidAmount); // optional
            Assert.AreEqual(529.87m, loadedInvoice.DuePayableAmount);

            //InvoiceReferencedDocument
            Assert.AreEqual("RE-12344", loadedInvoice.GetInvoiceReferencedDocuments().First().ID);
            Assert.AreEqual(timestamp, loadedInvoice.GetInvoiceReferencedDocuments().First().IssueDateTime);
            Assert.AreEqual(InvoiceType.PartialInvoice, loadedInvoice.GetInvoiceReferencedDocuments().First().TypeCode);


            //Line items
            var loadedLineItem = loadedInvoice.TradeLineItems.FirstOrDefault(i => i.SellerAssignedID == "TB100A4");
            Assert.IsNotNull(loadedLineItem);
            Assert.IsFalse(string.IsNullOrEmpty(loadedLineItem.AssociatedDocument.LineID));
            Assert.AreEqual("This is line item TB100A4", loadedLineItem.Description);

            Assert.AreEqual("Trennblätter A4", loadedLineItem.Name);

            Assert.AreEqual("TB100A4", loadedLineItem.SellerAssignedID);
            Assert.AreEqual("0815", loadedLineItem.BuyerAssignedID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.EAN, loadedLineItem.GlobalID.SchemeID);
            Assert.AreEqual("4012345001235", loadedLineItem.GlobalID.ID);

            //GrossPriceProductTradePrice
            Assert.AreEqual(9.9m, loadedLineItem.GrossUnitPrice);
            Assert.AreEqual(QuantityCodes.H87, loadedLineItem.UnitCode);
            Assert.AreEqual(3m, loadedLineItem.NetQuantity);

            //NetPriceProductTradePrice
            Assert.AreEqual(9.9m, loadedLineItem.NetUnitPrice);
            Assert.AreEqual(20m, loadedLineItem.BilledQuantity);

            Assert.AreEqual(TaxTypes.VAT, loadedLineItem.TaxType);
            Assert.AreEqual(TaxCategoryCodes.S, loadedLineItem.TaxCategoryCode);
            Assert.AreEqual(19m, loadedLineItem.TaxPercent);

            Assert.AreEqual("1", loadedLineItem.BuyerOrderReferencedDocument.LineID);
            Assert.AreEqual("12345", loadedLineItem.BuyerOrderReferencedDocument.ID);
            Assert.AreEqual(timestamp, loadedLineItem.BuyerOrderReferencedDocument.IssueDateTime);
            Assert.AreEqual("1", loadedLineItem.DeliveryNoteReferencedDocument.LineID);
            Assert.AreEqual("12345", loadedLineItem.DeliveryNoteReferencedDocument.ID);
            Assert.AreEqual(timestamp, loadedLineItem.DeliveryNoteReferencedDocument.IssueDateTime);
            Assert.AreEqual("1", loadedLineItem.ContractReferencedDocument.LineID);
            Assert.AreEqual("12345", loadedLineItem.ContractReferencedDocument.ID);
            Assert.AreEqual(timestamp, loadedLineItem.ContractReferencedDocument.IssueDateTime);

            Assert.HasCount(1, loadedLineItem.GetAdditionalReferencedDocuments());
            var lineItemReferencedDoc = loadedLineItem.GetAdditionalReferencedDocuments().FirstOrDefault();
            Assert.IsNotNull(lineItemReferencedDoc);
            Assert.AreEqual("abc", lineItemReferencedDoc.ID);
            Assert.AreEqual(AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, lineItemReferencedDoc.TypeCode);
            Assert.AreEqual(timestamp, lineItemReferencedDoc.IssueDateTime);
            Assert.AreEqual(ReferenceTypeCodes.PP, lineItemReferencedDoc.ReferenceTypeCode);


            var productCharacteristics = loadedLineItem.ApplicableProductCharacteristics.FirstOrDefault();
            Assert.IsNotNull(productCharacteristics);
            Assert.AreEqual("Product characteristics", productCharacteristics.Description);
            Assert.AreEqual("Product value", productCharacteristics.Value);

            Assert.AreEqual(timestamp, loadedLineItem.ActualDeliveryDate);
            Assert.AreEqual(timestamp, loadedLineItem.BillingPeriodStart);
            Assert.AreEqual(timestamp.AddDays(10), loadedLineItem.BillingPeriodEnd);

            var accountingAccount = loadedLineItem.ReceivableSpecifiedTradeAccountingAccounts.FirstOrDefault();
            Assert.IsNotNull(accountingAccount);
            Assert.AreEqual("987654", accountingAccount.TradeAccountID);
            Assert.IsNull(accountingAccount.TradeAccountTypeCode);


            var lineItemTradeAllowanceCharge = loadedLineItem.GetTradeAllowanceCharges().FirstOrDefault(i => i.Reason == "Reason: UnitTest");
            Assert.IsNotNull(lineItemTradeAllowanceCharge);
            Assert.IsInstanceOfType<TradeAllowance>(lineItemTradeAllowanceCharge);
            Assert.IsFalse(lineItemTradeAllowanceCharge.ChargeIndicator);
            Assert.AreEqual(10m, lineItemTradeAllowanceCharge.BasisAmount);
            Assert.AreEqual(50m, lineItemTradeAllowanceCharge.ActualAmount);
            Assert.AreEqual("Reason: UnitTest", lineItemTradeAllowanceCharge.Reason);
        }

        /// <summary>
        /// This test ensure that BIC won't be written if empty
        /// </summary>
        [TestMethod]
        public void TestFinancialInstitutionBICEmpty()
        {
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            //PayeeSpecifiedCreditorFinancialInstitution
            desc.CreditorBankAccounts[0].BIC = string.Empty;
            //PayerSpecifiedDebtorFinancialInstitution
            desc.AddDebitorFinancialAccount("DE02120300000000202051", string.Empty);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var doc = new XmlDocument();
            doc.Load(ms);
            var nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);
            nsmgr.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
            nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");

            // no financial instituation shall be present if we didn't specify any BIC
            var creditorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeeSpecifiedCreditorFinancialInstitution", nsmgr);
            var debitorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayerSpecifiedDebtorFinancialInstitution", nsmgr);

            Assert.IsEmpty(creditorFinancialInstitutions);
            Assert.IsEmpty(debitorFinancialInstitutions);
        } // !TestFinancialInstitutionBICEmpty()


        /// <summary>
        /// This test ensure that no BIC is created for the debitor account even if it specified
        /// </summary>
        [TestMethod]
        public void TestNoBICIDForDebitorFinancialInstitution()
        {
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            //PayerSpecifiedDebtorFinancialInstitution
            desc.AddDebitorFinancialAccount("DE02120300000000202051", "MYBIC");

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var doc = new XmlDocument();
            doc.Load(ms);
            var nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);
            nsmgr.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
            nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");

            // no financial instituation shall be present for the debitor
            var debitorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableHeaderTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeeSpecifiedDebtorFinancialInstitution", nsmgr);
            Assert.IsEmpty(debitorFinancialInstitutions);
        } // !TestNoBICIDForDebitorFinancialInstitution()


        /// <summary>
        /// This test ensure that BIC won't be written if empty
        /// </summary>
        [TestMethod]
        public void TestAltteilSteuer()
        {
            var desc = InvoiceDescriptor.CreateInvoice("112233", new DateTime(2021, 04, 23), CurrencyCodes.EUR);
            desc.Notes.Clear();
            desc.Notes.Add(new Note("Rechnung enthält 100 EUR (Umsatz)Steuer auf Altteile gem. Abschn. 10.5 Abs. 3 UStAE", SubjectCodes.ADU));

            desc.TradeLineItems.Clear();
            desc.AddTradeLineItem(name: "Neumotor",
                                  unitCode: QuantityCodes.H87,
                                  unitQuantity: 1,
                                  billedQuantity: 1,
                                  netUnitPrice: 1000,
                                  taxType: TaxTypes.VAT,
                                  categoryCode: TaxCategoryCodes.S,
                                  taxPercent: 19);

            desc.AddTradeLineItem(name: "Bemessungsgrundlage und Umsatzsteuer auf Altteil",
                                  unitCode: QuantityCodes.C62,
                                  unitQuantity: 1,
                                  billedQuantity: 1,
                                  netUnitPrice: 100,
                                  taxType: TaxTypes.VAT,
                                  categoryCode: TaxCategoryCodes.S,
                                  taxPercent: 19);

            desc.AddTradeLineItem(name: "Korrektur/Stornierung Bemessungsgrundlage der Umsatzsteuer auf Altteil",
                                  unitCode: QuantityCodes.C62,
                                  unitQuantity: 1,
                                  billedQuantity: -1,
                                  netUnitPrice: 100,
                                  taxType: TaxTypes.VAT,
                                  categoryCode: TaxCategoryCodes.Z,
                                  taxPercent: 0);

            desc.AddApplicableTradeTax(basisAmount: 1000m,
                                       percent: 19m,
                                       1000m / 100m * 19m,
                                       TaxTypes.VAT,
                                       TaxCategoryCodes.S);

            desc.SetTotals(lineTotalAmount: 1500m,
                     taxBasisAmount: 1500m,
                     taxTotalAmount: 304m,
                     grandTotalAmount: 1804m,
                     duePayableAmount: 1804m
                    );

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNull(loadedInvoice.Invoicee);
            Assert.AreEqual(SubjectCodes.ADU, loadedInvoice.GetNotes().First().SubjectCode);
            Assert.IsNull(loadedInvoice.GetNotes().First().ContentCode);
        } // !TestAltteilSteuer()

        [TestMethod]
        public void TestBasisQuantityStandard()
        {
            var desc = _InvoiceProvider.CreateInvoice();

            desc.TradeLineItems.Clear();
            desc.AddTradeLineItem(name: "Joghurt Banane",
                                  unitCode: QuantityCodes.H87,
                                  sellerAssignedID: "ARNR2",
                                  id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4000050986428"),
                                  grossUnitPrice: 5.5m,
                                  netUnitPrice: 5.5m,
                                  billedQuantity: 50,
                                  taxType: TaxTypes.VAT,
                                  categoryCode: TaxCategoryCodes.S,
                                  taxPercent: 7
                                  );
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);

            var doc = new XmlDocument();
            doc.Load(ms);
            var nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);
            nsmgr.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
            nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");

            var node = doc.SelectSingleNode("//ram:SpecifiedTradeSettlementLineMonetarySummation//ram:LineTotalAmount", nsmgr);
            Assert.AreEqual("275.00", node.InnerText);
        } // !TestBasisQuantityStandard()


        [TestMethod]
        public void TestBasisQuantityMultiple()
        {
            var desc = _InvoiceProvider.CreateInvoice();

            desc.TradeLineItems.Clear();
            var tli = desc.AddTradeLineItem(name: "Joghurt Banane",
                                                      unitCode: QuantityCodes.H87,
                                                      sellerAssignedID: "ARNR2",
                                                      id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4000050986428"),
                                                      grossUnitPrice: 5.5m,
                                                      netUnitPrice: 5.5m,
                                                      billedQuantity: 50,
                                                      taxType: TaxTypes.VAT,
                                                      categoryCode: TaxCategoryCodes.S,
                                                      taxPercent: 7,
                                                      unitQuantity: 10
                                                      );
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);

            var doc = new XmlDocument();
            doc.Load(ms);
            var nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);
            nsmgr.AddNamespace("qdt", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("a", "urn:un:unece:uncefact:data:standard:QualifiedDataType:100");
            nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
            nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
            nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");

            var node = doc.SelectSingleNode("//ram:SpecifiedTradeSettlementLineMonetarySummation//ram:LineTotalAmount", nsmgr);
            Assert.AreEqual("27.50", node.InnerText);
        } // !TestBasisQuantityMultiple()


        [TestMethod]
        public void TestTradeAllowanceChargeWithoutExplicitPercentage()
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            // fake values, does not matter for our test case
            invoice.AddTradeCharge(100, CurrencyCodes.EUR, 10, string.Empty, TaxTypes.VAT, TaxCategoryCodes.S, 19, ChargeReasonCodes.Packing);

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            IList<TradeAllowance> allowances = loadedInvoice.GetTradeAllowances();
            IList<TradeCharge> charges = loadedInvoice.GetTradeCharges();

            Assert.IsEmpty(allowances);
            Assert.HasCount(1, charges);
            Assert.AreEqual(100m, charges[0].BasisAmount);
            Assert.AreEqual(10m, charges[0].Amount);
            Assert.IsNull(charges[0].ChargePercentage);
        } // !TestTradeAllowanceChargeWithoutExplicitPercentage()


        [TestMethod]
        public void TestTradeAllowanceChargeWithExplicitPercentage()
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            // fake values, does not matter for our test case
            invoice.AddTradeCharge(100, CurrencyCodes.EUR, 10, 12, string.Empty, TaxTypes.VAT, TaxCategoryCodes.S, 19, ChargeReasonCodes.Packing);

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Position = 0;
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            IList<TradeAllowance> allowances = loadedInvoice.GetTradeAllowances();
            IList<TradeCharge> charges = loadedInvoice.GetTradeCharges();

            Assert.IsEmpty(allowances);
            Assert.HasCount(1, charges);
            Assert.AreEqual(100m, charges[0].BasisAmount);
            Assert.AreEqual(10m, charges[0].Amount);
            Assert.AreEqual(12, charges[0].ChargePercentage);
        } // !TestTradeAllowanceChargeWithExplicitPercentage()


        [TestMethod]
        [DataRow(Profile.Basic)]
        [DataRow(Profile.BasicWL)]
        [DataRow(Profile.Comfort)]
        [DataRow(Profile.Extended)]
        [DataRow(Profile.XRechnung)]
        public void TestWriteAndReadDespatchAdviceDocumentReferenceAllProfilesButMinimum(Profile profile)
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var despatchAdviceNo = "421567982";
            var despatchAdviceDate = new DateTime(2024, 5, 14);
            desc.SetDespatchAdviceReferencedDocument(despatchAdviceNo, despatchAdviceDate);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, profile);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.DespatchAdviceReferencedDocument);

            if (profile == Profile.Extended)
            {
                Assert.IsNotNull(loadedInvoice.DespatchAdviceReferencedDocument.IssueDateTime);
            }
            else
            {
                Assert.IsNull(loadedInvoice.DespatchAdviceReferencedDocument.IssueDateTime);
            }
        } //!TestWriteAndReadDespatchAdviceDocumentReferenceAllProfilesButMinimum()


        [TestMethod]
        public void TestWriteAndReadDespatchAdviceDocumentReferenceMinimum()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var despatchAdviceNo = "421567982";
            var despatchAdviceDate = new DateTime(2024, 5, 14);
            desc.SetDespatchAdviceReferencedDocument(despatchAdviceNo, despatchAdviceDate);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNull(loadedInvoice.DespatchAdviceReferencedDocument);
        } //!TestWriteAndReadDespatchAdviceDocumentReferenceAllProfilesButMinimum()


        [TestMethod]
        public void TestWriteAndReadDespatchAdviceDocumentReferenceExtended()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            var despatchAdviceNo = "421567982";
            var despatchAdviceDate = new DateTime(2024, 5, 14);
            desc.SetDespatchAdviceReferencedDocument(despatchAdviceNo, despatchAdviceDate);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(despatchAdviceNo, loadedInvoice.DespatchAdviceReferencedDocument.ID);
            Assert.AreEqual(despatchAdviceDate, loadedInvoice.DespatchAdviceReferencedDocument.IssueDateTime);
        } //!TestWriteAndReadDespatchAdviceDocumentReferenceExtended()


        [TestMethod]
        [DataRow(Profile.Basic)]
        [DataRow(Profile.Comfort)]
        [DataRow(Profile.Extended)]
        [DataRow(Profile.XRechnung)]
        public void TestSpecifiedTradeAllowanceCharge(Profile profile)
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            invoice.TradeLineItems[0].AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 198m, 19.8m, 10m, "Discount 10%");

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, profile);
            ms.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            var allowance = loadedInvoice.TradeLineItems[0].GetSpecifiedTradeAllowances().First();

            Assert.IsFalse(allowance.ChargeIndicator);//false = discount
            //CurrencyCodes are not written bei InvoiceDescriptor22Writer
            //Assert.AreEqual(allowanceCharge.Currency, CurrencyCodes.EUR);
            if (profile != Profile.Basic)
            {
                Assert.AreEqual(198m, allowance.BasisAmount);
                Assert.AreEqual(10m, allowance.ChargePercentage);
            }
            Assert.AreEqual(19.8m, allowance.ActualAmount);
            Assert.AreEqual("Discount 10%", allowance.Reason);
        } // !SpecifiedTradeAllowanceCharge()


        [TestMethod]
        public void TestTradeLineItemsNotWrittenInMinimum()
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            invoice.TradeLineItems[0].AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 198m, 19.8m, 10m, "Discount 10%");

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);
            ms.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.IsEmpty(loadedInvoice.TradeLineItems);
        } // !TestSpecifiedTradeAllowanceChargeNotWrittenInMinimum()


        [TestMethod]
        public void TestSellerDescription()
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            var description = "Test description";

            invoice.SetSeller(name: "Lieferant GmbH",
                              postcode: "80333",
                              city: "München",
                              street: "Lieferantenstraße 20",
                              country: CountryCodes.DE,
                              id: string.Empty,
                              globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                              legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"),
                              description: description
                              );

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(loadedInvoice.Seller.Description, description);
        } // !TestSellerDescription()


        [TestMethod]
        public void TestSellerContact()
        {
            var invoice = _InvoiceProvider.CreateInvoice();

            var description = "Test description";

            invoice.SetSeller(name: "Lieferant GmbH",
                              postcode: "80333",
                              city: "München",
                              street: "Lieferantenstraße 20",
                              country: CountryCodes.DE,
                              id: string.Empty,
                              globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                              legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"),
                              description: description
                              );

            var sellerContact = "1-123";
            var orgUnit = "2-123";
            var emailAddress = "3-123";
            var phoneNo = "4-123";
            var faxNo = "5-123";
            invoice.SetSellerContact(sellerContact, orgUnit, emailAddress, phoneNo, faxNo);

            var ms = new MemoryStream();
            invoice.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Position = 0;

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(sellerContact, loadedInvoice.SellerContact.Name);
            Assert.AreEqual(orgUnit, loadedInvoice.SellerContact.OrgUnit);
            Assert.AreEqual(emailAddress, loadedInvoice.SellerContact.EmailAddress);
            Assert.AreEqual(phoneNo, loadedInvoice.SellerContact.PhoneNo);
            Assert.AreEqual(faxNo, loadedInvoice.SellerContact.FaxNo);

            Assert.AreEqual(loadedInvoice.Seller.Description, description);
        } // !TestSellerContact()

        [TestMethod]
        public void ShouldLoadCiiWithoutQdtNamespace()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xRechnung CII - without qdt.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.XRechnung, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);
            Assert.AreEqual("123456XX", desc.InvoiceNo);
            Assert.HasCount(2, desc.TradeLineItems);
            Assert.AreEqual(314.86m, desc.LineTotalAmount);
        } // !ShouldLoadCIIWithoutQdtNamespace()


        [TestMethod]
        public void TestDesignatedProductClassificationWithFullClassification()
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().AddDesignatedProductClassification(
                DesignatedProductClassificationClassCodes.HS,
                "List Version ID Value",
                "Class Code",
                "Class Name");

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            // string comparison
            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var content = reader.ReadToEnd();
            Assert.Contains("<ram:DesignatedProductClassification>", content);
            Assert.Contains("<ram:ClassCode listID=\"HS\" listVersionID=\"List Version ID Value\">Class Code</ram:ClassCode>", content);
            Assert.Contains("<ram:ClassName>Class Name</ram:ClassName>", content);

            // structure comparison
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(DesignatedProductClassificationClassCodes.HS, loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ListID);
            Assert.AreEqual("List Version ID Value", loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ListVersionID);
            Assert.AreEqual("Class Code", loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassCode);
            Assert.AreEqual("Class Name", loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassName);
        } // !TestDesignatedProductClassificationWithFullClassification()


        [TestMethod]
        [DataRow(DesignatedProductClassificationClassCodes.AS)]
        [DataRow(DesignatedProductClassificationClassCodes.IN)]
        [DataRow(DesignatedProductClassificationClassCodes.IS)]
        [DataRow(DesignatedProductClassificationClassCodes.TST)]
        [DataRow(DesignatedProductClassificationClassCodes.VX)]
        public void TestExpandedDesignatedProductClassificationCodes(DesignatedProductClassificationClassCodes classificationCode)
        {
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().AddDesignatedProductClassification(classificationCode);

            using MemoryStream ms = new();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(classificationCode, loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ListID);
        } // !TestExpandedDesignatedProductClassificationCodes()


        [TestMethod]
        public void TestDesignatedProductClassificationWithEmptyVersionId()
        {
            // test with empty _Version id value
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().AddDesignatedProductClassification(
                DesignatedProductClassificationClassCodes.HS,
                null,
                "Class Code",
                "Class Name"
                );

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(DesignatedProductClassificationClassCodes.HS, desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ListID);
            Assert.IsNull(desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ListVersionID);
            Assert.AreEqual("Class Code", desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassCode);
            Assert.AreEqual("Class Name", desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassName);
        } // !TestDesignatedProductClassificationWithEmptyVersionId()



        [TestMethod]
        public void TestDesignatedProductClassificationWithEmptyListIdAndVersionId()
        {
            // test with empty _Version id value
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().AddDesignatedProductClassification(
                DesignatedProductClassificationClassCodes.HS,
                null,
                "Class Code"
                );

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var x = loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First();


            Assert.AreEqual(DesignatedProductClassificationClassCodes.HS, loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ListID);
            Assert.AreEqual(string.Empty, loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ListVersionID);
            Assert.AreEqual("Class Code", loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassCode);
            Assert.AreEqual(string.Empty, loadedInvoice.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassName);
        } // !TestDesignatedProductClassificationWithEmptyListIdAndVersionId()


        [TestMethod]
        public void TestDesignatedProductClassificationWithoutAnyOptionalInformation()
        {
            // test with empty _Version id value
            var desc = this._InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.First().AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(DesignatedProductClassificationClassCodes.HS, desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ListID);
            Assert.IsNull(desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ListVersionID);
            Assert.IsNull(desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassCode);
            Assert.IsNull(desc.TradeLineItems.First().GetDesignatedProductClassifications().First().ClassName);
        } // !TestDesignatedProductClassificationWithoutAnyOptionalInformation()


        [TestMethod]
        public void TestPaymentTermsMultiCardinalityWithExtended()
        {
            // Arrange
            var timestamp = DateTime.Now.Date;
            var baseAmount = 123m;
            var percentage = 3m;
            var actualAmount = 123m * 3m / 100m;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", timestamp.AddDays(14));
            desc.AddTradePaymentTerms("3% Skonto innerhalb 10 Tagen bis 15.03.2018", new DateTime(2018, 3, 15), PaymentTermsType.Skonto, 10, percentage: percentage, baseAmount: baseAmount, actualAmount: actualAmount);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(2, paymentTerms);
            var paymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault(i => i.Description.StartsWith("Zahlbar"));
            Assert.IsNotNull(paymentTerm);
            Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", paymentTerm.Description);
            Assert.AreEqual(timestamp.AddDays(14), paymentTerm.DueDate);

            paymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault(i => i.PaymentTermsType == PaymentTermsType.Skonto);
            Assert.IsNotNull(paymentTerm);
            Assert.AreEqual("3% Skonto innerhalb 10 Tagen bis 15.03.2018", paymentTerm.Description);
            // Assert.AreEqual(10, firstPaymentTerm.DueDays);
            Assert.AreEqual(percentage, paymentTerm.Percentage);
            Assert.AreEqual(baseAmount, paymentTerm.BaseAmount);
            Assert.AreEqual(paymentTerm.ActualAmount, actualAmount);
        } // !TestPaymentTermsMultiCardinalityWithExtended()


        [TestMethod]
        public void TestPaymentTermsMultiCardinalityWithBasic()
        {
            // Arrange
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", new DateTime(2018, 4, 4));
            desc.AddTradePaymentTerms("3% Skonto innerhalb 10 Tagen bis 15.03.2018", new DateTime(2018, 3, 15), PaymentTermsType.Skonto, 10, 3m);
            desc.GetTradePaymentTerms().FirstOrDefault().DueDate = timestamp.AddDays(14);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Basic);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(2, paymentTerms);
            var paymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault(i => i.Description.StartsWith("Zahlbar"));
            Assert.IsNotNull(paymentTerm);
            Assert.IsNull(paymentTerm.PaymentTermsType);
            Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", paymentTerm.Description);
            Assert.AreEqual(timestamp.AddDays(14), paymentTerm.DueDate);

            paymentTerm = loadedInvoice.GetTradePaymentTerms().LastOrDefault();
            Assert.IsNotNull(paymentTerm);
            Assert.IsNull(paymentTerm.PaymentTermsType);
            Assert.AreEqual("3% Skonto innerhalb 10 Tagen bis 15.03.2018", paymentTerm.Description);
            Assert.IsNull(paymentTerm.Percentage);
        } // !TestPaymentTermsMultiCardinalityWithBasic()


        [TestMethod]
        public void TestPaymentTermsMultiCardinalityWithMinimum()
        {
            // Arrange
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", new DateTime(2018, 4, 4));
            desc.AddTradePaymentTerms("3% Skonto innerhalb 10 Tagen bis 15.03.2018", new DateTime(2018, 3, 15), PaymentTermsType.Skonto, 10, 3m);
            desc.GetTradePaymentTerms().FirstOrDefault().DueDate = timestamp.AddDays(14);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Minimum);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.IsEmpty(paymentTerms);
        } // !TestPaymentTermsMultiCardinalityWithMinimum()


        [TestMethod]
        public void TestPaymentTermsSingleCardinality()
        {
            // Arrange
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", new DateTime(2018, 4, 4));
            desc.GetTradePaymentTerms().First().DueDate = timestamp.AddDays(14);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(1, paymentTerms);
            var paymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault();
            Assert.IsNotNull(paymentTerm);
            Assert.AreEqual($"Zahlbar innerhalb 30 Tagen netto bis 04.04.2018", paymentTerm.Description);
            Assert.AreEqual(timestamp.AddDays(14), paymentTerm.DueDate);
        } // !TestPaymentTermsSingleCardinality()


        /*
         * This test ensures that a structured payment term following the XRechnung format 
         * ends with a line break character as required by the specification.
         */
        [TestMethod]
        public void TestPaymentTermsXRechnungStructuredEndsWithLineBreak()
        {
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, 14, 2.25m);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));


            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(1, paymentTerms);
            var firstPaymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault();
            Assert.IsNotNull(firstPaymentTerm);

            // #SKONTO# lines are now parsed structurally
            Assert.AreEqual(PaymentTermsType.Skonto, firstPaymentTerm.PaymentTermsType);
            Assert.AreEqual(14, firstPaymentTerm.DueDays);
            Assert.AreEqual(2.25m, firstPaymentTerm.Percentage);
        }


        [TestMethod]
        public void TestPaymentTermsSingleCardinalityXRechnungStructured()
        {
            var description = "14 Tage 2,25%";
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms(description, null, PaymentTermsType.Skonto, 14, 2.25m);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(1, paymentTerms);

            // #SKONTO# lines are now parsed structurally
            var firstPaymentTerm = loadedInvoice.GetTradePaymentTerms().FirstOrDefault();
            Assert.IsNotNull(firstPaymentTerm);

            Assert.AreEqual(description, firstPaymentTerm.Description);
            Assert.AreEqual(PaymentTermsType.Skonto, firstPaymentTerm.PaymentTermsType);
            Assert.AreEqual(14, firstPaymentTerm.DueDays);
            Assert.AreEqual(2.25m, firstPaymentTerm.Percentage);
        }


        /**
        According to the XRechnung specification, only a single instance of 
        SpecifiedTradePaymentTerms is allowed per invoice, even if multiple 
        payment conditions (e.g., multiple discount options) are provided.
        All payment terms, including discount conditions, must be encoded 
        as structured unstructured text within the Description element.
        **/
        [TestMethod]
        public void TestPaymentTermsMultiCardinalityXRechnungStructuredOnlyOneSpecifiedTradePaymentTermsPresent()
        {
            var timestamp = DateTime.Now.Date;
            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, 14, 2.25m);
            desc.GetTradePaymentTerms().First().DueDate = timestamp.AddDays(14);
            desc.AddTradePaymentTerms("Description2", null, PaymentTermsType.Skonto, 28, 1m);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // PaymentTerms
            // #SKONTO# lines are now parsed structurally into separate PaymentTerms
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(2, paymentTerms);

            Assert.AreEqual(PaymentTermsType.Skonto, paymentTerms[0].PaymentTermsType);
            Assert.AreEqual(14, paymentTerms[0].DueDays);
            Assert.AreEqual(2.25m, paymentTerms[0].Percentage);

            Assert.AreEqual(PaymentTermsType.Skonto, paymentTerms[1].PaymentTermsType);
            Assert.AreEqual(28, paymentTerms[1].DueDays);
            Assert.AreEqual(1m, paymentTerms[1].Percentage);
        }

        /**
        This test checks that multiple payment terms are correctly represented in the XRechnung format.
        XRechnung only allows one SpecifiedTradePaymentTerms element per invoice.
        If there are multiple payment conditions (e.g. different discount options),
        they must be included as separate lines in the Description field using the defined structure.
        This test ensures that the payment terms are properly combined into a single element
        and follow the required line-based syntax.
        **/
        [TestMethod]
        public void TestPaymentTermsMultiCardinalityXRechnungStructured()
        {
            var timestamp = DateTime.Now.Date;

            var desc = _InvoiceProvider.CreateInvoice();
            desc.GetTradePaymentTerms().Clear();
            desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, 14, 2.25m);
            desc.GetTradePaymentTerms().First().DueDate = timestamp.AddDays(14);
            desc.AddTradePaymentTerms("Description2", null, PaymentTermsType.Skonto, 28, 1m);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));

            // Act
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // Assert
            // #SKONTO# lines are now parsed structurally into separate PaymentTerms
            // Writer produces: "#SKONTO#TAGE=14#PROZENT=2.25#\nDescription2\n#SKONTO#TAGE=28#PROZENT=1.00#\n"
            // All freetext lines are assigned to the first term's description
            var paymentTerms = loadedInvoice.GetTradePaymentTerms();
            Assert.IsNotNull(paymentTerms);
            Assert.HasCount(2, paymentTerms);

            Assert.AreEqual(PaymentTermsType.Skonto, paymentTerms[0].PaymentTermsType);
            Assert.AreEqual(14, paymentTerms[0].DueDays);
            Assert.AreEqual(2.25m, paymentTerms[0].Percentage);
            Assert.AreEqual(timestamp.AddDays(14), paymentTerms[0].DueDate);
            Assert.AreEqual("Description2", paymentTerms[0].Description); // freetext goes to first term

            Assert.AreEqual(PaymentTermsType.Skonto, paymentTerms[1].PaymentTermsType);
            Assert.AreEqual(28, paymentTerms[1].DueDays);
            Assert.AreEqual(1m, paymentTerms[1].Percentage);

        } // !TestPaymentTermsMultiCardinalityXRechnungStructured()


        /**
        Tests that the XML serialization of an invoice correctly handles indentation around the <ram:Description> element.
        Specifically verifies that <ram:Description> appears correctly indented, is followed by a newline,
        and that the content inside is properly indented relative to its opening tag.
        **/
        [TestMethod]
        public void TestSingleXRechnungStructuredManually()
        {
            var desc = _InvoiceProvider.CreateInvoice();

            desc.ClearTradePaymentTerms();
            desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, 14, 2.25m);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);
            // desc.Save("e:\\output.xml", ZUGFeRDVersion.Version23, Profile.XRechnung);

            var lines = new StreamReader(ms).ReadToEnd().Split([System.Environment.NewLine], StringSplitOptions.None).ToList();

            var insidePaymentTerms = false;
            var insideDescription = false;
            var noteIndentation = -1;

            foreach (var line in lines)
            {
                // Trim the line to remove leading/trailing whitespace
                var trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("<ram:SpecifiedTradePaymentTerms>", StringComparison.OrdinalIgnoreCase))
                {
                    insidePaymentTerms = true;
                    continue;
                }
                else if (!insidePaymentTerms)
                {
                    continue;
                }

                // Check if we found the opening <ram:Description>
                if (!insideDescription && trimmedLine.StartsWith("<ram:Description>", StringComparison.OrdinalIgnoreCase))
                {
                    insideDescription = true;
                    noteIndentation = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.IsGreaterThanOrEqualTo(0, noteIndentation, "Indentation for <ram:Description> should be non-negative.");
                    Assert.AreEqual("<ram:Description>#SKONTO#TAGE=14#PROZENT=2.25#", trimmedLine);

                    continue;
                }

                if (insideDescription && trimmedLine.Contains("</ram:Description"))
                {
                    insideDescription = false;
                }
            }

            // Assert that we entered and exited the <ram:Description> block
            Assert.IsFalse(insideDescription, "We should have exited the <ram:Description> block.");
        } // !TestSingleXRechnungStructuredManually()



        [TestMethod]
        public void TestOfficialXRechnungFileForPaymentTerms()
        {
            var path = @"..\..\..\..\documentation\xRechnung\XRechnung 3.0.1\xrechnung-3.0.1-schematron-2.0.1\generated\cii-br-de-18-freespace-test-869-identity.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            // #SKONTO# lines are now parsed structurally: 3 PaymentTerms, description contains only freetext lines
            Assert.HasCount(3, desc.PaymentTerms);

            // first term gets the freetext description and DueDate
            Assert.AreEqual("testentry\r\ntestentry\r\ntestentry", desc.PaymentTerms[0].Description);
            Assert.AreEqual(PaymentTermsType.Skonto, desc.PaymentTerms[0].PaymentTermsType);
            Assert.AreEqual(7, desc.PaymentTerms[0].DueDays);
            Assert.AreEqual(2.00m, desc.PaymentTerms[0].Percentage);
            Assert.IsNull(desc.PaymentTerms[0].BaseAmount);

            Assert.AreEqual(PaymentTermsType.Skonto, desc.PaymentTerms[1].PaymentTermsType);
            Assert.AreEqual(14, desc.PaymentTerms[1].DueDays);
            Assert.AreEqual(1.00m, desc.PaymentTerms[1].Percentage);
            Assert.IsNull(desc.PaymentTerms[1].BaseAmount);

            Assert.AreEqual(PaymentTermsType.Skonto, desc.PaymentTerms[2].PaymentTermsType);
            Assert.AreEqual(30, desc.PaymentTerms[2].DueDays);
            Assert.AreEqual(0.00m, desc.PaymentTerms[2].Percentage);
            Assert.IsNull(desc.PaymentTerms[2].BaseAmount);
        } // !TestOfficialXRechnungFileForPaymentTerms()


        [TestMethod]
        public void TestBuyerOrderReferenceLineId()
        {
            var path = @"..\..\..\..\demodata\zugferd22\zugferd_2p2_EXTENDED_Fremdwaehrung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual("1", desc.GetTradeLineItems().First().BuyerOrderReferencedDocument.LineID);
            Assert.AreEqual("ORDER84359", desc.GetTradeLineItems().First().BuyerOrderReferencedDocument.ID);
        }
        
        [TestMethod]
        public void TestSellerOrderReferenceLineId()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            desc.TradeLineItems[0].SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = "ORDER84359" , IssueDateTime = new DateTime(2024, 6, 1)};

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            List<TradeLineItem> items = loadedInvoice.GetTradeLineItems();

            Assert.AreEqual(items[0].SellerOrderReferencedDocument.IssueDateTime, new DateTime(2024, 6, 1));
            Assert.AreEqual("ORDER84359", items[0].SellerOrderReferencedDocument.ID);
        }

        [TestMethod]
        public void TestRequiredDirectDebitFieldsShouldExist()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5)
            };
            d.AddTradeLineItem(
                lineID: "1",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
                sellerAssignedID: "TB100A4",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 11.781m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            d.SetSeller(
                id: null,
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                name: "Lieferant GmbH",
                postcode: "80333",
                city: "München",
                street: "Lieferantenstraße 20",
                country: CountryCodes.DE,
                legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"));
            d.SetBuyer(
                id: "GE2020211",
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658"),
                name: "Kunden AG Mitte",
                postcode: "69876",
                city: "Frankfurt",
                street: "Kundenstraße 15",
                country: CountryCodes.DE);
            d.SetPaymentMeansSepaDirectDebit(
                "DE98ZZZ09999999999",
                "REF A-123");
            d.AddDebitorFinancialAccount(
                "DE21860000000086001055",
                null);
            d.AddTradePaymentTerms(
                "Der Betrag in Höhe von EUR 235,62 wird am 20.03.2018 von Ihrem Konto per SEPA-Lastschrift eingezogen.");
            d.SetTotals(
                198.00m,
                0.00m,
                0.00m,
                198.00m,
                37.62m,
                235.62m,
                0.00m,
                235.62m);
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.FC,
                    No = "201/113/40209"
                });
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.VA,
                    No = "DE123456789"
                });
            d.AddApplicableTradeTax(
                198.00m,
                19.00m,
                198.00m / 100m * 19m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung);
            stream.Seek(0, SeekOrigin.Begin);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(stream.ToArray());

            Assert.Contains($"<ram:CreditorReferenceID>DE98ZZZ09999999999</ram:CreditorReferenceID>", content);
            Assert.Contains($"<ram:DirectDebitMandateID>REF A-123</ram:DirectDebitMandateID>", content);
        } // !TestRequiredDirectDebitFieldsShouldExist()

        [TestMethod]
        public void TestInNonDebitInvoiceTheDirectDebitFieldsShouldNotExist()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5)
            };
            d.AddTradeLineItem(
                lineID: "1",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
                sellerAssignedID: "TB100A4",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 11.781m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            d.SetSeller(
                id: null,
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                name: "Lieferant GmbH",
                postcode: "80333",
                city: "München",
                street: "Lieferantenstraße 20",
                country: CountryCodes.DE,
                legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"));
            d.SetBuyer(
                id: "GE2020211",
                globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658"),
                name: "Kunden AG Mitte",
                postcode: "69876",
                city: "Frankfurt",
                street: "Kundenstraße 15",
                country: CountryCodes.DE);
            d.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer,
                "Information of Payment Means",
                "DE98ZZZ09999999999",
                "REF A-123");
            d.AddDebitorFinancialAccount(
                "DE21860000000086001055",
                null);
            d.AddTradePaymentTerms(
                "Der Betrag in Höhe von EUR 235,62 wird am 20.03.2018 von Ihrem Konto per SEPA-Lastschrift eingezogen.");
            d.SetTotals(
                198.00m,
                0.00m,
                0.00m,
                198.00m,
                37.62m,
                235.62m,
                0.00m,
                235.62m);
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.FC,
                    No = "201/113/40209"
                });
            d.SellerTaxRegistration.Add(
                new TaxRegistration
                {
                    SchemeID = TaxRegistrationSchemeID.VA,
                    No = "DE123456789"
                });
            d.AddApplicableTradeTax(
                198.00m,
                19.00m,
                198.00m / 100m * 19.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung);
            stream.Seek(0, SeekOrigin.Begin);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(stream.ToArray());

            Assert.DoesNotContain($"<ram:CreditorReferenceID>DE98ZZZ09999999999</ram:CreditorReferenceID>", content);
            Assert.DoesNotContain($"<ram:DirectDebitMandateID>REF A-123</ram:DirectDebitMandateID>", content);
        } // !TestInNonDebitInvoiceTheDirectDebitFieldsShouldNotExist()


        [TestMethod]
        public void TestSpecifiedTradePaymentTermsDueDate()
        {
            var path = @"..\..\..\..\documentation\zugferd23en\Examples\2. BASIC\BASIC_Einfach\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);
            Assert.IsTrue(desc.GetTradePaymentTerms().First().DueDate.HasValue);
            Assert.AreEqual(new DateTime(2024, 12, 15), desc.GetTradePaymentTerms().First().DueDate.Value);
        } // !TestSpecifiedTradePaymentTermsDueDate()


        [TestMethod]
        public void TestSpecifiedTradePaymentTermsDescription()
        {
            var path = @"..\..\..\..\documentation\zugferd23en\Examples\4. EXTENDED\EXTENDED_Warenrechnung\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);
            Assert.IsNotNull(desc.GetTradePaymentTerms().First().Description);
            Assert.AreEqual("Bei Zahlung innerhalb 14 Tagen gewähren wir 2,0% Skonto.", desc.GetTradePaymentTerms().First().Description);
        } // !TestSpecifiedTradePaymentTermsDescription()


        [TestMethod]
        public void TestSpecifiedTradePaymentTermsCalculationPercent()
        {
            var path = @"..\..\..\..\documentation\zugferd23en\Examples\4. EXTENDED\EXTENDED_Warenrechnung\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);
            Assert.IsNotNull(desc.GetTradePaymentTerms().First().Percentage);
            Assert.AreEqual(2m, desc.GetTradePaymentTerms().First().Percentage);
        } // !TestSpecifiedTradePaymentTermsCalculationPercent()

        [TestMethod]
        public void TestTradeLineItemUnitChargeFreePackageQuantity()
        {
            var path = @"..\..\..\..\documentation\zugferd23en\Examples\4. EXTENDED\EXTENDED_Warenrechnung\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);
            Assert.IsNull(desc.GetTradeLineItems().First().NetQuantity);
            Assert.IsNull(desc.GetTradeLineItems().First().ChargeFreeQuantity);
            Assert.IsNotNull(desc.GetTradeLineItems().First().PackageQuantity);
        } // !TestTradeLineItemUnitChargeFreePackageQuantity()

        [TestMethod]
        public void TestApplicableTradeDeliveryTermsExists()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();
            desc.ApplicableTradeDeliveryTermsCode = TradeDeliveryTermCodes.CFR;

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(Profile.Extended, loadedInvoice.Profile);
            Assert.AreEqual(TradeDeliveryTermCodes.CFR, loadedInvoice.ApplicableTradeDeliveryTermsCode);
        } // !TestSellerOrderReferencedDocument()

        [TestMethod]
        public void TestApplicableTradeDeliveryTermsIsNull()
        {
            var uuid = System.Guid.NewGuid().ToString();
            var issueDateTime = DateTime.Today;

            var desc = this._InvoiceProvider.CreateInvoice();

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);

            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var text = reader.ReadToEnd();

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(Profile.Extended, loadedInvoice.Profile);
            Assert.IsNull(loadedInvoice.ApplicableTradeDeliveryTermsCode);
        } // !TestSellerOrderReferencedDocument()


        [TestMethod]
        public void TestInvoiceExemptions()
        {
            var path = @"..\..\..\..\documentation\zugferd23de\Beispiele\4. EXTENDED\EXTENDED_InnergemeinschLieferungMehrereBestellungen\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            var tax = desc.GetApplicableTradeTaxes().First();

            Assert.AreEqual("Kein Ausweis der Umsatzsteuer bei innergemeinschaftlichen Lieferungen", tax.ExemptionReason);
            Assert.AreEqual(TaxCategoryCodes.K, tax.CategoryCode);
            Assert.AreEqual(TaxTypes.VAT, tax.TypeCode);
            Assert.AreEqual(0m, tax.Percent);
            Assert.IsNull(tax.ExemptionReasonCode);

            var tradeLineItems = desc.GetTradeLineItems();

            foreach (var tradeLineItem in tradeLineItems)
            {
                Assert.AreEqual("Kein Ausweis der Umsatzsteuer bei innergemeinschaftlichen Lieferungen", tradeLineItem.TaxExemptionReason);
                Assert.AreEqual(TaxCategoryCodes.K, tradeLineItem.TaxCategoryCode);
                Assert.AreEqual(TaxTypes.VAT, tradeLineItem.TaxType);
                Assert.AreEqual(0m, tradeLineItem.TaxPercent);
                Assert.IsNull(tradeLineItem.TaxExemptionReasonCode);
            }

            tax.ExemptionReason = "Steuerfreie innergemeinschaftlichen Lieferung";
            tax.ExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_IC;

            desc.GetTradeLineItems().ForEach(x => x.TaxExemptionReason = "Steuerfreie innergemeinschaftlichen Lieferung");
            desc.GetTradeLineItems().ForEach(x => x.TaxExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_IC);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var taxLoaded = loadedInvoice.GetApplicableTradeTaxes().First();

            Assert.AreEqual("Steuerfreie innergemeinschaftlichen Lieferung", taxLoaded.ExemptionReason);
            Assert.AreEqual(TaxCategoryCodes.K, taxLoaded.CategoryCode);
            Assert.AreEqual(TaxTypes.VAT, taxLoaded.TypeCode);
            Assert.AreEqual(0m, taxLoaded.Percent);
            Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_IC, taxLoaded.ExemptionReasonCode);

            var tradeLineItemsLoaded = loadedInvoice.GetTradeLineItems();

            foreach (var tradeLineItem in tradeLineItems)
            {
                Assert.AreEqual("Steuerfreie innergemeinschaftlichen Lieferung", tradeLineItem.TaxExemptionReason);
                Assert.AreEqual(TaxCategoryCodes.K, tradeLineItem.TaxCategoryCode);
                Assert.AreEqual(TaxTypes.VAT, tradeLineItem.TaxType);
                Assert.AreEqual(0m, tradeLineItem.TaxPercent);
                Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_IC, tradeLineItem.TaxExemptionReasonCode);
            }

        } // !TestInvoiceExemptions()


        [TestMethod]
        public void TestOriginTradeCountry()
        {
            var desc = this._InvoiceProvider.CreateInvoice();

            desc.TradeLineItems[0].OriginTradeCountry = CountryCodes.DE;

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Extended);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            List<TradeLineItem> items = loadedInvoice.GetTradeLineItems();

            Assert.IsNotNull(items[0].OriginTradeCountry);
            Assert.AreEqual(CountryCodes.DE, items[0].OriginTradeCountry);
        } // !TestOriginTradeCountry()


        [TestMethod]
        public void TestLoadingCurrency()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(CurrencyCodes.EUR, desc.Currency);
            Assert.IsNull(desc.TaxCurrency);
        } // !TestLoadingCurrency()


        [TestMethod]
        public void TestLoadingSellerCountry()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(CountryCodes.DE, desc.Seller.Country);
        } // !TestLoadingSellerCountry()


        [TestMethod]
        public void TestLoadingBuyerCountry()
        {
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(CountryCodes.DE, desc.Buyer.Country);
        } // !TestLoadingSellerCountry()


        [TestMethod]
        public void TestLoadingInvoiceType()
        {
            // load standrd invoice
            var path = @"..\..\..\..\demodata\zugferd21\zugferd_2p1_EXTENDED_Warenrechnung-factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);
            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(InvoiceType.Invoice, desc.Type);

            // load correction
            path = @"..\..\..\..\documentation\zugferd23en\Examples\4. EXTENDED\EXTENDED_Rechnungskorrektur\factur-x.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);
            desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(InvoiceType.Correction, desc.Type);
        } // !TestLoadingInvoiceType()


        [TestMethod]
        public void TestNonRSMInvoice()
        {
            var path = @"..\..\..\..\demodata\xRechnung\non_rsm_zugferd-invoice.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.Extended, desc.Profile);
            Assert.AreEqual("47110818", desc.InvoiceNo);
            Assert.AreEqual(desc.InvoiceDate, new DateTime(2018, 10, 31));
        } // !TestNonRSMInvoice()


        [TestMethod]
        public void TestRSMInvoice()
        {
            var path = @"..\..\..\..\demodata\xRechnung\xRechnung CII.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.XRechnung1, desc.Profile);
            Assert.AreEqual("0815-99-1-a", desc.InvoiceNo);
            Assert.AreEqual(desc.InvoiceDate, new DateTime(2020, 06, 21));
        } // !TestRSMInvoice()        

        [TestMethod]
        public void TestAccountingCost()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471103",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2025, 11, 11)
            };
            d.AddReceivableSpecifiedTradeAccountingAccount("BRE");

            using var stream = new MemoryStream();
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            stream.Seek(0, SeekOrigin.Begin);

            var d2 = InvoiceDescriptor.Load(stream);
            Assert.Contains(account => account.TradeAccountID == "BRE", d2.GetReceivableSpecifiedTradeAccountingAccounts());
        } // !TestAccountingCost()


        [TestMethod]
        public void TestAlternateNamespace()
        {
            var path = @"..\..\..\..\demodata\zugferd22\zugferd_23_namespace.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoice = InvoiceDescriptor.Load(path);

            // test random fields
            Assert.AreEqual(invoice.InvoiceDate, new DateTime(2025, 10, 24));
            Assert.AreEqual("0000000016", invoice.InvoiceNo);
        } // !TestAlternateNamespace()


        [TestMethod]
        public void TestLocalNamespace()
        {
            var path = @"..\..\..\..\demodata\zugferd22\zugferd_23_local_namespaces.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var invoice = InvoiceDescriptor.Load(path);
            Assert.AreEqual(Profile.Extended, invoice.Profile);
        } // !TestLocalNamespace()        
    }
}
