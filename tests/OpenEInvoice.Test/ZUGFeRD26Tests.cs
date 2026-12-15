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
/// Tests for the elements added with Factur-X 1.09/1.10 (ZUGFeRD 2.5/2.6)
/// </summary>
[TestClass]
public class ZUGFeRD26Tests : TestBase
{
    private const string Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";


    private static MemoryStream _Save(InvoiceDescriptor desc, Profile profile)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        ms.Seek(0, SeekOrigin.Begin);
        return ms;
    } // !_Save()


    private static XmlDocument _SaveAndLoadXml(InvoiceDescriptor desc, Profile profile, out XmlNamespaceManager nsmgr)
    {
        var doc = new XmlDocument();
        doc.Load(_Save(desc, profile));
        nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
        nsmgr.AddNamespace("ram", Ram);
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


    /// <summary>
    /// Creates the standard test invoice with every Factur-X 1.09/1.10 element filled
    /// </summary>
    private static InvoiceDescriptor _CreateInvoiceWithNewElements()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.TradeLineItems[0];

        // prices
        item.GrossUnitPrice = item.NetUnitPrice + 1m;
        item.GrossQuantity = 1m;
        item.NetQuantity = 1m;
        item.GrossUnitPriceIncludingVAT = 12.97m;
        item.NetUnitPriceIncludingVAT = 11.78m;
        item.AddTradeAllowance(CurrencyCodes.EUR, item.GrossUnitPrice, 1m, "Rabatt");
        item.TradeAllowanceCharges[^1].AmountIncludingVAT = 1.19m;
        item.AdditionalGrossPrices.Add(new ItemPrice { TypeCode = PriceTypeCodes.AAL, Amount = 12m, BasisQuantity = 1m, AmountIncludingVAT = 14.28m });
        item.AdditionalNetPrices.Add(new ItemPrice { TypeCode = PriceTypeCodes.AAL, Amount = 11m });
        item.EffectiveNetUnitPrice = 9.5m;
        item.EffectiveNetQuantity = 1m;
        item.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 10m, 0.5m, null, "Mengenrabatt");
        item.SpecifiedTradeAllowanceCharges[^1].AmountIncludingVAT = 0.6m;

        // manufacturer
        item.Manufacturer = new Party { Name = "Hersteller GmbH", Street = "Werkstr. 1", Postcode = "12345", City = "Werkstadt", Country = CountryCodes.DE };
        item.ManufacturerContact = new Contact { Name = "Max Hersteller", EmailAddress = "max@hersteller.example" };
        item.ManufacturerElectronicAddress = new ElectronicAddress { Address = "info@hersteller.example", ElectronicAddressSchemeID = ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp };
        item.ManufacturerTaxRegistrations.Add(new TaxRegistration { No = "DE123456789", SchemeID = TaxRegistrationSchemeID.VA });
        item.ManufacturerTaxRegistrations.Add(new TaxRegistration { No = "201/113/40209", SchemeID = TaxRegistrationSchemeID.FC });

        // seller on line level
        item.ItemSeller = new Party { Name = "Marktplatzhändler KG", Postcode = "54321", City = "Handelsstadt", Country = CountryCodes.DE };
        item.ItemSellerContact = new Contact { Name = "Erika Händler", PhoneNo = "+49 123 456" };
        item.ItemSellerElectronicAddress = new ElectronicAddress { Address = "rechnung@haendler.example", ElectronicAddressSchemeID = ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp };
        item.ItemSellerTaxRegistrations.Add(new TaxRegistration { No = "DE987654321", SchemeID = TaxRegistrationSchemeID.VA });
        item.ItemSellerTaxRegistrations.Add(new TaxRegistration { No = "123/456/78901", SchemeID = TaxRegistrationSchemeID.FC });

        // preceding invoice on line level
        item.AddInvoiceReferencedDocument("AR-2026-001", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified), InvoiceType.PrepaymentInvoice, "3");

        // item attribute with code list
        item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic { TypeCode = "AA", TypeCodeListID = "7143", Description = "Produktversion", Value = "2" });
        item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic { TypeCode = "WEIGHT", Description = "Gewicht", ValueMeasure = 2.5m, ValueMeasureUnitCode = QuantityCodes.KGM });

        // orders of the final customer
        item.AddUltimateCustomerOrderReferencedDocument("EK-4711", new DateTime(2026, 10, 15, 0, 0, 0, DateTimeKind.Unspecified), "2");
        desc.AddUltimateCustomerOrderReferencedDocument("EK-4711", new DateTime(2026, 10, 15, 0, 0, 0, DateTimeKind.Unspecified));

        // non-VAT tax codes on price, line and document level
        item.AddTradeCharge(CurrencyCodes.EUR, null, 0m, "Energiesteuer");
        ((TradeCharge)item.TradeAllowanceCharges[^1]).NonVATTaxCode = TaxTypes.EXC;
        item.AddSpecifiedTradeCharge(CurrencyCodes.EUR, null, 0m, null, "Alkoholsteuer", ChargeReasonCodes.Miscellaneous);
        ((TradeCharge)item.SpecifiedTradeAllowanceCharges[^1]).NonVATTaxCode = TaxTypes.AAA;

        // document level
        desc.Taxes[0].BasisAmountIncludingVAT = 327.25m;
        var charge = desc.AddTradeCharge(null, CurrencyCodes.EUR, 0m, "Versand", TaxTypes.VAT, TaxCategoryCodes.E, 0m);
        charge.AmountIncludingVAT = 0m;
        charge.Tax.ExemptionReason = "Steuerfrei";
        charge.Tax.ExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_132;
        charge.NonVATTaxCode = TaxTypes.ENV;
        var serviceCharge = desc.AddLogisticsServiceCharge(0m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.E, 0m);
        serviceCharge.AmountIncludingVAT = 0m;
        serviceCharge.Tax.ExemptionReason = "Steuerfrei";
        serviceCharge.Tax.ExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_132;

        // payment
        desc.AddDebitorFinancialAccount("DE02120300000000202051", "BYLADEM1001", name: "Max Mustermann");
        desc.AddFinancialAdjustment("Entsorgungsgebühr für Dritte", 5m);
        desc.DuePayableAmount += 5m;

        return desc;
    } // !_CreateInvoiceWithNewElements()


    [TestMethod]
    public void TestNewElementsAreSchemaValidInExtended()
    {
        var doc = _SaveAndLoadXml(_CreateInvoiceWithNewElements(), Profile.Extended, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, Profile.Extended);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        const string agreement = "//ram:IncludedSupplyChainTradeLineItem[1]/ram:SpecifiedLineTradeAgreement";
        Assert.AreEqual(1, doc.SelectNodes($"{agreement}/ram:GrossPriceProductTradePrice[not(ram:TypeCode)]", nsmgr)!.Count);
        Assert.AreEqual("AAL", doc.SelectSingleNode($"{agreement}/ram:GrossPriceProductTradePrice[ram:TypeCode]/ram:TypeCode", nsmgr)?.InnerText);
        Assert.AreEqual(1, doc.SelectNodes($"{agreement}/ram:NetPriceProductTradePrice[not(ram:TypeCode)]", nsmgr)!.Count);
        Assert.IsNotNull(doc.SelectSingleNode($"{agreement}/ram:EffectiveNetProductTradePrice/ram:ChargeAmount", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedTradeProduct/ram:ManufacturerTradeParty/ram:SpecifiedTaxRegistration/ram:ID[@schemeID='FC']", nsmgr));
        Assert.AreEqual("BYLADEM1001", doc.SelectSingleNode("//ram:PayerSpecifiedDebtorFinancialInstitution/ram:BICID", nsmgr)?.InnerText);
        Assert.AreEqual("5.00", doc.SelectSingleNode("//ram:SpecifiedFinancialAdjustment/ram:ActualAmount", nsmgr)?.InnerText);
    } // !TestNewElementsAreSchemaValidInExtended()


    [TestMethod]
    public void TestNewElementsRoundTripInExtended()
    {
        var loaded = InvoiceDescriptor.Load(_Save(_CreateInvoiceWithNewElements(), Profile.Extended));
        var item = loaded.TradeLineItems[0];

        Assert.AreEqual(12.97m, item.GrossUnitPriceIncludingVAT);
        Assert.AreEqual(11.78m, item.NetUnitPriceIncludingVAT);
        Assert.AreEqual(1.19m, item.GetTradeAllowanceCharges()[0].AmountIncludingVAT);
        Assert.HasCount(1, item.AdditionalGrossPrices);
        Assert.AreEqual(PriceTypeCodes.AAL, item.AdditionalGrossPrices[0].TypeCode);
        Assert.AreEqual(12m, item.AdditionalGrossPrices[0].Amount);
        Assert.AreEqual(1m, item.AdditionalGrossPrices[0].BasisQuantity);
        Assert.AreEqual(14.28m, item.AdditionalGrossPrices[0].AmountIncludingVAT);
        Assert.HasCount(1, item.AdditionalNetPrices);
        Assert.AreEqual(11m, item.AdditionalNetPrices[0].Amount);
        Assert.IsNull(item.AdditionalNetPrices[0].BasisQuantity);
        Assert.AreEqual(9.5m, item.EffectiveNetUnitPrice);
        Assert.AreEqual(1m, item.EffectiveNetQuantity);
        Assert.AreEqual(0.6m, item.GetSpecifiedTradeAllowances()[0].AmountIncludingVAT);

        // the applied prices are not mixed up with the informative ones
        Assert.AreEqual(InvoiceProvider.CreateInvoice().TradeLineItems[0].NetUnitPrice + 1m, item.GrossUnitPrice);
        Assert.AreEqual(1m, item.GrossQuantity);

        Assert.AreEqual("Hersteller GmbH", item.Manufacturer.Name);
        Assert.AreEqual("Werkstadt", item.Manufacturer.City);
        Assert.AreEqual("Max Hersteller", item.ManufacturerContact.Name);
        Assert.AreEqual("info@hersteller.example", item.ManufacturerElectronicAddress.Address);
        Assert.HasCount(2, item.ManufacturerTaxRegistrations);
        Assert.AreEqual(TaxRegistrationSchemeID.FC, item.ManufacturerTaxRegistrations[1].SchemeID);

        Assert.AreEqual(327.25m, loaded.Taxes[0].BasisAmountIncludingVAT);
        var charge = loaded.GetTradeCharges().Single(c => c.Reason == "Versand");
        Assert.AreEqual(0m, charge.AmountIncludingVAT);
        Assert.AreEqual("Steuerfrei", charge.Tax.ExemptionReason);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_132, charge.Tax.ExemptionReasonCode);
        var serviceCharge = loaded.GetLogisticsServiceCharges().Single();
        Assert.AreEqual(0m, serviceCharge.AmountIncludingVAT);
        Assert.AreEqual("Steuerfrei", serviceCharge.Tax.ExemptionReason);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_132, serviceCharge.Tax.ExemptionReasonCode);

        var debitorAccount = loaded.GetDebitorFinancialAccounts().Single();
        Assert.AreEqual("DE02120300000000202051", debitorAccount.IBAN);
        Assert.AreEqual("BYLADEM1001", debitorAccount.BIC);
        Assert.AreEqual("Max Mustermann", debitorAccount.Name);

        var adjustment = loaded.GetFinancialAdjustments().Single();
        Assert.AreEqual("Entsorgungsgebühr für Dritte", adjustment.Reason);
        Assert.AreEqual(5m, adjustment.Amount);

        Assert.AreEqual("Marktplatzhändler KG", item.ItemSeller.Name);
        Assert.AreEqual("Handelsstadt", item.ItemSeller.City);
        Assert.AreEqual("Erika Händler", item.ItemSellerContact.Name);
        Assert.AreEqual("rechnung@haendler.example", item.ItemSellerElectronicAddress.Address);
        Assert.HasCount(2, item.ItemSellerTaxRegistrations);
        Assert.AreEqual(TaxRegistrationSchemeID.FC, item.ItemSellerTaxRegistrations[1].SchemeID);

        var precedingInvoice = item.GetInvoiceReferencedDocuments().Single();
        Assert.AreEqual("AR-2026-001", precedingInvoice.ID);
        Assert.AreEqual(new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified), precedingInvoice.IssueDateTime);
        Assert.AreEqual(InvoiceType.PrepaymentInvoice, precedingInvoice.TypeCode);
        Assert.AreEqual("3", precedingInvoice.LineID);

        var characteristic = item.ApplicableProductCharacteristics.Single(c => c.TypeCode == "AA");
        Assert.AreEqual("AA", characteristic.TypeCode);
        Assert.AreEqual("7143", characteristic.TypeCodeListID);
        Assert.AreEqual("2", characteristic.Value);

        var measure = item.ApplicableProductCharacteristics.Single(c => c.TypeCode == "WEIGHT");
        Assert.AreEqual(2.5m, measure.ValueMeasure);
        Assert.AreEqual(QuantityCodes.KGM, measure.ValueMeasureUnitCode);
        Assert.IsTrue(string.IsNullOrEmpty(measure.Value));

        var lineOrder = item.GetUltimateCustomerOrderReferencedDocuments().Single();
        Assert.AreEqual("EK-4711", lineOrder.ID);
        Assert.AreEqual("2", lineOrder.LineID);
        Assert.AreEqual(new DateTime(2026, 10, 15, 0, 0, 0, DateTimeKind.Unspecified), lineOrder.IssueDateTime);
        var headerOrder = loaded.GetUltimateCustomerOrderReferencedDocuments().Single();
        Assert.AreEqual("EK-4711", headerOrder.ID);
        Assert.IsNull(headerOrder.LineID);

        // a non-VAT tax code is not mistaken for a charge reason code with the same letters
        var priceCharge = item.GetTradeCharges().Single();
        Assert.AreEqual(TaxTypes.EXC, priceCharge.NonVATTaxCode);
        Assert.IsNull(priceCharge.ReasonCode);
        var lineCharge = item.GetSpecifiedTradeCharges().Single();
        Assert.AreEqual(TaxTypes.AAA, lineCharge.NonVATTaxCode);
        Assert.IsNull(lineCharge.ReasonCode);
        Assert.AreEqual(TaxTypes.ENV, charge.NonVATTaxCode);
        Assert.IsNull(charge.ReasonCode);
    } // !TestNewElementsRoundTripInExtended()


    [TestMethod]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.XRechnung)]
    public void TestNewElementsAreOnlyWrittenInExtended(Profile profile)
    {
        var doc = _SaveAndLoadXml(_CreateInvoiceWithNewElements(), profile, out var nsmgr);
        var errors = _ValidateAgainstSchema(doc, profile);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));

        foreach (var xpath in new[]
        {
            "//ram:GrossPriceProductTradePrice/ram:TypeCode",
            "//ram:NetPriceProductTradePrice/ram:TypeCode",
            "//ram:IncludedTradeTax",
            "//ram:EffectiveNetProductTradePrice",
            "//ram:ManufacturerTradeParty",
            "//ram:GrandTotalAmount[parent::ram:ApplicableTradeTax or parent::ram:CategoryTradeTax or parent::ram:AppliedTradeTax]",
            "//ram:ExemptionReason[parent::ram:CategoryTradeTax]",
            "//ram:PayerSpecifiedDebtorFinancialInstitution",
            "//ram:PayerPartyDebtorFinancialAccount/ram:AccountName",
            "//ram:SpecifiedFinancialAdjustment",
            "//ram:ItemSellerTradeParty",
            "//ram:SpecifiedLineTradeSettlement/ram:InvoiceReferencedDocument",
            "//ram:ApplicableProductCharacteristic/ram:TypeCode",
            "//ram:ReasonCode[@listID]",
            "//ram:UltimateCustomerOrderReferencedDocument",
            "//ram:ValueMeasure"
        })
        {
            Assert.IsNull(doc.SelectSingleNode(xpath, nsmgr), $"{xpath} must not be written in {profile}");
        }
    } // !TestNewElementsAreOnlyWrittenInExtended()


    [TestMethod]
    public void TestValidatorAddsFinancialAdjustmentsToDuePayableInExtended()
    {
        // BR-FXEXT-CO-16: BT-115 = BT-112 - BT-113 + BT-114 + sum of BT-179
        var loaded = InvoiceDescriptor.Load(_Save(_CreateInvoiceWithNewElements(), Profile.Extended));
        Assert.AreEqual(Profile.Extended, loaded.Profile);

        var result = InvoiceValidator.Validate(loaded, ZUGFeRDVersion.Version23);
        Assert.Contains(m => m.Contains("duePayable Message: Berechneter Wert ist wie vorhanden", StringComparison.Ordinal), result.Messages);
    } // !TestValidatorAddsFinancialAdjustmentsToDuePayableInExtended()


    [TestMethod]
    public void TestLegalOrganizationOfLineLevelPartiesRoundTripsInExtended()
    {
        // EXT-FR-FE-167: the line seller (and the manufacturer) may carry a legal registration in Extended
        var desc = _CreateInvoiceWithNewElements();
        var item = desc.TradeLineItems[0];
        item.ItemSeller.SpecifiedLegalOrganization = new LegalOrganization(GlobalIDSchemeIdentifiers.Sirene, "100000009");
        item.Manufacturer.SpecifiedLegalOrganization = new LegalOrganization(GlobalIDSchemeIdentifiers.Sirene, "200000008");

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        Assert.IsEmpty(_ValidateAgainstSchema(doc, Profile.Extended));
        Assert.AreEqual("100000009", doc.SelectSingleNode("//ram:ItemSellerTradeParty/ram:SpecifiedLegalOrganization/ram:ID", nsmgr)?.InnerText);
        Assert.AreEqual("200000008", doc.SelectSingleNode("//ram:ManufacturerTradeParty/ram:SpecifiedLegalOrganization/ram:ID", nsmgr)?.InnerText);

        var loaded = InvoiceDescriptor.Load(_Save(desc, Profile.Extended));
        Assert.AreEqual("100000009", loaded.TradeLineItems[0].ItemSeller.SpecifiedLegalOrganization?.ID?.ID);
        Assert.AreEqual(GlobalIDSchemeIdentifiers.Sirene, loaded.TradeLineItems[0].ItemSeller.SpecifiedLegalOrganization?.ID?.SchemeID);
        Assert.AreEqual("200000008", loaded.TradeLineItems[0].Manufacturer.SpecifiedLegalOrganization?.ID?.ID);
    } // !TestLegalOrganizationOfLineLevelPartiesRoundTripsInExtended()


    [TestMethod]
    public void TestGroupLineWithoutTaxIsWrittenWithoutTaxInExtended()
    {
        // the line tax is optional in Extended; a GROUP line read without one must not get an empty VAT tax
        var desc = InvoiceProvider.CreateInvoice();
        var group = desc.AddTradeLineItem("G1", "Titel 1", 0m, QuantityCodes.H87);
        group.SetLineStatus(LineStatusCodes.New, LineStatusReasonCodes.GROUP);
        group.TaxType = null;
        group.BilledQuantity = 0m;
        group.UnitCode = null;

        var doc = _SaveAndLoadXml(desc, Profile.Extended, out var nsmgr);
        Assert.IsEmpty(_ValidateAgainstSchema(doc, Profile.Extended));
        var groupNode = doc.SelectSingleNode("//ram:IncludedSupplyChainTradeLineItem[ram:AssociatedDocumentLineDocument/ram:LineID='G1']", nsmgr);
        Assert.IsNotNull(groupNode);
        Assert.IsNull(groupNode.SelectSingleNode("ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax", nsmgr));

        var loaded = InvoiceDescriptor.Load(_Save(desc, Profile.Extended));
        Assert.IsNull(loaded.TradeLineItems.Single(l => l.AssociatedDocument?.LineID == "G1").TaxType);
    } // !TestGroupLineWithoutTaxIsWrittenWithoutTaxInExtended()


    [TestMethod]
    [DataRow(Profile.Extended, true)]
    [DataRow(Profile.Comfort, false)]
    public void TestExemptionReasonOnStandardRateIsOnlyKeptInExtended(Profile profile, bool expectedKept)
    {
        // BR-S-10 forbids it up to EN 16931; the Extended rules do not, and the official Extended samples use it
        var desc = InvoiceProvider.CreateInvoice();
        desc.Taxes.First(t => t.CategoryCode == TaxCategoryCodes.S).ExemptionReason = "#F202600004#";

        var doc = _SaveAndLoadXml(desc, profile, out var nsmgr);
        var reason = doc.SelectSingleNode("//ram:ApplicableHeaderTradeSettlement/ram:ApplicableTradeTax[ram:CategoryCode='S']/ram:ExemptionReason", nsmgr);
        Assert.AreEqual(expectedKept, reason != null);
        if (expectedKept)
        {
            Assert.IsEmpty(_ValidateAgainstSchema(doc, profile));
            Assert.AreEqual("#F202600004#", InvoiceDescriptor.Load(_Save(desc, profile)).Taxes.First(t => t.CategoryCode == TaxCategoryCodes.S).ExemptionReason);
        }
    } // !TestExemptionReasonOnStandardRateIsOnlyKeptInExtended()


    [TestMethod]
    public void TestOfficialSamplesRoundTripSchemaValid()
    {
        // all sample invoices of the ZUGFeRD 2.6 package are loaded and written again in their own profile
        var sampleFolder = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\zugferd26de\Beispiele");
        var files = Directory.GetFiles(sampleFolder, "*.xml", SearchOption.AllDirectories);
        Assert.IsNotEmpty(files);

        var failures = new List<string>();
        foreach (var file in files)
        {
            InvoiceDescriptor desc;
            using (var stream = File.OpenRead(file))
            {
                desc = InvoiceDescriptor.Load(stream);
            }

            var doc = _SaveAndLoadXml(desc, desc.Profile, out _);
            var errors = _ValidateAgainstSchema(doc, desc.Profile);
            if (errors.Count > 0)
            {
                failures.Add($"{Path.GetFileName(file)} ({desc.Profile}): {string.Join(" | ", errors)}");
            }
        }

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    } // !TestOfficialSamplesRoundTripSchemaValid()
}
