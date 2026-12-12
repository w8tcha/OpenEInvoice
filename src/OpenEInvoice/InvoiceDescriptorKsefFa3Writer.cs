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
/// Writes the Polish structured invoice FA(3) of the national e-invoicing system KSeF (Krajowy System e-Faktur).
/// </summary>
internal class InvoiceDescriptorKsefFa3Writer : IInvoiceDescriptorWriter
{
    internal const string Namespace = "http://crd.gov.pl/wzor/2025/06/25/13775/";

    /// <summary>
    /// EU member state codes of the FA(3) code list TKodyKrajowUE (Greece is EL)
    /// </summary>
    internal static readonly string[] EuVatPrefixes = ["AT", "BE", "BG", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "EL", "HR", "HU", "IE", "IT", "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE", "XI"];

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;
    private decimal _Sign;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.KsefFa3)
        {
            throw new UnsupportedException($"The KSeF writer only writes format {ZUGFeRDFormats.KsefFa3}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;
        _Sign = _IsCorrection(descriptor) && (descriptor.Type != InvoiceType.Correction) ? -1m : 1m;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            if ((options?.IncludeXmlComments ?? false) && (options.XmlHeaderComments != null))
            {
                foreach (var comment in options.XmlHeaderComments.Where(c => !string.IsNullOrEmpty(c)))
                {
                    _Writer.WriteComment(comment);
                }
            }

            _Writer.WriteStartElement("Faktura", Namespace);
            _WriteHeader();
            _WriteSeller();
            _WriteBuyer();
            _WriteInvoice();
            _Writer.WriteEndElement(); // !Faktura
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;
        var sellerNip = SellerNip(descriptor);

        if (!(descriptor.Type is InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.Correction or InvoiceType.SelfBilledInvoice))
        {
            error = $"KSeF FA(3) supports the invoice types {InvoiceType.Invoice}, {InvoiceType.SelfBilledInvoice}, {InvoiceType.CreditNote} and {InvoiceType.Correction}, not {descriptor.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (P_2) and the invoice date (P_1) are required.";
        }
        else if (!_IsValidNip(sellerNip))
        {
            error = "The seller needs a Polish tax identifier NIP (10 digits, optionally with prefix PL) as VAT or tax registration (Podmiot1/NIP).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Seller?.Name) || !descriptor.Seller.Country.HasValue || string.IsNullOrWhiteSpace(descriptor.Seller.Street))
        {
            error = "The seller name, street and country are required (Podmiot1).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Buyer?.Name))
        {
            error = "The buyer name is required (Podmiot2).";
        }
        else if (!descriptor.GrandTotalAmount.HasValue)
        {
            error = "The invoice total amount with VAT is required (P_15).";
        }
        else if (_IsCorrection(descriptor) && !descriptor.GetInvoiceReferencedDocuments().Any(d => !string.IsNullOrWhiteSpace(d.ID) && d.IssueDateTime.HasValue))
        {
            error = "A correction invoice (KOR) needs the number and date of the corrected invoice (DaneFaKorygowanej), see AddInvoiceReferencedDocument().";
        }
        else
        {
            foreach (var (category, percent) in descriptor.Taxes.Select(t => (t.CategoryCode, t.Percent))
                         .Concat(descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).Select(l => (l.TaxCategoryCode, l.TaxPercent))))
            {
                if (RateCode(category, percent, descriptor.Buyer?.Country) == null)
                {
                    error = $"The VAT category {category} with rate {percent}% cannot be written to KSeF FA(3): the Polish rates are 23, 22, 8, 7, 5, 4 and 3%, and the categories S, Z, E, AE, K, G and O.";
                    break;
                }
            }

            if ((error == null) && descriptor.Taxes.Any(t => t.CategoryCode == TaxCategoryCodes.E) && string.IsNullOrWhiteSpace(_ExemptionText(descriptor)))
            {
                error = "Exempt supplies (category E) need the legal basis of the exemption as exemption reason or code (P_19A).";
            }
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new MissingDataException(error);
        }
        return false;
    } // !Validate()


    /// <summary>
    /// Maps an EN 16931 VAT category and rate to the FA(3) rate code (P_12, TStawkaPodatku)
    /// </summary>
    internal static string RateCode(TaxCategoryCodes? category, decimal percent, CountryCodes? buyerCountry)
    {
        switch (category)
        {
            case TaxCategoryCodes.S:
            case null:
                var rate = percent.ToString("0.##", CultureInfo.InvariantCulture);
                return rate is "23" or "22" or "8" or "7" or "5" or "4" or "3" ? rate : null;
            case TaxCategoryCodes.Z:
                return "0 KR";
            case TaxCategoryCodes.K:
                return "0 WDT";
            case TaxCategoryCodes.G:
                return "0 EX";
            case TaxCategoryCodes.E:
                return "zw";
            case TaxCategoryCodes.AE:
                // domestic reverse charge (art. 17 ust. 1 pkt 7 and 8), otherwise services taxed where the buyer is (art. 100 ust. 1 pkt 4)
                return (buyerCountry ?? CountryCodes.PL) == CountryCodes.PL ? "oo" : "np II";
            case TaxCategoryCodes.O:
                return "np I";
            default:
                return null;
        }
    } // !RateCode()


    /// <summary>
    /// Field suffix of the FA(3) totals for a rate code: P_13_x / P_14_x
    /// </summary>
    internal static string TotalsSuffix(string rateCode) => rateCode switch
    {
        "23" or "22" => "1",
        "8" or "7" => "2",
        "5" => "3",
        "4" or "3" => "4",
        "0 KR" => "6_1",
        "0 WDT" => "6_2",
        "0 EX" => "6_3",
        "zw" => "7",
        "np I" => "8",
        "np II" => "9",
        "oo" => "10",
        _ => null
    };


    internal static string SellerNip(InvoiceDescriptor descriptor)
    {
        var no = descriptor.SellerTaxRegistration.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && _IsValidNip(_StripPrefix(t.No)))?.No
                 ?? descriptor.SellerTaxRegistration.FirstOrDefault(t => _IsValidNip(_StripPrefix(t.No)))?.No;
        return _StripPrefix(no);
    } // !SellerNip()


    private static bool _IsCorrection(InvoiceDescriptor descriptor) => descriptor.Type is InvoiceType.CreditNote or InvoiceType.Correction;


    private static string _StripPrefix(string no)
    {
        no = no?.Replace(" ", string.Empty).Replace("-", string.Empty);
        return (no != null) && no.StartsWith("PL", StringComparison.OrdinalIgnoreCase) ? no.Substring(2) : no;
    } // !_StripPrefix()


    private static bool _IsValidNip(string nip)
    {
        // pattern of etd:TNrNIP: [1-9]((\d[1-9])|([1-9]\d))\d{7}
        return (nip?.Length == 10) && nip.All(c => c >= '0' && c <= '9') && (nip[0] != '0') && ((nip[1] != '0') || (nip[2] != '0'));
    } // !_IsValidNip()


    private static string _ExemptionText(InvoiceDescriptor descriptor)
    {
        var tax = descriptor.Taxes.FirstOrDefault(t => (t.CategoryCode == TaxCategoryCodes.E) && (!string.IsNullOrWhiteSpace(t.ExemptionReason) || t.ExemptionReasonCode.HasValue));
        if (tax == null)
        {
            var line = descriptor.GetTradeLineItems().FirstOrDefault(l => (l.TaxCategoryCode == TaxCategoryCodes.E) && (!string.IsNullOrWhiteSpace(l.TaxExemptionReason) || l.TaxExemptionReasonCode.HasValue));
            return line == null ? null : (!string.IsNullOrWhiteSpace(line.TaxExemptionReason) ? line.TaxExemptionReason : line.TaxExemptionReasonCode.EnumToString());
        }
        return !string.IsNullOrWhiteSpace(tax.ExemptionReason) ? tax.ExemptionReason : tax.ExemptionReasonCode.EnumToString();
    } // !_ExemptionText()


    private void _WriteHeader()
    {
        _Writer.WriteStartElement("Naglowek");
        _Writer.WriteStartElement("KodFormularza");
        _Writer.WriteAttributeString("kodSystemowy", "FA (3)");
        _Writer.WriteAttributeString("wersjaSchemy", "1-0E");
        _Writer.WriteString("FA");
        _Writer.WriteEndElement();
        _Writer.WriteElementString("WariantFormularza", "3");
        _Writer.WriteElementString("DataWytworzeniaFa", DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        _Writer.WriteElementString("SystemInfo", "OpenEInvoice");
        _Writer.WriteEndElement(); // !Naglowek
    } // !_WriteHeader()


    private void _WriteSeller()
    {
        _Writer.WriteStartElement("Podmiot1");
        // the seller's EU VAT prefix, needed e.g. for intra-community supplies (art. 97 ust. 10)
        var buyerVatPrefix = _BuyerVatPrefix();
        if ((buyerVatPrefix != null) && (buyerVatPrefix != "PL") && EuVatPrefixes.Contains(buyerVatPrefix))
        {
            _Writer.WriteElementString("PrefiksPodatnika", "PL");
        }
        _Writer.WriteStartElement("DaneIdentyfikacyjne");
        _Writer.WriteElementString("NIP", SellerNip(_Descriptor));
        _Writer.WriteElementString("Nazwa", _Descriptor.Seller.Name);
        _Writer.WriteEndElement();
        _WriteAddress("Adres", _Descriptor.Seller);
        _WriteContact(_Descriptor.SellerContact);
        _Writer.WriteEndElement(); // !Podmiot1
    } // !_WriteSeller()


    private void _WriteBuyer()
    {
        _Writer.WriteStartElement("Podmiot2");
        _Writer.WriteStartElement("DaneIdentyfikacyjne");

        var taxNo = _BuyerTaxNo();
        var prefix = _BuyerVatPrefix();
        if ((taxNo != null) && ((prefix == "PL") || ((prefix == null) && (_Descriptor.Buyer.Country == CountryCodes.PL))) && _IsValidNip(_StripPrefix(taxNo)))
        {
            _Writer.WriteElementString("NIP", _StripPrefix(taxNo));
        }
        else if ((taxNo != null) && (prefix != null) && EuVatPrefixes.Contains(prefix))
        {
            _Writer.WriteElementString("KodUE", prefix);
            _Writer.WriteElementString("NrVatUE", taxNo.Replace(" ", string.Empty).Substring(2));
        }
        else if (taxNo != null)
        {
            if (_Descriptor.Buyer.Country.HasValue)
            {
                _Writer.WriteElementString("KodKraju", _Descriptor.Buyer.Country.Value.EnumToString());
            }
            _Writer.WriteElementString("NrID", taxNo);
        }
        else
        {
            _Writer.WriteElementString("BrakID", "1");
        }

        _Writer.WriteElementString("Nazwa", _Descriptor.Buyer.Name);
        _Writer.WriteEndElement(); // !DaneIdentyfikacyjne

        if (_Descriptor.Buyer.Country.HasValue && (!string.IsNullOrWhiteSpace(_Descriptor.Buyer.Street) || !string.IsNullOrWhiteSpace(_Descriptor.Buyer.City)))
        {
            _WriteAddress("Adres", _Descriptor.Buyer);
        }
        _WriteContact(_Descriptor.BuyerContact);
        if (!string.IsNullOrWhiteSpace(_Descriptor.Buyer.ID?.ID))
        {
            _Writer.WriteElementString("NrKlienta", _Descriptor.Buyer.ID.ID);
        }
        _Writer.WriteElementString("JST", "2");
        _Writer.WriteElementString("GV", "2");
        _Writer.WriteEndElement(); // !Podmiot2
    } // !_WriteBuyer()


    private string _BuyerTaxNo()
    {
        var no = _Descriptor.BuyerTaxRegistration.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No))?.No
                 ?? _Descriptor.BuyerTaxRegistration.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.No))?.No;
        return no?.Trim();
    } // !_BuyerTaxNo()


    private string _BuyerVatPrefix()
    {
        var no = _Descriptor.BuyerTaxRegistration.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No))?.No?.Trim();
        return (no?.Length > 2) && char.IsLetter(no[0]) && char.IsLetter(no[1]) ? no.Substring(0, 2).ToUpperInvariant() : null;
    } // !_BuyerVatPrefix()


    private void _WriteAddress(string elementName, Party party)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("KodKraju", party.Country.Value.EnumToString());
        var line1 = string.IsNullOrWhiteSpace(party.Street) ? party.City : party.Street;
        _Writer.WriteElementString("AdresL1", line1);
        var line2 = string.Join(" ", new[] { party.Postcode, string.IsNullOrWhiteSpace(party.Street) ? null : party.City }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
        if (!string.IsNullOrWhiteSpace(line2))
        {
            _Writer.WriteElementString("AdresL2", line2);
        }
        if ((party.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            _Writer.WriteElementString("GLN", party.GlobalID.ID);
        }
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteContact(Contact contact)
    {
        if (string.IsNullOrWhiteSpace(contact?.EmailAddress) && string.IsNullOrWhiteSpace(contact?.PhoneNo))
        {
            return;
        }
        _Writer.WriteStartElement("DaneKontaktowe");
        if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
        {
            _Writer.WriteElementString("Email", contact.EmailAddress.Trim());
        }
        if (!string.IsNullOrWhiteSpace(contact.PhoneNo))
        {
            var phone = contact.PhoneNo.Trim();
            _Writer.WriteElementString("Telefon", phone.Length > 16 ? phone.Substring(0, 16) : phone);
        }
        _Writer.WriteEndElement();
    } // !_WriteContact()


    private void _WriteInvoice()
    {
        var d = _Descriptor;
        var buyerCountry = d.Buyer?.Country;
        _Writer.WriteStartElement("Fa");
        _Writer.WriteElementString("KodWaluty", d.Currency.EnumToString());
        _Writer.WriteElementString("P_1", _Date(d.InvoiceDate));
        _Writer.WriteElementString("P_2", d.InvoiceNo);

        if (d.ActualDeliveryDate.HasValue)
        {
            _Writer.WriteElementString("P_6", _Date(d.ActualDeliveryDate));
        }
        else if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("OkresFa");
            _Writer.WriteElementString("P_6_Od", _Date(d.BillingPeriodStart));
            _Writer.WriteElementString("P_6_Do", _Date(d.BillingPeriodEnd));
            _Writer.WriteEndElement();
        }

        // totals per rate group, in the order of the schema
        var totals = new Dictionary<string, (decimal Basis, decimal Tax)>();
        foreach (var tax in d.Taxes)
        {
            var suffix = TotalsSuffix(RateCode(tax.CategoryCode, tax.Percent, buyerCountry));
            totals.TryGetValue(suffix, out var sum);
            totals[suffix] = (sum.Basis + tax.BasisAmount, sum.Tax + tax.TaxAmount);
        }

        var foreignCurrency = (d.Currency != CurrencyCodes.PLN) && d.TaxExchangeRate.HasValue;
        foreach (var suffix in new[] { "1", "2", "3", "4" })
        {
            if (totals.TryGetValue(suffix, out var t))
            {
                _Writer.WriteElementString("P_13_" + suffix, _Amount(_Sign * t.Basis));
                _Writer.WriteElementString("P_14_" + suffix, _Amount(_Sign * t.Tax));
                if (foreignCurrency)
                {
                    _Writer.WriteElementString("P_14_" + suffix + "W", _Amount(_Sign * t.Tax * d.TaxExchangeRate.Value));
                }
            }
        }
        foreach (var suffix in new[] { "6_1", "6_2", "6_3", "7", "8", "9", "10" })
        {
            if (totals.TryGetValue(suffix, out var t))
            {
                _Writer.WriteElementString("P_13_" + suffix, _Amount(_Sign * t.Basis));
            }
        }
        _Writer.WriteElementString("P_15", _Amount(_Sign * d.GrandTotalAmount));
        if (foreignCurrency)
        {
            _Writer.WriteElementString("KursWalutyZ", _Quantity(d.TaxExchangeRate.Value));
        }

        _WriteAnnotations(totals);

        _Writer.WriteElementString("RodzajFaktury", _IsCorrection(d) ? "KOR" : "VAT");
        if (_IsCorrection(d))
        {
            if (!string.IsNullOrWhiteSpace(d.CreditNoteReasonCode))
            {
                _Writer.WriteElementString("PrzyczynaKorekty", d.CreditNoteReasonCode);
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID) && r.IssueDateTime.HasValue))
            {
                _Writer.WriteStartElement("DaneFaKorygowanej");
                _Writer.WriteElementString("DataWystFaKorygowanej", _Date(reference.IssueDateTime));
                _Writer.WriteElementString("NrFaKorygowanej", reference.ID);
                _Writer.WriteElementString("NrKSeFN", "1");
                _Writer.WriteEndElement();
            }
        }

        // free text: notes and payment terms
        foreach (var note in d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)))
        {
            _WriteKeyValue(note.SubjectCode.HasValue ? note.SubjectCode.EnumToString() : NoteKey, note.Content);
        }
        foreach (var terms in d.GetTradePaymentTerms().Where(t => !string.IsNullOrWhiteSpace(t.Description)))
        {
            _WriteKeyValue(PaymentTermsKey, terms.Description);
        }

        _WriteLines(buyerCountry);
        _WriteSettlement();
        _WritePayment();
        _WriteTransactionTerms();
        _Writer.WriteEndElement(); // !Fa
    } // !_WriteInvoice()


    internal const string NoteKey = "Uwagi";
    internal const string PaymentTermsKey = "Warunki płatności";


    private void _WriteKeyValue(string key, string value)
    {
        _Writer.WriteStartElement("DodatkowyOpis");
        _Writer.WriteElementString("Klucz", key);
        _Writer.WriteElementString("Wartosc", _OneLine(value, 256));
        _Writer.WriteEndElement();
    } // !_WriteKeyValue()


    private void _WriteAnnotations(Dictionary<string, (decimal Basis, decimal Tax)> totals)
    {
        _Writer.WriteStartElement("Adnotacje");
        _Writer.WriteElementString("P_16", "2"); // cash accounting
        _Writer.WriteElementString("P_17", _Descriptor.Type == InvoiceType.SelfBilledInvoice ? "1" : "2"); // self-billing
        _Writer.WriteElementString("P_18", totals.ContainsKey("10") ? "1" : "2"); // reverse charge
        _Writer.WriteElementString("P_18A", "2"); // split payment
        _Writer.WriteStartElement("Zwolnienie");
        if (totals.ContainsKey("7"))
        {
            _Writer.WriteElementString("P_19", "1");
            _Writer.WriteElementString("P_19A", _OneLine(_ExemptionText(_Descriptor), 256));
        }
        else
        {
            _Writer.WriteElementString("P_19N", "1");
        }
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("NoweSrodkiTransportu");
        _Writer.WriteElementString("P_22N", "1");
        _Writer.WriteEndElement();
        _Writer.WriteElementString("P_23", "2"); // simplified triangular procedure
        _Writer.WriteStartElement("PMarzy");
        _Writer.WriteElementString("P_PMarzyN", "1");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Adnotacje
    } // !_WriteAnnotations()


    private void _WriteLines(CountryCodes? buyerCountry)
    {
        var no = 0;
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            _Writer.WriteStartElement("FaWiersz");
            _Writer.WriteElementString("NrWierszaFa", (++no).ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(line.Name))
            {
                _Writer.WriteElementString("P_7", _OneLine(line.Name, 512));
            }
            if (!string.IsNullOrWhiteSpace(line.SellerAssignedID))
            {
                _Writer.WriteElementString("Indeks", _OneLine(line.SellerAssignedID, 50));
            }
            if ((line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && !string.IsNullOrWhiteSpace(line.GlobalID.ID))
            {
                _Writer.WriteElementString("GTIN", line.GlobalID.ID);
            }
            if (line.UnitCode.HasValue)
            {
                _Writer.WriteElementString("P_8A", line.UnitCode.EnumToString());
            }
            _Writer.WriteElementString("P_8B", _Quantity(_Sign * line.BilledQuantity));
            _Writer.WriteElementString("P_9A", _Price(line.NetUnitPrice));
            _Writer.WriteElementString("P_11", _Amount(_Sign * (line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice))));
            _Writer.WriteElementString("P_12", RateCode(line.TaxCategoryCode, line.TaxPercent, buyerCountry));
            _Writer.WriteEndElement(); // !FaWiersz
        }

        // document level allowances and charges become lines with a negative or positive value, so the lines add up to the totals
        foreach (var charge in _Descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_Descriptor.GetTradeCharges()))
        {
            _Writer.WriteStartElement("FaWiersz");
            _Writer.WriteElementString("NrWierszaFa", (++no).ToString(CultureInfo.InvariantCulture));
            _Writer.WriteElementString("P_7", _OneLine(!string.IsNullOrWhiteSpace(charge.Reason) ? charge.Reason : (charge.ChargeIndicator ? "Opłata" : "Rabat"), 512));
            _Writer.WriteElementString("P_11", _Amount(_Sign * (charge.ChargeIndicator ? charge.ActualAmount : -charge.ActualAmount)));
            _Writer.WriteElementString("P_12", RateCode(charge.Tax?.CategoryCode, charge.Tax?.Percent ?? 0m, buyerCountry));
            _Writer.WriteEndElement(); // !FaWiersz
        }
    } // !_WriteLines()


    private void _WriteSettlement()
    {
        if (!(_Descriptor.TotalPrepaidAmount > 0m) || _IsCorrection(_Descriptor))
        {
            return;
        }

        _Writer.WriteStartElement("Rozliczenie");
        _Writer.WriteStartElement("Odliczenia");
        _Writer.WriteElementString("Kwota", _Amount(_Descriptor.TotalPrepaidAmount));
        _Writer.WriteElementString("Powod", "Zapłacono");
        _Writer.WriteEndElement();
        _Writer.WriteElementString("SumaOdliczen", _Amount(_Descriptor.TotalPrepaidAmount));
        _Writer.WriteElementString("DoZaplaty", _Amount(_Descriptor.DuePayableAmount ?? (_Descriptor.GrandTotalAmount - _Descriptor.TotalPrepaidAmount)));
        _Writer.WriteEndElement(); // !Rozliczenie
    } // !_WriteSettlement()


    private void _WritePayment()
    {
        var dueDates = _Descriptor.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).Select(t => t.DueDate).ToList();
        var means = _Descriptor.PaymentMeans?.TypeCode;
        var accounts = _Descriptor.CreditorBankAccounts.Where(a => !string.IsNullOrWhiteSpace(a.IBAN) && (a.IBAN.Replace(" ", string.Empty).Length >= 10)).ToList();
        if ((dueDates.Count == 0) && !means.HasValue && (accounts.Count == 0))
        {
            return;
        }

        _Writer.WriteStartElement("Platnosc");
        foreach (var dueDate in dueDates)
        {
            _Writer.WriteStartElement("TerminPlatnosci");
            _Writer.WriteElementString("Termin", _Date(dueDate));
            _Writer.WriteEndElement();
        }

        if (means.HasValue)
        {
            var form = PaymentForm(means.Value);
            if (form != null)
            {
                _Writer.WriteElementString("FormaPlatnosci", form);
            }
            else
            {
                _Writer.WriteElementString("PlatnoscInna", "1");
                _Writer.WriteElementString("OpisPlatnosci", _OneLine(!string.IsNullOrWhiteSpace(_Descriptor.PaymentMeans.Information) ? _Descriptor.PaymentMeans.Information : means.Value.EnumToString(), 256));
            }
        }

        foreach (var account in accounts)
        {
            _Writer.WriteStartElement("RachunekBankowy");
            _Writer.WriteElementString("NrRB", account.IBAN.Replace(" ", string.Empty));
            if (!string.IsNullOrWhiteSpace(account.BIC))
            {
                _Writer.WriteElementString("SWIFT", account.BIC.Trim());
            }
            if (!string.IsNullOrWhiteSpace(account.BankName))
            {
                _Writer.WriteElementString("NazwaBanku", _OneLine(account.BankName, 256));
            }
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Platnosc
    } // !_WritePayment()


    /// <summary>
    /// Maps the UNTDID 4461 payment means to the FA(3) payment form (TFormaPlatnosci), null if there is none
    /// </summary>
    internal static string PaymentForm(PaymentMeansTypeCodes means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "1",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "2",
        PaymentMeansTypeCodes.Cheque => "4",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "6",
        _ => null
    };


    private void _WriteTransactionTerms()
    {
        var contract = _Descriptor.ContractReferencedDocument;
        var hasContract = !string.IsNullOrWhiteSpace(contract?.ID);
        var hasOrder = !string.IsNullOrWhiteSpace(_Descriptor.OrderNo);
        if (!hasContract && !hasOrder)
        {
            return;
        }

        _Writer.WriteStartElement("WarunkiTransakcji");
        if (hasContract)
        {
            _Writer.WriteStartElement("Umowy");
            if (contract.IssueDateTime.HasValue)
            {
                _Writer.WriteElementString("DataUmowy", _Date(contract.IssueDateTime));
            }
            _Writer.WriteElementString("NrUmowy", contract.ID);
            _Writer.WriteEndElement();
        }
        if (hasOrder)
        {
            _Writer.WriteStartElement("Zamowienia");
            if (_Descriptor.OrderDate.HasValue)
            {
                _Writer.WriteElementString("DataZamowienia", _Date(_Descriptor.OrderDate));
            }
            _Writer.WriteElementString("NrZamowienia", _Descriptor.OrderNo);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !WarunkiTransakcji
    } // !_WriteTransactionTerms()


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Amount(decimal? value) => _formatDecimal(value ?? 0m, 2);
    private static string _Price(decimal value) => Math.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);
    private static string _Quantity(decimal value) => Math.Round(value, 6, MidpointRounding.AwayFromZero).ToString("0.######", CultureInfo.InvariantCulture);


    private static string _OneLine(string value, int maxLength)
    {
        var text = string.Join(" ", value.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim())).Trim();
        return text.Length > maxLength ? text.Substring(0, maxLength) : text;
    } // !_OneLine()
} // !InvoiceDescriptorKsefFa3Writer
