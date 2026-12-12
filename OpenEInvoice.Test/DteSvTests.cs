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
using System.Text.Json;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Documento Tributario Electrónico (DTE) of El Salvador (JSON)
/// </summary>
[TestClass]
public class DteSvTests : TestBase
{
    [TestMethod]
    public void TestFacturaIncludesIva()
    {
        var desc = _CreateInvoice();
        desc.BuyerTaxRegistration.Clear();
        desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "012345678"), RegistrationTypeCode = "13" };
        var options = InvoiceOptionsBuilder.Create().UseDteSv(new DteSvSettings { Environment = "01", Establishment = "S002", PointOfSale = "P003", EstablishmentCode = "0002" }).Build();

        using var json = JsonDocument.Parse(_Text(desc, options));
        var root = json.RootElement;
        var identification = root.GetProperty("identificacion");

        Assert.AreEqual(2, identification.GetProperty("version").GetInt32());
        Assert.AreEqual("01", identification.GetProperty("tipoDte").GetString());
        Assert.AreEqual("01", identification.GetProperty("ambiente").GetString());
        Assert.AreEqual("DTE-01-S002P003-000000000011178", identification.GetProperty("numeroControl").GetString());
        Assert.AreEqual("4B166DBE-D99D-5091-ABDD-95B83330ED3A", identification.GetProperty("codigoGeneracion").GetString());
        Assert.AreEqual("2026-12-10", identification.GetProperty("fecEmi").GetString());
        Assert.AreEqual("18:30:50", identification.GetProperty("horEmi").GetString());
        Assert.AreEqual(JsonValueKind.Null, identification.GetProperty("tipoContingencia").ValueKind);
        Assert.AreEqual("0002", root.GetProperty("emisor").GetProperty("codEstable").GetString());
        Assert.AreEqual("14", root.GetProperty("emisor").GetProperty("direccion").GetProperty("distrito").GetString());
        Assert.AreEqual("13", root.GetProperty("receptor").GetProperty("tipoDocumento").GetString());
        Assert.AreEqual("012345678", root.GetProperty("receptor").GetProperty("numDocumento").GetString());

        // the price and the taxed sale of a factura include IVA
        var first = root.GetProperty("cuerpoDocumento")[0];
        Assert.AreEqual(565m, first.GetProperty("precioUni").GetDecimal());
        Assert.AreEqual(22.6m, first.GetProperty("montoDescu").GetDecimal());
        Assert.AreEqual(1107.4m, first.GetProperty("ventaGravada").GetDecimal());
        Assert.AreEqual(127.4m, first.GetProperty("ivaItem").GetDecimal());
        Assert.AreEqual(59, first.GetProperty("uniMedida").GetInt32());
        Assert.AreEqual(JsonValueKind.Null, first.GetProperty("tributos").ValueKind);
        Assert.AreEqual(46.5m, root.GetProperty("cuerpoDocumento")[1].GetProperty("ventaExenta").GetDecimal());

        var summary = root.GetProperty("resumen");
        Assert.AreEqual(1175.2m, summary.GetProperty("totalGravada").GetDecimal());
        Assert.AreEqual(135.2m, summary.GetProperty("totalIva").GetDecimal());
        Assert.AreEqual(1221.7m, summary.GetProperty("montoTotalOperacion").GetDecimal());
        Assert.AreEqual(0.6m, summary.GetProperty("ivaRete").GetDecimal());
        Assert.AreEqual(1221.1m, summary.GetProperty("totalPagar").GetDecimal());
        Assert.AreEqual("Entrega en tienda", summary.GetProperty("observaciones").GetString());
    } // !TestFacturaIncludesIva()


    [TestMethod]
    public void TestCreditoFiscalReadAndWriteAgain()
    {
        var first = _Text(_CreateInvoice());
        using (var json = JsonDocument.Parse(first))
        {
            var root = json.RootElement;
            Assert.AreEqual("03", root.GetProperty("identificacion").GetProperty("tipoDte").GetString());
            Assert.AreEqual(4, root.GetProperty("identificacion").GetProperty("version").GetInt32());
            Assert.AreEqual("051754733", root.GetProperty("receptor").GetProperty("nit").GetString());
            Assert.AreEqual("123456", root.GetProperty("receptor").GetProperty("nrc").GetString());
            var first0 = root.GetProperty("cuerpoDocumento")[0];
            Assert.AreEqual(500m, first0.GetProperty("precioUni").GetDecimal());
            Assert.AreEqual(980m, first0.GetProperty("ventaGravada").GetDecimal());
            Assert.AreEqual("20", first0.GetProperty("tributos")[0].GetString());
            var tax = root.GetProperty("resumen").GetProperty("tributos")[0];
            Assert.AreEqual("20", tax.GetProperty("codigo").GetString());
            Assert.AreEqual(135.2m, tax.GetProperty("valor").GetDecimal());
            Assert.AreEqual(1221.7m, root.GetProperty("resumen").GetProperty("montoTotalOperacion").GetDecimal());
            Assert.IsFalse(root.GetProperty("resumen").TryGetProperty("totalIva", out _));
        }

        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(first)));

        Assert.AreEqual(InvoiceType.Invoice, read.Type);
        Assert.AreEqual("DTE-03-M001P001-000000000011178", read.InvoiceNo);
        Assert.AreEqual("47411", read.SellerActivityCode);
        Assert.AreEqual("10005", read.BuyerActivityCode);
        Assert.AreEqual("19", read.Buyer.DistrictCode);
        Assert.AreEqual(1086.5m, read.LineTotalAmount);
        Assert.AreEqual(135.2m, read.TaxTotalAmount);
        Assert.AreEqual(1221.1m, read.DuePayableAmount);
        Assert.AreEqual(2, read.Taxes.Count, "13 % and exempt");
        Assert.AreEqual(500m, read.GetTradeLineItems()[0].NetUnitPrice);

        Assert.AreEqual(first, _Text(read), "reading and writing again gives the same document");
    } // !TestCreditoFiscalReadAndWriteAgain()


    [TestMethod]
    public void TestCreditNote()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("A1B2C3D4-0000-1111-2222-333344445555", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var text = _Text(desc);
        using var json = JsonDocument.Parse(text);
        var root = json.RootElement;

        Assert.AreEqual("05", root.GetProperty("identificacion").GetProperty("tipoDte").GetString());
        Assert.AreEqual("DTE-05-M001P001-000000000011178", root.GetProperty("identificacion").GetProperty("numeroControl").GetString());
        var related = root.GetProperty("documentoRelacionado")[0];
        Assert.AreEqual("03", related.GetProperty("tipoDocumento").GetString());
        Assert.AreEqual("A1B2C3D4-0000-1111-2222-333344445555", related.GetProperty("numeroDocumento").GetString());
        Assert.AreEqual("2026-12-01", related.GetProperty("fechaEmision").GetString());
        Assert.AreEqual("36", root.GetProperty("receptor").GetProperty("tipoDocumento").GetString());
        var line = root.GetProperty("cuerpoDocumento")[2];
        Assert.AreEqual("A1B2C3D4-0000-1111-2222-333344445555", line.GetProperty("numeroDocumento").GetString());
        Assert.AreEqual(0.6m, line.GetProperty("ivaRete").GetDecimal());
        Assert.AreEqual(7.8m, line.GetProperty("totalIva").GetDecimal());
        Assert.IsFalse(root.TryGetProperty("otrosDocumentos", out _));
        Assert.IsFalse(root.GetProperty("emisor").TryGetProperty("codEstable", out _));

        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), read.GetInvoiceReferencedDocuments()[0].IssueDateTime);
        Assert.AreEqual(text, _Text(read));
    } // !TestCreditNote()


    [TestMethod]
    public void TestRejects()
    {
        var noUuid = _CreateInvoice();
        noUuid.UniversallyUniqueIdentifier = null;
        _AssertRejected(noUuid, "UUID");

        var badNumber = _CreateInvoice();
        badNumber.InvoiceNo = "INV-1";
        _AssertRejected(badNumber, "control number");

        var noDistrict = _CreateInvoice();
        noDistrict.Seller.DistrictCode = null;
        _AssertRejected(noDistrict, "district");

        var noActivity = _CreateInvoice();
        noActivity.SellerActivityDescription = null;
        _AssertRejected(noActivity, "economic activity");

        var euro = _CreateInvoice();
        euro.Currency = CurrencyCodes.EUR;
        _AssertRejected(euro, "USD");

        var rate = _CreateInvoice();
        rate.GetTradeLineItems()[0].TaxPercent = 10m;
        _AssertRejected(rate, "13 %");

        var note = _CreateInvoice();
        note.Type = InvoiceType.DebitNote;
        _AssertRejected(note, "corrects");
    } // !TestRejects()


    private static void _AssertRejected(InvoiceDescriptor desc, string expected)
    {
        using var stream = new MemoryStream();
        var exception = Assert.ThrowsExactly<MissingDataException>(() => desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.DteSv));
        StringAssert.Contains(exception.Message, expected);
    } // !_AssertRejected()


    /// <summary>
    /// A comprobante de crédito fiscal: a buyer with NRC, a taxed line with discount, an exempt line and a taxed service with IVA withheld
    /// </summary>
    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("11178", new DateTime(2026, 12, 10, 18, 30, 50, DateTimeKind.Unspecified), CurrencyCodes.USD);
        desc.UniversallyUniqueIdentifier = "4b166dbe-d99d-5091-abdd-95b83330ed3a";
        desc.Seller = new Party { Name = "COMERCIAL EJEMPLO S.A. DE C.V.", CountrySubdivisionName = "06", CityCode = "20", DistrictCode = "14", Street = "Calle Arce 1234", Country = CountryCodes.SV };
        desc.SellerContact = new Contact { PhoneNo = "22223333", EmailAddress = "ventas@example.com" };
        desc.SellerActivityCode = "47411";
        desc.SellerActivityDescription = "Venta al por menor de computadoras";
        desc.AddSellerTaxRegistration("06142803901121", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("2676964", TaxRegistrationSchemeID.VA);
        desc.Buyer = new Party { Name = "CLIENTE EJEMPLO", CountrySubdivisionName = "08", CityCode = "12", DistrictCode = "19", Street = "Lotificacion El Floral" };
        desc.BuyerContact = new Contact { PhoneNo = "60004443", EmailAddress = "cliente@example.com" };
        desc.BuyerActivityCode = "10005";
        desc.BuyerActivityDescription = "Otros servicios";
        desc.AddBuyerTaxRegistration("051754733", TaxRegistrationSchemeID.FC);
        desc.AddBuyerTaxRegistration("123456", TaxRegistrationSchemeID.VA);
        desc.AddNote("Entrega en tienda");
        var computer = desc.AddTradeLineItem("Computadora portatil", 500m, QuantityCodes.H87, billedQuantity: 2m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 13m, sellerAssignedID: "PC-1");
        computer.AddSpecifiedTradeAllowance(CurrencyCodes.USD, null, 20m, null, "Descuento");
        desc.AddTradeLineItem("Libro de texto", 15.5m, QuantityCodes.H87, billedQuantity: 3m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        var service = desc.AddTradeLineItem("Servicio de instalacion", 40m, QuantityCodes.HUR, billedQuantity: 1.5m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
        service.AddApplicableProductCharacteristic("tipoItem", "2");
        service.AdditionalTaxes.Add(new TradeLineItemTax { Withheld = true, Percent = 1m });
        return desc;
    } // !_CreateInvoice()


    private static string _Text(InvoiceDescriptor desc, InvoiceFormatOptions? options = null)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.DteSv, options);
        return Encoding.UTF8.GetString(stream.ToArray());
    } // !_Text()
} // !DteSvTests
