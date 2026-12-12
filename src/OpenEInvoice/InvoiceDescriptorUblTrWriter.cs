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
/// Writes the Turkish electronic invoice of the GIB (UBL-TR 1.2, e-Fatura and e-Arşiv) before signing
/// </summary>
internal class InvoiceDescriptorUblTrWriter : IInvoiceDescriptorWriter
{
    private const string _InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    internal const string CustomizationID = "TR1.2";
    internal const string VatTypeCode = "0015";

    /// <summary>
    /// The scenarios (ProfileID) OpenEInvoice writes, the first is the default
    /// </summary>
    internal static readonly string[] Profiles = ["TEMELFATURA", "TICARIFATURA", "EARSIVFATURA", "KAMU"];

    /// <summary>
    /// The withholding codes (KDV tevkifatı) of the GIB code list with their allowed shares of the VAT in percent
    /// </summary>
    private static readonly HashSet<string> _Withholdings =
    [

        .. (
            "60130,60140,60290,60350,60370,60450,60550,60690,60790,60890,60950,60970,61090,61190,61270,61290,61370,61390,61450,61550,61570,61650,61770,61870,61970,62070," +
            "62190,62290,62350,62420,62530,62620,65090,65050,65070,65020,65030,62740,62750")
        .Split(',').Concat(Enumerable.Range(801, 25).Select(c => c.ToString(CultureInfo.InvariantCulture) + "100"))
    ];

    private static readonly Regex _InvoiceNo = new("^[A-Z0-9]{3}20[0-9]{2}[0-9]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _Uuid = new("^[a-fA-F0-9]{8}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{12}$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _ExemptionReason = new(@"^\s*([0-9]{3})\b[\s:-]*(.*)$", RegexOptions.Singleline, TimeSpan.FromSeconds(1));
    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// A withholding of a line: the GIB code and the withheld share of the VAT
    /// </summary>
    internal sealed class Withholding
    {
        public string Code;
        public decimal Percent;
        public decimal Basis;
        public decimal Amount;
    } // !Withholding


    /// <summary>
    /// A line with its net amount, VAT and withholdings
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Net;
        public decimal Percent;
        public decimal Vat;
        public string ReasonCode;
        public string ReasonText;
        public List<Withholding> Withholdings = [];
    } // !Line


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.UblTr)
        {
            throw new UnsupportedException($"The UBL-TR writer only writes format {ZUGFeRDFormats.UblTr}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var lineTotal = lines.Sum(l => l.Net);
        var vatTotal = lines.Sum(l => l.Vat);
        var withheldTotal = lines.SelectMany(l => l.Withholdings).Sum(w => w.Amount);
        var taxInclusive = lineTotal + vatTotal;
        var rounding = _Round(d.RoundingAmount ?? 0m);
        var payable = taxInclusive - withheldTotal + rounding;
        var seller = PartyId(d.Seller, d.SellerTaxRegistration);
        var time = d.InvoiceIssueTime?.Trim();

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("Invoice", _InvoiceNamespace);
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);
            _Writer.WriteAttributeString("xmlns", "ext", null, Ext);

            // the signature (XAdES) of the issuer or its integrator goes into the extension content
            _Writer.WriteStartElement("ext", "UBLExtensions", Ext);
            _Writer.WriteStartElement("ext", "UBLExtension", Ext);
            _Writer.WriteStartElement("ext", "ExtensionContent", Ext);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();

            _Element("UBLVersionID", "2.1");
            _Element("CustomizationID", CustomizationID);
            _Element("ProfileID", Profile(d));
            _Element("ID", d.InvoiceNo.Trim());
            _Element("CopyIndicator", "false");
            _Element("UUID", d.UniversallyUniqueIdentifier.Trim());
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            if (Regex.IsMatch(time ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                _Element("IssueTime", time);
            }
            _Element("InvoiceTypeCode", InvoiceTypeCode(d, lines));
            foreach (var note in d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)))
            {
                _Element("Note", note);
            }
            _Element("DocumentCurrencyCode", _Currency);
            if (d.Currency != CurrencyCodes.TRY)
            {
                _Element("PricingCurrencyCode", _Currency);
            }
            _Element("LineCountNumeric", lines.Count.ToString(CultureInfo.InvariantCulture));
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", Cac);
                _Element("StartDate", _Date(d.BillingPeriodStart.Value));
                _Element("EndDate", _Date(d.BillingPeriodEnd.Value));
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo) && d.OrderDate.HasValue)
            {
                _Writer.WriteStartElement("cac", "OrderReference", Cac);
                _Element("ID", d.OrderNo);
                _Element("IssueDate", _Date(d.OrderDate.Value));
                _Writer.WriteEndElement();
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID) && r.IssueDateTime.HasValue))
            {
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID);
                _Element("IssueDate", _Date(reference.IssueDateTime.Value));
                if (d.Type == InvoiceType.CreditNote)
                {
                    _Element("DocumentTypeCode", "IADE");
                }
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID) && d.ContractReferencedDocument.IssueDateTime.HasValue)
            {
                _Writer.WriteStartElement("cac", "ContractDocumentReference", Cac);
                _Element("ID", d.ContractReferencedDocument.ID);
                _Element("IssueDate", _Date(d.ContractReferencedDocument.IssueDateTime.Value));
                _Writer.WriteEndElement();
            }

            // the signature reference to the seller, the XAdES signature itself is added when signing
            _Writer.WriteStartElement("cac", "Signature", Cac);
            _Code("ID", seller.Id, "schemeID", "VKN_TCKN");
            _Writer.WriteStartElement("cac", "SignatoryParty", Cac);
            _WriteIdentification(seller);
            _WriteAddress(d.Seller);
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("cac", "DigitalSignatureAttachment", Cac);
            _Writer.WriteStartElement("cac", "ExternalReference", Cac);
            _Element("URI", "#Signature");
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !Signature

            _WriteParty("AccountingSupplierParty", d.Seller, seller, d.SellerContact, d.SellerElectronicAddress?.Address);
            _WriteParty("AccountingCustomerParty", d.Buyer, PartyId(d.Buyer, d.BuyerTaxRegistration), d.BuyerContact, d.BuyerElectronicAddress?.Address);

            if (d.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteStartElement("cac", "Delivery", Cac);
                _Element("ActualDeliveryDate", _Date(d.ActualDeliveryDate.Value));
                _Writer.WriteEndElement();
            }

            var terms = d.GetTradePaymentTerms().FirstOrDefault();
            var account = d.GetCreditorFinancialAccounts().FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN));
            if ((d.PaymentMeans?.TypeCode != null) || (account != null))
            {
                _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
                _Element("PaymentMeansCode", PaymentMeansCode(d.PaymentMeans?.TypeCode));
                if (terms?.DueDate is { } due)
                {
                    _Element("PaymentDueDate", _Date(due));
                }
                if (account != null)
                {
                    _Writer.WriteStartElement("cac", "PayeeFinancialAccount", Cac);
                    _Element("ID", account.IBAN.Replace(" ", string.Empty));
                    _Element("CurrencyCode", _Currency);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(terms?.Description) || terms?.DueDate != null)
            {
                _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
                _Element("Note", terms.Description);
                if (terms.DueDate is { } due)
                {
                    _Element("PaymentDueDate", _Date(due));
                }
                _Writer.WriteEndElement();
            }

            if (d.Currency != CurrencyCodes.TRY)
            {
                _Writer.WriteStartElement("cac", "PricingExchangeRate", Cac);
                _Element("SourceCurrencyCode", _Currency);
                _Element("TargetCurrencyCode", "TRY");
                _Element("CalculationRate", d.TaxExchangeRate.Value.ToString("0.######", CultureInfo.InvariantCulture));
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", vatTotal);
            foreach (var group in lines.GroupBy(l => (l.Percent, l.ReasonCode, l.ReasonText)))
            {
                _WriteVatSubtotal(group.Sum(l => l.Net), group.Sum(l => l.Vat), group.Key.Percent, group.Key.ReasonCode, group.Key.ReasonText);
            }
            _Writer.WriteEndElement(); // !TaxTotal
            var withholdings = lines.SelectMany(l => l.Withholdings).GroupBy(w => (w.Code, w.Percent)).ToList();
            if (withholdings.Count > 0)
            {
                _Writer.WriteStartElement("cac", "WithholdingTaxTotal", Cac);
                _Amount("TaxAmount", withheldTotal);
                foreach (var group in withholdings)
                {
                    _WriteWithholdingSubtotal(new Withholding { Code = group.Key.Code, Percent = group.Key.Percent, Basis = group.Sum(w => w.Basis), Amount = group.Sum(w => w.Amount) });
                }
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", lineTotal);
            _Amount("TaxExclusiveAmount", lineTotal);
            _Amount("TaxInclusiveAmount", taxInclusive);
            if (rounding != 0m)
            {
                _Amount("PayableRoundingAmount", rounding);
            }
            _Amount("PayableAmount", payable);
            _Writer.WriteEndElement(); // !LegalMonetaryTotal

            foreach (var line in lines)
            {
                _WriteLine(line);
            }

            _Writer.WriteEndElement(); // !Invoice
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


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
            return $"UBL-TR supports invoices and returns (credit notes), not {d.Type}.";
        }
        if (!_InvoiceNo.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty) || !d.InvoiceDate.HasValue)
        {
            return "UBL-TR requires the invoice date and an invoice number of three letters or digits, the year and a nine digit sequence number (e.g. ABC2026000000001).";
        }
        if (!_Uuid.IsMatch(d.UniversallyUniqueIdentifier?.Trim() ?? string.Empty))
        {
            return "UBL-TR requires the universally unique identifier of the invoice (ETTN, UniversallyUniqueIdentifier, e.g. Guid.NewGuid().ToString()).";
        }
        if ((d.Currency != CurrencyCodes.TRY) && d.TaxExchangeRate is not > 0m)
        {
            return "For an invoice in a currency other than TRY the exchange rate to TRY (TaxExchangeRate) is required.";
        }
        foreach (var (party, registrations, role) in new[] { (d.Seller, d.SellerTaxRegistration, "seller"), (d.Buyer, d.BuyerTaxRegistration, "buyer") })
        {
            if (string.IsNullOrWhiteSpace(party?.Name) || string.IsNullOrWhiteSpace(party.City))
            {
                return $"The {role} requires a name and a city.";
            }
            var id = PartyId(party, registrations);
            if (id.Scheme == null)
            {
                return $"The {role} requires its ten digit tax number (VKN) or eleven digit identity number (TCKN) as tax registration or legal organization id.";
            }
            if ((id.Scheme == "TCKN") && (_SplitName(party.Name).FamilyName == null))
            {
                return $"The {role} is a person (TCKN) and requires first and family name.";
            }
        }
        if (PartyId(d.Buyer, d.BuyerTaxRegistration).Id == "1460415308")
        {
            return "Export and tax free invoices to the customs administration (scenarios IHRACAT and YOLCUBERABERFATURA) are not supported.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "UBL-TR applies allowances and charges on the lines, document level allowances and charges are not supported.";
        }
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if (items.Count == 0)
        {
            return "At least one line is required.";
        }
        foreach (var item in items)
        {
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            if ((category == TaxCategoryCodes.S) && (item.TaxPercent <= 0m))
            {
                return "Lines with standard rated VAT (category S) require a rate.";
            }
            if (category != TaxCategoryCodes.S)
            {
                var reason = _Reason(d, item);
                if (reason == null)
                {
                    return "Lines without VAT require the exemption reason code of the GIB code list at the start of the exemption reason (e.g. \"301 11/1-a Mal ihracatı\").";
                }
                if (reason.Value.Code is "702" or "308" or "339" || reason.Value.Code.StartsWith("8", StringComparison.Ordinal))
                {
                    return $"The exemption reason {reason.Value.Code} requires customs, special base or investment incentive data that OpenEInvoice does not write.";
                }
            }
            foreach (var tax in item.AdditionalTaxes ?? [])
            {
                if (!tax.Withheld || (category != TaxCategoryCodes.S) || !tax.Percent.HasValue || !_Withholdings.Contains((tax.SchemeName?.Trim() ?? string.Empty) + _Percent(tax.Percent.Value)))
                {
                    return "Further line taxes must be VAT withholdings (Withheld) on standard rated lines, with the GIB withholding code (e.g. 606) as SchemeName and its share of the VAT in percent.";
                }
            }
        }
        if (d.Type == InvoiceType.Invoice && items.Any(i => (i.AdditionalTaxes ?? []).Count > 0) && items.Any(i => (_Reason(d, i)?.Code ?? "555") != "555"))
        {
            return "UBL-TR does not combine withholdings (TEVKIFAT) and exemptions in one invoice.";
        }
        if ((d.Type == InvoiceType.CreditNote) && !d.GetInvoiceReferencedDocuments().Any(r => (r.ID?.Trim().Length == 16) && r.IssueDateTime.HasValue))
        {
            return "A return (credit note) requires the number and date of the returned invoice (AddInvoiceReferencedDocument).";
        }
        if ((Profile(d) == "KAMU") && !d.GetCreditorFinancialAccounts().Any(a => Regex.IsMatch(a.IBAN?.Replace(" ", string.Empty) ?? string.Empty, @"^TR\d{7}[A-Z0-9]{17}$", RegexOptions.None, TimeSpan.FromSeconds(1))))
        {
            return "Invoices to the public sector (KAMU) require a Turkish IBAN.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The scenario: the business process if it is one of the supported scenarios, else the basic invoice; returns are not possible in the commercial invoice
    /// </summary>
    internal static string Profile(InvoiceDescriptor d)
    {
        var profile = Profiles.FirstOrDefault(p => p == d.BusinessProcess?.Trim()) ?? Profiles[0];
        return (d.Type == InvoiceType.CreditNote) && (profile == "TICARIFATURA") ? Profiles[0] : profile;
    } // !Profile()


    /// <summary>
    /// The invoice type: return, withholding, export registered, exemption or sale
    /// </summary>
    internal static string InvoiceTypeCode(InvoiceDescriptor d, List<Line> lines)
    {
        if (d.Type == InvoiceType.CreditNote)
        {
            return "IADE";
        }
        if (lines.Any(l => l.Withholdings.Count > 0))
        {
            return "TEVKIFAT";
        }
        var codes = lines.Select(l => l.ReasonCode).Where(c => c is not (null or "555")).ToList();
        if (codes.Any(c => c.StartsWith("70", StringComparison.Ordinal)))
        {
            return "IHRACKAYITLI";
        }
        return codes.Count > 0 ? "ISTISNA" : "SATIS";
    } // !InvoiceTypeCode()


    /// <summary>
    /// The tax number (VKN, ten digits) or the identity number of a person (TCKN, eleven digits) of a party
    /// </summary>
    internal static (string Scheme, string Id) PartyId(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var candidates = (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA).Select(r => r.No)
            .Append(party?.SpecifiedLegalOrganization?.ID?.ID);
        foreach (var candidate in candidates.Where(c => !string.IsNullOrWhiteSpace(c)))
        {
            var no = Regex.Replace(candidate.Trim(), "^TR|[ .-]", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            if (Regex.IsMatch(no, "^([0-9]{10}|[0-9]{11})$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return (no.Length == 10 ? "VKN" : "TCKN", no);
            }
        }
        return (null, null);
    } // !PartyId()


    /// <summary>
    /// UNTDID 4461 payment means code as listed by the GIB, else not defined (ZZZ)
    /// </summary>
    internal static string PaymentMeansCode(PaymentMeansTypeCodes? code)
    {
        var value = code?.EnumToString();
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number is >= 1 and <= 97 ? value : "ZZZ";
    } // !PaymentMeansCode()


    /// <summary>
    /// The lines with net amount, VAT, exemption reason and withholdings
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var standard = (item.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S;
            var percent = standard ? item.TaxPercent : 0m;
            var net = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m))
                - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount))
                + _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            var vat = _Round(net * percent / 100m);
            var reason = standard ? null : _Reason(d, item);
            lines.Add(new Line
            {
                Item = item,
                ID = string.IsNullOrWhiteSpace(item.AssociatedDocument?.LineID) ? no.ToString(CultureInfo.InvariantCulture) : item.AssociatedDocument.LineID.Trim(),
                Net = net,
                Percent = percent,
                Vat = vat,
                ReasonCode = reason?.Code,
                ReasonText = reason?.Text,
                Withholdings =
                [
                    .. (item.AdditionalTaxes ?? []).Where(t => t.Withheld && t.Percent.HasValue)
                    .Select(t => new Withholding
                    {
                        Code = t.SchemeName.Trim(), Percent = t.Percent.Value, Basis = vat,
                        Amount = _Round(vat * t.Percent.Value / 100m)
                    })
                ]
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The GIB exemption reason code and text of a line without VAT: from the exemption reason of the line, else of the VAT breakdown of its category
    /// </summary>
    private static (string Code, string Text)? _Reason(InvoiceDescriptor d, TradeLineItem item)
    {
        var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
        var reasons = new[] { item.TaxExemptionReason }
            .Concat(d.GetApplicableTradeTaxes().Where(t => t.CategoryCode == category).Select(t => t.ExemptionReason));
        foreach (var reason in reasons.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            var match = _ExemptionReason.Match(reason);
            if (match.Success)
            {
                var text = match.Groups[2].Value.Trim();
                return (match.Groups[1].Value, text.Length > 0 ? text : match.Groups[1].Value);
            }
        }
        return null;
    } // !_Reason()


    private static (string FirstName, string FamilyName) _SplitName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        var space = trimmed.LastIndexOf(' ');
        return space > 0 ? (trimmed.Substring(0, space).Trim(), trimmed.Substring(space + 1)) : (trimmed, null);
    } // !_SplitName()


    /// <summary>
    /// The country name the GIB documents use: Türkiye, else the English name
    /// </summary>
    internal static string CountryName(CountryCodes country)
    {
        if (country == CountryCodes.TR)
        {
            return "Türkiye";
        }
        try
        {
            return new RegionInfo(country.EnumToString()).EnglishName;
        }
        catch (ArgumentException)
        {
            return country.EnumToString();
        }
    } // !CountryName()


    private void _WriteParty(string role, Party party, (string Scheme, string Id) id, Contact contact, string email)
    {
        _Writer.WriteStartElement("cac", role, Cac);
        _Writer.WriteStartElement("cac", "Party", Cac);
        _WriteIdentification(id);
        _Writer.WriteStartElement("cac", "PartyName", Cac);
        _Element("Name", party.Name);
        _Writer.WriteEndElement();
        _WriteAddress(party);
        if (!string.IsNullOrWhiteSpace(party.TaxOffice))
        {
            _Writer.WriteStartElement("cac", "PartyTaxScheme", Cac);
            _Writer.WriteStartElement("cac", "TaxScheme", Cac);
            _Element("Name", party.TaxOffice);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        email = string.IsNullOrWhiteSpace(contact?.EmailAddress) ? email : contact.EmailAddress;
        if (!string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(email))
        {
            _Writer.WriteStartElement("cac", "Contact", Cac);
            _Element("Telephone", contact?.PhoneNo);
            _Element("ElectronicMail", email);
            _Writer.WriteEndElement();
        }
        if (id.Scheme == "TCKN")
        {
            var (firstName, familyName) = _SplitName(party.Name);
            _Writer.WriteStartElement("cac", "Person", Cac);
            _Element("FirstName", firstName);
            _Element("FamilyName", familyName);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteParty()


    private void _WriteIdentification((string Scheme, string Id) id)
    {
        _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
        _Code("ID", id.Id, "schemeID", id.Scheme);
        _Writer.WriteEndElement();
    } // !_WriteIdentification()


    private void _WriteAddress(Party party)
    {
        _Writer.WriteStartElement("cac", "PostalAddress", Cac);
        _Element("StreetName", string.Join(" ", new[] { party.Street, party.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())));
        _Element("BuildingNumber", party.BuildingNumber);
        _Writer.WriteElementString("cbc", "CitySubdivisionName", Cbc, party.AddressLine3?.Trim() ?? string.Empty);
        _Writer.WriteElementString("cbc", "CityName", Cbc, party.City?.Trim() ?? string.Empty);
        _Element("PostalZone", party.Postcode);
        _Writer.WriteStartElement("cac", "Country", Cac);
        var country = party.Country ?? CountryCodes.TR;
        _Element("IdentificationCode", country.EnumToString());
        _Element("Name", CountryName(country));
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteVatSubtotal(decimal basis, decimal amount, decimal percent, string reasonCode, string reasonText)
    {
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", basis);
        _Amount("TaxAmount", amount);
        _Element("Percent", _Percent(percent));
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Element("TaxExemptionReasonCode", reasonCode);
        _Element("TaxExemptionReason", reasonText);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("Name", "KDV");
        _Element("TaxTypeCode", VatTypeCode);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteVatSubtotal()


    private void _WriteWithholdingSubtotal(Withholding withholding)
    {
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", withholding.Basis);
        _Amount("TaxAmount", withholding.Amount);
        _Element("Percent", _Percent(withholding.Percent));
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("Name", "KDV Tevkifatı");
        _Element("TaxTypeCode", withholding.Code);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteWithholdingSubtotal()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", "InvoiceLine", Cac);
        _Element("ID", line.ID);
        foreach (var note in (item.AssociatedDocument?.Notes ?? []).Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)))
        {
            _Element("Note", note);
        }
        _Writer.WriteStartElement("cbc", "InvoicedQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.C62).EnumToString());
        _Writer.WriteString(item.BilledQuantity.ToString("0.######", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        var gross = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m));
        foreach (var allowanceCharge in item.SpecifiedTradeAllowanceCharges)
        {
            _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
            _Element("ChargeIndicator", allowanceCharge.ChargeIndicator ? "true" : "false");
            _Element("AllowanceChargeReason", allowanceCharge.Reason);
            if (allowanceCharge.ChargePercentage.HasValue)
            {
                _Element("MultiplierFactorNumeric", (allowanceCharge.ChargePercentage.Value / 100m).ToString("0.0#####", CultureInfo.InvariantCulture));
            }
            _Amount("Amount", allowanceCharge.ActualAmount);
            _Amount("BaseAmount", allowanceCharge.BasisAmount ?? gross);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "TaxTotal", Cac);
        _Amount("TaxAmount", line.Vat);
        _WriteVatSubtotal(line.Net, line.Vat, line.Percent, line.ReasonCode, line.ReasonText);
        _Writer.WriteEndElement();
        foreach (var withholding in line.Withholdings)
        {
            _Writer.WriteStartElement("cac", "WithholdingTaxTotal", Cac);
            _Amount("TaxAmount", withholding.Amount);
            _WriteWithholdingSubtotal(withholding);
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", item.Description);
        _Element("Name", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
        foreach (var (element, id) in new[] { ("BuyersItemIdentification", item.BuyerAssignedID), ("SellersItemIdentification", item.SellerAssignedID), ("StandardItemIdentification", item.GlobalID?.ID) })
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                _Writer.WriteStartElement("cac", element, Cac);
                _Element("ID", id);
                _Writer.WriteEndElement();
            }
        }
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Writer.WriteStartElement("cbc", "PriceAmount", Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(Math.Round(item.NetUnitPrice, 6, MidpointRounding.AwayFromZero).ToString("0.00####", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        if (item.NetQuantity is > 0m and not 1m)
        {
            _Writer.WriteStartElement("cbc", "BaseQuantity", Cbc);
            _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.C62).EnumToString());
            _Writer.WriteString(item.NetQuantity.Value.ToString("0.######", CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Price
        _Writer.WriteEndElement(); // !InvoiceLine
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("cbc", name, Cbc, value.Trim());
        }
    } // !_Element()


    private void _Code(string name, string value, string attribute, string attributeValue)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString(attribute, attributeValue);
        _Writer.WriteString(value);
        _Writer.WriteEndElement();
    } // !_Code()


    private void _Amount(string name, decimal value)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(_Round(value).ToString("0.00", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static string _Percent(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorUblTrWriter
