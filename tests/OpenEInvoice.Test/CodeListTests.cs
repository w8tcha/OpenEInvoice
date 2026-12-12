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
using System.Text;
using System.Text.RegularExpressions;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the handling of code lists: unknown codes must never turn into an unrelated enum member.
/// </summary>
[TestClass]
public class CodeListTests : TestBase
{
    private const string ZUGFeRD1Path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Einfach.xml";
    private const string ZUGFeRD20Path = @"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_EN16931_SEPA_Prenotification.xml";
    private const string ZUGFeRD23Path = @"..\..\..\..\..\demodata\zugferd21\zugferd_2p1_EN16931_SEPA_Prenotification.xml";
    private const string UBLPath = @"..\..\..\..\..\demodata\xRechnung\xRechnung UBL.xml";


    private static string _ReadDemo(string path)
    {
        return File.ReadAllText(_makeSurePathIsCrossPlatformCompatible(path));
    } // !_ReadDemo()


    private static InvoiceDescriptor _Load(string xml)
    {
        return InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
    } // !_Load()


    private static InvoiceDescriptor _LoadModified(string path, string oldValue, string newValue)
    {
        var xml = _ReadDemo(path);
        Assert.Contains(oldValue, xml);
        return _Load(xml.Replace(oldValue, newValue));
    } // !_LoadModified()


    private static string _SaveToString(InvoiceDescriptor desc, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        var ms = new MemoryStream();
        desc.Save(ms, version, profile, format);
        return Encoding.UTF8.GetString(ms.ToArray());
    } // !_SaveToString()


    [TestMethod]
    public void StringToEnumReturnsUnknownMemberIfDefined()
    {
        Assert.AreEqual(CurrencyCodes.Unknown, "XYZ".StringToEnum<CurrencyCodes>());
        Assert.AreEqual(CurrencyCodes.Unknown, ((string)null!).StringToEnum<CurrencyCodes>());
        Assert.AreEqual(InvoiceType.Unknown, "999".StringToEnum<InvoiceType>());
        Assert.AreEqual(InvoiceType.Unknown, "".StringToEnum<InvoiceType>());
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, "XX".StringToEnum<TaxRegistrationSchemeID>());

