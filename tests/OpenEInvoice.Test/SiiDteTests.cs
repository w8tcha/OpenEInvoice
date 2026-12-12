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
/// Tests for the Chilean electronic tax document (DTE) of the SII
/// </summary>
[TestClass]
public class SiiDteTests : TestBase
{
    private const string _Ns = "http://www.sii.cl/SiiDte";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("DTE", doc.DocumentElement!.LocalName);
        Assert.AreEqual("1.0", _Value(doc, "/s:DTE/@version"));
        Assert.AreEqual("DTE-33-1234", _Value(doc, "/s:DTE/s:Documento/@ID"));
        Assert.AreEqual("33", _Value(doc, "//s:IdDoc/s:TipoDTE"));
        Assert.AreEqual("1234", _Value(doc, "//s:IdDoc/s:Folio"));
        Assert.AreEqual("2026-12-11", _Value(doc, "//s:IdDoc/s:FchEmis"));
        Assert.AreEqual("2", _Value(doc, "//s:IdDoc/s:FmaPago"), "credit, the due date is after the invoice date");
        Assert.AreEqual("PE", _Value(doc, "//s:IdDoc/s:MedioPago"));
        Assert.AreEqual("2027-01-10", _Value(doc, "//s:IdDoc/s:FchVenc"));
        Assert.AreEqual("76086428-5", _Value(doc, "//s:Emisor/s:RUTEmisor"));
        Assert.AreEqual("Venta de artículos de oficina", _Value(doc, "//s:Emisor/s:GiroEmis"));
        Assert.AreEqual("479100", _Value(doc, "//s:Emisor/s:Acteco[1]"));
        Assert.AreEqual("620200", _Value(doc, "//s:Emisor/s:Acteco[2]"));
        Assert.AreEqual("Providencia", _Value(doc, "//s:Emisor/s:CmnaOrigen"));
        Assert.AreEqual("81675600-6", _Value(doc, "//s:Receptor/s:RUTRecep"));
        Assert.AreEqual("Comercio", _Value(doc, "//s:Receptor/s:GiroRecep"));
        Assert.AreEqual("Santiago", _Value(doc, "//s:Receptor/s:CmnaRecep"), "the city when there is no comuna");

        // 2 × 89990 less 9980, 1 × 15000 exempt, less 5000 on the taxable amount
        Assert.AreEqual("INT1", _Value(doc, "//s:Detalle[1]/s:CdgItem/s:TpoCodigo"));
        Assert.AreEqual("SIL-1", _Value(doc, "//s:Detalle[1]/s:CdgItem/s:VlrCodigo"));
        Assert.AreEqual("UN", _Value(doc, "//s:Detalle[1]/s:UnmdItem"));
        Assert.AreEqual("89990", _Value(doc, "//s:Detalle[1]/s:PrcItem"));
        Assert.AreEqual("9980", _Value(doc, "//s:Detalle[1]/s:DescuentoMonto"));
        Assert.AreEqual("170000", _Value(doc, "//s:Detalle[1]/s:MontoItem"));
        Assert.IsNull(_Value(doc, "//s:Detalle[1]/s:IndExe"));
        Assert.AreEqual("1", _Value(doc, "//s:Detalle[2]/s:IndExe"));
        Assert.AreEqual("D", _Value(doc, "//s:DscRcgGlobal/s:TpoMov"));
        Assert.AreEqual("$", _Value(doc, "//s:DscRcgGlobal/s:TpoValor"));
        Assert.AreEqual("5000", _Value(doc, "//s:DscRcgGlobal/s:ValorDR"));
        Assert.AreEqual("801", _Value(doc, "//s:Referencia/s:TpoDocRef"), "the purchase order");
        Assert.AreEqual("OC-55", _Value(doc, "//s:Referencia/s:FolioRef"));

