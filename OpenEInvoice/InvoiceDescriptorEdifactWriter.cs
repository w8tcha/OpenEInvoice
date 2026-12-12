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

namespace OpenEInvoice;

/// <summary>
/// Writes the UN/EDIFACT INVOIC message of directory D.96A (syntax UNOC, version 3) in an interchange: invoices, credit and debit notes
/// </summary>
internal class InvoiceDescriptorEdifactWriter : IInvoiceDescriptorWriter
{
    internal const string ServiceStringAdvice = "UNA:+.? '";
    internal const string MessageType = "INVOIC:D:96A:UN";

    /// <summary>
    /// The document types written, UN/EDIFACT 1001
    /// </summary>
    private static readonly InvoiceType[] _Types =
    [
        InvoiceType.Invoice, InvoiceType.CreditNote, InvoiceType.DebitNote, InvoiceType.Correction, InvoiceType.SelfBilledInvoice,
        InvoiceType.PrepaymentInvoice, InvoiceType.SelfBilledCreditNote, InvoiceType.PartialInvoice
    ];

    private readonly List<string> _Segments = [];


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Edifact)
        {
            throw new UnsupportedException($"The EDIFACT writer only writes format {ZUGFeRDFormats.Edifact}");
        }

        var error = _Check(descriptor);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        var d = descriptor;
        var settings = options?.Edifact ?? new EdifactSettings();
        _Segments.Clear();

        // the message
        _Segment("UNH", "1", MessageType);
        _Segment("BGM", d.Type.EnumToString(), d.InvoiceNo, "9");
        _Segment("DTM", _Date(137, d.InvoiceDate.Value));
        if (d.ActualDeliveryDate.HasValue)
        {
            _Segment("DTM", _Date(35, d.ActualDeliveryDate.Value));
        }
        if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _Segment("DTM", _Period(d.BillingPeriodStart.Value, d.BillingPeriodEnd.Value));
        }
        foreach (var note in d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)))
        {
            _Text(note.SubjectCode?.EnumToString() ?? "AAI", note.Content);
        }
        foreach (var terms in d.GetTradePaymentTerms().Where(t => !string.IsNullOrWhiteSpace(t.Description)))
        {
            _Text("AAB", terms.Description);
        }

        // SG1 references
        _Reference("ON", d.OrderNo, d.OrderDate);
        _Reference("VN", d.SellerOrderReferencedDocument?.ID, d.SellerOrderReferencedDocument?.IssueDateTime);
        _Reference("CR", d.ReferenceOrderNo, null);
        _Reference("CT", d.ContractReferencedDocument?.ID, d.ContractReferencedDocument?.IssueDateTime);
        _Reference("AAK", d.DespatchAdviceReferencedDocument?.ID, d.DespatchAdviceReferencedDocument?.IssueDateTime);
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            _Reference("IV", reference.ID, reference.IssueDateTime);
        }
        _Reference("PQ", d.PaymentReference, null);

        // SG2 parties
        _Party("SU", d.Seller, d.SellerTaxRegistration, d.SellerContact, d.GetCreditorFinancialAccounts());
        _Party("BY", d.Buyer, d.BuyerTaxRegistration, d.BuyerContact, []);
        _Party("DP", d.ShipTo, [], d.ShipToContact, []);
        _Party("IV", d.Invoicee, [], null, []);
        _Party("PE", d.Payee, [], null, []);

        // SG7 currency, SG8 payment terms
        _Segment("CUX", $"2:{_Escape(d.Currency.EnumToString())}:4");
        foreach (var terms in d.GetTradePaymentTerms().Where(t => t.DueDate.HasValue || t.Percentage.HasValue))
        {
            _Segment("PAT", "1");
            if (terms.DueDate.HasValue)
            {
                _Segment("DTM", _Date(13, terms.DueDate.Value));
            }
            if (terms.Percentage.HasValue)
            {
                _Segment("PCD", $"12:{_Number(terms.Percentage.Value)}");
            }
        }

        // SG15 allowances and charges of the document
        foreach (var allowanceCharge in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()))
        {
            _AllowanceCharge(allowanceCharge, true);
        }

        // SG25 lines
        var lines = d.GetTradeLineItems();
        var number = 0;
        foreach (var line in lines)
        {
            _Line(line, ++number);
        }

        // summary
        _Segment("UNS", "S");
        _Segment("CNT", $"2:{lines.Count.ToString(CultureInfo.InvariantCulture)}");
        _Amount(79, d.LineTotalAmount);
        _Amount(260, d.AllowanceTotalAmount);
        _Amount(259, d.ChargeTotalAmount);
        _Amount(125, d.TaxBasisAmount);
        _Amount(176, d.TaxTotalAmount);
        _Amount(77, d.GrandTotalAmount);
        _Amount(113, d.TotalPrepaidAmount);
        _Amount(165, d.RoundingAmount);
        _Amount(9, d.DuePayableAmount);
        foreach (var tax in d.Taxes)
        {
            _Tax(tax.TypeCode, tax.CategoryCode, tax.CategoryCode is TaxCategoryCodes.O ? null : tax.Percent);
            _Amount(125, tax.BasisAmount);
            _Amount(124, tax.TaxAmount);
        }
        _Segment("UNT", (_Segments.Count + 1).ToString(CultureInfo.InvariantCulture), "1");

        // the interchange around the message
        var controlReference = _ControlReference(settings, d);
        var time = settings.PreparationTime ?? DateTime.Now;
        var sender = _Participant(settings.SenderId, settings.SenderQualifier, d.Seller, d.SellerTaxRegistration);
        var recipient = _Participant(settings.RecipientId, settings.RecipientQualifier, d.Buyer, d.BuyerTaxRegistration);
        var header = _Build("UNB", "UNOC:3", sender, recipient, time.ToString("yyMMdd:HHmm", CultureInfo.InvariantCulture), _Escape(controlReference),
            settings.Test ? "" : null, settings.Test ? "" : null, settings.Test ? "" : null, settings.Test ? "" : null, settings.Test ? "" : null, settings.Test ? "1" : null);
        var trailer = _Build("UNZ", "1", _Escape(controlReference));

        var text = new StringBuilder(ServiceStringAdvice);
        text.Append(header);
        foreach (var segment in _Segments)
        {
            text.Append(segment);
        }
        text.Append(trailer);

        // UNOC is ISO 8859-1: characters outside of it become a space
        var encoding = Encoding.GetEncoding(28591, new EncoderReplacementFallback(" "), DecoderFallback.ReplacementFallback);
        var bytes = encoding.GetBytes(text.ToString());
        var streamPosition = stream.Position;
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _Line(TradeLineItem line, int number)
    {
        var gtin = line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN ? line.GlobalID.ID : null;
        var lineId = line.AssociatedDocument?.LineID?.Trim() ?? string.Empty;
        var numbered = (lineId.Length is > 0 and <= 6) && lineId.All(char.IsDigit);
        _Segment("LIN", numbered ? lineId : number.ToString(CultureInfo.InvariantCulture), null, string.IsNullOrWhiteSpace(gtin) ? null : $"{_Escape(gtin)}:EN");
        if (!string.IsNullOrWhiteSpace(line.SellerAssignedID))
        {
            _Segment("PIA", "5", $"{_Escape(line.SellerAssignedID)}:SA");
        }
        if (!string.IsNullOrWhiteSpace(line.BuyerAssignedID))
        {
            _Segment("PIA", "5", $"{_Escape(line.BuyerAssignedID)}:IN");
        }

        // the name in pieces of 35 characters, two per item description
        var pieces = _Split(line.Name ?? string.Empty, 35);
        for (var i = 0; i < pieces.Count; i += 2)
        {
            _Segment("IMD", "F", null, ":::" + _Escape(pieces[i]) + (i + 1 < pieces.Count ? ":" + _Escape(pieces[i + 1]) : string.Empty));
        }

        _Segment("QTY", $"47:{_Number(line.BilledQuantity)}" + (line.UnitCode.HasValue ? ":" + line.UnitCode.Value.EnumToString() : string.Empty));
        if (line.BillingPeriodStart.HasValue && line.BillingPeriodEnd.HasValue)
        {
            _Segment("DTM", _Period(line.BillingPeriodStart.Value, line.BillingPeriodEnd.Value));
        }
        if (!string.IsNullOrWhiteSpace(line.Description))
        {
            _Text("AAA", line.Description);
        }
        foreach (var note in line.AssociatedDocument?.Notes?.Where(n => !string.IsNullOrWhiteSpace(n.Content)) ?? [])
        {
            _Text("AAI", note.Content);
        }

        _Amount(203, line.LineTotalAmount ?? _LineTotal(line));

        var basis = line.NetQuantity is > 0m and not 1m ? $":::{_Number(line.NetQuantity.Value)}" + (line.UnitCode.HasValue ? ":" + line.UnitCode.Value.EnumToString() : string.Empty) : string.Empty;
        _Segment("PRI", $"AAA:{_Number(line.NetUnitPrice)}{basis}");
        if (line.GrossUnitPrice.HasValue && (line.GrossUnitPrice.Value != line.NetUnitPrice))
        {
            _Segment("PRI", $"AAB:{_Number(line.GrossUnitPrice.Value)}{basis}");
        }

        if (!string.IsNullOrWhiteSpace(line.BuyerOrderReferencedDocument?.ID))
        {
            _Segment("RFF", $"ON:{_Escape(line.BuyerOrderReferencedDocument.ID)}" + (string.IsNullOrWhiteSpace(line.BuyerOrderReferencedDocument.LineID) ? string.Empty : ":" + _Escape(line.BuyerOrderReferencedDocument.LineID)));
        }

        _Tax(line.TaxType, line.TaxCategoryCode, line.TaxCategoryCode is TaxCategoryCodes.O ? null : line.TaxPercent);

        foreach (var allowanceCharge in line.GetSpecifiedTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(line.GetSpecifiedTradeCharges()))
        {
            _AllowanceCharge(allowanceCharge, false);
        }
    } // !_Line()


    private void _AllowanceCharge(AbstractTradeAllowanceCharge allowanceCharge, bool document)
    {
        string code = null;
        if (allowanceCharge is TradeAllowance allowance)
        {
            code = allowance.ReasonCode?.EnumToString();
        }
        var service = allowanceCharge is TradeCharge charge ? charge.ReasonCode?.EnumToString() : null;
        var reason = _Split(allowanceCharge.Reason ?? string.Empty, 35).FirstOrDefault();
        _Segment("ALC", allowanceCharge.ChargeIndicator ? "C" : "A",
            code == null ? null : ":" + _Escape(code),
            null, null,
            (service == null) && string.IsNullOrEmpty(reason) ? null : $"{_Escape(service)}:::{_Escape(reason)}");
        if (allowanceCharge.ChargePercentage.HasValue)
        {
            _Segment("PCD", $"3:{_Number(allowanceCharge.ChargePercentage.Value)}");
        }
        _Amount(document ? 8 : (allowanceCharge.ChargeIndicator ? 23 : 204), allowanceCharge.ActualAmount);
        _Amount(25, allowanceCharge.BasisAmount);
        if (document && (allowanceCharge.Tax != null))
        {
            _Tax(allowanceCharge.Tax.TypeCode, allowanceCharge.Tax.CategoryCode, allowanceCharge.Tax.CategoryCode is TaxCategoryCodes.O ? null : allowanceCharge.Tax.Percent);
        }
    } // !_AllowanceCharge()


    private void _Party(string qualifier, Party party, IEnumerable<TaxRegistration> registrations, Contact contact, IEnumerable<BankAccount> accounts)
    {
        if ((party == null) || (string.IsNullOrWhiteSpace(party.Name) && string.IsNullOrWhiteSpace(party.GlobalID?.ID) && string.IsNullOrWhiteSpace(party.ID?.ID)))
        {
            return;
        }

        string identification = null;
        if ((party.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            identification = $"{_Escape(party.GlobalID.ID)}::9";
        }
        else if (!string.IsNullOrWhiteSpace(party.ID?.ID))
        {
            identification = $"{_Escape(party.ID.ID)}::{(qualifier == "SU" ? "91" : "92")}";
        }

        var names = _Split(party.Name ?? string.Empty, 35).Take(5).Select(_Escape).ToList();
        var streets = new[] { party.Street, party.Street2, party.AddressLine3 }.Where(s => !string.IsNullOrWhiteSpace(s))
            .SelectMany(s => _Split(s, 35)).Take(4).Select(_Escape).ToList();
        _Segment("NAD", qualifier, identification, null,
            names.Count > 0 ? string.Join(":", names) : null,
            streets.Count > 0 ? string.Join(":", streets) : null,
            _Escape(_Cut(party.City, 35)),
            _Escape(_Cut(party.CountrySubdivisionName, 9)),
            _Escape(_Cut(party.Postcode, 9)),
            party.Country.HasValue ? party.Country.Value.EnumToString() : null);

        foreach (var account in accounts.Where(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID)))
        {
            var name = _Escape(_Cut(account.Name, 35));
            _Segment("FII", "RB", $"{_Escape(account.IBAN ?? account.ID)}" + (string.IsNullOrEmpty(name) ? string.Empty : ":" + name),
                string.IsNullOrWhiteSpace(account.BIC) ? null : $"{_Escape(account.BIC)}:25:17");
        }

        foreach (var registration in registrations.Where(r => !string.IsNullOrWhiteSpace(r.No)))
        {
            _Reference(registration.SchemeID == TaxRegistrationSchemeID.VA ? "VA" : "FC", registration.No, null);
        }
        if (!string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization?.ID?.ID))
        {
            _Reference("XA", party.SpecifiedLegalOrganization.ID.ID, null);
        }

        if ((contact != null) && new[] { contact.Name, contact.PhoneNo, contact.EmailAddress, contact.FaxNo }.Any(v => !string.IsNullOrWhiteSpace(v)))
        {
            _Segment("CTA", "IC", string.IsNullOrWhiteSpace(contact.Name) ? null : ":" + _Escape(_Cut(contact.Name, 35)));
            if (!string.IsNullOrWhiteSpace(contact.PhoneNo))
            {
                _Segment("COM", $"{_Escape(contact.PhoneNo)}:TE");
            }
            if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
            {
                _Segment("COM", $"{_Escape(contact.EmailAddress)}:EM");
            }
            if (!string.IsNullOrWhiteSpace(contact.FaxNo))
            {
                _Segment("COM", $"{_Escape(contact.FaxNo)}:FX");
            }
        }
    } // !_Party()


    private void _Reference(string qualifier, string value, DateTime? date)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Segment("RFF", $"{qualifier}:{_Escape(value.Trim())}");
        if (date.HasValue)
        {
            _Segment("DTM", _Date(171, date.Value));
        }
    } // !_Reference()


    private void _Text(string subject, string text)
    {
        // up to five pieces of 70 characters per segment
        var pieces = _Split(text.Replace("\r", string.Empty).Replace('\n', ' '), 70);
        for (var i = 0; i < pieces.Count; i += 5)
        {
            _Segment("FTX", _Escape(subject), null, null, string.Join(":", pieces.Skip(i).Take(5).Select(_Escape)));
        }
    } // !_Text()


    private void _Tax(TaxTypes? type, TaxCategoryCodes? category, decimal? percent)
    {
        _Segment("TAX", "7", (type ?? TaxTypes.VAT).EnumToString(), null, null,
            percent.HasValue ? $":::{_Number(percent.Value)}" : null,
            category?.EnumToString());
    } // !_Tax()


    private void _Amount(int qualifier, decimal? value)
    {
        if (value.HasValue)
        {
            _Segment("MOA", $"{qualifier.ToString(CultureInfo.InvariantCulture)}:{_Number(Math.Round(value.Value, 2, MidpointRounding.AwayFromZero))}");
        }
    } // !_Amount()


    /// <summary>
    /// Adds a segment of the message; the values are escaped already, empty elements at the end are left out
    /// </summary>
    private void _Segment(string tag, params string[] elements) => _Segments.Add(_Build(tag, elements));


    private static string _Build(string tag, params string[] elements)
    {
        var values = elements.ToList();
        while ((values.Count > 0) && string.IsNullOrEmpty(values[values.Count - 1]))
        {
            values.RemoveAt(values.Count - 1);
        }
        return tag + (values.Count > 0 ? "+" + string.Join("+", values.Select(_TrimComponents)) : string.Empty) + "'";
    } // !_Build()


    /// <summary>
    /// Leaves out empty components at the end of an element, but not an escaped colon
    /// </summary>
    private static string _TrimComponents(string element)
    {
        var value = element ?? string.Empty;
        while (value.EndsWith(":", StringComparison.Ordinal))
        {
            var releases = value.Length - 1 - value.Substring(0, value.Length - 1).TrimEnd('?').Length;
            if (releases % 2 == 1)
            {
                break;
            }
            value = value.Substring(0, value.Length - 1);
        }
        return value;
    } // !_TrimComponents()


    /// <summary>
    /// Escapes the separators and the release character with the release character ?
    /// </summary>
    internal static string _Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '?' or '+' or ':' or '\'')
            {
                builder.Append('?');
            }
            builder.Append(c is '\r' or '\n' ? ' ' : c);
        }
        return builder.ToString();
    } // !_Escape()


    private static string _Date(int qualifier, DateTime date) => $"{qualifier.ToString(CultureInfo.InvariantCulture)}:{date:yyyyMMdd}:102";
    private static string _Period(DateTime start, DateTime end) => $"263:{start:yyyyMMdd}-{end:yyyyMMdd}:718";
    internal static string _Number(decimal value) => value.ToString("0.############", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());


    private static List<string> _Split(string value, int length)
    {
        var result = new List<string>();
        var text = value.Trim();
        while (text.Length > length)
        {
            var cut = text.LastIndexOf(' ', length);
            if (cut <= 0)
            {
                cut = length;
            }
            result.Add(text.Substring(0, cut).Trim());
            text = text.Substring(cut).Trim();
        }
        if (text.Length > 0)
        {
            result.Add(text);
        }
        return result;
    } // !_Split()


    private static decimal _LineTotal(TradeLineItem line)
    {
        var total = line.NetUnitPrice * line.BilledQuantity;
        return line.NetQuantity is > 0m ? total / line.NetQuantity.Value : total;
    } // !_LineTotal()


    /// <summary>
    /// Sender or recipient of the interchange: as set, else the GLN (qualifier 14), else the VAT identifier (ZZZ)
    /// </summary>
    private static string _Participant(string id, string qualifier, Party party, IEnumerable<TaxRegistration> registrations)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            return _Escape(id.Trim()) + (string.IsNullOrWhiteSpace(qualifier) ? string.Empty : ":" + _Escape(qualifier.Trim()));
        }
        if ((party?.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            return _Escape(party.GlobalID.ID.Trim()) + ":14";
        }
        var vat = registrations?.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.No))?.No;
        return _Escape(_Cut(vat ?? party?.Name ?? "UNKNOWN", 35)) + ":ZZZ";
    } // !_Participant()


    private static string _ControlReference(EdifactSettings settings, InvoiceDescriptor d)
    {
        var reference = string.IsNullOrWhiteSpace(settings.ControlReference) ? d.InvoiceNo : settings.ControlReference;
        reference = new string(reference.Where(char.IsLetterOrDigit).ToArray());
        if (reference.Length == 0)
        {
            reference = "1";
        }
        return reference.Length > 14 ? reference.Substring(reference.Length - 14) : reference;
    } // !_ControlReference()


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
        if (!_Types.Contains(d.Type))
        {
            return $"The EDIFACT writer supports invoices, credit and debit notes, corrections, self-billed and prepayment invoices, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Length > 35) || !d.InvoiceDate.HasValue)
        {
            return "The invoice needs its number (up to 35 characters) and its date.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "Seller and buyer need their names.";
        }
        if (d.GetTradeLineItems().Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        if (!d.GrandTotalAmount.HasValue || !d.DuePayableAmount.HasValue)
        {
            return "The invoice needs its totals (GrandTotalAmount, DuePayableAmount).";
        }
        return null;
    } // !_Check()
} // !InvoiceDescriptorEdifactWriter
