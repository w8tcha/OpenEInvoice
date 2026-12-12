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
/// Writes the invoice data report of the Hungarian Online Számla system of the National Tax and Customs Administration
/// (NAV, InvoiceData 3.0): invoices and, as modification documents, credit notes, debit notes and corrections
/// </summary>
internal class InvoiceDescriptorNavWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifiers, not URLs
    internal const string Data = "http://schemas.nav.gov.hu/OSA/3.0/data";
    internal const string Base = "http://schemas.nav.gov.hu/OSA/3.0/base";
    internal const string Common = "http://schemas.nav.gov.hu/NTCA/1.0/common";
#pragma warning restore S5332

    /// <summary>
    /// The VAT rates of Hungary (percent)
    /// </summary>
    internal static readonly decimal[] Rates = [27m, 18m, 5m];

    /// <summary>
    /// The exemption cases (vatExemption) and the cases outside the scope of the VAT Act (vatOutOfScope)
    /// </summary>
    internal static readonly string[] ExemptionCases = ["AAM", "TAM", "KBAET", "KBAUK", "EAM", "NAM"];
    internal static readonly string[] OutOfScopeCases = ["ATK", "EUFAD37", "EUFADE", "EUE", "HO"];

    private static readonly Regex _Case = new(@"^([A-Z0-9]{2,7})(?:\s*[:\-]\s*|\s+)(.+)$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private XmlWriter _Writer;


    /// <summary>
    /// The VAT treatment of a line: a rate, an exemption, outside the scope or domestic reverse charge
    /// </summary>
    internal sealed class VatTreatment(decimal? percentage, string exemptionCase, string outOfScopeCase, string reason, bool reverseCharge)
    {
        public decimal? Percentage { get; } = percentage;
        public string ExemptionCase { get; } = exemptionCase;
        public string OutOfScopeCase { get; } = outOfScopeCase;
        public string Reason { get; } = reason;
        public bool ReverseCharge { get; } = reverseCharge;

        public string Key => Percentage.HasValue ? "P" + Percentage.Value.ToString(CultureInfo.InvariantCulture) : ReverseCharge ? "R" : (ExemptionCase ?? OutOfScopeCase) + "|" + Reason;
    }


    /// <summary>
    /// An invoice line with its calculated amounts in the invoice currency and in HUF
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public string LineReference;
        public decimal Quantity;
        public decimal Price;
        public decimal Discount;
        public decimal Net;
        public decimal Vat;
        public decimal NetHuf;
        public decimal VatHuf;
        public VatTreatment VatRate;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.NavOnlineInvoice)
        {
            throw new UnsupportedException($"The NAV Online Számla writer only writes format {ZUGFeRDFormats.NavOnlineInvoice}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var rate = Rate(d);
        var lines = Lines(d);
        var modification = IsModification(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("InvoiceData", Data);
            _Writer.WriteAttributeString("xmlns", "common", null, Common);
            _Writer.WriteAttributeString("xmlns", "base", null, Base);
            _Element("invoiceNumber", d.InvoiceNo);
            _Element("invoiceIssueDate", _Date(d.InvoiceDate.Value));
            _Element("completenessIndicator", "false");
            _Writer.WriteStartElement("invoiceMain", Data);
            _Writer.WriteStartElement("invoice", Data);

            if (modification)
            {
                _Writer.WriteStartElement("invoiceReference", Data);
                _Element("originalInvoiceNumber", Reference(d).ID);
                _Element("modifyWithoutMaster", "false");
                _Element("modificationIndex", (d.InvoiceCounter ?? 1).ToString(CultureInfo.InvariantCulture));
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("invoiceHead", Data);
            _WriteSupplier(d);
            _WriteCustomer(d);
            _WriteDetail(d, rate);
            _Writer.WriteEndElement(); // !invoiceHead

            _Writer.WriteStartElement("invoiceLines", Data);
            _Element("mergedItemIndicator", "false");
            foreach (var line in lines)
            {
                _WriteLine(line, modification, rate);
            }
            _Writer.WriteEndElement(); // !invoiceLines

            _Writer.WriteStartElement("invoiceSummary", Data);
            _Writer.WriteStartElement("summaryNormal", Data);
            foreach (var group in lines.GroupBy(l => l.VatRate.Key))
            {
                _Writer.WriteStartElement("summaryByVatRate", Data);
                _WriteVatRate("vatRate", group.First().VatRate);
                _Pair("vatRateNetData", "vatRateNetAmount", group.Sum(l => l.Net), group.Sum(l => l.NetHuf));
                _Pair("vatRateVatData", "vatRateVatAmount", group.Sum(l => l.Vat), group.Sum(l => l.VatHuf));
                _Pair("vatRateGrossData", "vatRateGrossAmount", group.Sum(l => l.Net + l.Vat), group.Sum(l => l.NetHuf + l.VatHuf));
                _Writer.WriteEndElement();
            }
            _Element("invoiceNetAmount", _Number(lines.Sum(l => l.Net)));
            _Element("invoiceNetAmountHUF", _Number(lines.Sum(l => l.NetHuf)));
            _Element("invoiceVatAmount", _Number(lines.Sum(l => l.Vat)));
            _Element("invoiceVatAmountHUF", _Number(lines.Sum(l => l.VatHuf)));
            _Writer.WriteEndElement(); // !summaryNormal
            _Pair("summaryGrossData", "invoiceGrossAmount", lines.Sum(l => l.Net + l.Vat), lines.Sum(l => l.NetHuf + l.VatHuf));
            _Writer.WriteEndElement(); // !invoiceSummary

            _Writer.WriteEndElement(); // !invoice
            _Writer.WriteEndElement(); // !invoiceMain
            _Writer.WriteEndElement(); // !InvoiceData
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote or InvoiceType.Correction))
        {
            return $"NAV Online Számla supports invoices, credit notes, debit notes and corrections, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 50) || !d.InvoiceDate.HasValue)
        {
            return "NAV Online Számla requires the invoice number (at most 50 characters) and date.";
        }
        if ((TaxNumber(d.SellerTaxRegistration) is not { Length: 11 }) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The supplier needs its name and its full Hungarian tax number (tax registration FC, 12345678-2-41).";
        }
        if (_Address(d.Seller) == null)
        {
            return "The supplier needs its address with postcode, city and street.";
        }
        if ((d.Currency != CurrencyCodes.HUF) && d.TaxExchangeRate is not > 0m)
        {
            return "For a currency other than HUF the exchange rate to the forint (TaxExchangeRate) is required.";
        }
        var status = CustomerStatus(d);
        if (status != "PRIVATE_PERSON")
        {
            if (string.IsNullOrWhiteSpace(d.Buyer?.Name) || (_Address(d.Buyer) == null))
            {
                return "A customer who is not a private individual needs its name and address with postcode, city and street.";
            }
            if (TaxNumber(d.BuyerTaxRegistration) is { } buyerTaxNumber && (TaxNumber(d.SellerTaxRegistration).Substring(0, 8) == buyerTaxNumber.Substring(0, 8)))
            {
                return "The supplier and the customer must not have the same tax number.";
            }
        }
        if (IsModification(d))
        {
            if (Reference(d) == null)
            {
                return "A credit note, debit note or correction modifies an invoice: give its number (AddInvoiceReferencedDocument).";
            }
            if (d.InvoiceCounter is <= 0)
            {
                return "The modification index (InvoiceCounter) counts the modifications of the invoice: 1, 2, 3, ...";
            }
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "NAV Online Számla requires at least one line.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a description.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "NAV Online Számla has no document level allowances or charges; add them to the lines, or as lines with a negative price.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator && a.ActualAmount != 0m)))
        {
            return "NAV Online Számla has no charges on the lines; add them as lines.";
        }
        foreach (var item in items)
        {
            var treatment = Treatment(item, d);
            if (treatment == null)
            {
                return "The VAT of a line is 27, 18 or 5 % (category S), exempt (E, K, G, with a case AAM, TAM, KBAET, KBAUK, EAM or NAM), outside the scope (O, with a case ATK, EUFAD37, EUFADE, EUE or HO) or reverse charge (AE).";
            }
            if ((treatment.ExemptionCase is "KBAET" || treatment.OutOfScopeCase is "EUFAD37" or "EUFADE") && (status != "OTHER"))
            {
                return $"Intra-Community supplies (KBAET) and reverse charge supplies in another member state (EUFAD37, EUFADE) need a foreign customer, not {status}.";
            }
            if ((treatment.ExemptionCase == "KBAET") && (CommunityVatNumber(d.BuyerTaxRegistration, d.Buyer?.Country) == null))
            {
                return "An intra-Community supply (KBAET) needs the EU VAT number of the customer.";
            }
            if (treatment.ReverseCharge && (status != "DOMESTIC"))
            {
                return "Domestic reverse charge needs a customer with a Hungarian tax number.";
            }
        }
        if (IsModification(d))
        {
            if (items.Any(l => !int.TryParse(l.AssociatedDocument?.LineID?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var no) || no <= 0))
            {
                return "The lines of a modification continue the line numbers of the invoice chain: give every line its number (line id 6, 7, ... after an invoice with five lines).";
            }
        }
        else if (Lines(d).Sum(l => l.Net) < 0m)
        {
            return "The net amount of an invoice must not be negative; use a credit note.";
        }
        return null;
    } // !_Check()


    internal static bool IsModification(InvoiceDescriptor d) => d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote or InvoiceType.Correction;


    internal static InvoiceReferencedDocument Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));


    internal static decimal Rate(InvoiceDescriptor d) => d.Currency == CurrencyCodes.HUF ? 1m : d.TaxExchangeRate ?? 0m;


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The Hungarian tax number as 8 (registration number) or 11 digits (with VAT code and county code), from the tax registration FC, else from a HU VAT number
    /// </summary>
    internal static string TaxNumber(IEnumerable<TaxRegistration> registrations)
    {
        var list = (registrations ?? []).ToList();
        static string digits(string no) => Regex.Replace(no ?? string.Empty, @"[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        var fc = list.Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => digits(r.No))
            .FirstOrDefault(n => Regex.IsMatch(n, "^([0-9]{8}|[0-9]{11})$", RegexOptions.None, TimeSpan.FromSeconds(1)));
        if (fc != null)
        {
            return fc;
        }
        return list.Where(r => r.SchemeID == TaxRegistrationSchemeID.VA).Select(r => digits(r.No))
            .Where(n => Regex.IsMatch(n, "^HU[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1))).Select(n => n.Substring(2)).FirstOrDefault();
    } // !TaxNumber()


    internal static string CommunityVatNumber(IEnumerable<TaxRegistration> registrations, CountryCodes? country)
    {
        var prefix = (country ?? CountryCodes.HU) == CountryCodes.GR ? "EL" : (country ?? CountryCodes.HU).EnumToString();
        return (registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.VA)
            .Select(r => Regex.Replace(r.No ?? string.Empty, @"\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)).ToUpperInvariant())
            .Select(n => n.StartsWith(prefix, StringComparison.Ordinal) ? n : prefix + n)
            .FirstOrDefault(n => Regex.IsMatch(n, "^[A-Z]{2}[0-9A-Z]{2,13}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
    } // !CommunityVatNumber()


    /// <summary>
    /// DOMESTIC with a Hungarian tax number, OTHER for a foreign customer or a Hungarian organisation without tax number, else PRIVATE_PERSON
    /// </summary>
    internal static string CustomerStatus(InvoiceDescriptor d)
    {
        var buyer = d.Buyer;
        if (buyer == null)
        {
            return "PRIVATE_PERSON";
        }
        var domestic = (buyer.Country ?? CountryCodes.HU) == CountryCodes.HU;
        if (domestic && (TaxNumber(d.BuyerTaxRegistration) != null))
        {
            return "DOMESTIC";
        }
        if (!domestic && ((d.BuyerTaxRegistration.Count > 0) || (buyer.SpecifiedLegalOrganization != null)))
        {
            return "OTHER";
        }
        return domestic && (buyer.SpecifiedLegalOrganization != null) ? "OTHER" : "PRIVATE_PERSON";
    } // !CustomerStatus()


    /// <summary>
    /// The VAT treatment of a line; a case can be given as TaxExemptionReason "CASE: reason" or "CASE reason"
    /// </summary>
    internal static VatTreatment Treatment(TradeLineItem item, InvoiceDescriptor d)
    {
        var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
        if (category == TaxCategoryCodes.S)
        {
            return Array.IndexOf(Rates, item.TaxPercent) >= 0 ? new VatTreatment(item.TaxPercent / 100m, null, null, null, false) : null;
        }
        if (item.TaxPercent != 0m)
        {
            return null;
        }
        var reasonText = item.TaxExemptionReason?.Trim();
        string explicitCase = null;
        if (!string.IsNullOrEmpty(reasonText))
        {
            var match = _Case.Match(reasonText);
            if (match.Success && ((Array.IndexOf(ExemptionCases, match.Groups[1].Value) >= 0) || (Array.IndexOf(OutOfScopeCases, match.Groups[1].Value) >= 0)))
            {
                explicitCase = match.Groups[1].Value;
                reasonText = match.Groups[2].Value.Trim();
            }
            else if ((Array.IndexOf(ExemptionCases, reasonText) >= 0) || (Array.IndexOf(OutOfScopeCases, reasonText) >= 0))
            {
                explicitCase = reasonText;
                reasonText = null;
            }
        }
        var buyerCountry = d.Buyer?.Country ?? CountryCodes.HU;
        var eu = Array.IndexOf(InvoiceDescriptorMyDataWriter.EuCountries, buyerCountry) >= 0 || (buyerCountry == CountryCodes.GR);
        if (category == TaxCategoryCodes.AE)
        {
            if (buyerCountry == CountryCodes.HU)
            {
                return new VatTreatment(null, null, null, null, true);
            }
            return new VatTreatment(null, null, explicitCase is "EUFADE" ? "EUFADE" : eu ? "EUFAD37" : "HO", _Cut(reasonText ?? (eu ? "Fordított adózás (EU)" : "Harmadik országbeli ügylet"), 200), false);
        }
        var defaultCase = category switch
        {
            TaxCategoryCodes.E => "TAM",
            TaxCategoryCodes.K => "KBAET",
            TaxCategoryCodes.G => "EAM",
            TaxCategoryCodes.O => "ATK",
            _ => null
        };
        if (defaultCase == null)
        {
            return null;
        }
        var code = explicitCase ?? defaultCase;
        var outOfScope = Array.IndexOf(OutOfScopeCases, code) >= 0;
        if (outOfScope != (category == TaxCategoryCodes.O))
        {
            return null;
        }
        var reason = _Cut(reasonText ?? code switch
        {
            "AAM" => "Alanyi adómentes",
            "TAM" => "Tárgyi adómentes",
            "KBAET" => "Közösségen belüli termékértékesítés",
            "KBAUK" => "Új közlekedési eszköz közösségen belüli értékesítése",
            "EAM" => "Termékexport harmadik országba",
            "NAM" => "Nemzetközi ügylethez kapcsolódó adómentesség",
            "ATK" => "ÁFA tárgyi hatályán kívül",
            "HO" => "Harmadik országban teljesített ügylet",
            _ => "Más tagállamban teljesített ügylet"
        }, 200);
        return outOfScope ? new VatTreatment(null, null, code, reason, false) : new VatTreatment(null, code, null, reason, false);
    } // !Treatment()


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var rate = Rate(d);
        var sign = d.Type == InvoiceType.CreditNote ? -1m : 1m;
        var no = 0;
        foreach (var item in _Items(d))
        {
            no++;
            var treatment = Treatment(item, d) ?? new VatTreatment(0m, null, null, null, false);
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var quantity = sign * item.BilledQuantity;
            var discount = sign * _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var net = _Round(quantity * price) - discount;
            // VAT in forints is rounded to whole forints
            var vat = d.Currency == CurrencyCodes.HUF ? Math.Round(net * (treatment.Percentage ?? 0m), 0, MidpointRounding.AwayFromZero) : _Round(net * (treatment.Percentage ?? 0m));
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                LineReference = item.AssociatedDocument?.LineID?.Trim(),
                Quantity = quantity,
                Price = price,
                Discount = discount,
                Net = net,
                Vat = vat,
                NetHuf = _Round(net * rate),
                VatHuf = _Round(vat * rate),
                VatRate = treatment
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The NAV unit of measure, else OWN with the UN/ECE code
    /// </summary>
    internal static string Unit(QuantityCodes? code) => code switch
    {
        QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => "PIECE",
        QuantityCodes.KGM => "KILOGRAM",
        QuantityCodes.TNE => "TON",
        QuantityCodes.KWH => "KWH",
        QuantityCodes.DAY => "DAY",
        QuantityCodes.HUR => "HOUR",
        QuantityCodes.MIN => "MINUTE",
        QuantityCodes.MON => "MONTH",
        QuantityCodes.LTR => "LITER",
        QuantityCodes.KMT => "KILOMETER",
        QuantityCodes.MTQ => "CUBIC_METER",
        QuantityCodes.MTR => "METER",
        QuantityCodes.LM => "LINEAR_METER",
        QuantityCodes.XCT => "CARTON",
        QuantityCodes.XPK => "PACK",
        _ => "OWN"
    };


    internal static string PaymentMethod(InvoiceDescriptor d) => d.PaymentMeans?.TypeCode switch
    {
        PaymentMeansTypeCodes.InCash => "CASH",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.DebitTransferNonSEPA or PaymentMeansTypeCodes.PaymentToBankAccount
            or PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.SEPADirectDebit => "TRANSFER",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "CARD",
        null => null,
        _ => "OTHER"
    };


    private void _WriteSupplier(InvoiceDescriptor d)
    {
        var taxNumber = TaxNumber(d.SellerTaxRegistration);
        _Writer.WriteStartElement("supplierInfo", Data);
        _WriteTaxNumber("supplierTaxNumber", taxNumber);
        _Element("communityVatNumber", CommunityVatNumber(d.SellerTaxRegistration, CountryCodes.HU) ?? "HU" + taxNumber.Substring(0, 8));
        _Element("supplierName", _Cut(d.Seller.Name, 512));
        _WriteAddress("supplierAddress", d.Seller);
        _Element("supplierBankAccountNumber", BankAccount(d));
        _Writer.WriteEndElement();
    } // !_WriteSupplier()


    private void _WriteCustomer(InvoiceDescriptor d)
    {
        var status = CustomerStatus(d);
        _Writer.WriteStartElement("customerInfo", Data);
        _Element("customerVatStatus", status);
        if (status == "DOMESTIC")
        {
            _Writer.WriteStartElement("customerVatData", Data);
            _WriteTaxNumber("customerTaxNumber", TaxNumber(d.BuyerTaxRegistration));
            _Writer.WriteEndElement();
        }
        else if (status == "OTHER" && (d.Buyer.Country ?? CountryCodes.HU) != CountryCodes.HU)
        {
            var eu = Array.IndexOf(InvoiceDescriptorMyDataWriter.EuCountries, d.Buyer.Country.Value) >= 0 || (d.Buyer.Country == CountryCodes.GR);
            var community = eu ? CommunityVatNumber(d.BuyerTaxRegistration, d.Buyer.Country) : null;
            var third = eu ? null : d.BuyerTaxRegistration.Select(r => r.No?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
            if ((community != null) || (third != null))
            {
                _Writer.WriteStartElement("customerVatData", Data);
                _Element(community != null ? "communityVatNumber" : "thirdStateTaxId", community ?? _Cut(third, 50));
                _Writer.WriteEndElement();
            }
        }
        if (status != "PRIVATE_PERSON")
        {
            _Element("customerName", _Cut(d.Buyer.Name, 512));
            _WriteAddress("customerAddress", d.Buyer);
        }
        _Writer.WriteEndElement();
    } // !_WriteCustomer()


    private void _WriteDetail(InvoiceDescriptor d, decimal rate)
    {
        _Writer.WriteStartElement("invoiceDetail", Data);
        _Element("invoiceCategory", "NORMAL");
        _Element("invoiceDeliveryDate", _Date(d.ActualDeliveryDate ?? d.InvoiceDate.Value));
        if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _Element("invoiceDeliveryPeriodStart", _Date(d.BillingPeriodStart.Value));
            _Element("invoiceDeliveryPeriodEnd", _Date(d.BillingPeriodEnd.Value));
        }
        _Element("currencyCode", d.Currency.EnumToString());
        _Element("exchangeRate", Math.Round(rate, 6, MidpointRounding.AwayFromZero).ToString("0.######", CultureInfo.InvariantCulture));
        _Element("paymentMethod", PaymentMethod(d));
        var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
        if (due.HasValue)
        {
            _Element("paymentDate", _Date(due.Value));
        }
        _Element("invoiceAppearance", "ELECTRONIC");
        var order = d.OrderNo?.Trim();
        var deliveryNote = d.DeliveryNoteReferencedDocument?.ID?.Trim();
        var contract = d.ContractReferencedDocument?.ID?.Trim();
        if (!string.IsNullOrEmpty(order) || !string.IsNullOrEmpty(deliveryNote) || !string.IsNullOrEmpty(contract))
        {
            _Writer.WriteStartElement("conventionalInvoiceInfo", Data);
            _Wrapped("orderNumbers", "orderNumber", order);
            _Wrapped("deliveryNotes", "deliveryNote", deliveryNote);
            _Wrapped("contractNumbers", "contractNumber", contract);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !invoiceDetail
    } // !_WriteDetail()


    private void _WriteLine(Line line, bool modification, decimal rate)
    {
        var item = line.Item;
        _Writer.WriteStartElement("line", Data);
        _Element("lineNumber", line.LineNo.ToString(CultureInfo.InvariantCulture));
        if (modification)
        {
            _Writer.WriteStartElement("lineModificationReference", Data);
            _Element("lineNumberReference", line.LineReference);
            _Element("lineOperation", "CREATE");
            _Writer.WriteEndElement();
        }
        var codes = item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS)
            .Select(c => Regex.Replace(c.ClassCode ?? string.Empty, "[^0-9A-Z]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .Where(c => c.Length is >= 2 and <= 30).Select(c => ("VTSZ", c)).ToList();
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            codes.Add(("OWN", _Cut(item.SellerAssignedID, 255)));
        }
        if (codes.Count > 0)
        {
            _Writer.WriteStartElement("productCodes", Data);
            foreach (var (category, value) in codes)
            {
                _Writer.WriteStartElement("productCode", Data);
                _Element("productCodeCategory", category);
                _Element(category == "OWN" ? "productCodeOwnValue" : "productCodeValue", value);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }
        var unit = Unit(item.UnitCode);
        _Element("lineExpressionIndicator", "true");
        _Element("lineDescription", _Cut(string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name, 512));
        _Element("quantity", _Decimal(line.Quantity));
        _Element("unitOfMeasure", unit);
        if (unit == "OWN")
        {
            _Element("unitOfMeasureOwn", item.UnitCode?.EnumToString() ?? "C62");
        }
        _Element("unitPrice", _Decimal(line.Price));
        _Element("unitPriceHUF", _Decimal(line.Price * rate));
        if (line.Discount != 0m)
        {
            _Writer.WriteStartElement("lineDiscountData", Data);
            _Element("discountDescription", _Cut(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Select(a => a.Reason).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)), 255));
            _Element("discountValue", _Number(line.Discount));
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("lineAmountsNormal", Data);
        _Pair("lineNetAmountData", "lineNetAmount", line.Net, line.NetHuf);
        _WriteVatRate("lineVatRate", line.VatRate);
        _Pair("lineVatData", "lineVatAmount", line.Vat, line.VatHuf);
        _Writer.WriteStartElement("lineGrossAmountData", Data);
        _Element("lineGrossAmountNormal", _Number(line.Net + line.Vat));
        _Element("lineGrossAmountNormalHUF", _Number(line.NetHuf + line.VatHuf));
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !lineAmountsNormal
        _Writer.WriteEndElement(); // !line
    } // !_WriteLine()


    private void _WriteVatRate(string name, VatTreatment treatment)
    {
        _Writer.WriteStartElement(name, Data);
        if (treatment.Percentage.HasValue)
        {
            _Element("vatPercentage", treatment.Percentage.Value.ToString("0.00##", CultureInfo.InvariantCulture));
        }
        else if (treatment.ReverseCharge)
        {
            _Element("vatDomesticReverseCharge", "true");
        }
        else
        {
            _Writer.WriteStartElement(treatment.ExemptionCase != null ? "vatExemption" : "vatOutOfScope", Data);
            _Element("case", treatment.ExemptionCase ?? treatment.OutOfScopeCase);
            _Element("reason", treatment.Reason);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteVatRate()


    private void _WriteTaxNumber(string name, string taxNumber)
    {
        _Writer.WriteStartElement(name, Data);
        _Writer.WriteElementString("base", "taxpayerId", Base, taxNumber.Substring(0, 8));
        if (taxNumber.Length == 11)
        {
            _Writer.WriteElementString("base", "vatCode", Base, taxNumber.Substring(8, 1));
            _Writer.WriteElementString("base", "countyCode", Base, taxNumber.Substring(9, 2));
        }
        _Writer.WriteEndElement();
    } // !_WriteTaxNumber()


    /// <summary>
    /// The address as simple address: country, postcode, city and the street with the additional lines
    /// </summary>
    private void _WriteAddress(string name, Party party)
    {
        var (postcode, city, detail) = _Address(party).Value;
        _Writer.WriteStartElement(name, Data);
        _Writer.WriteStartElement("base", "simpleAddress", Base);
        _Writer.WriteElementString("base", "countryCode", Base, (party.Country ?? CountryCodes.HU).EnumToString());
        if (!string.IsNullOrWhiteSpace(party.CountrySubdivisionName))
        {
            _Writer.WriteElementString("base", "region", Base, _Cut(party.CountrySubdivisionName, 50));
        }
        _Writer.WriteElementString("base", "postalCode", Base, postcode);
        _Writer.WriteElementString("base", "city", Base, city);
        _Writer.WriteElementString("base", "additionalAddressDetail", Base, detail);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private static (string Postcode, string City, string Detail)? _Address(Party party)
    {
        var postcode = party?.Postcode?.Trim().ToUpperInvariant();
        var detail = string.Join(", ", new[] { party?.Street, party?.Street2, party?.AddressLine3 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
        if (string.IsNullOrEmpty(postcode) || !Regex.IsMatch(postcode, @"^[A-Z0-9][A-Z0-9\s\-]{1,8}[A-Z0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || string.IsNullOrWhiteSpace(party.City) || (detail.Length == 0))
        {
            return null;
        }
        return (postcode, _Cut(party.City, 255), _Cut(detail, 255));
    } // !_Address()


    internal static string BankAccount(InvoiceDescriptor d)
    {
        foreach (var account in d.GetCreditorFinancialAccounts())
        {
            foreach (var no in new[] { account.IBAN, account.ID })
            {
                var value = Regex.Replace(no ?? string.Empty, @"\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
                if (Regex.IsMatch(value, "^([0-9]{8}-[0-9]{8}-[0-9]{8}|[0-9]{8}-[0-9]{8}|[A-Z]{2}[0-9]{2}[0-9A-Za-z]{11,30})$", RegexOptions.None, TimeSpan.FromSeconds(1)))
                {
                    return value;
                }
            }
        }
        return null;
    } // !BankAccount()


    private void _Pair(string group, string name, decimal amount, decimal huf)
    {
        _Writer.WriteStartElement(group, Data);
        _Element(name, _Number(amount));
        _Element(name + "HUF", _Number(huf));
        _Writer.WriteEndElement();
    } // !_Pair()


    private void _Wrapped(string group, string name, string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _Writer.WriteStartElement(group, Data);
            _Element(name, _Cut(value, 50));
            _Writer.WriteEndElement();
        }
    } // !_Wrapped()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Data, value.Trim());
        }
    } // !_Element()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Decimal(decimal value) => Math.Round(value, 6, MidpointRounding.AwayFromZero).ToString("0.00####", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorNavWriter
