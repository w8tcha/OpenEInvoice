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

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the declaration of a service (DPS) and the NFS-e of the national standard of Brazil (NFS-e Nacional)
/// </summary>
[TestClass]
public class NfseTests : TestBase
{
    private const string _Ns = "http://www.sped.fazenda.gov.br/nfse";


    [TestMethod]
    public void TestDpsFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("DPS", doc.DocumentElement!.LocalName);
        Assert.AreEqual("1.02", doc.DocumentElement.GetAttribute("versao"));
        Assert.AreEqual("DPS355030821122233300018100900000000000000031", _Value(doc, "//n:infDPS/@Id"), "municipality, CNPJ, series and number");
        Assert.AreEqual("1", _Value(doc, "//n:infDPS/n:tpAmb"));
        Assert.AreEqual("2026-12-11T10:30:00-03:00", _Value(doc, "//n:infDPS/n:dhEmi"));
        Assert.AreEqual("900", _Value(doc, "//n:infDPS/n:serie"));
        Assert.AreEqual("31", _Value(doc, "//n:infDPS/n:nDPS"));
        Assert.AreEqual("2026-11-30", _Value(doc, "//n:infDPS/n:dCompet"), "the date of the service");
        Assert.AreEqual("1", _Value(doc, "//n:infDPS/n:tpEmit"));
        Assert.AreEqual("0", _Value(doc, "//n:infDPS/n:finNFSe"));
        Assert.AreEqual("3550308", _Value(doc, "//n:infDPS/n:cLocEmi"));
        Assert.AreEqual("11222333000181", _Value(doc, "//n:prest/n:CNPJ"));
        Assert.AreEqual("12345678", _Value(doc, "//n:prest/n:IM"));
        Assert.IsNull(_Value(doc, "//n:prest/n:xNome"), "the name of the provider comes from the national register");
        Assert.AreEqual("1133334444", _Value(doc, "//n:prest/n:fone"));
        Assert.AreEqual("1", _Value(doc, "//n:prest/n:regTrib/n:opSimpNac"), "not opting for the Simples Nacional");
        Assert.AreEqual("39847728000199", _Value(doc, "//n:toma/n:CNPJ"));
        Assert.AreEqual("3304557", _Value(doc, "//n:toma/n:end/n:endNac/n:cMun"));
        Assert.AreEqual("20040002", _Value(doc, "//n:toma/n:end/n:endNac/n:CEP"));
        Assert.AreEqual("Av. Rio Branco", _Value(doc, "//n:toma/n:end/n:xLgr"));
        Assert.AreEqual("123", _Value(doc, "//n:toma/n:end/n:nro"));
        Assert.AreEqual("Centro", _Value(doc, "//n:toma/n:end/n:xBairro"));
        Assert.AreEqual("0", _Value(doc, "//n:infDPS/n:indDest"));
        Assert.AreEqual("3550308", _Value(doc, "//n:locPrest/n:cLocPrestacao"));
        Assert.AreEqual("010101", _Value(doc, "//n:cServ/n:cTribNac"));
        Assert.AreEqual("115021000", _Value(doc, "//n:cServ/n:cNBS"));
        Assert.AreEqual("Desenvolvimento de sistemas", _Value(doc, "//n:cServ/n:xDescServ"));
        Assert.AreEqual("PED-77", _Value(doc, "//n:infoCompl/n:xPed"));
        Assert.AreEqual("Contrato 2026/15", _Value(doc, "//n:infoCompl/n:xInfComp"));
        Assert.AreEqual("10000.00", _Value(doc, "//n:vServPrest/n:vServ"));
        Assert.AreEqual("500.00", _Value(doc, "//n:vDescCondIncond/n:vDescIncond"));
        Assert.AreEqual("1", _Value(doc, "//n:tribMun/n:tribISSQN"));
        Assert.AreEqual("1", _Value(doc, "//n:tribMun/n:tpRetISSQN"));
        Assert.IsNull(_Value(doc, "//n:tribMun/n:pAliq"), "the rate comes from the parameters of the municipality");
        Assert.AreEqual("0", _Value(doc, "//n:totTrib/n:indTotTrib"));
    } // !TestDpsFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripAndSimplesNacional()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);
        Assert.AreEqual("900-31", loaded.InvoiceNo);
        Assert.AreEqual("3550308", loaded.Seller.CityCode);
        Assert.AreEqual(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified), loaded.ActualDeliveryDate);
        Assert.AreEqual("010101", loaded.GetTradeLineItems()[0].GetDesignatedProductClassifications()[0].ClassCode);
        Assert.AreEqual(9500m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the DPS is written again unchanged");

        var simples = _CreateBase("32");
        simples.SellerTaxRegime = "1";
        simples.Buyer = null;
        simples.BuyerTaxRegistration.Clear();
        foreach (var (name, quantity, price) in new[] { ("Consulta", 2m, 150m), ("Exame", 1m, 80m) })
        {
            var line = simples.AddTradeLineItem(name, netUnitPrice: price, unitCode: QuantityCodes.C62, billedQuantity: quantity, categoryCode: TaxCategoryCodes.S, taxPercent: 6m);
            line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "040303");
        }
        doc = _Save(simples);
        Assert.AreEqual("DPS355030821122233300018100001000000000000032", _Value(doc, "//n:infDPS/@Id"), "series 1 when none is given");
        Assert.IsNull(_Value(doc, "//n:toma"), "no taker");
        Assert.AreEqual("3", _Value(doc, "//n:regTrib/n:opSimpNac"), "ME/EPP");
        Assert.AreEqual("1", _Value(doc, "//n:regTrib/n:regApTribSN"));
        Assert.AreEqual("2 x Consulta\n1 x Exame", _Value(doc, "//n:cServ/n:xDescServ"));
        Assert.AreEqual("380.00", _Value(doc, "//n:vServPrest/n:vServ"));
        Assert.AreEqual("6.00", _Value(doc, "//n:totTrib/n:pTotTribSN"), "approximate rate of the Simples Nacional");
        loaded = _Load(doc);
        Assert.AreEqual("1", loaded.SellerTaxRegime);
        Assert.AreEqual(6m, loaded.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);

        var mei = _CreateInvoice();
        mei.SellerTaxRegime = "4";
        Assert.AreEqual("2", _Value(_Save(mei), "//n:regTrib/n:opSimpNac"), "MEI");
    } // !TestRoundTripAndSimplesNacional()


    [TestMethod]
    public void TestReadsAnAuthorizedNfse()
    {
        var dps = _Save(_CreateInvoice()).DocumentElement!.OuterXml;
        var xml = $"<NFSe versao=\"1.02\" xmlns=\"{_Ns}\"><infNFSe Id=\"NFS35503082112223330001810000000000000926121234567890\">"
            + "<xLocEmi>São Paulo</xLocEmi><nNFSe>9</nNFSe><xTribNac>Análise e desenvolvimento de sistemas.</xTribNac>"
            + "<emit><CNPJ>11222333000181</CNPJ><xNome>Empresa Demo Ltda</xNome><enderNac><xLgr>Av. Paulista</xLgr><nro>1000</nro><xBairro>Bela Vista</xBairro>"
            + "<cMun>3550308</cMun><UF>SP</UF><CEP>01310100</CEP></enderNac></emit>"
            + "<valores><vBC>9500.00</vBC><pAliqAplic>2.00</pAliqAplic><vISSQN>190.00</vISSQN><vTotalRet>0.00</vTotalRet><vLiq>9500.00</vLiq></valores>"
            + dps + "</infNFSe></NFSe>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var loaded = InvoiceDescriptor.Load(stream);
        Assert.AreEqual("900-31", loaded.InvoiceNo);
        Assert.AreEqual("35503082112223330001810000000000000926121234567890", loaded.UniversallyUniqueIdentifier, "the access key of the NFS-e");
        Assert.AreEqual("Empresa Demo Ltda", loaded.Seller.Name);
        Assert.AreEqual("Av. Paulista, 1000", loaded.Seller.Street);
        Assert.AreEqual("SP", loaded.Seller.CountrySubdivisionName);
        Assert.AreEqual(2m, loaded.GetTradeLineItems()[0].TaxPercent, "the applied ISSQN rate");
        Assert.AreEqual(190m, loaded.TaxTotalAmount);
        Assert.AreEqual(9500m, loaded.DuePayableAmount);
        Assert.AreEqual("Análise e desenvolvimento de sistemas.", loaded.GetTradeLineItems()[0].GetDesignatedProductClassifications()[0].ClassName);
    } // !TestReadsAnAuthorizedNfse()


    [TestMethod]
    public void TestRejectsWhatTheSefinDoesNotAccept()
    {
        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(credit), "notes are events of the Sefin Nacional");

        var letters = _CreateInvoice();
        letters.InvoiceNo = "A-31";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(letters));

        var withoutMunicipality = _CreateInvoice();
        withoutMunicipality.Seller.CityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutMunicipality));

        var later = _CreateInvoice();
        later.ActualDeliveryDate = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Unspecified);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(later), "the competence must not be after the issue");

        var foreign = _CreateInvoice();
        foreign.Buyer.Country = CountryCodes.US;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreign), "exports of services");

        var withoutCode = _CreateBase("33");
        withoutCode.AddTradeLineItem("Serviço", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutCode), "the national tax code is needed");

        var twoServices = _CreateInvoice();
        twoServices.AddTradeLineItem("Hospedagem", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m)
            .AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "010701");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(twoServices), "one service per NFS-e");

        var charge = _CreateInvoice();
        charge.AddTradeCharge(10000m, CurrencyCodes.BRL, 100m, "Frete", TaxTypes.VAT, TaxCategoryCodes.S, 5m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(charge));
    } // !TestRejectsWhatTheSefinDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.BRL);
        desc.SetSeller("Empresa Demo Ltda", null, "São Paulo", "Av. Paulista, 1000", CountryCodes.BR);
        desc.Seller.CityCode = "3550308";
        desc.AddSellerTaxRegistration("11.222.333/0001-81", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("12345678", TaxRegistrationSchemeID.VA);
        desc.SellerContact = new Contact { PhoneNo = "(11) 3333-4444", EmailAddress = "nfse@empresa.com.br" };
        desc.SetBuyer("Cliente Demo S.A.", "20040-002", "Rio de Janeiro", "Av. Rio Branco, 123", CountryCodes.BR);
        desc.Buyer.CityCode = "3304557";
        desc.Buyer.AddressLine3 = "Centro";
        desc.AddBuyerTaxRegistration("39847728000199", TaxRegistrationSchemeID.FC);
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("900-31");
        var line = desc.AddTradeLineItem("Desenvolvimento de sistemas", netUnitPrice: 10000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "010101");
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "115021000");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.BRL, 10000m, 500m, null, "Desconto");
        desc.OrderNo = "PED-77";
        desc.AddNote("Contrato 2026/15");
        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Nfse);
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


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", _Ns);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !NfseTests
