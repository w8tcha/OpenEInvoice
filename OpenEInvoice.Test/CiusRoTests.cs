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
using static OpenEInvoice.Test.PeppolTests;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for CIUS-RO, the Romanian core invoice usage specification of EN 16931 (e-Factura)
/// </summary>
[TestClass]
public class CiusRoTests : TestBase
{
    private const string Identifier = "urn:cen.eu:en16931:2017#compliant#urn:efactura.mfinante.ro:CIUS-RO:1.0.1";


    [TestMethod]
    [DataRow(InvoiceType.Invoice)]
    [DataRow(InvoiceType.CreditNote)]
    public void TestWritesUblIdentifierAndValidSchema(InvoiceType type)
    {
        var desc = _CreateRomanianInvoice();
        desc.Type = type;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(Identifier, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("RO-B", _Value(doc, "//cac:AccountingCustomerParty//cac:PostalAddress/cbc:CountrySubentity"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual(Profile.CIUSRO, _Reload(desc).Profile);
    } // !TestWritesUblIdentifierAndValidSchema()


    [TestMethod]
    public void TestCiiIsReadBack()
    {
        var desc = _CreateRomanianInvoice();

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.CIUSRO, ZUGFeRDFormats.CII);
        ms.Position = 0;

        Assert.AreEqual(Profile.CIUSRO, InvoiceDescriptor.Load(ms).Profile);
    } // !TestCiiIsReadBack()


    [TestMethod]
    public void TestInvoiceNumberNeedsDigit()
    {
        var desc = _CreateRomanianInvoice();
        desc.InvoiceNo = "ABC";

        _AssertRule(desc, "BR-RO-010");
    } // !TestInvoiceNumberNeedsDigit()


    [TestMethod]
    public void TestForeignCurrencyNeedsRonTaxCurrency()
    {
        var desc = _CreateRomanianInvoice();
        desc.TaxCurrency = null;

        _AssertRule(desc, "BR-RO-030");
    } // !TestForeignCurrencyNeedsRonTaxCurrency()


    [TestMethod]
    public void TestRomanianAddressNeedsCountyCode()
    {
        var desc = _CreateRomanianInvoice();
        desc.Seller.CountrySubdivisionName = "Cluj";

        _AssertRule(desc, "BR-RO-110");
    } // !TestRomanianAddressNeedsCountyCode()


    [TestMethod]
    public void TestBucharestAddressNeedsSector()
    {
        var desc = _CreateRomanianInvoice();
        desc.Buyer.City = "Bucuresti";

        _AssertRule(desc, "BR-RO-101");
    } // !TestBucharestAddressNeedsSector()


    [TestMethod]
    public void TestBuyerNeedsLegalOrVatIdentifier()
    {
        var desc = _CreateRomanianInvoice();
        desc.Buyer.SpecifiedLegalOrganization = null;
        desc.BuyerTaxRegistration.Clear();

        _AssertRule(desc, "BR-RO-120");
    } // !TestBuyerNeedsLegalOrVatIdentifier()


    private static void _AssertRule(InvoiceDescriptor desc, string rule)
    {
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, rule);
    } // !_AssertRule()


    private static InvoiceDescriptor _CreateRomanianInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.CIUSRO;
        desc.TaxCurrency = CurrencyCodes.RON; // the invoice is in EUR
        desc.SetSeller("Furnizor SRL", "400001", "Cluj-Napoca", "Strada Memorandumului 1", CountryCodes.RO, string.Empty,
            countrySubdivisonName: "RO-CJ");
        desc.SetBuyer("Client SRL", "010011", "SECTOR1", "Calea Victoriei 10", CountryCodes.RO, string.Empty,
            legalOrganization: new LegalOrganization(null, "J40/123/2020"), countrySubdivisonName: "RO-B");
        desc.AddBuyerTaxRegistration("RO7654321", TaxRegistrationSchemeID.VA);
        return desc;
    } // !_CreateRomanianInvoice()
} // !CiusRoTests
