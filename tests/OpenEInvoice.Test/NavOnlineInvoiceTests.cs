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
/// Tests for the invoice data report of the Hungarian NAV Online Számla system (InvoiceData 3.0)
/// </summary>
[TestClass]
public class NavOnlineInvoiceTests : TestBase
{
    private const string _Data = "http://schemas.nav.gov.hu/OSA/3.0/data";
    private const string _Base = "http://schemas.nav.gov.hu/OSA/3.0/base";


    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("InvoiceData", doc.DocumentElement!.LocalName);
        Assert.AreEqual("2026/000123", _Value(doc, "/d:InvoiceData/d:invoiceNumber"));
        Assert.AreEqual("false", _Value(doc, "/d:InvoiceData/d:completenessIndicator"));
        Assert.IsNull(_Value(doc, "//d:invoiceReference/d:originalInvoiceNumber"), "an invoice refers to no other invoice");
        Assert.AreEqual("99999999", _Value(doc, "//d:supplierTaxNumber/base:taxpayerId"));
        Assert.AreEqual("2", _Value(doc, "//d:supplierTaxNumber/base:vatCode"));
        Assert.AreEqual("41", _Value(doc, "//d:supplierTaxNumber/base:countyCode"));
        Assert.AreEqual("HU99999999", _Value(doc, "//d:supplierInfo/d:communityVatNumber"));
        Assert.AreEqual("Hármas utca 1", _Value(doc, "//d:supplierAddress/base:simpleAddress/base:additionalAddressDetail"));
        Assert.AreEqual("12345678-12345678-12345678", _Value(doc, "//d:supplierBankAccountNumber"));
        Assert.AreEqual("DOMESTIC", _Value(doc, "//d:customerVatStatus"));
        Assert.AreEqual("99887764", _Value(doc, "//d:customerTaxNumber/base:taxpayerId"));
        Assert.AreEqual("NORMAL", _Value(doc, "//d:invoiceCategory"));
        Assert.AreEqual("2026-12-10", _Value(doc, "//d:invoiceDeliveryDate"));
        Assert.AreEqual("1", _Value(doc, "//d:exchangeRate"));
        Assert.AreEqual("TRANSFER", _Value(doc, "//d:paymentMethod"));
        Assert.AreEqual("2027-01-10", _Value(doc, "//d:paymentDate"));
        Assert.AreEqual("PO-1", _Value(doc, "//d:orderNumbers/d:orderNumber"));

        // 10 kg × 3000 less 3000 at 27 %, 4 × 500 at 5 %, 2 h × 10000 exempt
        const string line = "//d:line[1]";
        Assert.AreEqual("KILOGRAM", _Value(doc, line + "/d:unitOfMeasure"));
        Assert.AreEqual("VTSZ", _Value(doc, line + "/d:productCodes/d:productCode[1]/d:productCodeCategory"));
        Assert.AreEqual("SZ-1", _Value(doc, line + "/d:productCodes/d:productCode[2]/d:productCodeOwnValue"));
        Assert.AreEqual("3000.00", _Value(doc, line + "/d:lineDiscountData/d:discountValue"));
        Assert.AreEqual("27000.00", _Value(doc, line + "/d:lineAmountsNormal/d:lineNetAmountData/d:lineNetAmount"));
        Assert.AreEqual("0.27", _Value(doc, line + "/d:lineAmountsNormal/d:lineVatRate/d:vatPercentage"));
        Assert.AreEqual("7290.00", _Value(doc, line + "/d:lineAmountsNormal/d:lineVatData/d:lineVatAmount"));
        Assert.AreEqual("0.05", _Value(doc, "//d:line[2]/d:lineAmountsNormal/d:lineVatRate/d:vatPercentage"));
        Assert.AreEqual("TAM", _Value(doc, "//d:line[3]/d:lineAmountsNormal/d:lineVatRate/d:vatExemption/d:case"), "tax-exempt activity");
        Assert.AreEqual("HOUR", _Value(doc, "//d:line[3]/d:unitOfMeasure"));

