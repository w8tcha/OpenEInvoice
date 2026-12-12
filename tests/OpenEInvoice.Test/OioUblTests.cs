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
using System.Xml;
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Danish e-invoice OIOUBL 2.1
/// </summary>
[TestClass]
public class OioUblTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateDanishInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("OIOUBL-2.1", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("Procurement-BilSim-1.0", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("380", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual(36, _Value(doc, "/*/cbc:UUID")!.Length);
        Assert.AreEqual(_Value(doc, "/*/cbc:UUID"), _Value(_Save(_CreateDanishInvoice()), "/*/cbc:UUID"), "the UUID is deterministic");
        Assert.AreEqual("DK16356706", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID"));
        Assert.AreEqual("DK:CVR", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID/@schemeID"));
        Assert.AreEqual("GLN", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID/@schemeID"));
        Assert.AreEqual("7778", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:ID"));
        Assert.AreEqual("DK:CVR", _Value(doc, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyLegalEntity/cbc:CompanyID/@schemeID"));
        Assert.AreEqual("42", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("DK:BANK", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentChannelCode"));
        Assert.AreEqual("1234", _Value(doc, "/*/cac:PaymentMeans/cac:PayeeFinancialAccount/cac:FinancialInstitutionBranch/cbc:ID"));
        Assert.AreEqual("11412.50", _Value(doc, "/*/cac:PaymentTerms/cbc:Amount"));
        // OIOUBL uses TaxExclusiveAmount for the VAT total
        Assert.AreEqual("2262.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount"));
        Assert.AreEqual("11412.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("StandardRated", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[1]/cac:TaxCategory/cbc:ID"));
        Assert.AreEqual("ZeroRated", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[2]/cac:TaxCategory/cbc:ID"));
        // the line allowance is folded into the price, H87 becomes EA
        Assert.AreEqual("4500.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:Price/cbc:PriceAmount"));
        Assert.AreEqual("EA", _Value(doc, "/*/cac:InvoiceLine[1]/cbc:InvoicedQuantity/@unitCode"));
        Assert.AreEqual("2250.00", _Value(doc, "/*/cac:InvoiceLine[1]/cac:TaxTotal/cbc:TaxAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("F-2026-042", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("Leverandør ApS", loaded.Seller.Name);
        Assert.AreEqual("16356706", loaded.SellerElectronicAddress.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.Digstorg, loaded.SellerElectronicAddress.ElectronicAddressSchemeID);
        Assert.AreEqual("16356706", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
        Assert.AreEqual("5798009811578", loaded.BuyerElectronicAddress.Address);
        Assert.AreEqual("DK16356706", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("7778", loaded.ReferenceOrderNo);
        Assert.AreEqual("Hans Hansen", loaded.BuyerContact.Name);
        Assert.AreEqual("5002701", loaded.OrderNo);
        Assert.AreEqual(9200m, loaded.LineTotalAmount);
        Assert.AreEqual(100m, loaded.AllowanceTotalAmount);
        Assert.AreEqual(50m, loaded.ChargeTotalAmount);
        Assert.AreEqual(9150m, loaded.TaxBasisAmount);
        Assert.AreEqual(2262.50m, loaded.TaxTotalAmount);
        Assert.AreEqual(11412.50m, loaded.GrandTotalAmount);
        Assert.AreEqual(11412.50m, loaded.DuePayableAmount);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.Taxes[1].CategoryCode);
        Assert.AreEqual(3, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(9000m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual("HT-1", loaded.GetTradeLineItems()[0].SellerAssignedID);
        Assert.AreEqual("5712345780121", loaded.GetTradeLineItems()[0].GlobalID.ID);
        Assert.AreEqual(PaymentMeansTypeCodes.PaymentToBankAccount, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("1234", loaded.CreditorBankAccounts[0].Bankleitzahl);
        Assert.AreEqual("1234567890", loaded.CreditorBankAccounts[0].ID);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
        Assert.AreEqual("Netto 30 dage", loaded.GetTradePaymentTerms()[0].Description);
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNoteUsesCreditNoteDocument()
    {
        var desc = _CreateDanishInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("F-2026-040", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
        Assert.IsNull(_Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("F-2026-040", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID"));
        Assert.AreEqual("2.00", _Value(doc, "/*/cac:CreditNoteLine[1]/cbc:CreditedQuantity"));
        Assert.AreEqual("11412.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"), "credit note amounts are positive");

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("F-2026-040", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(2m, loaded.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(11412.50m, loaded.GrandTotalAmount);
    } // !TestCreditNoteUsesCreditNoteDocument()


    [TestMethod]
    public void TestForeignIbanAndTaxCurrency()
    {
        var desc = _CreateDanishInvoice();
        desc.CreditorBankAccounts.Clear();
        desc.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.Currency = CurrencyCodes.EUR;
        desc.TaxCurrency = CurrencyCodes.DKK;
        desc.TaxExchangeRate = 7.46m;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("31", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("IBAN", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentChannelCode"));
        Assert.AreEqual("DE02120300000000202051", _Value(doc, "/*/cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:ID"));
        Assert.AreEqual("BYLADEM1001", _Value(doc, "/*/cac:PaymentMeans/cac:PayeeFinancialAccount/cac:FinancialInstitutionBranch/cac:FinancialInstitution/cbc:ID"));
        Assert.AreEqual("7.4600", _Value(doc, "/*/cac:TaxExchangeRate/cbc:CalculationRate"));
        Assert.AreEqual("16878.25", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[1]/cbc:TransactionCurrencyTaxAmount"));
        Assert.IsNull(_Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[2]/cbc:TransactionCurrencyTaxAmount"), "only on StandardRated");

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.EUR, loaded.Currency);
        Assert.AreEqual(CurrencyCodes.DKK, loaded.TaxCurrency);
        Assert.AreEqual(7.46m, loaded.TaxExchangeRate);
        Assert.AreEqual("DE02120300000000202051", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual("BYLADEM1001", loaded.CreditorBankAccounts[0].BIC);
    } // !TestForeignIbanAndTaxCurrency()


    [TestMethod]
    public void TestDanishIbanIsWrittenAsRegistrationAndAccountNumber()
    {
        var desc = _CreateDanishInvoice();
        desc.CreditorBankAccounts.Clear();
        desc.AddCreditorFinancialAccount("DK5000400440116243", null);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("42", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("0040", _Value(doc, "/*/cac:PaymentMeans/cac:PayeeFinancialAccount/cac:FinancialInstitutionBranch/cbc:ID"));
        Assert.AreEqual("0440116243", _Value(doc, "/*/cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:ID"));
    } // !TestDanishIbanIsWrittenAsRegistrationAndAccountNumber()


    [TestMethod]
    public void TestPaymentSlipFik()
    {
        var desc = _CreateDanishInvoice();
        desc.PaymentReference = "+71<000000000012345+85123456<";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("93", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentMeansCode"));
        Assert.AreEqual("DK:FIK", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentChannelCode"));
        Assert.AreEqual("000000000012345", _Value(doc, "/*/cac:PaymentMeans/cbc:InstructionID"));
        Assert.AreEqual("71", _Value(doc, "/*/cac:PaymentMeans/cbc:PaymentID"));
        Assert.AreEqual("85123456", _Value(doc, "/*/cac:PaymentMeans/cac:CreditAccount/cbc:AccountID"));

        var loaded = _Load(doc);
        Assert.AreEqual(PaymentMeansTypeCodes.ReferenceGiro, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("+71<000000000012345+85123456<", loaded.PaymentReference);
    } // !TestPaymentSlipFik()


    [TestMethod]
    public void TestReverseChargeToForeignBuyer()
    {
        var desc = _CreateDanishInvoice();
        desc.Taxes.Clear();
        foreach (var line in desc.GetTradeLineItems())
        {
            line.TaxCategoryCode = TaxCategoryCodes.AE;
            line.TaxPercent = 0m;
        }
        foreach (var item in desc.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(desc.GetTradeCharges()))
        {
            item.Tax.CategoryCode = TaxCategoryCodes.AE;
            item.Tax.Percent = 0m;
        }
        desc.AddApplicableTradeTax(9150m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE, exemptionReason: "Omvendt betalingspligt");
        desc.TaxTotalAmount = 0m;
        desc.GrandTotalAmount = 9150m;
        desc.DuePayableAmount = 9150m;
        desc.Buyer.Country = CountryCodes.SE;
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("SE556677889901", TaxRegistrationSchemeID.VA);
        desc.BuyerElectronicAddress = null;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("SE:VAT", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID/@schemeID"));
        Assert.AreEqual("SE556677889901", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID"));
        Assert.AreEqual("ZZZ", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyTaxScheme/cbc:CompanyID/@schemeID"));
        Assert.AreEqual("ReverseCharge", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:ID"));
        Assert.AreEqual("Omvendt betalingspligt", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:TaxExemptionReason"));

        var loaded = _Load(doc);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(TaxCategoryCodes.AE, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual("Omvendt betalingspligt", loaded.Taxes[0].ExemptionReason);
        Assert.AreEqual(9150m, loaded.GrandTotalAmount);
    } // !TestReverseChargeToForeignBuyer()


    [TestMethod]
    public void TestZeroRatedAndExemptAreMergedIntoOneSubtotal()
    {
        var desc = _CreateDanishInvoice();
        desc.AddTradeLineItem("Kursus", netUnitPrice: 50m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddApplicableTradeTax(50m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E, exemptionReason: "Momsfri undervisning");
        desc.LineTotalAmount = 9250m;
        desc.TaxBasisAmount = 9200m;
        desc.GrandTotalAmount = 11462.50m;
        desc.DuePayableAmount = 11462.50m;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual(1, doc.SelectNodes("/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID = 'ZeroRated']", _Namespaces(doc))!.Count);
        Assert.AreEqual("150.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cbc:ID = 'ZeroRated']/cbc:TaxableAmount"));
        Assert.AreEqual("11462.50", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
    } // !TestZeroRatedAndExemptAreMergedIntoOneSubtotal()


    [TestMethod]
    public void TestRejectsWhatOioUblCannotExpress()
    {
        var correction = _CreateDanishInvoice();
        correction.Type = InvoiceType.Correction;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(correction));

        var noReference = _CreateDanishInvoice();
        noReference.ReferenceOrderNo = null;
        noReference.BuyerContact = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noReference));

        var noEndpoint = _CreateDanishInvoice();
        noEndpoint.BuyerElectronicAddress = null;
        noEndpoint.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noEndpoint));

        var twoRates = _CreateDanishInvoice();
        twoRates.AddApplicableTradeTax(100m, 12m, 12m, TaxTypes.VAT, TaxCategoryCodes.S);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(twoRates));

        var foreignIbanWithoutBic = _CreateDanishInvoice();
        foreignIbanWithoutBic.CreditorBankAccounts.Clear();
        foreignIbanWithoutBic.AddCreditorFinancialAccount("DE02120300000000202051", null);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignIbanWithoutBic));

        var noLines = InvoiceDescriptor.CreateInvoice("1", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.DKK);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noLines));
    } // !TestRejectsWhatOioUblCannotExpress()


    [TestMethod]
    public void TestSchemaDetectsMissingPayableAmount()
    {
        var doc = _Save(_CreateDanishInvoice());
        var payable = doc.SelectSingleNode("/*/cac:LegalMonetaryTotal/cbc:PayableAmount", _Namespaces(doc))!;
        payable.ParentNode!.RemoveChild(payable);

        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaDetectsMissingPayableAmount()


    [TestMethod]
    [DataRow("OIOUBL_Invoice_v2p2.xml")]
    [DataRow("OIOUBL_Invoice_UBLExtensions_v2p2.xml")]
    [DataRow("OIOUBL_CreditNote_v2p2.xml")]
    public void TestOfficialSamplesAreReadAndRewritten(string file)
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\oioubl\2.1\samples\" + file);
        var original = new XmlDocument();
        original.Load(path);

        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(_Value(original, "/*/cbc:ID"), desc.InvoiceNo);
        Assert.AreEqual(original.DocumentElement!.LocalName == "CreditNote" ? InvoiceType.CreditNote : InvoiceType.Invoice, desc.Type);
        Assert.AreEqual(original.SelectNodes("/*/cac:InvoiceLine | /*/cac:CreditNoteLine", _Namespaces(original))!.Count, desc.GetTradeLineItems().Count);
        Assert.AreEqual(_Number(_Value(original, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount")), desc.DuePayableAmount);
        Assert.AreEqual(_Number(_Value(original, "/*/cac:TaxTotal/cbc:TaxAmount")), desc.TaxTotalAmount);
        Assert.AreEqual(_Value(original, "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyName/cbc:Name"), desc.Seller.Name);
        Assert.AreEqual(TaxCategoryCodes.S, desc.Taxes[0].CategoryCode);
        Assert.AreEqual(25m, desc.GetTradeLineItems()[0].TaxPercent);

        var rewritten = _Save(desc);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(_Value(original, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"), _Value(rewritten, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual(_Value(original, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID"), _Value(rewritten, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID"));
    } // !TestOfficialSamplesAreReadAndRewritten()


    [TestMethod]
    public void TestGetVersionAndPlainUblIsNotTakenForOioUbl()
    {
        using var stream = new MemoryStream();
        _CreateDanishInvoice().Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.OioUbl);
        stream.Position = 0;
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(stream));
        stream.Position = 0;
        Assert.IsTrue(new InvoiceDescriptorOioUblReader().IsReadableByThisReaderVersion(stream));

        using var ubl = new MemoryStream();
        _CreateDanishInvoice().Save(ubl, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        ubl.Position = 0;
        Assert.IsFalse(new InvoiceDescriptorOioUblReader().IsReadableByThisReaderVersion(ubl));
    } // !TestGetVersionAndPlainUblIsNotTakenForOioUbl()


    private static InvoiceDescriptor _CreateDanishInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("F-2026-042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.DKK);
        desc.SetSeller("Leverandør ApS", "2870", "Dyssegård", "Leverandørvej 11", CountryCodes.DK);
        desc.AddSellerTaxRegistration("DK16356706", TaxRegistrationSchemeID.VA);
        desc.SetSellerElectronicAddress("16356706", ElectronicAddressSchemeIdentifiers.Digstorg);
        desc.SetSellerContact("Hugo Jensen", phoneno: "15812337", emailAddress: "hugo@leverandor.example");
        desc.SetBuyer("Den Lille Skole", "3000", "Helsingør", "Fredericiavej 10", CountryCodes.DK);
        desc.SetBuyerElectronicAddress("5798009811578", ElectronicAddressSchemeIdentifiers.EanLocationCode);
        desc.AddBuyerTaxRegistration("DK12345674", TaxRegistrationSchemeID.VA);
        desc.SetBuyerContact("Hans Hansen");
        desc.ReferenceOrderNo = "7778";
        desc.SetBuyerOrderReferenceDocument("5002701", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        var line = desc.AddTradeLineItem("Hejsetavle", netUnitPrice: 5000m, unitCode: QuantityCodes.H87, billedQuantity: 2m, lineTotalAmount: 9000m, categoryCode: TaxCategoryCodes.S, taxPercent: 25m, sellerAssignedID: "HT-1", id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "5712345780121"));
        line.AddSpecifiedTradeAllowance(CurrencyCodes.DKK, 10000m, 1000m, 10m, "Mængderabat");
        desc.AddTradeLineItem("Beslag", netUnitPrice: 25m, unitCode: QuantityCodes.H87, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 25m);
        desc.AddTradeLineItem("Bog", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.DKK, 100m, "Kunderabat", TaxTypes.VAT, TaxCategoryCodes.S, 25m);
        desc.AddTradeCharge(null, CurrencyCodes.DKK, 50m, "Fragt", TaxTypes.VAT, TaxCategoryCodes.S, 25m);
        desc.AddApplicableTradeTax(9050m, 25m, 2262.50m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(100m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.PaymentToBankAccount);
        desc.AddCreditorFinancialAccount(null, null, id: "1234567890", bankleitzahl: "1234");
        desc.AddTradePaymentTerms("Netto 30 dage", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 9200m, allowanceTotalAmount: 100m, chargeTotalAmount: 50m, taxBasisAmount: 9150m, taxTotalAmount: 2262.50m, grandTotalAmount: 11412.50m, duePayableAmount: 11412.50m);
        return desc;
    } // !_CreateDanishInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.OioUbl);
        var doc = new XmlDocument();
        doc.Load(stream);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Load(XmlDocument doc)
    {
        using var stream = new MemoryStream();
        doc.Save(stream);
        stream.Position = 0;
        return InvoiceDescriptor.Load(stream);
    } // !_Load()


    private static XmlNamespaceManager _Namespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath, _Namespaces(doc))?.InnerText;


    private static decimal? _Number(string? value) => value == null ? null : decimal.Parse(value, CultureInfo.InvariantCulture);


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        var folder = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\oioubl\2.1\xsd\maindoc\");
        schemas.Add(null, Path.Combine(folder, doc.DocumentElement!.LocalName == "CreditNote" ? "UBL-CreditNote-2.1.xsd" : "UBL-Invoice-2.1.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !OioUblTests
