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
/// Tests for the electronic vouchers (comprobantes electrónicos) of the Ecuadorian SRI
/// </summary>
[TestClass]
public class SriEcuadorTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("factura", doc.DocumentElement!.LocalName);
        Assert.AreEqual("comprobante", _Value(doc, "/factura/@id"));
        Assert.AreEqual("1.1.0", _Value(doc, "/factura/@version"));
        Assert.AreEqual("1", _Value(doc, "//infoTributaria/ambiente"), "test environment");
        Assert.AreEqual("1790012345001", _Value(doc, "//infoTributaria/ruc"));
        Assert.AreEqual("1112202601179001234500110010010000001230000012319", _Value(doc, "//infoTributaria/claveAcceso"));
        Assert.AreEqual("01", _Value(doc, "//infoTributaria/codDoc"));
        Assert.AreEqual("001", _Value(doc, "//infoTributaria/estab"));
        Assert.AreEqual("001", _Value(doc, "//infoTributaria/ptoEmi"));
        Assert.AreEqual("000000123", _Value(doc, "//infoTributaria/secuencial"));
        Assert.AreEqual("11/12/2026", _Value(doc, "//infoFactura/fechaEmision"));
        Assert.AreEqual("04", _Value(doc, "//infoFactura/tipoIdentificacionComprador"), "RUC");
        Assert.AreEqual("0990012345001", _Value(doc, "//infoFactura/identificacionComprador"));

        // 2 × 850 less 50 at 15 %, 3 × 25.50 at 0 %
        Assert.AreEqual("LAP-1", _Value(doc, "//detalle[1]/codigoPrincipal"));
        Assert.AreEqual("50.00", _Value(doc, "//detalle[1]/descuento"));
        Assert.AreEqual("1650.00", _Value(doc, "//detalle[1]/precioTotalSinImpuesto"));
        Assert.AreEqual("4", _Value(doc, "//detalle[1]/impuestos/impuesto/codigoPorcentaje"), "15 %");
        Assert.AreEqual("247.50", _Value(doc, "//detalle[1]/impuestos/impuesto/valor"));
        Assert.AreEqual("0", _Value(doc, "//detalle[2]/impuestos/impuesto/codigoPorcentaje"));
        Assert.AreEqual("Edición 2026", _Value(doc, "//detalle[2]/detallesAdicionales/detAdicional/@valor"));

        Assert.AreEqual("1726.50", _Value(doc, "//infoFactura/totalSinImpuestos"));
        Assert.AreEqual("50.00", _Value(doc, "//infoFactura/totalDescuento"));
        Assert.AreEqual(2, doc.SelectNodes("//totalConImpuestos/totalImpuesto")!.Count);
        Assert.AreEqual("1974.00", _Value(doc, "//infoFactura/importeTotal"));
        Assert.AreEqual("DOLAR", _Value(doc, "//infoFactura/moneda"));
        Assert.AreEqual("20", _Value(doc, "//pagos/pago/formaPago"), "with the financial system");
        Assert.AreEqual("30", _Value(doc, "//pagos/pago/plazo"));
        Assert.AreEqual("compras@example.ec", _Value(doc, "//infoAdicional/campoAdicional[@nombre='Email']"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual("001-001-000000123", loaded.InvoiceNo);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.IsTrue(loaded.TestEnvironment);
        Assert.AreEqual("1112202601179001234500110010010000001230000012319", loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("1790012345001", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("0990012345001", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual("compras@example.ec", loaded.BuyerContact.EmailAddress);
        Assert.AreEqual(TaxCategoryCodes.S, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(15m, loaded.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(247.5m, loaded.TaxTotalAmount);
        Assert.AreEqual(1974m, loaded.GrandTotalAmount);

        var again = _Save(loaded);
        Assert.AreEqual(doc.OuterXml, again.OuterXml, "the voucher is written again unchanged");
    } // !TestRoundTrip()


    [TestMethod]
    public void TestCreditNoteDebitNoteAndFinalConsumer()
    {
        var credit = _CreateBase("001-001-77");
        credit.Type = InvoiceType.CreditNote;
        credit.AddInvoiceReferencedDocument("001-001-123", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        credit.AddNote("Devolución");
        credit.AddTradeLineItem("Laptop", netUnitPrice: 825m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m, sellerAssignedID: "LAP-1");
        var doc = _Save(credit);
        Assert.AreEqual("notaCredito", doc.DocumentElement!.LocalName);
        Assert.AreEqual("04", _Value(doc, "//infoTributaria/codDoc"));
        Assert.AreEqual("01", _Value(doc, "//infoNotaCredito/codDocModificado"));
        Assert.AreEqual("001-001-000000123", _Value(doc, "//infoNotaCredito/numDocModificado"));
        Assert.AreEqual("11/12/2026", _Value(doc, "//infoNotaCredito/fechaEmisionDocSustento"));
        Assert.AreEqual("948.75", _Value(doc, "//infoNotaCredito/valorModificacion"));
        Assert.AreEqual("Devolución", _Value(doc, "//infoNotaCredito/motivo"));
        Assert.AreEqual("LAP-1", _Value(doc, "//detalle/codigoInterno"));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("001-001-000000123", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual("Devolución", loaded.Notes[0].Content);

        var debit = _CreateBase("001-001-78");
        debit.Type = InvoiceType.DebitNote;
        debit.AddInvoiceReferencedDocument("001-001-123", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        debit.AddTradeLineItem("Intereses por mora", netUnitPrice: 40m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);
        doc = _Save(debit);
        Assert.AreEqual("notaDebito", doc.DocumentElement!.LocalName);
        Assert.AreEqual("1.0.0", _Value(doc, "/notaDebito/@version"));
        Assert.AreEqual("Intereses por mora", _Value(doc, "//motivos/motivo/razon"));
        Assert.AreEqual("40.00", _Value(doc, "//motivos/motivo/valor"));
        Assert.AreEqual("46.00", _Value(doc, "//infoNotaDebito/valorTotal"));
        Assert.AreEqual(46m, _Load(doc).GrandTotalAmount);

        var consumer = _CreateBase("002-010-5");
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        consumer.TestEnvironment = false;
        consumer.UniversallyUniqueIdentifier = "87654321";
        consumer.AddTradeLineItem("Café", netUnitPrice: 2.5m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);
        consumer.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        doc = _Save(consumer);
        Assert.AreEqual("07", _Value(doc, "//infoFactura/tipoIdentificacionComprador"));
        Assert.AreEqual("9999999999999", _Value(doc, "//infoFactura/identificacionComprador"));
        Assert.AreEqual("CONSUMIDOR FINAL", _Value(doc, "//infoFactura/razonSocialComprador"));
        Assert.AreEqual("01", _Value(doc, "//pagos/pago/formaPago"));
        var key = _Value(doc, "//infoTributaria/claveAcceso")!;
        Assert.AreEqual("2", key.Substring(23, 1), "production environment");
        Assert.AreEqual("87654321", key.Substring(39, 8), "the given numeric code");
    } // !TestCreditNoteDebitNoteAndFinalConsumer()


    [TestMethod]
    public void TestReadsAnAuthorization()
    {
        var voucher = _Save(_CreateInvoice()).OuterXml;
        var authorization = new XmlDocument();
        var root = authorization.AppendChild(authorization.CreateElement("autorizacion"))!;
        root.AppendChild(authorization.CreateElement("estado"))!.InnerText = "AUTORIZADO";
        root.AppendChild(authorization.CreateElement("comprobante"))!.AppendChild(authorization.CreateCDataSection(voucher));

        var loaded = _Load(authorization);
        Assert.AreEqual("001-001-000000123", loaded.InvoiceNo);
        Assert.AreEqual(1974m, loaded.GrandTotalAmount);

        // also as escaped text
        authorization.SelectSingleNode("//comprobante")!.InnerText = voucher;
        Assert.AreEqual("001-001-000000123", _Load(authorization).InvoiceNo);
    } // !TestReadsAnAuthorization()


    [TestMethod]
    public void TestRejectsWhatTheSriDoesNotAccept()
    {
        var plainNumber = _CreateInvoice();
        plainNumber.InvoiceNo = "123";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(plainNumber), "establecimiento and punto de emisión are needed");

        var euros = _CreateInvoice();
        euros.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(euros));

        var withoutRuc = _CreateInvoice();
        withoutRuc.SellerTaxRegistration.Clear();
        withoutRuc.AddSellerTaxRegistration("1790012345", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutRuc), "a RUC ends in 001");

        var badKey = _CreateInvoice();
        badKey.UniversallyUniqueIdentifier = "1112202601179001234500110010010000001230000012318";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(badKey), "wrong check digit");

        var otherRate = _CreateBase("001-001-9");
        otherRate.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var documentDiscount = _CreateInvoice();
        documentDiscount.AddTradeAllowance(100m, CurrencyCodes.USD, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 15m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentDiscount));

        var creditWithoutReference = _CreateBase("001-001-10");
        creditWithoutReference.Type = InvoiceType.CreditNote;
        creditWithoutReference.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));
    } // !TestRejectsWhatTheSriDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.USD);
        desc.SetSeller("Comercial Andina S.A.", null, "Quito", "Av. Amazonas N34-120", CountryCodes.EC);
        desc.AddSellerTaxRegistration("1790012345001", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Distribuidora del Pacífico Cía. Ltda.", null, "Guayaquil", "Av. 9 de Octubre 100", CountryCodes.EC);
        desc.AddBuyerTaxRegistration("0990012345001", TaxRegistrationSchemeID.FC);
        desc.TestEnvironment = true;
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("001-001-123");
        var line = desc.AddTradeLineItem("Laptop", netUnitPrice: 850m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m, sellerAssignedID: "LAP-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.USD, 1700m, 50m, null, "Descuento");
        desc.AddTradeLineItem("Libro técnico", netUnitPrice: 25.5m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m, description: "Edición 2026");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.BuyerContact = new Contact { EmailAddress = "compras@example.ec" };
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.SriEcuador);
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
        var node = doc.SelectSingleNode(xpath);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !SriEcuadorTests
