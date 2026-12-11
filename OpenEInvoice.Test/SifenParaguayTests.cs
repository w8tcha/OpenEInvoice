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

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the electronic document (DE, SIFEN) of Paraguay
/// </summary>
[TestClass]
public class SifenParaguayTests : TestBase
{
    private const string _Ns = "http://ekuatia.set.gov.py/sifen/xsd";
    private const string _Cdc = "01800695631001001000000112026121115759571460";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("rDE", doc.DocumentElement!.LocalName);
        Assert.AreEqual("150", _Value(doc, "/s:rDE/s:dVerFor"));
        Assert.AreEqual("01800695631001001000000122026121115759571462", _Value(doc, "//s:DE/@Id"), "CDC with the security code of the given one");
        Assert.AreEqual("2", _Value(doc, "//s:DE/s:dDVId"));
        Assert.AreEqual("575957146", _Value(doc, "//s:gOpeDE/s:dCodSeg"));
        Assert.AreEqual("1", _Value(doc, "//s:gTimb/s:iTiDE"));
        Assert.AreEqual("Factura electrónica", _Value(doc, "//s:gTimb/s:dDesTiDE"));
        Assert.AreEqual("12345678", _Value(doc, "//s:gTimb/s:dNumTim"));
        Assert.AreEqual("0000001", _Value(doc, "//s:gTimb/s:dNumDoc"));
        Assert.AreEqual("2026-01-01", _Value(doc, "//s:gTimb/s:dFeIniT"));
        Assert.AreEqual("2026-12-11T10:30:00", _Value(doc, "//s:gDatGralOpe/s:dFeEmiDE"));
        Assert.AreEqual("3", _Value(doc, "//s:gOpeCom/s:iTipTra"), "goods and services");
        Assert.AreEqual("80069563", _Value(doc, "//s:gEmis/s:dRucEm"));
        Assert.AreEqual("1", _Value(doc, "//s:gEmis/s:dDVEmi"));
        Assert.AreEqual("2", _Value(doc, "//s:gEmis/s:iTipCont"), "legal person");
        Assert.AreEqual("1234", _Value(doc, "//s:gEmis/s:dNumCas"));
        Assert.AreEqual("CAPITAL", _Value(doc, "//s:gEmis/s:dDesDepEmi"));
        Assert.AreEqual("47111", _Value(doc, "//s:gEmis/s:gActEco/s:cActEco"));
        Assert.AreEqual("1", _Value(doc, "//s:gDatRec/s:iNatRec"));
        Assert.AreEqual("4192083", _Value(doc, "//s:gDatRec/s:dRucRec"));
        Assert.AreEqual("0", _Value(doc, "//s:gDatRec/s:dDVRec"), "calculated");
        Assert.AreEqual("3", _Value(doc, "//s:gPaConEIni/s:iTiPago"), "credit card");

