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
/// Tests for the billing record of the Spanish VERI*FACTU system
/// </summary>
[TestClass]
public class VerifactuTests : TestBase
{
    [TestMethod]
    public void TestFingerprintMatchesTheOfficialExamples()
    {
        // the examples of the AEAT specification of the fingerprint of billing records
        var first = InvoiceDescriptorVerifactuWriter.Hash("89890001K", "12345678/G33", "01-01-2024", "F1", "12.35", "123.45", null, "2024-01-01T19:20:30+01:00");
        Assert.AreEqual("3C464DAF61ACB827C65FDA19F352A4E3BDC2C640E9E9FC4CC058073F38F12F60", first);
        var second = InvoiceDescriptorVerifactuWriter.Hash("89890001K", "12345679/G34", "01-01-2024", "F1", "12.35", "123.45", first, "2024-01-01T19:20:35+01:00");
        Assert.AreEqual("F7B94CFD8924EDFF273501B01EE5153E4CE8F259766F88CF6ACB8935802A2B97", second);
    } // !TestFingerprintMatchesTheOfficialExamples()


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var settings = _Settings();
        var doc = _Save(_CreateInvoice("A-2026-1", InvoiceType.Invoice), settings);

        Assert.AreEqual("RegFactuSistemaFacturacion", doc.DocumentElement!.LocalName);
        Assert.AreEqual("Empresa Ejemplo SL", _Value(doc, "//sfLR:Cabecera/sf:ObligadoEmision/sf:NombreRazon"));
        Assert.AreEqual("B87654321", _Value(doc, "//sf:IDFactura/sf:IDEmisorFactura"), "the NIF without the country prefix");
        Assert.AreEqual("A-2026-1", _Value(doc, "//sf:IDFactura/sf:NumSerieFactura"));
        Assert.AreEqual("20-11-2026", _Value(doc, "//sf:IDFactura/sf:FechaExpedicionFactura"));
        Assert.AreEqual("F1", _Value(doc, "//sf:RegistroAlta/sf:TipoFactura"));
        Assert.AreEqual("19-11-2026", _Value(doc, "//sf:RegistroAlta/sf:FechaOperacion"));
        Assert.AreEqual("Servicios de noviembre", _Value(doc, "//sf:RegistroAlta/sf:DescripcionOperacion"), "the notes");
        Assert.AreEqual("A11223344", _Value(doc, "//sf:IDDestinatario/sf:NIF"));

        Assert.AreEqual("S1", _Value(doc, "//sf:DetalleDesglose[1]/sf:CalificacionOperacion"));
        Assert.AreEqual("21", _Value(doc, "//sf:DetalleDesglose[1]/sf:TipoImpositivo"));
        Assert.AreEqual("270.00", _Value(doc, "//sf:DetalleDesglose[1]/sf:BaseImponibleOimporteNoSujeto"), "the line discount is deducted");
        Assert.AreEqual("56.70", _Value(doc, "//sf:DetalleDesglose[1]/sf:CuotaRepercutida"));
        Assert.AreEqual("4", _Value(doc, "//sf:DetalleDesglose[2]/sf:TipoImpositivo"));
        Assert.AreEqual("E1", _Value(doc, "//sf:DetalleDesglose[3]/sf:OperacionExenta"));
        Assert.IsNull(_Value(doc, "//sf:DetalleDesglose[3]/sf:CuotaRepercutida"));
        Assert.AreEqual("58.30", _Value(doc, "//sf:RegistroAlta/sf:CuotaTotal"));
        Assert.AreEqual("418.30", _Value(doc, "//sf:RegistroAlta/sf:ImporteTotal"));

