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
using static OpenEInvoice.Test.PeppolTests;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Peppol PINT billing specifications (A-NZ, JP, SG, MY)
/// </summary>
[TestClass]
public class PintTests : TestBase
{
    [TestMethod]
    [DataRow(Profile.PintAUNZ, "urn:peppol:pint:billing-1@aunz-1")]
    [DataRow(Profile.PintJP, "urn:peppol:pint:billing-1@jp-1")]
    [DataRow(Profile.PintSG, "urn:peppol:pint:billing-1@sg-1")]
    [DataRow(Profile.PintMY, "urn:peppol:pint:billing-1@my-1")]
    [DataRow(Profile.PintAE, "urn:peppol:pint:billing-1@ae-1")]
    public void TestWritesIdentifiersAndValidSchema(Profile profile, string customizationID)
    {
        var desc = _CreateInvoice(profile);
        desc.BusinessProcess = null; // the test invoice carries the Peppol BIS process

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(customizationID, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("urn:peppol:bis:billing", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual(profile, _Reload(desc).Profile);
    } // !TestWritesIdentifiersAndValidSchema()


    [TestMethod]
    public void TestGivenBusinessProcessIsKept()
    {
        var desc = _CreateInvoice(Profile.PintAUNZ);
        desc.BusinessProcess = "urn:peppol:bis:selfbilling";

        Assert.AreEqual("urn:peppol:bis:selfbilling", _Value(_SaveAsUbl(desc), "/*/cbc:ProfileID"));
    } // !TestGivenBusinessProcessIsKept()


    [TestMethod]
    [DataRow(Profile.PintAUNZ)]
    [DataRow(Profile.PintJP)]
    [DataRow(Profile.PintSG)]
    [DataRow(Profile.PintMY)]
    [DataRow(Profile.PintAE)]
    public void TestCiiIsNotSupported(Profile profile)
    {
        var desc = _CreateInvoice(profile);

        Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII));
    } // !TestCiiIsNotSupported()


    [TestMethod]
    public void TestGstIsAllowed()
    {
        var desc = _CreateGstInvoice(Profile.PintAUNZ);

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("GST", _Value(doc, "//cac:InvoiceLine/cac:Item/cac:ClassifiedTaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("GST", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
    } // !TestGstIsAllowed()


    [TestMethod]
    public void TestGstIsNotAllowedForPeppolBis()
    {
        var desc = _CreateGstInvoice(Profile.Peppol);

        Assert.ThrowsExactly<UnsupportedException>(() => _SaveAsUbl(desc));
    } // !TestGstIsNotAllowedForPeppolBis()


    [TestMethod]
    public void TestElectronicAddressesAreRequired()
    {
        var desc = _CreateInvoice(Profile.PintJP);
        desc.BuyerElectronicAddress = null;
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "ibr-080");

        desc = _CreateInvoice(Profile.PintJP);
        desc.SellerElectronicAddress = null;
        ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "ibr-081");
    } // !TestElectronicAddressesAreRequired()


    [TestMethod]
    public void TestOrderReferenceIsNotRequired()
    {
        // unlike Peppol BIS (PEPPOL-EN16931-R003), PINT does not require a buyer reference or an order reference
        var desc = _CreateInvoice(Profile.PintAUNZ);
        desc.ReferenceOrderNo = null;
        desc.OrderNo = null;

        Assert.IsNotNull(_SaveAsUbl(desc));
    } // !TestOrderReferenceIsNotRequired()


