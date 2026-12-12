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
/// Writes the Thai e-Tax Invoice of ETDA (ขมธอ. 3-2560, version 2.0): the tax invoice (388) and the debit and credit notes (80, 81),
/// without the XAdES signature
/// </summary>
internal class InvoiceDescriptorThaiETaxWriter : IInvoiceDescriptorWriter
{
    internal const string NsPrefix = "urn:etda:uncefact:data:standard:";

    /// <summary>
    /// The purpose codes of debit notes (DBN) and credit notes (CDN) for goods (G) and services (S)
    /// </summary>
    internal static readonly string[] DebitPurposes = ["DBNG01", "DBNG02", "DBNG99", "DBNS01", "DBNS02", "DBNS99"];
    internal static readonly string[] CreditPurposes = ["CDNG01", "CDNG02", "CDNG03", "CDNG04", "CDNG05", "CDNG99", "CDNS01", "CDNS02", "CDNS03", "CDNS04", "CDNS99"];

    private XmlWriter _Writer;
    private string _Ram;


    /// <summary>
    /// TaxInvoice or DebitCreditNote
    /// </summary>
    internal static string Root(InvoiceType type) => type is InvoiceType.CreditNote or InvoiceType.DebitNote ? "DebitCreditNote" : "TaxInvoice";


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.ThaiETax)
        {
            throw new UnsupportedException($"The Thai e-Tax writer only writes format {ZUGFeRDFormats.ThaiETax}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var root = Root(d.Type);
        var note = root == "DebitCreditNote";
        _Ram = $"{NsPrefix}{root}_ReusableAggregateBusinessInformationEntity:2";
        var currency = d.Currency.EnumToString();
        var amounts = Calculate(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("rsm", $"{root}_CrossIndustryInvoice", $"{NsPrefix}{root}_CrossIndustryInvoice:2");
            _Writer.WriteAttributeString("xmlns", "ram", null, _Ram);

            _Writer.WriteStartElement("rsm", "ExchangedDocumentContext", null);
            _Start("GuidelineSpecifiedDocumentContextParameter");
            _Writer.WriteStartElement("ram", "ID", _Ram);
            _Writer.WriteAttributeString("schemeAgencyID", "ETDA");
            _Writer.WriteString("ER3-2560");
            _Writer.WriteEndElement();
            _End();
            _Writer.WriteEndElement(); // !ExchangedDocumentContext

            _Writer.WriteStartElement("rsm", "ExchangedDocument", null);
            _Element("ID", d.InvoiceNo.Trim());
            var (typeCode, name) = d.Type switch
            {
                InvoiceType.CreditNote => ("81", "ใบลดหนี้"),
                InvoiceType.DebitNote => ("80", "ใบเพิ่มหนี้"),
                _ => ("388", "ใบกำกับภาษี")
            };
            _Element("Name", name);
            _Element("TypeCode", typeCode);
            _Element("IssueDateTime", _DateTime(d.InvoiceDate.Value));
            var notes = d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)).Select(n => n.Content.Trim()).ToList();
            if (note)
            {
                var purpose = PurposeCode(d);
                // the first note is the reason, needed for the purpose codes 99
                if ((notes.Count > 0) || purpose.EndsWith("99", StringComparison.Ordinal))
                {
                    _Element("Purpose", _Cut(notes.FirstOrDefault(), 256));
                    notes = [.. notes.Skip(1)];
                }
                _Element("PurposeCode", purpose);
            }
            _Element("CreationDateTime", _DateTime(d.InvoiceDate.Value));
            foreach (var text in notes)
            {
                _Start("IncludedNote");
                _Element("Content", _Cut(text, 512));
                _End();
            }
            _Writer.WriteEndElement(); // !ExchangedDocument

            _Writer.WriteStartElement("rsm", "SupplyChainTradeTransaction", null);
            _Start("ApplicableHeaderTradeAgreement");
            _WriteParty("SellerTradeParty", d.Seller, d.SellerContact, SellerTaxId(d));
            _WriteParty("BuyerTradeParty", d.Buyer, d.BuyerContact, BuyerTaxId(d));
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Start("BuyerOrderReferencedDocument");
                _Element("IssuerAssignedID", _Cut(d.OrderNo, 35));
                if (d.OrderDate.HasValue)
                {
                    _Element("IssueDateTime", _DateTime(d.OrderDate.Value));
                }
                _Element("ReferenceTypeCode", "ON");
                _End();
            }
            if (note)
            {
                foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
                {
                    _Start("AdditionalReferencedDocument");
                    _Element("IssuerAssignedID", _Cut(reference.ID, 35));
                    if (reference.IssueDateTime.HasValue)
                    {
                        _Element("IssueDateTime", _DateTime(reference.IssueDateTime.Value));
                    }
                    _Element("ReferenceTypeCode", "388");
                    _End();
                }
            }
            _End(); // !ApplicableHeaderTradeAgreement

            _Start("ApplicableHeaderTradeDelivery");
            if (d.ShipTo != null)
            {
                _WriteParty("ShipToTradeParty", d.ShipTo, null, null);
            }
            if (d.ActualDeliveryDate.HasValue)
            {
                _Start("ActualDeliverySupplyChainEvent");
                _Element("OccurrenceDateTime", _DateTime(d.ActualDeliveryDate.Value));
                _End();
            }
            _End(); // !ApplicableHeaderTradeDelivery

            _Start("ApplicableHeaderTradeSettlement");
            _Writer.WriteStartElement("ram", "InvoiceCurrencyCode", _Ram);
            _Writer.WriteAttributeString("listID", "ISO 4217 3A");
            _Writer.WriteString(currency);
            _Writer.WriteEndElement();
            foreach (var (rate, basis, tax) in amounts.Groups)
            {
                _WriteTax(rate, basis, tax);
            }
            foreach (var charge in _AllowanceCharges(d))
            {
                _Start("SpecifiedTradeAllowanceCharge");
                _Element("ChargeIndicator", charge.ChargeIndicator ? "true" : "false");
                _Element("ActualAmount", _Amount(charge.ActualAmount));
                _Element("Reason", _Cut(charge.Reason, 256));
                _End();
            }
            foreach (var terms in d.GetTradePaymentTerms().Where(t => !string.IsNullOrWhiteSpace(t.Description) || t.DueDate.HasValue))
            {
                _Start("SpecifiedTradePaymentTerms");
                _Element("Description", _Cut(terms.Description, 256));
                if (terms.DueDate.HasValue)
                {
                    _Element("DueDateDateTime", _DateTime(terms.DueDate.Value));
                }
                _End();
            }
            _Start("SpecifiedTradeSettlementHeaderMonetarySummation");
            if (note)
            {
                var original = d.GetInvoiceReferencedDocuments().Select(r => r.TotalAmount).FirstOrDefault(t => t.HasValue) ?? 0m;
                var corrected = d.Type == InvoiceType.CreditNote ? original - amounts.Basis : original + amounts.Basis;
                _Element("OriginalInformationAmount", _Amount(original));
                _Element("LineTotalAmount", _Amount(corrected));
                _Element("DifferenceInformationAmount", _Amount(amounts.Basis));
            }
            else
            {
                _Element("LineTotalAmount", _Amount(amounts.LineTotal));
            }
            _Element("AllowanceTotalAmount", _Amount(amounts.Allowances));
            if (amounts.Charges != 0m)
            {
                _Element("ChargeTotalAmount", _Amount(amounts.Charges));
            }
            _Element("TaxBasisTotalAmount", _Amount(amounts.Basis));
            _Element("TaxTotalAmount", _Amount(amounts.Tax));
            _Element("GrandTotalAmount", _Amount(amounts.Basis + amounts.Tax));
            _End(); // !SpecifiedTradeSettlementHeaderMonetarySummation
            _End(); // !ApplicableHeaderTradeSettlement

            var number = 0;
            foreach (var line in Lines(d))
            {
                number++;
                _WriteLine(line, number, currency);
            }

            _Writer.WriteEndElement(); // !SupplyChainTradeTransaction
            _Writer.WriteEndElement(); // !root
            _Writer.WriteEndDocument();
            _Writer.Flush();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteLine(TradeLineItem line, int number, string currency)
    {
        var net = LineNet(line);
        var rate = line.TaxPercent;
        var tax = Math.Round(net * rate / 100m, 2, MidpointRounding.AwayFromZero);

        _Start("IncludedSupplyChainTradeLineItem");
        _Start("AssociatedDocumentLineDocument");
        _Element("LineID", number.ToString(CultureInfo.InvariantCulture));
        _End();
        _Start("SpecifiedTradeProduct");
        _Element("ID", _Cut(line.SellerAssignedID, 35));
        _Element("Name", _Cut(line.Name, 256));
        _Element("Description", _Cut(line.Description, 256));
        _End();
        _Start("SpecifiedLineTradeAgreement");
        _Start("GrossPriceProductTradePrice");
        _Element("ChargeAmount", _Amount(_UnitPrice(line)));
        _End();
        _End();
        _Start("SpecifiedLineTradeDelivery");
        _Writer.WriteStartElement("ram", "BilledQuantity", _Ram);
        _Writer.WriteAttributeString("unitCode", line.UnitCode?.EnumToString() ?? "C62");
        _Writer.WriteString(line.BilledQuantity.ToString("0.####", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _End();
        _Start("SpecifiedLineTradeSettlement");
        _WriteTax(rate, net, tax);
        foreach (var charge in line.GetSpecifiedTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(line.GetSpecifiedTradeCharges()))
        {
            _Start("SpecifiedTradeAllowanceCharge");
            _Element("ChargeIndicator", charge.ChargeIndicator ? "true" : "false");
            _Element("ActualAmount", _Amount(charge.ActualAmount));
            _Element("Reason", _Cut(charge.Reason, 256));
            _End();
        }
        _Start("SpecifiedTradeSettlementLineMonetarySummation");
        _Element("TaxTotalAmount", _Amount(tax));
        _Writer.WriteStartElement("ram", "NetLineTotalAmount", _Ram);
        _Writer.WriteAttributeString("currencyID", currency);
        _Writer.WriteString(_Amount(net));
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("ram", "NetIncludingTaxesLineTotalAmount", _Ram);
        _Writer.WriteAttributeString("currencyID", currency);
        _Writer.WriteString(_Amount(net + tax));
        _Writer.WriteEndElement();
        _End();
        _End(); // !SpecifiedLineTradeSettlement
        _End(); // !IncludedSupplyChainTradeLineItem
    } // !_WriteLine()


    private void _WriteTax(decimal rate, decimal basis, decimal tax)
    {
        _Start("ApplicableTradeTax");
        _Element("TypeCode", "VAT");
        _Element("CalculatedRate", rate.ToString("0.##", CultureInfo.InvariantCulture));
        _Element("BasisAmount", _Amount(basis));
        _Element("CalculatedAmount", _Amount(tax));
        _End();
    } // !_WriteTax()


    private void _WriteParty(string element, Party party, Contact contact, (string Scheme, string ID)? taxId)
    {
        _Start(element);
        _Element("Name", _Cut(party?.Name, 256));
        if (taxId.HasValue)
        {
            _Start("SpecifiedTaxRegistration");
            _Writer.WriteStartElement("ram", "ID", _Ram);
            _Writer.WriteAttributeString("schemeID", taxId.Value.Scheme);
            _Writer.WriteString(taxId.Value.ID);
            _Writer.WriteEndElement();
            _End();
        }
        if ((contact != null) && (!string.IsNullOrWhiteSpace(contact.Name) || !string.IsNullOrWhiteSpace(contact.EmailAddress) || !string.IsNullOrWhiteSpace(contact.PhoneNo)))
        {
            _Start("DefinedTradeContact");
            _Element("PersonName", _Cut(contact.Name, 256));
            _Element("DepartmentName", _Cut(contact.OrgUnit, 256));
            if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
            {
                _Start("EmailURIUniversalCommunication");
                _Element("URIID", _Cut(contact.EmailAddress, 256));
                _End();
            }
            if (PhoneNumber(contact.PhoneNo) != null)
            {
                _Start("TelephoneUniversalCommunication");
                _Element("CompleteNumber", PhoneNumber(contact.PhoneNo));
                _End();
            }
            _End();
        }
        if (party != null)
        {
            _Start("PostalTradeAddress");
            _Element("PostcodeCode", _Cut(party.Postcode, 16));
            _Element("LineOne", _Cut(party.Street, 256));
            var code = SubdivisionCode(party);
            _Element("LineTwo", _Cut(code != null ? party.City : string.Join(" ", new[] { party.City, party.CountrySubdivisionName }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())), 256));
            if (code != null)
            {
                _Element("CityName", code.Substring(0, 4));
                _Element("CitySubDivisionName", code);
            }
            _Writer.WriteStartElement("ram", "CountryID", _Ram);
            _Writer.WriteAttributeString("schemeID", "3166-1 alpha-2");
            _Writer.WriteString((party.Country ?? CountryCodes.TH).EnumToString());
            _Writer.WriteEndElement();
            if (code != null)
            {
                _Element("CountrySubDivisionID", code.Substring(0, 2));
                _Element("BuildingNumber", BuildingNumber(party));
            }
            _End();
        }
        _End();
    } // !_WriteParty()


    private void _Start(string name) => _Writer.WriteStartElement("ram", name, _Ram);
    private void _End() => _Writer.WriteEndElement();


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("ram", name, _Ram, value);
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"The Thai e-Tax writer supports tax invoices (388), debit notes (80) and credit notes (81), not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 35) || !d.InvoiceDate.HasValue)
        {
            return "The document needs its number (up to 35 characters) and date.";
        }
        if ((SellerTaxId(d) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The seller needs its name and its 13-digit tax identification number (tax registration FC or VA; the branch, 00000 for the head office, is BranchID).";
        }
        var seller = d.Seller;
        if (!Regex.IsMatch(seller.Postcode?.Trim() ?? string.Empty, "^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || ((seller.Country ?? CountryCodes.TH) != CountryCodes.TH) || (SubdivisionCode(seller) == null) || (BuildingNumber(seller) == null))
        {
            return "The seller needs its Thai address: street starting with the house number, postcode (5 digits) and the TISI code of the subdistrict (6 digits, AddressLine3, e.g. 102803).";
        }
        if (d.Buyer == null || string.IsNullOrWhiteSpace(d.Buyer.Name) || (string.IsNullOrWhiteSpace(d.Buyer.Street) && SubdivisionCode(d.Buyer) == null))
        {
            return "The buyer needs its name and address.";
        }
        if (((d.Buyer.Country ?? CountryCodes.TH) == CountryCodes.TH) && !Regex.IsMatch(d.Buyer.Postcode?.Trim() ?? string.Empty, "^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "A buyer in Thailand needs its postcode (5 digits).";
        }
        if (d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote)
        {
            var reference = d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));
            if ((reference == null) || !reference.TotalAmount.HasValue)
            {
                return "A debit or credit note refers to the tax invoice it corrects (AddInvoiceReferencedDocument) with its original amount before VAT (TotalAmount).";
            }
            if (PurposeCode(d).EndsWith("99", StringComparison.Ordinal) && !d.Notes.Any(n => !string.IsNullOrWhiteSpace(n.Content)))
            {
                return "A debit or credit note without a purpose code (CreditNoteReasonCode, e.g. CDNG01) needs its reason as first note.";
            }
        }
        var lines = Lines(d);
        if (lines.Count == 0)
        {
            return "The document needs at least one line.";
        }
        if (lines.Any(l => string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs its name.";
        }
        return null;
    } // !_Check()


    internal static string PurposeCode(InvoiceDescriptor d)
    {
        var code = d.CreditNoteReasonCode?.Trim().ToUpperInvariant();
        var allowed = d.Type == InvoiceType.DebitNote ? DebitPurposes : CreditPurposes;
        return Array.IndexOf(allowed, code) >= 0 ? code : (d.Type == InvoiceType.DebitNote ? "DBNG99" : "CDNG99");
    } // !PurposeCode()


    /// <summary>
    /// The 18-digit TXID: tax identification number (13 digits) and branch (5 digits, 00000 for the head office)
    /// </summary>
    internal static (string Scheme, string ID)? SellerTaxId(InvoiceDescriptor d)
    {
        var id = _TaxNumber(d.SellerTaxRegistration);
        return id == null ? null : ("TXID", _WithBranch(id, d.Seller?.BranchID));
    } // !SellerTaxId()


    internal static (string Scheme, string ID)? BuyerTaxId(InvoiceDescriptor d)
    {
        var id = _TaxNumber(d.BuyerTaxRegistration);
        return id == null ? ("OTHR", "N/A") : ("TXID", _WithBranch(id, d.Buyer?.BranchID));
    } // !BuyerTaxId()


    private static string _TaxNumber(IEnumerable<TaxRegistration> registrations)
    {
        return registrations?.Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
            .Select(r => Regex.Replace(r.No ?? string.Empty, "[\\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .Select(n => n.StartsWith("TH", StringComparison.OrdinalIgnoreCase) ? n.Substring(2) : n)
            .FirstOrDefault(n => Regex.IsMatch(n, "^[0-9]{13}([0-9]{5})?$", RegexOptions.None, TimeSpan.FromSeconds(1)));
    } // !_TaxNumber()


    private static string _WithBranch(string id, string branch)
    {
        if (id.Length == 18)
        {
            return id;
        }
        var digits = Regex.IsMatch(branch?.Trim() ?? string.Empty, "^[0-9]{1,5}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? branch.Trim().PadLeft(5, '0') : "00000";
        return id + digits;
    } // !_WithBranch()


    /// <summary>
    /// The TISI code of the subdistrict (6 digits, AddressLine3); its first four digits are the district, the first two the province
    /// </summary>
    internal static string SubdivisionCode(Party party)
    {
        var code = party?.AddressLine3?.Trim();
        return Regex.IsMatch(code ?? string.Empty, "^[0-9]{6}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? code : null;
    } // !SubdivisionCode()


    /// <summary>
    /// The house number at the start of the street, e.g. 11/111 of "11/111 Moo 2 Sukhumvit Rd."
    /// </summary>
    internal static string BuildingNumber(Party party)
    {
        var match = Regex.Match(party?.Street?.Trim() ?? string.Empty, "^[0-9][0-9/\\-]*", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? match.Value : null;
    } // !BuildingNumber()


    private static IEnumerable<AbstractTradeAllowanceCharge> _AllowanceCharges(InvoiceDescriptor d) => d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges());


    /// <summary>
    /// The phone number in the form +66-21234567; a Thai number 02 123 4567 gets the country code
    /// </summary>
    internal static string PhoneNumber(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (Regex.IsMatch(trimmed, "^\\+[0-9]{1,3}-[0-9()+\\-]{1,30}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return trimmed;
        }
        var digits = Regex.Replace(trimmed, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (trimmed.StartsWith("+66", StringComparison.Ordinal) || (digits.StartsWith("66", StringComparison.Ordinal) && (digits.Length > 9)))
        {
            digits = digits.Substring(2);
        }
        else if (trimmed.StartsWith("+", StringComparison.Ordinal) || !digits.StartsWith("0", StringComparison.Ordinal))
        {
            return null;
        }
        digits = digits.TrimStart('0');
        return (digits.Length is >= 8 and <= 30) ? "+66-" + digits : null;
    } // !PhoneNumber()


    internal static List<TradeLineItem> Lines(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    internal sealed class Amounts
    {
        public decimal LineTotal { get; set; }
        public decimal Allowances { get; set; }
        public decimal Charges { get; set; }
        public decimal Basis { get; set; }
        public decimal Tax { get; set; }
        public List<(decimal Rate, decimal Basis, decimal Tax)> Groups { get; set; } = [];
    }


    internal static Amounts Calculate(InvoiceDescriptor d)
    {
        var lines = Lines(d);
        var result = new Amounts
        {
            LineTotal = lines.Sum(LineNet),
            Allowances = d.GetTradeAllowances().Sum(a => a.ActualAmount),
            Charges = d.GetTradeCharges().Sum(c => c.ActualAmount)
        };
        result.Basis = result.LineTotal - result.Allowances + result.Charges;
        var rates = lines.Select(l => l.TaxPercent).Concat(_AllowanceCharges(d).Select(c => c.Tax?.Percent ?? 0m)).Distinct().OrderBy(r => r);
        foreach (var rate in rates)
        {
            var basis = lines.Where(l => l.TaxPercent == rate).Sum(LineNet)
                + _AllowanceCharges(d).Where(c => (c.Tax?.Percent ?? 0m) == rate).Sum(c => c.ChargeIndicator ? c.ActualAmount : -c.ActualAmount);
            result.Groups.Add((rate, basis, Math.Round(basis * rate / 100m, 2, MidpointRounding.AwayFromZero)));
        }
        result.Tax = result.Groups.Sum(g => g.Tax);
        return result;
    } // !Calculate()


    internal static decimal LineNet(TradeLineItem line) => Math.Round(line.LineTotalAmount
        ?? (_UnitPrice(line) * line.BilledQuantity) - line.GetSpecifiedTradeAllowances().Sum(a => a.ActualAmount) + line.GetSpecifiedTradeCharges().Sum(c => c.ActualAmount),
        2, MidpointRounding.AwayFromZero);


    private static decimal _UnitPrice(TradeLineItem line) => line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m);


    private static string _DateTime(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
    private static string _Amount(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
} // !InvoiceDescriptorThaiETaxWriter
