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
/// Tests for the Greek myDATA invoice (AADE, InvoicesDoc v2.0.2)
/// </summary>
[TestClass]
public class MyDataTests : TestBase
{
    private const string _Inv = "http://www.aade.gr/myDATA/invoice/v1.0";
    private const string _Icls = "https://www.aade.gr/myDATA/incomeClassificaton/v1.0";


    [TestMethod]
    public void TestSalesInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateSalesInvoice());

        Assert.AreEqual("InvoicesDoc", doc.DocumentElement!.LocalName);
        Assert.AreEqual("094014201", _Value(doc, "//inv:issuer/inv:vatNumber"), "without the EL prefix");
        Assert.AreEqual("0", _Value(doc, "//inv:issuer/inv:branch"));
        Assert.IsNull(_Value(doc, "//inv:issuer/inv:name"), "no name for a Greek issuer");
        Assert.AreEqual("997000000", _Value(doc, "//inv:counterpart/inv:vatNumber"));
        Assert.IsNull(_Value(doc, "//inv:counterpart/inv:name"), "no name for a Greek counterpart");
        Assert.AreEqual("A", _Value(doc, "//inv:invoiceHeader/inv:series"));
        Assert.AreEqual("17", _Value(doc, "//inv:invoiceHeader/inv:aa"));
        Assert.AreEqual("1.1", _Value(doc, "//inv:invoiceHeader/inv:invoiceType"), "domestic sales invoice");
        Assert.AreEqual("1", _Value(doc, "//inv:paymentMethodDetails/inv:type"), "domestic payment account");
        Assert.AreEqual("GR1601101250000000012300695", _Value(doc, "//inv:paymentMethodDetails/inv:paymentMethodInfo"));

        // 2 × 500 less 100 at 24 %, 3 × 20 at 6 %, 10 l × 2.50 at 13 %
        const string line = "//inv:invoiceDetails[1]";
        Assert.AreEqual("900.00", _Value(doc, line + "/inv:netValue"));
        Assert.AreEqual("1", _Value(doc, line + "/inv:vatCategory"), "24 %");
        Assert.AreEqual("216.00", _Value(doc, line + "/inv:vatAmount"));
        Assert.AreEqual("8471300000", _Value(doc, line + "/inv:TaricNo"));
        Assert.AreEqual("E3_561_001", _Value(doc, line + "/inv:incomeClassification/icls:classificationType"), "wholesale");
        Assert.AreEqual("category1_1", _Value(doc, line + "/inv:incomeClassification/icls:classificationCategory"), "goods");
        Assert.AreEqual("3", _Value(doc, "//inv:invoiceDetails[2]/inv:vatCategory"), "6 %");
        Assert.AreEqual("2", _Value(doc, "//inv:invoiceDetails[3]/inv:vatCategory"), "13 %");
        Assert.AreEqual("3", _Value(doc, "//inv:invoiceDetails[3]/inv:measurementUnit"), "litres");

        Assert.AreEqual("985.00", _Value(doc, "//inv:invoiceSummary/inv:totalNetValue"));
        Assert.AreEqual("222.85", _Value(doc, "//inv:invoiceSummary/inv:totalVatAmount"));
        Assert.AreEqual("0.00", _Value(doc, "//inv:invoiceSummary/inv:totalWithheldAmount"));
        Assert.AreEqual("1207.85", _Value(doc, "//inv:invoiceSummary/inv:totalGrossValue"));
        Assert.AreEqual("985.00", _Value(doc, "//inv:invoiceSummary/inv:incomeClassification/icls:amount"), "one summary per classification");
        Assert.AreEqual("1207.85", _Value(doc, "//inv:paymentMethodDetails/inv:amount"));
    } // !TestSalesInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestRoundTrip()
    {
        var written = _Save(_CreateSalesInvoice());

        var loaded = _Load(written);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual("A-17", loaded.InvoiceNo);
        Assert.AreEqual("1.1", loaded.BusinessProcess);
        Assert.AreEqual(222.85m, loaded.TaxTotalAmount);
        Assert.AreEqual(1207.85m, loaded.DuePayableAmount);
        Assert.AreEqual(3, loaded.Taxes.Count);

        Assert.AreEqual(written.OuterXml, _Save(loaded).OuterXml);
    } // !TestRoundTrip()


    [TestMethod]
    public void TestDocumentTypes()
    {
        // services to another member state under reverse charge
        var services = _CreateSalesInvoice();
        services.GetTradeLineItems().Clear();
        services.Buyer = new Party { Name = "Kunde GmbH", Postcode = "1010", City = "Wien", Country = CountryCodes.AT };
        services.BuyerTaxRegistration.Clear();
        services.AddBuyerTaxRegistration("ATU12345678", TaxRegistrationSchemeID.VA);
        var line = services.AddTradeLineItem("Consulting", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 8m, categoryCode: TaxCategoryCodes.AE, taxPercent: 0m);
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "category1_3");
        var doc = _Save(services);
        Assert.AreEqual("2.2", _Value(doc, "//inv:invoiceHeader/inv:invoiceType"));
        Assert.AreEqual("U12345678", _Value(doc, "//inv:counterpart/inv:vatNumber"));
        Assert.AreEqual("Kunde GmbH", _Value(doc, "//inv:counterpart/inv:name"), "a foreign counterpart has a name");
        Assert.AreEqual("7", _Value(doc, "//inv:invoiceDetails/inv:vatCategory"), "0 %");
        Assert.AreEqual("16", _Value(doc, "//inv:invoiceDetails/inv:vatExemptionCategory"), "reverse charge");
        Assert.AreEqual("E3_561_005", _Value(doc, "//inv:invoiceDetails/inv:incomeClassification/icls:classificationType"), "intra-community");
        Assert.AreEqual("category1_3", _Value(doc, "//inv:invoiceDetails/inv:incomeClassification/icls:classificationCategory"));

        // retail receipt: no counterpart
        var receipt = _CreateSalesInvoice();
        receipt.Buyer = null;
        receipt.BuyerTaxRegistration.Clear();
        receipt.SetPaymentMeans(PaymentMeansTypeCodes.InCash);
        doc = _Save(receipt);
        Assert.AreEqual("11.1", _Value(doc, "//inv:invoiceHeader/inv:invoiceType"));
        Assert.IsNull(_Value(doc, "//inv:counterpart/inv:vatNumber"));
        Assert.AreEqual("3", _Value(doc, "//inv:paymentMethodDetails/inv:type"), "cash");
        Assert.AreEqual("E3_561_003", _Value(doc, "//inv:invoiceDetails[1]/inv:incomeClassification/icls:classificationType"), "retail");

        // export in US dollars, with the exchange rate to the euro
        var export = _CreateSalesInvoice();
        export.GetTradeLineItems().Clear();
        export.Currency = CurrencyCodes.USD;
        export.TaxExchangeRate = 1.08m;
        export.Buyer = new Party { Name = "Importer Inc.", Postcode = "10001", City = "New York", Country = CountryCodes.US };
        export.AddTradeLineItem("Olive oil", netUnitPrice: 10m, unitCode: QuantityCodes.LTR, billedQuantity: 100m, categoryCode: TaxCategoryCodes.G, taxPercent: 0m);
        doc = _Save(export);
        Assert.AreEqual("1.3", _Value(doc, "//inv:invoiceHeader/inv:invoiceType"));
        Assert.AreEqual("USD", _Value(doc, "//inv:invoiceHeader/inv:currency"));
        Assert.AreEqual("1.08", _Value(doc, "//inv:invoiceHeader/inv:exchangeRate"));
        Assert.AreEqual("8", _Value(doc, "//inv:invoiceDetails/inv:vatExemptionCategory"), "export");
        Assert.AreEqual("E3_561_006", _Value(doc, "//inv:invoiceDetails/inv:incomeClassification/icls:classificationType"));
    } // !TestDocumentTypes()


    [TestMethod]
    public void TestCreditInvoice()
    {
        var credit = _CreateSalesInvoice();
        credit.Type = InvoiceType.CreditNote;
        credit.InvoiceNo = "PT-3";
        credit.GetTradeLineItems().RemoveRange(1, 2);
        credit.AddInvoiceReferencedDocument("400001234567890");
        var doc = _Save(credit);
        Assert.AreEqual("5.1", _Value(doc, "//inv:invoiceHeader/inv:invoiceType"), "correlated with the MARK");
        Assert.AreEqual("400001234567890", _Value(doc, "//inv:invoiceHeader/inv:correlatedInvoices"));
        Assert.AreEqual("900.00", _Value(doc, "//inv:invoiceSummary/inv:totalNetValue"), "positive amounts");

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("400001234567890", loaded.GetInvoiceReferencedDocuments()[0].ID);

        credit.GetInvoiceReferencedDocuments().Clear();
        Assert.AreEqual("5.2", _Value(_Save(credit), "//inv:invoiceHeader/inv:invoiceType"), "not correlated");
    } // !TestCreditInvoice()


    [TestMethod]
    public void TestRejectsWhatMyDataDoesNotAccept()
    {
        var foreignSeller = _CreateSalesInvoice();
        foreignSeller.SellerTaxRegistration.Clear();
        foreignSeller.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignSeller));

        var wrongRate = _CreateSalesInvoice();
        wrongRate.GetTradeLineItems()[0].TaxPercent = 19m;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(wrongRate));

        var documentDiscount = _CreateSalesInvoice();
        documentDiscount.AddTradeAllowance(985m, CurrencyCodes.EUR, 10m, null, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 24m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(documentDiscount));

        var mismatch = _CreateSalesInvoice();
        mismatch.BusinessProcess = "1.2";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(mismatch), "1.2 is for buyers in another member state");

        var correlatedWithoutMark = _CreateSalesInvoice();
        correlatedWithoutMark.Type = InvoiceType.CreditNote;
        correlatedWithoutMark.BusinessProcess = "5.1";
        Assert.ThrowsExactly<MissingDataException>(() => _Save(correlatedWithoutMark));

        var foreignWithoutAddress = _CreateSalesInvoice();
        foreignWithoutAddress.Buyer = new Party { Name = "Kunde GmbH", Country = CountryCodes.DE };
        foreignWithoutAddress.BuyerTaxRegistration.Clear();
        foreignWithoutAddress.AddBuyerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(foreignWithoutAddress));

        var badClassification = _CreateSalesInvoice();
        badClassification.GetTradeLineItems()[0].AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, "E3_999 category1_1");
        Assert.ThrowsExactly<MissingDataException>(() => _Save(badClassification));
    } // !TestRejectsWhatMyDataDoesNotAccept()


    [TestMethod]
    public void TestReadsARequestedDoc()
    {
        const string xml = """
            <RequestedDoc xmlns:icls="https://www.aade.gr/myDATA/incomeClassificaton/v1.0" xmlns="http://www.aade.gr/myDATA/invoice/v1.0">
              <invoicesDoc>
                <invoice>
                  <mark>800002221333535</mark>
                  <issuer><vatNumber>888888888</vatNumber><country>GR</country><branch>0</branch></issuer>
                  <counterpart><vatNumber>999999999</vatNumber><country>GR</country><branch>2</branch></counterpart>
                  <invoiceHeader><series>0</series><aa>8</aa><issueDate>2024-02-16</issueDate><invoiceType>2.1</invoiceType><currency>EUR</currency></invoiceHeader>
                  <invoiceDetails>
                    <lineNumber>1</lineNumber><netValue>4900</netValue><vatCategory>1</vatCategory><vatAmount>1176.0</vatAmount>
                    <incomeClassification><icls:classificationType>E3_561_001</icls:classificationType><icls:classificationCategory>category1_3</icls:classificationCategory><icls:amount>4900.0</icls:amount></incomeClassification>
                  </invoiceDetails>
                  <invoiceSummary><totalNetValue>4900</totalNetValue><totalVatAmount>1176.0</totalVatAmount><totalWithheldAmount>0</totalWithheldAmount><totalFeesAmount>0</totalFeesAmount>
                    <totalStampDutyAmount>0</totalStampDutyAmount><totalOtherTaxesAmount>0</totalOtherTaxesAmount><totalDeductionsAmount>0</totalDeductionsAmount><totalGrossValue>6076.0</totalGrossValue></invoiceSummary>
                </invoice>
              </invoicesDoc>
            </RequestedDoc>
            """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        Assert.IsTrue(new InvoiceDescriptorMyDataReader().IsReadableByThisReaderVersion(stream));
        var loaded = InvoiceDescriptor.Load(stream);
        Assert.AreEqual("8", loaded.InvoiceNo, "series 0 is no series");
        Assert.AreEqual("2", loaded.Buyer.BranchID);
        Assert.AreEqual(24m, loaded.GetTradeLineItems()[0].TaxPercent);
        Assert.AreEqual(6076m, loaded.DuePayableAmount);
        Assert.AreEqual("2.1", _Value(_Save(loaded), "//inv:invoiceHeader/inv:invoiceType"));
    } // !TestReadsARequestedDoc()


    private static InvoiceDescriptor _CreateSalesInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("A-17", new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetSeller("Demo A.E.", "10431", "Athens", "Ermou 1", CountryCodes.GR);
        desc.AddSellerTaxRegistration("EL094014201", TaxRegistrationSchemeID.VA);
        desc.SetBuyer("Pelatis E.P.E.", "54624", "Thessaloniki", "Tsimiski 10", CountryCodes.GR);
        desc.AddBuyerTaxRegistration("EL997000000", TaxRegistrationSchemeID.VA);
        var line = desc.AddTradeLineItem("Laptop", netUnitPrice: 500m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.S, taxPercent: 24m, sellerAssignedID: "LP-1");
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 1000m, 100m, 10m, "Discount");
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, "8471300000");
        desc.AddTradeLineItem("Book", netUnitPrice: 20m, unitCode: QuantityCodes.C62, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 6m);
        desc.AddTradeLineItem("Oil", netUnitPrice: 2.5m, unitCode: QuantityCodes.LTR, billedQuantity: 10m, categoryCode: TaxCategoryCodes.S, taxPercent: 13m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        desc.AddCreditorFinancialAccount("GR1601101250000000012300695", null);
        return desc;
    } // !_CreateSalesInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.MyData);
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
        ns.AddNamespace("inv", _Inv);
        ns.AddNamespace("icls", _Icls);
        var node = doc.SelectSingleNode(xpath, ns);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !MyDataTests
