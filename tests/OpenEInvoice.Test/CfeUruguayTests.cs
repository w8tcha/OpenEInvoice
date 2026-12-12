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
/// Tests for the Uruguayan electronic tax receipt (CFE) of the DGI
/// </summary>
[TestClass]
public class CfeUruguayTests : TestBase
{
    private const string _Ns = "http://cfe.dgi.gub.uy";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("CFE", doc.DocumentElement!.LocalName);
        Assert.AreEqual("1.0", _Value(doc, "/c:CFE/@version"));
        Assert.IsNotNull(doc.SelectSingleNode("/*/*[local-name()='eFact']"), "e-Factura for a receiver with RUT");
        Assert.AreEqual("2026-12-11T10:30:00-03:00", _Value(doc, "//c:TmstFirma"));
        Assert.AreEqual("111", _Value(doc, "//c:IdDoc/c:TipoCFE"));
        Assert.AreEqual("A", _Value(doc, "//c:IdDoc/c:Serie"));
        Assert.AreEqual("123", _Value(doc, "//c:IdDoc/c:Nro"));
        Assert.AreEqual("2", _Value(doc, "//c:IdDoc/c:FmaPago"), "credit");
        Assert.AreEqual("2027-01-10", _Value(doc, "//c:IdDoc/c:FchVenc"));
        Assert.AreEqual("219999830019", _Value(doc, "//c:Emisor/c:RUCEmisor"));
        Assert.AreEqual("1", _Value(doc, "//c:Emisor/c:CdgDGISucur"));
        Assert.AreEqual("Montevideo", _Value(doc, "//c:Emisor/c:Departamento"));
        Assert.AreEqual("2", _Value(doc, "//c:Receptor/c:TipoDocRecep"), "RUT");
        Assert.AreEqual("214844360018", _Value(doc, "//c:Receptor/c:DocRecep"));
        Assert.AreEqual("OC-77", _Value(doc, "//c:Receptor/c:CompraID"));

        // 4 × 2500 less 500 at 22 %, 2.5 kg × 80 at 10 %, 900 exempt, less 300 at 22 %, 150 not billable
        Assert.AreEqual("3", _Value(doc, "//c:Item[1]/c:IndFact"));
        Assert.AreEqual("SIL-1", _Value(doc, "//c:Item[1]/c:CodItem/c:Cod"));
        Assert.AreEqual("500.00", _Value(doc, "//c:Item[1]/c:DescuentoMonto"));
        Assert.AreEqual("9500.00", _Value(doc, "//c:Item[1]/c:MontoItem"));
        Assert.AreEqual("2", _Value(doc, "//c:Item[2]/c:IndFact"));
        Assert.AreEqual("KG", _Value(doc, "//c:Item[2]/c:UniMed"));
        Assert.AreEqual("1", _Value(doc, "//c:Item[3]/c:IndFact"));
        Assert.AreEqual("6", _Value(doc, "//c:Item[4]/c:IndFact"), "not billable");
        Assert.AreEqual("D", _Value(doc, "//c:DRG_Item/c:TpoMovDR"));
        Assert.AreEqual("300.00", _Value(doc, "//c:DRG_Item/c:ValorDR"));
        Assert.AreEqual("3", _Value(doc, "//c:DRG_Item/c:IndFactDR"));

        Assert.AreEqual("900.00", _Value(doc, "//c:Totales/c:MntNoGrv"));
        Assert.AreEqual("200.00", _Value(doc, "//c:Totales/c:MntNetoIvaTasaMin"));
        Assert.AreEqual("9200.00", _Value(doc, "//c:Totales/c:MntNetoIVATasaBasica"));
        Assert.AreEqual("22.000", _Value(doc, "//c:Totales/c:IVATasaBasica"));
        Assert.AreEqual("20.00", _Value(doc, "//c:Totales/c:MntIVATasaMin"));
        Assert.AreEqual("2024.00", _Value(doc, "//c:Totales/c:MntIVATasaBasica"));
        Assert.AreEqual("12344.00", _Value(doc, "//c:Totales/c:MntTotal"));
        Assert.AreEqual("4", _Value(doc, "//c:Totales/c:CantLinDet"));
        Assert.AreEqual("150.00", _Value(doc, "//c:Totales/c:MontoNF"));
        Assert.AreEqual("12494.00", _Value(doc, "//c:Totales/c:MntPagar"));
        Assert.AreEqual("Transferencia bancaria", _Value(doc, "//c:MediosPago/c:MedioPago/c:GlosaMP"));
        Assert.AreEqual("12494.00", _Value(doc, "//c:MediosPago/c:MedioPago/c:ValorPago"));
        Assert.AreEqual("90122223768", _Value(doc, "//c:CAEData/c:CAE_ID"));
        Assert.AreEqual("100000", _Value(doc, "//c:CAEData/c:HNro"));
        Assert.AreEqual("2027-12-31", _Value(doc, "//c:CAEData/c:FecVenc"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual("A-123", loaded.InvoiceNo);
        Assert.AreEqual("111", loaded.BusinessProcess);
        Assert.AreEqual(new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("219999830019", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("1", loaded.Seller.BranchID);
        Assert.AreEqual("90122223768", loaded.NumberingAuthorization.ID);
        Assert.AreEqual(100000L, loaded.NumberingAuthorization.To);
        Assert.AreEqual(TaxCategoryCodes.O, loaded.GetTradeLineItems()[3].TaxCategoryCode);
        Assert.AreEqual(2044m, loaded.TaxTotalAmount);
        Assert.AreEqual(12344m, loaded.GrandTotalAmount);
        Assert.AreEqual(12494m, loaded.DuePayableAmount);

        var again = _Save(loaded);
        Assert.AreEqual(doc.OuterXml, again.OuterXml, "the CFE is written again unchanged");
    } // !TestRoundTrip()


    [TestMethod]
    public void TestTicketCreditNoteAndForeignCurrency()
    {
        var ticket = _CreateBase("B-45");
        ticket.Buyer = null;
        ticket.BuyerTaxRegistration.Clear();
        ticket.AddTradeLineItem("Café", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        ticket.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        var doc = _Save(ticket);
        Assert.IsNotNull(doc.SelectSingleNode("/*/*[local-name()='eTck']"), "e-Ticket without receiver");
        Assert.AreEqual("101", _Value(doc, "//c:IdDoc/c:TipoCFE"));
        Assert.IsNull(_Value(doc, "//c:Receptor/c:TipoDocRecep"));
        Assert.AreEqual("244.00", _Value(doc, "//c:Totales/c:MntTotal"));
        Assert.AreEqual("Efectivo", _Value(doc, "//c:MedioPago/c:GlosaMP"));

        var consumer = _CreateBase("B-46");
        consumer.BuyerTaxRegistration.Clear();
        consumer.AddBuyerTaxRegistration("1.234.567-8", TaxRegistrationSchemeID.FC);
        consumer.AddTradeLineItem("Café", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        doc = _Save(consumer);
        Assert.AreEqual("101", _Value(doc, "//c:IdDoc/c:TipoCFE"));
        Assert.AreEqual("3", _Value(doc, "//c:Receptor/c:TipoDocRecep"), "cédula de identidad");
        Assert.AreEqual("12345678", _Value(doc, "//c:Receptor/c:DocRecep"));

        var credit = _CreateBase("A-124");
        credit.Type = InvoiceType.CreditNote;
        credit.AddInvoiceReferencedDocument("A-123", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        credit.AddNote("Devolución");
        credit.AddTradeLineItem("Silla", netUnitPrice: 2375m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        doc = _Save(credit);
        Assert.AreEqual("112", _Value(doc, "//c:IdDoc/c:TipoCFE"));
        Assert.AreEqual("111", _Value(doc, "//c:Referencia/c:Referencia/c:TpoDocRef"));
        Assert.AreEqual("A", _Value(doc, "//c:Referencia/c:Referencia/c:Serie"));
        Assert.AreEqual("123", _Value(doc, "//c:Referencia/c:Referencia/c:NroCFERef"));
        Assert.AreEqual("Devolución", _Value(doc, "//c:Referencia/c:Referencia/c:RazonRef"));
        Assert.AreEqual("2897.50", _Value(doc, "//c:Totales/c:MntTotal"));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("A-123", loaded.GetInvoiceReferencedDocuments()[0].ID);

        var dollars = _CreateBase("A-125");
        dollars.Currency = CurrencyCodes.USD;
        dollars.TaxExchangeRate = 39.875m;
        dollars.AddTradeLineItem("Licencia", netUnitPrice: 100m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        doc = _Save(dollars);
        Assert.AreEqual("USD", _Value(doc, "//c:Totales/c:TpoMoneda"));
        Assert.AreEqual("39.875", _Value(doc, "//c:Totales/c:TpoCambio"));
    } // !TestTicketCreditNoteAndForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatTheDgiDoesNotAccept()
    {
        var withoutAuthorization = _CreateInvoice();
        withoutAuthorization.NumberingAuthorization = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutAuthorization), "the CAE is needed");

        var outsideRange = _CreateInvoice();
        outsideRange.NumberingAuthorization.To = 100;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(outsideRange));

        var plainNumber = _CreateInvoice();
        plainNumber.InvoiceNo = "123";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(plainNumber), "the series is needed");

        var withoutBranch = _CreateInvoice();
        withoutBranch.Seller.BranchID = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutBranch));

        var otherRate = _CreateBase("A-9");
        otherRate.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var forcedInvoice = _CreateBase("A-10");
        forcedInvoice.Buyer = null;
        forcedInvoice.BuyerTaxRegistration.Clear();
        forcedInvoice.BusinessProcess = "111";
        forcedInvoice.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(forcedInvoice), "an e-Factura needs a receiver with RUT");

        var creditWithoutReference = _CreateBase("A-11");
        creditWithoutReference.Type = InvoiceType.CreditNote;
        creditWithoutReference.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));
    } // !TestRejectsWhatTheDgiDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.UYU);
        desc.SetSeller("Comercial del Sur S.A.", null, "Montevideo", "Av. 18 de Julio 1234", CountryCodes.UY);
        desc.Seller.BranchID = "1";
        desc.Seller.CountrySubdivisionName = "Montevideo";
        desc.AddSellerTaxRegistration("219999830019", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Cliente Ejemplo S.R.L.", "11300", "Montevideo", "Bulevar Artigas 500", CountryCodes.UY);
        desc.AddBuyerTaxRegistration("214844360018", TaxRegistrationSchemeID.FC);
        desc.NumberingAuthorization = new NumberingAuthorization { ID = "90122223768", From = 1, To = 100000, EndDate = new DateTime(2027, 12, 31, 0, 0, 0, DateTimeKind.Unspecified) };
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("A-123");
        var line = desc.AddTradeLineItem("Silla", netUnitPrice: 2500m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 22m, sellerAssignedID: "SIL-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.UYU, 10000m, 500m, null, "Descuento");
        desc.AddTradeLineItem("Pan", netUnitPrice: 80m, unitCode: QuantityCodes.KGM, billedQuantity: 2.5m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        desc.AddTradeLineItem("Libro", netUnitPrice: 900m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeLineItem("Propina", netUnitPrice: 150m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.O, taxPercent: 0m);
        desc.AddTradeAllowance(9500m, CurrencyCodes.UYU, 300m, "Descuento global", TaxTypes.VAT, TaxCategoryCodes.S, 22m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.OrderNo = "OC-77";
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CfeUruguay);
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
        ns.AddNamespace("c", _Ns);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !CfeUruguayTests
