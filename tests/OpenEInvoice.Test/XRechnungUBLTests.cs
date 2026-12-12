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
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice.Test
{
    [TestClass]
    public partial class XRechnungUBLTests : TestBase
    {
        private readonly ZUGFeRDVersion _Version = ZUGFeRDVersion.Version23;

        
        [TestMethod]
        public void TestParentLineId()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\xRechnung UBL.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            desc.TradeLineItems.Clear();
            desc.AdditionalReferencedDocuments.Clear();

            desc.AddTradeLineItem(
                lineID: "1",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 9.9m,
                grossUnitPrice: 9.9m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            desc.AddTradeLineItem(
                lineID: "2",
                name: "Abschlagsrechnungen",
                billedQuantity: 0m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: 0m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 0m,
                taxType: TaxTypes.VAT);

            var subTradeLineItem1 = desc.AddTradeLineItem(
                lineID: "2.1",
                name: "Abschlagsrechnung vom 01.01.2024",
                billedQuantity: -1m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: 500,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            subTradeLineItem1.SetParentLineId("2");

            var subTradeLineItem2 = desc.AddTradeLineItem(
                lineID: "2.2",
                name: "Abschlagsrechnung vom 20.01.2024",
                billedQuantity: -1m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: 500,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            subTradeLineItem2.SetParentLineId("2");

            var subTradeLineItem3 = desc.AddTradeLineItem(
                lineID: "2.2.1",
                name: "Abschlagsrechnung vom 10.01.2024",
                billedQuantity: -1m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: 100,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);
            subTradeLineItem3.SetParentLineId("2.2");

            desc.AddTradeLineItem(
                lineID: "3",
                name: "Joghurt Banane",
                billedQuantity: 50m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 5.5m,
                grossUnitPrice: 5.5m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 7.0m,
                taxType: TaxTypes.VAT);

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.HasCount(6, loadedInvoice.TradeLineItems);
            Assert.IsNull(loadedInvoice.TradeLineItems[0].AssociatedDocument.ParentLineID);
            Assert.IsNull(loadedInvoice.TradeLineItems[1].AssociatedDocument.ParentLineID);
            Assert.AreEqual("2", loadedInvoice.TradeLineItems[2].AssociatedDocument.ParentLineID);
            Assert.AreEqual("2", loadedInvoice.TradeLineItems[3].AssociatedDocument.ParentLineID);
            Assert.AreEqual("2.2", loadedInvoice.TradeLineItems[4].AssociatedDocument.ParentLineID);
            Assert.IsNull(loadedInvoice.TradeLineItems[5].AssociatedDocument.ParentLineID);
        }


        [TestMethod]
        public void TestTaxRepresentativePartyNoNestedPartyElement()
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

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            // Verify XML structure: TaxRepresentativeParty must NOT contain nested cac:Party
            var content = Encoding.UTF8.GetString(ms.ToArray());
            Assert.Contains("<cac:TaxRepresentativeParty>", content, "TaxRepresentativeParty element should exist");
            Assert.IsFalse(TaxRepresentativePartyWithPartyRegex().IsMatch(content),
                "TaxRepresentativeParty must not contain nested cac:Party element (UBL schema)");

            // Verify roundtrip
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNotNull(loadedInvoice.SellerTaxRepresentative);
            Assert.AreEqual("Tax Rep GmbH", loadedInvoice.SellerTaxRepresentative.Name);
        }


        [TestMethod]
        public void TestInvoiceCreation()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNull(loadedInvoice.Invoicee);
            Assert.IsNotNull(loadedInvoice.Seller);
            Assert.HasCount(2, loadedInvoice.Taxes);
            Assert.AreEqual("Max Mustermann", loadedInvoice.SellerContact.Name);
            Assert.IsNull(loadedInvoice.BuyerContact);
        } // !TestInvoiceCreation()


        [TestMethod]
        public void TestTradelineitemProductCharacterstics()
        {
            var desc = InvoiceProvider.CreateInvoice();

            desc.TradeLineItems[0].AddApplicableProductCharacteristic("Test Description", "1.5 kg");
            desc.TradeLineItems[0].AddApplicableProductCharacteristic("UBL Characterstics 2", "3 kg");

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.HasCount(2, loadedInvoice.TradeLineItems[0].ApplicableProductCharacteristics);
            Assert.AreEqual("Test Description", loadedInvoice.TradeLineItems[0].ApplicableProductCharacteristics[0].Description);
            Assert.AreEqual("3 kg", loadedInvoice.TradeLineItems[0].ApplicableProductCharacteristics[1].Value);
        } // !TestTradelineitemProductCharacterstics()

        [TestMethod]
        public void TestSpecialUnitCodes()
        {
            var desc = InvoiceProvider.CreateInvoice();

            desc.TradeLineItems[0].UnitCode = QuantityCodes._4G;
            desc.TradeLineItems[1].UnitCode = QuantityCodes.H87;

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(ms.ToArray());
            Assert.IsTrue(content.Contains("unitCode=\"H87\"", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(content.Contains("unitCode=\"4G\"", StringComparison.OrdinalIgnoreCase));

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.AreEqual(QuantityCodes._4G, loadedInvoice.TradeLineItems[0].UnitCode);
            Assert.AreEqual(QuantityCodes.H87, loadedInvoice.TradeLineItems[1].UnitCode);
        } // !TestSpecialUnitCodes()


        [TestMethod]
        public void TestTradelineitemAdditionalDocuments()
        {
            var desc = InvoiceProvider.CreateInvoice();

            desc.TradeLineItems[0].AddAdditionalReferencedDocument("testid", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, referenceTypeCode: ReferenceTypeCodes.ON);
            desc.TradeLineItems[0].AddAdditionalReferencedDocument("testid2", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, referenceTypeCode: ReferenceTypeCodes.ON);

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.IsNotNull(loadedInvoice.TradeLineItems);
            Assert.HasCount(2, loadedInvoice.TradeLineItems[0].GetAdditionalReferencedDocuments());
            Assert.AreEqual("testid", loadedInvoice.TradeLineItems[0].GetAdditionalReferencedDocuments()[0].ID);
            Assert.AreEqual("testid2", loadedInvoice.TradeLineItems[0].GetAdditionalReferencedDocuments()[1].ID);
        } // !TestTradelineitemAdditionalDocuments()


        /// <summary>
        /// https://github.com/stephanstapel/ZUGFeRD-csharp/issues/319
        /// </summary>
        [TestMethod]
        public void TestSkippingOfAllowanceChargeBasisAmount()
        {
            // actual values do not matter
            var basisAmount = 123.0m;
            var percent = 11.0m;
            var allowanceChargeBasisAmount = 121.0m;

            var desc = InvoiceProvider.CreateInvoice();
            desc.AddApplicableTradeTax(basisAmount, percent, basisAmount / 100m * percent, TaxTypes.LOC, TaxCategoryCodes.K, allowanceChargeBasisAmount);
            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var tax = loadedInvoice.Taxes.FirstOrDefault(t => t.TypeCode == TaxTypes.LOC);
            Assert.IsNotNull(tax);
            Assert.AreEqual(basisAmount, tax.BasisAmount);
            Assert.AreEqual(percent, tax.Percent);
            Assert.IsNull(tax.AllowanceChargeBasisAmount);
        } // !TestInvoiceCreation()


        [TestMethod]
        public void TestAllowanceChargeOnDocumentLevel()
        {
            var desc = InvoiceProvider.CreateInvoice();

            // Test Values            
            decimal? basisAmount = 123.45m;
            var currency = CurrencyCodes.EUR;
            var actualAmount = 12.34m;
            var reason = "Besondere Vereinbarung";
            var reasonCode = AllowanceReasonCodes.SpecialAgreement;
            var taxTypeCode = TaxTypes.VAT;
            var taxCategoryCode = TaxCategoryCodes.AA;
            var taxPercent = 19.0m;

            desc.AddTradeAllowance(basisAmount, currency, actualAmount, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var tradeAllowance = loadedInvoice.GetTradeAllowances().FirstOrDefault();

            Assert.IsNotNull(tradeAllowance);
            Assert.IsFalse(tradeAllowance.ChargeIndicator, message: "isDiscount");
            Assert.AreEqual(tradeAllowance.BasisAmount, basisAmount, message: "basisAmount");
            Assert.AreEqual(tradeAllowance.Currency, currency, message: "currency");
            Assert.AreEqual(tradeAllowance.Amount, actualAmount, message: "actualAmount");
            Assert.AreEqual(tradeAllowance.Reason, reason, message: "reason");
            Assert.AreEqual(tradeAllowance.ReasonCode, reasonCode, message: "reasonCode");
            Assert.AreEqual(tradeAllowance.Tax.TypeCode, taxTypeCode, message: "taxTypeCode");
            Assert.AreEqual(tradeAllowance.Tax.CategoryCode, taxCategoryCode, message: "taxCategoryCode");
            Assert.AreEqual(tradeAllowance.Tax.Percent, taxPercent, message: "taxPercent");





            var loadedAllowance = loadedInvoice.GetTradeAllowances().FirstOrDefault();

            Assert.IsNotNull(loadedAllowance);
            Assert.IsFalse(loadedAllowance.ChargeIndicator, message: "isDiscount");
            Assert.AreEqual(loadedAllowance.BasisAmount, basisAmount, message: "basisAmount");
            Assert.AreEqual(loadedAllowance.Currency, currency, message: "currency");
            Assert.AreEqual(loadedAllowance.Amount, actualAmount, message: "actualAmount");
            Assert.AreEqual(loadedAllowance.Reason, reason, message: "reason");
            Assert.AreEqual(loadedAllowance.ReasonCode, reasonCode, message: "reasonCode");
            Assert.AreEqual(loadedAllowance.Tax.TypeCode, taxTypeCode, message: "taxTypeCode");
            Assert.AreEqual(loadedAllowance.Tax.CategoryCode, taxCategoryCode, message: "taxCategoryCode");
            Assert.AreEqual(loadedAllowance.Tax.Percent, taxPercent, message: "taxPercent");

        } // !TestAllowanceChargeOnDocumentLevel


        [TestMethod]
        public void TestAllowanceChargePercentageOnDocumentLevel()
        {
            var desc = InvoiceProvider.CreateInvoice();

            // Test Values
            decimal? basisAmount = 123.45m;
            var currency = CurrencyCodes.EUR;
            var actualAmount = 12.34m;
            var chargePercentage = 10.0m;
            var reason = "Besondere Vereinbarung";
            var reasonCode = AllowanceReasonCodes.SpecialAgreement;
            var taxTypeCode = TaxTypes.VAT;
            var taxCategoryCode = TaxCategoryCodes.AA;
            var taxPercent = 19.0m;

            desc.AddTradeAllowance(basisAmount, currency, actualAmount, chargePercentage, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var loadedAllowance = loadedInvoice.GetTradeAllowances().FirstOrDefault();

            Assert.IsNotNull(loadedAllowance);
            Assert.AreEqual(basisAmount, loadedAllowance.BasisAmount, message: "basisAmount");
            Assert.AreEqual(loadedAllowance.Amount, actualAmount, message: "actualAmount");
            Assert.AreEqual(chargePercentage, loadedAllowance.ChargePercentage, message: "chargePercentage"); // BT-94
            Assert.AreEqual(reason, loadedAllowance.Reason, message: "reason");
        } // !TestAllowanceChargePercentageOnDocumentLevel


        /// <summary>
        /// BG-27, the allowance of the invoice line, which is not the discount of the item price (BT-147)
        /// </summary>
        [TestMethod]
        public void TestSpecifiedTradeAllowanceOnLineLevel()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.Clear();

            // Test Values
            var currency = CurrencyCodes.EUR;
            var netUnitPrice = 1950.0m;
            decimal? basisAmount = 1950.0m;
            var actualAmount = 780.0m;
            var chargePercentage = 40.0m;
            var reason = "Nachlass";
            var reasonCode = AllowanceReasonCodes.Discount;

            var item = desc.AddTradeLineItem(
                lineID: "1",
                name: "Ultraschallprüfung",
                billedQuantity: 1m,
                unitCode: QuantityCodes.C62,
                netUnitPrice: netUnitPrice,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            item.AddSpecifiedTradeAllowance(currency, basisAmount, actualAmount, chargePercentage, reason, reasonCode);

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var loadedItem = loadedInvoice.GetTradeLineItems()[0];
            var loadedAllowance = loadedItem.GetSpecifiedTradeAllowances().FirstOrDefault();

            Assert.IsNotNull(loadedAllowance);
            Assert.IsFalse(loadedAllowance.ChargeIndicator, message: "isDiscount");
            Assert.AreEqual(basisAmount, loadedAllowance.BasisAmount, message: "basisAmount"); // BT-137
            Assert.AreEqual(loadedAllowance.ActualAmount, actualAmount, message: "actualAmount"); // BT-136
            Assert.AreEqual(chargePercentage, loadedAllowance.ChargePercentage, message: "chargePercentage"); // BT-138
            Assert.AreEqual(reason, loadedAllowance.Reason, message: "reason");
            Assert.AreEqual(reasonCode, loadedAllowance.ReasonCode, message: "reasonCode");

            // an allowance of the invoice line says nothing about the price of the item
            Assert.IsEmpty(loadedItem.GetTradeAllowanceCharges());
            Assert.AreEqual(netUnitPrice, loadedItem.NetUnitPrice, message: "netUnitPrice");
            Assert.IsNull(loadedItem.GrossUnitPrice, message: "grossUnitPrice");
        } // !TestSpecifiedTradeAllowanceOnLineLevel


        /// <summary>
        /// BT-147 and BT-148, the discount of the item price, which is written inside cac:Price
        /// </summary>
        [TestMethod]
        public void TestPriceDiscountOnLineLevel()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.Clear();

            // Test Values
            var currency = CurrencyCodes.EUR;
            var netUnitPrice = 9.9m;
            var grossUnitPrice = 11.0m;
            var actualAmount = 1.1m;
            var reason = "Rabatt";

            var item = desc.AddTradeLineItem(
                lineID: "1",
                name: "Trennblätter A4",
                billedQuantity: 20m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: netUnitPrice,
                grossUnitPrice: grossUnitPrice,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19.0m,
                taxType: TaxTypes.VAT);

            item.AddTradeAllowance(currency, grossUnitPrice, actualAmount, reason, AllowanceReasonCodes.Discount);

            var ms = new MemoryStream();

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var loadedItem = loadedInvoice.GetTradeLineItems()[0];

            Assert.AreEqual(netUnitPrice, loadedItem.NetUnitPrice, message: "netUnitPrice"); // BT-146
            Assert.AreEqual(grossUnitPrice, loadedItem.GrossUnitPrice, message: "grossUnitPrice"); // BT-148

            var loadedAllowance = loadedItem.GetTradeAllowances().FirstOrDefault();

            Assert.IsNotNull(loadedAllowance);
            Assert.AreEqual(loadedAllowance.ActualAmount, actualAmount, message: "actualAmount"); // BT-147
            Assert.AreEqual(grossUnitPrice, loadedAllowance.BasisAmount, message: "basisAmount");

            // the discount of the price is not an allowance of the invoice line
            Assert.IsEmpty(loadedItem.GetSpecifiedTradeAllowances());
        } // !TestPriceDiscountOnLineLevel


        [TestMethod]
        public void TestInvoiceWithAttachment()
        {
            var desc = InvoiceProvider.CreateInvoice();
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

            desc.Save(ms, _Version, Profile.XRechnung, ZUGFeRDFormats.UBL);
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
        } // !TestInvoiceWithAttachment()


        [TestMethod]
        public void TestActualDeliveryDateWithoutDeliveryAddress()
        {
            var timestamp = new DateTime(2024, 08, 11, 0, 0, 0, DateTimeKind.Unspecified);
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.ActualDeliveryDate = timestamp;

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test the ActualDeliveryDate
            Assert.AreEqual(timestamp, loadedInvoice.ActualDeliveryDate);
            Assert.IsNull(loadedInvoice.ShipTo);
        } // !TestActualDeliveryDateWithoutDeliveryAddress()


        [TestMethod]
        public void TestActualDeliveryDateWithDeliveryAddress()
        {
            var timestamp = new DateTime(2024, 08, 11, 0, 0, 0, DateTimeKind.Unspecified);
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.ActualDeliveryDate = timestamp;

            var shipToID = "1234";
            var shipToName = "Test ShipTo Name";
            var shipToCountry = CountryCodes.DE;

            desc.ShipTo = new Party()
            {
                ID = new GlobalID()
                {
                    ID = shipToID
                },
                Name = shipToName,
                Country = shipToCountry
            };

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test the ActualDeliveryDate
            Assert.AreEqual(timestamp, loadedInvoice.ActualDeliveryDate);
            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.IsNotNull(loadedInvoice.ShipTo.ID);
            Assert.AreEqual(loadedInvoice.ShipTo.ID.ID, shipToID);
            Assert.AreEqual(loadedInvoice.ShipTo.Name, shipToName);
            Assert.AreEqual(loadedInvoice.ShipTo.Country, shipToCountry);
        } // !TestActualDeliveryDateWithDeliveryAddress()


        [TestMethod]
        public void TestActualDeliveryAddressWithoutDeliveryDate()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            // ActualDeliveryDate is set by the _InvoiceProvider, we are resetting it to the default value
            desc.ActualDeliveryDate = null;

            var shipToID = "1234";
            var shipToName = "Test ShipTo Name";
            var shipToCountry = CountryCodes.DE;

            desc.ShipTo = new Party()
            {
                ID = new GlobalID()
                {
                    ID = shipToID
                },
                Name = shipToName,
                Country = shipToCountry
            };

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test the ActualDeliveryDate
            Assert.IsNull(loadedInvoice.ActualDeliveryDate);
            Assert.IsNotNull(loadedInvoice.ShipTo);
            Assert.IsNotNull(loadedInvoice.ShipTo.ID);
            Assert.AreEqual(loadedInvoice.ShipTo.ID.ID, shipToID);
            Assert.AreEqual(loadedInvoice.ShipTo.Name, shipToName);
            Assert.AreEqual(loadedInvoice.ShipTo.Country, shipToCountry);
        } // !TestActualDeliveryAddressWithoutDeliveryDate()


        [TestMethod]
        public void TestTaxTypes()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test writing and parsing
            Assert.HasCount(2, loadedInvoice.Taxes);
            Assert.IsTrue(loadedInvoice.Taxes.All(t => t.TypeCode == TaxTypes.VAT));

            // test the raw xml file
            var content = Encoding.UTF8.GetString(ms.ToArray());
            Assert.IsFalse(content.Contains("<cbc:ID>VA</cbc:ID>", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(content.Contains("<cbc:ID>VAT</cbc:ID>", StringComparison.OrdinalIgnoreCase));

            Assert.IsFalse(content.Contains("<cbc:ID>FC</cbc:ID>", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(content.Contains("<cbc:ID>ID</cbc:ID>", StringComparison.OrdinalIgnoreCase));
        } // !TestInvoiceCreation()


        /// <summary>
        /// We expect this format:
        ///   <cac:PaymentTerms>
        ///     <cbc:Note>
        ///       #SKONTO#TAGE#14#PROZENT=0.00#BASISBETRAG=123.45#
        ///     </cbc:Note>
        ///   </cac:PaymentTerms>
        /// </summary>
        [TestMethod]
        public void TestSingleSkontoForCorrectIndention()
        {
            var desc = InvoiceProvider.CreateInvoice();

            desc.ClearTradePaymentTerms();
            desc.AddTradePaymentTerms("#SKONTO#TAGE#14#PROZENT=0.00#BASISBETRAG=123.45#");

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            var lines = new StreamReader(ms).ReadToEnd().Split([Environment.NewLine], StringSplitOptions.None).ToList();

            var insidePaymentTerms = false;
            var insideCbcNote = false;
            var noteIndentation = -1;

            foreach (var line in lines)
            {
                // Trim the line to remove leading/trailing whitespace
                var trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("<cac:PaymentTerms>", StringComparison.OrdinalIgnoreCase))
                {
                    insidePaymentTerms = true;
                    continue;
                }
                else if (!insidePaymentTerms)
                {
                    continue;
                }

                // Check if we found the opening <cbc:Note>
                if (!insideCbcNote && trimmedLine.StartsWith("<cbc:Note>", StringComparison.OrdinalIgnoreCase))
                {
                    insideCbcNote = true;
                    noteIndentation = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.IsGreaterThanOrEqualTo(0, noteIndentation, "Indentation for <cbc:Note> should be non-negative.");
                    continue;
                }

                // Check if we found the closing </cbc:Note>
                if (insideCbcNote && trimmedLine.StartsWith("</cbc:Note>", StringComparison.OrdinalIgnoreCase))
                {
                    var endNoteIndentation = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.AreEqual(noteIndentation, endNoteIndentation); // Ensure closing tag matches indentation
                    insideCbcNote = false;
                    break;
                }

                // After finding <cbc:Note>, check for indentation of the next line
                if (insideCbcNote)
                {
                    var indention = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.AreEqual(noteIndentation + 2, indention); // Ensure next line is indented one more
                }
            }

            // Assert that we entered and exited the <cbc:Note> block
            Assert.IsFalse(insideCbcNote, "We should have exited the <cbc:Note> block.");
        } // !TestSingleSkontoForCorrectIndention()


        /// <summary>
        /// We expect this format:
        ///   <cac:PaymentTerms>
        ///     <cbc:Note>
        ///       #SKONTO#TAGE#14#PROZENT=5.00#BASISBETRAG=123.45#
        ///       #SKONTO#TAGE#21#PROZENT=1.00#BASISBETRAG=123.45#
        ///     </cbc:Note>
        ///   </cac:PaymentTerms>
        /// </summary>
        [TestMethod]
        public void TestMultiSkontoForCorrectIndention()
        {
            var desc = InvoiceProvider.CreateInvoice();

            desc.ClearTradePaymentTerms();
            desc.AddTradePaymentTerms("#SKONTO#TAGE#14#PROZENT=5.00#BASISBETRAG=123.45#");
            desc.AddTradePaymentTerms("#SKONTO#TAGE#21#PROZENT=1.00#BASISBETRAG=123.45#");

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            var lines = new StreamReader(ms).ReadToEnd().Split([Environment.NewLine], StringSplitOptions.None).ToList();

            var insidePaymentTerms = false;
            var insideCbcNote = false;
            var noteIndentation = -1;

            foreach (var line in lines)
            {
                // Trim the line to remove leading/trailing whitespace
                var trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("<cac:PaymentTerms>", StringComparison.OrdinalIgnoreCase))
                {
                    insidePaymentTerms = true;
                    continue;
                }
                else if (!insidePaymentTerms)
                {
                    continue;
                }

                // Check if we found the opening <cbc:Note>
                if (!insideCbcNote && trimmedLine.StartsWith("<cbc:Note>", StringComparison.OrdinalIgnoreCase))
                {
                    insideCbcNote = true;
                    noteIndentation = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.IsGreaterThanOrEqualTo(0, noteIndentation, "Indentation for <cbc:Note> should be non-negative.");
                    continue;
                }

                // Check if we found the closing </cbc:Note>
                if (insideCbcNote && trimmedLine.StartsWith("</cbc:Note>", StringComparison.OrdinalIgnoreCase))
                {
                    var endNoteIndentation = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.AreEqual(noteIndentation, endNoteIndentation); // Ensure closing tag matches indentation
                    insideCbcNote = false;
                    break;
                }

                // After finding <cbc:Note>, check for indentation of the next line
                if (insideCbcNote)
                {
                    var indention = line.TakeWhile(char.IsWhiteSpace).Count();
                    Assert.AreEqual(noteIndentation + 2, indention); // Ensure next line is indented one more
                }
            }

            // Assert that we entered and exited the <cbc:Note> block
            Assert.IsFalse(insideCbcNote, "We should have exited the <cbc:Note> block.");
        } // !TestMultiSkontoForCorrectIndention()

        [TestMethod]
        public void TestBuyerOrderReferenceLineId()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\xRechnung with LineId.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual("6171175.1", desc.TradeLineItems[0].BuyerOrderReferencedDocument.LineID);
        }

        [TestMethod]
        public void TestMultipleCreditorBankAccounts()
        {
            var iban1 = "DE901213213312311231";
            var iban2 = "DE911213213312311231";
            var bic1 = "BIC-Test";
            var bic2 = "BIC-Test2";

            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.CreditorBankAccounts.Clear();

            desc.CreditorBankAccounts.Add(new BankAccount()
            {
                IBAN = iban1,
                BIC = bic1
            });
            desc.CreditorBankAccounts.Add(new BankAccount()
            {
                IBAN = iban2,
                BIC = bic2
            });

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            // test the BankAccounts
            Assert.AreEqual(iban1, loadedInvoice.CreditorBankAccounts[0].IBAN);
            Assert.AreEqual(bic1, loadedInvoice.CreditorBankAccounts[0].BIC);
            Assert.AreEqual(iban2, loadedInvoice.CreditorBankAccounts[1].IBAN);
            Assert.AreEqual(bic2, loadedInvoice.CreditorBankAccounts[1].BIC);
        } // !TestMultipleCreditorBankAccounts()

        [TestMethod]
        public void TestBuyerPartyIdwithoutGloablID()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5, 0, 0, 0, DateTimeKind.Unspecified)
            };
            d.SetBuyer(
                id: "GE2020211",
                globalID: null,
                name: "Kunden AG Mitte",
                postcode: "69876",
                city: "Frankfurt",
                street: "Kundenstraße 15",
                country: CountryCodes.DE);

            using var stream = new MemoryStream();
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            stream.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(stream);

            Assert.AreEqual("GE2020211", loadedInvoice.Buyer.ID.ID);
        } // !TestInDebitInvoiceTheFinancialAccountNameShouldNotExist()


        [TestMethod]
        public void TestPartyIdentificationForSeller()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            loadedInvoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, "Hier sind Informationen", "DE75512108001245126199", "[Mandate reference identifier]");
            var resultStream = new MemoryStream();
            loadedInvoice.Save(resultStream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            // test the raw xml file
            var doc = new XmlDocument();
            doc.Load(resultStream);
            var nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("ubl", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");

            // PartyIdentification may only exist once
            Assert.HasCount(1, doc.SelectNodes("//cac:AccountingSupplierParty//cac:PartyIdentification", nsmgr)!);

            // PartyIdentification may only exist once
            Assert.HasCount(1, doc.SelectNodes("//cac:AccountingCustomerParty//cac:PartyIdentification", nsmgr)!);
        } // !TestPartyIdentificationForSeller()


        [TestMethod]
        public void TestPartyIdentificationShouldExistOneTime()
        {
            var desc = InvoiceProvider.CreateInvoice();
            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var loadedInvoice = InvoiceDescriptor.Load(ms);

            var resultStream = new MemoryStream();
            loadedInvoice.Save(resultStream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            // test the raw xml file
            var doc = new XmlDocument();
            doc.Load(resultStream);
            var nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("ubl", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");

            Assert.HasCount(1, doc.SelectNodes("//cac:PartyIdentification", nsmgr)!);
        } // !TestPartyIdentificationShouldNotExist()


        [TestMethod]
        public void TestInDebitInvoiceTheFinancialAccountNameAndFinancialInstitutionBranchShouldNotExist()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5, 0, 0, 0, DateTimeKind.Unspecified)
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
                198.00m / 100m * 19.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.SetSellerContact(name: "Max Mustermann", emailAddress: "max@example.com", phoneno: "+49891234567"); // BR-DE-2, -5, -6, -7
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            stream.Seek(0, SeekOrigin.Begin);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(stream.ToArray());

            Assert.IsFalse(PaymentMandateWithNameRegex().IsMatch(content));
            Assert.IsFalse(PaymentMandateWithFinancialInstitutionBranchRegex().IsMatch(content));
        } // !TestInDebitInvoiceTheFinancialAccountNameShouldNotExist()

        [TestMethod]
        public void TestInDebitInvoiceThePaymentMandateIdShouldExist()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5, 0, 0, 0, DateTimeKind.Unspecified)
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
                198.00m / 100m * 19.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.SetSellerContact(name: "Max Mustermann", emailAddress: "max@example.com", phoneno: "+49891234567"); // BR-DE-2, -5, -6, -7
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            stream.Seek(0, SeekOrigin.Begin);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(stream.ToArray());

            Assert.IsTrue(PaymentMandateWithIdRegex().IsMatch(content));
        } // !TestInDebitInvoiceThePaymentMandateIdShouldExist()

        [TestMethod]
        public void TestInvoiceWithoutOrderReferenceShouldNotWriteEmptyOrderReferenceElement()
        {
            var d = new InvoiceDescriptor
            {
                Type = InvoiceType.Invoice,
                InvoiceNo = "471102",
                Currency = CurrencyCodes.EUR,
                InvoiceDate = new DateTime(2018, 3, 5, 0, 0, 0, DateTimeKind.Unspecified)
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
                198.00m / 100m * 19.00m,
                TaxTypes.VAT,
                TaxCategoryCodes.S);

            using var stream = new MemoryStream();
            d.SetSellerContact(name: "Max Mustermann", emailAddress: "max@example.com", phoneno: "+49891234567"); // BR-DE-2, -5, -6, -7
            d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            stream.Seek(0, SeekOrigin.Begin);

            // test the raw xml file
            var content = Encoding.UTF8.GetString(stream.ToArray());

            Assert.DoesNotContain("OrderReference", content);
        } // !TestInvoiceWithoutOrderReferenceShouldNotWriteEmptyOrderReferenceElement()


        [TestMethod]
        public void TestApplicableTradeTaxWithExemption()
        {
            var descriptor = InvoiceProvider.CreateInvoice();
            var taxCount = descriptor.Taxes.Count;
            descriptor.AddApplicableTradeTax(123.00m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReasonCode: TaxExemptionReasonCodes.VATEX_EU_132, exemptionReason: "Tax exemption reason");

            var ms = new MemoryStream();
            descriptor.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNotNull(loadedInvoice);

            Assert.AreEqual(loadedInvoice.Taxes.Count, taxCount + 1);
            Assert.AreEqual("Tax exemption reason", loadedInvoice.Taxes[^1].ExemptionReason);
            Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_132, loadedInvoice.Taxes[^1].ExemptionReasonCode);
        } // !TestApplicableTradeTaxWithExemption()


        [TestMethod]
        public void TestNote()
        {
            var descriptor = InvoiceProvider.CreateInvoice();
            var note = Guid.NewGuid().ToString();
            descriptor.AddNote(note);

            var ms = new MemoryStream();
            descriptor.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNotNull(loadedInvoice);

            Assert.HasCount(3, loadedInvoice.Notes); // 2 notes are already added by the _InvoiceProvider
            Assert.AreEqual(loadedInvoice.Notes[^1].Content, note);
        } // !TestNote()


        [TestMethod]
        public void TestDespatchDocumentReference()
        {
            var reference = Guid.NewGuid().ToString();
            var adviseDate = DateTime.Today;

            var descriptor = InvoiceProvider.CreateInvoice();
            descriptor.SetDespatchAdviceReferencedDocument(reference, adviseDate);

            var ms = new MemoryStream();
            descriptor.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);

            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            Assert.IsNotNull(loadedInvoice);

            Assert.IsNotNull(loadedInvoice.DespatchAdviceReferencedDocument);
            Assert.AreEqual(loadedInvoice.DespatchAdviceReferencedDocument.ID, reference);
            Assert.IsNull(loadedInvoice.DespatchAdviceReferencedDocument.IssueDateTime); // not defined in Peppol standard!
        } // !TestNote()


        [TestMethod]
        public void TestReceivingAdviceReferencedDocumentRoundtrip()
        {
            var reference = Guid.NewGuid().ToString();
            var descriptor = InvoiceProvider.CreateInvoice();
            descriptor.SetReceivingAdviceReferencedDocument(reference, DateTime.Today);

            using var stream = new MemoryStream();
            descriptor.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            stream.Position = 0;

            var document = new XmlDocument();
            document.Load(stream);
            var namespaceManager = new XmlNamespaceManager(document.NameTable);
            Assert.IsNotNull(document.DocumentElement);
            namespaceManager.AddNamespace("cac", document.DocumentElement.GetNamespaceOfPrefix("cac"));
            namespaceManager.AddNamespace("cbc", document.DocumentElement.GetNamespaceOfPrefix("cbc"));
            Assert.AreEqual(reference, document.SelectSingleNode("/*/cac:ReceiptDocumentReference/cbc:ID", namespaceManager)?.InnerText);
            Assert.IsNull(document.SelectSingleNode("/*/cac:ReceiptDocumentReference/cbc:IssueDate", namespaceManager));

            stream.Position = 0;
            var loadedInvoice = InvoiceDescriptor.Load(stream);
            Assert.IsNotNull(loadedInvoice.ReceivingAdviceReferencedDocument);
            Assert.AreEqual(reference, loadedInvoice.ReceivingAdviceReferencedDocument.ID);
            Assert.IsNull(loadedInvoice.ReceivingAdviceReferencedDocument.IssueDateTime);
        } // !TestReceivingAdviceReferencedDocumentRoundtrip()


        [TestMethod]
        public void TestSampleCreditNote326()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\ubl-cn-br-de-17-test-557-code-326.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(InvoiceType.PartialInvoice, desc.Type);
            Assert.HasCount(1, desc.Notes);
            Assert.AreEqual("Invoice Note Description", desc.Notes[0].Content);
            Assert.HasCount(2, desc.TradeLineItems);
            Assert.AreEqual("Beratung", desc.TradeLineItems[0].Name);
            Assert.AreEqual("Anforderungmanagament", desc.TradeLineItems[0].Description);
            Assert.AreEqual("Beratung", desc.TradeLineItems[^1].Name);
            Assert.AreEqual(desc.TradeLineItems[^1].Description, string.Empty);
        } // !TestSampleCreditNote326()
        

        [TestMethod]
        public void TestSampleCreditNote384()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\ubl-cn-br-de-17-test-559-code-384.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            Stream s = File.Open(path, FileMode.Open);
            var desc = InvoiceDescriptor.Load(s);
            s.Close();

            Assert.AreEqual(InvoiceType.Correction, desc.Type);
            Assert.HasCount(1, desc.Notes);
            Assert.AreEqual("Invoice Note Description", desc.Notes[0].Content);
            Assert.HasCount(2, desc.TradeLineItems);
            Assert.AreEqual("Beratung", desc.TradeLineItems[0].Name);
            Assert.AreEqual("Anforderungmanagament", desc.TradeLineItems[0].Description);
            Assert.AreEqual("Beratung", desc.TradeLineItems[^1].Name);
            Assert.AreEqual(desc.TradeLineItems[^1].Description, string.Empty);
        } // !TestSampleCreditNote326()


        [TestMethod]
        public void TestReferenceXRechnung21UBL()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\xRechnung UBL.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.XRechnung, desc.Profile);
            Assert.AreEqual(InvoiceType.Invoice, desc.Type);

            Assert.AreEqual("0815-99-1-a", desc.InvoiceNo);
            Assert.AreEqual(desc.InvoiceDate, new DateTime(2020, 6, 21, 0, 0, 0, DateTimeKind.Unspecified));
            Assert.AreEqual("0815-99-1-a", desc.PaymentReference);
            Assert.AreEqual("0815-99-1", desc.OrderNo);
            Assert.AreEqual(CurrencyCodes.EUR, desc.Currency);

            Assert.AreEqual("Rechnungs Roulette GmbH & Co KG", desc.Buyer.Name);
            Assert.AreEqual("Klein Schlappstadt a.d. Lusche", desc.Buyer.City);
            Assert.AreEqual("12345", desc.Buyer.Postcode);
            Assert.AreEqual(CountryCodes.DE, desc.Buyer.Country);
            Assert.AreEqual("Beispielgasse 17b", desc.Buyer.Street);
            Assert.IsEmpty(desc.Buyer.SpecifiedLegalOrganization.TradingBusinessName);

            Assert.AreEqual("Manfred Mustermann", desc.BuyerContact.Name);
            Assert.AreEqual("manfred.mustermann@rr.de", desc.BuyerContact.EmailAddress);
            Assert.AreEqual("012345 98 765 - 44", desc.BuyerContact.PhoneNo);

            Assert.AreEqual("Harry Hirsch Holz- und Trockenbau", desc.Seller.Name);
            Assert.AreEqual("Klein Schlappstadt a.d. Lusche", desc.Seller.City);
            Assert.AreEqual("12345", desc.Seller.Postcode);
            Assert.AreEqual(CountryCodes.DE, desc.Seller.Country);
            Assert.AreEqual("Beispielgasse 17a", desc.Seller.Street);
            Assert.IsEmpty(desc.Seller.SpecifiedLegalOrganization.TradingBusinessName);

            Assert.AreEqual("Harry Hirsch", desc.SellerContact.Name);
            Assert.AreEqual("harry.hirsch@hhhtb.de", desc.SellerContact.EmailAddress);
            Assert.AreEqual("012345 78 657 - 8", desc.SellerContact.PhoneNo);

            Assert.HasCount(2, desc.TradeLineItems);

            Assert.AreEqual("0815", desc.TradeLineItems[0].SellerAssignedID);
            Assert.AreEqual("Leimbinder", desc.TradeLineItems[0].Name);
            Assert.AreEqual("Leimbinder 2x18m; Birke", desc.TradeLineItems[0].Description);
            Assert.AreEqual(1, desc.TradeLineItems[0].BilledQuantity);
            Assert.AreEqual(1245.98m, desc.TradeLineItems[0].LineTotalAmount);
            Assert.AreEqual(19, desc.TradeLineItems[0].TaxPercent);

            Assert.AreEqual("MON", desc.TradeLineItems[1].SellerAssignedID);
            Assert.AreEqual("Montage", desc.TradeLineItems[1].Name);
            Assert.AreEqual("Montage durch Fachpersonal", desc.TradeLineItems[1].Description);
            Assert.AreEqual(1, desc.TradeLineItems[1].BilledQuantity);
            Assert.AreEqual(200.00m, desc.TradeLineItems[1].LineTotalAmount);
            Assert.AreEqual(7, desc.TradeLineItems[1].TaxPercent);

            Assert.AreEqual(1445.98m, desc.LineTotalAmount);
            Assert.AreEqual(250.74m, desc.TaxTotalAmount);
            Assert.AreEqual(1696.72m, desc.GrandTotalAmount);
            Assert.AreEqual(1696.72m, desc.DuePayableAmount);

            Assert.AreEqual(236.74m, desc.Taxes[0].TaxAmount);
            Assert.AreEqual(1245.98m, desc.Taxes[0].BasisAmount);
            Assert.AreEqual(19, desc.Taxes[0].Percent);
            Assert.AreEqual(TaxTypes.VAT, desc.Taxes[0].TypeCode);
            Assert.AreEqual(TaxCategoryCodes.S, desc.Taxes[0].CategoryCode);

            Assert.AreEqual(14.0000m, desc.Taxes[1].TaxAmount);
            Assert.AreEqual(200.00m, desc.Taxes[1].BasisAmount);
            Assert.AreEqual(7, desc.Taxes[1].Percent);
            Assert.AreEqual(TaxTypes.VAT, desc.Taxes[1].TypeCode);
            Assert.AreEqual(TaxCategoryCodes.S, desc.Taxes[1].CategoryCode);

            Assert.AreEqual(desc.GetTradePaymentTerms()[0].DueDate, new DateTime(2020, 6, 21, 0, 0, 0, DateTimeKind.Unspecified));

            Assert.AreEqual("DE12500105170648489890", desc.CreditorBankAccounts[0].IBAN);
            Assert.AreEqual("INGDDEFFXXX", desc.CreditorBankAccounts[0].BIC);
            Assert.AreEqual("Harry Hirsch", desc.CreditorBankAccounts[0].Name);

            Assert.AreEqual(PaymentMeansTypeCodes.CreditTransferNonSEPA, desc.PaymentMeans.TypeCode);
        } // !TestReferenceXRechnung21UBL()


        [TestMethod]
        public void TestDecimals()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeLineItems.Clear();

            var netUnitPrice = 9.123456789m;
            var lineTotalTotalAmount = 123.456789m;
            var taxBasisAmount = 123.456789m;
            var grandTotalAmount = 123.456789m;
            var duePayableAmount = 123.456789m;

            desc.LineTotalAmount = lineTotalTotalAmount;
            desc.TaxBasisAmount = taxBasisAmount;
            desc.GrandTotalAmount = grandTotalAmount;
            desc.DuePayableAmount = duePayableAmount;

            desc.AddTradeLineItem(
                lineID: "1",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
                sellerAssignedID: "TB100A4",
                name: "Trennblätter A4",
                billedQuantity: 20,
                unitCode: QuantityCodes.H87,
                netUnitPrice: netUnitPrice,
                grossUnitPrice: null, // isn't written in UBL format
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19m,
                taxType: TaxTypes.VAT);

            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);
            desc = InvoiceDescriptor.Load(ms);

            var invoiceAsString = Encoding.UTF8.GetString(ms.ToArray());

            // PriceAmount might have 4 decimals
            Assert.DoesNotContain($">{Math.Round(netUnitPrice, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.Contains($">{Math.Round(netUnitPrice, 4, MidpointRounding.AwayFromZero).ToString("F4", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.AreEqual(desc.TradeLineItems[0].NetUnitPrice, Math.Round(netUnitPrice, 4, MidpointRounding.AwayFromZero));

            // Grand total, due payable etc. must have two decimals max
            Assert.Contains($">{Math.Round(lineTotalTotalAmount, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.DoesNotContain($">{Math.Round(lineTotalTotalAmount, 4, MidpointRounding.AwayFromZero).ToString("F4", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.AreEqual(desc.LineTotalAmount, Math.Round(lineTotalTotalAmount, 2, MidpointRounding.AwayFromZero));

            Assert.Contains($">{Math.Round(taxBasisAmount, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.DoesNotContain($">{Math.Round(taxBasisAmount, 4, MidpointRounding.AwayFromZero).ToString("F4", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.AreEqual(desc.TaxBasisAmount, Math.Round(taxBasisAmount, 2, MidpointRounding.AwayFromZero));

            Assert.Contains($">{Math.Round(grandTotalAmount, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.DoesNotContain($">{Math.Round(grandTotalAmount, 4, MidpointRounding.AwayFromZero).ToString("F4", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.AreEqual(desc.GrandTotalAmount, Math.Round(grandTotalAmount, 2, MidpointRounding.AwayFromZero));

            Assert.Contains($">{Math.Round(duePayableAmount, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.DoesNotContain($">{Math.Round(duePayableAmount, 4, MidpointRounding.AwayFromZero).ToString("F4", CultureInfo.InvariantCulture)}<", invoiceAsString);
            Assert.AreEqual(desc.DuePayableAmount, Math.Round(duePayableAmount, 2, MidpointRounding.AwayFromZero));
        } // !TestDecimals()


        [TestMethod]
        public void TestDesignatedProductClassificationWithFullClassification()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.TradeLineItems[0].AddDesignatedProductClassification(
                DesignatedProductClassificationClassCodes.HS,
                "List Version ID Value",
                "Class Code",
                "Class Name");

            var ms = new MemoryStream();

            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            var tempPath = Path.Combine(Path.GetTempPath(), "output.xml");
            Console.WriteLine($"Saving testfile for {nameof(TestDesignatedProductClassificationWithFullClassification)} to \"{tempPath}\"");
            desc.Save(tempPath, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            
            // string comparison
            ms.Seek(0, SeekOrigin.Begin);
            var reader = new StreamReader(ms);
            var content = reader.ReadToEnd();
            Assert.Contains("<cac:CommodityClassification>", content);
            Assert.Contains("<cbc:ItemClassificationCode listID=\"HS\" listVersionID=\"List Version ID Value\">Class Code</cbc:ItemClassificationCode>", content);
            Assert.Contains("</cac:CommodityClassification>", content);

            // structure comparison
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);

            Assert.AreEqual(DesignatedProductClassificationClassCodes.HS, loadedInvoice.TradeLineItems[0].GetDesignatedProductClassifications()[0].ListID);
            Assert.AreEqual("List Version ID Value", loadedInvoice.TradeLineItems[0].GetDesignatedProductClassifications()[0].ListVersionID);
            Assert.AreEqual("Class Code", loadedInvoice.TradeLineItems[0].GetDesignatedProductClassifications()[0].ClassCode);
            Assert.AreEqual(string.Empty, loadedInvoice.TradeLineItems[0].GetDesignatedProductClassifications()[0].ClassName);
        } // !TestDesignatedProductClassificationWithFullClassification()


        /// <summary>
        /// UBL credit notes contain tag names different from invoices for the document, the trade line items and the billed quantity.
        /// </summary>
        [TestMethod]
        public void TestBasicCreditNote()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\ubl-cn-br-de-17-test-559-code-384.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);
            
            var desc = InvoiceDescriptor.Load(path);
            Assert.AreEqual(InvoiceType.Correction, desc.Type);
            Assert.HasCount(2, desc.GetTradeLineItems());
            Assert.AreEqual(33, desc.GetTradeLineItems()[0].BilledQuantity);
            Assert.AreEqual(QuantityCodes.XPP, desc.GetTradeLineItems()[0].UnitCode);
            Assert.AreEqual(42, desc.GetTradeLineItems()[^1].BilledQuantity);
            Assert.AreEqual(QuantityCodes.XPP, desc.GetTradeLineItems()[^1].UnitCode);
        } // !TestBasicCreditNote()


        /// <summary>
        /// UBL credit notes could have the tag "ns0"
        /// </summary>
        [TestMethod]
        public void TestCreaditNoteTagNS0()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\maxRechnung_creditnote.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(Profile.XRechnung, desc.Profile);
            Assert.AreEqual("1234567890", desc.InvoiceNo);
            Assert.AreEqual(desc.InvoiceDate, new DateTime(2018, 10, 15, 0, 0, 0, DateTimeKind.Unspecified));
        }

        /// <summary>
        /// Test DateTime format "yyyy-mm-dd+hh:mm" / "yyyy-MM-ddXXX"
        /// </summary>
        [TestMethod]
        public void TestNonStandardDateTimeFormat()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\01.01a-INVOICE_ubl.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(desc.InvoiceDate, new DateTime(2016, 04, 04, 0, 0, 0, DateTimeKind.Unspecified));
        } // !TestNonStandardDateTimeFormat()


        /// <summary>
        /// Test that InvoicePeriod is not read TradeLineItem -> InvoicePeriod
        /// </summary>
        [TestMethod]
        public void TestDontMixInvoicePeriodWithTradeLineItem()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\01.01a-INVOICE_ubl.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.IsNull(desc.BillingPeriodStart);
            Assert.IsNull(desc.BillingPeriodEnd);
        } // !TestDontMixInvoicePeriodWithTradeLineItem()

        [TestMethod]
        public void TestSellerPartyDescription()
        {
            var path = @"..\..\..\..\..\demodata\xRechnung\maxRechnung_creditnote.xml";
            path = _makeSurePathIsCrossPlatformCompatible(path);

            var desc = InvoiceDescriptor.Load(path);

            Assert.AreEqual(desc.Seller.Description, $"Weitere rechtliche{Environment.NewLine}\t\t\t\t\tInformationen");
        } // !TestSellerPartyDescription()


        [TestMethod]
        public void TestBuyerSellerSchemeIds()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Buyer.ID = new GlobalID(GlobalIDSchemeIdentifiers.DUNS, "123456789");
            desc.Seller.ID = new GlobalID(GlobalIDSchemeIdentifiers.AbnScheme, "987654321");
            desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(
                GlobalIDSchemeIdentifiers.DUNS,
                "123456789",
                "Buyer Company Ltd.");
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(
                GlobalIDSchemeIdentifiers.AbnScheme,
                "987654321",
                "Seller Company Ltd.");
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);
            var loadedInvoice = InvoiceDescriptor.Load(ms);
            
            Assert.AreEqual(GlobalIDSchemeIdentifiers.DUNS, loadedInvoice.Buyer.ID.SchemeID);
            Assert.AreEqual("123456789", loadedInvoice.Buyer.ID.ID);            
            Assert.AreEqual(GlobalIDSchemeIdentifiers.AbnScheme, loadedInvoice.Seller.ID.SchemeID);
            Assert.AreEqual("987654321", loadedInvoice.Seller.ID.ID);
            
            Assert.AreEqual(GlobalIDSchemeIdentifiers.DUNS, loadedInvoice.Buyer.SpecifiedLegalOrganization.ID.SchemeID);
            Assert.AreEqual("123456789", loadedInvoice.Buyer.SpecifiedLegalOrganization.ID.ID);
            Assert.AreEqual(GlobalIDSchemeIdentifiers.AbnScheme, loadedInvoice.Seller.SpecifiedLegalOrganization.ID.SchemeID);
            Assert.AreEqual("987654321", loadedInvoice.Seller.SpecifiedLegalOrganization.ID.ID);
        } // !TestBuyerSellerSchemeId()


        [GeneratedRegex(@"<cac:TaxRepresentativeParty>\s*<cac:Party>")]
        private static partial Regex TaxRepresentativePartyWithPartyRegex();

        [GeneratedRegex(@"<cac:PaymentMandate.*>.*<cbc:Name.*>.*</cac:PaymentMandate>", RegexOptions.Singleline)]
        private static partial Regex PaymentMandateWithNameRegex();

        [GeneratedRegex("<cac:PaymentMandate.*>.*<cac:FinancialInstitutionBranch.*></cac:PaymentMandate>", RegexOptions.Singleline)]
        private static partial Regex PaymentMandateWithFinancialInstitutionBranchRegex();

        [GeneratedRegex(@"<cac:PaymentMeans.*>.*<cac:PaymentMandate.*>.*<cbc:ID.*>REF A-123</cbc:ID.*>.*</cac:PaymentMandate>", RegexOptions.Singleline)]
        private static partial Regex PaymentMandateWithIdRegex();
    }
}