        Assert.AreEqual("3", doc.SelectNodes("//*[local-name()='summaryByVatRate']")!.Count.ToString());
        Assert.AreEqual("49000.00", _Value(doc, "//d:summaryNormal/d:invoiceNetAmount"));
        Assert.AreEqual("7390.00", _Value(doc, "//d:summaryNormal/d:invoiceVatAmount"));
        Assert.AreEqual("56390.00", _Value(doc, "//d:summaryGrossData/d:invoiceGrossAmount"));
        Assert.AreEqual("56390.00", _Value(doc, "//d:summaryGrossData/d:invoiceGrossAmountHUF"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var written = _Save(_CreateInvoice());

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("2026/000123", loaded.InvoiceNo);
        Assert.AreEqual(7390m, loaded.TaxTotalAmount);
        Assert.AreEqual(56390m, loaded.DuePayableAmount);
        Assert.AreEqual(3, loaded.Taxes.Count);
        Assert.AreEqual("TAM: Tárgyi adómentes", loaded.GetTradeLineItems()[2].TaxExemptionReason);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestCreditNoteIsAModification()
    {
        var credit = _CreateInvoice();
        credit.Type = InvoiceType.CreditNote;
        credit.InvoiceNo = "2026/000124";
        credit.InvoiceCounter = 1;
        credit.AddInvoiceReferencedDocument("2026/000123");
        credit.GetTradeLineItems().RemoveRange(1, 2);
        credit.GetTradeLineItems()[0].AssociatedDocument!.LineID = "4";
        var doc = _Save(credit);

        Assert.AreEqual("2026/000123", _Value(doc, "//d:invoiceReference/d:originalInvoiceNumber"));
        Assert.AreEqual("false", _Value(doc, "//d:invoiceReference/d:modifyWithoutMaster"));
        Assert.AreEqual("1", _Value(doc, "//d:invoiceReference/d:modificationIndex"));
        Assert.AreEqual("1", _Value(doc, "//d:line/d:lineNumber"));
        Assert.AreEqual("4", _Value(doc, "//d:line/d:lineModificationReference/d:lineNumberReference"), "continues the lines of the invoice chain");
        Assert.AreEqual("CREATE", _Value(doc, "//d:line/d:lineModificationReference/d:lineOperation"));
        Assert.AreEqual("-10.00", _Value(doc, "//d:line/d:quantity"), "a credit note has negative amounts");
        Assert.AreEqual("-27000.00", _Value(doc, "//d:summaryNormal/d:invoiceNetAmount"));
        Assert.AreEqual("-34290.00", _Value(doc, "//d:summaryGrossData/d:invoiceGrossAmount"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(10m, loaded.GetTradeLineItems()[0].BilledQuantity, "read with positive amounts");
        Assert.AreEqual(34290m, loaded.DuePayableAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml);
    } // !TestCreditNoteIsAModification()


    [TestMethod]
    public void TestCustomersAndForeignCurrency()
    {
        // intra-Community supply and services in another member state, in euro
        var eu = _CreateInvoice();
        eu.GetTradeLineItems().Clear();
        eu.Currency = CurrencyCodes.EUR;
        eu.TaxExchangeRate = 395.12m;
        eu.Buyer = new Party { Name = "Kunde GmbH", Postcode = "1010", City = "Wien", Street = "Ring 2", Country = CountryCodes.AT };
        eu.BuyerTaxRegistration.Clear();
        eu.AddBuyerTaxRegistration("ATU12345678", TaxRegistrationSchemeID.VA);
        eu.AddTradeLineItem("Machine", netUnitPrice: 1000m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.K, taxPercent: 0m);
        eu.AddTradeLineItem("Service", netUnitPrice: 80m, unitCode: QuantityCodes.HUR, billedQuantity: 5m, categoryCode: TaxCategoryCodes.AE, taxPercent: 0m);
        var doc = _Save(eu);
        Assert.AreEqual("OTHER", _Value(doc, "//d:customerVatStatus"));
        Assert.AreEqual("ATU12345678", _Value(doc, "//d:customerVatData/d:communityVatNumber"));
        Assert.AreEqual("395.12", _Value(doc, "//d:exchangeRate"));
        Assert.AreEqual("KBAET", _Value(doc, "//d:line[1]/d:lineAmountsNormal/d:lineVatRate/d:vatExemption/d:case"));
        Assert.AreEqual("EUFAD37", _Value(doc, "//d:line[2]/d:lineAmountsNormal/d:lineVatRate/d:vatOutOfScope/d:case"));
        Assert.AreEqual("1185360.00", _Value(doc, "//d:line[1]/d:lineAmountsNormal/d:lineNetAmountData/d:lineNetAmountHUF"));
        Assert.AreEqual("3400.00", _Value(doc, "//d:summaryNormal/d:invoiceNetAmount"));
        Assert.AreEqual("1343408.00", _Value(doc, "//d:summaryNormal/d:invoiceNetAmountHUF"));

        // private individual: no customer data
        var consumer = _CreateInvoice();
        consumer.Buyer = null;
        consumer.BuyerTaxRegistration.Clear();
        doc = _Save(consumer);
        Assert.AreEqual("PRIVATE_PERSON", _Value(doc, "//d:customerVatStatus"));
        Assert.IsNull(_Value(doc, "//d:customerName"));
        Assert.IsNull(_Value(doc, "//d:customerAddress/base:simpleAddress/base:city"));

        // domestic reverse charge
        var reverse = _CreateInvoice();
        reverse.GetTradeLineItems().Clear();
        reverse.AddTradeLineItem("Építés", netUnitPrice: 100000m, unitCode: QuantityCodes.C62, billedQuantity: 1m, categoryCode: TaxCategoryCodes.AE, taxPercent: 0m);
        Assert.AreEqual("true", _Value(_Save(reverse), "//d:line/d:lineAmountsNormal/d:lineVatRate/d:vatDomesticReverseCharge"));

        // an explicit case: personal tax exemption
        var personal = _CreateInvoice();
        personal.GetTradeLineItems()[2].TaxExemptionReason = "AAM: Alanyi adómentes";
        Assert.AreEqual("AAM", _Value(_Save(personal), "//d:line[3]/d:lineAmountsNormal/d:lineVatRate/d:vatExemption/d:case"));
    } // !TestCustomersAndForeignCurrency()


    [TestMethod]
    public void TestRejectsWhatNavDoesNotAccept()
    {
        var withoutTaxNumber = _CreateInvoice();
        withoutTaxNumber.SellerTaxRegistration.Clear();
        withoutTaxNumber.AddSellerTaxRegistration("HU99999999", TaxRegistrationSchemeID.VA);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutTaxNumber), "the full tax number is needed");

        var wrongRate = _CreateInvoice();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 19m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var withoutRate = _CreateInvoice();
        withoutRate.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(withoutRate));

        var documentDiscount = _CreateInvoice();
        documentDiscount.AddTradeAllowance(49000m, CurrencyCodes.HUF, 1000m, null, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 27m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentDiscount));

        var creditWithoutReference = _CreateInvoice();
        creditWithoutReference.Type = InvoiceType.CreditNote;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(creditWithoutReference));

        var intraCommunityToDomestic = _CreateInvoice();
        intraCommunityToDomestic.GetTradeLineItems()[0].TaxCategoryCode = TaxCategoryCodes.K;
        intraCommunityToDomestic.GetTradeLineItems()[0].TaxPercent = 0m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(intraCommunityToDomestic));

        var customerWithoutAddress = _CreateInvoice();
        customerWithoutAddress.Buyer.Street = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(customerWithoutAddress));
    } // !TestRejectsWhatNavDoesNotAccept()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("2026/000123", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.HUF);
        desc.SetSeller("Értékesítő Kft", "1234", "Budapest", "Hármas utca 1", CountryCodes.HU);
        desc.AddSellerTaxRegistration("99999999-2-41", TaxRegistrationSchemeID.FC);
        desc.SetBuyer("Beszerző Kft", "7600", "Pécs", "Északi sugárút 123", CountryCodes.HU);
        desc.AddBuyerTaxRegistration("99887764-2-02", TaxRegistrationSchemeID.FC);
        desc.AddCreditorFinancialAccount(null, null, "12345678-12345678-12345678");
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddTradePaymentTerms(string.Empty, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Unspecified));
        desc.ActualDeliveryDate = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Unspecified);
        desc.OrderNo = "PO-1";
        var line = desc.AddTradeLineItem("Szalámi", netUnitPrice: 3000m, unitCode: QuantityCodes.KGM, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 27m, sellerAssignedID: "SZ-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.HUF, 30000m, 3000m, 10m, "Árengedmény");
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "16010091");
        desc.AddTradeLineItem("Kenyér", netUnitPrice: 500m, unitCode: QuantityCodes.C62, billedQuantity: 4m, categoryCode: TaxCategoryCodes.S, taxPercent: 5m);
        desc.AddTradeLineItem("Oktatás", netUnitPrice: 10000m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.NavOnlineInvoice);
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
        ns.AddNamespace("d", _Data);
        ns.AddNamespace("base", _Base);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !NavOnlineInvoiceTests
