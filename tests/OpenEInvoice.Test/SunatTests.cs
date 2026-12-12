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
/// Tests for the Peruvian electronic invoice of SUNAT (UBL 2.1, customization 2.0)
/// </summary>
[TestClass]
public class SunatTests : TestBase
{
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";


    [TestMethod]
    public void TestFacturaFollowsTheSunatRules()
    {
        var doc = _Save(_CreateFactura());

        Assert.AreEqual("Invoice", doc.DocumentElement!.LocalName);
        Assert.AreEqual("2.1", _Value(doc, "/*/cbc:UBLVersionID"));
        Assert.AreEqual("2.0", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("F001-1234", _Value(doc, "/*/cbc:ID"));
        Assert.AreEqual("01", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("0101", _Value(doc, "/*/cbc:InvoiceTypeCode/@listID"), "internal sale");
        Assert.AreEqual("2027-01-10", _Value(doc, "/*/cbc:DueDate"));
        Assert.IsNotNull(doc.SelectSingleNode("/*/*[local-name()='UBLExtensions']/*/*[local-name()='ExtensionContent']"), "place for the signature");
        Assert.AreEqual("20100066603", _Value(doc, "/*/cac:Signature/cac:SignatoryParty/cac:PartyIdentification/cbc:ID"));
        Assert.AreEqual("#SignatureSP", _Value(doc, "/*/cac:Signature/cac:DigitalSignatureAttachment/cac:ExternalReference/cbc:URI"));

        const string seller = "/*/cac:AccountingSupplierParty/cac:Party";
        Assert.AreEqual("20100066603", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID"));
        Assert.AreEqual("6", _Value(doc, seller + "/cac:PartyIdentification/cbc:ID/@schemeID"));
        Assert.AreEqual("0000", _Value(doc, seller + "/cac:PartyLegalEntity/cac:RegistrationAddress/cbc:AddressTypeCode"));
        Assert.AreEqual("150131", _Value(doc, seller + "/cac:PartyLegalEntity/cac:RegistrationAddress/cbc:ID"), "ubigeo");
        Assert.AreEqual("San Isidro", _Value(doc, seller + "/cac:PartyLegalEntity/cac:RegistrationAddress/cbc:District"));
        Assert.AreEqual("6", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeID"));

        Assert.AreEqual("Credito", _Value(doc, "/*/cac:PaymentTerms[cbc:ID='FormaPago'][1]/cbc:PaymentMeansID"));
        Assert.AreEqual("5410.00", _Value(doc, "/*/cac:PaymentTerms[cbc:ID='FormaPago'][1]/cbc:Amount"));
        Assert.AreEqual("Cuota001", _Value(doc, "/*/cac:PaymentTerms[cbc:ID='FormaPago'][2]/cbc:PaymentMeansID"));
        Assert.AreEqual("2027-01-10", _Value(doc, "/*/cac:PaymentTerms[cbc:ID='FormaPago'][2]/cbc:PaymentDueDate"));

        // IGV 18 % on 4500, exonerated 100
        Assert.AreEqual("810.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("4500.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='1000']/cbc:TaxableAmount"));
        Assert.AreEqual("IGV", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='1000']/cac:TaxCategory/cac:TaxScheme/cbc:Name"));
        Assert.AreEqual("100.00", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='9997']/cbc:TaxableAmount"));
        Assert.AreEqual("4600.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"));
        Assert.AreEqual("5410.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"));
        Assert.AreEqual("5410.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        const string laptop = "/*/cac:InvoiceLine[1]";
        Assert.AreEqual("4500.00", _Value(doc, laptop + "/cbc:LineExtensionAmount"));
        Assert.AreEqual("2655.00", _Value(doc, laptop + "/cac:PricingReference/cac:AlternativeConditionPrice/cbc:PriceAmount"), "unit price with IGV");
        Assert.AreEqual("00", _Value(doc, laptop + "/cac:AllowanceCharge/cbc:AllowanceChargeReasonCode"));
        Assert.AreEqual("0.1", _Value(doc, laptop + "/cac:AllowanceCharge/cbc:MultiplierFactorNumeric"));
        Assert.AreEqual("5000.00", _Value(doc, laptop + "/cac:AllowanceCharge/cbc:BaseAmount"));
        Assert.AreEqual("10", _Value(doc, laptop + "/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("18", _Value(doc, laptop + "/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:Percent"));
        Assert.AreEqual("43211503", _Value(doc, laptop + "/cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode"));
        Assert.AreEqual("2500.00", _Value(doc, laptop + "/cac:Price/cbc:PriceAmount"));
        Assert.AreEqual("20", _Value(doc, "/*/cac:InvoiceLine[2]/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
    } // !TestFacturaFollowsTheSunatRules()


    [TestMethod]
    public void TestRoundTrip()
    {
        var written = _Save(_CreateFactura());

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("F001-1234", loaded.InvoiceNo);
        Assert.AreEqual("0101", loaded.BusinessProcess);
        Assert.AreEqual("20100066603", loaded.SellerTaxRegistration.Single().No);
        Assert.AreEqual("150131", loaded.Seller.CityCode);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].SpecifiedTradeAllowanceCharges[0].ChargePercentage);
        Assert.AreEqual(810m, loaded.TaxTotalAmount);
        Assert.AreEqual(5410m, loaded.DuePayableAmount);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestBoletaAndCreditNote()
    {
        var boleta = _CreateFactura();
        boleta.InvoiceNo = "B001-77";
        boleta.BuyerTaxRegistration.Clear();
        boleta.Buyer = new Party { Name = "Juan Pérez", SpecifiedLegalOrganization = new LegalOrganization(null, "12345678") };
        boleta.GetTradePaymentTerms().Clear();
        var doc = _Save(boleta);
        Assert.AreEqual("03", _Value(doc, "/*/cbc:InvoiceTypeCode"));
        Assert.AreEqual("1", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeID"), "DNI");
        Assert.AreEqual("Contado", _Value(doc, "/*/cac:PaymentTerms/cbc:PaymentMeansID"));

        var credit = _CreateFactura();
        credit.Type = InvoiceType.CreditNote;
        credit.InvoiceNo = "B001-5";
        credit.BuyerTaxRegistration.Clear();
        credit.Buyer = boleta.Buyer;
        credit.CreditNoteReasonCode = "07";
        credit.AddNote("Devolución de un equipo");
        credit.AddInvoiceReferencedDocument("B001-77");
        doc = _Save(credit);
        Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
        Assert.AreEqual("B001-77", _Value(doc, "/*/cac:DiscrepancyResponse/cbc:ReferenceID"));
        Assert.AreEqual("07", _Value(doc, "/*/cac:DiscrepancyResponse/cbc:ResponseCode"));
        Assert.AreEqual("Devolución de un equipo", _Value(doc, "/*/cac:DiscrepancyResponse/cbc:Description"));
        Assert.AreEqual("03", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentTypeCode"));
        Assert.AreEqual("2", _Value(doc, "/*/cac:CreditNoteLine[1]/cbc:CreditedQuantity"));
        Assert.IsNull(_Value(doc, "/*/cac:PaymentTerms"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("07", loaded.CreditNoteReasonCode);
        Assert.AreEqual("1", loaded.Buyer.SpecifiedLegalOrganization.RegistrationTypeCode);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestBoletaAndCreditNote()


    [TestMethod]
    public void TestDebitNote()
    {
        var debit = _CreateFactura();
        debit.Type = InvoiceType.DebitNote;
        debit.InvoiceNo = "F001-90";
        debit.CreditNoteReasonCode = "01";
        debit.AddNote("Intereses por mora");
        debit.AddInvoiceReferencedDocument("F001-1234");

        var doc = _Save(debit);
        Assert.AreEqual("DebitNote", doc.DocumentElement!.LocalName);
        Assert.AreEqual("5410.00", _Value(doc, "/*/cac:RequestedMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual("2", _Value(doc, "/*/cac:DebitNoteLine[1]/cbc:DebitedQuantity"));
        Assert.AreEqual("01", _Value(doc, "/*/cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentTypeCode"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);
    } // !TestDebitNote()


    [TestMethod]
    public void TestExportAndDocumentDiscount()
    {
        var export = InvoiceDescriptor.CreateInvoice("F001-500", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.USD);
        _SetSeller(export);
        export.SetBuyer("Acme Inc.", "10001", "New York", "5th Avenue 1", CountryCodes.US);
        export.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, "12-3456789") { RegistrationTypeCode = "0" };
        export.AddTradeLineItem("Café orgánico", netUnitPrice: 12.5m, unitCode: QuantityCodes.KGM, billedQuantity: 1000m, categoryCode: TaxCategoryCodes.G, taxPercent: 0m);
        var doc = _Save(export);
        Assert.AreEqual("0200", _Value(doc, "/*/cbc:InvoiceTypeCode/@listID"), "export of goods");
        Assert.AreEqual("9995", _Value(doc, "/*/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual("40", _Value(doc, "/*/cac:InvoiceLine/cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory/cbc:TaxExemptionReasonCode"));
        Assert.AreEqual("0", _Value(doc, "/*/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID/@schemeID"));
        Assert.AreEqual("12500.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));

        var discounted = _CreateFactura();
        discounted.GetTradeLineItems().RemoveAt(1);
        discounted.AddTradeAllowance(4500m, CurrencyCodes.PEN, 450m, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 18m);
        doc = _Save(discounted);
        Assert.AreEqual("02", _Value(doc, "/*/cac:AllowanceCharge/cbc:AllowanceChargeReasonCode"));
        Assert.AreEqual("4050.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount"), "4500 less the discount");
        Assert.AreEqual("729.00", _Value(doc, "/*/cac:TaxTotal/cbc:TaxAmount"));
        Assert.AreEqual("4779.00", _Value(doc, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);

        var instalments = _CreateFactura();
        instalments.GetTradePaymentTerms().Clear();
        instalments.AddTradePaymentTerms("Cuota 1", new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        instalments.GetTradePaymentTerms()[0].ActualAmount = 2000m;
        instalments.AddTradePaymentTerms("Cuota 2", new DateTime(2027, 2, 10, 0, 0, 0, DateTimeKind.Unspecified));
        instalments.GetTradePaymentTerms()[1].ActualAmount = 3000m;
        doc = _Save(instalments);
        Assert.AreEqual("5000.00", _Value(doc, "/*/cac:PaymentTerms[cbc:PaymentMeansID='Credito']/cbc:Amount"), "the sum of the instalments");
        Assert.AreEqual("3000.00", _Value(doc, "/*/cac:PaymentTerms[cbc:PaymentMeansID='Cuota002']/cbc:Amount"));
        Assert.AreEqual(doc.OuterXml, _Save(_Load(doc)).OuterXml);
        instalments.GetTradePaymentTerms()[1].ActualAmount = 4000m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(instalments), "more than payable");
    } // !TestExportAndDocumentDiscount()


    [TestMethod]
    public void TestRejectsWhatSunatCannotExpress()
    {
        var wrongNumber = _CreateFactura();
        wrongNumber.InvoiceNo = "INV-1";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongNumber));

        var facturaToConsumer = _CreateFactura();
        facturaToConsumer.BuyerTaxRegistration.Clear();
        facturaToConsumer.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, "12345678");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(facturaToConsumer));

        var wrongRate = _CreateFactura();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 19m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var noRuc = _CreateFactura();
        noRuc.SellerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noRuc));

        var creditWithoutCode = _CreateFactura();
        creditWithoutCode.Type = InvoiceType.CreditNote;
        creditWithoutCode.AddNote("Anulación");
        creditWithoutCode.AddInvoiceReferencedDocument("F001-1");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutCode));

        var detraction = _CreateFactura();
        detraction.BusinessProcess = "1001";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(detraction));

        var freeLine = _CreateFactura();
        freeLine.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.Z;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(freeLine));
    } // !TestRejectsWhatSunatCannotExpress()


    [TestMethod]
    public void TestOtherUblIsNotTakenForSunat()
    {
        using var ubl = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\" xmlns:cbc=\"" + _Cbc
            + "\"><cbc:UBLVersionID>2.1</cbc:UBLVersionID><cbc:CustomizationID>urn:cen.eu:en16931:2017</cbc:CustomizationID></Invoice>"));
        Assert.IsFalse(new InvoiceDescriptorSunatReader().IsReadableByThisReaderVersion(ubl));
    } // !TestOtherUblIsNotTakenForSunat()


    private static void _SetSeller(InvoiceDescriptor desc)
    {
        desc.InvoiceIssueTime = "10:30:00";
        desc.SetSeller("Empresa Demo S.A.C.", null, "Lima", "Av. Javier Prado Este 123", CountryCodes.PE);
        desc.Seller.AddressLine3 = "San Isidro";
        desc.Seller.CountrySubdivisionName = "Lima";
        desc.Seller.CityCode = "150131";
        desc.AddSellerTaxRegistration("20100066603", TaxRegistrationSchemeID.FC);
    } // !_SetSeller()


    private static InvoiceDescriptor _CreateFactura()
    {
        var desc = InvoiceDescriptor.CreateInvoice("F001-1234", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.PEN);
        _SetSeller(desc);
        desc.SetBuyer("Cliente Ejemplo S.A.", null, "Lima", "Calle Las Begonias 456", CountryCodes.PE);
        desc.AddBuyerTaxRegistration("20601234567", TaxRegistrationSchemeID.FC);
        var laptop = desc.AddTradeLineItem("Laptop", netUnitPrice: 2500m, unitCode: QuantityCodes.NIU, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 18m,
            sellerAssignedID: "LP-01");
        laptop.AddSpecifiedTradeAllowance(CurrencyCodes.PEN, 5000m, 500m, 10m, "Descuento");
        laptop.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.TST, null, "43211503");
        desc.AddTradeLineItem("Libro", netUnitPrice: 100m, unitCode: QuantityCodes.NIU, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradePaymentTerms("30 días", new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        return desc;
    } // !_CreateFactura()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Sunat);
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
        ns.AddNamespace("cac", _Cac);
        ns.AddNamespace("cbc", _Cbc);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !SunatTests