        Assert.AreEqual("165000", _Value(doc, "//s:Totales/s:MntNeto"));
        Assert.AreEqual("15000", _Value(doc, "//s:Totales/s:MntExe"));
        Assert.AreEqual("19", _Value(doc, "//s:Totales/s:TasaIVA"));
        Assert.AreEqual("31350", _Value(doc, "//s:Totales/s:IVA"));
        Assert.AreEqual("211350", _Value(doc, "//s:Totales/s:MntTotal"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual("1234", loaded.InvoiceNo);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("33", loaded.BusinessProcess);
        Assert.AreEqual(CurrencyCodes.CLP, loaded.Currency);
        Assert.AreEqual("76086428-5", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("479100,620200", loaded.SellerActivityCode);
        Assert.AreEqual("Venta de artículos de oficina", loaded.Seller.Description);
        Assert.AreEqual("Providencia", loaded.Seller.AddressLine3);
        Assert.AreEqual("81675600-6", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(PaymentMeansTypeCodes.CreditTransferNonSEPA, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual("OC-55", loaded.OrderNo);

        var lines = loaded.GetTradeLineItems();
        Assert.HasCount(2, lines);
        Assert.AreEqual("SIL-1", lines[0].SellerAssignedID);
        Assert.AreEqual(TaxCategoryCodes.S, lines[0].TaxCategoryCode);
        Assert.AreEqual(19m, lines[0].TaxPercent);
        Assert.AreEqual(TaxCategoryCodes.E, lines[1].TaxCategoryCode);
        Assert.AreEqual(5000m, loaded.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(31350m, loaded.TaxTotalAmount);
        Assert.AreEqual(211350m, loaded.GrandTotalAmount);

        var again = _Save(loaded);
        Assert.AreEqual(doc.OuterXml, again.OuterXml, "the document is written again unchanged");
    } // !TestRoundTrip()


    [TestMethod]
    public void TestExemptInvoiceAndCreditNote()
    {
        var exempt = _CreateBase("77");
        exempt.AddTradeLineItem("Asesoría", netUnitPrice: 250000m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        var doc = _Save(exempt);
        Assert.AreEqual("34", _Value(doc, "//s:IdDoc/s:TipoDTE"), "only exempt lines make a factura exenta");
        Assert.AreEqual("HR", _Value(doc, "//s:Detalle/s:UnmdItem"));
        Assert.IsNull(_Value(doc, "//s:Detalle/s:IndExe"), "every line of a 34 is exempt");
        Assert.IsNull(_Value(doc, "//s:Totales/s:MntNeto"));
        Assert.IsNull(_Value(doc, "//s:Totales/s:IVA"));
        Assert.AreEqual("750000", _Value(doc, "//s:Totales/s:MntExe"));
        Assert.AreEqual("750000", _Value(doc, "//s:Totales/s:MntTotal"));

        var credit = _CreateBase("88");
        credit.Type = InvoiceType.CreditNote;
        credit.AddInvoiceReferencedDocument("1234", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        credit.AddNote("Devolución de mercadería");
        credit.AddTradeLineItem("Silla", netUnitPrice: 85000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        doc = _Save(credit);
        Assert.AreEqual("61", _Value(doc, "//s:IdDoc/s:TipoDTE"));
        Assert.AreEqual("33", _Value(doc, "//s:Referencia/s:TpoDocRef"));
        Assert.AreEqual("1234", _Value(doc, "//s:Referencia/s:FolioRef"));
        Assert.AreEqual("2026-12-11", _Value(doc, "//s:Referencia/s:FchRef"));
        Assert.AreEqual("3", _Value(doc, "//s:Referencia/s:CodRef"), "corrects amounts by default");
        Assert.AreEqual("Devolución de mercadería", _Value(doc, "//s:Referencia/s:RazonRef"));
        Assert.AreEqual("16150", _Value(doc, "//s:Totales/s:IVA"));
        Assert.AreEqual("101150", _Value(doc, "//s:Totales/s:MntTotal"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("1234", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual("3", loaded.CreditNoteReasonCode);

        credit.CreditNoteReasonCode = "1";
        Assert.AreEqual("1", _Value(_Save(credit), "//s:Referencia/s:CodRef"), "cancels the referenced document");
    } // !TestExemptInvoiceAndCreditNote()


    [TestMethod]
    public void TestReadsLatinEncodedDocuments()
    {
        const string xml = "<?xml version=\"1.0\" encoding=\"windows-1252\"?>"
            + "<DTE xmlns=\"http://www.sii.cl/SiiDte\" version=\"1.0\"><Documento ID=\"F1\"><Encabezado>"
            + "<IdDoc><TipoDTE>33</TipoDTE><Folio>5</Folio><FchEmis>2026-01-02</FchEmis></IdDoc>"
            + "<Emisor><RUTEmisor>76086428-5</RUTEmisor><RznSoc>Compañía Ñandú</RznSoc><GiroEmis>Servicios</GiroEmis><Acteco>620200</Acteco></Emisor>"
            + "<Receptor><RUTRecep>81675600-6</RUTRecep><RznSocRecep>Cliente</RznSocRecep></Receptor>"
            + "<Totales><MntNeto>1000</MntNeto><TasaIVA>19</TasaIVA><IVA>190</IVA><MntTotal>1190</MntTotal></Totales></Encabezado>"
            + "<Detalle><NroLinDet>1</NroLinDet><NmbItem>Revisión</NmbItem><QtyItem>1</QtyItem><PrcItem>1000</PrcItem><MontoItem>1000</MontoItem></Detalle>"
            + "</Documento></DTE>";
        using var stream = new MemoryStream(Encoding.Latin1.GetBytes(xml));
        var loaded = InvoiceDescriptor.Load(stream);

        Assert.AreEqual("Compañía Ñandú", loaded.Seller.Name);
        Assert.AreEqual("Revisión", loaded.GetTradeLineItems()[0].Name);
        Assert.AreEqual(1190m, loaded.GrandTotalAmount);
    } // !TestReadsLatinEncodedDocuments()


    [TestMethod]
    public void TestRejectsWhatTheSiiDoesNotAccept()
    {
        var wrongCheckDigit = _CreateInvoice();
        wrongCheckDigit.SellerTaxRegistration.Clear();
        wrongCheckDigit.AddSellerTaxRegistration("76086428-4", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongCheckDigit), "the check digit of the RUT is wrong");

        var withoutActivity = _CreateInvoice();
        withoutActivity.SellerActivityCode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutActivity));

        var textFolio = _CreateInvoice();
        textFolio.InvoiceNo = "F-1234";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(textFolio), "the folio is a number");

        var dollars = _CreateInvoice();
        dollars.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(dollars));

        var otherRate = _CreateBase("9");
        otherRate.AddTradeLineItem("Pan", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate), "the VAT rate is 19 %");

        var creditWithoutReference = _CreateBase("10");
        creditWithoutReference.Type = InvoiceType.CreditNote;
        creditWithoutReference.AddTradeLineItem("Pan", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));

        var withoutGiro = _CreateInvoice();
        withoutGiro.Buyer.Description = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutGiro), "the receiver needs its line of business");
    } // !TestRejectsWhatTheSiiDoesNotAccept()


    [TestMethod]
    public void TestBoletaForAnonymousConsumer()
    {
        var boleta = _CreateBase("77");
        boleta.Buyer = null;
        boleta.BuyerTaxRegistration.Clear();
        boleta.SellerActivityCode = null;
        boleta.AddTradeLineItem("Producto", netUnitPrice: 1190m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        var doc = _Save(boleta);
        Assert.AreEqual("39", _Value(doc, "//s:IdDoc/s:TipoDTE"), "a sale without the RUT of the buyer is a boleta");
        Assert.AreEqual("3", _Value(doc, "//s:IdDoc/s:IndServicio"));
        Assert.AreEqual("2", _Value(doc, "//s:IdDoc/s:IndMntNeto"), "the line amounts are net");
        Assert.AreEqual("Empresa Demo SpA", _Value(doc, "//s:Emisor/s:RznSocEmisor"));
        Assert.IsNull(_Value(doc, "//s:Emisor/s:Acteco"));
        Assert.AreEqual("66666666-6", _Value(doc, "//s:Receptor/s:RUTRecep"));
        Assert.IsNull(_Value(doc, "//s:Receptor/s:RznSocRecep"));
        // expected values of the LibreDTE example 039_001_montos_netos
        Assert.AreEqual("1190", _Value(doc, "//s:Totales/s:MntNeto"));
        Assert.AreEqual("226", _Value(doc, "//s:Totales/s:IVA"));
        Assert.AreEqual("1416", _Value(doc, "//s:Totales/s:MntTotal"));
        Assert.IsNull(_Value(doc, "//s:Totales/s:TasaIVA"));

        var loaded = _Load(doc);
        Assert.AreEqual("39", loaded.BusinessProcess);
        Assert.IsEmpty(loaded.BuyerTaxRegistration, "the generic RUT is not a registration");
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the boleta is written again unchanged");
    } // !TestBoletaForAnonymousConsumer()


    [TestMethod]
    public void TestBoletaExentaAndGrossAmounts()
    {
        var exenta = _CreateBase("78");
        exenta.BuyerTaxRegistration.Clear();
        exenta.AddTradeLineItem("Curso", netUnitPrice: 5000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        var doc = _Save(exenta);
        Assert.AreEqual("41", _Value(doc, "//s:IdDoc/s:TipoDTE"));
        Assert.IsNull(_Value(doc, "//s:IdDoc/s:IndMntNeto"));
        Assert.AreEqual("5000", _Value(doc, "//s:Totales/s:MntExe"));
        Assert.AreEqual("Cliente Ejemplo Ltda.", _Value(doc, "//s:Receptor/s:RznSocRecep"), "a named consumer is written with the generic RUT");
        Assert.IsNull(_Value(doc, "//s:Detalle/s:IndExe"));

        // a boleta with gross amounts, as in the LibreDTE example 039_002_descuento_global
        const string gross = "<DTE xmlns='http://www.sii.cl/SiiDte' version='1.0'><Documento ID='T39F2'><Encabezado><IdDoc><TipoDTE>39</TipoDTE><Folio>2</Folio><FchEmis>2026-12-01</FchEmis>"
            + "<IndServicio>3</IndServicio></IdDoc><Emisor><RUTEmisor>76086428-5</RUTEmisor><RznSocEmisor>Empresa Demo SpA</RznSocEmisor></Emisor><Receptor><RUTRecep>66666666-6</RUTRecep></Receptor>"
            + "<Totales><MntNeto>900</MntNeto><IVA>171</IVA><MntTotal>1071</MntTotal></Totales></Encabezado><Detalle><NroLinDet>1</NroLinDet><NmbItem>Producto</NmbItem><QtyItem>1</QtyItem>"
            + "<PrcItem>1190</PrcItem><MontoItem>1190</MontoItem></Detalle><DscRcgGlobal><NroLinDR>1</NroLinDR><TpoMov>D</TpoMov><TpoValor>%</TpoValor><ValorDR>10</ValorDR></DscRcgGlobal></Documento></DTE>";
        var grossDoc = new XmlDocument();
        grossDoc.LoadXml(gross);
        var loaded = _Load(grossDoc);
        Assert.AreEqual(1000m, loaded.GetTradeLineItems()[0].NetUnitPrice, "the gross price is converted to net");
        Assert.AreEqual(1071m, loaded.GrandTotalAmount);
        var rewritten = _Save(loaded);
        Assert.AreEqual("900", _Value(rewritten, "//s:Totales/s:MntNeto"));
        Assert.AreEqual("171", _Value(rewritten, "//s:Totales/s:IVA"));
        Assert.AreEqual("1071", _Value(rewritten, "//s:Totales/s:MntTotal"));

        var creditNote = _CreateBase("79");
        creditNote.Type = InvoiceType.CreditNote;
        creditNote.BusinessProcess = "39";
        creditNote.AddTradeLineItem("Producto", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditNote), "a boleta is no credit note");
    } // !TestBoletaExentaAndGrossAmounts()


    private static InvoiceDescriptor _CreateBase(string folio)
    {
        var desc = InvoiceDescriptor.CreateInvoice(folio, new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.CLP);
        desc.SetSeller("Empresa Demo SpA", null, "Santiago", "Av. Providencia 1234", CountryCodes.CL);
        desc.Seller.AddressLine3 = "Providencia";
        desc.Seller.Description = "Venta de artículos de oficina";
        desc.SellerActivityCode = "479100, 620200";
        desc.AddSellerTaxRegistration("76.086.428-5", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Cliente Ejemplo Ltda.", null, "Santiago", "Moneda 970", CountryCodes.CL);
        desc.Buyer.Description = "Comercio";
        desc.AddBuyerTaxRegistration("81675600-6", TaxRegistrationSchemeID.FC);
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("1234");
        var line = desc.AddTradeLineItem("Silla ergonómica", netUnitPrice: 89990m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, sellerAssignedID: "SIL-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.CLP, 179980m, 9980m, null, "Descuento");
        desc.AddTradeLineItem("Libro", netUnitPrice: 15000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeAllowance(170000m, CurrencyCodes.CLP, 5000m, "Descuento global", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms("30 días", new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.OrderNo = "OC-55";
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SiiDte);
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
} // !SiiDteTests
