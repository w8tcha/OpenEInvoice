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
/// Tests for the Tunisian e-invoice TEIF 1.8.8 (Tunisie TradeNet, El Fatoora)
/// </summary>
[TestClass]
public class TeifTests : TestBase
{
    [TestMethod]
    public void TestInvoiceFollowsTheSpecification()
    {
        var doc = _Save(_CreateInvoice());

        Assert.AreEqual("TEIF", doc.DocumentElement!.Name);
        Assert.AreEqual("1.8.8", _Value(doc, "/TEIF/@version"));
        Assert.AreEqual("TTN", _Value(doc, "/TEIF/@controlingAgency"));
        Assert.AreEqual("1234567APM000", _Value(doc, "/TEIF/InvoiceHeader/MessageSenderIdentifier"), "the separators are removed");
        Assert.AreEqual("I-01", _Value(doc, "/TEIF/InvoiceHeader/MessageSenderIdentifier/@type"));
        Assert.AreEqual("I-01", _Value(doc, "/TEIF/InvoiceHeader/MessageRecieverIdentifier/@type"));
        Assert.AreEqual("I-11", _Value(doc, "//Bgm/DocumentType/@code"));
        Assert.AreEqual("FAC-2026-001", _Value(doc, "//Bgm/DocumentIdentifier"));
        Assert.AreEqual("BC-77", _Value(doc, "//Bgm/DocumentReferences/DocumentReference/Reference[@refID='I-83']"));
        Assert.AreEqual("011226", _Value(doc, "//Dtm/DateText[@functionCode='I-31']"));
        Assert.AreEqual("311226", _Value(doc, "//Dtm/DateText[@functionCode='I-32']"));
        Assert.AreEqual("TechnoSoft SARL", _Value(doc, "//PartnerDetails[@functionCode='I-62']/Nad/PartnerName"));
        Assert.AreEqual("Qualification", _Value(doc, "//PartnerDetails[@functionCode='I-62']/Nad/PartnerName/@nameType"));
        Assert.AreEqual("DataCorp SA", _Value(doc, "//PartnerDetails[@functionCode='I-64']/Nad/PartnerName"));
        Assert.AreEqual("+216 71 123 456", _Value(doc, "//PartnerDetails[@functionCode='I-62']/CtaSection/Communication[ComMeansType='I-101']/ComAdress"));
        Assert.AreEqual("I-135", _Value(doc, "//PytSection/PytSectionDetails/PytPai/PaiMeansCode"));
        Assert.AreEqual("04018104004942712345", _Value(doc, "//PytFii/AccountHolder/AccountNumber"), "the Tunisian IBAN is written as RIB");

        // line 1: 15 days at 500.000 with a discount of 5 %
        Assert.AreEqual("5", _Value(doc, "//Lin[1]/LinAlc/Pcd/Percentage"));
        Assert.AreEqual("7500.000", _Value(doc, "//Lin[1]/LinAlc/Pcd/PercentageBasis"));
        Assert.AreEqual("500.000", _Value(doc, "//Lin[1]/LinMoa/MoaDetails/Moa[@amountTypeCode='I-183']/Amount"));
        Assert.AreEqual("7125.000", _Value(doc, "//Lin[1]/LinMoa/MoaDetails/Moa[@amountTypeCode='I-171']/Amount"));
        Assert.AreEqual("DAY", _Value(doc, "//Lin[1]/LinQty/Quantity/@measurementUnit"));

        Assert.AreEqual("8065.000", _Value(doc, "//InvoiceMoa/AmountDetails/Moa[@amountTypeCode='I-176']/Amount"));
        Assert.AreEqual("1416.750", _Value(doc, "//InvoiceMoa/AmountDetails/Moa[@amountTypeCode='I-181']/Amount"));
        Assert.AreEqual("9482.750", _Value(doc, "//InvoiceMoa/AmountDetails/Moa[@amountTypeCode='I-180']/Amount"), "net, VAT and stamp duty");
        Assert.AreEqual("1.000", _Value(doc, "//InvoiceTaxDetails[Tax/TaxTypeName/@code='I-1601']/AmountDetails/Moa[@amountTypeCode='I-178']/Amount"));
        Assert.AreEqual("7125.000", _Value(doc, "//InvoiceTaxDetails[Tax/TaxDetails/TaxRate='19']/AmountDetails/Moa[@amountTypeCode='I-177']/Amount"));
        Assert.AreEqual("1353.750", _Value(doc, "//InvoiceTaxDetails[Tax/TaxDetails/TaxRate='19']/AmountDetails/Moa[@amountTypeCode='I-178']/Amount"));
        Assert.AreEqual("63.000", _Value(doc, "//InvoiceTaxDetails[Tax/TaxDetails/TaxRate='7']/AmountDetails/Moa[@amountTypeCode='I-178']/Amount"));
    } // !TestInvoiceFollowsTheSpecification()


    [TestMethod]
    public void TestInvoiceIsReadAndWrittenAgain()
    {
        var doc = _Save(_CreateInvoice());
        var loaded = _Load(doc);

        Assert.AreEqual(InvoiceType.Invoice, loaded.Type);
        Assert.AreEqual(CurrencyCodes.TND, loaded.Currency);
        Assert.AreEqual("FAC-2026-001", loaded.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), loaded.InvoiceDate);
        Assert.AreEqual("1234567APM000", loaded.SellerTaxRegistration[0].No);
        Assert.AreEqual("DataCorp SA", loaded.Buyer.Name);
        Assert.AreEqual(3, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(375m, loaded.GetTradeLineItems()[0].GetSpecifiedTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(TaxTypes.BOL, loaded.GetTradeCharges()[0].Tax.TypeCode, "the stamp duty");
        Assert.AreEqual(9482.75m, loaded.GrandTotalAmount);
        Assert.AreEqual(1416.75m, loaded.TaxTotalAmount);
        Assert.AreEqual(doc.OuterXml, _Save(loaded).OuterXml, "the invoice is written again unchanged");
    } // !TestInvoiceIsReadAndWrittenAgain()


    [TestMethod]
    public void TestCreditNoteAndConsumer()
    {
        var desc = _CreateInvoice();
        desc.Type = InvoiceType.CreditNote;
        desc.Buyer = new Party { Name = "Nour Ben Ali", City = "Nabeul", Country = CountryCodes.TN };
        desc.BuyerTaxRegistration.Clear();
        desc.AddBuyerTaxRegistration("04801333", TaxRegistrationSchemeID.FC);
        desc.AddInvoiceReferencedDocument("FAC-2026-000", new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Unspecified));
        var doc = _Save(desc);

        Assert.AreEqual("I-12", _Value(doc, "//Bgm/DocumentType/@code"));
        Assert.AreEqual("FAC-2026-000", _Value(doc, "//DocumentReference/Reference[@refID='I-89']"));
        Assert.AreEqual("151126", _Value(doc, "//DocumentReference[Reference/@refID='I-89']/ReferenceDate/DateText"));
        Assert.AreEqual("I-02", _Value(doc, "//PartnerDetails[@functionCode='I-64']/Nad/PartnerIdentifier/@type"), "a CIN");
        Assert.AreEqual("Physical", _Value(doc, "//PartnerDetails[@functionCode='I-64']/Nad/PartnerName/@nameType"));

        var loaded = _Load(doc);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual("FAC-2026-000", loaded.GetInvoiceReferencedDocuments()[0].ID);
    } // !TestCreditNoteAndConsumer()


    [TestMethod]
    public void TestReadsGrossPricedInvoiceWithSwappedTaxAmounts()
    {
        // VAT from prices including VAT, basis (I-177) and amount (I-178) swapped, as in examples in circulation
        const string xml = "<TEIF version='1.8.8' controlingAgency='TTN'><InvoiceHeader><MessageSenderIdentifier type='I-01'>1427326WAM000</MessageSenderIdentifier>"
            + "<MessageRecieverIdentifier type='I-02'>04801333</MessageRecieverIdentifier></InvoiceHeader><InvoiceBody><Bgm><DocumentIdentifier>2023-1</DocumentIdentifier>"
            + "<DocumentType code='I-11'>Facture</DocumentType></Bgm><Dtm><DateText functionCode='I-31' format='ddMMyy'>180823</DateText></Dtm><PartnerSection>"
            + "<PartnerDetails functionCode='I-63'><Nad><PartnerIdentifier type='I-01'>1427326WAM000</PartnerIdentifier><PartnerName nameType='Qualification'>STE MEDIP</PartnerName></Nad></PartnerDetails>"
            + "<PartnerDetails functionCode='I-61'><Nad><PartnerIdentifier type='I-02'>04801333</PartnerIdentifier><PartnerName nameType='Physical'>Nour</PartnerName></Nad></PartnerDetails></PartnerSection>"
            + "<LinSection><Lin><ItemIdentifier>1</ItemIdentifier><LinImd><ItemCode>900001</ItemCode><ItemDescription>Frais</ItemDescription></LinImd><LinQty><Quantity measurementUnit='UNIT'>1.000</Quantity></LinQty>"
            + "<LinTax><TaxTypeName code='I-1602'>TVA</TaxTypeName><TaxDetails><TaxRate>7</TaxRate></TaxDetails></LinTax><LinMoa><MoaDetails><Moa currencyCodeList='ISO_4217' amountTypeCode='I-188'>"
            + "<Amount currencyIdentifier='TND'>560.750</Amount></Moa></MoaDetails></LinMoa></Lin></LinSection><InvoiceMoa><AmountDetails><Moa currencyCodeList='ISO_4217' amountTypeCode='I-180'>"
            + "<Amount currencyIdentifier='TND'>601.000</Amount></Moa></AmountDetails></InvoiceMoa><InvoiceTax><InvoiceTaxDetails><Tax><TaxTypeName code='I-1602'>TVA</TaxTypeName><TaxDetails><TaxRate>7</TaxRate></TaxDetails></Tax>"
            + "<AmountDetails><Moa currencyCodeList='ISO_4217' amountTypeCode='I-178'><Amount currencyIdentifier='TND'>560.750</Amount></Moa></AmountDetails>"
            + "<AmountDetails><Moa currencyCodeList='ISO_4217' amountTypeCode='I-177'><Amount currencyIdentifier='TND'>39.250</Amount></Moa></AmountDetails></InvoiceTaxDetails>"
            + "<InvoiceTaxDetails><Tax><TaxTypeName code='I-1601'>Droit de timbre</TaxTypeName><TaxDetails><TaxRate>0</TaxRate></TaxDetails></Tax>"
            + "<AmountDetails><Moa currencyCodeList='ISO_4217' amountTypeCode='I-178'><Amount currencyIdentifier='TND'>1.000</Amount></Moa></AmountDetails></InvoiceTaxDetails></InvoiceTax></InvoiceBody></TEIF>";
        var source = new XmlDocument();
        source.LoadXml(xml);
        var loaded = _Load(source);
        Assert.AreEqual("STE MEDIP", loaded.Seller.Name);
        Assert.AreEqual(39.25m, loaded.Taxes[0].TaxAmount, "the swapped amounts are recognised");
        Assert.AreEqual(601m, loaded.GrandTotalAmount);

        var doc = _Save(loaded);
        Assert.AreEqual("39.250", _Value(doc, "//InvoiceTaxDetails[Tax/TaxDetails/TaxRate='7']/AmountDetails/Moa[@amountTypeCode='I-178']/Amount"), "the given VAT is kept");
        Assert.AreEqual("601.000", _Value(doc, "//InvoiceMoa/AmountDetails/Moa[@amountTypeCode='I-180']/Amount"));
    } // !TestReadsGrossPricedInvoiceWithSwappedTaxAmounts()


