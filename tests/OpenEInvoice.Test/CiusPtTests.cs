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
/// Tests for CIUS-PT, the Portuguese core invoice usage specification of EN 16931
/// </summary>
[TestClass]
public class CiusPtTests : TestBase
{
    private const string Identifier = "urn:cen.eu:en16931:2017#compliant#urn:feap.gov.pt:CIUS-PT:2.1.1";


    [TestMethod]
    [DataRow(InvoiceType.InvoicePT, "Invoice", "FT")]
    [DataRow(InvoiceType.Invoice, "Invoice", "380")]
    [DataRow(InvoiceType.CreditNotePT, "CreditNote", "NC")]
    [DataRow(InvoiceType.CreditNote, "CreditNote", "381")]
    public void TestWritesIdentifierAndDocumentType(InvoiceType type, string rootElement, string typeCode)
    {
        var desc = _CreatePortugueseInvoice();
        desc.Type = type;
        desc.AddInvoiceReferencedDocument("FT 2026/0", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(rootElement, doc.DocumentElement!.LocalName);
        Assert.AreEqual(Identifier, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual(typeCode, _Value(doc, "/*/cbc:InvoiceTypeCode | /*/cbc:CreditNoteTypeCode"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));

        var loaded = _Reload(desc);
        Assert.AreEqual(Profile.CIUSPT, loaded.Profile);
        Assert.AreEqual(type, loaded.Type);
    } // !TestWritesIdentifierAndDocumentType()


    [TestMethod]
    public void TestExemptLineCarriesReasonAsItemProperty()
    {
        var desc = _CreatePortugueseInvoice();
        var line = desc.GetTradeLineItems()[0];
        line.TaxCategoryCode = TaxCategoryCodes.ISE;
        line.TaxPercent = 0m;
        line.TaxExemptionReasonCode = TaxExemptionReasonCodes.M07_PT;
        line.TaxExemptionReason = "Artigo 9.o do CIVA";

        var doc = _SaveAsUbl(desc);
        var item = "(//cac:InvoiceLine)[1]/cac:Item";

        Assert.AreEqual("M07", _Value(doc, item + "/cac:AdditionalItemProperty[cbc:Name='#TAXEXEMPTIONREASONCODE@CLASSIFIEDTAXCATEGORY#']/cbc:Value"));
        Assert.AreEqual("Artigo 9.o do CIVA", _Value(doc, item + "/cac:AdditionalItemProperty[cbc:Name='#TAXEXEMPTIONREASON@CLASSIFIEDTAXCATEGORY#']/cbc:Value"));

        // read back as exemption reason, not as item attribute
        var loaded = _Reload(desc).GetTradeLineItems()[0];
        Assert.AreEqual(TaxCategoryCodes.ISE, loaded.TaxCategoryCode);
        Assert.AreEqual(TaxExemptionReasonCodes.M07_PT, loaded.TaxExemptionReasonCode);
        Assert.AreEqual("Artigo 9.o do CIVA", loaded.TaxExemptionReason);
        Assert.IsFalse(loaded.ApplicableProductCharacteristics.Any(c => c.Description.StartsWith("#TAXEXEMPTION")));
    } // !TestExemptLineCarriesReasonAsItemProperty()


    [TestMethod]
    public void TestPaymentTermsOnOneLineAndQuantityWithThreeDecimals()
    {
        var desc = _CreatePortugueseInvoice();

        var doc = _SaveAsUbl(desc);

        StringAssert.DoesNotMatch(_Value(doc, "/*/cac:PaymentTerms/cbc:Note")!, new System.Text.RegularExpressions.Regex("[\r\n]"));
        StringAssert.Matches(_Value(doc, "(//cac:InvoiceLine)[1]/cbc:InvoicedQuantity")!, new System.Text.RegularExpressions.Regex(@"^-?\d+\.\d{3}$"));
    } // !TestPaymentTermsOnOneLineAndQuantityWithThreeDecimals()


    [TestMethod]
    public void TestBuyerVatIdentifierIsRequired()
    {
        var desc = _CreatePortugueseInvoice();
        desc.BuyerTaxRegistration.Clear();

        _AssertRule(desc, "BR-CIUS-PT-03");
    } // !TestBuyerVatIdentifierIsRequired()


    [TestMethod]
    public void TestDeliveryAddressIsRequired()
    {
        var desc = _CreatePortugueseInvoice();
        desc.ShipTo = null;

        _AssertRule(desc, "BR-CIUS-PT-66");
    } // !TestDeliveryAddressIsRequired()


    [TestMethod]
    public void TestCreditNoteNeedsPrecedingInvoice()
    {
        var desc = _CreatePortugueseInvoice();
        desc.Type = InvoiceType.CreditNotePT;

        _AssertRule(desc, "BR-CIUS-PT-25");
    } // !TestCreditNoteNeedsPrecedingInvoice()


    [TestMethod]
    public void TestExemptLineNeedsReason()
    {
        var desc = _CreatePortugueseInvoice();
        desc.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.ISE;

        _AssertRule(desc, "BR-CIUS-PT-17");
    } // !TestExemptLineNeedsReason()


    private static void _AssertRule(InvoiceDescriptor desc, string rule)
    {
        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, rule);
    } // !_AssertRule()


    private static InvoiceDescriptor _CreatePortugueseInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.CIUSPT;
        desc.Type = InvoiceType.InvoicePT;
        desc.SetSeller("Fornecedor Lda", "1100-148", "Lisboa", "Rua Augusta 1", CountryCodes.PT, string.Empty);
        desc.SellerTaxRegistration.Clear();
        desc.AddSellerTaxRegistration("PT501234567", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Cliente SA", "4000-001", "Porto", "Avenida dos Aliados 2", CountryCodes.PT, string.Empty);
        desc.AddBuyerTaxRegistration("PT509876543", TaxRegistrationSchemeID.VA);
        desc.ShipTo = new Party { Name = "Cliente SA", Street = "Avenida dos Aliados 2", City = "Porto", Postcode = "4000-001", Country = CountryCodes.PT };
        return desc;
    } // !_CreatePortugueseInvoice()
} // !CiusPtTests
