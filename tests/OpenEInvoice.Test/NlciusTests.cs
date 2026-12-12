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
using System.Xml;
using static OpenEInvoice.Test.PeppolTests;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for NLCIUS, the Dutch core invoice usage specification of EN 16931
/// </summary>
[TestClass]
public class NlciusTests : TestBase
{
    private const string Identifier = "urn:cen.eu:en16931:2017#compliant#urn:fdc:nen.nl:nlcius:v1.0";


    [TestMethod]
    [DataRow(InvoiceType.Invoice)]
    [DataRow(InvoiceType.CreditNote)]
    public void TestWritesUblIdentifierAndValidSchema(InvoiceType type)
    {
        var desc = _CreateDutchInvoice();
        desc.Type = type;

        var doc = _SaveAsUbl(desc);

        Assert.AreEqual(Identifier, _Value(doc, "/*/cbc:CustomizationID"));
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, _ValidateAgainstUblSchema(doc)));
        Assert.AreEqual(Profile.NLCIUS, _Reload(desc).Profile);
    } // !TestWritesUblIdentifierAndValidSchema()


    [TestMethod]
    public void TestWritesCiiIdentifier()
    {
        var desc = _CreateDutchInvoice();

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version23, Profile.NLCIUS, ZUGFeRDFormats.CII);
        ms.Position = 0;
        var doc = new XmlDocument();
        doc.Load(ms);
        var nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("rsm", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100");
        nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");

        Assert.AreEqual(Identifier, doc.SelectSingleNode("//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)?.InnerText);
        // written with the EN 16931 data, e.g. the line tax (BG-30)
        Assert.AreEqual("VAT", doc.SelectSingleNode("//ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:TypeCode", nsmgr)?.InnerText);

        ms.Position = 0;
        var loaded = InvoiceDescriptor.Load(ms);
        Assert.AreEqual(Profile.NLCIUS, loaded.Profile);
        Assert.AreEqual("12345678", loaded.Seller.SpecifiedLegalOrganization.ID.ID);
    } // !TestWritesCiiIdentifier()


    [TestMethod]
    public void TestDutchSellerNeedsKvkOrOin()
    {
        var desc = _CreateDutchInvoice();
        desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452");

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-NL-1");
    } // !TestDutchSellerNeedsKvkOrOin()


    [TestMethod]
    public void TestDutchSellerNeedsBuyerOrOrderReference()
    {
        var desc = _CreateDutchInvoice();
        desc.ReferenceOrderNo = null;
        desc.OrderNo = null;
        desc.GetTradeLineItems()[0].BuyerOrderReferencedDocument = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-NL-2");
    } // !TestDutchSellerNeedsBuyerOrOrderReference()


    [TestMethod]
    public void TestDutchBuyerNeedsKvkOrOin()
    {
        var desc = _CreateDutchInvoice();
        desc.Buyer.SpecifiedLegalOrganization = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-NL-10");
    } // !TestDutchBuyerNeedsKvkOrOin()


    [TestMethod]
    public void TestDutchPaymentMeans()
    {
        var desc = _CreateDutchInvoice();
        desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-NL-12");
    } // !TestDutchPaymentMeans()


    [TestMethod]
    public void TestOrderLineReferenceNeedsOrderReference()
    {
        var desc = _CreateDutchInvoice();
        desc.Seller.Country = CountryCodes.DE; // applies to every supplier
        desc.OrderNo = null;

        var ex = Assert.ThrowsExactly<MissingDataException>(() => _SaveAsUbl(desc));
        StringAssert.Contains(ex.Message, "BR-NL-13");
    } // !TestOrderLineReferenceNeedsOrderReference()


    [TestMethod]
    public void TestForeignSellerIsNotCheckedForDutchRules()
    {
        var desc = _CreateDutchInvoice();
        desc.Seller.Country = CountryCodes.DE;
        desc.Seller.SpecifiedLegalOrganization = null;
        desc.SetPaymentMeans(PaymentMeansTypeCodes.InCash);

        Assert.AreEqual(Identifier, _Value(_SaveAsUbl(desc), "/*/cbc:CustomizationID"));
    } // !TestForeignSellerIsNotCheckedForDutchRules()


    private static InvoiceDescriptor _CreateDutchInvoice()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.NLCIUS;
        desc.ReferenceOrderNo = "BR-12345";
        desc.OrderNo = "PO-4711";
        desc.SetSeller("Leverancier B.V.", "1012 AB", "Amsterdam", "Damrak 1", CountryCodes.NL, string.Empty,
            legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.DutchChambersScheme, "12345678", "Leverancier B.V."));
        desc.SetSellerElectronicAddress("12345678", ElectronicAddressSchemeIdentifiers.DutchChamberOfCommerce);
        desc.SetBuyer("Afnemer B.V.", "3511 AA", "Utrecht", "Oudegracht 2", CountryCodes.NL, string.Empty,
            legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.Oin, "00000001234567890000", "Afnemer B.V."));
        desc.SetBuyerElectronicAddress("00000001234567890000", ElectronicAddressSchemeIdentifiers.DutchOriginatorsIdentificationNumber);
        desc.GetTradeLineItems()[0].SetOrderReferencedDocument("PO-4711", null, "1");
        return desc;
    } // !_CreateDutchInvoice()
} // !NlciusTests
