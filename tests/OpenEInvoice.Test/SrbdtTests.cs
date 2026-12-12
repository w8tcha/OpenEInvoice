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
using static OpenEInvoice.Test.PeppolTests;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for SRBDT, the Serbian core invoice usage specification of EN 16931 (SEF)
/// </summary>
[TestClass]
public class SrbdtTests : TestBase
{
    private const string Identifier = "urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.rs:srbdt:2022";


    [TestMethod]
    [DataRow(InvoiceType.Invoice)]
    [DataRow(InvoiceType.CreditNote)]
    public void TestWritesIdentifierAndValidSchema(InvoiceType type)
    {
        var desc = _CreateSerbianInvoice();
        desc.Type = type;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(Identifier, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("35", _Value(doc, "/*/cac:InvoicePeriod/cbc:DescriptionCode")); // BT-8, delivery date
        Assert.AreEqual("RS-VAT-STATUS", _Value(doc, "//cac:AccountingSupplierParty//cac:PartyTaxScheme[cbc:CompanyID='PDV']/cac:TaxScheme/cbc:ID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual(Profile.SRBDT, _Reload(desc).Profile);
    } // !TestWritesIdentifierAndValidSchema()


    [TestMethod]
    public void TestCiiIsNotSupported()
    {
        var desc = _CreateSerbianInvoice();

        Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.SRBDT, ZUGFeRDFormats.CII));
    } // !TestCiiIsNotSupported()


    [TestMethod]
    public void TestTaxPointDateIsNotAllowed()
    {
        var desc = _CreateSerbianInvoice();
        desc.Taxes[0].TaxPointDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified);

        _AssertRule(desc, "RSR-04");
    } // !TestTaxPointDateIsNotAllowed()


    [TestMethod]
    public void TestTaxPointDateCodeIsRequired()
    {
        var desc = _CreateSerbianInvoice();
        foreach (var tax in desc.Taxes)
        {
            tax.DueDateTypeCode = null;
        }

        _AssertRule(desc, "RSR-05");
    } // !TestTaxPointDateCodeIsRequired()


    [TestMethod]
    public void TestSellerVatIdentifierFormat()
    {
        var desc = _CreateSerbianInvoice();
        desc.SellerTaxRegistration.RemoveAll(t => t.SchemeID == TaxRegistrationSchemeID.VA);
        desc.AddSellerTaxRegistration("RS12345", TaxRegistrationSchemeID.VA);

        _AssertRule(desc, "RSR-11");
    } // !TestSellerVatIdentifierFormat()


    [TestMethod]
    public void TestBuyerEndpointMustMatchVatIdentifier()
    {
        var desc = _CreateSerbianInvoice();
        desc.SetBuyerElectronicAddress("111111111", ElectronicAddressSchemeIdentifiers.SerbiaVatNumber);

        _AssertRule(desc, "RSR-24");
    } // !TestBuyerEndpointMustMatchVatIdentifier()


    [TestMethod]
    public void TestSerbianCategories()
    {
        var desc = _CreateSerbianInvoice();
        desc.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.NOR;

        _AssertRule(desc, "RSR-36");
    } // !TestSerbianCategories()


    private static void _AssertRule(InvoiceDescriptor desc, string rule)
    {
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, rule);
    } // !_AssertRule()


    private static InvoiceDescriptor _CreateSerbianInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.SRBDT;
        desc.SetSeller("Dobavljac DOO", "11000", "Beograd", "Knez Mihailova 1", CountryCodes.RS, string.Empty);
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("RS123456789", TaxRegistrationSchemeID.VA);
        desc.AddSellerTaxRegistration("PDV", TaxRegistrationSchemeID.FC);
        desc.SetSellerElectronicAddress("123456789", ElectronicAddressSchemeIdentifiers.SerbiaVatNumber);
        desc.SetBuyer("Kupac DOO", "21000", "Novi Sad", "Bulevar oslobodjenja 2", CountryCodes.RS, string.Empty,
            legalOrganization: new LegalOrganization(null, "87654321"));
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("RS987654321", TaxRegistrationSchemeID.VA);
        desc.SetBuyerElectronicAddress("987654321", ElectronicAddressSchemeIdentifiers.SerbiaVatNumber);
        foreach (var tax in desc.Taxes)
        {
            tax.TaxPointDate = null;
            tax.DueDateTypeCode = DateTypeCodes.DeliveryDate;
        }
        return desc;
    } // !_CreateSerbianInvoice()
} // !SrbdtTests
