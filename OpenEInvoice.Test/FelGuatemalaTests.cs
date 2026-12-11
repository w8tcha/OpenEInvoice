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
/// Tests for the Guatemalan electronic tax document (DTE, FEL) of the SAT
/// </summary>
[TestClass]
public class FelGuatemalaTests : TestBase
{
    private const string _Ns = "http://www.sat.gob.gt/dte/fel/0.2.0";
    private const string _NsNote = "http://www.sat.gob.gt/face2/ComplementoReferenciaNota/0.1.0";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("GTDocumento", doc.DocumentElement!.LocalName);
        Assert.AreEqual("0.1", _Value(doc, "/d:GTDocumento/@Version"));
        Assert.AreEqual("dte", _Value(doc, "//d:SAT/@ClaseDocumento"));
        Assert.AreEqual("FACT", _Value(doc, "//d:DatosGenerales/@Tipo"));
        Assert.AreEqual("2026-12-11T10:30:00-06:00", _Value(doc, "//d:DatosGenerales/@FechaHoraEmision"));
        Assert.AreEqual("GTQ", _Value(doc, "//d:DatosGenerales/@CodigoMoneda"));
        Assert.AreEqual("1234567K", _Value(doc, "//d:Emisor/@NITEmisor"));
        Assert.AreEqual("1", _Value(doc, "//d:Emisor/@CodigoEstablecimiento"));
        Assert.AreEqual("GEN", _Value(doc, "//d:Emisor/@AfiliacionIVA"));
        Assert.AreEqual("ventas@example.gt", _Value(doc, "//d:Emisor/@CorreoEmisor"));
        Assert.AreEqual("01010", _Value(doc, "//d:DireccionEmisor/d:CodigoPostal"));
        Assert.AreEqual("Guatemala", _Value(doc, "//d:DireccionEmisor/d:Departamento"));
        Assert.AreEqual("76543210", _Value(doc, "//d:Receptor/@IDReceptor"));
        Assert.AreEqual("1", _Value(doc, "//d:Frase[1]/@TipoFrase"), "ISR on quarterly payments");
        Assert.AreEqual("4", _Value(doc, "//d:Frase[2]/@TipoFrase"), "exempt line");

        // prices include the VAT of 12 %: 4 × 250 less 50, 2.5 h × 300, 90 exempt
        Assert.AreEqual("280", _Value(doc, "//d:Item[1]/d:PrecioUnitario"));
        Assert.AreEqual("1120", _Value(doc, "//d:Item[1]/d:Precio"));
        Assert.AreEqual("56", _Value(doc, "//d:Item[1]/d:Descuento"));
        Assert.AreEqual("950", _Value(doc, "//d:Item[1]/d:Impuestos/d:Impuesto/d:MontoGravable"));
        Assert.AreEqual("114", _Value(doc, "//d:Item[1]/d:Impuestos/d:Impuesto/d:MontoImpuesto"));
        Assert.AreEqual("1064", _Value(doc, "//d:Item[1]/d:Total"));
        Assert.AreEqual("S", _Value(doc, "//d:Item[2]/@BienOServicio"), "hours are a service");
        Assert.AreEqual("HR", _Value(doc, "//d:Item[2]/d:UnidadMedida"));
        Assert.AreEqual("2", _Value(doc, "//d:Item[3]/d:Impuestos/d:Impuesto/d:CodigoUnidadGravable"), "exempt");
        Assert.AreEqual("204", _Value(doc, "//d:TotalImpuesto/@TotalMontoImpuesto"));
        Assert.AreEqual("1994", _Value(doc, "//d:Totales/d:GranTotal"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripAndCertifiedDocument()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual(new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("1234567K", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("1-1 4-1", loaded.BusinessProcess);
        Assert.AreEqual(250m, loaded.GetTradeLineItems()[0].NetUnitPrice);
        Assert.AreEqual(950m, loaded.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[2].TaxCategoryCode);
        Assert.AreEqual(204m, loaded.TaxTotalAmount);
        Assert.AreEqual(1994m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the DTE is written again unchanged");

        // the certifier adds the authorization number (UUID), series and number
        var ns = _Namespaces(doc);
        var certification = doc.CreateElement("dte", "Certificacion", _Ns);
        certification.InnerXml = $"<dte:NITCertificador xmlns:dte=\"{_Ns}\">12521337</dte:NITCertificador><dte:NombreCertificador xmlns:dte=\"{_Ns}\">Certificador</dte:NombreCertificador>"
            + $"<dte:NumeroAutorizacion xmlns:dte=\"{_Ns}\" Serie=\"DBB51AE2\" Numero=\"979518519\">DBB51AE2-3A62-4437-B8E9-42ECFB761156</dte:NumeroAutorizacion>"
            + $"<dte:FechaHoraCertificacion xmlns:dte=\"{_Ns}\">2026-12-11T10:30:05-06:00</dte:FechaHoraCertificacion>";
        doc.SelectSingleNode("//d:DTE", ns)!.AppendChild(certification);
        var certified = _Load(doc);
        Assert.AreEqual("DBB51AE2-979518519", certified.InvoiceNo);
        Assert.AreEqual("DBB51AE2-3A62-4437-B8E9-42ECFB761156", certified.UniversallyUniqueIdentifier);
    } // !TestRoundTripAndCertifiedDocument()


    [TestMethod]
    public void TestReceiversNotesAndSmallTaxpayer()
    {
        var consumer = _CreateBase();
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        _AddLine(consumer, 10m, TaxCategoryCodes.S, 12m);
        Assert.AreEqual("CF", _Value(_Save(consumer), "//d:Receptor/@IDReceptor"), "final consumer");

        var person = _CreateBase();
        person.BuyerTaxRegistration.Clear();
        person.Buyer.ID = new GlobalID(null, "1234 56789 0101");
        _AddLine(person, 10m, TaxCategoryCodes.S, 12m);
        var doc = _Save(person);
        Assert.AreEqual("1234567890101", _Value(doc, "//d:Receptor/@IDReceptor"));
        Assert.AreEqual("CUI", _Value(doc, "//d:Receptor/@TipoEspecial"));
        Assert.AreEqual("1234567890101", _Load(doc).Buyer.ID.ID);

        var foreign = _CreateBase();
        foreign.BuyerTaxRegistration.Clear();
        foreign.Buyer.Country = CountryCodes.US;
        foreign.AddBuyerTaxRegistration("12-3456789", TaxRegistrationSchemeID.VA);
        _AddLine(foreign, 10m, TaxCategoryCodes.S, 12m);
        doc = _Save(foreign);
        Assert.AreEqual("12-3456789", _Value(doc, "//d:Receptor/@IDReceptor"));
        Assert.AreEqual("EXT", _Value(doc, "//d:Receptor/@TipoEspecial"));

        var credit = _CreateBase();
        credit.Type = InvoiceType.CreditNote;
        credit.AddNote("Devolución");
        credit.AddInvoiceReferencedDocument("DBB51AE2-979518519", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));
        credit.GetInvoiceReferencedDocuments()[0].UniversallyUniqueIdentifier = "dbb51ae2-3a62-4437-b8e9-42ecfb761156";
        _AddLine(credit, 237.5m, TaxCategoryCodes.S, 12m);
        doc = _Save(credit);
        Assert.AreEqual("NCRE", _Value(doc, "//d:DatosGenerales/@Tipo"));
        Assert.IsNull(_Value(doc, "//d:Frase"), "no ISR phrase on a note");
        Assert.AreEqual("DBB51AE2-3A62-4437-B8E9-42ECFB761156", _Value(doc, "//n:ReferenciasNota/@NumeroAutorizacionDocumentoOrigen"));
        Assert.AreEqual("DBB51AE2", _Value(doc, "//n:ReferenciasNota/@SerieDocumentoOrigen"));
        Assert.AreEqual("979518519", _Value(doc, "//n:ReferenciasNota/@NumeroDocumentoOrigen"));
        Assert.AreEqual("2026-12-01", _Value(doc, "//n:ReferenciasNota/@FechaEmisionDocumentoOrigen"));
        Assert.AreEqual("Devolución", _Value(doc, "//n:ReferenciasNota/@MotivoAjuste"));
        Assert.AreEqual("266", _Value(doc, "//d:Totales/d:GranTotal"));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("DBB51AE2-979518519", loaded.GetInvoiceReferencedDocuments()[0].ID);

        var small = _CreateBase();
        _AddLine(small, 15m, TaxCategoryCodes.O, 0m);
        doc = _Save(small);
        Assert.AreEqual("FPEQ", _Value(doc, "//d:DatosGenerales/@Tipo"));
        Assert.AreEqual("PEQ", _Value(doc, "//d:Emisor/@AfiliacionIVA"));
        Assert.AreEqual("3", _Value(doc, "//d:Frase/@TipoFrase"));
        Assert.IsNull(_Value(doc, "//d:Impuestos"));
        Assert.IsNull(_Value(doc, "//d:TotalImpuestos"));
        Assert.AreEqual(TaxCategoryCodes.O, _Load(doc).GetTradeLineItems()[0].TaxCategoryCode);
    } // !TestReceiversNotesAndSmallTaxpayer()


    [TestMethod]
    public void TestRejectsWhatTheSatDoesNotAccept()
    {
        var withoutBranch = _CreateInvoice();
        withoutBranch.Seller.BranchID = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutBranch));

        var badNit = _CreateInvoice();
        badNit.SellerTaxRegistration.Clear();
        badNit.AddSellerTaxRegistration("ABC", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(badNit));

        var otherRate = _CreateBase();
        _AddLine(otherRate, 10m, TaxCategoryCodes.S, 5m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var mixed = _CreateBase();
        _AddLine(mixed, 10m, TaxCategoryCodes.S, 12m);
        _AddLine(mixed, 10m, TaxCategoryCodes.O, 0m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(mixed), "a small taxpayer has no VAT lines");

        var allowance = _CreateInvoice();
        allowance.AddTradeAllowance(100m, CurrencyCodes.GTQ, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(allowance));

        var badCui = _CreateBase();
        badCui.BuyerTaxRegistration.Clear();
        badCui.Buyer.ID = new GlobalID(null, "123");
        _AddLine(badCui, 10m, TaxCategoryCodes.S, 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(badCui));

        var creditWithoutUuid = _CreateBase();
        creditWithoutUuid.Type = InvoiceType.CreditNote;
        creditWithoutUuid.AddInvoiceReferencedDocument("A-1", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));
        _AddLine(creditWithoutUuid, 10m, TaxCategoryCodes.S, 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutUuid), "the authorization number of the modified DTE is needed");
    } // !TestRejectsWhatTheSatDoesNotAccept()


    private static InvoiceDescriptor _CreateBase()
    {
        var desc = InvoiceDescriptor.CreateInvoice("F-1", new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.GTQ);
        desc.SetSeller("Comercial Maya S.A.", "01010", "Guatemala", "6a Avenida 10-20 Zona 1", CountryCodes.GT);
        desc.Seller.BranchID = "1";
        desc.Seller.CountrySubdivisionName = "Guatemala";
        desc.AddSellerTaxRegistration("1234567-K", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Cliente S.A.", null, "Mixco", "Calzada Roosevelt 1", CountryCodes.GT);
        desc.AddBuyerTaxRegistration("76543210", TaxRegistrationSchemeID.FC);
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase();
        var line = desc.AddTradeLineItem("Silla", netUnitPrice: 250m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.GTQ, 1000m, 50m, null, "Descuento");
        desc.AddTradeLineItem("Consultoría", netUnitPrice: 300m, unitCode: QuantityCodes.HUR, billedQuantity: 2.5m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        desc.AddTradeLineItem("Libro", netUnitPrice: 90m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.SellerContact = new Contact { EmailAddress = "ventas@example.gt" };
        return desc;
    } // !_CreateInvoice()


    private static void _AddLine(InvoiceDescriptor desc, decimal price, TaxCategoryCodes category, decimal percent)
    {
        desc.AddTradeLineItem("Artículo", netUnitPrice: price, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: category, taxPercent: percent);
    } // !_AddLine()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FelGuatemala);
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


    private static XmlNamespaceManager _Namespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("d", _Ns);
        ns.AddNamespace("n", _NsNote);
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var node = doc.SelectSingleNode(xpath, _Namespaces(doc));
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !FelGuatemalaTests