    [TestMethod]
    [DataRow(Profile.PintAUNZ, "GST")]
    [DataRow(Profile.PintSG, "GST")]
    [DataRow(Profile.PintJP, "VAT")]
    public void TestTaxSchemeOfTaxIdentifier(Profile profile, string expectedScheme)
    {
        var desc = _CreateInvoice(profile);
        desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString();

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(expectedScheme, _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme[cbc:CompanyID='DE123456789']/cac:TaxScheme/cbc:ID"));
    } // !TestTaxSchemeOfTaxIdentifier()


    [TestMethod]
    public void TestReadTaxSchemeIsKept()
    {
        // Malaysia states the TIN with tax scheme GST and the SST registration with tax scheme VAT
        var desc = _CreateInvoice(Profile.PintMY);
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("TIN20211100090911", TaxRegistrationSchemeID.VA);
        desc.SellerTaxRegistration[0].TaxSchemeID = "GST";
        desc.AddSellerTaxRegistration("X88-1907-12345678", TaxRegistrationSchemeID.VA);

        var loaded = _Reload(desc);
        var doc = _SaveAsUbl(loaded);

        Assert.AreEqual("GST", loaded.SellerTaxRegistration[0].TaxSchemeID);
        Assert.AreEqual("GST", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme[cbc:CompanyID='TIN20211100090911']/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("VAT", _Value(doc, "//cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme[cbc:CompanyID='X88-1907-12345678']/cac:TaxScheme/cbc:ID"));
    } // !TestReadTaxSchemeIsKept()


    [TestMethod]
    public void TestSingaporeCategoriesAndPaymentMeans()
    {
        var desc = _CreateGstInvoice(Profile.PintSG, TaxCategoryCodes.SRCA_S);
        desc.UniversallyUniqueIdentifier = "f6c2b5b1-7f0c-4b7e-9c55-6a8d7d3b9e01";
        desc.SetPaymentMeans(PaymentMeansTypeCodes.PayNowSG);

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual("SRCA-S", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"));
        Assert.AreEqual("SRCA-S", _Value(doc, "//cac:InvoiceLine/cac:Item/cac:ClassifiedTaxCategory/cbc:ID"));
        Assert.AreEqual("Z02", _Value(doc, "//cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual(desc.UniversallyUniqueIdentifier, _Value(doc, "/*/cbc:UUID"));
        Assert.AreEqual(TaxCategoryCodes.SRCA_S, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxCategoryCodes.SRCA_S, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(PaymentMeansTypeCodes.PayNowSG, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual(desc.UniversallyUniqueIdentifier, loaded.UniversallyUniqueIdentifier);
    } // !TestSingaporeCategoriesAndPaymentMeans()


    [TestMethod]
    public void TestSingaporeGstNeedsUuid()
    {
        var desc = _CreateGstInvoice(Profile.PintSG, TaxCategoryCodes.SR);

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-108-GST-SG");
    } // !TestSingaporeGstNeedsUuid()


    [TestMethod]
    public void TestSingaporeGstNeedsSellerGstIdentifier()
    {
        var desc = _CreateGstInvoice(Profile.PintSG, TaxCategoryCodes.SR);
        desc.UniversallyUniqueIdentifier = Guid.NewGuid().ToString();
        desc.SellerTaxRegistration.RemoveAll(r => r.SchemeID == TaxRegistrationSchemeID.VA);

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-105-GST-SG");
    } // !TestSingaporeGstNeedsSellerGstIdentifier()


    [TestMethod]
    public void TestSingaporeOutOfScopeNeedsNoUuid()
    {
        var desc = _CreateGstInvoice(Profile.PintSG, TaxCategoryCodes.OS);

        Assert.IsNull(_Value(_SaveAsUbl(desc), "/*/cbc:UUID"));
    } // !TestSingaporeOutOfScopeNeedsNoUuid()


    [TestMethod]
    public void TestSingaporeTotalsInSgdAreKept()
    {
        var desc = _CreateInvoice(Profile.PintSG);
        desc.AddAdditionalReferencedDocument("SGD", AdditionalReferencedDocumentTypeCode.SgdTotalExclGstSG, name: "45785.25");

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);

        Assert.AreEqual("sgdtotal-excl-gst", _Value(doc, "/*/cac:AdditionalDocumentReference[cbc:ID='SGD']/cbc:DocumentTypeCode"));
        Assert.AreEqual(AdditionalReferencedDocumentTypeCode.SgdTotalExclGstSG,
            loaded.AdditionalReferencedDocuments.Single(d => d.ID == "SGD").TypeCode);
    } // !TestSingaporeTotalsInSgdAreKept()


    [TestMethod]
    public void TestTourismTaxHasNoRate()
    {
        var desc = _CreateInvoice(Profile.PintMY);
        foreach (var tax in desc.Taxes)
        {
            tax.TypeCode = TaxTypes.AAL;
            tax.CategoryCode = TaxCategoryCodes.TTX;
        }
        foreach (var item in desc.GetTradeLineItems())
        {
            item.TaxType = TaxTypes.AAL;
            item.TaxCategoryCode = TaxCategoryCodes.TTX;
        }

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("TTX", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"));
        Assert.IsNull(_Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:Percent"));
        Assert.IsNull(_Value(doc, "//cac:InvoiceLine/cac:Item/cac:ClassifiedTaxCategory/cbc:Percent"));
    } // !TestTourismTaxHasNoRate()


    [TestMethod]
    public void TestTaxBreakdownInAccountingCurrencyIsNotReadAsCategory()
    {
        // PINT adds a second VAT breakdown in the tax accounting currency (IBG-38), only the one in the invoice currency is BG-23
        var desc = _CreateInvoice(Profile.PintJP);
        var doc = _SaveAsUbl(desc);
        var nsmgr = _NamespaceManager(doc);
        var taxTotal = doc.SelectSingleNode("/*/cac:TaxTotal", nsmgr)!;
        var copy = (XmlElement)taxTotal.CloneNode(true);
        foreach (XmlElement amount in copy.SelectNodes(".//*[@currencyID]", nsmgr)!)
        {
            amount.SetAttribute("currencyID", "JPY");
        }
        taxTotal.ParentNode!.InsertAfter(copy, taxTotal);

        var loaded = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(doc.OuterXml)));

        Assert.AreEqual(desc.Taxes.Count, loaded.Taxes.Count);
    } // !TestTaxBreakdownInAccountingCurrencyIsNotReadAsCategory()


    [TestMethod]
    [DataRow(null, "ibr-154-ae")]
    [DataRow("0000000", "ibr-154-ae")]
    [DataRow("0000000X", "ibr-154-ae")]
    public void TestUaeTransactionTypeIsRequired(string? transactionTypeCode, string rule)
    {
        var desc = _CreateInvoice(Profile.PintAE);
        desc.TransactionTypeCode = transactionTypeCode;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, rule);
    } // !TestUaeTransactionTypeIsRequired()


    [TestMethod]
    public void TestUaeUuidIsRequired()
    {
        var desc = _CreateInvoice(Profile.PintAE);
        desc.UniversallyUniqueIdentifier = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "ibr-193-ae");
    } // !TestUaeUuidIsRequired()


    [TestMethod]
    public void TestUaeTermsAreKept()
    {
        var desc = _CreateUaeInvoice();

        var doc = _SaveAsUbl(desc);
        var loaded = _Reload(desc);
        var line = loaded.GetTradeLineItems()[0];

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("10000010", _Value(doc, "/*/cbc:ProfileExecutionID"));
        Assert.AreEqual("MTH", _Value(doc, "/*/cac:InvoicePeriod/cbc:DescriptionCode"));
        Assert.AreEqual("CIF", _Value(doc, "/*/cac:Delivery/cac:DeliveryTerms/cbc:ID[@schemeID='Incoterms']"));
        Assert.AreEqual("3.6725", _Value(doc, "/*/cac:TaxExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("TL", _Value(doc, "//cac:AccountingSupplierParty//cac:PartyLegalEntity/cbc:CompanyID/@schemeAgencyID"));

        Assert.AreEqual("10000010", loaded.TransactionTypeCode);
        Assert.AreEqual("MTH", loaded.BillingFrequencyCode);
        Assert.AreEqual("189098765401003", loaded.BeneficiaryID);
        Assert.AreEqual("100123456700003", loaded.PrincipalID);
        Assert.AreEqual("EXP010101234", loaded.CustomsReferenceNumber);
        Assert.AreEqual("AED200000", loaded.ContractReferencedDocument.Description);
        Assert.AreEqual(3.6725m, loaded.TaxExchangeRate);
        Assert.AreEqual(TradeDeliveryTermCodes.CIF, loaded.ApplicableTradeDeliveryTermsCode);
        Assert.AreEqual("TL", loaded.Seller.SpecifiedLegalOrganization.RegistrationTypeCode);
        Assert.AreEqual("Department of Economic Development", loaded.Seller.SpecifiedLegalOrganization.RegistrationAuthority);
        Assert.AreEqual("G", line.ItemTypeCode);
        Assert.AreEqual("DL8.48.8.2", line.NatureCode);
        Assert.AreEqual("998311", line.ServiceAccountingCode);
        Assert.AreEqual("Lot 1", line.LotNumber);
        Assert.IsNotNull(line.LineTotalAmountIncludingTax);
        Assert.IsNotNull(line.LineTaxAmount);
    } // !TestUaeTermsAreKept()


    [TestMethod]
    public void TestUaeCreditNoteReasonAndReferenceOrder()
    {
        var desc = _CreateUaeInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.CreditNoteReasonCode = "DL8.61.1.A";
        desc.AddAdditionalReferencedDocument("LOT-4711", AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse); // tender or lot reference (BT-17)

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("DL8.61.1.A", _Value(doc, "/*/cac:DiscrepancyResponse/cbc:ResponseCode"));
        Assert.AreEqual("DL8.61.1.A", _Reload(desc).CreditNoteReasonCode);
    } // !TestUaeCreditNoteReasonAndReferenceOrder()


    [TestMethod]
    public void TestUaeLineAmountsAreCalculated()
    {
        var desc = _CreateInvoice(Profile.PintAE);
        var line = desc.GetTradeLineItems()[0];
        line.TaxCategoryCode = TaxCategoryCodes.S;
        line.TaxPercent = 5m;
        line.LineTotalAmount = 200m;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("10.00", _Value(doc, "(//cac:InvoiceLine)[1]/cac:ItemPriceExtension/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("210.00", _Value(doc, "(//cac:InvoiceLine)[1]/cac:ItemPriceExtension/cbc:Amount"));
    } // !TestUaeLineAmountsAreCalculated()


    [TestMethod]
    public void TestUaeExemptLine()
    {
        var desc = _CreateInvoice(Profile.PintAE);
        foreach (var tax in desc.Taxes)
        {
            tax.CategoryCode = TaxCategoryCodes.E;
            tax.Percent = 0m;
            tax.ExemptionReasonCode = TaxExemptionReasonCodes.DL8_46_2_AE;
        }
        foreach (var item in desc.GetTradeLineItems())
        {
            item.TaxCategoryCode = TaxCategoryCodes.E;
            item.TaxPercent = 0m;
            item.TaxExemptionReasonCode = TaxExemptionReasonCodes.DL8_46_2_AE;
        }

        var doc = _SaveAsUbl(desc);
        var line = "(//cac:InvoiceLine)[1]";

        // exempt lines and breakdowns carry no rate and no line tax amount in PINT AE, but the exemption reason code
        Assert.IsNull(_Value(doc, line + "/cac:Item/cac:ClassifiedTaxCategory/cbc:Percent"));
        Assert.IsNull(_Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:Percent"));
        Assert.AreEqual("DL8.46.2", _Value(doc, line + "/cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.IsNull(_Value(doc, line + "/cac:ItemPriceExtension/cac:TaxTotal"));
        Assert.IsNotNull(_Value(doc, line + "/cac:ItemPriceExtension/cbc:Amount"));
        Assert.AreEqual(TaxExemptionReasonCodes.DL8_46_2_AE, _Reload(desc).GetTradeLineItems()[0].TaxExemptionReasonCode);
    } // !TestUaeExemptLine()


    [TestMethod]
    public void TestOutOfScopeInvoiceType()
    {
        var desc = _CreateInvoice(Profile.PintAE);
        desc.Type = InvoiceType.OutOfScopeOfVatInvoice;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("480", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual(InvoiceType.OutOfScopeOfVatInvoice, _Reload(desc).Type);
    } // !TestOutOfScopeInvoiceType()


    [TestMethod]
    public void TestIssueTimeIsKept()
    {
        var desc = _CreateInvoice(Profile.PintMY);
        desc.InvoiceIssueTime = "07:54:00Z";

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("07:54:00Z", _Value(doc, "/*/cbc:IssueTime"));
        Assert.AreEqual("07:54:00Z", _Reload(desc).InvoiceIssueTime);
    } // !TestIssueTimeIsKept()


    [TestMethod]
    public void TestMalaysianTourismTaxLine()
    {
        var desc = _CreateInvoice(Profile.PintMY);
        var line = desc.GetTradeLineItems()[0];
        line.TaxCategoryCode = TaxCategoryCodes.SE;
        line.TaxPercent = 8m;
        line.BilledQuantity = 2m;
        line.LineTotalAmount = 200m;
        line.AdditionalTaxes.Add(new TradeLineItemTax
        {
            TypeCode = TaxTypes.AAL,
            CategoryCode = TaxCategoryCodes.TTX,
            PerUnitAmount = 10m,
            BaseUnitMeasure = QuantityCodes.DAY
        });

        var doc = _SaveAsUbl(desc);
        var lineXPath = "(//cac:InvoiceLine)[1]";

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual("20.00", _Value(doc, lineXPath + "/cac:TaxTotal/cbc:TaxAmount")); // 10 per unit * 2
        Assert.AreEqual("TTX", _Value(doc, lineXPath + "/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"));
        Assert.AreEqual("DAY", _Value(doc, lineXPath + "/cac:TaxTotal/cac:TaxSubtotal/cbc:BaseUnitMeasure/@unitCode"));
        Assert.AreEqual("SE", _Value(doc, lineXPath + "/cac:Item/cac:ClassifiedTaxCategory[1]/cbc:ID"));
        Assert.AreEqual("TTX", _Value(doc, lineXPath + "/cac:Item/cac:ClassifiedTaxCategory[2]/cbc:ID"));
        Assert.AreEqual("AAL", _Value(doc, lineXPath + "/cac:Item/cac:ClassifiedTaxCategory[2]/cac:TaxScheme/cbc:ID"));
        Assert.IsNull(_Value(doc, lineXPath + "/cac:Item/cac:ClassifiedTaxCategory[2]/cbc:Percent"));

        var loaded = _Reload(desc).GetTradeLineItems()[0];
        Assert.AreEqual(TaxCategoryCodes.SE, loaded.TaxCategoryCode);
        Assert.AreEqual(1, loaded.AdditionalTaxes.Count);
        Assert.AreEqual(TaxCategoryCodes.TTX, loaded.AdditionalTaxes[0].CategoryCode);
        Assert.AreEqual(TaxTypes.AAL, loaded.AdditionalTaxes[0].TypeCode);
        Assert.AreEqual(20m, loaded.AdditionalTaxes[0].TaxAmount);
        Assert.AreEqual(10m, loaded.AdditionalTaxes[0].PerUnitAmount);
        Assert.AreEqual(QuantityCodes.DAY, loaded.AdditionalTaxes[0].BaseUnitMeasure);
    } // !TestMalaysianTourismTaxLine()


    [TestMethod]
    public void TestAdditionalLineTaxesAreNotWrittenForEn16931()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.GetTradeLineItems()[0].AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.AAL, CategoryCode = TaxCategoryCodes.TTX, TaxAmount = 5m });

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        var doc = new XmlDocument();
        doc.LoadXml(Encoding.UTF8.GetString(ms.ToArray()));

        // EN 16931 allows one tax category per line (UBL-SR-48)
        Assert.AreEqual(1, doc.SelectNodes("(//cac:InvoiceLine)[1]/cac:Item/cac:ClassifiedTaxCategory", _NamespaceManager(doc))!.Count);
        Assert.AreEqual(0, doc.SelectNodes("(//cac:InvoiceLine)[1]/cac:TaxTotal", _NamespaceManager(doc))!.Count);
    } // !TestAdditionalLineTaxesAreNotWrittenForEn16931()


    private static InvoiceDescriptor _CreateInvoice(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = profile;
        if (profile == Profile.PintAE)
        {
            desc.TransactionTypeCode = "00000000";
            desc.UniversallyUniqueIdentifier = "4b6000ca-0128-4bdc-99a6-406f2909247f";
        }
        return desc;
    } // !_CreateInvoice()


    private static InvoiceDescriptor _CreateUaeInvoice()
    {
        var desc = _CreateInvoice(Profile.PintAE);
        desc.TransactionTypeCode = "10000010";
        desc.BillingFrequencyCode = "MTH";
        desc.BeneficiaryID = "189098765401003";
        desc.PrincipalID = "100123456700003";
        desc.CustomsReferenceNumber = "EXP010101234";
        desc.ContractReferencedDocument = new ContractReferencedDocument { ID = "CT-1", Description = "AED200000" };
        desc.TaxCurrency = CurrencyCodes.AED;
        desc.TaxExchangeRate = 3.6725m;
        desc.ApplicableTradeDeliveryTermsCode = TradeDeliveryTermCodes.CIF;
        desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, "112345678900003")
        {
            RegistrationTypeCode = "TL",
            RegistrationAuthority = "Department of Economic Development"
        };

        var line = desc.GetTradeLineItems()[0];
        line.ItemTypeCode = "G";
        line.NatureCode = "DL8.48.8.2";
        line.ServiceAccountingCode = "998311";
        line.LotNumber = "Lot 1";
        return desc;
    } // !_CreateUaeInvoice()


    private static InvoiceDescriptor _CreateGstInvoice(Profile profile, TaxCategoryCodes category = TaxCategoryCodes.S)
    {
        var desc = _CreateInvoice(profile);
        foreach (var tax in desc.Taxes)
        {
            tax.TypeCode = TaxTypes.GST;
            tax.CategoryCode = category;
        }
        foreach (var item in desc.GetTradeLineItems())
        {
            item.TaxType = TaxTypes.GST;
            item.TaxCategoryCode = category;
        }
        return desc;
    } // !_CreateGstInvoice()
}
