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
/// Regression tests for data that got lost when ZUGFeRD 1.0 and 2.0 sample invoices
/// were loaded and written again.
/// </summary>
[TestClass]
public class CorpusFixLegacyTests : TestBase
{
    private const string ZUGFeRD1ExtendedSample = @"..\..\..\..\..\demodata\ZUGFeRD-invoice-1.0.xml";
    private const string ZUGFeRD20NonRsmSample = @"..\..\..\..\..\demodata\xRechnung\non_rsm_zugferd-invoice.xml";


    [TestMethod]
    public void TestVersion20CreditorAccountWithoutFinancialInstitution()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD20NonRsmSample));

        Assert.HasCount(1, desc.CreditorBankAccounts);
        Assert.AreEqual("DE12 1234 4321 9876 00", desc.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual("Global Supplies Financial Services", desc.CreditorBankAccounts[0].Name);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.HasCount(1, reloaded.CreditorBankAccounts);
        Assert.AreEqual("DE12 1234 4321 9876 00", reloaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual("Global Supplies Financial Services", reloaded.CreditorBankAccounts[0].Name);
    } // !TestVersion20CreditorAccountWithoutFinancialInstitution()


    [TestMethod]
    public void TestVersion1AccountsWithoutFinancialInstitution()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddCreditorFinancialAccount("DE02120300000000202099", null, name: "Second Account");
        desc.AddDebitorFinancialAccount("DE02120300000000202052", null);

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        Assert.IsNull(doc.SelectSingleNode("//ram:SpecifiedTradeSettlementPaymentMeans[ram:PayeePartyCreditorFinancialAccount/ram:IBANID='DE02120300000000202099']/ram:PayeeSpecifiedCreditorFinancialInstitution", nsmgr));
        Assert.IsNull(doc.SelectSingleNode("//ram:PayerSpecifiedDebtorFinancialInstitution", nsmgr));

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.HasCount(2, reloaded.CreditorBankAccounts);
        Assert.AreEqual("DE02120300000000202099", reloaded.CreditorBankAccounts[1].IBAN);
        Assert.AreEqual("Second Account", reloaded.CreditorBankAccounts[1].Name);
        Assert.HasCount(1, reloaded.DebitorBankAccounts);
        Assert.AreEqual("DE02120300000000202052", reloaded.DebitorBankAccounts[0].IBAN);
    } // !TestVersion1AccountsWithoutFinancialInstitution()


    [TestMethod]
    public void TestVersion1ComfortHeaderAllowanceBasisAmount()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Rabatte.xml"));
        Assert.AreEqual(10.00m, desc.GetTradeAllowances()[0].BasisAmount);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version1, Profile.Comfort);
        var allowances = reloaded.GetTradeAllowances();
        Assert.AreEqual(10.00m, allowances[0].BasisAmount);
        Assert.AreEqual(137.30m, allowances[1].BasisAmount);
        Assert.IsNull(allowances[0].ChargePercentage);
    } // !TestVersion1ComfortHeaderAllowanceBasisAmount()


    [TestMethod]
    public void TestVersion1ExtendedHeaderAllowanceCalculationPercent()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD1ExtendedSample));
        Assert.AreEqual(2.00m, desc.GetTradeAllowances()[0].ChargePercentage);
        Assert.IsNull(desc.GetTradeAllowances()[2].ChargePercentage);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        var allowances = reloaded.GetTradeAllowances();
        Assert.AreEqual(2.00m, allowances[0].ChargePercentage);
        Assert.AreEqual(280.00m, allowances[0].BasisAmount);
        Assert.AreEqual(5.60m, allowances[0].ActualAmount);
        Assert.IsNull(allowances[2].ChargePercentage);
    } // !TestVersion1ExtendedHeaderAllowanceCalculationPercent()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1LogisticsServiceChargeCurrency(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddLogisticsServiceCharge(3.00m, "Transportkosten", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

        var doc = _save(desc, ZUGFeRDVersion.Version1, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, profile);
        var nsmgr = _createNamespaceManager(doc);
        var amountNode = doc.SelectSingleNode("//ram:SpecifiedLogisticsServiceCharge/ram:AppliedAmount", nsmgr);
        Assert.IsNotNull(amountNode);
        Assert.AreEqual("EUR", amountNode.Attributes?["currencyID"]?.Value);
        Assert.AreEqual("3.00", amountNode.InnerText);
    } // !TestVersion1LogisticsServiceChargeCurrency()


    [TestMethod]
    [DataRow(ZUGFeRD1ExtendedSample, ZUGFeRDVersion.Version1)]
    [DataRow(@"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_EXTENDED_Warenrechnung.xml", ZUGFeRDVersion.Version20)]
    public void TestPaymentDiscountTermsBasisPeriodMeasure(string path, ZUGFeRDVersion version)
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(path));
        var terms = desc.GetTradePaymentTerms().Single(t => t.PaymentTermsType == PaymentTermsType.Skonto);
        Assert.AreEqual(14, terms.DueDays);
        Assert.AreEqual(2.00m, terms.Percentage);

        var doc = _save(desc, version, Profile.Extended);
        _assertSchemaValid(doc, version, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        var measureNode = doc.SelectSingleNode("//ram:ApplicableTradePaymentDiscountTerms/ram:BasisPeriodMeasure", nsmgr);
        Assert.IsNotNull(measureNode);
        Assert.AreEqual("DAY", measureNode.Attributes?["unitCode"]?.Value);
        Assert.AreEqual("14", measureNode.InnerText);

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        var reloadedTerms = reloaded.GetTradePaymentTerms().Single(t => t.PaymentTermsType == PaymentTermsType.Skonto);
        Assert.AreEqual(14, reloadedTerms.DueDays);
        Assert.AreEqual(2.00m, reloadedTerms.Percentage);
    } // !TestPaymentDiscountTermsBasisPeriodMeasure()


    [TestMethod]
    public void TestVersion1LineNoteSubjectCode()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD1ExtendedSample));
        var notes = desc.GetTradeLineItems().SelectMany(i => i.AssociatedDocument.Notes).ToList();
        Assert.IsTrue(notes.Any(n => n.SubjectCode == SubjectCodes.AAY));

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        Assert.IsNotNull(doc.SelectSingleNode("//ram:AssociatedDocumentLineDocument/ram:IncludedNote[ram:SubjectCode='AAY']", nsmgr));
    } // !TestVersion1LineNoteSubjectCode()


    [TestMethod]
    [DataRow(ZUGFeRD1ExtendedSample, ZUGFeRDVersion.Version1)]
    [DataRow(@"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_EXTENDED_Warenrechnung.xml", ZUGFeRDVersion.Version20)]
    public void TestShipToContactFromSample(string path, ZUGFeRDVersion version)
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(path));
        Assert.IsNotNull(desc.ShipToContact);
        Assert.AreEqual("8211", desc.ShipToContact.OrgUnit);

        var reloaded = _roundtrip(desc, version, Profile.Extended);
        Assert.IsNotNull(reloaded.ShipToContact);
        Assert.AreEqual("8211", reloaded.ShipToContact.OrgUnit);
        Assert.AreEqual(desc.ShipTo.Name, reloaded.ShipTo.Name);
    } // !TestShipToContactFromSample()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Extended)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended)]
    public void TestShipToContactRoundtrip(ZUGFeRDVersion version, Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ShipTo = new Party { Name = "Lager", Street = "Hafenstr. 1", Postcode = "20457", City = "Hamburg", Country = CountryCodes.DE };
        desc.ShipToContact = new Contact { Name = "Max Lager", OrgUnit = "Wareneingang", PhoneNo = "+49 40 1234", EmailAddress = "lager@example.com" };

        var reloaded = _roundtrip(desc, version, profile);
        Assert.IsNotNull(reloaded.ShipToContact);
        Assert.AreEqual("Max Lager", reloaded.ShipToContact.Name);
        Assert.AreEqual("Wareneingang", reloaded.ShipToContact.OrgUnit);
        Assert.AreEqual("+49 40 1234", reloaded.ShipToContact.PhoneNo);
        Assert.AreEqual("lager@example.com", reloaded.ShipToContact.EmailAddress);
    } // !TestShipToContactRoundtrip()


    [TestMethod]
    public void TestVersion1AdditionalReferencedDocumentReferenceTypeCode()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD1ExtendedSample));
        Assert.HasCount(1, desc.AdditionalReferencedDocuments);
        Assert.AreEqual("A456123", desc.AdditionalReferencedDocuments[0].ID);
        Assert.IsNull(desc.AdditionalReferencedDocuments[0].TypeCode);
        Assert.AreEqual(ReferenceTypeCodes.VN, desc.AdditionalReferencedDocuments[0].ReferenceTypeCode);

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        var node = doc.SelectSingleNode("//ram:ApplicableSupplyChainTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
        Assert.AreEqual("VN", node?.SelectSingleNode("ram:TypeCode", nsmgr)?.InnerText);
        Assert.IsNull(node?.SelectSingleNode("ram:ReferenceTypeCode", nsmgr));

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual(ReferenceTypeCodes.VN, reloaded.AdditionalReferencedDocuments[0].ReferenceTypeCode);
        Assert.IsNull(reloaded.AdditionalReferencedDocuments[0].TypeCode);
    } // !TestVersion1AdditionalReferencedDocumentReferenceTypeCode()


    [TestMethod]
    public void TestVersion20PackageQuantityUnitCode()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_EXTENDED_Warenrechnung.xml"));
        var item = desc.GetTradeLineItems()[0];
        Assert.AreEqual(4m, item.PackageQuantity);
        Assert.AreEqual(QuantityCodes.XCT, item.PackageUnitCode);

        var doc = _save(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        Assert.AreEqual("CT", doc.SelectSingleNode("(//ram:SpecifiedLineTradeDelivery/ram:PackageQuantity)[1]/@unitCode", nsmgr)?.Value);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.AreEqual(4m, reloaded.GetTradeLineItems()[0].PackageQuantity);
        Assert.AreEqual(QuantityCodes.XCT, reloaded.GetTradeLineItems()[0].PackageUnitCode);
    } // !TestVersion20PackageQuantityUnitCode()


    [TestMethod]
    public void TestVersion20ChargeFreeQuantityUnitCode()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradeLineItems()[0].SetChargeFreeQuantity(2m, QuantityCodes.H87);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.AreEqual(2m, reloaded.GetTradeLineItems()[0].ChargeFreeQuantity);
        Assert.AreEqual(QuantityCodes.H87, reloaded.GetTradeLineItems()[0].ChargeFreeUnitCode);
    } // !TestVersion20ChargeFreeQuantityUnitCode()


    [TestMethod]
    public void TestVersion1LineProductDetailsFromSample()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD1ExtendedSample));
        _assertVersion1SampleLineProductDetails(desc);

        var doc = _save(desc, ZUGFeRDVersion.Version1, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version1, Profile.Extended);
        var nsmgr = _createNamespaceManager(doc);
        Assert.AreEqual("CT", doc.SelectSingleNode("(//ram:SpecifiedSupplyChainTradeDelivery/ram:PackageQuantity)[1]/@unitCode", nsmgr)?.Value);

        _assertVersion1SampleLineProductDetails(InvoiceDescriptor.Load(_toStream(doc)));
    } // !TestVersion1LineProductDetailsFromSample()


    [TestMethod]
    public void TestVersion1LineProductDetailsRoundtrip()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.GetTradeLineItems()[0];
        item.SetChargeFreeQuantity(1m, QuantityCodes.H87);
        item.OriginTradeCountry = CountryCodes.FR;

        var reloadedItem = _roundtrip(desc, ZUGFeRDVersion.Version1, Profile.Extended).GetTradeLineItems()[0];
        Assert.AreEqual(1m, reloadedItem.ChargeFreeQuantity);
        Assert.AreEqual(QuantityCodes.H87, reloadedItem.ChargeFreeUnitCode);
        Assert.AreEqual(CountryCodes.FR, reloadedItem.OriginTradeCountry);

        // structured product details are Extended only
        var comfortItem = _roundtrip(desc, ZUGFeRDVersion.Version1, Profile.Comfort).GetTradeLineItems()[0];
        Assert.IsNull(comfortItem.ChargeFreeQuantity);
        Assert.IsNull(comfortItem.OriginTradeCountry);
    } // !TestVersion1LineProductDetailsRoundtrip()


    [TestMethod]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20PartyElectronicAddress(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetSellerElectronicAddress("seller@example.com", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        desc.SetBuyerElectronicAddress("991-12345-67", ElectronicAddressSchemeIdentifiers.LeitwegId);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, profile);
        Assert.AreEqual("seller@example.com", reloaded.SellerElectronicAddress?.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp, reloaded.SellerElectronicAddress?.ElectronicAddressSchemeID);
        Assert.AreEqual("991-12345-67", reloaded.BuyerElectronicAddress?.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.LeitwegId, reloaded.BuyerElectronicAddress?.ElectronicAddressSchemeID);
    } // !TestVersion20PartyElectronicAddress()


    [TestMethod]
    public void TestVersion20ShipToElectronicAddressExtended()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.ShipTo = new Party { Name = "Lager Süd", Street = "Lagerweg 1", Postcode = "80333", City = "München", Country = CountryCodes.DE };
        desc.ShipToElectronicAddress = new ElectronicAddress { Address = "999999999", ElectronicAddressSchemeID = ElectronicAddressSchemeIdentifiers.GermanyVatNumber };

        var doc = _save(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, Profile.Extended);

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual("999999999", reloaded.ShipToElectronicAddress?.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.GermanyVatNumber, reloaded.ShipToElectronicAddress?.ElectronicAddressSchemeID);

        // EN16931 does not use the deliver-to electronic address
        var comfort = _save(desc, ZUGFeRDVersion.Version20, Profile.Comfort);
        Assert.IsNull(comfort.SelectSingleNode("//*[local-name()='ShipToTradeParty']/*[local-name()='URIUniversalCommunication']"));
    } // !TestVersion20ShipToElectronicAddressExtended()


    [TestMethod]
    public void TestVersion20SaveBasicWLToFile()
    {
        var desc = InvoiceProvider.CreateInvoice();
        string path = Path.Combine(Path.GetTempPath(), $"basicwl20_{Guid.NewGuid():N}.xml");
        try
        {
            desc.Save(path, ZUGFeRDVersion.Version20, Profile.BasicWL);
            Assert.AreEqual(Profile.BasicWL, InvoiceDescriptor.Load(path).Profile);
        }
        finally
        {
            File.Delete(path);
        }
    } // !TestVersion20SaveBasicWLToFile()


    [TestMethod]
    public void TestVersion20LineTaxExemptionReasonFromSample()
    {
        const string reason = "Kein Ausweis der Umsatzsteuer bei innergemeinschaftlichen Lieferungen";
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD20NonRsmSample));
        Assert.AreEqual(reason, desc.GetTradeLineItems()[0].TaxExemptionReason);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.AreEqual(reason, reloaded.GetTradeLineItems()[0].TaxExemptionReason);
    } // !TestVersion20LineTaxExemptionReasonFromSample()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20LineTaxExemptionReasonRoundtrip(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        var item = desc.GetTradeLineItems()[0];
        item.TaxExemptionReason = "Steuerfreie innergemeinschaftliche Lieferung";
        item.TaxExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_IC;

        var reloadedItem = _roundtrip(desc, ZUGFeRDVersion.Version20, profile).GetTradeLineItems()[0];
        if (profile == Profile.Extended)
        {
            Assert.AreEqual("Steuerfreie innergemeinschaftliche Lieferung", reloadedItem.TaxExemptionReason);
            Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_IC, reloadedItem.TaxExemptionReasonCode);
        }
        else
        {
            // line level exemption reasons are Extended only (BT-X-96, BT-X-97)
            Assert.IsTrue(string.IsNullOrEmpty(reloadedItem.TaxExemptionReason));
            Assert.IsNull(reloadedItem.TaxExemptionReasonCode);
        }
    } // !TestVersion20LineTaxExemptionReasonRoundtrip()


    [TestMethod]
    public void TestVersion20OriginTradeCountryFromSample()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(ZUGFeRD20NonRsmSample));
        Assert.AreEqual(CountryCodes.DE, desc.GetTradeLineItems()[0].OriginTradeCountry);

        var reloaded = _roundtrip(desc, ZUGFeRDVersion.Version20, Profile.Extended);
        Assert.AreEqual(CountryCodes.DE, reloaded.GetTradeLineItems()[0].OriginTradeCountry);
    } // !TestVersion20OriginTradeCountryFromSample()


    [TestMethod]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20OriginTradeCountryRoundtrip(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradeLineItems()[0].OriginTradeCountry = CountryCodes.FR;

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);
        var nsmgr = _createNamespaceManager(doc);
        var countryNode = doc.SelectSingleNode("//ram:SpecifiedTradeProduct/ram:OriginTradeCountry/ram:ID", nsmgr);

        if (profile == Profile.Basic)
        {
            Assert.IsNull(countryNode); // BT-159 is not part of BASIC
            return;
        }

        Assert.AreEqual("FR", countryNode?.InnerText);
        Assert.AreEqual(CountryCodes.FR, InvoiceDescriptor.Load(_toStream(doc)).GetTradeLineItems()[0].OriginTradeCountry);
    } // !TestVersion20OriginTradeCountryRoundtrip()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    public void TestVersion20MinimumAndBasicWLWithoutLineItems(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        var nsmgr = _createNamespaceManager(doc);
        Assert.IsNull(doc.SelectSingleNode("//ram:IncludedSupplyChainTradeLineItem", nsmgr));
        Assert.IsNotNull(doc.SelectSingleNode("//ram:SpecifiedTradeSettlementHeaderMonetarySummation", nsmgr));
    } // !TestVersion20MinimumAndBasicWLWithoutLineItems()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    public void TestVersion20MinimumAndBasicWLSchemaValid(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.InvoiceInformation; // the basicwl_minimum schema only allows 751
        desc.BillingPeriodStart = new DateTime(2018, 3, 1, 0, 0, 0, DateTimeKind.Unspecified);
        desc.BillingPeriodEnd = new DateTime(2018, 3, 31, 0, 0, 0, DateTimeKind.Unspecified);
        desc.AddAdditionalReferencedDocument("ADD-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument);
        desc.GetApplicableTradeTaxes()[0].SetTaxPointDate(new DateTime(2018, 3, 5, 0, 0, 0, DateTimeKind.Unspecified), null);
        desc.PaymentMeans.Information = "Bitte überweisen";

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual(desc.InvoiceNo, reloaded.InvoiceNo);
        Assert.AreEqual(desc.GrandTotalAmount, reloaded.GrandTotalAmount);
    } // !TestVersion20MinimumAndBasicWLSchemaValid()


    [TestMethod]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion20RichInvoiceSchemaValid(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddDebitorFinancialAccount("DE02120300000000202052", null, id: "DEBTOR-ID");
        desc.AddLogisticsServiceCharge(3.00m, "Transportkosten", TaxTypes.VAT, TaxCategoryCodes.S, 19m);

        var doc = _save(desc, ZUGFeRDVersion.Version20, profile);
        _assertSchemaValid(doc, ZUGFeRDVersion.Version20, profile);

        var reloaded = InvoiceDescriptor.Load(_toStream(doc));
        Assert.AreEqual("DE02120300000000202052", reloaded.DebitorBankAccounts.Single().IBAN);
        Assert.HasCount(profile == Profile.Extended ? 1 : 0, reloaded.GetLogisticsServiceCharges());
    } // !TestVersion20RichInvoiceSchemaValid()


    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void TestVersion1RichInvoiceSchemaValid(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Seller.Description = "Sitz der Gesellschaft: Berlin";
        var item = desc.GetTradeLineItems()[0];
        item.SetDeliveryNoteReferencedDocument("DN-LINE-1", new DateTime(2018, 3, 2, 0, 0, 0, DateTimeKind.Unspecified), "7");
        item.ActualDeliveryDate = new DateTime(2018, 3, 3, 0, 0, 0, DateTimeKind.Unspecified);

        var reloadedItem = _roundtrip(desc, ZUGFeRDVersion.Version1, profile).GetTradeLineItems()[0];
        Assert.AreEqual("DN-LINE-1", reloadedItem.DeliveryNoteReferencedDocument?.ID);
        Assert.AreEqual(new DateTime(2018, 3, 3, 0, 0, 0, DateTimeKind.Unspecified), reloadedItem.ActualDeliveryDate);
    } // !TestVersion1RichInvoiceSchemaValid()


    private static void _assertVersion1SampleLineProductDetails(InvoiceDescriptor desc)
    {
        var items = desc.GetTradeLineItems();
        // items[0] is a pure note line
        Assert.AreEqual(4m, items[1].PackageQuantity);
        Assert.AreEqual(QuantityCodes.XCT, items[1].PackageUnitCode);
        Assert.HasCount(1, items[1].ApplicableProductCharacteristics);
        Assert.AreEqual("Verpackungsart", items[1].ApplicableProductCharacteristics[0].Description);
        Assert.AreEqual("BO", items[1].ApplicableProductCharacteristics[0].Value);

        var itemWithIncludedProducts = items.Single(i => i.IncludedReferencedProducts.Count > 0);
        Assert.AreEqual(QuantityCodes.XPX, itemWithIncludedProducts.PackageUnitCode);
        Assert.HasCount(3, itemWithIncludedProducts.IncludedReferencedProducts);
        var includedProduct = itemWithIncludedProducts.IncludedReferencedProducts[0];
        Assert.AreEqual("4123456001035", includedProduct.GlobalID.ID);
        Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, includedProduct.GlobalID.SchemeID);
        Assert.AreEqual("JOG103", includedProduct.SellerAssignedID);
        Assert.AreEqual("Erdbeer 20 x 150g Becher", includedProduct.Name);
        Assert.AreEqual(20m, includedProduct.UnitQuantity);
        Assert.AreEqual(QuantityCodes.C62, includedProduct.UnitCode);
    } // !_assertVersion1SampleLineProductDetails()


    [TestMethod]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.Basic)]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.Extended)]
    public void Version20WritesContractProjectAndAccountingAccounts(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        if (profile == Profile.BasicWL)
        {
            desc.Type = InvoiceType.InvoiceInformation; // 2.0 BasicWL only allows 751
        }
        var contractDate = new DateTime(2024, 5, 6, 0, 0, 0, DateTimeKind.Unspecified);
        desc.ContractReferencedDocument = new ContractReferencedDocument { ID = "C-4711", IssueDateTime = contractDate };
        desc.SpecifiedProcuringProject = new SpecifiedProcuringProject { ID = "P-1", Name = "Project One" };
        desc.AddReceivableSpecifiedTradeAccountingAccount("H-100", AccountingAccountTypeCodes.Financial);
        desc.AddReceivableSpecifiedTradeAccountingAccount("H-200");
        var line = desc.GetTradeLineItems()[0];
        line.ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount { TradeAccountID = "L-100", TradeAccountTypeCode = AccountingAccountTypeCodes.Financial });
        line.ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount { TradeAccountID = "L-200" });

        var loaded = _roundtrip(desc, ZUGFeRDVersion.Version20, profile);

        // BT-12, BasicWL and above
        Assert.AreEqual("C-4711", loaded.ContractReferencedDocument?.ID);
        Assert.AreEqual(contractDate, loaded.ContractReferencedDocument?.IssueDateTime);

        // BT-19, BasicWL and above; only Extended allows several accounts and the type code
        var headerAccounts = loaded.GetReceivableSpecifiedTradeAccountingAccounts();
        Assert.AreEqual("H-100", headerAccounts[0].TradeAccountID);
        Assert.HasCount(profile == Profile.Extended ? 2 : 1, headerAccounts);
        Assert.AreEqual(profile == Profile.Extended ? AccountingAccountTypeCodes.Financial : null, headerAccounts[0].TradeAccountTypeCode);

        var isComfortOrExtended = profile == Profile.Comfort || profile == Profile.Extended;

        // BT-11, Comfort and Extended
        Assert.AreEqual(isComfortOrExtended ? "P-1" : null, loaded.SpecifiedProcuringProject?.ID);
        Assert.AreEqual(isComfortOrExtended ? "Project One" : null, loaded.SpecifiedProcuringProject?.Name);

        // BT-133, Comfort and Extended
        if (isComfortOrExtended)
        {
            var lineAccounts = loaded.GetTradeLineItems()[0].ReceivableSpecifiedTradeAccountingAccounts;
            Assert.HasCount(profile == Profile.Extended ? 2 : 1, lineAccounts);
            Assert.AreEqual("L-100", lineAccounts[0].TradeAccountID);
            Assert.AreEqual(profile == Profile.Extended ? AccountingAccountTypeCodes.Financial : null, lineAccounts[0].TradeAccountTypeCode);
        }
        else if (loaded.GetTradeLineItems().Count > 0)
        {
            Assert.IsEmpty(loaded.GetTradeLineItems()[0].ReceivableSpecifiedTradeAccountingAccounts);
        }
    } // !Version20WritesContractProjectAndAccountingAccounts()


    private static InvoiceDescriptor _roundtrip(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile)
    {
        var doc = _save(desc, version, profile);
        _assertSchemaValid(doc, version, profile);
        return InvoiceDescriptor.Load(_toStream(doc));
    } // !_roundtrip()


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
            ZUGFeRDVersion.Version20 when profile == Profile.Comfort || profile == Profile.Basic => @"..\..\..\..\..\documentation\zugferd20\Schema\EN16931\zugferd2p0_en16931.xsd",
            ZUGFeRDVersion.Version20 when profile == Profile.Minimum || profile == Profile.BasicWL => @"..\..\..\..\..\documentation\zugferd20\Schema\BASIC und MINIMUM\zugferd2p0_basicwl_minimum.xsd",
            _ => throw new NotSupportedException($"No schema for {version}/{profile}")
        };

        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(schemaPath));
        doc.Schemas = schemas;

        var errors = new List<string>();
        doc.Validate((_, args) => errors.Add($"{args.Severity}: {args.Message}"));
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    } // !_assertSchemaValid()
}