        // prices include the IVA: 2 × 500,000 less 100,000 at 10 %, 1 h × 150,000 at 5 %, 50,000 exempt
        Assert.AreEqual("PROD001", _Value(doc, "//s:gCamItem[1]/s:dCodInt"));
        Assert.AreEqual("500000", _Value(doc, "//s:gCamItem[1]/s:gValorItem/s:dPUniProSer"));
        Assert.AreEqual("50000", _Value(doc, "//s:gCamItem[1]/s:gValorItem/s:gValorRestaItem/s:dDescItem"), "per unit");
        Assert.AreEqual("900000", _Value(doc, "//s:gCamItem[1]/s:gValorItem/s:gValorRestaItem/s:dTotOpeItem"));
        Assert.AreEqual("818182", _Value(doc, "//s:gCamItem[1]/s:gCamIVA/s:dBasGravIVA"));
        Assert.AreEqual("81818", _Value(doc, "//s:gCamItem[1]/s:gCamIVA/s:dLiqIVAItem"));
        Assert.AreEqual("100", _Value(doc, "//s:gCamItem[2]/s:cUniMed"), "hours");
        Assert.AreEqual("3", _Value(doc, "//s:gCamItem[3]/s:gCamIVA/s:iAfecIVA"), "exempt");
        Assert.AreEqual("50000", _Value(doc, "//s:gTotSub/s:dSubExe"));
        Assert.AreEqual("150000", _Value(doc, "//s:gTotSub/s:dSub5"));
        Assert.AreEqual("900000", _Value(doc, "//s:gTotSub/s:dSub10"));
        Assert.AreEqual("100000", _Value(doc, "//s:gTotSub/s:dTotDesc"));
        Assert.AreEqual("1100000", _Value(doc, "//s:gTotSub/s:dTotGralOpe"));
        Assert.AreEqual("88961", _Value(doc, "//s:gTotSub/s:dTotIVA"));
        Assert.AreEqual("961039", _Value(doc, "//s:gTotSub/s:dTBasGraIVA"));
        Assert.AreEqual("OC-77", _Value(doc, "//s:gCamGen/s:dOrdCompra"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripAndCheckDigit()
    {
        Assert.AreEqual("1", InvoiceDescriptorSifenWriter.CheckDigit("80069563"));
        Assert.AreEqual("8", InvoiceDescriptorSifenWriter.CheckDigit("80026165"));

        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);
        Assert.AreEqual("001-001-0000001", loaded.InvoiceNo);
        Assert.AreEqual("01800695631001001000000122026121115759571462", loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("80069563-1", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("1", loaded.Seller.AddressLine3);
        Assert.AreEqual(QuantityCodes.HUR, loaded.GetTradeLineItems()[1].UnitCode);
        Assert.AreEqual(88961m, loaded.TaxTotalAmount);
        Assert.AreEqual(1100000m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the DE is written again unchanged");

        var random = _CreateInvoice();
        random.UniversallyUniqueIdentifier = null;
        var cdc = _Value(_Save(random), "//s:DE/@Id")!;
        StringAssert.Matches(cdc, new System.Text.RegularExpressions.Regex("^0180069563100100100000012202612111[0-9]{10}$"));
        Assert.AreEqual(InvoiceDescriptorSifenWriter.CheckDigit(cdc.Substring(0, 43)), cdc.Substring(43));
    } // !TestRoundTripAndCheckDigit()


    [TestMethod]
    public void TestConsumerCreditForeignCurrencyAndNotes()
    {
        var consumer = _CreateBase("001-001-2");
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        consumer.AddTradeLineItem("Café", netUnitPrice: 10000m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        consumer.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        consumer.RoundingAmount = -50m;
        var doc = _Save(consumer);
        Assert.AreEqual("5", _Value(doc, "//s:gDatRec/s:iTipIDRec"), "innominado");
        Assert.AreEqual("Sin Nombre", _Value(doc, "//s:gDatRec/s:dNomRec"));
        Assert.AreEqual("2", _Value(doc, "//s:gCamCond/s:iCondOpe"), "credit");
        Assert.AreEqual("30 días", _Value(doc, "//s:gPagCred/s:dPlazoCre"));
        Assert.AreEqual("50", _Value(doc, "//s:gTotSub/s:dRedon"));
        Assert.AreEqual("32950", _Value(doc, "//s:gTotSub/s:dTotGralOpe"));
        var loaded = _Load(doc);
        Assert.AreEqual(-50m, loaded.RoundingAmount);
        Assert.AreEqual(32950m, loaded.DuePayableAmount);

        var credit = _CreateBase("001-001-3");
        credit.Type = InvoiceType.CreditNote;
        credit.CreditNoteReasonCode = "2";
        credit.AddInvoiceReferencedDocument(_Cdc);
        credit.AddTradeLineItem("Producto", netUnitPrice: 100000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        doc = _Save(credit);
        Assert.AreEqual("5", _Value(doc, "//s:gTimb/s:iTiDE"));
        Assert.AreEqual("Devolución", _Value(doc, "//s:gCamNCDE/s:dDesMotEmi"));
        Assert.IsNull(_Value(doc, "//s:gCamCond"), "no payment condition on a note");
        Assert.AreEqual(_Cdc, _Value(doc, "//s:gCamDEAsoc/s:dCdCDERef"));
        loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(_Cdc, loaded.GetInvoiceReferencedDocuments()[0].ID);

        var dollars = _CreateBase("001-001-4");
        dollars.Currency = CurrencyCodes.USD;
        dollars.TaxExchangeRate = 7300m;
        dollars.BuyerTaxRegistration.Clear();
        dollars.Buyer.Country = CountryCodes.AR;
        dollars.AddBuyerTaxRegistration("30-71234567-1", TaxRegistrationSchemeID.VA);
        dollars.AddTradeLineItem("Licencia", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        doc = _Save(dollars);
        Assert.AreEqual("4", _Value(doc, "//s:gDatRec/s:iTiOpe"), "foreign buyer");
        Assert.AreEqual("ARG", _Value(doc, "//s:gDatRec/s:cPaisRec"));
        Assert.AreEqual("30-71234567-1", _Value(doc, "//s:gDatRec/s:dNumIDRec"));
        Assert.AreEqual("110", _Value(doc, "//s:gTotSub/s:dTotGralOpe"));
        Assert.AreEqual("803000", _Value(doc, "//s:gTotSub/s:dTotalGs"));
        Assert.AreEqual("7300", _Value(doc, "//s:gOpeCom/s:dTiCam"));
    } // !TestConsumerCreditForeignCurrencyAndNotes()


    [TestMethod]
    public void TestRejectsWhatTheSetDoesNotAccept()
    {
        var plainNumber = _CreateInvoice();
        plainNumber.InvoiceNo = "123";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(plainNumber), "establishment, point and number");

        var withoutTimbrado = _CreateInvoice();
        withoutTimbrado.NumberingAuthorization = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutTimbrado));

        var withoutCity = _CreateInvoice();
        withoutCity.Seller.AddressLine3 = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutCity), "the city code is needed");

        var withoutActivity = _CreateInvoice();
        withoutActivity.SellerActivityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutActivity));

        var otherRate = _CreateBase("001-001-9");
        otherRate.AddTradeLineItem("Pan", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var allowance = _CreateInvoice();
        allowance.AddTradeAllowance(100m, CurrencyCodes.PYG, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(allowance));

        var creditWithoutCdc = _CreateBase("001-001-10");
        creditWithoutCdc.Type = InvoiceType.CreditNote;
        creditWithoutCdc.AddInvoiceReferencedDocument("001-001-0000001");
        creditWithoutCdc.AddTradeLineItem("Pan", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutCdc));
    } // !TestRejectsWhatTheSetDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.PYG);
        desc.SetSeller("Empresa Demo S.A.", null, "ASUNCION (DISTRITO)", "Av. España 1234", CountryCodes.PY);
        desc.Seller.CountrySubdivisionName = "1";
        desc.Seller.AddressLine3 = "1";
        desc.Seller.Description = "Venta al por menor";
        desc.SellerActivityCode = "47111";
        desc.AddSellerTaxRegistration("80069563-1", TaxRegistrationSchemeID.FC);
        desc.SellerContact = new Contact { PhoneNo = "021123456", EmailAddress = "demo@empresa.com.py" };
        desc.SetBuyer("Cliente Demo S.A.", null, null, "Calle 14 de Mayo 567", CountryCodes.PY);
        desc.AddBuyerTaxRegistration("4192083", TaxRegistrationSchemeID.FC);
        desc.NumberingAuthorization = new NumberingAuthorization { ID = "12345678", StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified) };
        desc.UniversallyUniqueIdentifier = _Cdc;
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("001-001-1");
        var line = desc.AddTradeLineItem("Producto", netUnitPrice: 454545.45m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m, sellerAssignedID: "PROD001");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.PYG, 909090.9m, 90909.09m, null, "Descuento");
        desc.AddTradeLineItem("Servicio", netUnitPrice: 142857.14m, unitCode: QuantityCodes.HUR, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        desc.AddTradeLineItem("Libro", netUnitPrice: 50000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditCard);
        desc.OrderNo = "OC-77";
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SifenParaguay);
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
        ns.AddNamespace("s", _Ns);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !SifenParaguayTests