        // enums without Unknown member keep the default fallback
        Assert.AreEqual(default, "XX".StringToEnum<ZUGFeRDVersion>());
    }


    [TestMethod]
    public void UnknownMembersHaveNoCodeAndDoNotCollide()
    {
        // the default (first) members are AED and RequestForPayment, unknown codes must not end up there
        Assert.AreNotEqual(default(CurrencyCodes), "XYZ".StringToEnum<CurrencyCodes>());
        Assert.AreNotEqual(default(InvoiceType), "999".StringToEnum<InvoiceType>());
        Assert.AreEqual(1, Enum.GetValues<CurrencyCodes>().Count(c => (int)c == (int)CurrencyCodes.Unknown));
        Assert.AreEqual(1, Enum.GetValues<InvoiceType>().Count(c => (int)c == (int)InvoiceType.Unknown));
        Assert.IsNull(typeof(CurrencyCodes).GetField(nameof(CurrencyCodes.Unknown))!.GetCustomAttributes(typeof(EnumStringValueAttribute), false).FirstOrDefault());
        Assert.IsNull(typeof(InvoiceType).GetField(nameof(InvoiceType.Unknown))!.GetCustomAttributes(typeof(EnumStringValueAttribute), false).FirstOrDefault());
    }


    [TestMethod]
    [DataRow(ZUGFeRD1Path, "<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>")]
    [DataRow(ZUGFeRD20Path, "<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>")]
    [DataRow(ZUGFeRD23Path, "<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>")]
    [DataRow(UBLPath, "<cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode>")]
    public void UnknownOrMissingCurrencyIsReadAsUnknown(string path, string currencyElement)
    {
        var unknown = _LoadModified(path, currencyElement, currencyElement.Replace("EUR", "XYZ"));
        Assert.AreEqual(CurrencyCodes.Unknown, unknown.Currency);

        var missing = _LoadModified(path, currencyElement, "");
        Assert.AreEqual(CurrencyCodes.Unknown, missing.Currency);
    }


    [TestMethod]
    [DataRow(ZUGFeRD1Path, "<ram:TypeCode>380</ram:TypeCode>")]
    [DataRow(ZUGFeRD20Path, "<ram:TypeCode>380</ram:TypeCode>")]
    [DataRow(ZUGFeRD23Path, "<ram:TypeCode>380</ram:TypeCode>")]
    [DataRow(UBLPath, "<cbc:InvoiceTypeCode>380</cbc:InvoiceTypeCode>")]
    public void UnknownInvoiceTypeIsReadAsUnknown(string path, string typeElement)
    {
        var desc = _LoadModified(path, typeElement, typeElement.Replace("380", "999"));
        Assert.AreEqual(InvoiceType.Unknown, desc.Type);
        Assert.AreNotEqual(InvoiceType.RequestForPayment, desc.Type);
    }


    [TestMethod]
    [DataRow(ZUGFeRD20Path)]
    [DataRow(ZUGFeRD23Path)]
    public void UnknownTaxRegistrationSchemeIsReadAsUnknown(string path)
    {
        var desc = _LoadModified(path, "<ram:ID schemeID=\"VA\">DE123456789</ram:ID>", "<ram:ID schemeID=\"XX\">DE123456789</ram:ID>");

        var registration = desc.SellerTaxRegistration.Single(r => r.No == "DE123456789");
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, registration.SchemeID);
    }


    [TestMethod]
    public void UnknownTransportModeIsReadAsNull()
    {
        var xml = _ReadDemo(ZUGFeRD23Path).Replace("<ram:ApplicableHeaderTradeDelivery>",
            "<ram:ApplicableHeaderTradeDelivery><ram:RelatedSupplyChainConsignment><ram:SpecifiedLogisticsTransportMovement><ram:ModeCode>99</ram:ModeCode></ram:SpecifiedLogisticsTransportMovement></ram:RelatedSupplyChainConsignment>");
        var desc = _Load(xml);
        Assert.IsNull(desc.TransportMode);
    }


    [TestMethod]
    public void MissingUblTaxSchemeIsReadAsNullAndWrittenAsVat()
    {
        var xml = _ReadDemo(UBLPath);
        // remove all tax scheme IDs (party tax schemes, VAT breakdown, line tax categories)
        var withoutSchemes = Regex.Replace(xml, @"<cac:TaxScheme>\s*<cbc:ID>VAT</cbc:ID>\s*</cac:TaxScheme>", "<cac:TaxScheme></cac:TaxScheme>");
        Assert.AreNotEqual(xml, withoutSchemes);

        var desc = _Load(withoutSchemes);
        Assert.IsNotEmpty(desc.Taxes);
        Assert.IsTrue(desc.Taxes.All(t => t.TypeCode == null), "missing tax scheme must not become AAA");
        Assert.IsTrue(desc.GetTradeLineItems().All(l => l.TaxType == null), "missing line tax scheme must not become AAA");
        Assert.IsTrue(desc.SellerTaxRegistration.All(r => r.SchemeID == TaxRegistrationSchemeID.Unknown), "missing party tax scheme must not become FC");

        var output = _SaveToString(desc, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.DoesNotContain("Unknown", output);
        var reloaded = _Load(output);
        Assert.IsTrue(reloaded.Taxes.All(t => t.TypeCode == TaxTypes.VAT));
        Assert.IsTrue(reloaded.GetTradeLineItems().All(l => l.TaxType == TaxTypes.VAT));
        Assert.AreEqual(desc.SellerTaxRegistration.Single().No, reloaded.SellerTaxRegistration.Single().No);
    }


    [TestMethod]
    public void UnknownUblTaxSchemeIsReadAsNull()
    {
        var xml = _ReadDemo(UBLPath);
        var modified = Regex.Replace(xml, @"(<cac:TaxCategory>\s*<cbc:ID>S</cbc:ID>\s*<cbc:Percent>19</cbc:Percent>\s*<cac:TaxScheme>\s*<cbc:ID>)VAT(</cbc:ID>)", "${1}XYZ${2}");
        Assert.AreNotEqual(xml, modified);

        var desc = _Load(modified);
        Assert.IsTrue(desc.Taxes.Any(t => t.TypeCode == null));
        Assert.IsFalse(desc.Taxes.Any(t => t.TypeCode == TaxTypes.AAA));
    }


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void TaxRegistrationWithUnknownSchemeIsWrittenWithoutScheme(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("DE999999999", TaxRegistrationSchemeID.Unknown);

        var output = _SaveToString(desc, version, profile, format);

        Assert.DoesNotContain("Unknown", output);
        Assert.Contains("DE999999999", output);
        if (format == ZUGFeRDFormats.CII)
        {
            Assert.Contains("<ram:ID>DE999999999</ram:ID>", output);
        }

        var reloaded = _Load(output);
        var registration = reloaded.SellerTaxRegistration.Single(r => r.No == "DE999999999");
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, registration.SchemeID);
    }


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void SavingWithUnknownCurrencyThrows(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Currency = CurrencyCodes.Unknown;

        var path = Path.Combine(Path.GetTempPath(), $"oei-codes-{Guid.NewGuid():N}.xml");
        try
        {
            var ex = Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(path, version, profile, format));
            Assert.Contains("currency", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void SavingWithUnknownInvoiceTypeThrows(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.Unknown;

        var path = Path.Combine(Path.GetTempPath(), $"oei-codes-{Guid.NewGuid():N}.xml");
        try
        {
            var ex = Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(path, version, profile, format));
            Assert.Contains("Invoice type", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }


    [TestMethod]
    public void ValidateRejectsUnknownTaxCurrencyAndExchangeCurrency()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var writer = new InvoiceDescriptor23Writer();
        Assert.IsTrue(writer.Validate(desc, false));

        desc.TaxCurrency = CurrencyCodes.Unknown;
        Assert.IsFalse(writer.Validate(desc, false));
        Assert.ThrowsExactly<UnsupportedException>(() => writer.Validate(desc, true));

        desc.TaxCurrency = CurrencyCodes.USD;
        desc.TaxApplicableTradeCurrencyExchange = new TradeCurrencyExchange(CurrencyCodes.Unknown, CurrencyCodes.USD, 1.1m);
        Assert.IsFalse(writer.Validate(desc, false));

        Assert.IsFalse(new InvoiceDescriptor1Writer().Validate(new InvoiceDescriptor { Currency = CurrencyCodes.Unknown }, false));
        Assert.IsFalse(new InvoiceDescriptor20Writer().Validate(new InvoiceDescriptor { Type = InvoiceType.Unknown }, false));
    }


    [TestMethod]
    public void ReferenceTypeCodesKeepTheirValuesAndAreComplete()
    {
        // members defined before the list was completed keep their numeric values
        Assert.AreEqual(0, (int)"AAA".StringToEnum<ReferenceTypeCodes>());
        Assert.AreEqual(37, (int)"VN".StringToEnum<ReferenceTypeCodes>());
        Assert.AreEqual(818, Enum.GetValues<ReferenceTypeCodes>().Length);
        Assert.AreEqual(ReferenceTypeCodes.BD, "BD".StringToNullableEnum<ReferenceTypeCodes>());
        Assert.AreEqual("AAD", ReferenceTypeCodes.AAD.EnumToString());
    }


    [TestMethod]
    [DataRow(ReferenceTypeCodes.AAD, ZUGFeRDFormats.CII)]
    [DataRow(ReferenceTypeCodes.BD, ZUGFeRDFormats.CII)]
    [DataRow(ReferenceTypeCodes.AAD, ZUGFeRDFormats.UBL)]
    [DataRow(ReferenceTypeCodes.BD, ZUGFeRDFormats.UBL)]
    public void NewReferenceTypeCodesRoundTrip(ReferenceTypeCodes code, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.AddAdditionalReferencedDocument("REF-4711", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, referenceTypeCode: code);

        var output = _SaveToString(desc, ZUGFeRDVersion.Version23, format == ZUGFeRDFormats.UBL ? Profile.XRechnung : Profile.Comfort, format);
        var reloaded = _Load(output);

        var document = reloaded.GetAdditionalReferencedDocuments().Single(d => d.ID == "REF-4711");
        Assert.AreEqual(code, document.ReferenceTypeCode);
    }


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version20)]
    [DataRow(ZUGFeRDVersion.Version23)]
    public void CustomsInvoiceTypeRoundTripsThroughCII(ZUGFeRDVersion version)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Type = InvoiceType.CustomsInvoice;

        var output = _SaveToString(desc, version, Profile.Comfort);
        Assert.Contains("<ram:TypeCode>935</ram:TypeCode>", output);
        Assert.AreEqual(InvoiceType.CustomsInvoice, _Load(output).Type);
    }


    [TestMethod]
    public void CustomsInvoiceTypeIsReadFromUBL()
    {
        // UBL is written for XRechnung only, where BR-DE-17 does not allow 935, so only reading is checked
        var desc = _LoadModified(UBLPath, "<cbc:InvoiceTypeCode>380</cbc:InvoiceTypeCode>", "<cbc:InvoiceTypeCode>935</cbc:InvoiceTypeCode>");
        Assert.AreEqual(InvoiceType.CustomsInvoice, desc.Type);
    }


    [TestMethod]
    [DataRow("CNH")]
    [DataRow("HRK")]
    [DataRow("XCG")]
    public void NewCurrencyCodesAreReadAndWritten(string code)
    {
        var xml = _ReadDemo(ZUGFeRD23Path).Replace("currencyID=\"EUR\"", $"currencyID=\"{code}\"")
            .Replace("<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>", $"<ram:InvoiceCurrencyCode>{code}</ram:InvoiceCurrencyCode>");
        var desc = _Load(xml);
        Assert.AreEqual(code, desc.Currency.EnumToString());

        var output = _SaveToString(desc, ZUGFeRDVersion.Version23, Profile.Comfort);
        Assert.Contains($"<ram:InvoiceCurrencyCode>{code}</ram:InvoiceCurrencyCode>", output);

        var ubl = InvoiceProvider.CreateInvoice();
        ubl.Currency = desc.Currency;
        Assert.AreEqual(desc.Currency, _Load(_SaveToString(ubl, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)).Currency);
    }


    [TestMethod]
    public void CurrencyCodesKeepTheirValues()
    {
        Assert.AreEqual(0, (int)"AED".StringToEnum<CurrencyCodes>());
        Assert.AreEqual(177, (int)"ZWG".StringToEnum<CurrencyCodes>());
        Assert.AreEqual(-1, (int)"???".StringToEnum<CurrencyCodes>());
        var codes = Enum.GetValues<CurrencyCodes>().Where(c => c != CurrencyCodes.Unknown).Select(c => c.EnumToString()).ToList();
        Assert.AreEqual(codes.Count, codes.Distinct().Count());
    }


    [TestMethod]
    public void DeprecatedLeitwegIdSchemeIsReadFromRealInvoice()
    {
        var desc = InvoiceDescriptor.Load(_makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\..\demodata\xRechnung\non_rsm_zugferd-invoice.xml"));
        Assert.AreEqual(ElectronicAddressSchemeIdentifiers.GermanLeitwegId, desc.BuyerElectronicAddress.ElectronicAddressSchemeID);
        Assert.AreEqual("04 0 11 000 - 12345 12345 - 35", desc.BuyerElectronicAddress.Address);
    }


    [TestMethod]
    [DataRow(ElectronicAddressSchemeIdentifiers.GermanLeitwegId, "9958", ZUGFeRDFormats.CII)]
    [DataRow(ElectronicAddressSchemeIdentifiers.GermanLeitwegId, "9958", ZUGFeRDFormats.UBL)]
    [DataRow(ElectronicAddressSchemeIdentifiers.NigeriaTaxIdentification, "0244", ZUGFeRDFormats.CII)]
    [DataRow(ElectronicAddressSchemeIdentifiers.NigeriaTaxIdentification, "0244", ZUGFeRDFormats.UBL)]
    public void NewElectronicAddressSchemesRoundTrip(ElectronicAddressSchemeIdentifiers scheme, string code, ZUGFeRDFormats format)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SetBuyerElectronicAddress("04011000-12345-35", scheme);

        var output = _SaveToString(desc, ZUGFeRDVersion.Version23, format == ZUGFeRDFormats.UBL ? Profile.XRechnung : Profile.Comfort, format);
        Assert.Contains($"schemeID=\"{code}\"", output);

        var reloaded = _Load(output);
        Assert.AreEqual(scheme, reloaded.BuyerElectronicAddress.ElectronicAddressSchemeID);
        Assert.AreEqual("04011000-12345-35", reloaded.BuyerElectronicAddress.Address);
    }
}
