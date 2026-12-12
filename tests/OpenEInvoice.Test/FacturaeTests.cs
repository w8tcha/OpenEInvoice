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
/// Tests for the Spanish e-invoice Facturae
/// </summary>
[TestClass]
public class FacturaeTests : TestBase
{
    private const string Ns = "http://www.facturae.gob.es/formato/Versiones/Facturaev3_2_2.xml";


    [TestMethod]
    public void TestDomesticInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateSpanishInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("3.2.2", _Value(doc, "//FileHeader/SchemaVersion"));
        Assert.AreEqual("B12345674", _Value(doc, "//SellerParty/TaxIdentification/TaxIdentificationNumber"));
        Assert.AreEqual("R", _Value(doc, "//SellerParty/TaxIdentification/ResidenceTypeCode"));
        Assert.AreEqual("28001", _Value(doc, "//SellerParty/LegalEntity/AddressInSpain/PostCode"));
        Assert.AreEqual("OO", _Value(doc, "//InvoiceHeader/InvoiceClass"));
        Assert.AreEqual("1270.50", _Value(doc, "//InvoiceTotals/InvoiceTotal"));
        Assert.AreEqual("1270.50", _Value(doc, "//Batch/TotalInvoicesAmount/TotalAmount"));
        Assert.AreEqual("21.00", _Value(doc, "(//Invoice/TaxesOutputs/Tax)[1]/TaxRate"));
        Assert.AreEqual("02", _Value(doc, "(//InvoiceLine)[1]/UnitOfMeasure"));
        Assert.AreEqual("04", _Value(doc, "//Installment/PaymentMeans"));
        Assert.AreEqual("CAIXESBBXXX", _Value(doc, "//Installment/AccountToBeCredited/BIC"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("F2026-0042", loaded.InvoiceNo);
        Assert.AreEqual("Proveedor S.L.", loaded.Seller.Name);
        Assert.AreEqual("Madrid", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual(CountryCodes.ES, loaded.Seller.Country);
        Assert.AreEqual("ESB12345674", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("ESA87654321", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(QuantityCodes.HUR, loaded.GetTradeLineItems()[0].UnitCode);
        Assert.AreEqual("SRV-1", loaded.GetTradeLineItems()[0].SellerAssignedID);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(1, loaded.GetTradeLineItems()[1].SpecifiedTradeAllowanceCharges.Count);
        Assert.AreEqual(50m, loaded.GetTradeLineItems()[1].LineTotalAmount);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.Taxes[1].CategoryCode);
        Assert.AreEqual("Exento art. 20 Ley 37/1992", loaded.Taxes[1].ExemptionReason);
        Assert.AreEqual(1050m, loaded.LineTotalAmount);
        Assert.AreEqual(1050m, loaded.TaxBasisAmount);
        Assert.AreEqual(220.5m, loaded.TaxTotalAmount);
        Assert.AreEqual(1270.5m, loaded.GrandTotalAmount);
        Assert.AreEqual("ES9121000418450200051332", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
        Assert.AreEqual("PO-77", loaded.OrderNo);
        Assert.AreEqual("Gracias por su confianza", loaded.Notes[0].Content);
    } // !TestDomesticInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestPublicAdministrationCentres()
    {
        var desc = _CreateSpanishInvoice();
        desc.BuyerAccountingOffice = "L01280796";
        desc.BuyerManagingBody = "L01280797";
        desc.BuyerProcessingUnit = "L01280798";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual(3, doc.SelectNodes("//BuyerParty/AdministrativeCentres/AdministrativeCentre")!.Count);
        Assert.AreEqual("02", _Value(doc, "//AdministrativeCentre[CentreCode='L01280797']/RoleTypeCode"));

        var loaded = _Reload(desc);
        Assert.AreEqual("L01280796", loaded.BuyerAccountingOffice);
        Assert.AreEqual("L01280797", loaded.BuyerManagingBody);
        Assert.AreEqual("L01280798", loaded.BuyerProcessingUnit);
    } // !TestPublicAdministrationCentres()


    [TestMethod]
    public void TestCreditNoteIsCorrectiveWithNegativeAmounts()
    {
        var desc = _CreateSpanishInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.CreditNoteReasonCode = "83";
        desc.AddInvoiceReferencedDocument("F2026-0040", new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("OR", _Value(doc, "//InvoiceHeader/InvoiceClass"));
        Assert.AreEqual("F2026-0040", _Value(doc, "//Corrective/InvoiceNumber"));
        Assert.AreEqual("Base imponible modificada por descuentos y bonificaciones", _Value(doc, "//Corrective/ReasonDescription"));
        Assert.AreEqual("2026-11-01", _Value(doc, "//Corrective/TaxPeriod/StartDate"));
        Assert.AreEqual("2026-11-30", _Value(doc, "//Corrective/TaxPeriod/EndDate"));
        Assert.AreEqual("02", _Value(doc, "//Corrective/CorrectionMethod"));
        Assert.AreEqual("-1270.50", _Value(doc, "//InvoiceTotals/InvoiceTotal"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(1270.5m, loaded.GrandTotalAmount);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(1050m, loaded.Taxes.Sum(t => t.BasisAmount));
        Assert.AreEqual("F2026-0040", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual("83", loaded.CreditNoteReasonCode);
    } // !TestCreditNoteIsCorrectiveWithNegativeAmounts()


    [TestMethod]
    public void TestIntraCommunitySupplyAndDocumentAllowance()
    {
        var desc = InvoiceDescriptor.CreateInvoice("F2026-0050", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Proveedor S.L.", "28001", "Madrid", "Calle Mayor 1", CountryCodes.ES);
        desc.AddSellerTaxRegistration("ESB12345674", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Kunde GmbH", "10115", "Berlin", "Invalidenstraße 1", CountryCodes.DE);
        desc.AddBuyerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        desc.AddTradeLineItem("Maschine", netUnitPrice: 1000m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.K, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 100m, "Rappel", TaxTypes.VAT, TaxCategoryCodes.K, 0m);
        desc.AddApplicableTradeTax(1900m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.K, exemptionReason: "Entrega intracomunitaria exenta art. 25 Ley 37/1992");
        desc.SetTotals(lineTotalAmount: 2000m, allowanceTotalAmount: 100m, taxBasisAmount: 1900m, taxTotalAmount: 0m, grandTotalAmount: 1900m, duePayableAmount: 1900m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("U", _Value(doc, "//BuyerParty/TaxIdentification/ResidenceTypeCode"));
        Assert.AreEqual("DE123456789", _Value(doc, "//BuyerParty/TaxIdentification/TaxIdentificationNumber"));
        Assert.AreEqual("DEU", _Value(doc, "//BuyerParty/LegalEntity/OverseasAddress/CountryCode"));
        Assert.AreEqual("10115 Berlin", _Value(doc, "//BuyerParty/LegalEntity/OverseasAddress/PostCodeAndTown"));
        Assert.AreEqual("01", _Value(doc, "//InvoiceLine/SpecialTaxableEvent/SpecialTaxableEventCode"));
        Assert.AreEqual("100.00", _Value(doc, "//InvoiceTotals/TotalGeneralDiscounts"));

        var loaded = _Reload(desc);
        Assert.AreEqual(CountryCodes.DE, loaded.Buyer.Country);
        Assert.AreEqual("10115", loaded.Buyer.Postcode);
        Assert.AreEqual("Berlin", loaded.Buyer.City);
        Assert.AreEqual(TaxCategoryCodes.K, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxCategoryCodes.K, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(100m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(1900m, loaded.TaxBasisAmount);
    } // !TestIntraCommunitySupplyAndDocumentAllowance()


    [TestMethod]
    public void TestReverseChargeIsNotSubject()
    {
        var desc = _CreateSpanishInvoice();
        desc.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.AE;
        desc.Taxes[1].CategoryCode = TaxCategoryCodes.AE;
        desc.Taxes[1].ExemptionReason = null;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("02", _Value(doc, "(//InvoiceLine)[2]/SpecialTaxableEvent/SpecialTaxableEventCode"));
        Assert.AreEqual(TaxCategoryCodes.AE, _Reload(desc).Taxes[1].CategoryCode);
    } // !TestReverseChargeIsNotSubject()


    [TestMethod]
    public void TestRequiresBuyerTaxID()
    {
        var desc = _CreateSpanishInvoice();
        desc.BuyerTaxRegistration.Clear();

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "TaxIdentificationNumber");
    } // !TestRequiresBuyerTaxID()


    [TestMethod]
    public void TestCreditNoteRequiresCorrectedInvoice()
    {
        var desc = _CreateSpanishInvoice();
        desc.Type = InvoiceType.CreditNote;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "Corrective");
    } // !TestCreditNoteRequiresCorrectedInvoice()


    [TestMethod]
    public void TestSchemaDetectsMissingTotals()
    {
        var doc = _Save(_CreateSpanishInvoice());
        var total = doc.SelectSingleNode("//InvoiceTotals/InvoiceTotal")!;
        total.ParentNode!.RemoveChild(total);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaDetectsMissingTotals()


    [TestMethod]
    public void TestGetVersion()
    {
        using var ms = new MemoryStream();
        _CreateSpanishInvoice().Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Facturae);
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(ms));
    } // !TestGetVersion()


    private static InvoiceDescriptor _CreateSpanishInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("F2026-0042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Proveedor S.L.", "28001", "Madrid", "Calle de Serrano 1", CountryCodes.ES);
        desc.Seller.CountrySubdivisionName = "Madrid";
        desc.AddSellerTaxRegistration("ESB12345674", TaxRegistrationSchemeID.VA);
        desc.SetSellerContact("Ana García", phoneno: "+34910000000", emailAddress: "facturas@proveedor.example");
        desc.SetBuyer("Cliente S.A.", "08001", "Barcelona", "Rambla 2", CountryCodes.ES);
        desc.Buyer.CountrySubdivisionName = "Barcelona";
        desc.AddBuyerTaxRegistration("ESA87654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyerOrderReferenceDocument("PO-77");
        desc.AddNote("Gracias por su confianza");
        desc.AddTradeLineItem("Consultoría", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m, sellerAssignedID: "SRV-1");
        var exempt = desc.AddTradeLineItem("Formación", netUnitPrice: 60m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 50m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        exempt.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 60m, 10m, "Descuento");
        desc.AddApplicableTradeTax(1000m, 21m, 210m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(50m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReason: "Exento art. 20 Ley 37/1992");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("ES9121000418450200051332", "CAIXESBB");
        desc.AddTradePaymentTerms("30 días", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 1050m, taxBasisAmount: 1050m, taxTotalAmount: 220.5m, grandTotalAmount: 1270.5m, duePayableAmount: 1270.5m);
        return desc;
    } // !_CreateSpanishInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Facturae);
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Facturae);
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath)?.InnerText;


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\facturae\3.2.2\Facturaev3_2_2.xsd");
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = new XmlUrlResolver() }))
        {
            schemas.Add(Ns, reader);
        }
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !FacturaeTests
