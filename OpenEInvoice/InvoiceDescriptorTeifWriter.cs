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
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Tunisian e-invoice TEIF 1.8.8 (Tunisie TradeNet, El Fatoora), without the XAdES signature
/// </summary>
internal class InvoiceDescriptorTeifWriter : IInvoiceDescriptorWriter
{
    internal const string Version = "1.8.8";

    /// <summary>
    /// Matricule fiscal: seven digits, control key, category code, VAT code and the number of the establishment (000, as TTN requires)
    /// </summary>
    internal const string TaxIdPattern = "^[0-9]{7}[ABCDEFGHJKLMNPQRSTVWXYZ][ABDNP][CMNP]000$";

    private const string _AnyTaxIdPattern = "^[0-9]{7}[A-Z][A-Z][A-Z][0-9]{3}$";

    private XmlWriter _Writer;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Teif)
        {
            throw new UnsupportedException($"The TEIF writer only writes format {ZUGFeRDFormats.Teif}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var lines = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        var nets = lines.ToDictionary(l => l, LineNet);
        var groups = lines.GroupBy(l => l.TaxPercent).OrderBy(g => g.Key)
            .Select(g => (Rate: g.Key, Basis: g.Sum(l => nets[l])))
            .Select(g => (g.Rate, g.Basis, Tax: _VatAmount(d, g.Rate, g.Basis)))
            .ToList();
        var stamps = d.GetTradeCharges().Where(_IsStampDuty).ToList();
        var lineTotal = nets.Values.Sum();
        var taxTotal = groups.Sum(g => g.Tax);
        var stampTotal = stamps.Sum(s => s.ActualAmount);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("TEIF");
            _Writer.WriteAttributeString("version", Version);
            _Writer.WriteAttributeString("controlingAgency", "TTN");

            var seller = TaxId(d.SellerTaxRegistration);
            var buyer = TaxId(d.BuyerTaxRegistration);
            _Writer.WriteStartElement("InvoiceHeader");
            _Identifier("MessageSenderIdentifier", seller, d.Seller);
            _Identifier("MessageRecieverIdentifier", buyer, d.Buyer);
            _Writer.WriteEndElement(); // !InvoiceHeader

            _Writer.WriteStartElement("InvoiceBody");
            _Writer.WriteStartElement("Bgm");
            _Element("DocumentIdentifier", _Cut(d.InvoiceNo, 70));
            _Writer.WriteStartElement("DocumentType");
            _Writer.WriteAttributeString("code", d.Type == InvoiceType.CreditNote ? "I-12" : "I-11");
            _Writer.WriteString(d.Type == InvoiceType.CreditNote ? "Facture d'avoir" : "Facture");
            _Writer.WriteEndElement(); // !DocumentType
            var references = new List<(string Code, string Value, DateTime? Date)>();
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                references.Add(("I-89", reference.ID, reference.IssueDateTime));
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                references.Add(("I-83", d.OrderNo, d.OrderDate));
            }
            if (!string.IsNullOrWhiteSpace(d.DespatchAdviceReferencedDocument?.ID))
            {
                references.Add(("I-84", d.DespatchAdviceReferencedDocument.ID, d.DespatchAdviceReferencedDocument.IssueDateTime));
            }
            if (references.Count > 0)
            {
                _Writer.WriteStartElement("DocumentReferences");
                foreach (var (code, value, date) in references)
                {
                    _Writer.WriteStartElement("DocumentReference");
                    _Reference(code, value, date);
                    _Writer.WriteEndElement(); // !DocumentReference
                }
                _Writer.WriteEndElement(); // !DocumentReferences
            }
            _Writer.WriteEndElement(); // !Bgm

            _Writer.WriteStartElement("Dtm");
            _Date("I-31", d.InvoiceDate.Value);
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("DateText");
                _Writer.WriteAttributeString("functionCode", "I-36");
                _Writer.WriteAttributeString("format", "ddMMyy-ddMMyy");
                _Writer.WriteString(FormatDate(d.BillingPeriodStart.Value) + "-" + FormatDate(d.BillingPeriodEnd.Value));
                _Writer.WriteEndElement();
            }
            var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
            if (due.HasValue)
            {
                _Date("I-32", due.Value);
            }
            _Writer.WriteEndElement(); // !Dtm

            _Writer.WriteStartElement("PartnerSection");
            _Partner("I-62", seller, d.Seller, d.SellerContact);
            _Partner("I-64", buyer, d.Buyer, d.BuyerContact);
            _Writer.WriteEndElement(); // !PartnerSection

            _WritePayment(d);

            var notes = d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)).ToList();
            if (notes.Count > 0)
            {
                _Writer.WriteStartElement("Ftx");
                foreach (var note in notes)
                {
                    _Writer.WriteStartElement("FreeTextDetail");
                    _Writer.WriteAttributeString("subjectCode", "I-48");
                    _Element("FreeTexts", _Cut(note.Content, 500));
                    _Writer.WriteEndElement(); // !FreeTextDetail
                }
                _Writer.WriteEndElement(); // !Ftx
            }

            _Writer.WriteStartElement("LinSection");
            var number = 0;
            foreach (var line in lines)
            {
                number++;
                _WriteLine(line, nets[line], number);
            }
            _Writer.WriteEndElement(); // !LinSection

            _Writer.WriteStartElement("InvoiceMoa");
            _AmountDetails("I-176", lineTotal);
            _AmountDetails("I-182", groups.Sum(g => g.Basis));
            _AmountDetails("I-181", taxTotal);
            _AmountDetails("I-180", lineTotal + taxTotal + stampTotal);
            _Writer.WriteEndElement(); // !InvoiceMoa

            _Writer.WriteStartElement("InvoiceTax");
            if (stampTotal != 0m)
            {
                _Writer.WriteStartElement("InvoiceTaxDetails");
                _Tax("Tax", "I-1601", "Droit de timbre", 0m);
                _AmountDetails("I-178", stampTotal);
                _Writer.WriteEndElement(); // !InvoiceTaxDetails
            }
            foreach (var (rate, basis, tax) in groups)
            {
                _Writer.WriteStartElement("InvoiceTaxDetails");
                _Tax("Tax", "I-1602", "TVA", rate);
                _AmountDetails("I-177", basis);
                _AmountDetails("I-178", tax);
                _Writer.WriteEndElement(); // !InvoiceTaxDetails
            }
            _Writer.WriteEndElement(); // !InvoiceTax

            _Writer.WriteEndElement(); // !InvoiceBody
            _Writer.WriteEndElement(); // !TEIF
            _Writer.WriteEndDocument();
            _Writer.Flush();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteLine(TradeLineItem line, decimal net, int number)
    {
        _Writer.WriteStartElement("Lin");
        _Element("ItemIdentifier", number.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteStartElement("LinImd");
        _Writer.WriteAttributeString("lang", "fr");
        _Writer.WriteElementString("ItemCode", _Cut(line.SellerAssignedID, 35) ?? _Cut(line.GlobalID?.ID, 35) ?? number.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteElementString("ItemDescription", _Cut(line.Name, 500) ?? string.Empty);
        _Writer.WriteEndElement(); // !LinImd

        _Writer.WriteStartElement("LinQty");
        _Writer.WriteStartElement("Quantity");
        _Writer.WriteAttributeString("measurementUnit", line.UnitCode?.EnumToString() ?? "C62");
        _Writer.WriteString(FormatAmount(line.BilledQuantity));
        _Writer.WriteEndElement(); // !Quantity
        _Writer.WriteEndElement(); // !LinQty

        _Tax("LinTax", "I-1602", "TVA", line.TaxPercent);

        var gross = Math.Round(_UnitPrice(line) * line.BilledQuantity, 3, MidpointRounding.AwayFromZero);
        var allowance = gross - net;
        if ((allowance > 0m) && (gross > 0m))
        {
            _Writer.WriteStartElement("LinAlc");
            _Writer.WriteStartElement("Alc");
            _Writer.WriteAttributeString("allowanceCode", "I-151");
            var reason = line.GetSpecifiedTradeAllowances().Select(a => a.Reason).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r));
            if (reason != null)
            {
                _Writer.WriteStartElement("SpecialServices");
                _Writer.WriteAttributeString("lang", "fr");
                _Writer.WriteString(_Cut(reason, 200));
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !Alc
            _Writer.WriteStartElement("Pcd");
            _Element("Percentage", Math.Round(allowance / gross * 100m, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture));
            _Element("PercentageBasis", FormatAmount(gross));
            _Writer.WriteEndElement(); // !Pcd
            _Writer.WriteEndElement(); // !LinAlc
        }

        _Writer.WriteStartElement("LinMoa");
        _MoaDetails("I-183", _UnitPrice(line));
        _MoaDetails("I-171", net);
        _Writer.WriteEndElement(); // !LinMoa

        if (!string.IsNullOrWhiteSpace(line.Description))
        {
            _Writer.WriteStartElement("LinFtx");
            _Writer.WriteStartElement("FreeTextDetail");
            _Writer.WriteAttributeString("subjectCode", "I-41");
            _Element("FreeTexts", _Cut(line.Description, 500));
            _Writer.WriteEndElement(); // !FreeTextDetail
            _Writer.WriteEndElement(); // !LinFtx
        }
        _Writer.WriteEndElement(); // !Lin
    } // !_WriteLine()


    private void _WritePayment(InvoiceDescriptor d)
    {
        var terms = string.Join(" ", d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        var account = d.GetCreditorFinancialAccounts().FirstOrDefault(a => AccountNumber(a) != null);
        var means = d.PaymentMeans?.TypeCode;
        if ((terms.Length == 0) && (account == null) && !means.HasValue)
        {
            return;
        }

        _Writer.WriteStartElement("PytSection");
        _Writer.WriteStartElement("PytSectionDetails");
        if (terms.Length > 0)
        {
            _Writer.WriteStartElement("Pyt");
            _Element("PaymentTearmsTypeCode", account != null ? "I-114" : "I-111");
            _Element("PaymentTearmsDescription", _Cut(terms, 500));
            _Writer.WriteEndElement(); // !Pyt
        }
        if (means.HasValue)
        {
            _Writer.WriteStartElement("PytPai");
            _Element("PaiConditionCode", account != null ? "I-122" : "I-121");
            _Element("PaiMeansCode", MeansCode(means.Value));
            _Writer.WriteEndElement(); // !PytPai
        }
        if (account != null)
        {
            _Writer.WriteStartElement("PytFii");
            _Writer.WriteAttributeString("functionCode", "I-142");
            _Writer.WriteStartElement("AccountHolder");
            _Element("AccountNumber", AccountNumber(account));
            _Element("OwnerIdentifier", _Cut(account.Name, 70));
            _Writer.WriteEndElement(); // !AccountHolder
            if (!string.IsNullOrWhiteSpace(account.BIC))
            {
                _Writer.WriteStartElement("InstitutionIdentification");
                _Writer.WriteAttributeString("nameCode", _Cut(account.BIC, 11));
                _Element("InstitutionName", _Cut(account.BankName, 70));
                _Writer.WriteEndElement(); // !InstitutionIdentification
            }
            _Writer.WriteEndElement(); // !PytFii
        }
        _Writer.WriteEndElement(); // !PytSectionDetails
        _Writer.WriteEndElement(); // !PytSection
    } // !_WritePayment()


    private void _Partner(string function, string id, Party party, Contact contact)
    {
        _Writer.WriteStartElement("PartnerDetails");
        _Writer.WriteAttributeString("functionCode", function);
        _Writer.WriteStartElement("Nad");
        _Identifier("PartnerIdentifier", id, party);
        var type = IdentifierType(id, party);
        if (!string.IsNullOrWhiteSpace(party?.Name))
        {
            _Writer.WriteStartElement("PartnerName");
            _Writer.WriteAttributeString("nameType", type is "I-02" or "I-03" ? "Physical" : "Qualification");
            _Writer.WriteString(_Cut(party.Name, 200));
            _Writer.WriteEndElement(); // !PartnerName
        }
        if ((party != null) && (party.Country.HasValue || !string.IsNullOrWhiteSpace(party.City) || !string.IsNullOrWhiteSpace(party.Street)))
        {
            _Writer.WriteStartElement("PartnerAdresses");
            _Writer.WriteAttributeString("lang", "fr");
            var description = string.Join(", ", new[] { party.Street, party.AddressLine3, party.Postcode, party.City }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
            _Writer.WriteElementString("AdressDescription", _Cut(description, 500) ?? string.Empty);
            _Element("Street", _Cut(party.Street, 35));
            _Element("CityName", _Cut(party.City, 35));
            _Element("PostalCode", _Cut(party.Postcode, 17));
            _Writer.WriteStartElement("Country");
            _Writer.WriteAttributeString("codeList", "ISO_3166-1");
            _Writer.WriteString((party.Country ?? CountryCodes.TN).EnumToString());
            _Writer.WriteEndElement(); // !Country
            _Writer.WriteEndElement(); // !PartnerAdresses
        }
        _Writer.WriteEndElement(); // !Nad

        if (!string.IsNullOrWhiteSpace(party?.SpecifiedLegalOrganization?.ID?.ID))
        {
            _Writer.WriteStartElement("RffSection");
            _Reference("I-815", party.SpecifiedLegalOrganization.ID.ID, null);
            _Writer.WriteEndElement(); // !RffSection
        }
        if (contact != null)
        {
            var name = _Cut(contact.Name ?? party?.Name, 200) ?? string.Empty;
            foreach (var (means, address) in new[] { ("I-101", contact.PhoneNo), ("I-102", contact.FaxNo), ("I-103", contact.EmailAddress) })
            {
                if (string.IsNullOrWhiteSpace(address))
                {
                    continue;
                }
                _Writer.WriteStartElement("CtaSection");
                _Writer.WriteStartElement("Contact");
                _Writer.WriteAttributeString("functionCode", "I-94");
                _Writer.WriteElementString("ContactIdentifier", "1");
                _Writer.WriteElementString("ContactName", name);
                _Writer.WriteEndElement(); // !Contact
                _Writer.WriteStartElement("Communication");
                _Element("ComMeansType", means);
                _Element("ComAdress", _Cut(address, 500));
                _Writer.WriteEndElement(); // !Communication
                _Writer.WriteEndElement(); // !CtaSection
            }
        }
        _Writer.WriteEndElement(); // !PartnerDetails
    } // !_Partner()


    private void _Identifier(string element, string id, Party party)
    {
        _Writer.WriteStartElement(element);
        _Writer.WriteAttributeString("type", IdentifierType(id, party));
        _Writer.WriteString(id);
        _Writer.WriteEndElement();
    } // !_Identifier()


    private void _Reference(string code, string value, DateTime? date)
    {
        _Writer.WriteStartElement("Reference");
        _Writer.WriteAttributeString("refID", code);
        _Writer.WriteString(_Cut(value, 200));
        _Writer.WriteEndElement(); // !Reference
        if (date.HasValue)
        {
            _Writer.WriteStartElement("ReferenceDate");
            _Date("I-38", date.Value);
            _Writer.WriteEndElement(); // !ReferenceDate
        }
    } // !_Reference()


    private void _Tax(string element, string code, string name, decimal rate)
    {
        _Writer.WriteStartElement(element);
        _Writer.WriteStartElement("TaxTypeName");
        _Writer.WriteAttributeString("code", code);
        _Writer.WriteString(name);
        _Writer.WriteEndElement(); // !TaxTypeName
        _Writer.WriteStartElement("TaxDetails");
        _Element("TaxRate", rate.ToString("0.##", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement(); // !TaxDetails
        _Writer.WriteEndElement();
    } // !_Tax()


    private void _Date(string function, DateTime date)
    {
        _Writer.WriteStartElement("DateText");
        _Writer.WriteAttributeString("functionCode", function);
        _Writer.WriteAttributeString("format", "ddMMyy");
        _Writer.WriteString(FormatDate(date));
        _Writer.WriteEndElement();
    } // !_Date()


    private void _AmountDetails(string code, decimal value)
    {
        _Writer.WriteStartElement("AmountDetails");
        _Moa(code, value);
        _Writer.WriteEndElement();
    } // !_AmountDetails()


    private void _MoaDetails(string code, decimal value)
    {
        _Writer.WriteStartElement("MoaDetails");
        _Moa(code, value);
        _Writer.WriteEndElement();
    } // !_MoaDetails()


    private void _Moa(string code, decimal value)
    {
        _Writer.WriteStartElement("Moa");
        _Writer.WriteAttributeString("currencyCodeList", "ISO_4217");
        _Writer.WriteAttributeString("amountTypeCode", code);
        _Writer.WriteStartElement("Amount");
        _Writer.WriteAttributeString("currencyIdentifier", "TND");
        _Writer.WriteString(FormatAmount(value));
        _Writer.WriteEndElement(); // !Amount
        _Writer.WriteEndElement(); // !Moa
    } // !_Moa()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value);
        }
    } // !_Element()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor);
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


    private static string _Check(InvoiceDescriptor d)
    {
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote))
        {
            return $"TEIF supports invoices (I-11) and credit notes (factures d'avoir, I-12), not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 70) || !d.InvoiceDate.HasValue)
        {
            return "The invoice needs its number (up to 70 characters) and date.";
        }
        if (d.Currency != CurrencyCodes.TND)
        {
            return "TEIF invoices are in Tunisian dinars (TND).";
        }
        var seller = TaxId(d.SellerTaxRegistration);
        if ((seller == null) || !Regex.IsMatch(seller, TaxIdPattern, RegexOptions.None, TimeSpan.FromSeconds(1)) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The seller needs its name and its matricule fiscal (tax registration FC or VA, 13 characters such as 1234567/A/P/M/000, main establishment 000).";
        }
        var buyer = TaxId(d.BuyerTaxRegistration);
        if ((buyer == null) || (buyer.Length > 35))
        {
            return "The buyer needs its identifier (tax registration FC or VA): matricule fiscal, CIN (8 digits), carte de séjour (9 digits) or a foreign tax number.";
        }
        if (d.Buyer?.Country is { } country && (country != CountryCodes.TN) && Regex.IsMatch(buyer, "^[0-9]{8,9}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "A foreign buyer is identified by its foreign tax number.";
        }
        var lines = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if (lines.Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        if (lines.Any(l => string.IsNullOrWhiteSpace(l.Name) || (l.TaxType is { } type && type != TaxTypes.VAT)))
        {
            return "Every line needs its name; lines carry VAT (TVA) only.";
        }
        if (lines.Any(l => l.GetSpecifiedTradeCharges().Any()))
        {
            return "Line charges are not supported by the TEIF writer.";
        }
        if (d.GetTradeAllowances().Any() || d.GetTradeCharges().Any(c => !_IsStampDuty(c)))
        {
            return "Document allowances and charges are not supported, except for the stamp duty (droit de timbre: a charge with tax type BOL).";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The VAT of a rate: as given in the invoice for the same basis (e.g. calculated from gross prices), else calculated
    /// </summary>
    private static decimal _VatAmount(InvoiceDescriptor d, decimal rate, decimal basis)
    {
        var given = d.Taxes.FirstOrDefault(t => (t.TypeCode ?? TaxTypes.VAT) == TaxTypes.VAT && (t.Percent == rate) && (Math.Round(t.BasisAmount, 3, MidpointRounding.AwayFromZero) == basis));
        var calculated = Math.Round(basis * rate / 100m, 3, MidpointRounding.AwayFromZero);
        return (given != null) && (Math.Abs(given.TaxAmount - calculated) <= 0.01m) ? Math.Round(given.TaxAmount, 3, MidpointRounding.AwayFromZero) : calculated;
    } // !_VatAmount()


    private static bool _IsStampDuty(TradeCharge charge) => (charge.Tax?.TypeCode == TaxTypes.BOL) || (charge.NonVATTaxCode == TaxTypes.BOL);


    /// <summary>
    /// The tax number without the separators: 1234567/A/P/M/000 becomes 1234567APM000
    /// </summary>
    internal static string TaxId(IEnumerable<TaxRegistration> registrations)
    {
        var value = registrations?.Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
            .OrderBy(r => r.SchemeID == TaxRegistrationSchemeID.FC ? 0 : 1)
            .Select(r => r.No?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        if (value == null)
        {
            return null;
        }
        var compact = Regex.Replace(value, "[\\s/.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)).ToUpperInvariant();
        if (compact.StartsWith("TN", StringComparison.Ordinal) && Regex.IsMatch(compact.Substring(2), _AnyTaxIdPattern, RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            compact = compact.Substring(2);
        }
        return Regex.IsMatch(compact, _AnyTaxIdPattern, RegexOptions.None, TimeSpan.FromSeconds(1)) || Regex.IsMatch(compact, "^[0-9]{8,9}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            ? compact : value;
    } // !TaxId()


    /// <summary>
    /// I-01 matricule fiscal, I-02 carte d'identité nationale, I-03 carte de séjour, I-04 foreign tax number
    /// </summary>
    internal static string IdentifierType(string id, Party party)
    {
        if (Regex.IsMatch(id ?? string.Empty, TaxIdPattern, RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "I-01";
        }
        if ((party?.Country ?? CountryCodes.TN) == CountryCodes.TN)
        {
            if (Regex.IsMatch(id ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return "I-02";
            }
            if (Regex.IsMatch(id ?? string.Empty, "^[0-9]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return "I-03";
            }
        }
        return "I-04";
    } // !IdentifierType()


    internal static string MeansCode(PaymentMeansTypeCodes means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "I-131",
        PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.BankCheque => "I-132",
        PaymentMeansTypeCodes.CertifiedCheque or PaymentMeansTypeCodes.CertifiedBankersDraft => "I-133",
        PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit => "I-134",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "I-135",
        _ => "I-137"
    };


    /// <summary>
    /// The account number has up to 20 characters: a Tunisian IBAN is written as its 20-digit RIB
    /// </summary>
    internal static string AccountNumber(BankAccount account)
    {
        var value = Regex.Replace(account?.IBAN ?? account?.ID ?? string.Empty, "\\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (Regex.IsMatch(value, "^TN[0-9]{22}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return value.Substring(4);
        }
        return (value.Length is > 0 and <= 20) ? value : null;
    } // !AccountNumber()


    internal static decimal LineNet(TradeLineItem line) => Math.Round(line.LineTotalAmount
        ?? (_UnitPrice(line) * line.BilledQuantity) - line.GetSpecifiedTradeAllowances().Sum(a => a.ActualAmount),
        3, MidpointRounding.AwayFromZero);


    private static decimal _UnitPrice(TradeLineItem line) => line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m);


    internal static string FormatDate(DateTime date) => date.ToString("ddMMyy", CultureInfo.InvariantCulture);
    internal static string FormatAmount(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero).ToString("0.000", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
} // !InvoiceDescriptorTeifWriter
