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

namespace OpenEInvoice.Test;

/// <summary>
/// Tests for the UN/EDIFACT INVOIC message, directory D.96A
/// </summary>
[TestClass]
public class EdifactTests : TestBase
{
    private static readonly Encoding _Latin1 = Encoding.GetEncoding(28591);


    [TestMethod]
    public void TestInvoiceIsWrittenAsInterchange()
    {
        var segments = _Segments(_Save(_CreateInvoice(), _Settings()));

        Assert.AreEqual("UNA:+.? ", segments[0]);
        Assert.AreEqual("UNB+UNOC:3+4000001123452:14+4000001987658:14+261201:1030+RE2026471", segments[1], "the GLNs address the interchange");
        Assert.AreEqual("UNH+1+INVOIC:D:96A:UN", segments[2]);
        Assert.AreEqual("BGM+380+RE-2026-471+9", segments[3]);
        Assert.AreEqual("DTM+137:20261201:102", segments[4]);
        CollectionAssert.Contains(segments, "DTM+35:20261128:102");
        CollectionAssert.Contains(segments, "DTM+263:20261101-20261130:718");
        CollectionAssert.Contains(segments, "RFF+ON:PO-4711");
        CollectionAssert.Contains(segments, "DTM+171:20261120:102");
        CollectionAssert.Contains(segments, "NAD+SU+4000001123452::9++Lieferant GmbH+Lieferantenstraße 20+München++80333+DE");
        CollectionAssert.Contains(segments, "FII+RB+DE02120300000000202051:Lieferant GmbH+BYLADEM1001:25:17");
        CollectionAssert.Contains(segments, "RFF+VA:DE123456789");
        CollectionAssert.Contains(segments, "CTA+IC+:Max Mustermann");
        CollectionAssert.Contains(segments, "COM+?+49 89 1234:TE", "the plus sign is released");
        CollectionAssert.Contains(segments, "CUX+2:EUR:4");
        CollectionAssert.Contains(segments, "PAT+1");
        CollectionAssert.Contains(segments, "DTM+13:20261231:102");
        CollectionAssert.Contains(segments, "ALC+C++++FC:::Fracht");
        CollectionAssert.Contains(segments, "LIN+1++4012345001235:EN");
        CollectionAssert.Contains(segments, "PIA+5+TB100A4:SA");
        CollectionAssert.Contains(segments, "QTY+47:20:H87");
        CollectionAssert.Contains(segments, "PRI+AAA:9.9");
        CollectionAssert.Contains(segments, "PRI+AAB:11");
        CollectionAssert.Contains(segments, "TAX+7+VAT+++:::19+S");
        CollectionAssert.Contains(segments, "PCD+3:10");
        CollectionAssert.Contains(segments, "MOA+204:22");
        CollectionAssert.Contains(segments, "IMD+F++:::Joghurt Banane, ein sehr langer:Artikelname über fünfunddreißig", "names come in pieces of 35 characters");
        CollectionAssert.Contains(segments, "CNT+2:2");
        CollectionAssert.Contains(segments, "MOA+77:536.42");
        CollectionAssert.Contains(segments, "MOA+9:536.42");
        CollectionAssert.Contains(segments, "MOA+124:39.52");

        // UNT counts the segments from UNH to UNT
        var unh = segments.IndexOf("UNH+1+INVOIC:D:96A:UN");
        var unt = segments.FindIndex(s => s.StartsWith("UNT+", StringComparison.Ordinal));
        Assert.AreEqual($"UNT+{unt - unh + 1}+1", segments[unt]);
        Assert.AreEqual("UNZ+1+RE2026471", segments[segments.Count - 1]);
    } // !TestInvoiceIsWrittenAsInterchange()


    [TestMethod]
    public void TestSeparatorsAreReleased()
    {
        var d = _CreateInvoice();
        d.Notes.Clear();
        d.AddNote("Preise in EUR?, Rabatt+Fracht 'netto': ok", SubjectCodes.AAI);
        var data = _Save(d, _Settings());

        CollectionAssert.Contains(_Segments(data), "FTX+AAI+++Preise in EUR??, Rabatt?+Fracht ?'netto?'?: ok");

        var read = InvoiceDescriptor.Load(new MemoryStream(data));
        Assert.AreEqual("Preise in EUR?, Rabatt+Fracht 'netto': ok", read.Notes[0].Content);
        Assert.AreEqual(SubjectCodes.AAI, read.Notes[0].SubjectCode);
    } // !TestSeparatorsAreReleased()


