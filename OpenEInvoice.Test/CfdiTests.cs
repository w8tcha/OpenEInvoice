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
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the Mexican e-invoice CFDI 4.0
/// </summary>
[TestClass]
public class CfdiTests : TestBase
{
    private const string _Namespace = "http://www.sat.gob.mx/cfd/4";


    [TestMethod]
    public void TestInvoiceIsValidAndRoundTrips()
    {
        var desc = _CreateMexicanInvoice();

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        var root = doc.DocumentElement!;
        Assert.AreEqual("4.0", root.GetAttribute("Version"));
        Assert.AreEqual("A-1042", root.GetAttribute("Folio"));
        Assert.AreEqual("2026-12-01T10:15:00", root.GetAttribute("Fecha"));
        Assert.AreEqual(string.Empty, root.GetAttribute("Sello"), "signing is not part of OpenEInvoice");
        Assert.AreEqual("I", root.GetAttribute("TipoDeComprobante"));
        Assert.AreEqual("03", root.GetAttribute("FormaPago"));
        Assert.AreEqual("PUE", root.GetAttribute("MetodoPago"));
        Assert.AreEqual("42501", root.GetAttribute("LugarExpedicion"));
        Assert.AreEqual("3150.00", root.GetAttribute("SubTotal"));
        Assert.AreEqual("300.00", root.GetAttribute("Descuento"));
        // 3150 - 300 + 343.09 transferred - 353.40 withheld
        Assert.AreEqual("2839.69", root.GetAttribute("Total"));
        Assert.AreEqual("601", _Value(doc, "/cfdi:Comprobante/cfdi:Emisor/@RegimenFiscal"));
        Assert.AreEqual("MCI7306249Y1", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@Rfc"));
        Assert.AreEqual("G03", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@UsoCFDI"));
        Assert.AreEqual("54800", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@DomicilioFiscalReceptor"));
        Assert.AreEqual("80101500", _Value(doc, "//cfdi:Concepto[1]/@ClaveProdServ"));
        Assert.AreEqual("01010101", _Value(doc, "//cfdi:Concepto[2]/@ClaveProdServ"));
        // the line allowance (200) and the share of the document allowance (90 of 100) are the line's discount
        Assert.AreEqual("290.00", _Value(doc, "//cfdi:Concepto[1]/@Descuento"));
        Assert.AreEqual("10.00", _Value(doc, "//cfdi:Concepto[3]/@Descuento"));
        Assert.AreEqual("1710.00", _Value(doc, "//cfdi:Concepto[1]/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado/@Base"));
        Assert.AreEqual("0.106667", _Value(doc, "//cfdi:Concepto[1]/cfdi:Impuestos/cfdi:Retenciones/cfdi:Retencion[@Impuesto='002']/@TasaOCuota"));
        Assert.AreEqual("Cuota", _Value(doc, "//cfdi:Concepto[3]/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado[@Impuesto='003']/@TipoFactor"));
        Assert.AreEqual("15.09", _Value(doc, "//cfdi:Concepto[3]/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado[@Impuesto='003']/@Importe"));
        Assert.AreEqual("Exento", _Value(doc, "//cfdi:Concepto[4]/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado/@TipoFactor"));
        Assert.IsNull(_Value(doc, "//cfdi:Concepto[4]/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado/@TasaOCuota"));
        // the document level charge becomes a concept
        Assert.AreEqual("Flete", _Value(doc, "//cfdi:Concepto[5]/@Descripcion"));
        Assert.AreEqual("328.00", _Value(doc, "/cfdi:Comprobante/cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado[@Impuesto='002' and @TasaOCuota='0.160000']/@Importe"));
        Assert.AreEqual("343.09", _Value(doc, "/cfdi:Comprobante/cfdi:Impuestos/@TotalImpuestosTrasladados"));
        Assert.AreEqual("353.40", _Value(doc, "/cfdi:Comprobante/cfdi:Impuestos/@TotalImpuestosRetenidos"));

        var loaded = _Load(doc);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual("A-1042", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("10:15:00", loaded.InvoiceIssueTime);
        Assert.AreEqual("EKU9003173C9", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("601", loaded.SellerTaxRegime);
        Assert.AreEqual("42501", loaded.Seller.Postcode);
        Assert.AreEqual("603", loaded.BuyerTaxRegime);
        Assert.AreEqual("G03", loaded.BuyerInvoiceUse);
        Assert.AreEqual("30001000000500003416", loaded.SellerCertificateNumber);
        Assert.AreEqual(5, loaded.GetTradeLineItems().Count);
        var line = loaded.GetTradeLineItems()[0];
        Assert.AreEqual("SRV-1", line.SellerAssignedID);
        Assert.AreEqual("80101500", line.DesignatedProductClassifications[0].ClassCode);
        Assert.AreEqual(QuantityCodes.E48, line.UnitCode);
        Assert.AreEqual(1710m, line.LineTotalAmount);
        Assert.AreEqual(290m, line.SpecifiedTradeAllowanceCharges[0].ActualAmount);
        Assert.AreEqual(2, line.AdditionalTaxes.Count);
        Assert.IsTrue(line.AdditionalTaxes.All(t => t.Withheld));
        Assert.AreEqual(TaxTypes.IND, line.AdditionalTaxes[0].TypeCode);
        Assert.AreEqual(171m, line.AdditionalTaxes[0].TaxAmount);
        Assert.AreEqual(TaxTypes.EXC, loaded.GetTradeLineItems()[2].AdditionalTaxes[0].TypeCode);
        Assert.AreEqual(1.5086m, loaded.GetTradeLineItems()[2].AdditionalTaxes[0].PerUnitAmount);
        Assert.AreEqual(TaxCategoryCodes.Z, loaded.GetTradeLineItems()[1].TaxCategoryCode);
        Assert.AreEqual(TaxCategoryCodes.E, loaded.GetTradeLineItems()[3].TaxCategoryCode);
        Assert.AreEqual(2850m, loaded.TaxBasisAmount);
        Assert.AreEqual(343.09m, loaded.TaxTotalAmount);
        Assert.AreEqual(3193.09m, loaded.GrandTotalAmount);
        Assert.AreEqual(2839.69m, loaded.DuePayableAmount, "withholdings reduce the amount payable");
        Assert.AreEqual(PaymentMeansTypeCodes.CreditTransferNonSEPA, loaded.PaymentMeans.TypeCode);

        // written again, the CFDI is the same
        var rewritten = _Save(loaded);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        foreach (var attribute in new[] { "SubTotal", "Descuento", "Total" })
        {
            Assert.AreEqual(root.GetAttribute(attribute), rewritten.DocumentElement!.GetAttribute(attribute), attribute);
        }
        Assert.AreEqual(_Value(doc, "/cfdi:Comprobante/cfdi:Impuestos/@TotalImpuestosRetenidos"), _Value(rewritten, "/cfdi:Comprobante/cfdi:Impuestos/@TotalImpuestosRetenidos"));
    } // !TestInvoiceIsValidAndRoundTrips()


    [TestMethod]
    public void TestCreditNoteRelatesToTheInvoice()
    {
        var desc = _CreateMexicanInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.AddInvoiceReferencedDocument("5fb2822e-396d-4725-8521-cdc4bdd20ccf");
        desc.AddInvoiceReferencedDocument("A-1000");

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("E", doc.DocumentElement!.GetAttribute("TipoDeComprobante"));
        Assert.AreEqual("01", _Value(doc, "/cfdi:Comprobante/cfdi:CfdiRelacionados/@TipoRelacion"));
        Assert.AreEqual(1, doc.SelectNodes("/cfdi:Comprobante/cfdi:CfdiRelacionados/cfdi:CfdiRelacionado", _Namespaces(doc))!.Count, "only fiscal folios (UUID) are written");
        Assert.AreEqual("5FB2822E-396D-4725-8521-CDC4BDD20CCF", _Value(doc, "//cfdi:CfdiRelacionado/@UUID"));
        Assert.AreEqual("2839.69", doc.DocumentElement.GetAttribute("Total"), "amounts are positive");

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("5FB2822E-396D-4725-8521-CDC4BDD20CCF", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteRelatesToTheInvoice()


    [TestMethod]
    public void TestForeignBuyerInForeignCurrency()
    {
        var desc = _CreateMexicanInvoice();
        desc.Currency = CurrencyCodes.USD;
        desc.TaxCurrency = CurrencyCodes.MXN;
        desc.TaxExchangeRate = 17.1234m;
        desc.Buyer = new Party { Name = "Example Corp.", City = "Austin", Postcode = "73301", Country = CountryCodes.US };
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("12-3456789", TaxRegistrationSchemeID.FC);
        desc.BuyerTaxRegime = null;
        desc.AddTradePaymentTerms("30 días", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("USD", doc.DocumentElement!.GetAttribute("Moneda"));
        Assert.AreEqual("17.1234", doc.DocumentElement.GetAttribute("TipoCambio"));
        Assert.AreEqual("99", doc.DocumentElement.GetAttribute("FormaPago"), "a later payment is PPD with FormaPago 99");
        Assert.AreEqual("PPD", doc.DocumentElement.GetAttribute("MetodoPago"));
        Assert.AreEqual("XEXX010101000", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@Rfc"));
        Assert.AreEqual("USA", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@ResidenciaFiscal"));
        Assert.AreEqual("12-3456789", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@NumRegIdTrib"));
        Assert.AreEqual("616", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@RegimenFiscalReceptor"));
        Assert.AreEqual("S01", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@UsoCFDI"));
        Assert.AreEqual("42501", _Value(doc, "/cfdi:Comprobante/cfdi:Receptor/@DomicilioFiscalReceptor"), "the place of issue for foreign buyers");

        var loaded = _Load(doc);
        Assert.AreEqual(CurrencyCodes.USD, loaded.Currency);
        Assert.AreEqual(CurrencyCodes.MXN, loaded.TaxCurrency);
        Assert.AreEqual(17.1234m, loaded.TaxExchangeRate);
        Assert.AreEqual(CountryCodes.US, loaded.Buyer.Country);
        Assert.IsNull(loaded.Buyer.Postcode);
        Assert.AreEqual("12-3456789", loaded.BuyerTaxRegistration[0].No);
    } // !TestForeignBuyerInForeignCurrency()


    [TestMethod]
    public void TestLineNotSubjectToTax()
    {
        var desc = InvoiceDescriptor.CreateInvoice("A-1043", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.MXN);
        var template = _CreateMexicanInvoice();
        desc.Seller = template.Seller;
        desc.SellerTaxRegistration.AddRange(template.SellerTaxRegistration);
        desc.SellerTaxRegime = template.SellerTaxRegime;
        desc.Buyer = template.Buyer;
        desc.BuyerTaxRegistration.AddRange(template.BuyerTaxRegistration);
        desc.BuyerTaxRegime = template.BuyerTaxRegime;
        desc.SellerCertificateNumber = template.SellerCertificateNumber;
        desc.SellerCertificate = template.SellerCertificate;
        desc.AddTradeLineItem("Donativo", netUnitPrice: 1000m, unitCode: QuantityCodes.E48, billedQuantity: 1m, categoryCode: TaxCategoryCodes.O, taxPercent: 0m);
        desc.Taxes.Clear();
        desc.AddApplicableTradeTax(1000m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.O);

        var doc = _Save(desc);

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(doc)));
        Assert.AreEqual("01", _Value(doc, "//cfdi:Concepto/@ObjetoImp"));
        Assert.IsNull(doc.SelectSingleNode("//cfdi:Impuestos", _Namespaces(doc)));
        Assert.AreEqual("1000.00", doc.DocumentElement!.GetAttribute("Total"));

        var loaded = _Load(doc);
        Assert.AreEqual(TaxCategoryCodes.O, loaded.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(TaxCategoryCodes.O, loaded.Taxes[0].CategoryCode);
        Assert.AreEqual(1000m, loaded.GrandTotalAmount);
    } // !TestLineNotSubjectToTax()


    [TestMethod]
    public void TestRejectsWhatCfdiCannotExpress()
    {
        var selfBilled = _CreateMexicanInvoice();
        selfBilled.Type = InvoiceType.SelfBilledInvoice;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(selfBilled));

        var noRfc = _CreateMexicanInvoice();
        noRfc.SellerTaxRegistration.Clear();
        noRfc.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noRfc));

        var noRegime = _CreateMexicanInvoice();
        noRegime.SellerTaxRegime = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noRegime));

        var mexicanBuyerWithoutRfc = _CreateMexicanInvoice();
        mexicanBuyerWithoutRfc.BuyerTaxRegistration.Clear();
        Assert.ThrowsExactly<MissingDataException>(() => _Save(mexicanBuyerWithoutRfc));

        var reverseCharge = _CreateMexicanInvoice();
        reverseCharge.GetTradeLineItems()[1].TaxCategoryCode = TaxCategoryCodes.AE;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(reverseCharge));

        var noExchangeRate = _CreateMexicanInvoice();
        noExchangeRate.Currency = CurrencyCodes.USD;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noExchangeRate));

        var allowanceWithoutLine = _CreateMexicanInvoice();
        allowanceWithoutLine.AddTradeAllowance(null, CurrencyCodes.MXN, 10m, "Descuento", TaxTypes.VAT, TaxCategoryCodes.S, 8m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(allowanceWithoutLine));
    } // !TestRejectsWhatCfdiCannotExpress()


    [TestMethod]
    public void TestSchemaRequiresTheCertificate()
    {
        var desc = _CreateMexicanInvoice();
        desc.SellerCertificateNumber = null;
        desc.SellerCertificate = null;

        var doc = _Save(desc);

        Assert.IsFalse(doc.DocumentElement!.HasAttribute("NoCertificado"), "added by the signing software");
        Assert.AreNotEqual(0, _Validate(doc).Count);
    } // !TestSchemaRequiresTheCertificate()


    [TestMethod]
    public void TestStampedSampleIsReadAndRewritten()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\documentation\cfdi\4.0\samples\cfdi40-valid.xml");
        var original = new XmlDocument();
        original.Load(path);

        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(InvoiceType.Invoice, desc.Type);
        Assert.AreEqual(_Value(original, "/cfdi:Comprobante/cfdi:Emisor/@Nombre"), desc.Seller.Name);
        Assert.AreEqual(_Value(original, "/cfdi:Comprobante/cfdi:Receptor/@Rfc"), desc.BuyerTaxRegistration[0].No);
        Assert.AreEqual(original.SelectNodes("//cfdi:Concepto", _Namespaces(original))!.Count, desc.GetTradeLineItems().Count);
        Assert.AreEqual(_Number(original.DocumentElement!.GetAttribute("Total")), desc.DuePayableAmount);
        Assert.AreEqual(TaxCategoryCodes.S, desc.Taxes[0].CategoryCode);
        Assert.AreEqual(16m, desc.Taxes[0].Percent);

        var rewritten = _Save(desc);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _Validate(rewritten)));
        foreach (var attribute in new[] { "SubTotal", "Descuento", "Total", "LugarExpedicion" })
        {
            Assert.AreEqual(original.DocumentElement.GetAttribute(attribute), rewritten.DocumentElement!.GetAttribute(attribute), attribute);
        }
    } // !TestStampedSampleIsReadAndRewritten()


    [TestMethod]
    public void TestCfdi33IsReadAndOtherTypesAreRejected()
    {
        var xml = _Xml(_Save(_CreateMexicanInvoice()));

        var cfdi33 = xml.Replace(_Namespace, "http://www.sat.gob.mx/cfd/3").Replace("Version=\"4.0\"", "Version=\"3.3\"");
        var loaded = _Load(cfdi33);
        Assert.AreEqual("A-1042", loaded.InvoiceNo);
        Assert.AreEqual(5, loaded.GetTradeLineItems().Count);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(stream));

        var payment = xml.Replace("TipoDeComprobante=\"I\"", "TipoDeComprobante=\"P\"");
        Assert.ThrowsExactly<UnsupportedException>(() => _Load(payment));
    } // !TestCfdi33IsReadAndOtherTypesAreRejected()


