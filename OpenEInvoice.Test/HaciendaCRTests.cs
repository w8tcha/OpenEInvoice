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
/// Tests for the electronic vouchers of the Costa Rican Ministerio de Hacienda (version 4.4)
/// </summary>
[TestClass]
public class HaciendaCRTests : TestBase
{
    private const string _Fe = "https://cdn.comprobanteselectronicos.go.cr/xml-schemas/v4.4/facturaElectronica";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("FacturaElectronica", doc.DocumentElement!.LocalName);
        Assert.AreEqual(_Fe, doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("50611122600310123456700100001010000000123100000123", _Value(doc, "/h:FacturaElectronica/h:Clave"));
        Assert.AreEqual("00100001010000000123", _Value(doc, "/h:FacturaElectronica/h:NumeroConsecutivo"));
        Assert.AreEqual("3101234567", _Value(doc, "/h:FacturaElectronica/h:ProveedorSistemas"), "the issuer's own software by default");
        Assert.AreEqual("620100", _Value(doc, "/h:FacturaElectronica/h:CodigoActividadEmisor"));
        Assert.AreEqual("2026-12-11T10:30:00-06:00", _Value(doc, "/h:FacturaElectronica/h:FechaEmision"));
        Assert.AreEqual("02", _Value(doc, "//h:Emisor/h:Identificacion/h:Tipo"), "cédula jurídica");
        Assert.AreEqual("1", _Value(doc, "//h:Emisor/h:Ubicacion/h:Provincia"));
        Assert.AreEqual("01", _Value(doc, "//h:Emisor/h:Ubicacion/h:Canton"));
        Assert.AreEqual("01", _Value(doc, "//h:Emisor/h:Ubicacion/h:Distrito"));
        Assert.AreEqual("facturas@demo.cr", _Value(doc, "//h:Emisor/h:CorreoElectronico"));
        Assert.AreEqual("3109876543", _Value(doc, "//h:Receptor/h:Identificacion/h:Numero"));
        Assert.AreEqual("02", _Value(doc, "/h:FacturaElectronica/h:CondicionVenta"), "credit");
        Assert.AreEqual("30", _Value(doc, "/h:FacturaElectronica/h:PlazoCredito"));

        // 2 h × 50000 less 10000 at 13 %, 5 × 1200 at 1 %, 1 × 8000 exempt, 5000 other charges
        const string first = "//h:LineaDetalle[1]";
        Assert.AreEqual("8314100000100", _Value(doc, first + "/h:CodigoCABYS"));
        Assert.AreEqual("h", _Value(doc, first + "/h:UnidadMedida"));
        Assert.AreEqual("100000.00", _Value(doc, first + "/h:MontoTotal"));
        Assert.AreEqual("10000.00", _Value(doc, first + "/h:Descuento/h:MontoDescuento"));
        Assert.AreEqual("Descuento comercial", _Value(doc, first + "/h:Descuento/h:NaturalezaDescuento"));
        Assert.AreEqual("90000.00", _Value(doc, first + "/h:SubTotal"));
        Assert.AreEqual("08", _Value(doc, first + "/h:Impuesto/h:CodigoTarifaIVA"));
        Assert.AreEqual("11700.00", _Value(doc, first + "/h:Impuesto/h:Monto"));
        Assert.AreEqual("101700.00", _Value(doc, first + "/h:MontoTotalLinea"));
        Assert.AreEqual("02", _Value(doc, "//h:LineaDetalle[2]/h:Impuesto/h:CodigoTarifaIVA"), "1 %");
        Assert.AreEqual("10", _Value(doc, "//h:LineaDetalle[3]/h:Impuesto/h:CodigoTarifaIVA"), "exempt");
        Assert.AreEqual("5000.00", _Value(doc, "//h:OtrosCargos/h:MontoCargo"));

        const string summary = "//h:ResumenFactura";
        Assert.AreEqual("CRC", _Value(doc, summary + "/h:CodigoTipoMoneda/h:CodigoMoneda"));
        Assert.AreEqual("100000.00", _Value(doc, summary + "/h:TotalServGravados"));
        Assert.AreEqual("6000.00", _Value(doc, summary + "/h:TotalMercanciasGravadas"));
        Assert.AreEqual("8000.00", _Value(doc, summary + "/h:TotalMercanciasExentas"));
        Assert.AreEqual("114000.00", _Value(doc, summary + "/h:TotalVenta"));
        Assert.AreEqual("10000.00", _Value(doc, summary + "/h:TotalDescuentos"));
        Assert.AreEqual("104000.00", _Value(doc, summary + "/h:TotalVentaNeta"));
        Assert.AreEqual("11760.00", _Value(doc, summary + "/h:TotalImpuesto"));
        Assert.AreEqual("5000.00", _Value(doc, summary + "/h:TotalOtrosCargos"));
        Assert.AreEqual("04", _Value(doc, summary + "/h:MedioPago/h:TipoMedioPago"), "transfer");
        Assert.AreEqual("120760.00", _Value(doc, summary + "/h:TotalComprobante"));
        Assert.AreEqual("Gracias por su compra", _Value(doc, "//h:Otros/h:OtroTexto"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual("00100001010000000123", loaded.InvoiceNo);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual(CurrencyCodes.CRC, loaded.Currency);
        Assert.AreEqual(new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("10101", loaded.Seller.Postcode);
        Assert.AreEqual("620100", loaded.SellerActivityCode);
        Assert.AreEqual("8314100000100", loaded.GetTradeLineItems()[0].GetDesignatedProductClassifications()[0].ClassCode);
        Assert.AreEqual(QuantityCodes.HUR, loaded.GetTradeLineItems()[0].UnitCode);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(5000m, loaded.GetTradeCharges()[0].ActualAmount);
        Assert.AreEqual(11760m, loaded.TaxTotalAmount);
        Assert.AreEqual(120760m, loaded.GrandTotalAmount);

        var again = _Save(loaded);
        Assert.AreEqual(doc.OuterXml, again.OuterXml, "the voucher is written again unchanged");
    } // !TestRoundTrip()


    [TestMethod]
    public void TestTicketCreditNoteAndForeignCurrency()
    {
        var ticket = _CreateBase("001-00002-7");
        ticket.Buyer = null;
        ticket.BuyerTaxRegistration.Clear();
        _AddItem(ticket, "Café", 1500m, 1m, QuantityCodes.C62, TaxCategoryCodes.S, 13m);
        ticket.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        var doc = _Save(ticket);
        Assert.AreEqual("TiqueteElectronico", doc.DocumentElement!.LocalName, "without identified receiver");
        Assert.AreEqual("00100002040000000007", _Value(doc, "/*/*[local-name()='NumeroConsecutivo']"));
        Assert.IsNull(doc.SelectSingleNode("//*[local-name()='Receptor']"));
        Assert.AreEqual("1695.00", doc.SelectSingleNode("//*[local-name()='TotalComprobante']")!.InnerText);
        Assert.AreEqual("04", _Load(doc).BusinessProcess);

        var credit = _CreateBase("001-00001-55");
        credit.Type = InvoiceType.CreditNote;
        credit.AddInvoiceReferencedDocument("50611122600310123456700100001010000000123100000123", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        credit.AddNote("Devolución parcial");
        credit.CreditNoteReasonCode = "06";
        _AddItem(credit, "Consultoría en TI", 50000m, 1m, QuantityCodes.HUR, TaxCategoryCodes.S, 13m);
        doc = _Save(credit);
        Assert.AreEqual("NotaCreditoElectronica", doc.DocumentElement!.LocalName);
        Assert.AreEqual("00100001030000000055", doc.SelectSingleNode("//*[local-name()='NumeroConsecutivo']")!.InnerText);
        var reference = doc.SelectSingleNode("//*[local-name()='InformacionReferencia']")!;
        Assert.AreEqual("01", reference.SelectSingleNode("*[local-name()='TipoDocIR']")!.InnerText, "refers to a factura, from the key");
        Assert.AreEqual("06", reference.SelectSingleNode("*[local-name()='Codigo']")!.InnerText, "return of goods");
        Assert.AreEqual("Devolución parcial", reference.SelectSingleNode("*[local-name()='Razon']")!.InnerText);
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("06", loaded.CreditNoteReasonCode);
        Assert.AreEqual(56500m, loaded.GrandTotalAmount);

        var dollars = _CreateBase("001-00001-124");
        dollars.Currency = CurrencyCodes.USD;
        dollars.TaxExchangeRate = 505.12m;
        _AddItem(dollars, "Licencia", 100m, 1m, QuantityCodes.E48, TaxCategoryCodes.S, 13m);
        doc = _Save(dollars);
        Assert.AreEqual("USD", _Value(doc, "//h:CodigoTipoMoneda/h:CodigoMoneda"));
        Assert.AreEqual("505.12", _Value(doc, "//h:CodigoTipoMoneda/h:TipoCambio"));
        Assert.AreEqual("Sp", _Value(doc, "//h:LineaDetalle/h:UnidadMedida"));
        Assert.AreEqual("100.00", _Value(doc, "//h:ResumenFactura/h:TotalServGravados"));
    } // !TestTicketCreditNoteAndForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatHaciendaDoesNotAccept()
    {
        var withoutCabys = _CreateBase("001-00001-9");
        withoutCabys.AddTradeLineItem("Producto", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutCabys), "the CABYS code is required");

        var withoutLocation = _CreateInvoice();
        withoutLocation.Seller.Postcode = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutLocation));

        var withoutEmail = _CreateInvoice();
        withoutEmail.SellerContact = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutEmail));

