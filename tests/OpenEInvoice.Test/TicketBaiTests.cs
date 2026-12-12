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
/// Tests for the TicketBAI invoice of the Basque provinces
/// </summary>
[TestClass]
public class TicketBaiTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice("TB-2026/1", InvoiceType.Invoice), _Settings());

        Assert.AreEqual("TicketBai", doc.DocumentElement!.LocalName);
        Assert.AreEqual("urn:ticketbai:emision", doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("1.2", _Value(doc, "/*/Cabecera/IDVersionTBAI"));
        Assert.AreEqual("B95000000", _Value(doc, "//Emisor/NIF"), "the NIF without the country prefix");
        Assert.AreEqual("A20000000", _Value(doc, "//IDDestinatario/NIF"));
        Assert.AreEqual("Calle Mayor 2, Donostia", _Value(doc, "//IDDestinatario/Direccion"));
        Assert.AreEqual("TB-2026", _Value(doc, "//CabeceraFactura/SerieFactura"), "series/number");
        Assert.AreEqual("1", _Value(doc, "//CabeceraFactura/NumFactura"));
        Assert.AreEqual("20-11-2026", _Value(doc, "//CabeceraFactura/FechaExpedicionFactura"));
        Assert.AreEqual("11:05:07", _Value(doc, "//CabeceraFactura/HoraExpedicionFactura"));
        Assert.AreEqual("N", _Value(doc, "//CabeceraFactura/FacturaSimplificada"));

        // the line total includes the VAT, as in the official examples
        Assert.AreEqual("3.00", _Value(doc, "//IDDetalleFactura[1]/Cantidad"));
        Assert.AreEqual("100.00", _Value(doc, "//IDDetalleFactura[1]/ImporteUnitario"));
        Assert.AreEqual("30.00", _Value(doc, "//IDDetalleFactura[1]/Descuento"));
        Assert.AreEqual("326.70", _Value(doc, "//IDDetalleFactura[1]/ImporteTotal"));
        Assert.AreEqual("50.00", _Value(doc, "//IDDetalleFactura[3]/ImporteTotal"), "exempt");
        Assert.AreEqual("418.30", _Value(doc, "//DatosFactura/ImporteTotalFactura"));
        Assert.AreEqual("01", _Value(doc, "//Claves/IDClave/ClaveRegimenIvaOpTrascendencia"));

        Assert.AreEqual("E1", _Value(doc, "//DesgloseFactura/Sujeta/Exenta/DetalleExenta/CausaExencion"));
        Assert.AreEqual("50.00", _Value(doc, "//DesgloseFactura/Sujeta/Exenta/DetalleExenta/BaseImponible"));
        Assert.AreEqual("S1", _Value(doc, "//DetalleNoExenta/TipoNoExenta"));
        Assert.AreEqual("270.00", _Value(doc, "//DetalleIVA[1]/BaseImponible"));
        Assert.AreEqual("21", _Value(doc, "//DetalleIVA[1]/TipoImpositivo"));
        Assert.AreEqual("56.70", _Value(doc, "//DetalleIVA[1]/CuotaImpuesto"));
        Assert.AreEqual("1.60", _Value(doc, "//DetalleIVA[2]/CuotaImpuesto"));

        Assert.IsNull(_Value(doc, "//HuellaTBAI/EncadenamientoFacturaAnterior/NumFacturaAnterior"), "first invoice");
        Assert.AreEqual("TBAIGIPRE00000000501", _Value(doc, "//HuellaTBAI/Software/LicenciaTBAI"));
        Assert.AreEqual("P2000000F", _Value(doc, "//HuellaTBAI/Software/EntidadDesarrolladora/NIF"));
        Assert.IsNull(_Value(doc, "//*[local-name()='Signature']"), "signed afterwards");
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestChainCreditNoteAndRoundTrip()
    {
        var settings = _Settings();
        settings.PreviousInvoice = new TicketBaiInvoiceReference { InvoiceNo = "TB-2026/1", InvoiceDate = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), SignatureValue = new string('Q', 140) };
        var doc = _Save(_CreateInvoice("TB-2026/2", InvoiceType.CreditNote), settings);

        Assert.AreEqual("TB-2026", _Value(doc, "//EncadenamientoFacturaAnterior/SerieFacturaAnterior"));
        Assert.AreEqual("1", _Value(doc, "//EncadenamientoFacturaAnterior/NumFacturaAnterior"));
        Assert.AreEqual(100, _Value(doc, "//EncadenamientoFacturaAnterior/SignatureValueFirmaFacturaAnterior")!.Length, "the first 100 characters");
        Assert.AreEqual("R1", _Value(doc, "//FacturaRectificativa/Codigo"));
        Assert.AreEqual("I", _Value(doc, "//FacturaRectificativa/Tipo"));
        Assert.AreEqual("1", _Value(doc, "//IDFacturaRectificadaSustituida/NumFactura"));
        Assert.AreEqual("-3.00", _Value(doc, "//IDDetalleFactura[1]/Cantidad"));
        Assert.AreEqual("-326.70", _Value(doc, "//IDDetalleFactura[1]/ImporteTotal"));
        Assert.AreEqual("-418.30", _Value(doc, "//DatosFactura/ImporteTotalFactura"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("TB-2026/2", loaded.InvoiceNo);
        Assert.AreEqual(418.30m, loaded.GrandTotalAmount);
        Assert.AreEqual(58.30m, loaded.TaxTotalAmount);
        Assert.AreEqual(21m, loaded.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual("TB-2026/1", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(doc.OuterXml, _Save(loaded, settings).OuterXml, "the invoice is written again unchanged");

        var simplified = _CreateInvoice("T1", InvoiceType.Invoice);
        simplified.Buyer = null;
        simplified.BuyerTaxRegistration.Clear();
        doc = _Save(simplified, _Settings());
        Assert.AreEqual("S", _Value(doc, "//CabeceraFactura/FacturaSimplificada"));
        Assert.IsNull(_Value(doc, "//CabeceraFactura/SerieFactura"));
        Assert.IsNull(_Value(doc, "//Destinatarios/IDDestinatario/NIF"));
    } // !TestChainCreditNoteAndRoundTrip()


    [TestMethod]
    public void TestForeignRecipientIsBrokenDownByOperation()
    {
        var invoice = _CreateInvoice("TB-2026/3", InvoiceType.Invoice);
        invoice.Buyer = new Party { Name = "Muster GmbH", City = "Berlin", Country = CountryCodes.DE };
        invoice.BuyerTaxRegistration.Clear();
        invoice.AddBuyerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        invoice.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.K;
        invoice.GetTradeLineItems()[1].TaxPercent = 0m;
        invoice.GetTradeLineItems()[2].TaxCategoryCode = TaxCategoryCodes.O;

        var doc = _Save(invoice, _Settings());
        Assert.AreEqual("02", _Value(doc, "//IDDestinatario/IDOtro/IDType"));
        Assert.AreEqual("DE123456789", _Value(doc, "//IDDestinatario/IDOtro/ID"));
        Assert.IsNull(_Value(doc, "//DesgloseFactura/Sujeta/NoExenta/DetalleNoExenta/TipoNoExenta"));
        Assert.AreEqual("270.00", _Value(doc, "//DesgloseTipoOperacion/PrestacionServicios/Sujeta/NoExenta/DetalleNoExenta/DesgloseIVA/DetalleIVA/BaseImponible"));
        Assert.AreEqual("RL", _Value(doc, "//DesgloseTipoOperacion/PrestacionServicios/NoSujeta/DetalleNoSujeta/Causa"), "not subject by the place of supply");
        Assert.AreEqual("E5", _Value(doc, "//DesgloseTipoOperacion/Entrega/Sujeta/Exenta/DetalleExenta/CausaExencion"), "intra-community supply of goods");
        Assert.AreEqual("40.00", _Value(doc, "//DesgloseTipoOperacion/Entrega/Sujeta/Exenta/DetalleExenta/BaseImponible"));

        var loaded = _Load(doc);
        Assert.AreEqual(TaxCategoryCodes.K, loaded.GetTradeLineItems()[1].TaxCategoryCode, "matched by its base");
        Assert.AreEqual(TaxCategoryCodes.O, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(doc.OuterXml, _Save(loaded, _Settings()).OuterXml);
    } // !TestForeignRecipientIsBrokenDownByOperation()


    [TestMethod]
    public void TestMissingDataIsRejected()
    {
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("1", InvoiceType.Invoice), null), "the settings are needed");

        var license = _Settings();
        license.License = new string('L', 21);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("1", InvoiceType.Invoice), license));

        var previous = _Settings();
        previous.PreviousInvoice = new TicketBaiInvoiceReference { InvoiceNo = "1", InvoiceDate = DateTime.Today };
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("2", InvoiceType.Invoice), previous), "the signature value of the previous invoice");

        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice(new string('9', 21), InvoiceType.Invoice), _Settings()), "number of up to 20 characters");

        var withoutNif = _CreateInvoice("1", InvoiceType.Invoice);
        withoutNif.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutNif, _Settings()));

        var cause = _CreateInvoice("1", InvoiceType.Invoice);
        cause.GetTradeLineItems()[2].TaxExemptionReason = "E7";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(cause, _Settings()), "E1 to E6 only");

        var surcharge = _CreateInvoice("1", InvoiceType.Invoice);
        surcharge.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.Z;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(surcharge, _Settings()));
    } // !TestMissingDataIsRejected()


    private static TicketBaiSettings _Settings() => new()
    {
        License = "TBAIGIPRE00000000501",
        DeveloperTaxId = "P2000000F",
        SoftwareName = "FAKTURABAI",
        SoftwareVersion = "1.0"
    };


    private static InvoiceDescriptor _CreateInvoice(string no, InvoiceType type)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 11, 20, 11, 5, 7, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.Type = type;
        desc.SetSeller("Empresa Ejemplo SL", "48001", "Bilbao", "Gran Via 1", CountryCodes.ES);
        desc.AddSellerTaxRegistration("ESB95000000", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Cliente SA", "20001", "Donostia", "Calle Mayor 2", CountryCodes.ES);
        desc.AddBuyerTaxRegistration("A20000000", TaxRegistrationSchemeID.FC);
        var service = desc.AddTradeLineItem("Consultoría", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m);
        service.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 300m, 30m, "Descuento");
        var book = desc.AddTradeLineItem("Libro", netUnitPrice: 20m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 4m);
        book.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "4901");
        desc.AddTradeLineItem("Formación", netUnitPrice: 50m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        if (type != InvoiceType.Invoice)
        {
            desc.AddInvoiceReferencedDocument("TB-2026/1", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));
        }
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc, TicketBaiSettings? settings)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.TicketBai, InvoiceOptionsBuilder.Create().UseTicketBai(settings!).Build());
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
} // !TicketBaiTests
