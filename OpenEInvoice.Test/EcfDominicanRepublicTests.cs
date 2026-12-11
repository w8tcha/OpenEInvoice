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
/// Tests for the electronic tax voucher (e-CF) of the DGII of the Dominican Republic
/// </summary>
[TestClass]
public class EcfDominicanRepublicTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("ECF", doc.DocumentElement!.Name);
        Assert.AreEqual("1.0", _Value(doc, "/ECF/Encabezado/Version"));
        Assert.AreEqual("31", _Value(doc, "//IdDoc/TipoeCF"), "crédito fiscal for a buyer with RNC");
        Assert.AreEqual("E310000000001", _Value(doc, "//IdDoc/eNCF"));
        Assert.AreEqual("31-12-2027", _Value(doc, "//IdDoc/FechaVencimientoSecuencia"));
        Assert.AreEqual("0", _Value(doc, "//IdDoc/IndicadorMontoGravado"), "prices without ITBIS");
        Assert.AreEqual("2", _Value(doc, "//IdDoc/TipoPago"), "credit");
        Assert.AreEqual("10-01-2027", _Value(doc, "//IdDoc/FechaLimitePago"));
        Assert.AreEqual("2", _Value(doc, "//IdDoc/TablaFormasPago/FormaDePago/FormaPago"), "transfer");
        Assert.AreEqual("130862346", _Value(doc, "//Emisor/RNCEmisor"));
        Assert.AreEqual("010101", _Value(doc, "//Emisor/Municipio"));
        Assert.AreEqual("010000", _Value(doc, "//Emisor/Provincia"));
        Assert.AreEqual("11-12-2026", _Value(doc, "//Emisor/FechaEmision"));
        Assert.AreEqual("101672919", _Value(doc, "//Comprador/RNCComprador"));
        Assert.AreEqual("OC-77", _Value(doc, "//Comprador/NumeroOrdenCompra"));

        // 4 × 2500 less 500 at 18 %, 2.5 l × 80 exempt, 3 × 100 at 16 %, less 300 at 18 %
        Assert.AreEqual("SIL-1", _Value(doc, "//Item[1]/TablaCodigosItem/CodigosItem/CodigoItem"));
        Assert.AreEqual("1", _Value(doc, "//Item[1]/IndicadorFacturacion"));
        Assert.AreEqual("500.00", _Value(doc, "//Item[1]/DescuentoMonto"));
        Assert.AreEqual("9500.00", _Value(doc, "//Item[1]/MontoItem"));
        Assert.AreEqual("4", _Value(doc, "//Item[2]/IndicadorFacturacion"), "exempt");
        Assert.AreEqual("24", _Value(doc, "//Item[2]/UnidadMedida"), "litre");
        Assert.AreEqual("2", _Value(doc, "//Item[3]/IndicadorFacturacion"), "16 %");
        Assert.AreEqual("D", _Value(doc, "//DescuentoORecargo/TipoAjuste"));
        Assert.AreEqual("300.00", _Value(doc, "//DescuentoORecargo/MontoDescuentooRecargo"));
        Assert.AreEqual("1", _Value(doc, "//DescuentoORecargo/IndicadorFacturacionDescuentooRecargo"));

        Assert.AreEqual("9500.00", _Value(doc, "//Totales/MontoGravadoTotal"));
        Assert.AreEqual("9200.00", _Value(doc, "//Totales/MontoGravadoI1"));
        Assert.AreEqual("300.00", _Value(doc, "//Totales/MontoGravadoI2"));
        Assert.AreEqual("200.00", _Value(doc, "//Totales/MontoExento"));
        Assert.AreEqual("18", _Value(doc, "//Totales/ITBIS1"));
        Assert.AreEqual("1656.00", _Value(doc, "//Totales/TotalITBIS1"));
        Assert.AreEqual("48.00", _Value(doc, "//Totales/TotalITBIS2"));
        Assert.AreEqual("1704.00", _Value(doc, "//Totales/TotalITBIS"));
        Assert.AreEqual("11404.00", _Value(doc, "//Totales/MontoTotal"));
        Assert.AreEqual("11404.00", _Value(doc, "//FormaDePago/MontoPago"));
        Assert.AreEqual("11-12-2026 10:30:00", _Value(doc, "/ECF/FechaHoraFirma"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual("E310000000001", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual(new DateTime(2027, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), loaded.NumberingAuthorization.EndDate);
        Assert.AreEqual(QuantityCodes.LTR, loaded.GetTradeLineItems()[1].UnitCode);
        Assert.AreEqual(1704m, loaded.TaxTotalAmount);
        Assert.AreEqual(11404m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the e-CF is written again unchanged");
    } // !TestRoundTrip()


    [TestMethod]
    public void TestConsumerInvoiceNotesAndForeignCurrency()
    {
        var consumer = _CreateBase("2");
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        _AddLine(consumer, 100m, TaxCategoryCodes.S, 18m);
        consumer.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        var doc = _Save(consumer);
        Assert.AreEqual("32", _Value(doc, "//IdDoc/TipoeCF"));
        Assert.AreEqual("E320000000002", _Value(doc, "//IdDoc/eNCF"));
        Assert.IsNull(_Value(doc, "//IdDoc/FechaVencimientoSecuencia"));
        Assert.IsNotNull(doc.SelectSingleNode("//Encabezado/Comprador"), "required, even when empty");
        Assert.AreEqual("1", _Value(doc, "//FormaDePago/FormaPago"));
        Assert.AreEqual("118.00", _Value(doc, "//Totales/MontoTotal"));

        var credit = _CreateBase("3");
        credit.Type = InvoiceType.CreditNote;
        credit.NumberingAuthorization = null;
        credit.AddInvoiceReferencedDocument("E310000000001", new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified));
        credit.AddNote("Devolución");
        _AddLine(credit, 2375m, TaxCategoryCodes.S, 18m);
        doc = _Save(credit);
        Assert.AreEqual("34", _Value(doc, "//IdDoc/TipoeCF"));
        Assert.AreEqual("E340000000003", _Value(doc, "//IdDoc/eNCF"));
        Assert.AreEqual("1", _Value(doc, "//IdDoc/IndicadorNotaCredito"), "more than 30 days after the invoice");
        Assert.AreEqual("E310000000001", _Value(doc, "//InformacionReferencia/NCFModificado"));
        Assert.AreEqual("01-10-2026", _Value(doc, "//InformacionReferencia/FechaNCFModificado"));
        Assert.AreEqual("3", _Value(doc, "//InformacionReferencia/CodigoModificacion"), "corrects amounts");
        Assert.AreEqual("Devolución", _Value(doc, "//InformacionReferencia/RazonModificacion"));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("E310000000001", loaded.GetInvoiceReferencedDocuments()[0].ID);

        var dollars = _CreateBase("E310000000005");
        dollars.Currency = CurrencyCodes.USD;
        dollars.TaxExchangeRate = 60.5m;
        _AddLine(dollars, 100m, TaxCategoryCodes.S, 18m);
        doc = _Save(dollars);
        Assert.AreEqual("6050.00", _Value(doc, "//Totales/MontoGravadoI1"), "pesos");
        Assert.AreEqual("7139.00", _Value(doc, "//Totales/MontoTotal"));
        Assert.AreEqual("USD", _Value(doc, "//OtraMoneda/TipoMoneda"));
        Assert.AreEqual("60.5", _Value(doc, "//OtraMoneda/TipoCambio"));
        Assert.AreEqual("118.00", _Value(doc, "//OtraMoneda/MontoTotalOtraMoneda"));
        Assert.AreEqual("100.00", _Value(doc, "//Item/OtraMonedaDetalle/MontoItemOtraMoneda"));
        loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(118m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestConsumerInvoiceNotesAndForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatTheDgiDoesNotAccept()
    {
        var withoutExpiry = _CreateInvoice();
        withoutExpiry.NumberingAuthorization = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutExpiry));

        var wrongType = _CreateInvoice();
        wrongType.InvoiceNo = "E340000000001";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongType), "an invoice is not a credit note e-NCF");

        var withoutBuyerRnc = _CreateInvoice();
        withoutBuyerRnc.InvoiceNo = "E310000000001";
        withoutBuyerRnc.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutBuyerRnc), "a crédito fiscal needs the buyer's RNC");

        var otherRate = _CreateBase("9");
        _AddLine(otherRate, 10m, TaxCategoryCodes.S, 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var withoutRate = _CreateBase("10");
        withoutRate.Currency = CurrencyCodes.USD;
        _AddLine(withoutRate, 10m, TaxCategoryCodes.S, 18m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutRate), "the exchange rate is needed");

        var creditWithoutReference = _CreateBase("11");
        creditWithoutReference.Type = InvoiceType.CreditNote;
        _AddLine(creditWithoutReference, 10m, TaxCategoryCodes.S, 18m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));
    } // !TestRejectsWhatTheDgiDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.DOP);
        desc.SetSeller("Comercial Quisqueya SRL", null, "010101", "Av. Winston Churchill 100", CountryCodes.DO);
        desc.Seller.CountrySubdivisionName = "010000";
        desc.AddSellerTaxRegistration("130862346", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Cliente SA", null, null, "Calle El Conde 5", CountryCodes.DO);
        desc.AddBuyerTaxRegistration("101672919", TaxRegistrationSchemeID.FC);
        desc.NumberingAuthorization = new NumberingAuthorization { EndDate = new DateTime(2027, 12, 31, 0, 0, 0, DateTimeKind.Unspecified) };
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("1");
        var line = desc.AddTradeLineItem("Silla", netUnitPrice: 2500m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m, sellerAssignedID: "SIL-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.DOP, 10000m, 500m, null, "Descuento");
        desc.AddTradeLineItem("Leche", netUnitPrice: 80m, unitCode: QuantityCodes.LTR, billedQuantity: 2.5m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeLineItem("Yogur", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m);
        desc.AddTradeAllowance(9500m, CurrencyCodes.DOP, 300m, "Descuento global", TaxTypes.VAT, TaxCategoryCodes.S, 18m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.OrderNo = "OC-77";
        return desc;
    } // !_CreateInvoice()


    private static void _AddLine(InvoiceDescriptor desc, decimal price, TaxCategoryCodes category, decimal percent)
    {
        desc.AddTradeLineItem("Artículo", netUnitPrice: price, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: category, taxPercent: percent);
    } // !_AddLine()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.EcfDominicanRepublic);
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


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath)?.InnerText;
} // !EcfDominicanRepublicTests
