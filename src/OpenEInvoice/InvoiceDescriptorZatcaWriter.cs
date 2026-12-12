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
/// Writes the Saudi electronic invoice of ZATCA (FATOORA, UBL 2.1 according to the XML implementation standard) before signing
/// </summary>
internal class InvoiceDescriptorZatcaWriter : IInvoiceDescriptorWriter
{
    private const string _InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string ProfileID = "reporting:1.0";

    /// <summary>
    /// Previous invoice hash of the first invoice: base64 of the hex SHA-256 of "0"
    /// </summary>
    internal const string FirstInvoiceHash = "NWZlY2ViNjZmZmM4NmYzOGQ5NTI3ODZjNmQ2OTZjNzljMmRiYzIzOWRkNGU5MWI0NjcyOWQ3M2EyN2ZiNTdlOQ==";

    /// <summary>
    /// Exemption reason texts required by ZATCA (XML implementation standard 11.2.4)
    /// </summary>
    internal static readonly Dictionary<TaxExemptionReasonCodes, (TaxCategoryCodes Category, string Text)> ExemptionReasons = new()
    {
        [TaxExemptionReasonCodes.VATEX_SA_29] = (TaxCategoryCodes.E, "Financial services mentioned in Article 29 of the VAT Regulations"),
        [TaxExemptionReasonCodes.VATEX_SA_29_7] = (TaxCategoryCodes.E, "Life insurance services mentioned in Article 29 of the VAT Regulations"),
        [TaxExemptionReasonCodes.VATEX_SA_30] = (TaxCategoryCodes.E, "Real estate transactions mentioned in Article 30 of the VAT Regulations"),
        [TaxExemptionReasonCodes.VATEX_SA_32] = (TaxCategoryCodes.Z, "Export of goods"),
        [TaxExemptionReasonCodes.VATEX_SA_33] = (TaxCategoryCodes.Z, "Export of services"),
        [TaxExemptionReasonCodes.VATEX_SA_34_1] = (TaxCategoryCodes.Z, "The international transport of Goods"),
        [TaxExemptionReasonCodes.VATEX_SA_34_2] = (TaxCategoryCodes.Z, "international transport of passengers"),
        [TaxExemptionReasonCodes.VATEX_SA_34_3] = (TaxCategoryCodes.Z, "services directly connected and incidental to a Supply of international passenger transport"),
        [TaxExemptionReasonCodes.VATEX_SA_34_4] = (TaxCategoryCodes.Z, "Supply of a qualifying means of transport"),
        [TaxExemptionReasonCodes.VATEX_SA_34_5] = (TaxCategoryCodes.Z, "Any services relating to Goods or passenger transportation, as defined in article twenty five of these Regulations"),
        [TaxExemptionReasonCodes.VATEX_SA_35] = (TaxCategoryCodes.Z, "Medicines and medical equipment"),
        [TaxExemptionReasonCodes.VATEX_SA_36] = (TaxCategoryCodes.Z, "Qualifying metals"),
        [TaxExemptionReasonCodes.VATEX_SA_EDU] = (TaxCategoryCodes.Z, "Private education to citizen"),
        [TaxExemptionReasonCodes.VATEX_SA_HEA] = (TaxCategoryCodes.Z, "Private healthcare to citizen"),
        [TaxExemptionReasonCodes.VATEX_SA_MLTRY] = (TaxCategoryCodes.Z, "supply of qualified military goods"),
        [TaxExemptionReasonCodes.VATEX_SA_OOS] = (TaxCategoryCodes.O, null)
    };

