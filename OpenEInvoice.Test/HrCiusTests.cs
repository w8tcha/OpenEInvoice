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
/// Tests for HR-CIUS 2025, the Croatian core invoice usage specification of EN 16931 (Fiscalization 2.0)
/// </summary>
[TestClass]
public class HrCiusTests : TestBase
{
    private const string Identifier = "urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.hr:cius-2025:1.0#conformant#urn:mfin.gov.hr:ext-2025:1.0";


    [TestMethod]
    [DataRow(InvoiceType.Invoice)]
    [DataRow(InvoiceType.CreditNote)]
    public void TestWritesIdentifierOperatorAndValidSchema(InvoiceType type)
    {
        var desc = _CreateCroatianInvoice();
        desc.Type = type;
        desc.AddInvoiceReferencedDocument("HR-2026-000", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(Identifier, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual("P1", _Value(doc, "/*/cbc:ProfileID"));
        Assert.AreEqual("10:15:00", _Value(doc, "/*/cbc:IssueTime"));
        Assert.AreEqual("Operater 1", _Value(doc, "/*/cac:AccountingSupplierParty/cac:SellerContact/cbc:Name"));
        Assert.AreEqual("11111111119", _Value(doc, "/*/cac:AccountingSupplierParty/cac:SellerContact/cbc:ID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));

        var loaded = _Reload(desc);
        Assert.AreEqual(Profile.HRCIUS, loaded.Profile);
        Assert.AreEqual("Operater 1", loaded.OperatorName);
        Assert.AreEqual("11111111119", loaded.OperatorID);
    } // !TestWritesIdentifierOperatorAndValidSchema()


    [TestMethod]
    public void TestCiiIsNotSupported()
    {
        var desc = _CreateCroatianInvoice();

        Assert.ThrowsExactly<UnsupportedException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.HRCIUS, ZUGFeRDFormats.CII));
    } // !TestCiiIsNotSupported()


    [TestMethod]
    [DataRow("12345678903", true)]
    [DataRow("HR98765432106", true)]
    [DataRow("12345678901", false)]
    [DataRow("1234567890", false)]
    public void TestOibCheck(string oib, bool valid)
    {
        var desc = _CreateCroatianInvoice();
        desc.OperatorID = oib;

        if (valid)
        {
            _SaveAsUbl(desc);
        }
        else
        {
            _AssertRule(desc, "HR-BR-9");
        }
    } // !TestOibCheck()


    [TestMethod]
    public void TestIssueTimeIsRequired()
    {
        var desc = _CreateCroatianInvoice();
        desc.InvoiceIssueTime = "10:15";

        _AssertRule(desc, "HR-BR-2");
    } // !TestIssueTimeIsRequired()


    [TestMethod]
    public void TestBusinessProcessIsRequired()
    {
        var desc = _CreateCroatianInvoice();
        desc.BusinessProcess = "P13";

        _AssertRule(desc, "HR-BR-34");
    } // !TestBusinessProcessIsRequired()


    [TestMethod]
    public void TestCroatianVatIdentifierMustBeOib()
    {
        var desc = _CreateCroatianInvoice();
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("HR12345678901", TaxRegistrationSchemeID.VA);

        _AssertRule(desc, "HR-BR-53");
    } // !TestCroatianVatIdentifierMustBeOib()


    [TestMethod]
    public void TestLineNeedsKpdClassification()
    {
        var desc = _CreateCroatianInvoice();
        desc.GetTradeLineItems()[0].DesignatedProductClassifications.Clear();

        _AssertRule(desc, "HR-BR-25");
    } // !TestLineNeedsKpdClassification()


    private static void _AssertRule(InvoiceDescriptor desc, string rule)
    {
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, rule);
    } // !_AssertRule()


    private static InvoiceDescriptor _CreateCroatianInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.HRCIUS;
        desc.InvoiceNo = "HR-2026-001";
        desc.InvoiceIssueTime = "10:15:00";
        desc.BusinessProcess = "P1";
        desc.OperatorName = "Operater 1";
        desc.OperatorID = "11111111119";
        desc.SetSeller("Dobavljac d.o.o.", "10000", "Zagreb", "Ilica 1", CountryCodes.HR, string.Empty);
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("HR12345678903", TaxRegistrationSchemeID.VA);
        desc.SetSellerElectronicAddress("12345678903", ElectronicAddressSchemeIdentifiers.CroatiaVatNumber);
        desc.SetBuyer("Kupac d.d.", "21000", "Split", "Riva 2", CountryCodes.HR, string.Empty);
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("HR98765432106", TaxRegistrationSchemeID.VA);
        desc.SetBuyerElectronicAddress("98765432106", ElectronicAddressSchemeIdentifiers.CroatiaVatNumber);
        foreach (var line in desc.GetTradeLineItems())
        {
            line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.CG, classCode: "62.20.30");
        }
        if (!desc.GetTradePaymentTerms().Any(t => t.DueDate.HasValue))
        {
            desc.AddTradePaymentTerms("30 dana", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        }
        return desc;
    } // !_CreateCroatianInvoice()
} // !HrCiusTests
