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
/// Tests for the electronic invoice (factura electrónica, version 1.00) of Panama
/// </summary>
[TestClass]
public class FePanamaTests : TestBase
{
    private const string _Ns = "http://dgi-fep.mef.gob.pa";
    private const string _Cufe = "FE0120000155596713-2-2015-5900002026121100000000010010111821168821";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("rFE", doc.DocumentElement!.LocalName);
        Assert.AreEqual("1.00", _Value(doc, "/p:rFE/p:dVerForm"));
        Assert.AreEqual(_Cufe, _Value(doc, "/p:rFE/p:dId"), "CUFE with the security code of the given one");
        Assert.AreEqual("1", _Value(doc, "//p:gDGen/p:iAmb"), "production");
        Assert.AreEqual("01", _Value(doc, "//p:gDGen/p:iDoc"));
        Assert.AreEqual("0000000001", _Value(doc, "//p:gDGen/p:dNroDF"));
        Assert.AreEqual("001", _Value(doc, "//p:gDGen/p:dPtoFacDF"));
        Assert.AreEqual("182116882", _Value(doc, "//p:gDGen/p:dSeg"));
        Assert.AreEqual("2026-12-11T10:30:00-05:00", _Value(doc, "//p:gDGen/p:dFechaEm"));
        Assert.AreEqual("Gracias por su compra", _Value(doc, "//p:gDGen/p:dInfEmFE"));
        Assert.AreEqual("2", _Value(doc, "//p:gRucEmi/p:dTipoRuc"), "legal person");
        Assert.AreEqual("155596713-2-2015", _Value(doc, "//p:gRucEmi/p:dRuc"));
        Assert.AreEqual("59", _Value(doc, "//p:gRucEmi/p:dDV"));
        Assert.AreEqual("0000", _Value(doc, "//p:gEmis/p:dSucEm"));
        Assert.AreEqual("+8.9824,-79.5199", _Value(doc, "//p:gEmis/p:dCoordEm"));
        Assert.AreEqual("8-8-8", _Value(doc, "//p:gUbiEm/p:dCodUbi"));
        Assert.AreEqual("PUEBLO NUEVO", _Value(doc, "//p:gUbiEm/p:dCorreg"));
        Assert.AreEqual("PANAMA", _Value(doc, "//p:gUbiEm/p:dDistr"));
        Assert.AreEqual("263-4567", _Value(doc, "//p:gEmis/p:dTfnEm"), "without the country code");
        Assert.AreEqual("01", _Value(doc, "//p:gDatRec/p:iTipoRec"), "taxpayer");
        Assert.AreEqual("1", _Value(doc, "//p:gRucRec/p:dTipoRuc"), "natural person");
        Assert.AreEqual("8-123-456", _Value(doc, "//p:gRucRec/p:dRuc"));
        Assert.AreEqual("12", _Value(doc, "//p:gRucRec/p:dDV"));
        Assert.AreEqual("PANAMA", _Value(doc, "//p:gUbiRec/p:dCorreg"), "the district when no corregimiento is given");