    private static InvoiceDescriptor _CreateMexicanInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("A-1042", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.MXN);
        desc.InvoiceIssueTime = "10:15:00";
        desc.SetSeller("ESCUELA KEMPER URGATE", "42501", "Pachuca", "Av. Juárez 10", CountryCodes.MX);
        desc.AddSellerTaxRegistration("EKU9003173C9", TaxRegistrationSchemeID.VA);
        desc.SellerTaxRegime = "601";
        desc.SellerCertificateNumber = "30001000000500003416";
        desc.SellerCertificate = "TUlJRg==";
        desc.SetBuyer("MUNICIPIO DE CUAUTITLAN IZCALLI", "54800", "Cuautitlán Izcalli", "Calle 1", CountryCodes.MX);
        desc.AddBuyerTaxRegistration("MCI7306249Y1", TaxRegistrationSchemeID.VA);
        desc.BuyerTaxRegime = "603";
        var service = desc.AddTradeLineItem("Servicio de consultoría", netUnitPrice: 1000m, unitCode: QuantityCodes.E48, billedQuantity: 2m, lineTotalAmount: 1800m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m, sellerAssignedID: "SRV-1");
        service.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.TST, null, "80101500");
        service.AddSpecifiedTradeAllowance(CurrencyCodes.MXN, 2000m, 200m, "Descuento");
        service.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.IND, Percent = 10m, Withheld = true });
        service.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, Percent = 10.6667m, Withheld = true });
        desc.AddTradeLineItem("Libro", netUnitPrice: 300m, unitCode: QuantityCodes.H87, billedQuantity: 1m, categoryCode: TaxCategoryCodes.Z, taxPercent: 0m);
        var drink = desc.AddTradeLineItem("Refresco", netUnitPrice: 20m, unitCode: QuantityCodes.LTR, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 16m);
        drink.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.EXC, PerUnitAmount = 1.5086m });
        desc.AddTradeLineItem("Curso", netUnitPrice: 500m, unitCode: QuantityCodes.E48, billedQuantity: 1m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeAllowance(null, CurrencyCodes.MXN, 100m, "Descuento comercial", TaxTypes.VAT, TaxCategoryCodes.S, 16m);
        desc.AddTradeCharge(null, CurrencyCodes.MXN, 150m, "Flete", TaxTypes.VAT, TaxCategoryCodes.S, 16m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms("Contado");
        desc.AddApplicableTradeTax(2050m, 16m, 328m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(300m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        desc.AddApplicableTradeTax(500m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        desc.SetTotals(lineTotalAmount: 2800m, allowanceTotalAmount: 100m, chargeTotalAmount: 150m, taxBasisAmount: 2850m, taxTotalAmount: 328m, grandTotalAmount: 3178m, duePayableAmount: 3178m);
        return desc;
    } // !_CreateMexicanInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Cfdi);
        var doc = new XmlDocument();
        doc.Load(stream);
        return doc;
    } // !_Save()


    private static string _Xml(XmlDocument doc)
    {
        using var stream = new MemoryStream();
        doc.Save(stream);
        return new UTF8Encoding(false).GetString(stream.ToArray()).TrimStart('﻿');
    } // !_Xml()


    private static InvoiceDescriptor _Load(XmlDocument doc) => _Load(_Xml(doc));


    private static InvoiceDescriptor _Load(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return InvoiceDescriptor.Load(stream);
    } // !_Load()


    private static XmlNamespaceManager _Namespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cfdi", _Namespace);
        return ns;
    } // !_Namespaces()


    private static string? _Value(XmlDocument doc, string xpath) => doc.SelectSingleNode(xpath, _Namespaces(doc))?.Value;


    private static decimal? _Number(string? value) => string.IsNullOrEmpty(value) ? null : decimal.Parse(value, CultureInfo.InvariantCulture);


    private static List<string> _Validate(XmlDocument doc)
    {
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\documentation\cfdi\4.0\xsd\4\cfdv40.xsd"));
        doc.Schemas = schemas;
        var errors = new List<string>();
        doc.Validate((sender, args) => errors.Add(args.Message));
        return errors;
    } // !_Validate()
} // !CfdiTests
