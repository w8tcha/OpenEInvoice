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
/// Writes the Malaysian electronic invoice of the LHDNM (MyInvois, UBL 2.1 document version 1.1) before signing
/// </summary>
internal class InvoiceDescriptorMyInvoisWriter : IInvoiceDescriptorWriter
{
    private const string _InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string Version = "1.1";

    /// <summary>
    /// The state codes of the MyInvois code list (17: not applicable, e.g. abroad)
    /// </summary>
    internal static readonly string[] States =
    [
        null, "Johor", "Kedah", "Kelantan", "Melaka", "Negeri Sembilan", "Pahang", "Pulau Pinang", "Perak", "Perlis", "Selangor", "Terengganu", "Sabah", "Sarawak",
        "Wilayah Persekutuan Kuala Lumpur", "Wilayah Persekutuan Labuan", "Wilayah Persekutuan Putrajaya", "Not Applicable"
    ];

    private static readonly Dictionary<string, string> _StateAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Malacca"] = "04", ["Penang"] = "07", ["Kuala Lumpur"] = "14", ["WP Kuala Lumpur"] = "14", ["Labuan"] = "15", ["WP Labuan"] = "15", ["Putrajaya"] = "16", ["WP Putrajaya"] = "16"
    };

    private static readonly string[] _TaxTypes = ["01", "02", "03", "04", "05", "06", "E"];
    private static readonly string[] _IdentificationSchemes = ["BRN", "NRIC", "PASSPORT", "ARMY"];

    /// <summary>
    /// General TIN of the buyer of a consolidated e-invoice: sales to the general public, whose address is not required
    /// </summary>
    internal const string GeneralPublicTin = "EI00000000010";

    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// One tax of an invoice line
    /// </summary>
    internal sealed class LineTax
    {
        public string Code;
        public decimal Basis;
        public decimal Amount;
        public decimal? Percent;
        public decimal? PerUnitAmount;
        public decimal Units;
        public QuantityCodes? Unit;
        public string ExemptionReason;
    }


    /// <summary>
    /// An invoice line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Subtotal;
        public decimal Net;
        public List<LineTax> Taxes = [];
        public decimal Tax => Taxes.Sum(t => t.Amount);
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.MyInvois)
        {
            throw new UnsupportedException($"The MyInvois writer only writes format {ZUGFeRDFormats.MyInvois}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var documentCharges = d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Where(c => c.ActualAmount != 0m).ToList();
        var lineTotal = lines.Sum(l => l.Net);
        var allowanceTotal = _Round(documentCharges.Where(c => !c.ChargeIndicator).Sum(c => c.ActualAmount));
        var chargeTotal = _Round(documentCharges.Where(c => c.ChargeIndicator).Sum(c => c.ActualAmount));
        var taxExclusive = lineTotal - allowanceTotal + chargeTotal;
        var taxTotal = lines.Sum(l => l.Tax);
        var taxInclusive = taxExclusive + taxTotal;
        var prepaid = _Round(d.TotalPrepaidAmount ?? 0m);
        var rounding = _Round(d.RoundingAmount ?? 0m);
        var payable = taxInclusive - prepaid + rounding;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("Invoice", _InvoiceNamespace);
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);

            _Element("ID", d.InvoiceNo);
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            _Element("IssueTime", Time(d));
            _Code("InvoiceTypeCode", TypeCode(d.Type), "listVersionID", Version);
            _Element("DocumentCurrencyCode", _Currency);
            _Element("TaxCurrencyCode", "MYR");
            if (d.BillingPeriodStart.HasValue || d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", Cac);
                _Element("StartDate", d.BillingPeriodStart.HasValue ? _Date(d.BillingPeriodStart.Value) : null);
                _Element("EndDate", d.BillingPeriodEnd.HasValue ? _Date(d.BillingPeriodEnd.Value) : null);
                _Writer.WriteEndElement();
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID);
                _Element("UUID", reference.UniversallyUniqueIdentifier);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.PaymentReference))
            {
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "AdditionalDocumentReference", Cac);
                _Element("ID", d.PaymentReference);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            _Writer.WriteStartElement("cac", "Signature", Cac);
            _Element("ID", "urn:oasis:names:specification:ubl:signature:Invoice");
            _Element("SignatureMethod", "urn:oasis:names:specification:ubl:dsig:enveloped:xades");
            _Writer.WriteEndElement();

            _Writer.WriteStartElement("cac", "AccountingSupplierParty", Cac);
            _WriteParty(d.Seller, d.SellerTaxRegistration, d.SellerContact, d.SellerActivityCode);
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("cac", "AccountingCustomerParty", Cac);
            _WriteParty(d.Buyer, d.BuyerTaxRegistration, d.BuyerContact, null);
            _Writer.WriteEndElement();

            var account = d.GetCreditorFinancialAccounts().FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID));
            if ((d.PaymentMeans?.TypeCode != null) || (account != null))
            {
                _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
                _Element("PaymentMeansCode", PaymentMode(d.PaymentMeans?.TypeCode));
                if (account != null)
                {
                    _Writer.WriteStartElement("cac", "PayeeFinancialAccount", Cac);
                    _Element("ID", (string.IsNullOrWhiteSpace(account.IBAN) ? account.ID : account.IBAN).Replace(" ", string.Empty));
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement();
            }
            var terms = d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).FirstOrDefault(t => !string.IsNullOrEmpty(t));
            if (terms != null)
            {
                _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
                _Element("Note", terms);
                _Writer.WriteEndElement();
            }
            if (prepaid != 0m)
            {
                _Writer.WriteStartElement("cac", "PrepaidPayment", Cac);
                _Amount("PaidAmount", prepaid);
                _Writer.WriteEndElement();
            }

            foreach (var charge in documentCharges)
            {
                _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
                _Element("ChargeIndicator", charge.ChargeIndicator ? "true" : "false");
                _Element("AllowanceChargeReason", string.IsNullOrWhiteSpace(charge.Reason) ? (charge.ChargeIndicator ? "Charge" : "Discount") : charge.Reason);
                _Amount("Amount", _Round(charge.ActualAmount));
                _Writer.WriteEndElement();
            }

            if (d.Currency != CurrencyCodes.MYR)
            {
                _Writer.WriteStartElement("cac", "TaxExchangeRate", Cac);
                _Element("SourceCurrencyCode", _Currency);
                _Element("TargetCurrencyCode", "MYR");
                _Element("CalculationRate", d.TaxExchangeRate.Value.ToString("0.######", CultureInfo.InvariantCulture));
                _Writer.WriteEndElement();
            }

            // the tax total with the amounts per tax type
            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", taxTotal);
            foreach (var group in lines.SelectMany(l => l.Taxes).GroupBy(t => t.Code).OrderBy(g => Array.IndexOf(_TaxTypes, g.Key)))
            {
                _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
                _Amount("TaxableAmount", group.Sum(t => t.Basis));
                _Amount("TaxAmount", group.Sum(t => t.Amount));
                _WriteTaxCategory(group.Key, null);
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
        if (TypeCode(d.Type) == null)
        {
            return $"MyInvois supports invoices, credit notes and debit notes, also self-billed, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 50) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number (at most 50 characters) and the invoice date are required.";
        }
        if ((d.Currency != CurrencyCodes.MYR) && d.TaxExchangeRate is not > 0m)
        {
            return "For a currency other than MYR the exchange rate to MYR (TaxExchangeRate) is required.";
        }
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.SelfBilledInvoice)
            && !d.GetInvoiceReferencedDocuments().Any(r => !string.IsNullOrWhiteSpace(r.ID) && !string.IsNullOrWhiteSpace(r.UniversallyUniqueIdentifier)))
        {
            return "Credit and debit notes need the corrected invoice with its number and its MyInvois UUID (AddInvoiceReferencedDocument, UniversallyUniqueIdentifier).";
        }
        if (!Regex.IsMatch(d.SellerActivityCode?.Trim() ?? string.Empty, "^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || string.IsNullOrWhiteSpace(d.Seller?.Description))
        {
            return "MyInvois requires the MSIC code of the seller's business activity (SellerActivityCode, five digits) and its description (Seller.Description).";
        }
        var partyError = _CheckParty(d.Seller, d.SellerTaxRegistration, d.SellerContact, "seller") ?? _CheckParty(d.Buyer, d.BuyerTaxRegistration, d.BuyerContact, "buyer");
        if (partyError != null)
        {
            return partyError;
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "MyInvois requires at least one line, every line with a positive quantity and price; credit notes are written with positive amounts.";
        }
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Description) && string.IsNullOrWhiteSpace(item.Name))
            {
                return "Every line needs a description.";
            }
            if (Classification(item) == null)
            {
                return "Every line needs the MyInvois classification code (AddDesignatedProductClassification with list ZZZ and the three digit code, e.g. 022 for others).";
            }
            if ((item.OriginTradeCountry != null) && (InvoiceDescriptorFacturaeWriter.Alpha3(item.OriginTradeCountry) == null))
            {
                return $"Unknown country of origin {item.OriginTradeCountry}.";
            }
            var code = MainTaxType(item);
            if (code == null)
            {
                return "The tax of a line is one of the Malaysian categories SA (sales tax), SE (service tax), HVG, LVG, E (exempt) or O (not applicable); "
                    + "category S is taken as sales tax at 5 or 10 % and as service tax at 6 or 8 %.";
            }
            if ((code == "E") && (_ExemptionReason(d, item) == null))
            {
                return "An exempt line needs the reason of the exemption (TaxExemptionReason of the line or ExemptionReason of the tax breakdown).";
            }
            if (code is "03" && !item.AdditionalTaxes.Any())
            {
                return "The tourism tax is a fixed amount: give it as a further tax of the line (AdditionalTaxes, category TTX, with PerUnitAmount).";
            }
            foreach (var tax in item.AdditionalTaxes)
            {
                if (tax.Withheld || (TaxType(tax.CategoryCode, tax.Percent ?? 0m) is not ("01" or "02" or "03" or "04" or "05")) || (tax.Percent.HasValue == tax.PerUnitAmount.HasValue))
                {
                    return "Further taxes of a line need a Malaysian category (SA, SE, TTX, HVG, LVG) and either a rate or a fixed amount per unit.";
                }
            }
        }
        if (d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Any(c => (c.ActualAmount != 0m) && ((c.Tax?.Percent ?? 0m) != 0m)))
        {
            return "MyInvois taxes the lines only: put taxed allowances and charges on the lines, or give the document allowances and charges without tax (category O or E).";
        }
        return null;
    } // !_Check()


    private static string _CheckParty(Party party, List<TaxRegistration> registrations, Contact contact, string role)
    {
        if (string.IsNullOrWhiteSpace(party?.Name))
        {
            return $"The {role} needs a name.";
        }
        if (Tin(registrations) == null)
        {
            return $"The {role} needs its TIN (tax registration FC; general TINs such as EI00000000010 for consolidated sales to the public).";
        }
        var id = party.SpecifiedLegalOrganization;
        if (string.IsNullOrWhiteSpace(id?.ID?.ID) || !_IdentificationSchemes.Contains(_Scheme(id)))
        {
            return $"The {role} needs its registration or identification number (legal organization id, scheme BRN, NRIC, PASSPORT or ARMY in RegistrationTypeCode, default BRN; NA if not available).";
        }
        if (Sst(registrations).Split(';').Length > 2)
        {
            return $"MyInvois takes at most two SST registration numbers of the {role}.";
        }
        if (Tin(registrations) == GeneralPublicTin)
        {
            return string.IsNullOrWhiteSpace(contact?.PhoneNo) ? $"MyInvois requires the telephone number of the {role} (contact PhoneNo; NA for consolidated invoices to the public)." : null;
        }
        if (string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City) || (InvoiceDescriptorFacturaeWriter.Alpha3(party.Country) == null))
        {
            return $"The {role} needs street, city and country.";
        }
        if (StateCode(party) == null)
        {
            return $"The {role} needs its Malaysian state (CountrySubdivisionName: the state name or the MyInvois state code).";
        }
        if (string.IsNullOrWhiteSpace(contact?.PhoneNo))
        {
            return $"MyInvois requires the telephone number of the {role} (contact PhoneNo; NA for consolidated invoices to the public).";
        }
        return null;
    } // !_CheckParty()


    internal static string TypeCode(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "01",
        InvoiceType.CreditNote => "02",
        InvoiceType.DebitNote => "03",
        InvoiceType.SelfBilledInvoice => "11",
        InvoiceType.SelfBilledCreditNote => "12",
        InvoiceType.SelfBilledDebitNote => "13",
        _ => null
    };


    internal static string Time(InvoiceDescriptor d)
    {
        var time = d.InvoiceIssueTime?.Trim() ?? string.Empty;
        return Regex.IsMatch(time, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]Z?$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? time.TrimEnd('Z') + "Z" : "00:00:00Z";
    } // !Time()


    /// <summary>
    /// Payment mode of the MyInvois code list
    /// </summary>
    internal static string PaymentMode(PaymentMeansTypeCodes? code) => code switch
    {
        PaymentMeansTypeCodes.InCash => "01",
        PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.BankCheque or PaymentMeansTypeCodes.CertifiedCheque or PaymentMeansTypeCodes.LocalCheque
            or PaymentMeansTypeCodes.BankersDraft or PaymentMeansTypeCodes.CertifiedBankersDraft => "02",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "03",
        PaymentMeansTypeCodes.CreditCard => "04",
        PaymentMeansTypeCodes.DebitCard => "05",
        _ => "08"
    };


    internal static string Tin(IEnumerable<TaxRegistration> registrations)
        => (registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => r.No?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));


    /// <summary>
    /// The SST registration numbers (VAT registrations), separated by semicolons, NA if there is none
    /// </summary>
    internal static string Sst(IEnumerable<TaxRegistration> registrations)
    {
        var numbers = (registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.VA).Select(r => r.No?.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
        return numbers.Count == 0 ? "NA" : string.Join(";", numbers);
    } // !Sst()


    private static string _Scheme(LegalOrganization organization) => string.IsNullOrWhiteSpace(organization.RegistrationTypeCode) ? "BRN" : organization.RegistrationTypeCode.Trim().ToUpperInvariant();


    /// <summary>
    /// The MyInvois state code of a party: 17 (not applicable) abroad, else the code or name of the state
    /// </summary>
    internal static string StateCode(Party party)
    {
        var state = party.CountrySubdivisionName?.Trim() ?? string.Empty;
        if (Regex.IsMatch(state, "^(0[1-9]|1[0-7])$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return state;
        }
        var index = Array.FindIndex(States, s => string.Equals(s, state, StringComparison.OrdinalIgnoreCase));
        if (index > 0)
        {
            return index.ToString("00", CultureInfo.InvariantCulture);
        }
        if (_StateAliases.TryGetValue(state, out var code))
        {
            return code;
        }
        return party.Country == CountryCodes.MY ? null : "17";
    } // !StateCode()


    /// <summary>
    /// The MyInvois classification code of a line: a three digit code of the list ZZZ
    /// </summary>
    internal static string Classification(TradeLineItem item) => item.GetDesignatedProductClassifications()
        .Where(c => c.ListID == DesignatedProductClassificationClassCodes.ZZZ).Select(c => c.ClassCode?.Trim())
        .FirstOrDefault(c => Regex.IsMatch(c ?? string.Empty, "^[0-9]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The MyInvois tax type of the tax of a line
    /// </summary>
    internal static string MainTaxType(TradeLineItem item) => TaxType(item.TaxCategoryCode, item.TaxPercent);


    /// <summary>
    /// The MyInvois tax type of a Malaysian tax category (as used by Peppol PINT MY); the general category S is sales tax at 5 or 10 % and service tax at 6 or 8 %
    /// </summary>
    internal static string TaxType(TaxCategoryCodes? category, decimal percent) => (category ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.SA => "01",
        TaxCategoryCodes.SE => "02",
        TaxCategoryCodes.TTX => "03",
        TaxCategoryCodes.HVG => "04",
        TaxCategoryCodes.LVG => "05",
        TaxCategoryCodes.O or TaxCategoryCodes.Z => "06",
        TaxCategoryCodes.E => "E",
        TaxCategoryCodes.S when percent is 5m or 10m => "01",
        TaxCategoryCodes.S when percent is 6m or 8m => "02",
        _ => null
    };


    /// <summary>
    /// The tax category of a MyInvois tax type
    /// </summary>
    internal static TaxCategoryCodes Category(string taxType) => taxType switch
    {
        "01" => TaxCategoryCodes.SA,
        "02" => TaxCategoryCodes.SE,
        "03" => TaxCategoryCodes.TTX,
        "04" => TaxCategoryCodes.HVG,
        "05" => TaxCategoryCodes.LVG,
        "E" => TaxCategoryCodes.E,
        _ => TaxCategoryCodes.O
    };


    private static string _ExemptionReason(InvoiceDescriptor d, TradeLineItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.TaxExemptionReason))
        {
            return item.TaxExemptionReason.Trim();
        }
        return d.GetApplicableTradeTaxes().Where(t => t.CategoryCode == TaxCategoryCodes.E).Select(t => t.ExemptionReason?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
    } // !_ExemptionReason()


    /// <summary>
    /// The lines with their amounts and taxes
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var subtotal = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m));
            var net = subtotal
                - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount))
                + _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            var line = new Line
            {
                Item = item,
                ID = string.IsNullOrWhiteSpace(item.AssociatedDocument?.LineID) ? no.ToString(CultureInfo.InvariantCulture) : item.AssociatedDocument.LineID.Trim(),
                Subtotal = subtotal,
                Net = net
            };
            var code = MainTaxType(item);
            if (code != "03")
            {
                var percent = code is "E" or "06" ? 0m : item.TaxPercent;
                line.Taxes.Add(new LineTax
                {
                    Code = code,
                    Basis = net,
                    Percent = percent,
                    Amount = _Round(net * percent / 100m),
                    ExemptionReason = code == "E" ? _ExemptionReason(d, item) : null
                });
            }
            foreach (var tax in item.AdditionalTaxes)
            {
                line.Taxes.Add(new LineTax
                {
                    Code = TaxType(tax.CategoryCode, tax.Percent ?? 0m),
                    Basis = net,
                    Percent = tax.Percent,
                    PerUnitAmount = tax.PerUnitAmount,
                    Units = item.BilledQuantity,
                    Unit = tax.BaseUnitMeasure ?? item.UnitCode ?? QuantityCodes.C62,
                    Amount = tax.PerUnitAmount.HasValue ? _Round(tax.PerUnitAmount.Value * item.BilledQuantity) : _Round(net * tax.Percent.Value / 100m)
                });
            }
            lines.Add(line);
        }
        return lines;
    } // !Lines()


    private void _WriteParty(Party party, List<TaxRegistration> registrations, Contact contact, string activityCode)
    {
        _Writer.WriteStartElement("cac", "Party", Cac);
        if (activityCode != null)
        {
            _Code("IndustryClassificationCode", activityCode.Trim(), "name", party.Description.Trim());
        }
        _WriteIdentification("TIN", Tin(registrations));
        var id = party.SpecifiedLegalOrganization;
        _WriteIdentification(_Scheme(id), id.ID.ID.Trim());
        _WriteIdentification("SST", Sst(registrations));
        _WriteIdentification("TTX", string.IsNullOrWhiteSpace(party.TourismTaxRegistration) ? "NA" : party.TourismTaxRegistration.Trim());

        _Writer.WriteStartElement("cac", "PostalAddress", Cac);
        // the buyer of a consolidated e-invoice has its address fields, empty but for the first line (NA)
        var generalPublic = Tin(registrations) == GeneralPublicTin;
        _Element("CityName", party.City, generalPublic);
        _Element("PostalZone", party.Postcode, generalPublic);
        _Element("CountrySubentityCode", (party.Country == null) && generalPublic ? null : StateCode(party), generalPublic);
        var lines = new[] { party.Street, party.Street2, party.AddressLine3 }.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count == 0)
        {
            lines.Add("NA");
        }
        foreach (var line in lines)
        {
            _Writer.WriteStartElement("cac", "AddressLine", Cac);
            _Element("Line", line);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "Country", Cac);
        _Writer.WriteStartElement("cbc", "IdentificationCode", Cbc);
        _Writer.WriteAttributeString("listID", "ISO3166-1");
        _Writer.WriteAttributeString("listAgencyID", "6");
        _Writer.WriteString(InvoiceDescriptorFacturaeWriter.Alpha3(party.Country) ?? string.Empty);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Country
        _Writer.WriteEndElement(); // !PostalAddress

        _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
        _Element("RegistrationName", party.Name);
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("cac", "Contact", Cac);
        _Element("Telephone", contact.PhoneNo);
        _Element("ElectronicMail", contact.EmailAddress);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Party
    } // !_WriteParty()


    private void _WriteIdentification(string scheme, string id)
    {
        _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
        _Code("ID", id, "schemeID", scheme);
        _Writer.WriteEndElement();
    } // !_WriteIdentification()


    private void _WriteTaxCategory(string code, string exemptionReason)
    {
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Element("ID", code);
        _Element("TaxExemptionReason", exemptionReason);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeID", "UN/ECE 5153");
        _Writer.WriteAttributeString("schemeAgencyID", "6");
        _Writer.WriteString("OTH");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !TaxScheme
        _Writer.WriteEndElement(); // !TaxCategory
    } // !_WriteTaxCategory()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", "InvoiceLine", Cac);
        _Element("ID", line.ID);
        _Writer.WriteStartElement("cbc", "InvoicedQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.C62).EnumToString());
        _Writer.WriteString(item.BilledQuantity.ToString("0.#####", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        foreach (var allowanceCharge in item.SpecifiedTradeAllowanceCharges)
        {
            _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
            _Element("ChargeIndicator", allowanceCharge.ChargeIndicator ? "true" : "false");
            _Element("AllowanceChargeReason", string.IsNullOrWhiteSpace(allowanceCharge.Reason) ? (allowanceCharge.ChargeIndicator ? "Charge" : "Discount") : allowanceCharge.Reason);
            if (allowanceCharge.ChargePercentage.HasValue)
            {
                // MyInvois gives the rate as a factor (0.15 for 15 %)
                _Element("MultiplierFactorNumeric", (allowanceCharge.ChargePercentage.Value / 100m).ToString("0.######", CultureInfo.InvariantCulture));
            }
            _Amount("Amount", _Round(allowanceCharge.ActualAmount));
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("cac", "TaxTotal", Cac);
        _Amount("TaxAmount", line.Tax);
        foreach (var tax in line.Taxes)
        {
            _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
            _Amount("TaxableAmount", tax.Basis);
            _Amount("TaxAmount", tax.Amount);
            if (tax.PerUnitAmount.HasValue)
            {
                _Writer.WriteStartElement("cbc", "BaseUnitMeasure", Cbc);
                _Writer.WriteAttributeString("unitCode", tax.Unit.Value.EnumToString());
                _Writer.WriteString(tax.Units.ToString("0.#####", CultureInfo.InvariantCulture));
                _Writer.WriteEndElement();
                _Amount("PerUnitAmount", tax.PerUnitAmount.Value);
            }
            else
            {
                _Element("Percent", _Number(tax.Percent ?? 0m));
            }
            _WriteTaxCategory(tax.Code, tax.ExemptionReason);
            _Writer.WriteEndElement(); // !TaxSubtotal
        }
        _Writer.WriteEndElement(); // !TaxTotal

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", string.IsNullOrWhiteSpace(item.Description) ? item.Name : item.Description);
        if (!string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Description) && (item.Name.Trim() != item.Description.Trim()))
        {
            _Element("Name", item.Name);
        }
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification", Cac);
            _Element("ID", item.SellerAssignedID);
            _Writer.WriteEndElement();
        }
        if (item.OriginTradeCountry != null)
        {
            _Writer.WriteStartElement("cac", "OriginCountry", Cac);
            _Element("IdentificationCode", InvoiceDescriptorFacturaeWriter.Alpha3(item.OriginTradeCountry));
            _Writer.WriteEndElement();
        }
        foreach (var tariff in item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS && !string.IsNullOrWhiteSpace(c.ClassCode)))
        {
            _WriteClassification("PTC", tariff.ClassCode);
        }
        _WriteClassification("CLASS", Classification(item));
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", item.NetUnitPrice, 6);
        if (item.NetQuantity is > 0m and not 1m)
        {
            _Writer.WriteStartElement("cbc", "BaseQuantity", Cbc);
            _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.C62).EnumToString());
            _Writer.WriteString(item.NetQuantity.Value.ToString("0.#####", CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Price
        _Writer.WriteStartElement("cac", "ItemPriceExtension", Cac);
        _Amount("Amount", line.Subtotal);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !InvoiceLine
    } // !_WriteLine()


    private void _WriteClassification(string list, string code)
    {
        _Writer.WriteStartElement("cac", "CommodityClassification", Cac);
        _Code("ItemClassificationCode", code.Trim(), "listID", list);
        _Writer.WriteEndElement();
    } // !_WriteClassification()


    private void _Element(string name, string value, bool evenIfEmpty = false)
    {
        if (!string.IsNullOrWhiteSpace(value) || evenIfEmpty)
        {
            _Writer.WriteElementString("cbc", name, Cbc, value?.Trim() ?? string.Empty);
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
} // !InvoiceDescriptorMyInvoisWriter