        // 2 × 45.50 less 9.10 at 7 %, 1.5 l × 20 at 10 %, 8 at 15 %, 12.35 exempt
        Assert.AreEqual("PROD001", _Value(doc, "//p:gItem[1]/p:dCodProd"));
        Assert.AreEqual("45.50", _Value(doc, "//p:gItem[1]/p:gPrecios/p:dPrUnit"));
        Assert.AreEqual("4.55", _Value(doc, "//p:gItem[1]/p:gPrecios/p:dPrUnitDesc"), "per unit");
        Assert.AreEqual("81.90", _Value(doc, "//p:gItem[1]/p:gPrecios/p:dPrItem"));
        Assert.AreEqual("87.63", _Value(doc, "//p:gItem[1]/p:gPrecios/p:dValTotItem"));
        Assert.AreEqual("01", _Value(doc, "//p:gItem[1]/p:gITBMSItem/p:dTasaITBMS"));
        Assert.AreEqual("5.73", _Value(doc, "//p:gItem[1]/p:gITBMSItem/p:dValITBMS"));
        Assert.AreEqual("l", _Value(doc, "//p:gItem[2]/p:cUnidad"));
        Assert.AreEqual("1.5", _Value(doc, "//p:gItem[2]/p:dCantCodInt"));
        Assert.AreEqual("02", _Value(doc, "//p:gItem[2]/p:gITBMSItem/p:dTasaITBMS"));
        Assert.AreEqual("03", _Value(doc, "//p:gItem[3]/p:gITBMSItem/p:dTasaITBMS"));
        Assert.AreEqual("00", _Value(doc, "//p:gItem[4]/p:gITBMSItem/p:dTasaITBMS"), "exempt");
        Assert.AreEqual("132.25", _Value(doc, "//p:gTot/p:dTotNeto"));
        Assert.AreEqual("9.93", _Value(doc, "//p:gTot/p:dTotITBMS"));
        Assert.AreEqual("9.93", _Value(doc, "//p:gTot/p:dTotGravado"));
        Assert.AreEqual("142.18", _Value(doc, "//p:gTot/p:dVTot"));
        Assert.AreEqual("4", _Value(doc, "//p:gTot/p:dNroItems"));
        Assert.AreEqual("1", _Value(doc, "//p:gTot/p:iPzPag"), "immediate");
        Assert.AreEqual("03", _Value(doc, "//p:gFormaPago/p:iFormaPago"), "credit card");
        Assert.AreEqual("142.18", _Value(doc, "//p:gFormaPago/p:dVlrCuota"));
        Assert.AreEqual("OC-77", _Value(doc, "//p:gPedComGl/p:dNroPed"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTripAndCheckDigit()
    {
        // the example of the technical specification and the CUFE of a signed DGI test invoice
        Assert.AreEqual("2", InvoiceDescriptorFePanamaWriter.CheckDigit("011000008-PE-3824-00523-280001201707150000015134001011745018343"));
        Assert.AreEqual("6", InvoiceDescriptorFePanamaWriter.CheckDigit("0120000000357-814-78606-910000202609230000000064003012503114614"));

        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);
        Assert.AreEqual("001-0000000001", loaded.InvoiceNo);
        Assert.AreEqual(_Cufe, loaded.UniversallyUniqueIdentifier);
        Assert.AreEqual("155596713-2-2015 DV 59", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("+8.9824,-79.5199", loaded.Seller.Coordinates);
        Assert.AreEqual("8-8-8", loaded.Seller.AddressLine3);
        Assert.AreEqual(QuantityCodes.LTR, loaded.GetTradeLineItems()[1].UnitCode);
        Assert.AreEqual(9.10m, loaded.GetTradeLineItems()[0].SpecifiedTradeAllowanceCharges[0].ActualAmount);
        Assert.AreEqual(4, loaded.Taxes.Count);
        Assert.AreEqual(9.93m, loaded.TaxTotalAmount);
        Assert.AreEqual(142.18m, loaded.GrandTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the FE is written again unchanged");

        var random = _CreateInvoice();
        random.UniversallyUniqueIdentifier = null;
        random.TestEnvironment = true;
        var cufe = _Value(_Save(random), "/p:rFE/p:dId")!;
        StringAssert.Matches(cufe, new System.Text.RegularExpressions.Regex("^FE0120000155596713-2-2015-590000202612110000000001001012[0-9]{10}$"));
        Assert.AreEqual(InvoiceDescriptorFePanamaWriter.CheckDigit(cufe.Substring(2, 63)), cufe.Substring(65));
    } // !TestRoundTripAndCheckDigit()


    [TestMethod]
    public void TestConsumerCreditForeignReceiverAndNotes()
    {
        var consumer = _CreateBase("2");
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        consumer.AddTradeLineItem("Café", netUnitPrice: 1.25m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        consumer.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        var doc = _Save(consumer);
        Assert.AreEqual("0000000002", _Value(doc, "//p:gDGen/p:dNroDF"));
        Assert.AreEqual("001", _Value(doc, "//p:gDGen/p:dPtoFacDF"), "the default point of invoicing");
        Assert.AreEqual("02", _Value(doc, "//p:gDatRec/p:iTipoRec"), "final consumer");
        Assert.AreEqual("CONSUMIDOR FINAL", _Value(doc, "//p:gDatRec/p:dNombRec"));
        Assert.AreEqual("PA", _Value(doc, "//p:gDatRec/p:cPaisRec"));
        Assert.AreEqual("2", _Value(doc, "//p:gTot/p:iPzPag"), "credit");
        Assert.AreEqual("01", _Value(doc, "//p:gFormaPago/p:iFormaPago"));
        Assert.AreEqual("2027-01-10T00:00:00-05:00", _Value(doc, "//p:gPagPlazo/p:dFecItPlazo"));
        Assert.AreEqual("4.01", _Value(doc, "//p:gPagPlazo/p:dValItPlazo"));
        var loaded = _Load(doc);
        Assert.AreEqual(new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified), loaded.GetTradePaymentTerms()[0].DueDate);

        var credit = _CreateBase("001-3");
        credit.Type = InvoiceType.CreditNote;
        credit.AddInvoiceReferencedDocument(_Cufe, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified));
        credit.AddTradeLineItem("Producto", netUnitPrice: 10m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        doc = _Save(credit);
        Assert.AreEqual("04", _Value(doc, "//p:gDGen/p:iDoc"));
        StringAssert.StartsWith(_Value(doc, "/p:rFE/p:dId"), "FE04");
        Assert.AreEqual("155596713-2-2015", _Value(doc, "//p:gDFRef/p:gRucEmDFRef/p:dRuc"));
        Assert.AreEqual("2026-12-11T10:30:00-05:00", _Value(doc, "//p:gDFRef/p:dFechaDFRef"));
        Assert.AreEqual(_Cufe, _Value(doc, "//p:gDFRef/p:gDFRefNum/p:gDFRefFE/p:dCUFERef"));
        loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(_Cufe, loaded.GetInvoiceReferencedDocuments()[0].ID);

        var foreign = _CreateBase("001-4");
        foreign.BuyerTaxRegistration.Clear();
        foreign.Buyer.Country = CountryCodes.US;
        foreign.AddBuyerTaxRegistration("12-3456789", TaxRegistrationSchemeID.VA);
        foreign.AddTradeLineItem("Consultoría", netUnitPrice: 150m, unitCode: QuantityCodes.HUR, billedQuantity: 3m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        foreign.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        doc = _Save(foreign);
        Assert.AreEqual("04", _Value(doc, "//p:gDatRec/p:iTipoRec"), "foreign");
        Assert.AreEqual("12-3456789", _Value(doc, "//p:gIdExt/p:dIdExt"));
        Assert.AreEqual("US", _Value(doc, "//p:gDatRec/p:cPaisRec"));
        Assert.IsNull(_Value(doc, "//p:gDatRec/p:gUbiRec"));
        Assert.AreEqual("Hora", _Value(doc, "//p:gItem/p:cUnidad"));
        Assert.AreEqual("08", _Value(doc, "//p:gFormaPago/p:iFormaPago"), "transfer");
        loaded = _Load(doc);
        Assert.AreEqual(CountryCodes.US, loaded.Buyer.Country);
        Assert.AreEqual("12-3456789", loaded.BuyerTaxRegistration[0].No);
    } // !TestConsumerCreditForeignReceiverAndNotes()


    [TestMethod]
    public void TestRejectsWhatTheDgiDoesNotAccept()
    {
        var letters = _CreateInvoice();
        letters.InvoiceNo = "F-1";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(letters), "point of invoicing and number");

        var withoutCheckDigit = _CreateInvoice();
        withoutCheckDigit.SellerTaxRegistration.Clear();
        withoutCheckDigit.AddSellerTaxRegistration("155596713-2-2015", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutCheckDigit));

        var withoutCoordinates = _CreateInvoice();
        withoutCoordinates.Seller.Coordinates = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutCoordinates));

        var withoutLocation = _CreateInvoice();
        withoutLocation.Seller.AddressLine3 = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutLocation), "the location code is needed");

        var buyerWithoutCheckDigit = _CreateInvoice();
        buyerWithoutCheckDigit.BuyerTaxRegistration.Clear();
        buyerWithoutCheckDigit.AddBuyerTaxRegistration("8-123-456", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(buyerWithoutCheckDigit));

        var otherRate = _CreateBase("9");
        otherRate.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 12m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(otherRate));

        var allowance = _CreateInvoice();
        allowance.AddTradeAllowance(100m, CurrencyCodes.USD, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 7m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(allowance));

        var creditWithoutCufe = _CreateBase("10");
        creditWithoutCufe.Type = InvoiceType.CreditNote;
        creditWithoutCufe.AddInvoiceReferencedDocument("001-0000000001", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        creditWithoutCufe.AddTradeLineItem("Pan", netUnitPrice: 1m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutCufe));
    } // !TestRejectsWhatTheDgiDoesNotAccept()


    private static InvoiceDescriptor _CreateBase(string no)
    {
        var desc = InvoiceDescriptor.CreateInvoice(no, new DateTime(2026, 12, 11, 10, 30, 0, DateTimeKind.Unspecified), CurrencyCodes.USD);
        desc.SetSeller("Empresa Demo S.A.", null, "Panama", "Calle 50, Edificio Demo", CountryCodes.PA);
        desc.Seller.CountrySubdivisionName = "Panama";
        desc.Seller.AddressLine3 = "8-8-8";
        desc.Seller.Street2 = "Pueblo Nuevo";
        desc.Seller.Coordinates = "+8.9824,-79.5199";
        desc.AddSellerTaxRegistration("155596713-2-2015 DV 59", TaxRegistrationSchemeID.FC);
        desc.SellerContact = new Contact { PhoneNo = "+507 263-4567", EmailAddress = "demo@empresa.com.pa" };
        desc.SetBuyer("Cliente Demo S.A.", null, "Panama", "Via España 100", CountryCodes.PA);
        desc.Buyer.CountrySubdivisionName = "Panama";
        desc.Buyer.AddressLine3 = "8-8-1";
        desc.AddBuyerTaxRegistration("8-123-456 DV 12", TaxRegistrationSchemeID.FC);
        desc.UniversallyUniqueIdentifier = _Cufe;
        return desc;
    } // !_CreateBase()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = _CreateBase("001-1");
        var line = desc.AddTradeLineItem("Producto", netUnitPrice: 45.50m, unitCode: QuantityCodes.C62, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m, sellerAssignedID: "PROD001");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.USD, 91m, 9.10m, null, "Descuento");
        desc.AddTradeLineItem("Licor", netUnitPrice: 20m, unitCode: QuantityCodes.LTR, billedQuantity: 1.5m, categoryCode: TaxCategoryCodes.S, taxPercent: 10m);
        desc.AddTradeLineItem("Cigarrillos", netUnitPrice: 8m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.S, taxPercent: 15m);
        desc.AddTradeLineItem("Medicamento", netUnitPrice: 12.35m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditCard);
        desc.OrderNo = "OC-77";
        desc.AddNote("Gracias por su compra");
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.FePanama);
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
        ns.AddNamespace("p", _Ns);
        return doc.SelectSingleNode(xpath, ns)?.InnerText;
    } // !_Value()
} // !FePanamaTests