    private static readonly Regex _NonDigits = new("[^0-9]", RegexOptions.None, TimeSpan.FromSeconds(1));
    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// An invoice line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Net;
        public decimal Vat;
        public TaxCategoryCodes Category;
        public decimal Percent;
    }


    /// <summary>
    /// A VAT breakdown
    /// </summary>
    internal sealed class Breakdown
    {
        public TaxCategoryCodes Category;
        public decimal Percent;
        public decimal Basis;
        public decimal Amount;
        public TaxExemptionReasonCodes? ReasonCode;
        public string ReasonText;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Zatca)
        {
            throw new UnsupportedException($"The ZATCA writer only writes format {ZUGFeRDFormats.Zatca}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var documentCharges = d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).ToList();
        var breakdowns = Breakdowns(d, lines, documentCharges);
        var lineTotal = lines.Sum(l => l.Net);
        var allowanceTotal = _Round(documentCharges.Where(c => !c.ChargeIndicator).Sum(c => c.ActualAmount));
        var chargeTotal = _Round(documentCharges.Where(c => c.ChargeIndicator).Sum(c => c.ActualAmount));
        var taxExclusive = lineTotal - allowanceTotal + chargeTotal;
        var vatTotal = breakdowns.Sum(b => b.Amount);
        var taxInclusive = taxExclusive + vatTotal;
        var rounding = _Round(d.RoundingAmount ?? 0m);
        var payable = taxInclusive + rounding;
        var simplified = IsSimplified(d);
        var export = !simplified && (d.Buyer?.Country is { } country) && (country != CountryCodes.SA);
        var typeCode = d.Type switch
        {
            InvoiceType.CreditNote => "381",
            InvoiceType.DebitNote => "383",
            InvoiceType.PrepaymentInvoice => "386",
            _ => "388"
        };
        var transactionCode = (simplified ? "02" : "01") + "00" + (export ? "1" : "0") + "0" + (d.Type == InvoiceType.SelfBilledInvoice ? "1" : "0");
        var time = Time(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("Invoice", _InvoiceNamespace);
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);

            _Element("ProfileID", ProfileID);
            _Element("ID", d.InvoiceNo.Trim());
            _Element("UUID", d.UniversallyUniqueIdentifier.Trim());
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            _Element("IssueTime", time);
            _Code("InvoiceTypeCode", typeCode, "name", transactionCode);
            foreach (var note in d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)))
            {
                _Element("Note", note);
            }
            _Element("DocumentCurrencyCode", _Currency);
            _Element("TaxCurrencyCode", "SAR");
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderReference", Cac);
                _Element("ID", d.OrderNo.Trim());
                _Writer.WriteEndElement();
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID.Trim());
                if (reference.IssueDateTime.HasValue)
                {
                    _Element("IssueDate", _Date(reference.IssueDateTime.Value));
                }
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("cac", "ContractDocumentReference", Cac);
                _Element("ID", d.ContractReferencedDocument.ID.Trim());
                _Writer.WriteEndElement();
            }
            _Writer.WriteStartElement("cac", "AdditionalDocumentReference", Cac);
            _Element("ID", "ICV");
            _Element("UUID", d.InvoiceCounter.Value.ToString(CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();
            _WriteAttachment("PIH", string.IsNullOrWhiteSpace(d.PreviousInvoiceHash) ? FirstInvoiceHash : d.PreviousInvoiceHash.Trim());
            _WriteAttachment("QR", QrCode(d.Seller.Name.Trim(), VatNumber(d.SellerTaxRegistration), _Date(d.InvoiceDate.Value) + "T" + time, payable, vatTotal));
            _Writer.WriteStartElement("cac", "Signature", Cac);
            _Element("ID", "urn:oasis:names:specification:ubl:signature:Invoice");
            _Element("SignatureMethod", "urn:oasis:names:specification:ubl:dsig:enveloped:xades");
            _Writer.WriteEndElement();

            _WriteSeller(d);
            _WriteBuyer(d, simplified);

            if (!simplified || d.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteStartElement("cac", "Delivery", Cac);
                _Element("ActualDeliveryDate", _Date((d.ActualDeliveryDate ?? d.InvoiceDate).Value));
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
            _Element("PaymentMeansCode", PaymentMeansCode(d.PaymentMeans?.TypeCode));
            if (d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote)
            {
                _Element("InstructionNote", Reason(d));
            }
            _Element("PaymentID", d.PaymentReference);
            var account = d.GetCreditorFinancialAccounts().FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN));
            if (account != null)
            {
                _Writer.WriteStartElement("cac", "PayeeFinancialAccount", Cac);
                _Element("ID", account.IBAN.Replace(" ", string.Empty));
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !PaymentMeans

            foreach (var charge in documentCharges)
            {
                _WriteAllowanceCharge(charge, true);
            }

            if ((d.Currency != CurrencyCodes.SAR) && d.TaxExchangeRate.HasValue)
            {
                _Writer.WriteStartElement("cac", "TaxExchangeRate", Cac);
                _Element("SourceCurrencyCode", _Currency);
                _Element("TargetCurrencyCode", "SAR");
                _Element("CalculationRate", d.TaxExchangeRate.Value.ToString("0.######", CultureInfo.InvariantCulture));
                _Writer.WriteEndElement();
            }

            // tax total in the tax currency SAR without breakdown, then the tax total with breakdown in the document currency
            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Writer.WriteStartElement("cbc", "TaxAmount", Cbc);
            _Writer.WriteAttributeString("currencyID", "SAR");
            _Writer.WriteString(_Number(d.Currency == CurrencyCodes.SAR ? vatTotal : _Round(vatTotal * (d.TaxExchangeRate ?? 0m))));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", vatTotal);
            foreach (var breakdown in breakdowns)
            {
                _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
                _Amount("TaxableAmount", breakdown.Basis);
                _Amount("TaxAmount", breakdown.Amount);
                _WriteTaxCategory("TaxCategory", breakdown.Category, breakdown.Percent, breakdown.ReasonCode, breakdown.ReasonText);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !TaxTotal

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", lineTotal);
            _Amount("TaxExclusiveAmount", taxExclusive);
            _Amount("TaxInclusiveAmount", taxInclusive);
            if (documentCharges.Any(c => !c.ChargeIndicator))
            {
                _Amount("AllowanceTotalAmount", allowanceTotal);
            }
            if (documentCharges.Any(c => c.ChargeIndicator))
            {
                _Amount("ChargeTotalAmount", chargeTotal);
            }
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote or InvoiceType.PrepaymentInvoice or InvoiceType.SelfBilledInvoice))
        {
            return $"ZATCA supports invoices, credit notes, debit notes, prepayment and self-billed invoices, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number and the invoice date are required.";
        }
        if (!Regex.IsMatch(d.UniversallyUniqueIdentifier ?? string.Empty, "^[A-Za-z0-9-]+$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "ZATCA requires a unique identifier of the invoice (UniversallyUniqueIdentifier, letters, digits and dashes, e.g. Guid.NewGuid().ToString()).";
        }
        if (d.InvoiceCounter is not >= 0)
        {
            return "ZATCA requires the invoice counter of the issuing device (InvoiceCounter).";
        }
        if ((d.Currency != CurrencyCodes.SAR) && !d.TaxExchangeRate.HasValue && (d.GetTradeLineItems().Any(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S)
            || d.GetTradeCharges().Any(c => (c.Tax?.CategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S)))
        {
            return "For VAT in a currency other than SAR the exchange rate to SAR (TaxExchangeRate) is required.";
        }
        if (d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote)
        {
            if (!d.GetInvoiceReferencedDocuments().Any(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                return "Credit and debit notes need the referenced invoice (AddInvoiceReferencedDocument).";
            }
            if (Reason(d) == null)
            {
                return "Credit and debit notes need the reason for issuing them as the first note.";
            }
        }
        if ((d.TotalPrepaidAmount ?? 0m) != 0m)
        {
            return "Prepaid amounts need the ZATCA prepayment lines, which are not supported.";
        }

        var seller = d.Seller;
        if (string.IsNullOrWhiteSpace(seller?.Name) || (seller.Country is { } sellerCountry && sellerCountry != CountryCodes.SA))
        {
            return "The seller needs a name and a Saudi address.";
        }
        if (!_IsVatNumber(VatNumber(d.SellerTaxRegistration)))
        {
            return "The seller needs its VAT registration number (tax registration VA, 15 digits starting and ending with 3).";
        }
        if (string.IsNullOrWhiteSpace(seller.SpecifiedLegalOrganization?.ID?.ID))
        {
            return "The seller needs its identification, e.g. the commercial registration number (legal organization id, scheme in RegistrationTypeCode, default CRN).";
        }
        var addressError = _CheckAddress(seller, "seller");
        if (addressError != null)
        {
            return addressError;
        }
        if (!IsSimplified(d))
        {
            var buyer = d.Buyer;
            if (string.IsNullOrWhiteSpace(buyer?.Name))
            {
                return "The buyer of a standard tax invoice needs a name.";
            }
            if ((buyer.Country ?? CountryCodes.SA) == CountryCodes.SA)
            {
                addressError = _CheckAddress(buyer, "buyer");
                if (addressError != null)
                {
                    return addressError;
                }
                var vat = VatNumber(d.BuyerTaxRegistration);
                if ((vat != null) && !_IsVatNumber(vat))
                {
                    return "The buyer's VAT registration number must have 15 digits starting and ending with 3.";
                }
            }
            else if (string.IsNullOrWhiteSpace(buyer.Street) || string.IsNullOrWhiteSpace(buyer.City))
            {
                return "A foreign buyer needs street and city.";
            }
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "ZATCA requires at least one line, every line with a positive quantity and price; credit notes are written with positive amounts.";
        }
        var categories = items.Select(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S, l.TaxPercent))
            .Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Select(c => (c.Tax?.CategoryCode ?? TaxCategoryCodes.S, c.Tax?.Percent ?? 0m)));
        foreach (var (category, percent) in categories)
        {
            if (category is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O))
            {
                return "ZATCA knows the VAT categories S, Z, E and O only.";
            }
            if ((category == TaxCategoryCodes.S) && (percent is not (15m or 5m)))
            {
                return "The standard rate (category S) is 15 % or 5 %.";
            }
            if ((category != TaxCategoryCodes.S) && (_ExemptionReason(d, category, IsSimplified(d)) == null))
            {
                return $"VAT category {category} needs a ZATCA exemption reason code (VATEX-SA, AddApplicableTradeTax with exemptionReasonCode).";
            }
        }
        return null;
    } // !_Check()


    private static string _CheckAddress(Party party, string role)
    {
        if (string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City) || string.IsNullOrWhiteSpace(party.AddressLine3))
        {
            return $"The {role} needs street, city and district (AddressLine3) of its Saudi national address.";
        }
        if (BuildingNumber(party) == null)
        {
            return $"The {role} needs the four digit building number (Party.BuildingNumber).";
        }
        if (!Regex.IsMatch(party.Postcode?.Trim() ?? string.Empty, "^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return $"The {role} needs a five digit postal code.";
        }
        return null;
    } // !_CheckAddress()


    /// <summary>
    /// Simplified tax invoice (B2C): the buyer has neither VAT number nor identification
    /// </summary>
    internal static bool IsSimplified(InvoiceDescriptor d) => (VatNumber(d.BuyerTaxRegistration) == null) && string.IsNullOrWhiteSpace(d.Buyer?.SpecifiedLegalOrganization?.ID?.ID)
        && (d.Type != InvoiceType.SelfBilledInvoice);


    /// <summary>
    /// The reason for a credit or debit note: the first note
    /// </summary>
    internal static string Reason(InvoiceDescriptor d) => d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));


    internal static string VatNumber(IEnumerable<TaxRegistration> registrations)
    {
        var no = (registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.VA).Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        return no == null ? null : _NonDigits.Replace(no, string.Empty);
    } // !VatNumber()


    private static bool _IsVatNumber(string no) => (no != null) && Regex.IsMatch(no, "^3[0-9]{13}3$", RegexOptions.None, TimeSpan.FromSeconds(1));


    /// <summary>
    /// Building number of the party, or a four digit number at the beginning or end of the street
    /// </summary>
    internal static string BuildingNumber(Party party)
    {
        if (!string.IsNullOrWhiteSpace(party.BuildingNumber))
        {
            return Regex.IsMatch(party.BuildingNumber.Trim(), "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? party.BuildingNumber.Trim() : null;
        }
        var match = Regex.Match(party.Street ?? string.Empty, @"^\s*([0-9]{4})\b|\b([0-9]{4})\s*$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value) : null;
    } // !BuildingNumber()


    private static string _StreetName(Party party)
    {
        if (!string.IsNullOrWhiteSpace(party.BuildingNumber))
        {
            return party.Street.Trim();
        }
        var street = Regex.Replace(party.Street, @"^\s*[0-9]{4}\b|\b[0-9]{4}\s*$", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)).Trim().Trim(',').Trim();
        return street.Length > 0 ? street : party.Street.Trim();
    } // !_StreetName()


    internal static string Time(InvoiceDescriptor d) => Regex.IsMatch(d.InvoiceIssueTime ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]Z?$", RegexOptions.None, TimeSpan.FromSeconds(1))
        ? d.InvoiceIssueTime : "00:00:00";


    /// <summary>
    /// Payment means code of the ZATCA subset of UNTDID 4461: cash, credit, bank account, bank card or not defined
    /// </summary>
    internal static string PaymentMeansCode(PaymentMeansTypeCodes? code) => code switch
    {
        PaymentMeansTypeCodes.InCash => "10",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer => "30",
        PaymentMeansTypeCodes.PaymentToBankAccount => "42",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "48",
        _ => "1"
    };


    /// <summary>
    /// The basic QR code content (tags 1 to 5: seller, VAT number, time stamp, total with VAT, VAT) as base64 TLV; signing software adds the hash and signature tags
    /// </summary>
    internal static string QrCode(string seller, string vatNumber, string timestamp, decimal total, decimal vat)
    {
        using var data = new MemoryStream();
        var no = 0;
        foreach (var value in new[] { seller, vatNumber, timestamp, _Number(total), _Number(vat) })
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            data.WriteByte((byte)++no);
            data.WriteByte((byte)Math.Min(bytes.Length, 255));
            data.Write(bytes, 0, Math.Min(bytes.Length, 255));
        }
        return Convert.ToBase64String(data.ToArray());
    } // !QrCode()


    /// <summary>
    /// The lines with net amount and VAT
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            var percent = category == TaxCategoryCodes.S ? item.TaxPercent : 0m;
            var net = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m))
                - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount))
                + _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            lines.Add(new Line
            {
                Item = item,
                ID = string.IsNullOrWhiteSpace(item.AssociatedDocument?.LineID) ? no.ToString(CultureInfo.InvariantCulture) : item.AssociatedDocument.LineID.Trim(),
                Net = net,
                Vat = _Round(net * percent / 100m),
                Category = category,
                Percent = percent
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The VAT breakdown by category and rate, with the exemption reasons of ZATCA
    /// </summary>
    internal static List<Breakdown> Breakdowns(InvoiceDescriptor d, List<Line> lines, List<AbstractTradeAllowanceCharge> charges)
    {
        var simplified = IsSimplified(d);
        var bases = lines.Select(l => (l.Category, l.Percent, Amount: l.Net))
            .Concat(charges.Select(c => (Category: c.Tax?.CategoryCode ?? TaxCategoryCodes.S, Percent: (c.Tax?.CategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S ? c.Tax?.Percent ?? 0m : 0m,
                Amount: _Round(c.ChargeIndicator ? c.ActualAmount : -c.ActualAmount))));
        var result = new List<Breakdown>();
        foreach (var group in bases.GroupBy(b => (b.Category, b.Percent)))
        {
            var basis = group.Sum(b => b.Amount);
            var reason = group.Key.Category == TaxCategoryCodes.S ? null : _ExemptionReason(d, group.Key.Category, simplified);
            result.Add(new Breakdown
            {
                Category = group.Key.Category,
                Percent = group.Key.Percent,
                Basis = basis,
                Amount = _Round(basis * group.Key.Percent / 100m),
                ReasonCode = reason?.Code,
                ReasonText = reason?.Text
            });
        }
        return result;
    } // !Breakdowns()


    /// <summary>
    /// Exemption reason of a category: from the VAT breakdown of the invoice (a VATEX-SA code), export of goods for zero rated exports, out of scope for category O
    /// </summary>
    private static (TaxExemptionReasonCodes Code, string Text)? _ExemptionReason(InvoiceDescriptor d, TaxCategoryCodes category, bool simplified)
    {
        var tax = d.GetApplicableTradeTaxes().FirstOrDefault(t => (t.CategoryCode == category) && t.ExemptionReasonCode.HasValue && ExemptionReasons.ContainsKey(t.ExemptionReasonCode.Value)
            && (ExemptionReasons[t.ExemptionReasonCode.Value].Category == category));
        if (tax != null)
        {
            var code = tax.ExemptionReasonCode.Value;
            return (code, ExemptionReasons[code].Text ?? (string.IsNullOrWhiteSpace(tax.ExemptionReason) ? "Not subject to VAT" : tax.ExemptionReason.Trim()));
        }
        if (category == TaxCategoryCodes.O)
        {
            var reason = d.GetApplicableTradeTaxes().Where(t => t.CategoryCode == TaxCategoryCodes.O).Select(t => t.ExemptionReason?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
            return (TaxExemptionReasonCodes.VATEX_SA_OOS, reason ?? "Not subject to VAT");
        }
        if ((category == TaxCategoryCodes.Z) && !simplified && (d.Buyer?.Country is { } country) && (country != CountryCodes.SA))
        {
            return (TaxExemptionReasonCodes.VATEX_SA_32, ExemptionReasons[TaxExemptionReasonCodes.VATEX_SA_32].Text);
        }
        return null;
    } // !_ExemptionReason()


    private void _WriteAttachment(string id, string base64)
    {
        _Writer.WriteStartElement("cac", "AdditionalDocumentReference", Cac);
        _Element("ID", id);
        _Writer.WriteStartElement("cac", "Attachment", Cac);
        _Code("EmbeddedDocumentBinaryObject", base64, "mimeCode", "text/plain");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAttachment()


    private void _WriteSeller(InvoiceDescriptor d)
    {
        var seller = d.Seller;
        _Writer.WriteStartElement("cac", "AccountingSupplierParty", Cac);
        _Writer.WriteStartElement("cac", "Party", Cac);
        _WriteIdentification(seller.SpecifiedLegalOrganization, "CRN");
        _WriteAddress(seller);
        _WriteTaxScheme(VatNumber(d.SellerTaxRegistration));
        _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
        _Element("RegistrationName", seller.Name);
        _Writer.WriteEndElement();
        _WriteContact(d.SellerContact);
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteSeller()


    private void _WriteBuyer(InvoiceDescriptor d, bool simplified)
    {
        var buyer = d.Buyer;
        _Writer.WriteStartElement("cac", "AccountingCustomerParty", Cac);
        if (!string.IsNullOrWhiteSpace(buyer?.Name))
        {
            var saudi = (buyer.Country ?? CountryCodes.SA) == CountryCodes.SA;
            var vat = VatNumber(d.BuyerTaxRegistration);
            _Writer.WriteStartElement("cac", "Party", Cac);
            if (!saudi && string.IsNullOrWhiteSpace(buyer.SpecifiedLegalOrganization?.ID?.ID) && (vat != null))
            {
                _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
                _Code("ID", vat, "schemeID", "OTH");
                _Writer.WriteEndElement();
            }
            else if (!saudi || (vat == null))
            {
                _WriteIdentification(buyer.SpecifiedLegalOrganization, saudi ? "NAT" : "OTH");
            }
            if (!simplified || !string.IsNullOrWhiteSpace(buyer.Street))
            {
                _WriteAddress(buyer);
            }
            if (saudi)
            {
                _WriteTaxScheme(vat);
            }
            _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
            _Element("RegistrationName", buyer.Name);
            _Writer.WriteEndElement();
            _WriteContact(d.BuyerContact);
            _Writer.WriteEndElement(); // !Party
        }
        _Writer.WriteEndElement();
    } // !_WriteBuyer()


    private void _WriteIdentification(LegalOrganization organization, string defaultScheme)
    {
        if (string.IsNullOrWhiteSpace(organization?.ID?.ID))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
        var scheme = string.IsNullOrWhiteSpace(organization.RegistrationTypeCode) ? defaultScheme : organization.RegistrationTypeCode.Trim();
        _Code("ID", Regex.Replace(organization.ID.ID, "[^0-9A-Za-z]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)), "schemeID", scheme);
        _Writer.WriteEndElement();
    } // !_WriteIdentification()


    private void _WriteAddress(Party party)
    {
        _Writer.WriteStartElement("cac", "PostalAddress", Cac);
        var saudi = (party.Country ?? CountryCodes.SA) == CountryCodes.SA;
        _Element("StreetName", saudi ? _StreetName(party) : party.Street);
        _Element("AdditionalStreetName", party.Street2);
        _Element("BuildingNumber", BuildingNumber(party));
        _Element("CitySubdivisionName", party.AddressLine3);
        _Element("CityName", party.City);
        _Element("PostalZone", party.Postcode);
        _Element("CountrySubentity", party.CountrySubdivisionName);
        _Writer.WriteStartElement("cac", "Country", Cac);
        _Element("IdentificationCode", (party.Country ?? CountryCodes.SA).EnumToString());
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteTaxScheme(string vatNumber)
    {
        _Writer.WriteStartElement("cac", "PartyTaxScheme", Cac);
        _Element("CompanyID", vatNumber);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", "VAT");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteTaxScheme()


    private void _WriteContact(Contact contact)
    {
        if (string.IsNullOrWhiteSpace(contact?.Name) && string.IsNullOrWhiteSpace(contact?.PhoneNo) && string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "Contact", Cac);
        _Element("Name", contact.Name);
        _Element("Telephone", contact.PhoneNo);
        _Element("ElectronicMail", contact.EmailAddress);
        _Writer.WriteEndElement();
    } // !_WriteContact()


    private void _WriteAllowanceCharge(AbstractTradeAllowanceCharge item, bool documentLevel)
    {
        _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
        _Element("ChargeIndicator", item.ChargeIndicator ? "true" : "false");
        var code = item is TradeCharge charge ? (charge.ReasonCode?.EnumToString() ?? "ZZZ") : (item as TradeAllowance)?.ReasonCode?.EnumToString();
        _Element("AllowanceChargeReasonCode", code);
        _Element("AllowanceChargeReason", string.IsNullOrWhiteSpace(item.Reason) ? (item.ChargeIndicator ? "Charge" : "Discount") : item.Reason);
        _Amount("Amount", _Round(item.ActualAmount));
        if (documentLevel)
        {
            var category = item.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            _WriteTaxCategory("TaxCategory", category, category == TaxCategoryCodes.S ? item.Tax?.Percent ?? 0m : 0m, null, null);
        }
        _Writer.WriteEndElement();
    } // !_WriteAllowanceCharge()


    private void _WriteTaxCategory(string elementName, TaxCategoryCodes category, decimal percent, TaxExemptionReasonCodes? reasonCode, string reason)
    {
        _Writer.WriteStartElement("cac", elementName, Cac);
        _Element("ID", category.EnumToString());
        _Element("Percent", _Number(percent));
        if (reasonCode.HasValue)
        {
            _Element("TaxExemptionReasonCode", reasonCode.Value.EnumToString());
            _Element("TaxExemptionReason", reason);
        }
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", "VAT");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteTaxCategory()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", "InvoiceLine", Cac);
        _Element("ID", line.ID);
        var note = string.Join("; ", (item.AssociatedDocument?.Notes ?? []).Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        _Element("Note", note.Length > 0 ? note : null);
        _Writer.WriteStartElement("cbc", "InvoicedQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.C62).EnumToString());
        _Writer.WriteString(item.BilledQuantity.ToString("0.######", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        foreach (var allowanceCharge in item.SpecifiedTradeAllowanceCharges)
        {
            _WriteAllowanceCharge(allowanceCharge, false);
        }
        _Writer.WriteStartElement("cac", "TaxTotal", Cac);
        _Amount("TaxAmount", line.Vat);
        _Amount("RoundingAmount", line.Net + line.Vat);
        _Writer.WriteEndElement();

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", item.Description);
        _Element("Name", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
        if (!string.IsNullOrWhiteSpace(item.BuyerAssignedID))
        {
            _Writer.WriteStartElement("cac", "BuyersItemIdentification", Cac);
            _Element("ID", item.BuyerAssignedID);
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification", Cac);
            _Element("ID", item.SellerAssignedID);
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(item.GlobalID?.ID))
        {
            _Writer.WriteStartElement("cac", "StandardItemIdentification", Cac);
            _Element("ID", item.GlobalID.ID);
            _Writer.WriteEndElement();
        }
        _WriteTaxCategory("ClassifiedTaxCategory", line.Category, line.Percent, null, null);
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", item.NetUnitPrice, 6);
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


    private void _Amount(string name, decimal value, int maxDecimals = 2)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(maxDecimals == 2 ? _Number(value) : Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero).ToString("0.00####", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorZatcaWriter
