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
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Brazilian electronic invoice NF-e 4.00
/// </summary>
[TestClass]
public class NfeTests : TestBase
{
    private const string _Namespace = "http://www.portalfiscal.inf.br/nfe";
    private const string _Ds = "http://www.w3.org/2000/09/xmldsig#";


    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateBrazilianInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        var id = _Value(doc, "//n:infNFe/@Id")!;
        Assert.AreEqual(47, id.Length);
        Assert.AreEqual("NFe35" + "2612" + "11222333000181" + "55" + "001" + "000001042" + "1", id.Substring(0, 38));
        Assert.AreEqual(InvoiceDescriptorNfeWriter.CheckDigit(id.Substring(3, 43)), id.Substring(46));
        Assert.AreEqual("35", _Value(doc, "//n:ide/n:cUF"));
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:serie"));
        Assert.AreEqual("1042", _Value(doc, "//n:ide/n:nNF"));
        Assert.AreEqual("2026-12-01T10:15:00-03:00", _Value(doc, "//n:ide/n:dhEmi"));
        Assert.AreEqual("2", _Value(doc, "//n:ide/n:idDest"), "interstate: SP to RJ");
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:tpAmb"));
        Assert.AreEqual("11222333000181", _Value(doc, "//n:emit/n:CNPJ"));
        Assert.AreEqual("110042490114", _Value(doc, "//n:emit/n:IE"));
        Assert.AreEqual("3", _Value(doc, "//n:emit/n:CRT"));
        Assert.AreEqual("Avenida Paulista", _Value(doc, "//n:emit/n:enderEmit/n:xLgr"));
        Assert.AreEqual("1000", _Value(doc, "//n:emit/n:enderEmit/n:nro"));
        Assert.AreEqual("01310100", _Value(doc, "//n:emit/n:enderEmit/n:CEP"));
        Assert.AreEqual("1", _Value(doc, "//n:dest/n:indIEDest"));
        Assert.AreEqual("73181500", _Value(doc, "//n:det[1]/n:prod/n:NCM"));
        Assert.AreEqual("6102", _Value(doc, "//n:det[1]/n:prod/n:CFOP"));
        Assert.AreEqual("UN", _Value(doc, "//n:det[1]/n:prod/n:uCom"));
        Assert.AreEqual("250.00", _Value(doc, "//n:det[1]/n:prod/n:vProd"));
        Assert.AreEqual("10.00", _Value(doc, "//n:det[1]/n:prod/n:vDesc"));
        // the document level charge is spread over the items as other costs
        Assert.AreEqual("24.00", _Value(doc, "//n:det[1]/n:prod/n:vOutro"));
        Assert.AreEqual("264.00", _Value(doc, "//n:det[1]/n:imposto/n:ICMS/n:ICMS00/n:vBC"));
        Assert.AreEqual("31.68", _Value(doc, "//n:det[1]/n:imposto/n:ICMS/n:ICMS00/n:vICMS"));
        Assert.AreEqual("13.20", _Value(doc, "//n:det[1]/n:imposto/n:IPI/n:IPITrib/n:vIPI"));
        Assert.AreEqual("4.36", _Value(doc, "//n:det[1]/n:imposto/n:PIS/n:PISAliq/n:vPIS"));
        Assert.AreEqual("40", _Value(doc, "//n:det[2]/n:imposto/n:ICMS/n:ICMS40/n:CST"));
        Assert.AreEqual("99", _Value(doc, "//n:det[2]/n:imposto/n:PIS/n:PISOutr/n:CST"));
        Assert.AreEqual("SEM GTIN", _Value(doc, "//n:det[2]/n:prod/n:cEAN"));
        // ICMS, PIS and COFINS are included in the price, IPI is added: 310 - 10 + 30 + 13.20
        Assert.AreEqual("343.20", _Value(doc, "//n:total/n:ICMSTot/n:vNF"));
        Assert.AreEqual(2, doc.SelectNodes("//n:cobr/n:dup", _Namespaces(doc))!.Count);
        Assert.AreEqual("18", _Value(doc, "//n:pag/n:detPag/n:tPag"));
        Assert.AreEqual("1", _Value(doc, "//n:pag/n:detPag/n:indPag"));

        var loaded = _Load(doc);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("1-1042", loaded.InvoiceNo);
        Assert.AreEqual("10:15:00", loaded.InvoiceIssueTime);
        Assert.AreEqual("11222333000181", loaded.SellerTaxRegistration.First(t => t.SchemeID == TaxRegistrationSchemeID.FC).No);
        Assert.AreEqual("110042490114", loaded.SellerTaxRegistration.First(t => t.SchemeID == TaxRegistrationSchemeID.VA).No);
        Assert.AreEqual("3", loaded.SellerTaxRegime);
        Assert.AreEqual("3550308", loaded.Seller.CityCode);
        Assert.AreEqual("SP", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual("Bela Vista", loaded.Seller.AddressLine3);
        Assert.AreEqual("Avenida Paulista, 1000", loaded.Seller.Street);
        var line = loaded.GetTradeLineItems()[0];
        Assert.AreEqual("PAR-1", line.SellerAssignedID);
        Assert.AreEqual("7891234567895", line.GlobalID.ID);
        Assert.AreEqual("73181500", line.DesignatedProductClassifications[0].ClassCode);
        Assert.AreEqual("6102", line.FiscalOperationCode);
        Assert.AreEqual(QuantityCodes.H87, line.UnitCode);
        Assert.AreEqual(264m, line.LineTotalAmount);
        Assert.AreEqual(12m, line.TaxPercent);
        Assert.AreEqual(3, line.AdditionalTaxes.Count);
        Assert.AreEqual(13.20m, line.AdditionalTaxes.First(t => t.SchemeName == "IPI").TaxAmount);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(31.68m, loaded.TaxTotalAmount);
        Assert.AreEqual(343.20m, loaded.GrandTotalAmount);
        Assert.AreEqual(2, loaded.GetTradePaymentTerms().Count);

        // written again, the NF-e has the same key and totals
        var rewritten = _Save(loaded);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        Assert.AreEqual(id, _Value(rewritten, "//n:infNFe/@Id"));
        Assert.AreEqual("343.20", _Value(rewritten, "//n:total/n:ICMSTot/n:vNF"));
        Assert.AreEqual("31.68", _Value(rewritten, "//n:total/n:ICMSTot/n:vICMS"));
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNoteIsWrittenAsReturn()
    {
        var desc = _CreateBrazilianInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("35261211222333000181550010000010411000010417");

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("0", _Value(doc, "//n:ide/n:tpNF"));
        Assert.AreEqual("4", _Value(doc, "//n:ide/n:finNFe"));
        Assert.AreEqual("35261211222333000181550010000010411000010417", _Value(doc, "//n:ide/n:NFref/n:refNFe"));
        Assert.AreEqual("2202", _Value(doc, "//n:det[1]/n:prod/n:CFOP"));
        Assert.AreEqual("90", _Value(doc, "//n:pag/n:detPag/n:tPag"));
        Assert.IsNull(doc.SelectSingleNode("//n:cobr", _Namespaces(doc)));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("35261211222333000181550010000010411000010417", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteIsWrittenAsReturn()


    [TestMethod]
    public void TestSimplesNacionalAndTestEnvironment()
    {
        var desc = _CreateBrazilianInvoice();
        desc.SellerTaxRegime = "1";
        desc.TestEnvironment = true;

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("1", _Value(doc, "//n:emit/n:CRT"));
        Assert.AreEqual("102", _Value(doc, "//n:det[1]/n:imposto/n:ICMS/n:ICMSSN102/n:CSOSN"));
        Assert.AreEqual("0.00", _Value(doc, "//n:total/n:ICMSTot/n:vICMS"));
        Assert.AreEqual("2", _Value(doc, "//n:ide/n:tpAmb"));
        Assert.AreEqual("NF-E EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL", _Value(doc, "//n:dest/n:xNome"));

        var loaded = _Load(doc);
        Assert.IsTrue(loaded.TestEnvironment);
        Assert.AreEqual("1", loaded.SellerTaxRegime);
    } // !TestSimplesNacionalAndTestEnvironment()


    [TestMethod]
    public void TestExportToForeignBuyer()
    {
        var desc = _CreateBrazilianInvoice();
        desc.Buyer = new Party { Name = "Example Corp", Street = "1 Main Street", City = "Austin", Postcode = "73301", Country = CountryCodes.US };
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("12-3456789", TaxRegistrationSchemeID.VA);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("3", _Value(doc, "//n:ide/n:idDest"));
        Assert.AreEqual("12-3456789", _Value(doc, "//n:dest/n:idEstrangeiro"));
        Assert.AreEqual("EX", _Value(doc, "//n:dest/n:enderDest/n:UF"));
        Assert.AreEqual("9999999", _Value(doc, "//n:dest/n:enderDest/n:cMun"));
        Assert.AreEqual("9", _Value(doc, "//n:dest/n:indIEDest"));
        Assert.AreEqual("7102", _Value(doc, "//n:det[1]/n:prod/n:CFOP"));
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:indFinal"));

        var loaded = _Load(doc);
        Assert.AreEqual("12-3456789", loaded.BuyerTaxRegistration[0].No);
        Assert.IsNull(loaded.Buyer.CountrySubdivisionName);
    } // !TestExportToForeignBuyer()


    [TestMethod]
    public void TestAuthorisedNfeProcIsRead()
    {
        var doc = _Save(_CreateBrazilianInvoice());
        _Sign(doc);
        var key = _Value(doc, "//n:infNFe/@Id")!.Substring(3);
        var proc = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><nfeProc xmlns=\"{_Namespace}\" versao=\"4.00\">{doc.DocumentElement!.OuterXml}"
            + $"<protNFe versao=\"4.00\"><infProt><tpAmb>1</tpAmb><verAplic>SP_NFE_PL009_V4</verAplic><chNFe>{key}</chNFe><dhRecbto>2026-12-01T10:16:00-03:00</dhRecbto>"
            + "<nProt>135260000000001</nProt><digVal>AAAA</digVal><cStat>100</cStat><xMotivo>Autorizado o uso da NF-e</xMotivo></infProt></protNFe></nfeProc>";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(proc));
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(stream));
        stream.Position = 0;
        var loaded = InvoiceDescriptor.Load(stream);

        Assert.AreEqual("1-1042", loaded.InvoiceNo);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(343.20m, loaded.DuePayableAmount);
    } // !TestAuthorisedNfeProcIsRead()


    [TestMethod]
    public void TestRejectsWhatNfeCannotExpress()
    {
        var textNumber = _CreateBrazilianInvoice();
        textNumber.InvoiceNo = "RE-2026-1";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(textNumber));

        var euro = _CreateBrazilianInvoice();
        euro.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(euro));

        var noCityCode = _CreateBrazilianInvoice();
        noCityCode.Seller.CityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCityCode));

        var noDistrict = _CreateBrazilianInvoice();
        noDistrict.Buyer.AddressLine3 = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noDistrict));

        var noCnpj = _CreateBrazilianInvoice();
        noCnpj.SellerTaxRegistration.RemoveAll(t => t.SchemeID == TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCnpj));

        var reverseCharge = _CreateBrazilianInvoice();
        reverseCharge.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.AE;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(reverseCharge));

        var unknownTax = _CreateBrazilianInvoice();
        unknownTax.GetTradeLineItems()[0].AdditionalTaxes.Add(new TradeLineItemTax { SchemeName = "ISS", Percent = 5m });
        Assert.ThrowsExactly<MissingDataException>(() => _Save(unknownTax));
    } // !TestRejectsWhatNfeCannotExpress()


    [TestMethod]
    public void TestSchemaRequiresTheSignature()
    {
        var doc = _Save(_CreateBrazilianInvoice());

        Assert.AreNotEqual(0, _Validate(doc, sign: false).Count, "the signature is added by the signing software");
    } // !TestSchemaRequiresTheSignature()


    [TestMethod]
    public void TestAccessKeyCheckDigit()
    {
        // access key of a published homologation NF-e
        Assert.AreEqual("1", InvoiceDescriptorNfeWriter.CheckDigit("4318090692938300016355001000000026100001030"));
        Assert.AreEqual(("Rua da Assembleia", "10"), InvoiceDescriptorNfeWriter.SplitStreet("Rua da Assembleia 10"));
        Assert.AreEqual(("Rodovia BR-101", "S/N"), InvoiceDescriptorNfeWriter.SplitStreet("Rodovia BR-101"));
        Assert.AreEqual(("0", "123"), InvoiceDescriptorNfeWriter.Number("123"));
        Assert.AreEqual(("2", "123"), InvoiceDescriptorNfeWriter.Number("002-123"));
    } // !TestAccessKeyCheckDigit()


    [TestMethod]
    public void TestConsumerInvoice()
    {
        var doc = _Save(_CreateConsumerInvoice(), ZUGFeRDFormats.Nfce);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));

        Assert.AreEqual("65", _Value(doc, "//n:ide/n:mod"));
        Assert.AreEqual("4", _Value(doc, "//n:ide/n:tpImp"), "DANFE NFC-e");
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:idDest"));
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:indFinal"));
        Assert.AreEqual("1", _Value(doc, "//n:ide/n:indPres"), "sale in person");
        Assert.IsNull(_Value(doc, "//n:dest"), "an anonymous consumer is not written");
        Assert.IsNull(_Value(doc, "//n:cobr"));
        Assert.AreEqual("01", _Value(doc, "//n:detPag/n:tPag"));
        Assert.AreEqual("37.80", _Value(doc, "//n:ICMSTot/n:vNF"));

        var key = _Value(doc, "//n:infNFe/@Id")!.Substring(3);
        Assert.AreEqual("65", key.Substring(20, 2), "the model is part of the access key");
        Assert.AreEqual(key.Substring(35, 8), _Value(doc, "//n:ide/n:cNF"));

        var loaded = _Load(doc);
        Assert.AreEqual(2, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(doc.OuterXml, _Save(loaded, ZUGFeRDFormats.Nfce).OuterXml, "the NFC-e is written again unchanged");
    } // !TestConsumerInvoice()


    [TestMethod]
    public void TestConsumerInvoiceWithCpfInTestEnvironment()
    {
        var invoice = _CreateConsumerInvoice();
        invoice.TestEnvironment = true;
        invoice.SetBuyer("Maria da Silva", string.Empty, string.Empty, string.Empty, CountryCodes.BR);
        invoice.AddBuyerTaxRegistration("529.982.247-25", TaxRegistrationSchemeID.FC);

        var doc = _Save(invoice, ZUGFeRDFormats.Nfce);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("52998224725", _Value(doc, "//n:dest/n:CPF"));
        Assert.AreEqual("NF-E EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL", _Value(doc, "//n:dest/n:xNome"));
        Assert.IsNull(_Value(doc, "//n:dest/n:enderDest"), "an incomplete address is left out");
        Assert.AreEqual("9", _Value(doc, "//n:dest/n:indIEDest"));
        Assert.AreEqual("NOTA FISCAL EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL", _Value(doc, "//n:det[@nItem='1']/n:prod/n:xProd"));
        Assert.AreEqual("Pao frances", _Value(doc, "//n:det[@nItem='2']/n:prod/n:xProd"));

        var other = _CreateConsumerInvoice();
        other.Type = InvoiceType.CreditNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(other, ZUGFeRDFormats.Nfce), "returns are NF-e");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateConsumerInvoice()), "NF-e needs the buyer");
    } // !TestConsumerInvoiceWithCpfInTestEnvironment()


    private static InvoiceDescriptor _CreateConsumerInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("1-2001", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.BRL);
        desc.InvoiceIssueTime = "18:40:00";
        desc.SetSeller("Padaria Exemplo Ltda", "01310-100", "São Paulo", "Avenida Paulista, 1000", CountryCodes.BR);
        desc.Seller.AddressLine3 = "Bela Vista";
        desc.Seller.CityCode = "3550308";
        desc.Seller.CountrySubdivisionName = "SP";
        desc.AddSellerTaxRegistration("11.222.333/0001-81", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("110042490114", TaxRegistrationSchemeID.VA);
        desc.SellerTaxRegime = "1";
        desc.AddTradeLineItem("Bolo de chocolate", netUnitPrice: 30m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 0m);
        desc.AddTradeLineItem("Pao frances", netUnitPrice: 0.78m, unitCode: QuantityCodes.H87, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 0m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        return desc;
    } // !_CreateConsumerInvoice()


    private static InvoiceDescriptor _CreateBrazilianInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("1-1042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.BRL);
        desc.InvoiceIssueTime = "10:15:00";
        desc.SetSeller("Exemplo Comercio Ltda", "01310-100", "São Paulo", "Avenida Paulista, 1000", CountryCodes.BR);
        desc.Seller.AddressLine3 = "Bela Vista";
        desc.Seller.CityCode = "3550308";
        desc.Seller.CountrySubdivisionName = "SP";
        desc.AddSellerTaxRegistration("11.222.333/0001-81", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("110042490114", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Cliente Industria SA", "20040-002", "Rio de Janeiro", "Rua da Assembleia 10", CountryCodes.BR);
        desc.Buyer.AddressLine3 = "Centro";
        desc.Buyer.CityCode = "3304557";
        desc.Buyer.CountrySubdivisionName = "RJ";
        desc.AddBuyerTaxRegistration("11444777000161", TaxRegistrationSchemeID.FC);
        desc.AddBuyerTaxRegistration("86123456", TaxRegistrationSchemeID.VA);
        var screw = desc.AddTradeLineItem("Parafuso sextavado", netUnitPrice: 2.5m, unitCode: QuantityCodes.H87, billedQuantity: 100m, lineTotalAmount: 240m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m,
            sellerAssignedID: "PAR-1", id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "7891234567895"));
        screw.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "73181500");
        screw.AddSpecifiedTradeAllowance(CurrencyCodes.BRL, 250m, 10m, "Desconto");
        screw.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "PIS", Percent = 1.65m });
        screw.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "COFINS", Percent = 7.6m });
        screw.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.EXC, SchemeName = "IPI", Percent = 5m });
        desc.AddTradeLineItem("Manual tecnico", netUnitPrice: 60m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeCharge(null, CurrencyCodes.BRL, 30m, "Despesas acessorias", TaxTypes.VAT, TaxCategoryCodes.S, 12m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddTradePaymentTerms("30/60 dias", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 30, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddApplicableTradeTax(270m, 12m, 32.4m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(60m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        desc.SetTotals(lineTotalAmount: 300m, chargeTotalAmount: 30m, taxBasisAmount: 330m, taxTotalAmount: 32.4m, grandTotalAmount: 362.4m, duePayableAmount: 362.4m);
        return desc;
    } // !_CreateBrazilianInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc, ZUGFeRDFormats format = ZUGFeRDFormats.Nfe)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, format);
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


    /// <summary>
    /// Adds a structurally valid placeholder signature, as the schema requires one; the values are not a real signature
    /// </summary>
    private static void _Sign(XmlDocument doc)
    {
        var id = ((XmlElement)doc.GetElementsByTagName("infNFe")[0]!).GetAttribute("Id");
        var signature = doc.CreateElement("Signature", _Ds);
        signature.InnerXml = $"<SignedInfo xmlns='{_Ds}'><CanonicalizationMethod Algorithm='http://www.w3.org/TR/2001/REC-xml-c14n-20010315'/><SignatureMethod Algorithm='http://www.w3.org/2000/09/xmldsig#rsa-sha1'/>"
            + $"<Reference URI='#{id}'><Transforms><Transform Algorithm='http://www.w3.org/2000/09/xmldsig#enveloped-signature'/><Transform Algorithm='http://www.w3.org/TR/2001/REC-xml-c14n-20010315'/></Transforms>"
            + $"<DigestMethod Algorithm='http://www.w3.org/2000/09/xmldsig#sha1'/><DigestValue>AAAA</DigestValue></Reference></SignedInfo><SignatureValue xmlns='{_Ds}'>AAAA</SignatureValue>"
            + $"<KeyInfo xmlns='{_Ds}'><X509Data><X509Certificate>AAAA</X509Certificate></X509Data></KeyInfo>";
        doc.DocumentElement!.AppendChild(signature);
    } // !_Sign()


    private static XmlNamespaceManager _Namespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", _Namespace);
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var node = doc.SelectSingleNode(xpath, _Namespaces(doc));
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()


    private static List<string> _Validate(XmlDocument doc, bool sign = true)
    {
        var copy = (XmlDocument)doc.CloneNode(true);
        if (sign)
        {
            _Sign(copy);
        }
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\documentation\nfe\4.00\xsd\nfe_v4.00.xsd"));
        copy.Schemas = schemas;
        var errors = new List<string>();
        copy.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !NfeTests
