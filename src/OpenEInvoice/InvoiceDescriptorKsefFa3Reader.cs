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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Polish structured invoice FA(3) of the national e-invoicing system KSeF (Krajowy System e-Faktur).
/// </summary>
internal class InvoiceDescriptorKsefFa3Reader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("\"" + InvoiceDescriptorKsefFa3Writer.Namespace + "\"");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        doc.Load(stream);
        var nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("fa", InvoiceDescriptorKsefFa3Writer.Namespace);
        var root = doc.DocumentElement;
        var fa = root.SelectSingleNode("fa:Fa", nsmgr);

        string text(XmlNode node, string xpath) => XmlUtils.NodeAsString(node, xpath, nsmgr, null);
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var isCorrection = text(fa, "fa:RodzajFaktury") == "KOR";
        var grandTotal = number(fa, "fa:P_15") ?? 0m;
        // a correction that lowers the amounts is a credit note, written with positive amounts
        var sign = isCorrection && (grandTotal < 0m) ? -1m : 1m;
        var currency = (text(fa, "fa:KodWaluty") ?? "PLN").StringToEnum<CurrencyCodes>();

        var desc = InvoiceDescriptor.CreateInvoice(text(fa, "fa:P_2"), date(fa, "fa:P_1") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = !isCorrection ? (text(fa, "fa:Adnotacje/fa:P_17") == "1" ? InvoiceType.SelfBilledInvoice : InvoiceType.Invoice)
                                  : (sign < 0m ? InvoiceType.CreditNote : InvoiceType.Correction);

        // seller
        var seller = root.SelectSingleNode("fa:Podmiot1", nsmgr);
        desc.Seller = _ReadParty(seller, nsmgr);
        var nip = text(seller, "fa:DaneIdentyfikacyjne/fa:NIP");
        if (!string.IsNullOrWhiteSpace(nip))
        {
            desc.AddSellerTaxRegistration("PL" + nip, TaxRegistrationSchemeID.VA);
        }
        desc.SellerContact = _ReadContact(seller, nsmgr);

        // buyer
        var buyer = root.SelectSingleNode("fa:Podmiot2", nsmgr);
        desc.Buyer = _ReadParty(buyer, nsmgr);
        var buyerIds = buyer?.SelectSingleNode("fa:DaneIdentyfikacyjne", nsmgr);
        if (!string.IsNullOrWhiteSpace(text(buyerIds, "fa:NIP")))
        {
            desc.AddBuyerTaxRegistration("PL" + text(buyerIds, "fa:NIP"), TaxRegistrationSchemeID.VA);
        }
        else if (!string.IsNullOrWhiteSpace(text(buyerIds, "fa:NrVatUE")))
        {
            desc.AddBuyerTaxRegistration(text(buyerIds, "fa:KodUE") + text(buyerIds, "fa:NrVatUE"), TaxRegistrationSchemeID.VA);
        }
        else if (!string.IsNullOrWhiteSpace(text(buyerIds, "fa:NrID")))
        {
            desc.AddBuyerTaxRegistration(text(buyerIds, "fa:NrID"), TaxRegistrationSchemeID.FC);
        }
        if ((desc.Buyer != null) && !string.IsNullOrWhiteSpace(text(buyer, "fa:NrKlienta")))
        {
            desc.Buyer.ID = new GlobalID(null, text(buyer, "fa:NrKlienta"));
        }
        desc.BuyerContact = _ReadContact(buyer, nsmgr);

        // dates
        desc.ActualDeliveryDate = date(fa, "fa:P_6");
        if (fa.SelectSingleNode("fa:OkresFa", nsmgr) != null)
        {
            desc.SetBillingPeriod(date(fa, "fa:OkresFa/fa:P_6_Od"), date(fa, "fa:OkresFa/fa:P_6_Do"));
        }

        if (!string.IsNullOrWhiteSpace(text(fa, "fa:KursWalutyZ")))
        {
            desc.TaxExchangeRate = number(fa, "fa:KursWalutyZ");
            desc.TaxCurrency = CurrencyCodes.PLN;
        }

        // corrections
        desc.CreditNoteReasonCode = text(fa, "fa:PrzyczynaKorekty");
        foreach (XmlNode reference in fa.SelectNodes("fa:DaneFaKorygowanej", nsmgr))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "fa:NrFaKorygowanej"), date(reference, "fa:DataWystFaKorygowanej"));
        }

        // free text
        foreach (XmlNode entry in fa.SelectNodes("fa:DodatkowyOpis[not(fa:NrWiersza)]", nsmgr))
        {
            var key = text(entry, "fa:Klucz");
            var value = text(entry, "fa:Wartosc");
            if (key == InvoiceDescriptorKsefFa3Writer.PaymentTermsKey)
            {
                desc.AddTradePaymentTerms(value);
            }
            else
            {
                desc.AddNote(value, key == InvoiceDescriptorKsefFa3Writer.NoteKey ? null : key.StringToNullableEnum<SubjectCodes>());
            }
        }

        // lines
        var exemptionText = text(fa, "fa:Adnotacje/fa:Zwolnienie/fa:P_19A") ?? text(fa, "fa:Adnotacje/fa:Zwolnienie/fa:P_19B") ?? text(fa, "fa:Adnotacje/fa:Zwolnienie/fa:P_19C");
        var lineRates = new List<string>();
        decimal lineTotal = 0m;
        foreach (XmlNode row in fa.SelectNodes("fa:FaWiersz", nsmgr))
        {
            var rate = text(row, "fa:P_12");
            lineRates.Add(rate);
            var (category, percent) = _Category(rate);
            var quantity = sign * (number(row, "fa:P_8B") ?? 1m);
            var amount = sign * (number(row, "fa:P_11") ?? 0m);
            lineTotal += amount;
            var unit = text(row, "fa:P_8A")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.H87;
            var gtin = text(row, "fa:GTIN");

            var line = desc.AddTradeLineItem(text(row, "fa:P_7") ?? string.Empty,
                netUnitPrice: number(row, "fa:P_9A") ?? (quantity != 0m ? amount / quantity : amount),
                unitCode: unit,
                billedQuantity: quantity,
                lineTotalAmount: amount,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent,
                id: string.IsNullOrWhiteSpace(gtin) ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
                sellerAssignedID: text(row, "fa:Indeks") ?? string.Empty);
            if (category == TaxCategoryCodes.E)
            {
                line.TaxExemptionReason = exemptionText;
            }
        }

        // VAT breakdown from the totals per rate group
        decimal basisTotal = 0m;
        decimal taxTotal = 0m;
        foreach (XmlNode total in fa.SelectNodes("fa:*[starts-with(local-name(), 'P_13_')]", nsmgr))
        {
            var suffix = total.LocalName.Substring("P_13_".Length);
            var basis = sign * (number(total, ".") ?? 0m);
            var tax = sign * (number(fa, "fa:P_14_" + suffix) ?? 0m);
            var rates = lineRates.Where(r => InvoiceDescriptorKsefFa3Writer.TotalsSuffix(r) == suffix).Distinct().ToList();
            var rate = rates.Count > 0 ? rates[0] : _DefaultRate(suffix);
            if (rate == null)
            {
                continue;
            }
            var (category, percent) = _Category(rate);
            desc.AddApplicableTradeTax(basis, percent, tax, TaxTypes.VAT, category.Value,
                exemptionReason: category == TaxCategoryCodes.E ? exemptionText : null);
            basisTotal += basis;
            taxTotal += tax;
        }

        // payment
        var payment = fa.SelectSingleNode("fa:Platnosc", nsmgr);
        if (payment != null)
        {
            var form = text(payment, "fa:FormaPlatnosci");
            if (!string.IsNullOrWhiteSpace(form))
            {
                desc.SetPaymentMeans(_PaymentMeans(form));
            }
            else if (text(payment, "fa:PlatnoscInna") == "1")
            {
                desc.SetPaymentMeans(PaymentMeansTypeCodes.MutuallyDefined, text(payment, "fa:OpisPlatnosci") ?? string.Empty);
            }

            var terms = desc.GetTradePaymentTerms();
            var index = 0;
            foreach (XmlNode dueDate in payment.SelectNodes("fa:TerminPlatnosci/fa:Termin", nsmgr))
            {
                var due = date(dueDate, ".");
                if (index < terms.Count)
                {
                    terms[index].DueDate = due;
                }
                else
                {
                    desc.AddTradePaymentTerms(string.Empty, due);
                }
                index++;
            }

            foreach (XmlNode account in payment.SelectNodes("fa:RachunekBankowy", nsmgr))
            {
                desc.AddCreditorFinancialAccount(text(account, "fa:NrRB"), text(account, "fa:SWIFT"), bankName: text(account, "fa:NazwaBanku"));
            }
        }

        // transaction terms
        var contract = fa.SelectSingleNode("fa:WarunkiTransakcji/fa:Umowy", nsmgr);
        if (contract != null)
        {
            desc.SetContractReferencedDocument(text(contract, "fa:NrUmowy"), date(contract, "fa:DataUmowy"));
        }
        var order = fa.SelectSingleNode("fa:WarunkiTransakcji/fa:Zamowienia", nsmgr);
        if (order != null)
        {
            desc.SetBuyerOrderReferenceDocument(text(order, "fa:NrZamowienia"), date(order, "fa:DataZamowienia"));
        }

        var prepaid = number(fa, "fa:Rozliczenie/fa:SumaOdliczen");
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: basisTotal,
            taxTotalAmount: taxTotal,
            grandTotalAmount: sign * grandTotal,
            totalPrepaidAmount: prepaid,
            duePayableAmount: number(fa, "fa:Rozliczenie/fa:DoZaplaty") ?? (sign * grandTotal) - (prepaid ?? 0m));
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, XmlNamespaceManager nsmgr)
    {
        if (node == null)
        {
            return null;
        }

        var line1 = XmlUtils.NodeAsString(node, "fa:Adres/fa:AdresL1", nsmgr, null);
        var line2 = XmlUtils.NodeAsString(node, "fa:Adres/fa:AdresL2", nsmgr, null)?.Trim();
        string postcode = null;
        string city = line2;
        // "00-950 Warszawa": a first word with a digit is the post code
        var space = line2?.IndexOf(' ') ?? -1;
        if ((space > 0) && line2.Substring(0, space).Any(char.IsDigit))
        {
            postcode = line2.Substring(0, space);
            city = line2.Substring(space + 1).Trim();
        }
        if (string.IsNullOrWhiteSpace(line2))
        {
            city = line1;
        }

        var gln = XmlUtils.NodeAsString(node, "fa:Adres/fa:GLN", nsmgr, null);
        return new Party
        {
            Name = XmlUtils.NodeAsString(node, "fa:DaneIdentyfikacyjne/fa:Nazwa", nsmgr, null),
            Street = string.IsNullOrWhiteSpace(line2) ? null : line1,
            Postcode = postcode,
            City = city,
            Country = XmlUtils.NodeAsString(node, "fa:Adres/fa:KodKraju", nsmgr, null)?.StringToNullableEnum<CountryCodes>(),
            GlobalID = string.IsNullOrWhiteSpace(gln) ? null : new GlobalID(GlobalIDSchemeIdentifiers.GLN, gln)
        };
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, XmlNamespaceManager nsmgr)
    {
        var contact = node?.SelectSingleNode("fa:DaneKontaktowe", nsmgr);
        if (contact == null)
        {
            return null;
        }
        return new Contact
        {
            EmailAddress = XmlUtils.NodeAsString(contact, "fa:Email", nsmgr, null),
            PhoneNo = XmlUtils.NodeAsString(contact, "fa:Telefon", nsmgr, null)
        };
    } // !_ReadContact()


    private static (TaxCategoryCodes? Category, decimal Percent) _Category(string rate) => rate switch
    {
        "0 KR" => (TaxCategoryCodes.Z, 0m),
        "0 WDT" => (TaxCategoryCodes.K, 0m),
        "0 EX" => (TaxCategoryCodes.G, 0m),
        "zw" => (TaxCategoryCodes.E, 0m),
        "oo" or "np II" => (TaxCategoryCodes.AE, 0m),
        "np I" => (TaxCategoryCodes.O, 0m),
        null => (null, 0m),
        _ => (TaxCategoryCodes.S, decimal.TryParse(rate, NumberStyles.Number, CultureInfo.InvariantCulture, out var percent) ? percent : 0m)
    };


    private static string _DefaultRate(string suffix) => suffix switch
    {
        "1" => "23",
        "2" => "8",
        "3" => "5",
        "4" => "4",
        "6_1" => "0 KR",
        "6_2" => "0 WDT",
        "6_3" => "0 EX",
        "7" => "zw",
        "8" => "np I",
        "9" => "np II",
        "10" => "oo",
        _ => null
    };


    private static PaymentMeansTypeCodes _PaymentMeans(string form) => form switch
    {
        "1" => PaymentMeansTypeCodes.InCash,
        "2" => PaymentMeansTypeCodes.BankCard,
        "4" => PaymentMeansTypeCodes.Cheque,
        "6" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
        _ => PaymentMeansTypeCodes.MutuallyDefined
    };
} // !InvoiceDescriptorKsefFa3Reader