    [TestMethod]
    public void TestInvoiceIsReadAndWrittenAgain()
    {
        var data = _Save(_CreateInvoice(), _Settings());
        var read = InvoiceDescriptor.Load(new MemoryStream(data));

        Assert.AreEqual(InvoiceType.Invoice, read.Type);
        Assert.AreEqual("RE-2026-471", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate);
        Assert.AreEqual(new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified), read.ActualDeliveryDate);
        Assert.AreEqual(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified), read.BillingPeriodStart);
        Assert.AreEqual(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified), read.BillingPeriodEnd);
        Assert.AreEqual(CurrencyCodes.EUR, read.Currency);
        Assert.AreEqual("PO-4711", read.OrderNo);
        Assert.AreEqual(new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified), read.OrderDate);
        Assert.AreEqual("DA-88", read.DespatchAdviceReferencedDocument.ID);

        Assert.AreEqual("Lieferant GmbH", read.Seller.Name);
        Assert.AreEqual("4000001123452", read.Seller.GlobalID.ID);
        Assert.AreEqual(GlobalIDSchemeIdentifiers.GLN, read.Seller.GlobalID.SchemeID);
        Assert.AreEqual("München", read.Seller.City);
        Assert.AreEqual(CountryCodes.DE, read.Seller.Country);
        Assert.AreEqual("DE123456789", read.SellerTaxRegistration.First(r => r.SchemeID == TaxRegistrationSchemeID.VA).No);
        Assert.AreEqual("201/113/40209", read.SellerTaxRegistration.First(r => r.SchemeID == TaxRegistrationSchemeID.FC).No);
        Assert.AreEqual("+49 89 1234", read.SellerContact.PhoneNo);
        Assert.AreEqual("max@lieferant.de", read.SellerContact.EmailAddress);
        Assert.AreEqual("DE02120300000000202051", read.GetCreditorFinancialAccounts()[0].IBAN);
        Assert.AreEqual("BYLADEM1001", read.GetCreditorFinancialAccounts()[0].BIC);
        Assert.AreEqual("Kunden AG Mitte", read.Buyer.Name);
        Assert.AreEqual("DE987654321", read.BuyerTaxRegistration[0].No);

        Assert.AreEqual("Zahlbar innerhalb 30 Tagen netto", read.GetTradePaymentTerms()[0].Description);
        Assert.AreEqual(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified), read.GetTradePaymentTerms()[0].DueDate);

        var lines = read.GetTradeLineItems();
        Assert.HasCount(2, lines);
        Assert.AreEqual("4012345001235", lines[0].GlobalID.ID);
        Assert.AreEqual("TB100A4", lines[0].SellerAssignedID);
        Assert.AreEqual("Trennblätter A4", lines[0].Name);
        Assert.AreEqual(20m, lines[0].BilledQuantity);
        Assert.AreEqual(QuantityCodes.H87, lines[0].UnitCode);
        Assert.AreEqual(9.9m, lines[0].NetUnitPrice);
        Assert.AreEqual(11m, lines[0].GrossUnitPrice);
        Assert.AreEqual(198m, lines[0].LineTotalAmount);
        Assert.AreEqual(19m, lines[0].TaxPercent);
        Assert.AreEqual("PO-4711", lines[0].BuyerOrderReferencedDocument.ID);
        Assert.AreEqual("10", lines[0].BuyerOrderReferencedDocument.LineID);
        Assert.AreEqual(22m, lines[0].GetSpecifiedTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(10m, lines[0].GetSpecifiedTradeAllowances()[0].ChargePercentage);
        Assert.AreEqual("Joghurt Banane, ein sehr langer Artikelname über fünfunddreißig Zeichen", lines[1].Name);
        Assert.AreEqual("K-55", lines[1].BuyerAssignedID);

        Assert.AreEqual(10m, read.GetTradeCharges()[0].ActualAmount);
        Assert.AreEqual(ChargeReasonCodes.FreightService, read.GetTradeCharges()[0].ReasonCode);
        Assert.AreEqual(19m, read.GetTradeCharges()[0].Tax.Percent);
        Assert.AreEqual(5m, read.GetTradeAllowances()[0].ActualAmount);
        Assert.AreEqual(AllowanceReasonCodes.Discount, read.GetTradeAllowances()[0].ReasonCode);

        Assert.AreEqual(473m, read.LineTotalAmount);
        Assert.AreEqual(478m, read.TaxBasisAmount);
        Assert.AreEqual(58.42m, read.TaxTotalAmount);
        Assert.AreEqual(536.42m, read.GrandTotalAmount);
        Assert.AreEqual(536.42m, read.DuePayableAmount);
        Assert.HasCount(2, read.Taxes);
        Assert.AreEqual(18.90m, read.Taxes[1].TaxAmount);
        Assert.AreEqual(270m, read.Taxes[1].BasisAmount);
        Assert.AreEqual(7m, read.Taxes[1].Percent);

        CollectionAssert.AreEqual(data, _Save(read, _Settings()), "what is read is written the same again");
    } // !TestInvoiceIsReadAndWrittenAgain()


    [TestMethod]
    public void TestCreditNoteRefersToTheInvoice()
    {
        var d = _CreateInvoice();
        d.Type = InvoiceType.CreditNote;
        d.AddInvoiceReferencedDocument("RE-2026-400", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified));
        var segments = _Segments(_Save(d, _Settings()));

        Assert.AreEqual("BGM+381+RE-2026-471+9", segments[3]);
        var index = segments.IndexOf("RFF+IV:RE-2026-400");
        Assert.IsGreaterThan(0, index);
        Assert.AreEqual("DTM+171:20261102:102", segments[index + 1]);

        var read = InvoiceDescriptor.Load(new MemoryStream(_Save(d, _Settings())));
        Assert.AreEqual(InvoiceType.CreditNote, read.Type);
        Assert.AreEqual("RE-2026-400", read.GetInvoiceReferencedDocuments()[0].ID);
        Assert.AreEqual(new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified), read.GetInvoiceReferencedDocuments()[0].IssueDateTime);
    } // !TestCreditNoteRefersToTheInvoice()


    [TestMethod]
    public void TestInterchangeTakesTheSettings()
    {
        var settings = new EdifactSettings
        {
            SenderId = "SENDER",
            SenderQualifier = "ZZ",
            RecipientId = "RECEIVER",
            RecipientQualifier = "ZZ",
            ControlReference = "4711",
            PreparationTime = new DateTime(2026, 12, 2, 8, 5, 0, DateTimeKind.Unspecified),
            Test = true
        };
        var segments = _Segments(_Save(_CreateInvoice(), settings));

        Assert.AreEqual("UNB+UNOC:3+SENDER:ZZ+RECEIVER:ZZ+261202:0805+4711++++++1", segments[1]);
        Assert.AreEqual("UNZ+1+4711", segments[segments.Count - 1]);
    } // !TestInterchangeTakesTheSettings()


    [TestMethod]
    public void TestOtherSeparatorsAndLineBreaksAreRead()
    {
        // a service string advice with other separators, one segment per line, no seller name, the seller as SE
        const string text = "UNA|*.# \"\r\nUNB*UNOC|3*SENDER|ZZ*RECEIVER|ZZ*210202|0930*3\"\r\nUNH*3*INVOIC|D|96A|UN\"\r\nBGM*380*INV#*0001*9\"\r\n"
            + "DTM*3|20210202|102\"\r\nNAD*BY*BUYERID||91\"\r\nNAD*SE*SELLERID||91\"\r\nLIN*1**ITEM0001|SA\"\r\nQTY*47|10|PCE\"\r\nMOA*203|125.00\"\r\n"
            + "UNS*S\"\r\nMOA*79|125.00\"\r\nUNT*10*3\"\r\nUNZ*1*3\"\r\n";
        var read = InvoiceDescriptor.Load(new MemoryStream(_Latin1.GetBytes(text)));

        Assert.AreEqual("INV*0001", read.InvoiceNo);
        Assert.AreEqual(new DateTime(2021, 2, 2, 0, 0, 0, DateTimeKind.Unspecified), read.InvoiceDate);
        Assert.AreEqual("SELLERID", read.Seller.ID.ID);
        Assert.AreEqual("BUYERID", read.Buyer.ID.ID);
        var line = read.GetTradeLineItems()[0];
        Assert.AreEqual("ITEM0001", line.SellerAssignedID);
        Assert.AreEqual(10m, line.BilledQuantity);
        Assert.AreEqual(12.5m, line.NetUnitPrice, "the price follows from the line amount");
        Assert.AreEqual(125m, read.LineTotalAmount);
    } // !TestOtherSeparatorsAndLineBreaksAreRead()


    [TestMethod]
    public void TestReverseChargeOfD96AIsRead()
    {
        var d = _CreateInvoice();
        var data = _Latin1.GetString(_Save(d, _Settings())).Replace("TAX+7+VAT+++:::7+S'", "TAX+7+VAT+++:::0+B'");
        var read = InvoiceDescriptor.Load(new MemoryStream(_Latin1.GetBytes(data)));

        Assert.AreEqual(TaxCategoryCodes.AE, read.GetTradeLineItems()[1].TaxCategoryCode, "B, the transferred VAT of D.96A");
    } // !TestReverseChargeOfD96AIsRead()


    [TestMethod]
    public void TestRejectsIncompleteInvoices()
    {
        var d = _CreateInvoice();
        d.GrandTotalAmount = null;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(d, _Settings()));

        d = _CreateInvoice();
        d.Type = InvoiceType.Unknown;
        Assert.ThrowsExactly<MissingDataException>(() => _Save(d, _Settings()));
    } // !TestRejectsIncompleteInvoices()


    [TestMethod]
    public void TestCharactersOutsideOfLatin1AreReplaced()
    {
        var d = _CreateInvoice();
        d.Buyer.Name = "Kunden 株式会社";
        CollectionAssert.Contains(_Segments(_Save(d, _Settings())), "NAD+BY+4000001987658::9++Kunden     +Kundenstraße 15+Frankfurt++69876+DE");
    } // !TestCharactersOutsideOfLatin1AreReplaced()


    private static EdifactSettings _Settings() => new() { PreparationTime = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Unspecified) };


    private static byte[] _Save(InvoiceDescriptor d, EdifactSettings settings)
    {
        using var stream = new MemoryStream();
        d.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.Edifact, InvoiceOptionsBuilder.Create().UseEdifact(settings).Build());
        return stream.ToArray();
    } // !_Save()


    /// <summary>
    /// The segments without their terminator; the service string advice is its own segment
    /// </summary>
    private static List<string> _Segments(byte[] data)
    {
        var text = _Latin1.GetString(data);
        var result = new List<string> { text.Substring(0, 8) };
        var current = new StringBuilder();
        var i = 9;
        while (i < text.Length)
        {
            var c = text[i++];
            if (c == '?')
            {
                current.Append(c).Append(text[i++]);
            }
            else if (c == '\'')
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        return result;
    } // !_Segments()


    private static InvoiceDescriptor _CreateInvoice()
    {
        var d = InvoiceDescriptor.CreateInvoice("RE-2026-471", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        d.SetSeller("Lieferant GmbH", "80333", "München", "Lieferantenstraße 20", CountryCodes.DE, globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"));
        d.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        d.AddSellerTaxRegistration("201/113/40209", TaxRegistrationSchemeID.FC);
        d.SetSellerContact("Max Mustermann", phoneno: "+49 89 1234", emailAddress: "max@lieferant.de");
        d.SetBuyer("Kunden AG Mitte", "69876", "Frankfurt", "Kundenstraße 15", CountryCodes.DE, globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658"));
        d.AddBuyerTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);
        d.OrderNo = "PO-4711";
        d.OrderDate = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
        d.SetDespatchAdviceReferencedDocument("DA-88", new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified));
        d.ActualDeliveryDate = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);
        d.BillingPeriodStart = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified);
        d.BillingPeriodEnd = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        d.AddNote("Rechnung gemäß Bestellung", SubjectCodes.AAI);
        d.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001", name: "Lieferant GmbH");
        d.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

        var line = d.AddTradeLineItem("1", "Trennblätter A4", netUnitPrice: 9.90m, unitCode: QuantityCodes.H87, billedQuantity: 20m, lineTotalAmount: 198m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
            sellerAssignedID: "TB100A4", grossUnitPrice: 11m);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 220m, 22m, 10m, "Mengenrabatt");
        line.SetOrderReferencedDocument("PO-4711", null, "10");
        d.AddTradeLineItem("2", "Joghurt Banane, ein sehr langer Artikelname über fünfunddreißig Zeichen", netUnitPrice: 5.50m, unitCode: QuantityCodes.H87,
            billedQuantity: 50m, lineTotalAmount: 275m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m, buyerAssignedID: "K-55");

        d.AddTradeCharge(473m, CurrencyCodes.EUR, 10m, null, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.FreightService);
        d.AddTradeAllowance(275m, CurrencyCodes.EUR, 5m, null, "Treuerabatt", TaxTypes.VAT, TaxCategoryCodes.S, 7m, AllowanceReasonCodes.Discount);
        d.AddApplicableTradeTax(208m, 19m, 39.52m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.AddApplicableTradeTax(270m, 7m, 18.90m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(473m, 10m, 5m, 478m, 58.42m, 536.42m, 0m, 536.42m);
        return d;
    } // !_CreateInvoice()
} // !EdifactTests
