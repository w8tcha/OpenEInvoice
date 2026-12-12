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
/// Tests for the Slovenian e-invoice eSLOG 2.0
/// </summary>
[TestClass]
public class EslogTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice("2026-1", InvoiceType.Invoice));

        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("urn:eslog:2.00", doc.DocumentElement.NamespaceURI);
        Assert.AreEqual("data", _Value(doc, "//e:M_INVOIC/@Id"));
        Assert.AreEqual("INVOIC", _Value(doc, "//e:S_UNH/e:C_S009/e:D_0065"));
        Assert.AreEqual("380", _Value(doc, "//e:S_BGM/e:C_C002/e:D_1001"));
        Assert.AreEqual("2026-1", _Value(doc, "//e:S_BGM/e:C_C106/e:D_1004"));
        Assert.AreEqual("2026-11-20", _Value(doc, "//e:M_INVOIC/e:S_DTM[e:C_C507/e:D_2005='137']/e:C_C507/e:D_2380"));
        Assert.AreEqual("urn:cen.eu:en16931:2017", _Value(doc, "//e:S_FTX[e:D_4451='DOC']/e:C_C108/e:D_4440"));
        Assert.AreEqual("0", _Value(doc, "//e:S_FTX[e:D_4451='PAI']/e:C_C108/e:D_4440"), "to be paid");
        Assert.AreEqual("NAR-1", _Value(doc, "//e:G_SG1/e:S_RFF/e:C_C506[e:D_1153='ON']/e:D_1154"));

        Assert.AreEqual("87654321", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='BY']/e:G_SG3/e:S_RFF/e:C_C506[e:D_1153='AHP']/e:D_1154"), "the tax number of the buyer");
        Assert.AreEqual("REF-9", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='BY']/e:G_SG3/e:S_RFF/e:C_C506[e:D_1153='CR']/e:D_1154"));
        Assert.AreEqual("SI12345678", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='SE']/e:G_SG3/e:S_RFF/e:C_C506[e:D_1153='VA']/e:D_1154"));
        Assert.AreEqual("SI12345678", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='SE']/e:G_SG3/e:S_RFF/e:C_C506[e:D_1153='AHP']/e:D_1154"), "the VAT number as tax number");
        Assert.AreEqual("SI56191000000123438", _Value(doc, "//e:S_FII[e:D_3035='RB']/e:C_C078/e:D_3194"));
        Assert.AreEqual("2026-12-20", _Value(doc, "//e:G_SG8/e:S_DTM/e:C_C507/e:D_2380"));
        Assert.AreEqual("58", _Value(doc, "//e:G_SG8/e:S_PAI/e:C_C534/e:D_4461"));

        Assert.AreEqual("180.00", _Value(doc, "//e:G_SG26[1]/e:G_SG27/e:S_MOA/e:C_C516[e:D_5025='203']/e:D_5004"));
        Assert.AreEqual("219.60", _Value(doc, "//e:G_SG26[1]/e:G_SG27/e:S_MOA/e:C_C516[e:D_5025='38']/e:D_5004"), "including VAT");
        Assert.AreEqual("39.60", _Value(doc, "//e:G_SG26[1]/e:G_SG34/e:S_MOA/e:C_C516[e:D_5025='124']/e:D_5004"));
        Assert.AreEqual("20.00", _Value(doc, "//e:G_SG26[1]/e:G_SG39/e:G_SG42/e:S_MOA/e:C_C516[e:D_5025='204']/e:D_5004"));
        Assert.AreEqual("9.50", _Value(doc, "//e:G_SG26[2]/e:G_SG34/e:S_TAX/e:C_C243/e:D_5278"));
        Assert.AreEqual("C", _Value(doc, "//e:G_SG16/e:S_ALC/e:D_5463"));
        Assert.AreEqual("286.55", _Value(doc, "//e:G_SG50/e:S_MOA/e:C_C516[e:D_5025='388']/e:D_5004"));
        Assert.AreEqual("286.55", _Value(doc, "//e:G_SG50/e:S_MOA/e:C_C516[e:D_5025='9']/e:D_5004"));
        Assert.AreEqual("41.80", _Value(doc, "//e:G_SG52[1]/e:S_MOA/e:C_C516[e:D_5025='124']/e:D_5004"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var doc = _Save(_CreateInvoice("2026-1", InvoiceType.Invoice));
        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("2026-1", loaded.InvoiceNo);
        Assert.AreEqual(286.55m, loaded.GrandTotalAmount);
        Assert.AreEqual(46.55m, loaded.TaxTotalAmount);
        Assert.AreEqual(2, loaded.Taxes.Count);
        Assert.AreEqual("87654321", loaded.BuyerTaxRegistration.Single(r => r.SchemeID == TaxRegistrationSchemeID.FC).No);
        Assert.AreEqual("Janez Novak", loaded.SellerContact.Name);
        Assert.AreEqual(1, loaded.GetTradeCharges().Count);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the invoice is written again unchanged");

        doc = _Save(_CreateInvoice("2026-2", InvoiceType.CreditNote));
        Assert.AreEqual("381", _Value(doc, "//e:S_BGM/e:C_C002/e:D_1001"));
        Assert.AreEqual("2026-1", _Value(doc, "//e:G_SG1/e:S_RFF/e:C_C506[e:D_1153='OI']/e:D_1154"));
        loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("2026-1", loaded.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestFurtherPartiesAndDirectDebit()
    {
        var invoice = _CreateInvoice("2026-3", InvoiceType.Invoice);
        invoice.ShipTo = new Party { Name = "Skladišče", City = "Celje", Country = CountryCodes.SI };
        invoice.Payee = new Party { Name = "Factoring d.o.o.", Country = CountryCodes.SI };
        invoice.PaymentMeans = new PaymentMeans { TypeCode = PaymentMeansTypeCodes.SEPADirectDebit, SEPAMandateReference = "M-1", SEPACreditorIdentifier = "SI00ZZZ123" };

        var doc = _Save(invoice);
        Assert.AreEqual("1", _Value(doc, "//e:S_FTX[e:D_4451='PAI']/e:C_C108/e:D_4440"), "direct debit");
        Assert.AreEqual("M-1", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='BY']/e:G_SG3/e:S_RFF/e:C_C506[e:D_1153='AVS']/e:D_1154"));
        Assert.AreEqual("Skladišče", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='DP']/e:S_NAD/e:C_C080/e:D_3036"));
        Assert.AreEqual("Factoring d.o.o.", _Value(doc, "//e:G_SG2[e:S_NAD/e:D_3035='PE']/e:S_NAD/e:C_C080/e:D_3036"));

        var loaded = _Load(doc);
        Assert.AreEqual("Celje", loaded.ShipTo.City);
        Assert.AreEqual("Factoring d.o.o.", loaded.Payee.Name);
        Assert.AreEqual("SI00ZZZ123", loaded.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual(PaymentMeansTypeCodes.SEPADirectDebit, loaded.PaymentMeans.TypeCode);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestFurtherPartiesAndDirectDebit()


    [TestMethod]
    public void TestMissingDataIsRejected()
    {
        var withoutTaxNumber = _CreateInvoice("1", InvoiceType.Invoice);
        withoutTaxNumber.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutTaxNumber), "the tax number of a Slovenian buyer is mandatory");

        var foreign = _CreateInvoice("1", InvoiceType.Invoice);
        foreign.BuyerTaxRegistration.Clear();
        foreign.Buyer.Country = CountryCodes.AT;
        _Save(foreign);

        var withoutTaxes = _CreateInvoice("1", InvoiceType.Invoice);
        withoutTaxes.Taxes.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutTaxes));

        var other = _CreateInvoice("1", InvoiceType.Invoice);
        other.Type = InvoiceType.DebitNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(other));
    } // !TestMissingDataIsRejected()


    private static InvoiceDescriptor _CreateInvoice(string no, InvoiceType type)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.Type = type;
        desc.ActualDeliveryDate = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Unspecified);
        desc.AddNote("Hvala za nakup");
        desc.OrderNo = "NAR-1";
        desc.PaymentReference = "SI00 2026-1";
        desc.SetSeller("Prodajalec d.o.o.", "1000", "Ljubljana", "Dunajska 1", CountryCodes.SI);
        desc.AddSellerTaxRegistration("SI12345678", TaxRegistrationSchemeID.VA);
        desc.SellerContact = new Contact { Name = "Janez Novak", EmailAddress = "janez@example.si", PhoneNo = "+386 1 000 000" };
        desc.AddCreditorFinancialAccount("SI56 1910 0000 0123 438", "BAKOSI2X", name: "Prodajalec d.o.o.");
        desc.SetBuyer("Kupec d.d.", "2000", "Maribor", "Glavni trg 2", CountryCodes.SI);
        desc.AddBuyerTaxRegistration("87654321", TaxRegistrationSchemeID.FC);
        desc.ReferenceOrderNo = "REF-9";
        desc.AddTradePaymentTerms("Plačilo v 30 dneh", new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Unspecified));
        desc.PaymentMeans = new PaymentMeans { TypeCode = PaymentMeansTypeCodes.SEPACreditTransfer };
        var pencil = desc.AddTradeLineItem("1", "Svinčnik", netUnitPrice: 2m, unitCode: QuantityCodes.H87, billedQuantity: 100m, lineTotalAmount: 180m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 22m);
        pencil.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 200m, 20m, 10m, "Popust", AllowanceReasonCodes.Discount);
        desc.AddTradeLineItem("2", "Knjiga", netUnitPrice: 25m, unitCode: QuantityCodes.H87, billedQuantity: 2m, lineTotalAmount: 50m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 9.5m);
        desc.AddTradeCharge(230m, CurrencyCodes.EUR, 10m, null, "Prevoz", TaxTypes.VAT, TaxCategoryCodes.S, 22m, ChargeReasonCodes.Packing);
        desc.AddApplicableTradeTax(190m, 22m, 41.80m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(50m, 9.5m, 4.75m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetTotals(lineTotalAmount: 230m, chargeTotalAmount: 10m, allowanceTotalAmount: 0m, taxBasisAmount: 240m, taxTotalAmount: 46.55m,
            grandTotalAmount: 286.55m, duePayableAmount: 286.55m);
        if (type == InvoiceType.CreditNote)
        {
            desc.AddInvoiceReferencedDocument("2026-1", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        }
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Eslog);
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
        manager.AddNamespace("e", "urn:eslog:2.00");
        return doc.SelectSingleNode(xpath, manager)?.InnerText;
    } // !_Value()
} // !EslogTests
