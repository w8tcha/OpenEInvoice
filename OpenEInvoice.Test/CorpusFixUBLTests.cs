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

namespace OpenEInvoice.Test
{
    /// <summary>
    /// Regression tests for data that got lost or altered when UBL invoices were read and written again.
    /// </summary>
    [TestClass]
    public class CorpusFixUBLTests : TestBase
    {
        private static MemoryStream _SaveAsUBL(InvoiceDescriptor desc)
        {
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);
            return ms;
        } // !_SaveAsUBL()


        private static XmlDocument _SaveAsUBL(InvoiceDescriptor desc, out XmlNamespaceManager nsmgr)
        {
            var doc = new XmlDocument();
            doc.Load(_SaveAsUBL(desc));
            nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
            return doc;
        } // !_SaveAsUBL()


        private static InvoiceDescriptor _RoundTrip(InvoiceDescriptor desc)
        {
            return InvoiceDescriptor.Load(_SaveAsUBL(desc));
        } // !_RoundTrip()


        private static InvoiceDescriptor _LoadUBL(string xml)
        {
            return InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
        } // !_LoadUBL()


        private static string _MinimalInvoice(string headerContent, string lineContent = "")
        {
            return $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <ubl:Invoice xmlns:ubl="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
                  <cbc:CustomizationID>urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0</cbc:CustomizationID>
                  <cbc:ID>471102</cbc:ID>
                  <cbc:IssueDate>2024-01-01</cbc:IssueDate>
                  <cbc:InvoiceTypeCode>380</cbc:InvoiceTypeCode>
                  <cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode>
                {headerContent}
                  <cac:InvoiceLine>
                    <cbc:ID>1</cbc:ID>
                    <cbc:InvoicedQuantity unitCode="H87">1</cbc:InvoicedQuantity>
                    <cbc:LineExtensionAmount currencyID="EUR">10.00</cbc:LineExtensionAmount>
                {lineContent}
                    <cac:Item>
                      <cbc:Name>Item</cbc:Name>
                      <cac:ClassifiedTaxCategory>
                        <cbc:ID>S</cbc:ID>
                        <cbc:Percent>19</cbc:Percent>
                        <cac:TaxScheme><cbc:ID>VAT</cbc:ID></cac:TaxScheme>
                      </cac:ClassifiedTaxCategory>
                    </cac:Item>
                    <cac:Price><cbc:PriceAmount currencyID="EUR">10.00</cbc:PriceAmount></cac:Price>
                  </cac:InvoiceLine>
                </ubl:Invoice>
                """;
        } // !_MinimalInvoice()


        [TestMethod]
        public void TestPaymentTermsDescriptionIsStableOverRoundTrips()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var expected = desc.GetTradePaymentTerms()[0].Description;

            var desc2 = _RoundTrip(desc);
            var desc3 = _RoundTrip(desc2);

            Assert.AreEqual(expected, desc2.GetTradePaymentTerms()[0].Description);
            Assert.AreEqual(expected, desc3.GetTradePaymentTerms()[0].Description);
        } // !TestPaymentTermsDescriptionIsStableOverRoundTrips()


        [TestMethod]
        public void TestMultiplePaymentTermsAreStableOverRoundTrips()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.AddTradePaymentTerms("#SKONTO#TAGE=7#PROZENT=2.00#");
            var expected = $"{desc.GetTradePaymentTerms()[0].Description}\n#SKONTO#TAGE=7#PROZENT=2.00#";

            var desc2 = _RoundTrip(desc);
            var desc3 = _RoundTrip(desc2);

            Assert.AreEqual(expected, desc2.GetTradePaymentTerms()[0].Description);
            Assert.AreEqual(expected, desc3.GetTradePaymentTerms()[0].Description);
        } // !TestMultiplePaymentTermsAreStableOverRoundTrips()


        [TestMethod]
        public void TestReaderTrimsFormattingWhitespaceOfPaymentTerms()
        {
            var desc = _LoadUBL(_MinimalInvoice("""
                  <cac:PaymentTerms>
                    <cbc:Note>
                      Zahlbar sofort ohne Abzug.
                    </cbc:Note>
                  </cac:PaymentTerms>
                """));

            Assert.AreEqual("Zahlbar sofort ohne Abzug.", desc.GetTradePaymentTerms()[0].Description);
        } // !TestReaderTrimsFormattingWhitespaceOfPaymentTerms()


        [TestMethod]
        public void TestPayeeIsWrittenAndRead()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Payee = new Party()
            {
                Name = "Abweichender Zahlungsempfänger",
                ID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                SpecifiedLegalOrganization = new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001987658")
            };

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var payeeNode = doc.SelectSingleNode("/*/cac:PayeeParty", nsmgr);
            Assert.IsNotNull(payeeNode);
            Assert.AreEqual("Abweichender Zahlungsempfänger", payeeNode.SelectSingleNode("cac:PartyName/cbc:Name", nsmgr)?.InnerText);
            Assert.AreEqual("0088", payeeNode.SelectSingleNode("cac:PartyIdentification/cbc:ID/@schemeID", nsmgr)?.Value);
            Assert.AreEqual("4000001987658", payeeNode.SelectSingleNode("cac:PartyLegalEntity/cbc:CompanyID", nsmgr)?.InnerText);

            // UBL sequence: AccountingCustomerParty, PayeeParty, ..., Delivery
            var names = doc.DocumentElement!.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.AreEqual(names.IndexOf("AccountingCustomerParty") + 1, names.IndexOf("PayeeParty"));

            var desc2 = _RoundTrip(desc);
            Assert.IsNotNull(desc2.Payee);
            Assert.AreEqual("Abweichender Zahlungsempfänger", desc2.Payee.Name);
            Assert.AreEqual("4000001123452", desc2.Payee.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, desc2.Payee.GlobalID.SchemeID);
            Assert.AreEqual("4000001987658", desc2.Payee.SpecifiedLegalOrganization.ID.ID);
        } // !TestPayeeIsWrittenAndRead()


        [TestMethod]
        public void TestNoteSubjectCodeIsWrittenAndRead()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Notes.Clear();
            desc.AddNote("Das ist eine Testrechnung", SubjectCodes.ADU);
            desc.AddNote("Ohne Betreff");

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var notes = doc.SelectNodes("/*/cbc:Note", nsmgr)!;
            Assert.AreEqual("#ADU#Das ist eine Testrechnung", notes[0]!.InnerText);
            Assert.AreEqual("Ohne Betreff", notes[1]!.InnerText);

            var desc2 = _RoundTrip(desc);
            Assert.AreEqual(SubjectCodes.ADU, desc2.Notes[0].SubjectCode);
            Assert.AreEqual("Das ist eine Testrechnung", desc2.Notes[0].Content);
            Assert.IsNull(desc2.Notes[1].SubjectCode);
            Assert.AreEqual("Ohne Betreff", desc2.Notes[1].Content);
        } // !TestNoteSubjectCodeIsWrittenAndRead()


        [TestMethod]
        public void TestNoteContainingHashIsReadCompletely()
        {
            var desc = _LoadUBL(_MinimalInvoice("""
                  <cbc:Note>#AAI#Bestellung #4711 vom 01.01.2024</cbc:Note>
                  <cbc:Note>Ref#123#Lieferung</cbc:Note>
                """));

            Assert.AreEqual(SubjectCodes.AAI, desc.Notes[0].SubjectCode);
            Assert.AreEqual("Bestellung #4711 vom 01.01.2024", desc.Notes[0].Content);
            Assert.IsNull(desc.Notes[1].SubjectCode);
            Assert.AreEqual("Ref#123#Lieferung", desc.Notes[1].Content);
        } // !TestNoteContainingHashIsReadCompletely()


        [TestMethod]
        public void TestEmptyContractDocumentReferenceIsNotRead()
        {
            var xml = _MinimalInvoice("""
                  <cac:ContractDocumentReference>
                    <cbc:ID/>
                  </cac:ContractDocumentReference>
                """);
            var desc = _LoadUBL(xml);
            Assert.IsNull(desc.ContractReferencedDocument);

            desc = _LoadUBL(xml.Replace("<cbc:ID/>", "<cbc:ID>C-42</cbc:ID>"));
            Assert.AreEqual("C-42", desc.ContractReferencedDocument?.ID);
            Assert.AreEqual("C-42", _RoundTrip(desc).ContractReferencedDocument?.ID);
        } // !TestEmptyContractDocumentReferenceIsNotRead()


        [TestMethod]
        public void TestShipToAddressLinesAreWrittenToTheirOwnElements()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.ShipTo = new Party()
            {
                Name = "Lager",
                Street = "Hauptstraße 1",
                Street2 = "4. OG",
                AddressLine3 = "Hintereingang",
                City = "München",
                Postcode = "80333",
                Country = CountryCodes.DE
            };

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var address = doc.SelectSingleNode("/*/cac:Delivery/cac:DeliveryLocation/cac:Address", nsmgr)!;
            Assert.AreEqual("4. OG", address.SelectSingleNode("cbc:AdditionalStreetName", nsmgr)?.InnerText);
            Assert.AreEqual("Hintereingang", address.SelectSingleNode("cac:AddressLine/cbc:Line", nsmgr)?.InnerText);
            var childNames = address.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            CollectionAssert.AreEqual(new[] { "StreetName", "AdditionalStreetName", "CityName", "PostalZone", "AddressLine", "Country" }, childNames);

            var desc2 = _RoundTrip(desc);
            Assert.AreEqual("4. OG", desc2.ShipTo.Street2);
            Assert.AreEqual("Hintereingang", desc2.ShipTo.AddressLine3);
        } // !TestShipToAddressLinesAreWrittenToTheirOwnElements()


        [TestMethod]
        public void TestShipToLocationIdentifierKeepsScheme()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.ShipTo = new Party()
            {
                Name = "Lager",
                ID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
                City = "München",
                Country = CountryCodes.DE
            };

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var idNode = doc.SelectSingleNode("/*/cac:Delivery/cac:DeliveryLocation/cbc:ID", nsmgr);
            Assert.AreEqual("4000001123452", idNode?.InnerText);
            Assert.AreEqual("0088", idNode?.Attributes?["schemeID"]?.Value);

            var desc2 = _RoundTrip(desc);
            Assert.AreEqual("4000001123452", desc2.ShipTo.ID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, desc2.ShipTo.ID.SchemeID);

            // a location identifier only given as global id is written as well
            desc.ShipTo.ID = null;
            desc.ShipTo.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658");
            doc = _SaveAsUBL(desc, out nsmgr);
            Assert.AreEqual("4000001987658", doc.SelectSingleNode("/*/cac:Delivery/cac:DeliveryLocation/cbc:ID", nsmgr)?.InnerText);
        } // !TestShipToLocationIdentifierKeepsScheme()


        [TestMethod]
        public void TestLineStandardItemIdentificationIsWritten()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var line = desc.GetTradeLineItems()[0];
            Assert.AreEqual("4012345001235", line.GlobalID.ID);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var item = doc.SelectSingleNode("(/*/cac:InvoiceLine)[1]/cac:Item", nsmgr)!;
            var idNode = item.SelectSingleNode("cac:StandardItemIdentification/cbc:ID", nsmgr);
            Assert.AreEqual("4012345001235", idNode?.InnerText);
            Assert.AreEqual("0160", idNode?.Attributes?["schemeID"]?.Value);

            // UBL sequence: ..., SellersItemIdentification, StandardItemIdentification, ..., ClassifiedTaxCategory
            var names = item.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.IsLessThan(names.IndexOf("StandardItemIdentification"), names.IndexOf("SellersItemIdentification"));
            Assert.IsLessThan(names.IndexOf("ClassifiedTaxCategory"), names.IndexOf("StandardItemIdentification"));

            var line2 = _RoundTrip(desc).GetTradeLineItems()[0];
            Assert.AreEqual("4012345001235", line2.GlobalID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.EAN, line2.GlobalID.SchemeID);
        } // !TestLineStandardItemIdentificationIsWritten()


        [TestMethod]
        public void TestPaymentMeansInformationIsWrittenAsName()
        {
            var desc = InvoiceProvider.CreateInvoice();
            Assert.IsTrue(desc.AnyCreditorFinancialAccount());

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var code = doc.SelectSingleNode("/*/cac:PaymentMeans/cbc:PaymentMeansCode", nsmgr);
            Assert.AreEqual("58", code?.InnerText);
            Assert.AreEqual("Zahlung per SEPA Überweisung.", code?.Attributes?["name"]?.Value);
            Assert.AreEqual("Zahlung per SEPA Überweisung.", _RoundTrip(desc).PaymentMeans.Information);

            // without any account
            desc.CreditorBankAccounts.Clear();
            desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash, "Barzahlung");
            Assert.AreEqual("Barzahlung", _RoundTrip(desc).PaymentMeans.Information);
        } // !TestPaymentMeansInformationIsWrittenAsName()


        [TestMethod]
        public void TestLineOrderLineReferenceIsWrittenAndRead()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var line = desc.GetTradeLineItems()[0];
            line.SetOrderReferencedDocument("", null, "6171175.1");
            line.BillingPeriodStart = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var lineNode = doc.SelectSingleNode("(/*/cac:InvoiceLine)[1]", nsmgr)!;
            Assert.AreEqual("6171175.1", lineNode.SelectSingleNode("cac:OrderLineReference/cbc:LineID", nsmgr)?.InnerText);
            var names = lineNode.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.AreEqual(names.IndexOf("InvoicePeriod") + 1, names.IndexOf("OrderLineReference"));

            var line2 = _RoundTrip(desc).GetTradeLineItems()[0];
            Assert.AreEqual("6171175.1", line2.BuyerOrderReferencedDocument?.LineID);
        } // !TestLineOrderLineReferenceIsWrittenAndRead()


        [TestMethod]
        public void TestLineOrderLineReferenceWithOrderReferenceIsRead()
        {
            var desc = _LoadUBL(_MinimalInvoice("", """
                    <cac:OrderLineReference>
                      <cbc:LineID>7</cbc:LineID>
                      <cac:OrderReference>
                        <cbc:ID>PO-1</cbc:ID>
                        <cbc:IssueDate>2024-01-02</cbc:IssueDate>
                      </cac:OrderReference>
                    </cac:OrderLineReference>
                """));

            var reference = desc.GetTradeLineItems()[0].BuyerOrderReferencedDocument;
            Assert.AreEqual("7", reference?.LineID);
            Assert.AreEqual("PO-1", reference?.ID);
            Assert.AreEqual(new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified), reference?.IssueDateTime);
        } // !TestLineOrderLineReferenceWithOrderReferenceIsRead()


        [TestMethod]
        public void TestLineAccountingCostStaysOnLineLevel()
        {
            var desc = _LoadUBL(_MinimalInvoice("", """
                    <cbc:AccountingCost>BRE</cbc:AccountingCost>
                """));

            Assert.IsFalse(desc.AnyReceivableSpecifiedTradeAccountingAccounts());
            Assert.AreEqual("BRE", desc.GetTradeLineItems()[0].ReceivableSpecifiedTradeAccountingAccounts.Single().TradeAccountID);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            Assert.IsNull(doc.SelectSingleNode("/*/cbc:AccountingCost", nsmgr));
            var lineNode = doc.SelectSingleNode("/*/cac:InvoiceLine", nsmgr)!;
            Assert.AreEqual("BRE", lineNode.SelectSingleNode("cbc:AccountingCost", nsmgr)?.InnerText);
            var names = lineNode.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.AreEqual(names.IndexOf("LineExtensionAmount") + 1, names.IndexOf("AccountingCost"));
        } // !TestLineAccountingCostStaysOnLineLevel()


        [TestMethod]
        public void TestDocumentLevelAllowancesAndChargesKeepTheirOrder()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeAllowanceCharges.Clear();
            desc.AddTradeCharge(null, CurrencyCodes.EUR, 5m, null, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
            desc.AddTradeAllowance(null, CurrencyCodes.EUR, 2m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var indicators = doc.SelectNodes("/*/cac:AllowanceCharge/cbc:ChargeIndicator", nsmgr)!.Cast<XmlNode>().Select(n => n.InnerText).ToList();
            CollectionAssert.AreEqual(new[] { "true", "false" }, indicators);

            var desc2 = _RoundTrip(desc);
            Assert.IsInstanceOfType<TradeCharge>(desc2.TradeAllowanceCharges[0]);
            Assert.IsInstanceOfType<TradeAllowance>(desc2.TradeAllowanceCharges[1]);
        } // !TestDocumentLevelAllowancesAndChargesKeepTheirOrder()


        [TestMethod]
        public void TestBusinessProcessIsWrittenAsProfileID()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:selfbilling:01:1.0";

            var doc = _SaveAsUBL(desc, out var nsmgr);
            Assert.AreEqual("urn:fdc:peppol.eu:2017:poacc:selfbilling:01:1.0", doc.SelectSingleNode("/*/cbc:ProfileID", nsmgr)?.InnerText);
            Assert.AreEqual("urn:fdc:peppol.eu:2017:poacc:selfbilling:01:1.0", _RoundTrip(desc).BusinessProcess);

            desc.BusinessProcess = null;
            doc = _SaveAsUBL(desc, out nsmgr);
            Assert.AreEqual("urn:fdc:peppol.eu:2017:poacc:billing:01:1.0", doc.SelectSingleNode("/*/cbc:ProfileID", nsmgr)?.InnerText);
        } // !TestBusinessProcessIsWrittenAsProfileID()


        [TestMethod]
        [DataRow("AAA")]
        [DataRow("FC")]
        [DataRow("TAX")]
        [DataRow("ID")]
        public void TestNonVatTaxSchemeIsReadAsTaxRegistration(string taxScheme)
        {
            var desc = _LoadUBL(_MinimalInvoice($"""
                  <cac:AccountingSupplierParty>
                    <cac:Party>
                      <cac:PostalAddress><cac:Country><cbc:IdentificationCode>DE</cbc:IdentificationCode></cac:Country></cac:PostalAddress>
                      <cac:PartyTaxScheme>
                        <cbc:CompanyID>DE123456789</cbc:CompanyID>
                        <cac:TaxScheme><cbc:ID>VAT</cbc:ID></cac:TaxScheme>
                      </cac:PartyTaxScheme>
                      <cac:PartyTaxScheme>
                        <cbc:CompanyID>201/113/40209</cbc:CompanyID>
                        <cac:TaxScheme><cbc:ID>{taxScheme}</cbc:ID></cac:TaxScheme>
                      </cac:PartyTaxScheme>
                      <cac:PartyLegalEntity><cbc:RegistrationName>Seller</cbc:RegistrationName></cac:PartyLegalEntity>
                    </cac:Party>
                  </cac:AccountingSupplierParty>
                """));

            Assert.AreEqual(TaxRegistrationSchemeID.VA, desc.SellerTaxRegistration[0].SchemeID);
            Assert.AreEqual(TaxRegistrationSchemeID.FC, desc.SellerTaxRegistration[1].SchemeID);
            Assert.AreEqual("201/113/40209", desc.SellerTaxRegistration[1].No);

            desc.SetSellerContact(name: "Max Mustermann", emailAddress: "max@example.com", phoneno: "+49891234567"); // required by XRechnung (BR-DE-2)
            var doc = _SaveAsUBL(desc, out var nsmgr);
            var schemes = doc.SelectNodes("//cac:AccountingSupplierParty//cac:PartyTaxScheme/cac:TaxScheme/cbc:ID", nsmgr)!.Cast<XmlNode>().Select(n => n.InnerText).ToList();
            CollectionAssert.DoesNotContain(schemes, "Unknown");
        } // !TestNonVatTaxSchemeIsReadAsTaxRegistration()


        [TestMethod]
        public void TestTaxRepresentativeNameAndVatIdentifierAreWritten()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.SellerTaxRepresentative = new Party()
            {
                Name = "Tax Rep GmbH",
                Postcode = "12345",
                City = "Berlin",
                Country = CountryCodes.DE
            };
            desc.AddSellerTaxRepresentativeTaxRegistration("DE999999999", TaxRegistrationSchemeID.VA);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            var taxRep = doc.SelectSingleNode("/*/cac:TaxRepresentativeParty", nsmgr)!;
            Assert.AreEqual("Tax Rep GmbH", taxRep.SelectSingleNode("cac:PartyName/cbc:Name", nsmgr)?.InnerText); // BR-18
            Assert.AreEqual("DE999999999", taxRep.SelectSingleNode("cac:PartyTaxScheme[cac:TaxScheme/cbc:ID='VAT']/cbc:CompanyID", nsmgr)?.InnerText); // BR-56
            Assert.IsNull(taxRep.SelectSingleNode("cac:PartyLegalEntity", nsmgr));
            var names = taxRep.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            CollectionAssert.AreEqual(new[] { "PartyName", "PostalAddress", "PartyTaxScheme" }, names);

            var desc2 = _RoundTrip(desc);
            Assert.AreEqual("Tax Rep GmbH", desc2.SellerTaxRepresentative.Name);
            Assert.AreEqual(1, desc2.SellerTaxRepresentativeTaxRegistration.Count);
            Assert.AreEqual("DE999999999", desc2.SellerTaxRepresentativeTaxRegistration[0].No);
            Assert.AreEqual(TaxRegistrationSchemeID.VA, desc2.SellerTaxRepresentativeTaxRegistration[0].SchemeID);
        } // !TestTaxRepresentativeNameAndVatIdentifierAreWritten()


        [TestMethod]
        [DataRow(InvoiceType.Invoice)]
        [DataRow(InvoiceType.CreditNote)]
        public void TestTenderOrLotReferenceIsWrittenAsOriginatorDocumentReference(InvoiceType type)
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Type = type;
            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject() { ID = "P1", Name = "Project 1" };
            desc.AddAdditionalReferencedDocument("Vergabe-und Losreferenz", AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            Assert.AreEqual("Vergabe-und Losreferenz", doc.SelectSingleNode("/*/cac:OriginatorDocumentReference/cbc:ID", nsmgr)?.InnerText);
            Assert.IsNull(doc.SelectSingleNode("/*/cac:AdditionalDocumentReference[cbc:ID='Vergabe-und Losreferenz']", nsmgr));

            // UBL sequence: ..., OriginatorDocumentReference, ContractDocumentReference, AdditionalDocumentReference, ...
            var names = doc.DocumentElement!.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.IsLessThan(names.IndexOf("AccountingSupplierParty"), names.IndexOf("OriginatorDocumentReference"));
            Assert.IsGreaterThan(names.IndexOf("BuyerReference"), names.IndexOf("OriginatorDocumentReference"));

            var desc2 = _RoundTrip(desc);
            var tenderReferences = desc2.AdditionalReferencedDocuments.Where(d => d.TypeCode == AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse).ToList();
            Assert.HasCount(1, tenderReferences);
            Assert.AreEqual("Vergabe-und Losreferenz", tenderReferences[0].ID);
            Assert.AreEqual("P1", desc2.SpecifiedProcuringProject?.ID);
        } // !TestTenderOrLotReferenceIsWrittenAsOriginatorDocumentReference()


        [TestMethod]
        public void TestSubLineDataIsNotReadIntoParentLine()
        {
            var xml = _MinimalInvoice("").Replace("""
                    <cac:Price><cbc:PriceAmount currencyID="EUR">10.00</cbc:PriceAmount></cac:Price>
                """, """
                    <cac:Price><cbc:PriceAmount currencyID="EUR">10.00</cbc:PriceAmount></cac:Price>
                    <cac:SubInvoiceLine>
                      <cbc:ID>1.1</cbc:ID>
                      <cbc:Note>Sub line note</cbc:Note>
                      <cbc:InvoicedQuantity unitCode="H87">2</cbc:InvoicedQuantity>
                      <cbc:LineExtensionAmount currencyID="EUR">10.00</cbc:LineExtensionAmount>
                      <cac:Item>
                        <cbc:Description>Sub line description</cbc:Description>
                        <cbc:Name>Sub item</cbc:Name>
                        <cac:CommodityClassification><cbc:ItemClassificationCode listID="IB">0721-880X</cbc:ItemClassificationCode></cac:CommodityClassification>
                        <cac:ClassifiedTaxCategory>
                          <cbc:ID>S</cbc:ID>
                          <cbc:Percent>19</cbc:Percent>
                          <cac:TaxScheme><cbc:ID>VAT</cbc:ID></cac:TaxScheme>
                        </cac:ClassifiedTaxCategory>
                        <cac:AdditionalItemProperty><cbc:Name>Farbe</cbc:Name><cbc:Value>Blau</cbc:Value></cac:AdditionalItemProperty>
                      </cac:Item>
                      <cac:Price><cbc:PriceAmount currencyID="EUR">5.00</cbc:PriceAmount></cac:Price>
                    </cac:SubInvoiceLine>
                """);
            Assert.Contains("SubInvoiceLine", xml);

            var desc = _LoadUBL(xml);
            var parent = desc.GetTradeLineItems().Single(l => l.AssociatedDocument.LineID == "1");
            var sub = desc.GetTradeLineItems().Single(l => l.AssociatedDocument.LineID == "1.1");

            Assert.IsEmpty(parent.AssociatedDocument.Notes);
            Assert.IsEmpty(parent.GetDesignatedProductClassifications());
            Assert.IsEmpty(parent.ApplicableProductCharacteristics);
            Assert.IsTrue(string.IsNullOrEmpty(parent.Description));

            Assert.AreEqual("Sub line note", sub.AssociatedDocument.Notes.Single().Content);
            Assert.AreEqual("0721-880X", sub.GetDesignatedProductClassifications().Single().ClassCode);
            Assert.AreEqual("Blau", sub.ApplicableProductCharacteristics.Single().Value);
            Assert.AreEqual("Sub line description", sub.Description);
            Assert.AreEqual(2m, sub.BilledQuantity);
        } // !TestSubLineDataIsNotReadIntoParentLine()


        [TestMethod]
        public void TestCreditNoteDueDateIsWrittenAsPaymentDueDate()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Type = InvoiceType.CreditNote;
            desc.PaymentTerms.Clear();
            desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen", new DateTime(2024, 2, 15, 0, 0, 0, DateTimeKind.Unspecified));
            desc.PaymentReference = "REF-1";

            var doc = _SaveAsUBL(desc, out var nsmgr);
            Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
            Assert.IsNull(doc.SelectSingleNode("/*/cbc:DueDate", nsmgr));
            var paymentMeans = doc.SelectSingleNode("/*/cac:PaymentMeans", nsmgr)!;
            Assert.AreEqual("2024-02-15", paymentMeans.SelectSingleNode("cbc:PaymentDueDate", nsmgr)?.InnerText);
            var names = paymentMeans.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            Assert.AreEqual(names.IndexOf("PaymentMeansCode") + 1, names.IndexOf("PaymentDueDate"));
            Assert.AreEqual(names.IndexOf("PaymentDueDate") + 1, names.IndexOf("PaymentID"));

            Assert.AreEqual(new DateTime(2024, 2, 15, 0, 0, 0, DateTimeKind.Unspecified), _RoundTrip(desc).GetTradePaymentTerms()[0].DueDate);
        } // !TestCreditNoteDueDateIsWrittenAsPaymentDueDate()


        [TestMethod]
        public void TestFinancialCardRoundTrip()
        {
            // with creditor account
            var desc = InvoiceProvider.CreateInvoice();
            desc.SetPaymentMeansBankCard("123456", "Max Mustermann", "Kartenzahlung");
            var desc2 = _RoundTrip(desc);
            Assert.AreEqual(PaymentMeansTypeCodes.BankCard, desc2.PaymentMeans.TypeCode);
            Assert.AreEqual("123456", desc2.PaymentMeans.FinancialCard?.Id);
            Assert.AreEqual("Max Mustermann", desc2.PaymentMeans.FinancialCard?.CardholderName);

            // without any account
            desc.CreditorBankAccounts.Clear();
            desc2 = _RoundTrip(desc);
            Assert.AreEqual("123456", desc2.PaymentMeans.FinancialCard?.Id);
            Assert.AreEqual("Kartenzahlung", desc2.PaymentMeans.Information);
        } // !TestFinancialCardRoundTrip()


        [TestMethod]
        public void TestBillingReferenceRoundTrip()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.AddInvoiceReferencedDocument("RE-2023-1", new DateTime(2023, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));
            desc.AddInvoiceReferencedDocument("RE-2023-2", new DateTime(2023, 12, 2, 0, 0, 0, DateTimeKind.Unspecified));

            var doc = _SaveAsUBL(desc, out var nsmgr);
            // only one preceding invoice reference is allowed in UBL
            Assert.AreEqual(1, doc.SelectNodes("/*/cac:BillingReference/cac:InvoiceDocumentReference", nsmgr)!.Count);

            var references = _RoundTrip(desc).GetInvoiceReferencedDocuments();
            Assert.HasCount(1, references);
            Assert.AreEqual("RE-2023-1", references[0].ID);
            Assert.AreEqual(new DateTime(2023, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), references[0].IssueDateTime);
        } // !TestBillingReferenceRoundTrip()


        [TestMethod]
        public void TestAllowanceChargeReasonCodesRoundTrip()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeAllowanceCharges.Clear();
            desc.AddTradeCharge(100m, CurrencyCodes.EUR, 5m, "Werbung", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.Advertising);
            desc.AddTradeAllowance(100m, CurrencyCodes.EUR, 2m, "Bonus", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.OtherBonus);
            var line = desc.GetTradeLineItems()[0];
            line.AddSpecifiedTradeCharge(CurrencyCodes.EUR, 10m, 1m, 10m, "Werbung", ChargeReasonCodes.Advertising);
            line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 10m, 1m, 10m, "Bonus", AllowanceReasonCodes.OtherBonus);

            var desc2 = _RoundTrip(desc);
            Assert.AreEqual(ChargeReasonCodes.Advertising, desc2.GetTradeCharges().Single().ReasonCode);
            Assert.AreEqual(AllowanceReasonCodes.OtherBonus, desc2.GetTradeAllowances().Single().ReasonCode);
            var line2 = desc2.GetTradeLineItems()[0];
            Assert.AreEqual(ChargeReasonCodes.Advertising, line2.GetSpecifiedTradeCharges().Single(c => c.Reason == "Werbung").ReasonCode);
            Assert.AreEqual(AllowanceReasonCodes.OtherBonus, line2.GetSpecifiedTradeAllowances().Single(a => a.Reason == "Bonus").ReasonCode);
        } // !TestAllowanceChargeReasonCodesRoundTrip()


        [TestMethod]
        public void TestCreditNoteSubLinesAndBuyerItemIdRoundTrip()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Type = InvoiceType.CreditNote;
            var lines = desc.GetTradeLineItems();
            lines[0].BuyerAssignedID = "B-4711";
            lines[1].SetParentLineId(lines[0].AssociatedDocument.LineID);

            var doc = _SaveAsUBL(desc, out var nsmgr);
            Assert.AreEqual(1, doc.SelectNodes("/*/cac:CreditNoteLine/cac:SubCreditNoteLine", nsmgr)!.Count);
            Assert.AreEqual("B-4711", doc.SelectSingleNode("/*/cac:CreditNoteLine/cac:Item/cac:BuyersItemIdentification/cbc:ID", nsmgr)?.InnerText);

            var lines2 = _RoundTrip(desc).GetTradeLineItems();
            Assert.HasCount(lines.Count, lines2);
            Assert.AreEqual("B-4711", lines2[0].BuyerAssignedID);
            Assert.AreEqual(lines[0].AssociatedDocument.LineID, lines2.Single(l => l.AssociatedDocument.LineID == lines[1].AssociatedDocument.LineID).AssociatedDocument.ParentLineID);
        } // !TestCreditNoteSubLinesAndBuyerItemIdRoundTrip()


        [TestMethod]
        public void TestSaveToNonSeekableStreamThrows()
        {
            var desc = InvoiceProvider.CreateInvoice();
            Assert.ThrowsExactly<IllegalStreamException>(() => desc.Save(new NonSeekableStream(), ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL));
        } // !TestSaveToNonSeekableStreamThrows()


        private sealed class NonSeekableStream : MemoryStream
        {
            public override bool CanSeek => false;
        }
    }
}