        var otherRate = _CreateBase("001-00001-10");
        _AddItem(otherRate, "Producto", 100m, 1m, QuantityCodes.C62, TaxCategoryCodes.S, 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var dollarsWithoutRate = _CreateInvoice();
        dollarsWithoutRate.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(dollarsWithoutRate));

        var forcedInvoice = _CreateBase("001-00001-11");
        forcedInvoice.Buyer = null;
        forcedInvoice.BuyerTaxRegistration.Clear();
        forcedInvoice.BusinessProcess = "01";
        _AddItem(forcedInvoice, "Producto", 100m, 1m, QuantityCodes.C62, TaxCategoryCodes.S, 13m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(forcedInvoice), "a factura needs a receiver");

        var creditWithoutReference = _CreateBase("001-00001-12");
        creditWithoutReference.Type = InvoiceType.CreditNote;
        _AddItem(creditWithoutReference, "Producto", 100m, 1m, QuantityCodes.C62, TaxCategoryCodes.S, 13m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));

        var documentDiscount = _CreateInvoice();
        documentDiscount.AddTradeAllowance(1000m, CurrencyCodes.CRC, 100m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 13m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentDiscount));
    } // !TestRejectsWhatHaciendaDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.CRC);
        desc.SetSeller("Empresa Demo S.A.", "10101", "San José", "100 m norte del parque central", CountryCodes.CR);
        desc.AddSellerTaxRegistration("3101234567", TaxRegistrationSchemeID.FC);
        desc.SellerContact = new Contact { EmailAddress = "facturas@demo.cr" };
        desc.SellerActivityCode = "620100";
        desc.SetBuyer("Cliente Ejemplo S.R.L.", "40101", "Heredia", "Avenida 2, calle 5", CountryCodes.CR);
        desc.AddBuyerTaxRegistration("3109876543", TaxRegistrationSchemeID.FC);
        return desc;
    } // !_CreateBase()


    private static TradeLineItem _AddItem(InvoiceDescriptor desc, string name, decimal price, decimal quantity, QuantityCodes unit, TaxCategoryCodes category, decimal percent, string cabys = "8314100000100")
    {
        var line = desc.AddTradeLineItem(name, netUnitPrice: price, unitCode: unit, billedQuantity: quantity, categoryCode: category, taxPercent: percent);
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, cabys, "CABYS");
        return line;
    } // !_AddItem()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("001-00001-123");
        var line = _AddItem(desc, "Consultoría en TI", 50000m, 2m, QuantityCodes.HUR, TaxCategoryCodes.S, 13m);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.CRC, 100000m, 10000m, null, "Descuento comercial");
        _AddItem(desc, "Arroz 1 kg", 1200m, 5m, QuantityCodes.C62, TaxCategoryCodes.S, 1m, "2316100000000");
        _AddItem(desc, "Libro", 8000m, 1m, QuantityCodes.C62, TaxCategoryCodes.E, 0m, "3221100000000");
        desc.AddTradeCharge(null, CurrencyCodes.CRC, 5000m, "Servicio de entrega", TaxTypes.VAT, TaxCategoryCodes.O, 0m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.AddNote("Gracias por su compra");
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.HaciendaCR);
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
        ns.AddNamespace("h", doc.DocumentElement!.NamespaceURI);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !HaciendaCRTests
