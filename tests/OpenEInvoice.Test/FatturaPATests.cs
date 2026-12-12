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
/// Tests for the Italian e-invoice FatturaPA
/// </summary>
[TestClass]
public class FatturaPATests : TestBase
{
    private const string Ns = "http://ivaservizi.agenziaentrate.gov.it/docs/xsd/fatture/v1.2";


    [TestMethod]
    public void TestPrivateInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateItalianInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("FPR12", doc.DocumentElement!.GetAttribute("versione"));
        Assert.AreEqual("ABC1234", _Value(doc, "//DatiTrasmissione/CodiceDestinatario"));
        Assert.AreEqual("01234567890", _Value(doc, "//CedentePrestatore/DatiAnagrafici/IdFiscaleIVA/IdCodice"));
        Assert.AreEqual("RF01", _Value(doc, "//CedentePrestatore/DatiAnagrafici/RegimeFiscale"));
        Assert.AreEqual("TD01", _Value(doc, "//DatiGeneraliDocumento/TipoDocumento"));
        Assert.AreEqual("1420.00", _Value(doc, "//DatiGeneraliDocumento/ImportoTotaleDocumento"));
        Assert.AreEqual("22.00", _Value(doc, "(//DettaglioLinee)[1]/AliquotaIVA"));
        Assert.AreEqual("N3.5", _Value(doc, "(//DettaglioLinee)[2]/Natura"));
        Assert.AreEqual("N3.5", _Value(doc, "(//DatiRiepilogo)[2]/Natura"));
        Assert.AreEqual("MP05", _Value(doc, "//DettaglioPagamento/ModalitaPagamento"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("FT/2026/123", loaded.InvoiceNo);
        Assert.AreEqual("Fornitore S.r.l.", loaded.Seller.Name);
        Assert.AreEqual("00184", loaded.Seller.Postcode);
        Assert.AreEqual("RM", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual("IT01234567890", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("IT09876543210", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual("ABC1234", loaded.BuyerElectronicAddress.Address);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.Coddest, loaded.BuyerElectronicAddress.ElectronicAddressSchemeID);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(TaxExemptionReasonCodes.N3_5_IT, loaded.GetTradeLineItems()[1].TaxExemptionReasonCode);
        Assert.AreEqual("ART-1", loaded.GetTradeLineItems()[0].SellerAssignedID);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual("Dichiarazione d'intento n. 12345", loaded.Taxes[1].ExemptionReason);
        Assert.AreEqual(1420m, loaded.GrandTotalAmount);
        Assert.AreEqual(1200m, loaded.TaxBasisAmount);
        Assert.AreEqual(220m, loaded.TaxTotalAmount);
        Assert.AreEqual("IT60X0542811101000000123456", loaded.CreditorBankAccounts[0].IBAN);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);
    } // !TestPrivateInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestPublicAdministrationAndCreditNote()
    {
        var desc = _CreateItalianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.SetBuyerElectronicAddress("UFE3RT", ElectronicAddressSchemeIdentifiers.CodiceUnivocoIpa);
        desc.AddInvoiceReferencedDocument("FT/2026/100", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("FPA12", doc.DocumentElement!.GetAttribute("versione"));
        Assert.AreEqual("UFE3RT", _Value(doc, "//DatiTrasmissione/CodiceDestinatario"));
        Assert.AreEqual("TD04", _Value(doc, "//DatiGeneraliDocumento/TipoDocumento"));
        Assert.AreEqual("FT/2026/100", _Value(doc, "//DatiFattureCollegate/IdDocumento"));

        var loaded = _Reload(desc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.CodiceUnivocoIpa, loaded.BuyerElectronicAddress.ElectronicAddressSchemeID);
        Assert.AreEqual("FT/2026/100", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestPublicAdministrationAndCreditNote()


    [TestMethod]
    public void TestDocumentAllowanceBecomesDiscountLine()
    {
        var desc = _CreateItalianInvoice();
        desc.AddTradeAllowance(null, CurrencyCodes.EUR, 100m, "Sconto fedeltà", TaxTypes.VAT, TaxCategoryCodes.S, 22m);
        desc.Taxes[0].BasisAmount = 900m;
        desc.Taxes[0].TaxAmount = 198m;
        desc.SetTotals(lineTotalAmount: 1200m, allowanceTotalAmount: 100m, taxBasisAmount: 1100m, taxTotalAmount: 198m, grandTotalAmount: 1298m, duePayableAmount: 1298m);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("SC", _Value(doc, "(//DettaglioLinee)[3]/TipoCessionePrestazione"));
        Assert.AreEqual("-100.00", _Value(doc, "(//DettaglioLinee)[3]/PrezzoTotale"));

        var loaded = _Reload(desc);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(1, loaded.GetTradeAllowances().Count);
        Assert.AreEqual(100m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(100m, loaded.AllowanceTotalAmount);
    } // !TestDocumentAllowanceBecomesDiscountLine()


    [TestMethod]
    public void TestNonLatinCharactersAreReplaced()
    {
        var desc = _CreateItalianInvoice();
        desc.Buyer.Name = "Łódź Sp. z o.o. – Oddział";

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("Lódz Sp. z o.o. - Oddzial", _Value(doc, "//CessionarioCommittente//Denominazione"));
    } // !TestNonLatinCharactersAreReplaced()


    [TestMethod]
    public void TestRejectsLongInvoiceNumber()
    {
        var desc = _CreateItalianInvoice();
        desc.InvoiceNo = "FT/2026/000000000000123";

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "20");
    } // !TestRejectsLongInvoiceNumber()


    [TestMethod]
    public void TestRejectsZeroRateWithoutNature()
    {
        var desc = _CreateItalianInvoice();
        desc.Taxes[1].CategoryCode = TaxCategoryCodes.S;
        desc.Taxes[1].ExemptionReasonCode = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _Save(desc));
        StringAssert.Contains(ex.Message, "Natura");
    } // !TestRejectsZeroRateWithoutNature()


    [TestMethod]
    [DataRow("IT01234567890_FPA01.xml")]
    [DataRow("IT01234567890_FPA02.xml")]
    [DataRow("IT01234567890_FPA03.xml")]
    [DataRow("IT01234567890_FPR01.xml")]
    [DataRow("IT01234567890_FPR02.xml")]
    [DataRow("IT01234567890_FPR03.xml")]
    public void TestOfficialSamplesAreReadAndRewritten(string file)
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\fatturapa\samples\" + file);
        var original = new XmlDocument();
        original.Load(path);

        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(_Value(original, "//DatiGeneraliDocumento/Numero"), desc.InvoiceNo);
        Assert.IsGreaterThan(0, desc.GetTradeLineItems().Count);
        var summaries = original.SelectNodes("//FatturaElettronicaBody[1]//DatiRiepilogo")!.Cast<XmlNode>().ToList();
        Assert.AreEqual(summaries.Sum(s => decimal.Parse(s.SelectSingleNode("ImponibileImporto")!.InnerText, System.Globalization.CultureInfo.InvariantCulture)), desc.TaxBasisAmount);
        Assert.AreEqual(summaries.Sum(s => decimal.Parse(s.SelectSingleNode("Imposta")!.InnerText, System.Globalization.CultureInfo.InvariantCulture)), desc.TaxTotalAmount);

        var rewritten = _Save(desc);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(summaries.Count, rewritten.SelectNodes("//DatiRiepilogo")!.Count);
    } // !TestOfficialSamplesAreReadAndRewritten()


    private static InvoiceDescriptor _CreateItalianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FT/2026/123", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Fornitore S.r.l.", "00184", "Roma", "Via Nazionale 1", CountryCodes.IT);
        desc.Seller.CountrySubdivisionName = "RM";
        desc.AddSellerTaxRegistration("IT01234567890", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Cliente S.p.A.", "20121", "Milano", "Corso Venezia 2", CountryCodes.IT);
        desc.AddBuyerTaxRegistration("IT09876543210", TaxRegistrationSchemeID.VA);
        desc.SetBuyerElectronicAddress("ABC1234", ElectronicAddressSchemeIdentifiers.Coddest);
        desc.AddTradeLineItem("Consulenza", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m, sellerAssignedID: "ART-1");
        var exempt = desc.AddTradeLineItem("Fornitura in esenzione", netUnitPrice: 50m, unitCode: QuantityCodes.H87, billedQuantity: 4m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        exempt.TaxExemptionReasonCode = TaxExemptionReasonCodes.N3_5_IT;
        desc.AddApplicableTradeTax(1000m, 22m, 220m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(200m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z, exemptionReasonCode: TaxExemptionReasonCodes.N3_5_IT, exemptionReason: "Dichiarazione d'intento n. 12345");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("IT60X0542811101000000123456", "BPMOIT22", bankName: "Banco BPM");
        desc.AddTradePaymentTerms("30 giorni data fattura", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: 1200m, taxBasisAmount: 1200m, taxTotalAmount: 220m, grandTotalAmount: 1420m, duePayableAmount: 1420m);
        return desc;
    } // !_CreateItalianInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FatturaPA);
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_Save()


    private static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        using var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FatturaPA);
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath)?.InnerText;


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\fatturapa\1.2.4\Schema_VFPR12_v1.2.4.xsd");
        using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = new XmlUrlResolver() }))
        {
            schemas.Add(Ns, reader);
        }
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !FatturaPATests