    [TestMethod]
    public void TestRejectsWhatTtnDoesNotAccept()
    {
        var euro = _CreateInvoice();
        euro.Currency = CurrencyCodes.EUR;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(euro), "invoices are in TND");

        var noTaxId = _CreateInvoice();
        noTaxId.SellerTaxRegistration.Clear();
        noTaxId.AddSellerTaxRegistration("1234567APM001", TaxRegistrationSchemeID.FC);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(noTaxId), "the issuer is the main establishment 000");

        var allowance = _CreateInvoice();
        allowance.AddTradeAllowance(100m, CurrencyCodes.TND, 10m, "Remise", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        Assert.ThrowsExactly<MissingDataException>(() => _Save(allowance), "document allowances are not supported");

        var proforma = _CreateInvoice();
        proforma.Type = InvoiceType.ProformaInvoice;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(proforma));
    } // !TestRejectsWhatTtnDoesNotAccept()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("FAC-2026-001", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.TND);
        desc.SetSeller("TechnoSoft SARL", "1082", "Tunis", "15 Rue de la Liberté", CountryCodes.TN);
        desc.AddSellerTaxRegistration("1234567/A/P/M/000", TaxRegistrationSchemeID.FC);
        desc.SetSellerContact("Service client", phoneno: "+216 71 123 456", emailAddress: "contact@example.tn");
        desc.SetBuyer("DataCorp SA", "3000", "Sfax", "Zone Industrielle", CountryCodes.TN);
        desc.AddBuyerTaxRegistration("7654321BDM000", TaxRegistrationSchemeID.FC);
        desc.OrderNo = "BC-77";
        var line = desc.AddTradeLineItem("1", "Développement", netUnitPrice: 500m, unitCode: QuantityCodes.DAY, billedQuantity: 15m, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.TND, 7500m, 375m, 5m, "Remise");
        desc.AddTradeLineItem("2", "Formation", netUnitPrice: 300m, unitCode: QuantityCodes.DAY, billedQuantity: 3m, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        desc.AddTradeLineItem("3", "Livre", netUnitPrice: 20m, unitCode: QuantityCodes.H87, billedQuantity: 2m, categoryCode: TaxCategoryCodes.E, taxPercent: 0m);
        desc.AddTradeCharge(null, CurrencyCodes.TND, 1m, "Droit de timbre", TaxTypes.BOL, TaxCategoryCodes.O, 0m);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.CreditTransferNonSEPA);
        desc.AddCreditorFinancialAccount("TN59 0401 8104 0049 4271 2345", "BIATTNTT", bankName: "BIAT");
        desc.AddTradePaymentTerms("30 jours", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        return desc;
    } // !_CreateInvoice()


    private static XmlDocument _Save(InvoiceDescriptor desc)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Teif);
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
        var node = doc.SelectSingleNode(xpath);
        return node is XmlAttribute attribute ? attribute.Value : node?.InnerText;
    } // !_Value()
} // !TeifTests