        Assert.AreEqual("S", _Value(doc, "//sf:Encadenamiento/sf:PrimerRegistro"));
        Assert.AreEqual("B12345674", _Value(doc, "//sf:SistemaInformatico/sf:NIF"));
        Assert.AreEqual("FX", _Value(doc, "//sf:SistemaInformatico/sf:IdSistemaInformatico"));
        Assert.AreEqual("S", _Value(doc, "//sf:SistemaInformatico/sf:TipoUsoPosibleSoloVerifactu"));
        Assert.AreEqual("2026-11-20T10:15:00+01:00", _Value(doc, "//sf:RegistroAlta/sf:FechaHoraHusoGenRegistro"));
        Assert.AreEqual("01", _Value(doc, "//sf:RegistroAlta/sf:TipoHuella"));
        var hash = InvoiceDescriptorVerifactuWriter.Hash("B87654321", "A-2026-1", "20-11-2026", "F1", "58.30", "418.30", null, "2026-11-20T10:15:00+01:00");
        Assert.AreEqual(hash, _Value(doc, "//sf:RegistroAlta/sf:Huella"));
        Assert.AreEqual(hash, settings.LastRecord.Hash, "for the next record of the chain");
        Assert.AreEqual("A-2026-1", settings.LastRecord.InvoiceNo);
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestChainAndRoundTrip()
    {
        var settings = _Settings();
        var first = _Save(_CreateInvoice("A-2026-1", InvoiceType.Invoice), settings);
        settings.PreviousRecord = settings.LastRecord;
        var credit = _Save(_CreateInvoice("A-2026-2", InvoiceType.CreditNote), settings);

        Assert.AreEqual(_Value(first, "//sf:RegistroAlta/sf:Huella"), _Value(credit, "//sf:RegistroAnterior/sf:Huella"));
        Assert.AreEqual("A-2026-1", _Value(credit, "//sf:RegistroAnterior/sf:NumSerieFactura"));
        Assert.AreEqual("R1", _Value(credit, "//sf:RegistroAlta/sf:TipoFactura"));
        Assert.AreEqual("I", _Value(credit, "//sf:RegistroAlta/sf:TipoRectificativa"), "by differences");
        Assert.AreEqual("A-2026-1", _Value(credit, "//sf:IDFacturaRectificada/sf:NumSerieFactura"));
        Assert.AreEqual("-418.30", _Value(credit, "//sf:RegistroAlta/sf:ImporteTotal"));

        var loaded = _Load(credit);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(418.30m, loaded.GrandTotalAmount);
        Assert.AreEqual(58.30m, loaded.TaxTotalAmount);
        Assert.AreEqual("A-2026-1", loaded.GetInvoiceReferencedDocuments()[0].ID);
        var again = _Settings();
        again.PreviousRecord = settings.PreviousRecord;
        Assert.AreEqual(credit.OuterXml, _Save(loaded, again).OuterXml, "the record is written again unchanged");

        var simplified = _CreateInvoice("T-1", InvoiceType.Invoice);
        simplified.Buyer = null;
        simplified.BuyerTaxRegistration.Clear();
        var doc = _Save(simplified, _Settings());
        Assert.AreEqual("F2", _Value(doc, "//sf:RegistroAlta/sf:TipoFactura"));
        Assert.IsNull(_Value(doc, "//sf:Destinatarios/sf:IDDestinatario/sf:NombreRazon"));
        Assert.AreEqual(InvoiceType.Invoice, _Load(doc).Type);
    } // !TestChainAndRoundTrip()


    [TestMethod]
    public void TestForeignRecipient()
    {
        var invoice = _CreateInvoice("A-2026-3", InvoiceType.Invoice);
        invoice.Buyer = new Party { Name = "Muster GmbH", Country = CountryCodes.DE };
        invoice.BuyerTaxRegistration.Clear();
        invoice.AddBuyerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        invoice.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.K;
        invoice.GetTradeLineItems()[0].TaxPercent = 0m;
        invoice.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.O;
        invoice.GetTradeLineItems()[1].TaxPercent = 0m;
        invoice.GetTradeLineItems()[2].TaxCategoryCode = TaxCategoryCodes.G;

        var doc = _Save(invoice, _Settings());
        Assert.AreEqual("DE", _Value(doc, "//sf:IDOtro/sf:CodigoPais"));
        Assert.AreEqual("02", _Value(doc, "//sf:IDOtro/sf:IDType"), "VAT number");
        Assert.AreEqual("DE123456789", _Value(doc, "//sf:IDOtro/sf:ID"));
        Assert.AreEqual("E5", _Value(doc, "//sf:DetalleDesglose[1]/sf:OperacionExenta"), "intra-community supply");
        Assert.AreEqual("N2", _Value(doc, "//sf:DetalleDesglose[2]/sf:CalificacionOperacion"), "not subject by the place of supply");
        Assert.AreEqual("02", _Value(doc, "//sf:DetalleDesglose[3]/sf:ClaveRegimen"), "export");
        Assert.AreEqual("E2", _Value(doc, "//sf:DetalleDesglose[3]/sf:OperacionExenta"));
        Assert.AreEqual("0.00", _Value(doc, "//sf:RegistroAlta/sf:CuotaTotal"));

        var loaded = _Load(doc);
        Assert.AreEqual(CountryCodes.DE, loaded.Buyer.Country);
        Assert.AreEqual("DE123456789", loaded.BuyerTaxRegistration[0].No);
        Assert.AreEqual(TaxCategoryCodes.K, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(TaxCategoryCodes.G, loaded.GetTradeLineItems()[2].TaxCategoryCode);
    } // !TestForeignRecipient()


    [TestMethod]
    public void TestMissingDataIsRejected()
    {
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("1", InvoiceType.Invoice), null), "the settings are needed");

        var producer = _Settings();
        producer.ProducerTaxId = "123";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("1", InvoiceType.Invoice), producer));

        var previous = _Settings();
        previous.PreviousRecord = new VerifactuRecordReference { IssuerTaxId = "B87654321", InvoiceNo = "0", InvoiceDate = DateTime.Today, Hash = "abc" };
        Assert.ThrowsExactly<MissingDataException>(() => _Save(_CreateInvoice("1", InvoiceType.Invoice), previous), "fingerprint of 64 characters");

        var withoutNif = _CreateInvoice("1", InvoiceType.Invoice);
        withoutNif.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutNif, _Settings()));

        var dollars = _CreateInvoice("1", InvoiceType.Invoice);
        dollars.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(dollars, _Settings()));

        var foreignWithoutId = _CreateInvoice("1", InvoiceType.Invoice);
        foreignWithoutId.Buyer = new Party { Name = "Muster GmbH", Country = CountryCodes.DE };
        foreignWithoutId.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignWithoutId, _Settings()));

        var igic = _CreateInvoice("1", InvoiceType.Invoice);
        igic.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.L;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(igic, _Settings()));

        var other = _CreateInvoice("1", InvoiceType.Invoice);
        other.Type = InvoiceType.SelfBilledInvoice;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(other, _Settings()));
    } // !TestMissingDataIsRejected()


    private static VerifactuSettings _Settings() => new()
    {
        ProducerName = "Software Ejemplo SL",
        ProducerTaxId = "B12345674",
        SystemName = "Facturador",
        SystemId = "FX",
        SystemVersion = "1.0.0",
        InstallationNumber = "1",
        GeneratedAt = new DateTimeOffset(2026, 11, 20, 10, 15, 0, TimeSpan.FromHours(1))
    };


    private static InvoiceDescriptor _CreateInvoice(string no, InvoiceType type)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.Type = type;
        desc.ActualDeliveryDate = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Unspecified);
        desc.AddNote("Servicios de noviembre");
        desc.SetSeller("Empresa Ejemplo SL", "28001", "Madrid", "Calle Mayor 1", CountryCodes.ES);
        desc.AddSellerTaxRegistration("ESB87654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Cliente SA", "08001", "Barcelona", "Gran Via 2", CountryCodes.ES);
        desc.AddBuyerTaxRegistration("A11223344", TaxRegistrationSchemeID.FC);
        var service = desc.AddTradeLineItem("Consultoría", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 21m);
        service.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 300m, 30m, "Descuento", AllowanceReasonCodes.Discount);
        desc.AddTradeLineItem("Libro", netUnitPrice: 20m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 4m);
        desc.AddTradeLineItem("Formación", netUnitPrice: 50m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        if (type != InvoiceType.Invoice)
        {
            desc.AddInvoiceReferencedDocument("A-2026-1", new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified));
        }
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc, VerifactuSettings? settings)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Verifactu, InvoiceOptionsBuilder.Create().UseVerifactu(settings!).Build());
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
        var manager = new XmlNamespaceManager(doc.NameTable);
        manager.AddNamespace("sf", InvoiceDescriptorVerifactuWriter.InfoNs);
        manager.AddNamespace("sfLR", InvoiceDescriptorVerifactuWriter.LrNs);
        return doc.SelectSingleNode(xpath, manager)?.InnerText;
    } // !_Value()
} // !VerifactuTests
