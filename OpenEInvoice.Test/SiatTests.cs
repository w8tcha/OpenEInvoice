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
/// Tests for the Bolivian SIAT factura compra-venta
/// </summary>
[TestClass]
public class SiatTests : TestBase
{
    [TestMethod]
    public void TestCufFollowsTheExampleOfTheSin()
    {
        // the example of the SIN: NIT 123456789, 2019-01-13 16:37:21.231, head office, electronic, online, invoice 1
        Assert.AreEqual("8727F63A15F8976591FDDE5B387C5D015A29E06A1", InvoiceDescriptorSiatWriter.CufCode("00001234567892019011316372123100001110100000000010000"));
    } // !TestCufFollowsTheExampleOfTheSin()


    [TestMethod]
    public void TestComputerizedInvoice()
    {
        var doc = _Save(_CreateInvoice(), _Settings(SiatModality.Computerized));

        Assert.AreEqual("facturaComputarizadaCompraVenta", doc.DocumentElement!.Name);
        Assert.AreEqual("1003579028", _Value(doc, "//cabecera/nitEmisor"));
        Assert.AreEqual("15", _Value(doc, "//cabecera/numeroFactura"));
        Assert.AreEqual("2026-12-01T16:03:48.000", _Value(doc, "//cabecera/fechaEmision"));
        Assert.IsTrue(_Value(doc, "//cabecera/cuf")!.EndsWith("A19E23EF34124CD", StringComparison.Ordinal), "the CUF ends with the control code");
        Assert.AreEqual("true", _Value(doc, "//cabecera/codigoPuntoVenta/@xsi:nil"), "every element is written, empty ones as nil");
        Assert.AreEqual("5", _Value(doc, "//cabecera/codigoTipoDocumentoIdentidad"), "NIT");
        Assert.AreEqual("5115889", _Value(doc, "//cabecera/numeroDocumento"));
        Assert.AreEqual("1", _Value(doc, "//cabecera/codigoMetodoPago"));
        Assert.AreEqual("1", _Value(doc, "//cabecera/codigoDocumentoSector"));

        // prices include the IVA of 13 %: 2 x 100.00 less 10.00, 56.50, less 1.13
        Assert.AreEqual("451010", _Value(doc, "//detalle[1]/actividadEconomica"));
        Assert.AreEqual("49111", _Value(doc, "//detalle[1]/codigoProductoSin"));
        Assert.AreEqual("57", _Value(doc, "//detalle[1]/unidadMedida"), "UNIDAD (BIENES)");
        Assert.AreEqual("58", _Value(doc, "//detalle[2]/unidadMedida"), "UNIDAD (SERVICIOS)");
        Assert.AreEqual("100.00", _Value(doc, "//detalle[1]/precioUnitario"));
        Assert.AreEqual("10.00", _Value(doc, "//detalle[1]/montoDescuento"));
        Assert.AreEqual("190.00", _Value(doc, "//detalle[1]/subTotal"));
        Assert.AreEqual("56.50", _Value(doc, "//detalle[2]/subTotal"));
        Assert.AreEqual("1.13", _Value(doc, "//cabecera/descuentoAdicional"));
        Assert.AreEqual("245.37", _Value(doc, "//cabecera/montoTotal"));
        Assert.AreEqual("245.37", _Value(doc, "//cabecera/montoTotalSujetoIva"));

        var loaded = _Load(doc);
        Assert.AreEqual(245.37m, loaded.GrandTotalAmount);
        Assert.AreEqual(28.23m, loaded.TaxTotalAmount, "13 % included in 245.37");
        Assert.AreEqual(100m, loaded.GetTradeLineItems()[0].NetUnitPriceIncludingVAT);
        Assert.AreEqual(doc.OuterXml, _Save(loaded, _Settings(SiatModality.Computerized)).OuterXml, "the invoice is written again unchanged");
    } // !TestComputerizedInvoice()


    [TestMethod]
    public void TestElectronicInvoiceAndChecks()
    {
        var doc = _Save(_CreateInvoice(), _Settings(SiatModality.Electronic));
        Assert.AreEqual("facturaElectronicaCompraVenta", doc.DocumentElement!.Name);

        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice(), new SiatSettings { Cufd = "X" }), "the settings are incomplete");
        var noCode = _CreateInvoice();
        noCode.GetTradeLineItems()[1].DesignatedProductClassifications.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noCode, _Settings(SiatModality.Computerized)), "the SIN product code is needed");
        var usd = _CreateInvoice();
        usd.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(usd, _Settings(SiatModality.Computerized)));
    } // !TestElectronicInvoiceAndChecks()


    private static SiatSettings _Settings(SiatModality modality) => new()
    {
        Cufd = "BQUE+QytqQUDBKVUFOSVRPQkxVRFZNVFVJBMDAwMDAwM",
        ControlCode = "A19E23EF34124CD",
        Legend = "Ley N° 453: Tienes derecho a recibir información sobre las características y contenidos de los servicios que utilices.",
        User = "pperez",
        Modality = modality
    };


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("15", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.BOB);
        desc.InvoiceIssueTime = "16:03:48";
        desc.SetSeller("Carlos Loza", null, "La Paz", "AV. JORGE LOPEZ #123", CountryCodes.BO);
        desc.AddSellerTaxRegistration("1003579028", TaxRegistrationSchemeID.FC);
        desc.SellerActivityCode = "451010";
        desc.SetBuyer("Mi razon social", null, "La Paz", null, CountryCodes.BO);
        desc.AddBuyerTaxRegistration("5115889", TaxRegistrationSchemeID.FC);
        var juice = desc.AddTradeLineItem("1", "JUGO DE NARANJA EN VASO", netUnitPrice: 88.495575m, unitCode: QuantityCodes.H87, billedQuantity: 2m,
            categoryCode: TaxCategoryCodes.S, taxPercent: 13m, sellerAssignedID: "JN-1");
        juice.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "49111");
        juice.NetUnitPriceIncludingVAT = 100m;
        juice.AddSpecifiedTradeAllowance(CurrencyCodes.BOB, 176.99m, 8.85m, "Descuento");
        var service = desc.AddTradeLineItem("2", "Servicio", netUnitPrice: 50m, unitCode: QuantityCodes.E48, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
        service.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "83141");
        desc.AddTradeAllowance(null, CurrencyCodes.BOB, 1m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 13m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc, SiatSettings settings)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Siat, InvoiceOptionsBuilder.Create().UseSiat(settings).Build());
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
        ns.AddNamespace("xsi", "http://www.w3.org/2001/XMLSchema-instance");
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !SiatTests
