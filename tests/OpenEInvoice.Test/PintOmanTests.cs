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
/// Tests for Peppol PINT OM, the billing specification of Oman
/// </summary>
[TestClass]
public class PintOmanTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _SaveAsUbl(_CreateInvoice());

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("urn:peppol:pint:billing-1@om-1", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("10000000000000000000", _Value(doc, "/*/cbc:InvoiceTypeCode/@name"), "the transaction type is the name of the type code");
        Assert.AreEqual("380", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.IsNull(_Value(doc, "/*/cbc:ProfileExecutionID"));
        Assert.AreEqual("17:38:00", _Value(doc, "/*/cbc:IssueTime"));
        Assert.AreEqual("0248", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cbc:EndpointID/@schemeID"));

        // line 1: goods at 5 % with HS and ISIC code
        const string line1 = "//cac:InvoiceLine[cbc:ID='1']";
        Assert.AreEqual("273200", _Value(doc, line1 + "/cac:Item/cac:AdditionalItemIdentification/cbc:ID[@schemeName='CC']"));
        Assert.AreEqual("00000000", _Value(doc, line1 + "/cac:Item/cac:ItemSpecificationDocumentReference/cbc:ID[@schemeName='MP']"));
        Assert.AreEqual("G", _Value(doc, line1 + "/cac:Item/cac:ItemSpecificationDocumentReference/cbc:DocumentTypeCode"));
        Assert.AreEqual("940542000001", _Value(doc, line1 + "/cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode[@listID='HS']"));
        Assert.AreEqual(1, doc.SelectNodes(line1 + "/cac:Item/cac:CommodityClassification", _NamespaceManager(doc))!.Count, "only the HS code is an item classification");
        Assert.AreEqual("250.000", _Value(doc, line1 + "/cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("5250.000", _Value(doc, line1 + "/cac:ItemPriceExtension/cbc:Amount"));

        // line 2: exempt service with its service type, no rate, the reason and a zero line VAT
        const string line2 = "//cac:InvoiceLine[cbc:ID='2']";
        Assert.AreEqual("72000000", _Value(doc, line2 + "/cac:Item/cac:ItemSpecificationDocumentReference/cbc:ID[@schemeName='MP']"));
        Assert.AreEqual("S", _Value(doc, line2 + "/cac:Item/cac:ItemSpecificationDocumentReference/cbc:DocumentTypeCode"));
        Assert.IsNull(_Value(doc, line2 + "/cac:Item/cac:ClassifiedTaxCategory/cbc:Percent"));
        Assert.AreEqual("VATEX-OM-04", _Value(doc, line2 + "/cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("0.000", _Value(doc, line2 + "/cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount"));

        // the zero rated breakdown carries its reason, unlike EN 16931
        Assert.AreEqual("VATZR-OM-01", _Value(doc, "//cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='Z']/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.IsNull(_Value(doc, "//cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID='E']/cac:TaxCategory/cbc:Percent"));
        Assert.AreEqual("6077.500", _Value(doc, "//cac:LegalMonetaryTotal/cbc:PayableAmount"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestInvoiceIsReadAndWrittenAgain()
    {
        var desc = _CreateInvoice();
        var loaded = _Reload(desc);

        Assert.AreEqual(Profile.PintOM, loaded.Profile);
        Assert.AreEqual("10000000000000000000", loaded.TransactionTypeCode);
        var service = loaded.GetTradeLineItems()[1];
        Assert.AreEqual("S", service.NatureCode);
        Assert.AreEqual("681000", service.GetDesignatedProductClassifications().Single(c => c.ListID == DesignatedProductClassificationClassCodes.CC).ClassCode);
        Assert.AreEqual("72000000", service.GetDesignatedProductClassifications().Single(c => c.ListID == DesignatedProductClassificationClassCodes.MP).ClassCode);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_OM_04, service.TaxExemptionReasonCode);
        Assert.IsFalse(loaded.GetTradeLineItems()[0].GetDesignatedProductClassifications().Any(c => c.ListID == DesignatedProductClassificationClassCodes.MP),
            "goods without service type get none on reading");
        Assert.AreEqual(_SaveAsUbl(desc).OuterXml, _SaveAsUbl(loaded).OuterXml);
    } // !TestInvoiceIsReadAndWrittenAgain()


    [TestMethod]
    public void TestCreditNoteCarriesReasonAndPrecedingUuid()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.CreditNoteReasonCode = "VAL";
        desc.AddInvoiceReferencedDocument("OM-1000", new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified));
        desc.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = "a6e8090a-529e-54a4-9aac-3404ad7b060d";

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("10000000000000000000", _Value(doc, "/*/cbc:CreditNoteTypeCode/@name"));
        Assert.AreEqual("a6e8090a-529e-54a4-9aac-3404ad7b060d", _Value(doc, "//cac:BillingReference/cac:InvoiceDocumentReference/cbc:UUID"));
        Assert.AreEqual("VAL", _Value(doc, "//cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentStatusCode"));
        Assert.IsNull(_Value(doc, "//cac:DiscrepancyResponse"), "PINT OM gives the reason in the billing reference");

        var loaded = _Reload(desc);
        Assert.AreEqual("VAL", loaded.CreditNoteReasonCode);
        Assert.AreEqual("a6e8090a-529e-54a4-9aac-3404ad7b060d", loaded.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier);

        desc.CreditNoteReasonCode = "XYZ";
        Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc), "the reason is one of CAN, VAT, VAL, QTY, OTH");
    } // !TestCreditNoteCarriesReasonAndPrecedingUuid()


    [TestMethod]
    [DataRow("transaction type", "IBR-001-OM")]
    [DataRow("both invoice kinds", "CL-03-OM")]
    [DataRow("uuid version 4", "IBR-002-OM")]
    [DataRow("issue time", "ALIGNED-IBRP-016-OM")]
    [DataRow("seller address", "IBR-010-OM")]
    [DataRow("seller phone", "IBR-011-OM")]
    [DataRow("vat identifier", "IBR-003-OM")]
    [DataRow("standard rate", "ALIGNED-IBRP-S-05-OM")]
    [DataRow("exemption code", "CL-05-OM")]
    [DataRow("breakdown exemption code", "IBR-069-OM")]
    [DataRow("goods or services", "IBR-078-OM")]
    [DataRow("hs code", "IBR-080-OM")]
    [DataRow("isic code", "IBR-081-OM")]
    [DataRow("currency", "IBR-034-OM")]
    public void TestRejectsWhatTheSpecificationDoesNotAllow(string change, string rule)
    {
        var desc = _CreateInvoice();
        var line = desc.GetTradeLineItems()[0];
        switch (change)
        {
            case "transaction type": desc.TransactionTypeCode = "10000000"; break;
            case "both invoice kinds": desc.TransactionTypeCode = "11000000000000000000"; break;
            case "uuid version 4": desc.UniversallyUniqueIdentifier = "4b6000ca-0128-4bdc-99a6-406f2909247f"; break;
            case "issue time": desc.InvoiceIssueTime = null; break;
            case "seller address": desc.Seller.AddressLine3 = null; break;
            case "seller phone": desc.SellerContact.PhoneNo = null; break;
            case "vat identifier": desc.SellerTaxRegistration[0].No = "1234567890"; break;
            case "standard rate": line.TaxPercent = 10m; break;
            case "exemption code": desc.GetTradeLineItems()[1].TaxExemptionReasonCode = TaxExemptionReasonCodes.VATEX_EU_132; break;
            case "breakdown exemption code": desc.Taxes.Single(t => t.CategoryCode == TaxCategoryCodes.Z).ExemptionReasonCode = null; break;
            case "goods or services": line.NatureCode = null; break;
            case "hs code": line.GetDesignatedProductClassifications().Single(c => c.ListID == DesignatedProductClassificationClassCodes.HS).ClassCode = "940542"; break;
            case "isic code": line.GetDesignatedProductClassifications().RemoveAll(c => c.ListID == DesignatedProductClassificationClassCodes.CC); break;
            case "currency": desc.Currency = CurrencyCodes.USD; break;
        }

        Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc), $"{change} ({rule})");
    } // !TestRejectsWhatTheSpecificationDoesNotAllow()


    [TestMethod]
    public void TestAmountsKeepTheBaisa()
    {
        var desc = _CreateInvoice();
        desc.TransactionTypeCode = "01000000000000000000";
        var line = desc.GetTradeLineItems()[0];
        line.NetUnitPrice = 0.047m;
        line.BilledQuantity = 1m;

        var doc = _SaveAsUbl(desc);

        // the Omani rial has 1000 baisa: amounts keep three decimals (IBR-DEC-03-OM)
        Assert.AreEqual("0.047", _Value(doc, "//cac:InvoiceLine[cbc:ID='1']/cbc:LineExtensionAmount"));
        Assert.AreEqual("0.002", _Value(doc, "//cac:InvoiceLine[cbc:ID='1']/cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("6077.500", _Value(doc, "//cac:LegalMonetaryTotal/cbc:PayableAmount"));
    } // !TestAmountsKeepTheBaisa()


    [TestMethod]
    public void TestCiiIsNotSupported()
    {
        Assert.ThrowsExactly<UnsupportedException>(() => _CreateInvoice().Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.PintOM, ZUGFeRDFormats.CII));
    } // !TestCiiIsNotSupported()


    [TestMethod]
    public void TestSimplifiedTaxInvoiceNeedsNoItemCodes()
    {
        var desc = _CreateInvoice();
        desc.TransactionTypeCode = "01000000000000000000";
        foreach (var line in desc.GetTradeLineItems())
        {
            line.NatureCode = null;
            line.GetDesignatedProductClassifications().Clear();
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(_SaveAsUbl(desc))));
    } // !TestSimplifiedTaxInvoiceNeedsNoItemCodes()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("OM-1001", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.OMR);
        desc.Profile = Profile.PintOM;
        desc.TransactionTypeCode = "10000000000000000000";
        desc.UniversallyUniqueIdentifier = "02de16f6-2395-59ba-89c4-6de86caf661a";
        desc.InvoiceIssueTime = "17:38:00";

        desc.SetSeller("Salalah Logistics LLC", "111", "Sohar", "Al Khuwair Plaza, Office 12", CountryCodes.OM, addressLine3: "P.O. Box 1500");
        desc.Seller.Street2 = "Building 4";
        desc.AddSellerTaxRegistration("OM1234567890", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Mohammed Al-Harthy", phoneno: "+96826112233");
        desc.SetSellerElectronicAddress("1987654321", ElectronicAddressSchemeIdentifiers.OmanVATIdentificationNumber);
        desc.SetBuyer("Mazoon Holdings SAOC", "112", "Muscat", "Way 3012", CountryCodes.OM, addressLine3: "P.O. Box 77");
        desc.AddBuyerTaxRegistration("OM1345678901", TaxRegistrationSchemeID.VA);
        desc.SetBuyerElectronicAddress("1345678901", ElectronicAddressSchemeIdentifiers.OmanVATIdentificationNumber);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);

        var panel = desc.AddTradeLineItem("1", "LED ceiling panel 600x600 40W", netUnitPrice: 500m, unitCode: QuantityCodes.H87, billedQuantity: 10m,
            categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        panel.NatureCode = "G";
        panel.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "940542000001");
        panel.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CC, null, "273200");

        var rent = desc.AddTradeLineItem("2", "Residential rent December", netUnitPrice: 727.5m, unitCode: QuantityCodes.C62, billedQuantity: 1m,
            categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        rent.TaxExemptionReasonCode = TaxExemptionReasonCodes.VATEX_OM_04;
        rent.NatureCode = "S";
        rent.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CC, null, "681000");
        rent.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.MP, null, "72000000");

        var dates = desc.AddTradeLineItem("3", "Dates, 5 kg", netUnitPrice: 20m, unitCode: QuantityCodes.H87, billedQuantity: 5m,
            categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        dates.TaxExemptionReasonCode = TaxExemptionReasonCodes.VATZR_OM_01;
        dates.NatureCode = "G";
        dates.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "080410000001");
        dates.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CC, null, "107900");

        desc.AddApplicableTradeTax(5000m, 5m, 250m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(727.5m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReasonCode: TaxExemptionReasonCodes.VATEX_OM_04,
            exemptionReason: "Rental of properties for residential purposes");
        desc.AddApplicableTradeTax(100m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z, exemptionReasonCode: TaxExemptionReasonCodes.VATZR_OM_01,
            exemptionReason: "Qualifying supply of food items");
        desc.SetTotals(5827.5m, taxBasisAmount: 5827.5m, taxTotalAmount: 250m, grandTotalAmount: 6077.5m, duePayableAmount: 6077.5m);
        return desc;
    } // !_CreateInvoice()
} // !PintOmanTests
