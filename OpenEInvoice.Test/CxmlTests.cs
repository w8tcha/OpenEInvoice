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
using System.Xml;

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the cXML InvoiceDetailRequest
/// </summary>
[TestClass]
public class CxmlTests : TestBase
{
    [TestMethod]
    public void TestInvoiceIsWritten()
    {
        var data = _Save(_CreateInvoice(), _Settings());
        var doc = _Document(data);

        StringAssert.Contains(Encoding.UTF8.GetString(data), "<!DOCTYPE cXML SYSTEM \"http://xml.cxml.org/schemas/cXML/1.2.069/InvoiceDetail.dtd\">");
        Assert.AreEqual("1@test", _Value(doc, "/cXML/@payloadID"));
        Assert.AreEqual("2026-12-01T10:30:00+01:00", _Value(doc, "/cXML/@timestamp"));
        Assert.AreEqual("AN01000000001", _Value(doc, "/cXML/Header/From/Credential[@domain='NetworkId']/Identity"));
        Assert.AreEqual("AN01000000002", _Value(doc, "/cXML/Header/To/Credential/Identity"));
        Assert.AreEqual("secret", _Value(doc, "/cXML/Header/Sender/Credential/SharedSecret"));
        Assert.AreEqual("production", _Value(doc, "/cXML/Request/@deploymentMode"));

        const string header = "/cXML/Request/InvoiceDetailRequest/InvoiceDetailRequestHeader";
        Assert.AreEqual("RE-2026-471", _Value(doc, header + "/@invoiceID"));
        Assert.AreEqual("standard", _Value(doc, header + "/@purpose"));
        Assert.AreEqual("2026-12-01T00:00:00+01:00", _Value(doc, header + "/@invoiceDate"));
        Assert.AreEqual("yes", _Value(doc, header + "/InvoiceDetailLineIndicator/@isTaxInLine"));
        Assert.AreEqual("4000001123452", _Value(doc, header + "/InvoicePartner/Contact[@role='from']/@addressID"));
        Assert.AreEqual("ILN", _Value(doc, header + "/InvoicePartner/Contact[@role='from']/@addressIDDomain"));
        Assert.AreEqual("München", _Value(doc, header + "/InvoicePartner/Contact[@role='from']/PostalAddress/City"));
        Assert.AreEqual("DE123456789", _Value(doc, header + "/InvoicePartner[Contact/@role='from']/IdReference[@domain='vatID']/@identifier"));
        Assert.AreEqual("DE02120300000000202051", _Value(doc, header + "/InvoicePartner[Contact/@role='remitTo']/IdReference[@domain='ibanID']/@identifier"));
        Assert.AreEqual("BYLADEM1001", _Value(doc, header + "/InvoicePartner[Contact/@role='remitTo']/IdReference[@domain='swiftID']/@identifier"));
        Assert.AreEqual("Kunden AG Mitte", _Value(doc, header + "/InvoicePartner/Contact[@role='billTo']/Name"));
        Assert.AreEqual("Kunden AG Lager", _Value(doc, header + "/InvoiceDetailShipping/Contact[@role='shipTo']/Name"));
        Assert.AreEqual("30", _Value(doc, header + "/PaymentTerm/@payInNumberOfDays"));
        Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto", _Value(doc, header + "/PaymentTerm/Extrinsic[@name='description']"));
        Assert.AreEqual("2026-11-01T00:00:00+01:00", _Value(doc, header + "/Period/@startDate"));
        Assert.AreEqual("Rechnung gemäß Bestellung", _Value(doc, header + "/Comments"));

        const string order = "/cXML/Request/InvoiceDetailRequest/InvoiceDetailOrder";
        Assert.AreEqual("PO-4711", _Value(doc, order + "/InvoiceDetailOrderInfo/OrderIDInfo/@orderID"));
        Assert.AreEqual("2026-11-20T00:00:00+01:00", _Value(doc, order + "/InvoiceDetailOrderInfo/OrderIDInfo/@orderDate"));
        Assert.AreEqual("20", _Value(doc, order + "/InvoiceDetailItem[1]/@quantity"));
        Assert.AreEqual("H87", _Value(doc, order + "/InvoiceDetailItem[1]/UnitOfMeasure"));
        Assert.AreEqual("9.9", _Value(doc, order + "/InvoiceDetailItem[1]/UnitPrice/Money"));
        Assert.AreEqual("10", _Value(doc, order + "/InvoiceDetailItem[1]/InvoiceDetailItemReference/@lineNumber"), "the line of the order");
        Assert.AreEqual("TB100A4", _Value(doc, order + "/InvoiceDetailItem[1]/InvoiceDetailItemReference/ItemID/SupplierPartID"));
        Assert.AreEqual("4012345001235", _Value(doc, order + "/InvoiceDetailItem[1]//EANID"));
        Assert.AreEqual("198.00", _Value(doc, order + "/InvoiceDetailItem[1]/SubtotalAmount/Money"));
        Assert.AreEqual("37.62", _Value(doc, order + "/InvoiceDetailItem[1]/Tax/Money"));
        Assert.AreEqual("19", _Value(doc, order + "/InvoiceDetailItem[1]/Tax/TaxDetail/@percentageRate"));
        Assert.AreEqual("vat", _Value(doc, order + "/InvoiceDetailItem[1]/Tax/TaxDetail/@category"));
        Assert.AreEqual("K-55", _Value(doc, order + "/InvoiceDetailItem[2]/InvoiceDetailItemReference/ItemID/BuyerPartID"));

        const string summary = "/cXML/Request/InvoiceDetailRequest/InvoiceDetailSummary";
        Assert.AreEqual("473.00", _Value(doc, summary + "/SubtotalAmount/Money"));
        Assert.AreEqual("58.42", _Value(doc, summary + "/Tax/Money"));
        Assert.AreEqual("208.00", _Value(doc, summary + "/Tax/TaxDetail[@percentageRate='19']/TaxableAmount/Money"));
        Assert.AreEqual("Fracht", _Value(doc, summary + "/InvoiceHeaderModifications/Modification[AdditionalCost]/ModificationDetail/@name"));
        Assert.AreEqual("FC", _Value(doc, summary + "/InvoiceHeaderModifications/Modification[AdditionalCost]/ModificationDetail/@code"));
        Assert.AreEqual("5.00", _Value(doc, summary + "/InvoiceHeaderModifications/Modification/AdditionalDeduction/DeductionAmount/Money"));
        Assert.AreEqual("478.00", _Value(doc, summary + "/TotalAmountWithoutTax/Money"));
        Assert.AreEqual("536.42", _Value(doc, summary + "/NetAmount/Money"));
        Assert.AreEqual("536.42", _Value(doc, summary + "/DueAmount/Money"));
    } // !TestInvoiceIsWritten()


