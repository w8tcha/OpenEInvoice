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
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Schema;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for Peppol BIS Billing 3.0 (UBL)
/// </summary>
[TestClass]
public class PeppolTests : TestBase
{
    private const string PeppolID = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    private const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

    private static readonly Lazy<string> _UblSchemaFolder = new(_ExtractUblSchemas);


    [TestMethod]
    public void TestWritesPeppolIdentifiersAndValidSchema()
    {
        var desc = _CreatePeppolInvoice();

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(PeppolID, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("urn:fdc:peppol.eu:2017:poacc:billing:01:1.0", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestWritesPeppolIdentifiersAndValidSchema()


    [TestMethod]
    public void TestCreditNoteIsValidAgainstSchema()
    {
        var desc = _CreatePeppolInvoice();
        desc.Type = InvoiceType.CreditNote;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("CreditNote", doc.DocumentElement!.LocalName);
        Assert.AreEqual(PeppolID, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestCreditNoteIsValidAgainstSchema()


    [TestMethod]
    public void TestXRechnungUblIsValidAgainstSchema()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.XRechnung;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
    } // !TestXRechnungUblIsValidAgainstSchema()


    [TestMethod]
    public void TestRoundTripKeepsPeppolProfile()
    {
        var desc = _CreatePeppolInvoice();

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.Peppol, ZUGFeRDFormats.UBL);
        ms.Position = 0;
        var loaded = InvoiceDescriptor.Load(ms);

        Assert.AreEqual(Profile.Peppol, loaded.Profile);
        Assert.AreEqual(desc.InvoiceNo, loaded.InvoiceNo);
        Assert.AreEqual(desc.ReferenceOrderNo, loaded.ReferenceOrderNo);
        Assert.AreEqual(desc.SellerElectronicAddress.Address, loaded.SellerElectronicAddress.Address);
        Assert.AreEqual(desc.BuyerElectronicAddress.Address, loaded.BuyerElectronicAddress.Address);
        Assert.AreEqual(desc.TradeLineItems.Count, loaded.TradeLineItems.Count);
    } // !TestRoundTripKeepsPeppolProfile()


    [TestMethod]
    [DataRow(PeppolID, Profile.Peppol)]
    [DataRow(PeppolID + "#compliant#urn:www.difi.no:ehf:ver3.0", Profile.Peppol)] // national Peppol specification (EHF)
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", Profile.XRechnung)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2", Profile.XRechnung)]
    [DataRow("urn:cen.eu:en16931:2017", Profile.XRechnung)] // plain EN 16931 stays writable as UBL
    public void TestReaderMapsSpecificationIdentifier(string customizationID, Profile expected)
    {
        var doc = _SaveAsUbl(_CreatePeppolInvoice());
        doc.SelectSingleNode("/*/cbc:CustomizationID", _NamespaceManager(doc))!.InnerText = customizationID;

        var ms = new MemoryStream(Encoding.UTF8.GetBytes(doc.OuterXml));
        var loaded = InvoiceDescriptor.Load(ms);

        Assert.AreEqual(expected, loaded.Profile);
    } // !TestReaderMapsSpecificationIdentifier()


    [TestMethod]
    public void TestCiiIsNotSupported()
    {
        var desc = _CreatePeppolInvoice();

        Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.Peppol, ZUGFeRDFormats.CII));
    } // !TestCiiIsNotSupported()


    [TestMethod]
    public void TestUblWithOtherProfileIsNotSupported()
    {
        var desc = InvoiceProvider.CreateInvoice();

        var ex = Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UBL));
        StringAssert.Contains(ex.Message, nameof(Profile.Peppol));
    } // !TestUblWithOtherProfileIsNotSupported()


    [TestMethod]
    public void TestBuyerOrOrderReferenceIsRequired()
    {
        var desc = _CreatePeppolInvoice();
        desc.ReferenceOrderNo = null;
        desc.OrderNo = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "PEPPOL-EN16931-R003");

        desc.OrderNo = "PO-4711";
        _SaveAsUbl(desc); // the purchase order reference is enough
    } // !TestBuyerOrOrderReferenceIsRequired()


    [TestMethod]
    public void TestElectronicAddressesAreRequired()
    {
        var desc = _CreatePeppolInvoice();
        desc.BuyerElectronicAddress = null;
        StringAssert.Contains(Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc)).Message, "PEPPOL-EN16931-R010");

        desc = _CreatePeppolInvoice();
        desc.SellerElectronicAddress = null;
        StringAssert.Contains(Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc)).Message, "PEPPOL-EN16931-R020");
    } // !TestElectronicAddressesAreRequired()


    [TestMethod]
    public void TestSeveralNotesOnlyBetweenGermanParties()
    {
        var desc = _CreatePeppolInvoice();
        Assert.IsTrue(desc.Notes.Count > 1);
        _SaveAsUbl(desc); // seller and buyer of the test invoice are German

        desc.Buyer.Country = CountryCodes.NL;
        StringAssert.Contains(Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc)).Message, "PEPPOL-EN16931-R002");
    } // !TestSeveralNotesOnlyBetweenGermanParties()


    [TestMethod]
    public void TestDirectDebitNeedsMandateReference()
    {
        var desc = _CreatePeppolInvoice();
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPADirectDebit, "Lastschrift");

        StringAssert.Contains(Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc)).Message, "PEPPOL-EN16931-R061");

        desc.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "REF-1");
        _SaveAsUbl(desc);
    } // !TestDirectDebitNeedsMandateReference()


    [TestMethod]
    [DataRow(Profile.Peppol)]
    [DataRow(Profile.XRechnung)]
    public void TestPriceChargeIsNotWritten(Profile profile)
    {
        var desc = _CreatePeppolInvoice();
        desc.Profile = profile;
        var item = desc.TradeLineItems[0];
        item.AddTradeCharge(CurrencyCodes.EUR, 10m, 1m, "Zuschlag");
        item.AddTradeAllowance(CurrencyCodes.EUR, 10m, 2m, "Rabatt");

        var doc = _SaveAsUbl(desc);
        var nsmgr = _NamespaceManager(doc);

        var priceAllowances = doc.SelectNodes("//cac:InvoiceLine[1]/cac:Price/cac:AllowanceCharge", nsmgr)!;
        Assert.AreEqual(1, priceAllowances.Count);
        Assert.AreEqual("false", priceAllowances[0]!.SelectSingleNode("cbc:ChargeIndicator", nsmgr)!.InnerText);
        Assert.AreEqual("2.00", priceAllowances[0]!.SelectSingleNode("cbc:Amount", nsmgr)!.InnerText);
    } // !TestPriceChargeIsNotWritten()


    [TestMethod]
    public void TestMissingBaseAmountStaysMissing()
    {
        // a base amount without percentage violates PEPPOL-EN16931-R042, so none may be invented when reading
        var desc = _CreatePeppolInvoice();
        desc.AddTradeCharge(null, CurrencyCodes.EUR, 5m, "Versicherung", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        desc.TradeLineItems[0].AddSpecifiedTradeAllowance(CurrencyCodes.EUR, null, 1m, "Treuerabatt");

        var loaded = _Reload(desc);
        var doc = _SaveAsUbl(loaded);

        Assert.IsNull(loaded.TradeAllowanceCharges.Single(c => c.Reason == "Versicherung").BasisAmount);
        Assert.IsNull(loaded.TradeLineItems[0].GetSpecifiedTradeAllowances().Single(c => c.Reason == "Treuerabatt").BasisAmount);
        Assert.AreEqual(0, doc.SelectNodes("//cac:AllowanceCharge[cbc:AllowanceChargeReason='Versicherung' or cbc:AllowanceChargeReason='Treuerabatt']/cbc:BaseAmount", _NamespaceManager(doc))!.Count);
    } // !TestMissingBaseAmountStaysMissing()


    [TestMethod]
    public void TestEachClassificationCodeHasOwnElement()
    {
        var desc = _CreatePeppolInvoice();
        var item = desc.TradeLineItems[0];
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.MP, classCode: "12344321");
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.STI, classCode: "65434568");

        var doc = _SaveAsUbl(desc);
        var classifications = doc.SelectNodes("//cac:InvoiceLine[1]/cac:Item/cac:CommodityClassification", _NamespaceManager(doc))!;

        Assert.AreEqual(2, classifications.Count); // PEPPOL-EN16931-R246: one ItemClassificationCode each
        Assert.AreEqual(2, _Reload(desc).TradeLineItems[0].GetDesignatedProductClassifications().Count);
    } // !TestEachClassificationCodeHasOwnElement()


    [TestMethod]
    [DataRow(Profile.Peppol, "TAX")]
    [DataRow(Profile.XRechnung, "ID")]
    public void TestLocalTaxRegistrationScheme(Profile profile, string expectedScheme)
    {
        var desc = _CreatePeppolInvoice();
        desc.Profile = profile;
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("Foretaksregisteret", TaxRegistrationSchemeID.FC);

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(expectedScheme, _Value(doc, "//cac:AccountingSupplierParty//cac:PartyTaxScheme[cbc:CompanyID='Foretaksregisteret']/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual(TaxRegistrationSchemeID.FC, _Reload(desc).SellerTaxRegistration.Single().SchemeID);
    } // !TestLocalTaxRegistrationScheme()


    [TestMethod]
    public void TestTradingNameWithoutLegalEntityIsRead()
    {
        var doc = _SaveAsUbl(_CreatePeppolInvoice());
        var nsmgr = _NamespaceManager(doc);
        var party = doc.SelectSingleNode("//cac:AccountingSupplierParty/cac:Party", nsmgr)!;
        var legalEntity = party.SelectSingleNode("cac:PartyLegalEntity", nsmgr)!;
        party.RemoveChild(legalEntity);
        var partyName = doc.CreateElement("cac", "PartyName", Cac);
        var name = doc.CreateElement("cbc", "Name", Cbc);
        name.InnerText = "Handelsname GmbH";
        partyName.AppendChild(name);
        party.InsertAfter(partyName, party.SelectSingleNode("cac:PartyIdentification[last()]", nsmgr) ?? party.SelectSingleNode("cbc:EndpointID", nsmgr));

        var loaded = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(doc.OuterXml)));

        Assert.AreEqual("Handelsname GmbH", loaded.Seller.SpecifiedLegalOrganization?.TradingBusinessName); // BT-28
        Assert.AreEqual("Handelsname GmbH", _Value(_SaveAsUbl(loaded), "//cac:AccountingSupplierParty/cac:Party/cac:PartyName/cbc:Name"));
    } // !TestTradingNameWithoutLegalEntityIsRead()


    internal static InvoiceDescriptor _Reload(InvoiceDescriptor desc)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, desc.Profile, ZUGFeRDFormats.UBL);
        ms.Position = 0;
        return InvoiceDescriptor.Load(ms);
    } // !_Reload()


    private static InvoiceDescriptor _CreatePeppolInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.Peppol;
        return desc;
    } // !_CreatePeppolInvoice()


    internal static XmlDocument _SaveAsUbl(InvoiceDescriptor desc)
    {
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, desc.Profile, ZUGFeRDFormats.UBL);
        ms.Position = 0;
        var doc = new XmlDocument();
        doc.Load(ms);
        return doc;
    } // !_SaveAsUbl()


    internal static XmlNamespaceManager _NamespaceManager(XmlDocument doc)
    {
        var nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("cbc", Cbc);
        nsmgr.AddNamespace("cac", Cac);
        return nsmgr;
    } // !_NamespaceManager()


    internal static string? _Value(XmlDocument doc, string xpath)
    {
        return doc.SelectSingleNode(xpath, _NamespaceManager(doc))?.InnerText;
    } // !_Value()


    internal static List<string> _ValidateAgainstUblSchema(XmlDocument doc)
    {
        var mainDoc = doc.DocumentElement!.LocalName == "CreditNote" ? "UBL-CreditNote-2.1.xsd" : "UBL-Invoice-2.1.xsd";
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        using (var reader = XmlReader.Create(Path.Combine(_UblSchemaFolder.Value, "maindoc", mainDoc),
                   new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = new XmlUrlResolver() }))
        {
            schemas.Add(null, reader);
        }

        doc.Schemas = schemas;
        var validationErrors = new List<string>();
        doc.Validate((sender, args) => validationErrors.Add(args.Message));
        return validationErrors;
    } // !_ValidateAgainstUblSchema()


    /// <summary>
    /// The UBL 2.1 schemas ship with the bundled XRechnung validator configuration
    /// </summary>
    private static string _ExtractUblSchemas()
    {
        var zipPath = _makeSurePathIsCrossPlatformCompatible(
            @"..\..\..\..\..\documentation\xRechnung\XRechnung 3.0.2\xrechnung-3.0.2-validator-configuration-2026-08-31.zip");
        const string prefix = "resources/ubl/2.1/xsd/";
        var target = Path.Combine(Path.GetTempPath(), "OpenEInvoice.Test", "ubl-2.1-xsd");

        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith(prefix) && e.FullName.EndsWith(".xsd")))
        {
            var file = Path.Combine(target, entry.FullName[prefix.Length..]);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            entry.ExtractToFile(file, overwrite: true);
        }

        return target;
    } // !_ExtractUblSchemas()
}