    [TestMethod]
    public void TestInvoiceIsReadAndWrittenAgain()
    {
        var data = _Save(_CreateInvoice(), _Settings());
        var read = InvoiceDescriptor.Load(new MemoryStream(data));

        Assert.AreEqual(InvoiceType.Invoice, read.Type);
        Assert.AreEqual("RE-2026-471", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate);
        Assert.AreEqual(CurrencyCodes.EUR, read.Currency);
        Assert.AreEqual("PO-4711", read.OrderNo);
        Assert.AreEqual(new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), read.OrderDate);
        Assert.AreEqual("Lieferant GmbH", read.Seller.Name);
        Assert.AreEqual("4000001123452", read.Seller.GlobalID.ID);
        Assert.AreEqual("DE123456789", read.SellerTaxRegistration.First(r => r.SchemeID == TaxRegistrationSchemeID.VA).No);
        Assert.AreEqual("Max Mustermann", read.SellerContact.Name);
        Assert.AreEqual("max@lieferant.de", read.SellerContact.EmailAddress);
        Assert.AreEqual("DE02120300000000202051", read.GetCreditorFinancialAccounts()[0].IBAN);
        Assert.IsNull(read.Payee, "the seller is no separate payee");
        Assert.AreEqual("Kunden AG Mitte", read.Buyer.Name);
        Assert.AreEqual("DE987654321", read.BuyerTaxRegistration[0].No);
        Assert.AreEqual("Kunden AG Lager", read.ShipTo.Name);
        Assert.AreEqual(new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified), read.ActualDeliveryDate);
        Assert.AreEqual("RE-2026-471", read.PaymentReference);
        Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto", read.GetTradePaymentTerms()[0].Description);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), read.GetTradePaymentTerms()[0].DueDate);
        Assert.AreEqual("Rechnung gemäß Bestellung", read.Notes[0].Content);

        var lines = read.GetTradeLineItems();
        Assert.HasCount(2, lines);
        Assert.AreEqual("Trennblätter A4", lines[0].Name);
        Assert.AreEqual("TB100A4", lines[0].SellerAssignedID);
        Assert.AreEqual("4012345001235", lines[0].GlobalID.ID);
        Assert.AreEqual(20m, lines[0].BilledQuantity);
        Assert.AreEqual(9.9m, lines[0].NetUnitPrice);
        Assert.AreEqual(198m, lines[0].LineTotalAmount);
        Assert.AreEqual(19m, lines[0].TaxPercent);
        Assert.AreEqual("10", lines[0].BuyerOrderReferencedDocument.LineID);
        Assert.AreEqual(22m, lines[0].GetSpecifiedTradeAllowances()[0].ActualAmount);
        Assert.AreEqual("K-55", lines[1].BuyerAssignedID);
        Assert.AreEqual(7m, lines[1].TaxPercent);

        Assert.AreEqual(10m, read.GetTradeCharges()[0].ActualAmount);
        Assert.AreEqual(ChargeReasonCodes.FreightService, read.GetTradeCharges()[0].ReasonCode);
        Assert.AreEqual(19m, read.GetTradeCharges()[0].Tax.Percent);
        Assert.AreEqual(5m, read.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(473m, read.LineTotalAmount);
        Assert.AreEqual(478m, read.TaxBasisAmount);
        Assert.AreEqual(58.42m, read.TaxTotalAmount);
        Assert.AreEqual(536.42m, read.GrandTotalAmount);
        Assert.AreEqual(536.42m, read.DuePayableAmount);
        Assert.HasCount(2, read.Taxes);

        CollectionAssert.AreEqual(data, _Save(read, _Settings()), "what is read is written the same again");
    } // !TestInvoiceIsReadAndWrittenAgain()


    [TestMethod]
    public void TestCreditMemoHasNegativeAmounts()
    {
        var d = _CreateInvoice();
        d.Type = InvoiceType.CreditNote;
        d.AddInvoiceReferencedDocument("RE-2026-400", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified));
        var data = _Save(d, _Settings());
        var doc = _Document(data);

        Assert.AreEqual("lineLevelCreditMemo", _Value(doc, "//InvoiceDetailRequestHeader/@purpose"));
        Assert.AreEqual("RE-2026-400", _Value(doc, "//InvoiceDetailRequestHeader/InvoiceIDInfo/@invoiceID"));
        Assert.AreEqual("-20", _Value(doc, "//InvoiceDetailItem[1]/@quantity"));
        Assert.AreEqual("9.9", _Value(doc, "//InvoiceDetailItem[1]/UnitPrice/Money"), "the price stays positive");
        Assert.AreEqual("-198.00", _Value(doc, "//InvoiceDetailItem[1]/SubtotalAmount/Money"));
        Assert.AreEqual("-536.42", _Value(doc, "//InvoiceDetailSummary/DueAmount/Money"));

        var read = InvoiceDescriptor.Load(new MemoryStream(data));
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual(20m, read.GetTradeLineItems()[0].BilledQuantity);
        Assert.AreEqual(536.42m, read.DuePayableAmount);
        Assert.AreEqual(58.42m, read.TaxTotalAmount);
        Assert.AreEqual("RE-2026-400", read.GetInvoiceReferencedDocuments()[0].ID);
        CollectionAssert.AreEqual(data, _Save(read, _Settings()));
    } // !TestCreditMemoHasNegativeAmounts()


    [TestMethod]
    [DataRow(TaxCategoryCodes.E, "exempt", null)]
    [DataRow(TaxCategoryCodes.Z, "zeroRated", null)]
    [DataRow(TaxCategoryCodes.AE, "exempt", "VATEX-EU-AE")]
    [DataRow(TaxCategoryCodes.K, "exempt", "VATEX-EU-IC")]
    [DataRow(TaxCategoryCodes.G, "exempt", "VATEX-EU-G")]
    public void TestTaxCategoriesWithoutRate(TaxCategoryCodes category, string exemptDetail, string exemptCode)
    {
        var d = InvoiceDescriptor.CreateInvoice("471102", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        d.SetSeller("Lieferant GmbH", "80333", "München", "Lieferantenstraße 20", CountryCodes.DE);
        d.SetBuyer("Kunden AG", "69876", "Frankfurt", "Kundenstraße 15", CountryCodes.DE);
        d.OrderNo = "PO-1";
        d.AddTradeLineItem("1", "Beratung", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 2m, lineTotalAmount: 200m,
            taxType: TaxTypes.VAT, categoryCode: category, taxPercent: 0m);
        d.AddApplicableTradeTax(200m, 0m, 0m, TaxTypes.VAT, category);
        d.SetTotals(200m, 0m, 0m, 200m, 0m, 200m, 0m, 200m);
        var data = _Save(d, _Settings());
        var doc = _Document(data);

        Assert.AreEqual(exemptDetail, _Value(doc, "//InvoiceDetailItem/Tax/TaxDetail/@exemptDetail"));
        Assert.AreEqual(exemptCode, _Value(doc, "//InvoiceDetailItem/Tax/TaxDetail/TaxExemption/@exemptCode"));
        Assert.AreEqual(exemptCode, _Value(doc, "//InvoiceDetailSummary/Tax/TaxDetail/TaxExemption/@exemptCode"));

        var read = InvoiceDescriptor.Load(new MemoryStream(data));
        Assert.AreEqual(category, read.GetTradeLineItems()[0].TaxCategoryCode);
        Assert.AreEqual(category, read.Taxes[0].CategoryCode);
    } // !TestTaxCategoriesWithoutRate()


    [TestMethod]
    public void TestHeaderLevelInvoiceIsRead()
    {
        // an invoice at header level: one summary per order, the tax only as total
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE cXML SYSTEM "http://xml.cxml.org/schemas/cXML/1.2.063/InvoiceDetail.dtd">
            <cXML xml:lang="en-US" payloadID="1@supplier" timestamp="2026-12-01T10:00:00-08:00">
              <Header>
                <From><Credential domain="NetworkId"><Identity>AN1</Identity></Credential></From>
                <To><Credential domain="NetworkId"><Identity>AN2</Identity></Credential></To>
                <Sender><Credential domain="NetworkId"><Identity>AN1</Identity></Credential><UserAgent>Test</UserAgent></Sender>
              </Header>
              <Request>
                <InvoiceDetailRequest>
                  <InvoiceDetailRequestHeader invoiceID="INV-123" invoiceDate="2026-12-01T10:00:00-08:00">
                    <InvoiceDetailHeaderIndicator isHeaderInvoice="yes"/>
                    <InvoiceDetailLineIndicator/>
                    <InvoicePartner><Contact role="remitTo"><Name xml:lang="en">Supplier Inc.</Name></Contact></InvoicePartner>
                    <InvoicePartner><Contact role="soldTo"><Name xml:lang="en">Buyer Corp.</Name></Contact></InvoicePartner>
                  </InvoiceDetailRequestHeader>
                  <InvoiceDetailHeaderOrder>
                    <InvoiceDetailOrderInfo>
                      <OrderReference orderID="PO-456"><DocumentReference payloadID="order@buyer"/></OrderReference>
                    </InvoiceDetailOrderInfo>
                    <InvoiceDetailOrderSummary invoiceLineNumber="1">
                      <SubtotalAmount><Money currency="USD">100.00</Money></SubtotalAmount>
                    </InvoiceDetailOrderSummary>
                  </InvoiceDetailHeaderOrder>
                  <InvoiceDetailSummary>
                    <SubtotalAmount><Money currency="USD">100.00</Money></SubtotalAmount>
                    <Tax><Money currency="USD">8.25</Money><Description xml:lang="en">Sales tax</Description></Tax>
                    <NetAmount><Money currency="USD">108.25</Money></NetAmount>
                  </InvoiceDetailSummary>
                </InvoiceDetailRequest>
              </Request>
            </cXML>
            """;
        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        Assert.AreEqual("INV-123", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate, "the date as written, without conversion");
        Assert.AreEqual("10:00:00", read.InvoiceIssueTime);
        Assert.AreEqual(CurrencyCodes.USD, read.Currency);
        Assert.AreEqual("Supplier Inc.", read.Seller.Name, "the remit-to party without an issuer");
        Assert.AreEqual("Buyer Corp.", read.Buyer.Name);
        Assert.AreEqual("PO-456", read.OrderNo);
        Assert.AreEqual(100m, read.GetTradeLineItems()[0].LineTotalAmount);
        Assert.AreEqual(8.25m, read.GetTradeLineItems()[0].TaxPercent, "the rate follows from the total tax");
        Assert.AreEqual(100m, read.TaxBasisAmount);
        Assert.AreEqual(108.25m, read.GrandTotalAmount);
        Assert.AreEqual(108.25m, read.DuePayableAmount);
    } // !TestHeaderLevelInvoiceIsRead()


    [TestMethod]
    public void TestShippingAndRoundingOfTheSummary()
    {
        var d = _CreateInvoice(false);
        d.AddApplicableTradeTax(198m, 19m, 37.62m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.AddApplicableTradeTax(275m, 7m, 19.25m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(473m, null, null, 473m, 56.87m, 529.87m, null, 529.87m);
        var text = Encoding.UTF8.GetString(_Save(d, _Settings()));

        // shipping that the net amount contains is a charge
        var withShipping = text.Replace("<TotalAmountWithoutTax>", "<ShippingAmount><Money currency=\"EUR\">10.00</Money></ShippingAmount><TotalAmountWithoutTax>")
            .Replace("<Money currency=\"EUR\">529.87</Money>", "<Money currency=\"EUR\">539.87</Money>");
        withShipping = Regex.Replace(withShipping, @"<Money currency=""EUR"">473\.00</Money>(\s*)</TotalAmountWithoutTax>", "<Money currency=\"EUR\">483.00</Money>$1</TotalAmountWithoutTax>", RegexOptions.None, TimeSpan.FromSeconds(1));
        var read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(withShipping)));
        Assert.AreEqual(10m, read.GetTradeCharges()[0].ActualAmount);
        Assert.AreEqual(10m, read.ChargeTotalAmount);
        Assert.AreEqual(539.87m, read.GrandTotalAmount);
        Assert.AreEqual(483m, read.TaxBasisAmount);

        // an amount due that differs from the net amount is rounding; special handling outside of the net amount is no charge
        var rounded = text.Replace("<TotalAmountWithoutTax>", "<SpecialHandlingAmount><Money currency=\"EUR\">0.13</Money></SpecialHandlingAmount><TotalAmountWithoutTax>");
        rounded = Regex.Replace(rounded, @"<DueAmount>(\s*)<Money currency=""EUR"">529\.87</Money>", "<DueAmount>$1<Money currency=\"EUR\">530.00</Money>", RegexOptions.None, TimeSpan.FromSeconds(1));
        read = InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(rounded)));
        Assert.IsEmpty(read.GetTradeCharges());
        Assert.AreEqual(0.13m, read.RoundingAmount);
        Assert.AreEqual(530m, read.DuePayableAmount);
    } // !TestShippingAndRoundingOfTheSummary()


    [TestMethod]
    public void TestHeaderDefaultsWithoutSettings()
    {
        var d = _CreateInvoice();
        var doc = _Document(_Save(d, new CxmlSettings { Timestamp = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.Zero), Test = true }));

        Assert.AreEqual("GLN", _Value(doc, "/cXML/Header/From/Credential/@domain"));
        Assert.AreEqual("4000001123452", _Value(doc, "/cXML/Header/From/Credential/Identity"));
        Assert.AreEqual("4000001987658", _Value(doc, "/cXML/Header/To/Credential/Identity"));
        Assert.AreEqual("4000001123452", _Value(doc, "/cXML/Header/Sender/Credential/Identity"));
        Assert.AreEqual("test", _Value(doc, "/cXML/Request/@deploymentMode"));
        StringAssert.EndsWith(_Value(doc, "/cXML/@payloadID"), "@openeinvoice");
    } // !TestHeaderDefaultsWithoutSettings()


    [TestMethod]
    public void TestRejectsInvoicesWithoutOrder()
    {
        var d = _CreateInvoice();
        d.OrderNo = null;
        d.GetTradeLineItems()[1].BuyerOrderReferencedDocument = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(d, _Settings()));

        d = _CreateInvoice();
        d.Type = InvoiceType.Correction;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(d, _Settings()));
    } // !TestRejectsInvoicesWithoutOrder()


    private static CxmlSettings _Settings() => new()
    {
        FromIdentity = "AN01000000001",
        ToIdentity = "AN01000000002",
        SharedSecret = "secret",
        PayloadId = "1@test",
        Timestamp = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.FromHours(1))
    };


    private static byte[] _Save(InvoiceDescriptor d, CxmlSettings settings)
    {
        using var stream = new MemoryStream();
        d.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Cxml, InvoiceOptionsBuilder.Create().UseCxml(settings).Build());
        return stream.ToArray();
    } // !_Save()


    private static XmlDocument _Document(byte[] data)
    {
        var doc = new XmlDocument { XmlResolver = null };
        using var reader = XmlReader.Create(new MemoryStream(data), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        doc.Load(reader);
        return doc;
    } // !_Document()


    private static string? _Value(XmlDocument doc, string xpath)
    {
        var node = doc.SelectSingleNode(xpath);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()


    private static InvoiceDescriptor _CreateInvoice(bool allowancesAndCharges = true)
    {
        var d = InvoiceDescriptor.CreateInvoice("RE-2026-471", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        d.SetSeller("Lieferant GmbH", "80333", "München", "Lieferantenstraße 20", CountryCodes.DE, globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"));
        d.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        d.SetSellerContact("Max Mustermann", phoneno: "+49 89 1234", emailAddress: "max@lieferant.de");
        d.SetBuyer("Kunden AG Mitte", "69876", "Frankfurt", "Kundenstraße 15", CountryCodes.DE, globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658"));
        d.AddBuyerTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);
        d.ShipTo = new Party { Name = "Kunden AG Lager", Postcode = "60311", City = "Frankfurt", Street = "Lagerweg 1", Country = CountryCodes.DE };
        d.OrderNo = "PO-4711";
        d.OrderDate = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
        d.ActualDeliveryDate = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);
        d.BillingPeriodStart = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified);
        d.BillingPeriodEnd = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        d.PaymentReference = "RE-2026-471";
        d.AddNote("Rechnung gemäß Bestellung");
        d.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001", name: "Lieferant GmbH");
        d.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

        var line = d.AddTradeLineItem("1", "Trennblätter A4", netUnitPrice: 9.90m, unitCode: QuantityCodes.H87, billedQuantity: 20m, lineTotalAmount: 198m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
            sellerAssignedID: "TB100A4", grossUnitPrice: 11m);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 220m, 22m, 10m, "Mengenrabatt");
        line.SetOrderReferencedDocument("PO-4711", null, "10");
        d.AddTradeLineItem("2", "Joghurt Banane", netUnitPrice: 5.50m, unitCode: QuantityCodes.H87, billedQuantity: 50m, lineTotalAmount: 275m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m, buyerAssignedID: "K-55");

        if (!allowancesAndCharges)
        {
            return d;
        }
        d.AddTradeCharge(473m, CurrencyCodes.EUR, 10m, null, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.FreightService);
        d.AddTradeAllowance(275m, CurrencyCodes.EUR, 5m, null, "Treuerabatt", TaxTypes.VAT, TaxCategoryCodes.S, 7m, AllowanceReasonCodes.Discount);
        d.AddApplicableTradeTax(208m, 19m, 39.52m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.AddApplicableTradeTax(270m, 7m, 18.90m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(473m, 10m, 5m, 478m, 58.42m, 536.42m, 0m, 536.42m);
        return d;
    } // !_CreateInvoice()
} // !CxmlTests
