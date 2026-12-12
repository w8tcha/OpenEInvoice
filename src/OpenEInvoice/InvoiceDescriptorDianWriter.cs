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
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Colombian electronic invoice of DIAN (UBL 2.1 with the DIAN extensions of the technical annex 1.9) before signing
/// </summary>
internal class InvoiceDescriptorDianWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332, S1075 // namespace identifiers and URLs of DIAN, written as data
    private const string _InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string _CreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    internal const string Sts = "dian:gov:co:facturaelectronica:Structures-2-1";
    private const string _QrUrl = "https://catalogo-vpfe.dian.gov.co/document/searchqr?documentkey=";
    private const string _QrTestUrl = "https://catalogo-vpfe-hab.dian.gov.co/document/searchqr?documentkey=";
#pragma warning restore S5332, S1075
    internal const string DianAgency = "CO, DIAN (Dirección de Impuestos y Aduanas Nacionales)";
    internal const string DianNit = "800197268";
    internal const string FinalConsumer = "222222222222";

    /// <summary>
    /// DIAN tax schemes (code, name)
    /// </summary>
    internal static readonly Dictionary<string, string> TaxSchemes = new()
    {
        ["01"] = "IVA", ["02"] = "IC", ["03"] = "ICA", ["04"] = "INC", ["05"] = "ReteIVA", ["06"] = "ReteRenta", ["07"] = "ReteICA"
    };

    private static readonly Regex _Digits = new("[^0-9]", RegexOptions.None, TimeSpan.FromSeconds(1));
    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// A tax of a line: DIAN scheme, rate, basis and amount
    /// </summary>
    internal sealed class LineTax
    {
        public string TaxScheme;
        public decimal Percent;
        public decimal Basis;
        public decimal Amount;
        public bool Withheld => TaxScheme is "05" or "06" or "07";
    }


    /// <summary>
    /// An invoice line with document level allowances and charges spread over it
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Quantity;
        public string Unit;
        public decimal Gross;
        public decimal Allowance;
        public decimal Charge;
        public decimal Net => Gross - Allowance + Charge;
        public TaxCategoryCodes Category;
        public decimal Percent;
        public List<LineTax> Taxes = [];
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Dian)
        {
            throw new UnsupportedException($"The DIAN writer only writes format {ZUGFeRDFormats.Dian}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var isCreditNote = d.Type == InvoiceType.CreditNote;
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var taxes = lines.SelectMany(l => l.Taxes).ToList();
        var lineTotal = lines.Sum(l => l.Net);
        var taxable = lines.Where(l => l.Taxes.Any(t => !t.Withheld)).Sum(l => l.Net);
        var taxTotal = taxes.Where(t => !t.Withheld).Sum(t => t.Amount);
        var prepaid = _Round(d.TotalPrepaidAmount ?? 0m);
        var rounding = _Round(d.RoundingAmount ?? 0m);
        var payable = lineTotal + taxTotal - prepaid + rounding;
        var seller = PartyIdentity(d.Seller, d.SellerTaxRegistration, true);
        var buyer = PartyIdentity(d.Buyer, d.BuyerTaxRegistration, false);
        var key = DocumentKey(d, lineTotal, taxes, payable, seller.ID, buyer.ID);
        var dueDate = d.GetTradePaymentTerms().Select(t => t.DueDate).Where(t => t.HasValue).Max();
        var credit = dueDate?.Date > d.InvoiceDate?.Date;
        var export = (d.Buyer.Country != null) && (d.Buyer.Country != CountryCodes.CO);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement(isCreditNote ? "CreditNote" : "Invoice", isCreditNote ? _CreditNoteNamespace : _InvoiceNamespace);
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);
            _Writer.WriteAttributeString("xmlns", "ext", null, Ext);
            _Writer.WriteAttributeString("xmlns", "sts", null, Sts);

            _WriteExtensions(d, isCreditNote, key);
            _Element("UBLVersionID", "UBL 2.1");
            _Element("CustomizationID", isCreditNote ? (d.GetInvoiceReferencedDocuments().Count > 0 ? "20" : "22") : "10");
            _Element("ProfileID", isCreditNote ? "DIAN 2.1: Nota Crédito de Factura Electrónica de Venta" : "DIAN 2.1: Factura Electrónica de Venta");
            _Element("ProfileExecutionID", d.TestEnvironment ? "2" : "1");
            _Element("ID", d.InvoiceNo.Trim());
            _Code("UUID", key, "schemeID", d.TestEnvironment ? "2" : "1", "schemeName", isCreditNote ? "CUDE-SHA384" : "CUFE-SHA384");
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            _Element("IssueTime", Time(d));
            if (!isCreditNote && credit)
            {
                _Element("DueDate", _Date(dueDate.Value));
            }
            _Element(isCreditNote ? "CreditNoteTypeCode" : "InvoiceTypeCode", isCreditNote ? "91" : (export ? "02" : "01"));
            foreach (var note in d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)))
            {
                _Element("Note", note);
            }
            _Element("DocumentCurrencyCode", _Currency);
            _Element("LineCountNumeric", lines.Count.ToString(CultureInfo.InvariantCulture));
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", Cac);
                _Element("StartDate", _Date(d.BillingPeriodStart.Value));
                _Element("EndDate", _Date(d.BillingPeriodEnd.Value));
                _Writer.WriteEndElement();
            }
            var references = d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)).ToList();
            if (isCreditNote && (references.Count > 0))
            {
                _Writer.WriteStartElement("cac", "DiscrepancyResponse", Cac);
                _Element("ReferenceID", references[0].ID.Trim());
                _Element("ResponseCode", "6");
                _Element("Description", d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "Nota crédito");
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderReference", Cac);
                _Element("ID", d.OrderNo.Trim());
                if (d.OrderDate.HasValue)
                {
                    _Element("IssueDate", _Date(d.OrderDate.Value));
                }
                _Writer.WriteEndElement();
            }
            foreach (var reference in references)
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

            _WriteParty("AccountingSupplierParty", d.Seller, seller, d.SellerTaxRegistration, d.SellerTaxRegime, d.SellerContact, d.NumberingAuthorization?.Prefix);
            _WriteParty("AccountingCustomerParty", d.Buyer, buyer, d.BuyerTaxRegistration, d.BuyerTaxRegime, d.BuyerContact, null);

            _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
            _Element("ID", credit ? "2" : "1");
            _Element("PaymentMeansCode", d.PaymentMeans?.TypeCode is { } means && (means != PaymentMeansTypeCodes.InstrumentNotDefined) ? means.EnumToString() : "ZZZ");
            if (credit || dueDate.HasValue)
            {
                _Element("PaymentDueDate", _Date((dueDate ?? d.InvoiceDate).Value));
            }
            _Element("PaymentID", string.IsNullOrWhiteSpace(d.PaymentReference) ? null : d.PaymentReference.Trim());
            _Writer.WriteEndElement(); // !PaymentMeans

            if (d.Currency != CurrencyCodes.COP)
            {
                _Writer.WriteStartElement("cac", "PaymentExchangeRate", Cac);
                _Element("SourceCurrencyCode", _Currency);
                _Element("SourceCurrencyBaseRate", "1.00");
                _Element("TargetCurrencyCode", "COP");
                _Element("TargetCurrencyBaseRate", "1.00");
                _Element("CalculationRate", _Number(d.TaxExchangeRate.Value, 6, 2));
                _Element("Date", _Date(d.InvoiceDate.Value));
                _Writer.WriteEndElement();
            }

            _WriteTaxTotals("TaxTotal", taxes.Where(t => !t.Withheld));
            if (!isCreditNote)
            {
                _WriteTaxTotals("WithholdingTaxTotal", taxes.Where(t => t.Withheld));
            }

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", lineTotal);
            _Amount("TaxExclusiveAmount", taxable);
            _Amount("TaxInclusiveAmount", lineTotal + taxTotal);
            _Amount("AllowanceTotalAmount", 0m);
            _Amount("ChargeTotalAmount", 0m);
            if (prepaid != 0m)
            {
                _Amount("PrepaidAmount", prepaid);
            }
            if (rounding != 0m)
            {
                _Amount("PayableRoundingAmount", rounding);
            }
            _Amount("PayableAmount", payable);
            _Writer.WriteEndElement(); // !LegalMonetaryTotal

            foreach (var line in lines)
            {
                _WriteLine(line, isCreditNote);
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
            return $"The DIAN writer supports the invoice types {InvoiceType.Invoice} and {InvoiceType.CreditNote}, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number and the invoice date are required.";
        }
        var software = d.IssuingSoftware;
        if (string.IsNullOrWhiteSpace(software?.ID) || string.IsNullOrWhiteSpace(software.Pin) || string.IsNullOrEmpty(Nit(software.ProviderID)))
        {
            return "DIAN requires the registered software (IssuingSoftware with ID, PIN and the provider's NIT).";
        }
        if (d.Type == InvoiceType.Invoice)
        {
            var authorization = d.NumberingAuthorization;
            if (string.IsNullOrWhiteSpace(authorization?.ID) || !authorization.StartDate.HasValue || !authorization.EndDate.HasValue || !authorization.From.HasValue || !authorization.To.HasValue
                || string.IsNullOrWhiteSpace(authorization.TechnicalKey))
            {
                return "A DIAN invoice requires the numbering resolution (NumberingAuthorization with ID, validity, range and technical key).";
            }
            var prefix = authorization.Prefix?.Trim() ?? string.Empty;
            var number = d.InvoiceNo.Trim();
            if (!number.StartsWith(prefix, StringComparison.Ordinal) || !long.TryParse(number.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var no)
                || (no < authorization.From) || (no > authorization.To))
            {
                return $"The invoice number must be the prefix {prefix} followed by a number of the authorized range {authorization.From} to {authorization.To}.";
            }
        }
        if (PartyIdentity(d.Seller, d.SellerTaxRegistration, true).Scheme != "31")
        {
            return "The seller needs its NIT as tax registration (FC or VA).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "Seller and buyer need a name.";
        }
        foreach (var (party, role) in new[] { (d.Seller, "seller"), (d.Buyer, "buyer") })
        {
            if (((party.Country ?? CountryCodes.CO) == CountryCodes.CO) && !Regex.IsMatch(party.CityCode?.Trim() ?? string.Empty, "^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return $"The {role} needs the DANE municipality code (five digits) as CityCode.";
            }
        }
        if ((d.Currency != CurrencyCodes.COP) && ((d.TaxCurrency != CurrencyCodes.COP) || !d.TaxExchangeRate.HasValue))
        {
            return "For a currency other than COP the exchange rate to COP (TaxCurrency COP and TaxExchangeRate) is required.";
        }
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m))
        {
            return "DIAN requires at least one line, every line with a positive quantity; credit notes are written with positive amounts.";
        }
        var categories = items.Select(l => l.TaxCategoryCode ?? TaxCategoryCodes.S)
            .Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Select(a => a.Tax?.CategoryCode ?? TaxCategoryCodes.S));
        if (categories.Any(c => c is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O or TaxCategoryCodes.G or TaxCategoryCodes.K)))
        {
            return "DIAN knows IVA taxed (S), zero rated (Z, exports G and K), excluded (E) and not subject (O), not reverse charge or other categories.";
        }
        if (items.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => !t.Percent.HasValue || (Scheme(t) == null)))
        {
            return "Further line taxes must be DIAN taxes (SchemeName IC, ICA, INC, ReteIVA, ReteRenta, ReteICA, or withheld VAT and income tax) with a rate.";
        }
        foreach (var item in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()))
        {
            var category = item.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            if (!items.Any(l => ((l.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && ((category != TaxCategoryCodes.S) || (l.TaxPercent == (item.Tax?.Percent ?? 0m)))))
            {
                return "Document level allowances and charges are spread over the lines with the same VAT category and rate, and there is no such line.";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// DIAN tax scheme of a further line tax: its scheme name, or withheld VAT (05) and income tax (06), or the consumption tax INC (04) for excise
    /// </summary>
    internal static string Scheme(TradeLineItemTax tax)
    {
        var name = tax.SchemeName?.Trim();
        if (!string.IsNullOrEmpty(name))
        {
            return TaxSchemes.FirstOrDefault(s => string.Equals(s.Value, name, StringComparison.OrdinalIgnoreCase) || (s.Key == name)).Key;
        }
        return (tax.TypeCode, tax.Withheld) switch
        {
            (TaxTypes.VAT, true) => "05",
            (TaxTypes.IND, true) => "06",
            (TaxTypes.EXC, false) => "04",
            _ => null
        };
    } // !Scheme()


    /// <summary>
    /// NIT of a tax number: digits without the country prefix and without a check digit after a hyphen
    /// </summary>
    internal static string Nit(string value)
    {
        var text = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (text.StartsWith("CO", StringComparison.Ordinal))
        {
            text = text.Substring(2);
        }
        var hyphen = text.LastIndexOf('-');
        if ((hyphen > 0) && (hyphen == text.Length - 2))
        {
            text = text.Substring(0, hyphen);
        }
        var digits = _Digits.Replace(text, string.Empty);
        return (digits.Length >= 5) && (digits.Length <= 15) ? digits : null;
    } // !Nit()


    /// <summary>
    /// Check digit (dígito de verificación) of a NIT
    /// </summary>
    internal static string CheckDigit(string nit)
    {
        int[] weights = [3, 7, 13, 17, 19, 23, 29, 37, 41, 43, 47, 53, 59, 67, 71];
        var sum = 0;
        for (int i = 0; i < nit.Length; i++)
        {
            sum += (nit[nit.Length - 1 - i] - '0') * weights[i];
        }
        var rest = sum % 11;
        return (rest > 1 ? 11 - rest : rest).ToString(CultureInfo.InvariantCulture);
    } // !CheckDigit()


    /// <summary>
    /// Identification of a party: NIT (31), cédula (13, legal organization id), foreign tax number (50) or final consumer
    /// </summary>
    internal static (string ID, string Scheme, string AccountType) PartyIdentity(Party party, IEnumerable<TaxRegistration> registrations, bool isSeller)
    {
        var foreign = (party?.Country != null) && (party.Country != CountryCodes.CO);
        var registration = (registrations ?? []).OrderBy(r => r.SchemeID == TaxRegistrationSchemeID.FC ? 0 : 1).Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        if (foreign && !isSeller)
        {
            var id = registration ?? party.SpecifiedLegalOrganization?.ID?.ID;
            return string.IsNullOrWhiteSpace(id) ? (FinalConsumer, "13", "2") : (Regex.Replace(id, "[^0-9A-Za-z]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)), "50", "1");
        }
        var nit = Nit(registration);
        if (nit != null)
        {
            return (nit, "31", "1");
        }
        var personal = _Digits.Replace(party?.SpecifiedLegalOrganization?.ID?.ID ?? string.Empty, string.Empty);
        return personal.Length >= 5 ? (personal, "13", "2") : (FinalConsumer, "13", "2");
    } // !PartyIdentity()


    /// <summary>
    /// The lines with their taxes; document level allowances and charges are spread over the lines with the same VAT category and rate
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var allowances = item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount);
            var charges = item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount);
            var net = item.LineTotalAmount ?? ((item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m)) - allowances + charges);
            lines.Add(new Line
            {
                Item = item,
                ID = no.ToString(CultureInfo.InvariantCulture),
                Quantity = item.BilledQuantity,
                Unit = (item.UnitCode ?? QuantityCodes.H87) is QuantityCodes.XPP ? "H87" : (item.UnitCode ?? QuantityCodes.H87).EnumToString(),
                Gross = _Round(net + allowances - charges),
                Allowance = _Round(allowances),
                Charge = _Round(charges),
                Category = item.TaxCategoryCode ?? TaxCategoryCodes.S,
                Percent = item.TaxPercent
            });
        }

        foreach (var item in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()))
        {
            var category = item.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            var targets = lines.Where(l => (l.Category == category) && ((category != TaxCategoryCodes.S) || (l.Percent == (item.Tax?.Percent ?? 0m)))).ToList();
            var total = targets.Sum(l => l.Net);
            var remaining = _Round(item.ActualAmount);
            for (int i = 0; i < targets.Count; i++)
            {
                var share = i == targets.Count - 1 ? remaining : _Round(item.ActualAmount * (total == 0m ? 1m / targets.Count : targets[i].Net / total));
                if (item.ChargeIndicator)
                {
                    targets[i].Charge += share;
                }
                else
                {
                    targets[i].Allowance += share;
                }
                remaining -= share;
            }
        }

        foreach (var line in lines)
        {
            if (line.Category is not (TaxCategoryCodes.E or TaxCategoryCodes.O))
            {
                var percent = line.Category == TaxCategoryCodes.S ? line.Percent : 0m;
                line.Taxes.Add(new LineTax { TaxScheme = "01", Percent = percent, Basis = line.Net, Amount = _Round(line.Net * percent / 100m) });
            }
            foreach (var tax in line.Item.AdditionalTaxes ?? [])
            {
                var scheme = Scheme(tax);
                var basis = scheme == "05" ? line.Taxes.Where(t => t.TaxScheme == "01").Sum(t => t.Amount) : line.Net;
                line.Taxes.Add(new LineTax { TaxScheme = scheme, Percent = tax.Percent.Value, Basis = basis, Amount = tax.TaxAmount ?? _Round(basis * tax.Percent.Value / 100m) });
            }
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// CUFE (invoice, with the technical key) or CUDE (credit note, with the software PIN): SHA-384 of the document data
    /// </summary>
    internal static string DocumentKey(InvoiceDescriptor d, decimal lineTotal, List<LineTax> taxes, decimal payable, string sellerID, string buyerID)
    {
        string sum(string scheme) => _Number(taxes.Where(t => t.TaxScheme == scheme).Sum(t => t.Amount), 2, 2);
        var secret = d.Type == InvoiceType.CreditNote ? d.IssuingSoftware.Pin : d.NumberingAuthorization.TechnicalKey;
        var data = d.InvoiceNo.Trim() + _Date(d.InvoiceDate.Value) + Time(d) + _Number(lineTotal, 2, 2) + "01" + sum("01") + "04" + sum("04") + "03" + sum("03")
            + _Number(payable, 2, 2) + sellerID + buyerID + secret.Trim() + (d.TestEnvironment ? "2" : "1");
        return Sha384(data);
    } // !DocumentKey()


    internal static string Sha384(string data)
    {
        using var sha = SHA384.Create();
        return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(data)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
    } // !Sha384()


    internal static string Time(InvoiceDescriptor d) => (Regex.IsMatch(d.InvoiceIssueTime ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? d.InvoiceIssueTime : "00:00:00") + "-05:00";


    private void _WriteExtensions(InvoiceDescriptor d, bool isCreditNote, string key)
    {
        var software = d.IssuingSoftware;
        var provider = Nit(software.ProviderID);
        _Writer.WriteStartElement("ext", "UBLExtensions", Ext);
        _Writer.WriteStartElement("ext", "UBLExtension", Ext);
        _Writer.WriteStartElement("ext", "ExtensionContent", Ext);
        _Writer.WriteStartElement("sts", "DianExtensions", Sts);
        if (!isCreditNote)
        {
            var authorization = d.NumberingAuthorization;
            _Writer.WriteStartElement("sts", "InvoiceControl", Sts);
            _Writer.WriteElementString("sts", "InvoiceAuthorization", Sts, authorization.ID.Trim());
            _Writer.WriteStartElement("sts", "AuthorizationPeriod", Sts);
            _Element("StartDate", _Date(authorization.StartDate.Value));
            _Element("EndDate", _Date(authorization.EndDate.Value));
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("sts", "AuthorizedInvoices", Sts);
            if (!string.IsNullOrWhiteSpace(authorization.Prefix))
            {
                _Writer.WriteElementString("sts", "Prefix", Sts, authorization.Prefix.Trim());
            }
            _Writer.WriteElementString("sts", "From", Sts, authorization.From.Value.ToString(CultureInfo.InvariantCulture));
            _Writer.WriteElementString("sts", "To", Sts, authorization.To.Value.ToString(CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !InvoiceControl
        }
        _Writer.WriteStartElement("sts", "InvoiceSource", Sts);
        _Code("IdentificationCode", "CO", "listAgencyID", "6", "listAgencyName", "United Nations Economic Commission for Europe", "listSchemeURI", "urn:oasis:names:specification:ubl:codelist:gc:CountryIdentificationCode-2.1");
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("sts", "SoftwareProvider", Sts);
        _StsCode("ProviderID", provider, "schemeAgencyID", "195", "schemeAgencyName", DianAgency, "schemeID", CheckDigit(provider), "schemeName", "31");
        _StsCode("SoftwareID", software.ID.Trim(), "schemeAgencyID", "195", "schemeAgencyName", DianAgency);
        _Writer.WriteEndElement();
        _StsCode("SoftwareSecurityCode", Sha384(software.ID.Trim() + software.Pin.Trim() + d.InvoiceNo.Trim()), "schemeAgencyID", "195", "schemeAgencyName", DianAgency);
        _Writer.WriteStartElement("sts", "AuthorizationProvider", Sts);
        _StsCode("AuthorizationProviderID", DianNit, "schemeAgencyID", "195", "schemeAgencyName", DianAgency, "schemeID", "4", "schemeName", "31");
        _Writer.WriteEndElement();
        _Writer.WriteElementString("sts", "QRCode", Sts, (d.TestEnvironment ? _QrTestUrl : _QrUrl) + key);
        _Writer.WriteEndElement(); // !DianExtensions
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !UBLExtensions
    } // !_WriteExtensions()


    private void _WriteParty(string elementName, Party party, (string ID, string Scheme, string AccountType) identity, IList<TaxRegistration> registrations, string taxLevel, Contact contact, string registrationPrefix)
    {
        _Writer.WriteStartElement("cac", elementName, Cac);
        _Element("AdditionalAccountID", identity.AccountType);
        _Writer.WriteStartElement("cac", "Party", Cac);
        if (identity.AccountType == "2")
        {
            _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
            _IdCode("ID", identity);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "PartyName", Cac);
        _Element("Name", party.Name.Trim());
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("cac", "PhysicalLocation", Cac);
        _WriteAddress("Address", party);
        _Writer.WriteEndElement();

        _Writer.WriteStartElement("cac", "PartyTaxScheme", Cac);
        _Element("RegistrationName", party.Name.Trim());
        _IdCode("CompanyID", identity);
        _Code("TaxLevelCode", string.IsNullOrWhiteSpace(taxLevel) ? "R-99-PN" : taxLevel.Trim(), "listName", "48");
        _WriteAddress("RegistrationAddress", party);
        var vatResponsible = (registrations ?? []).Any(r => r.SchemeID == TaxRegistrationSchemeID.VA);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", vatResponsible ? "01" : "ZZ");
        _Element("Name", vatResponsible ? "IVA" : "No aplica");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !PartyTaxScheme

        _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
        _Element("RegistrationName", party.Name.Trim());
        _IdCode("CompanyID", identity);
        if (!string.IsNullOrWhiteSpace(registrationPrefix))
        {
            _Writer.WriteStartElement("cac", "CorporateRegistrationScheme", Cac);
            _Element("ID", registrationPrefix.Trim());
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();

        if (!string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress) || !string.IsNullOrWhiteSpace(contact?.Name))
        {
            _Writer.WriteStartElement("cac", "Contact", Cac);
            _Element("Name", contact.Name);
            _Element("Telephone", contact.PhoneNo);
            _Element("ElectronicMail", contact.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteParty()


    private void _IdCode(string name, (string ID, string Scheme, string AccountType) identity)
    {
        if (identity.Scheme == "31")
        {
            _Code(name, identity.ID, "schemeAgencyID", "195", "schemeAgencyName", DianAgency, "schemeID", CheckDigit(identity.ID), "schemeName", "31");
        }
        else
        {
            _Code(name, identity.ID, "schemeAgencyID", "195", "schemeAgencyName", DianAgency, "schemeName", identity.Scheme);
        }
    } // !_IdCode()


    private void _WriteAddress(string elementName, Party party)
    {
        var colombian = (party.Country ?? CountryCodes.CO) == CountryCodes.CO;
        _Writer.WriteStartElement("cac", elementName, Cac);
        if (colombian)
        {
            _Element("ID", party.CityCode.Trim());
        }
        _Element("CityName", party.City);
        _Element("PostalZone", party.Postcode);
        _Element("CountrySubentity", party.CountrySubdivisionName);
        if (colombian)
        {
            _Element("CountrySubentityCode", party.CityCode.Trim().Substring(0, 2));
        }
        if (!string.IsNullOrWhiteSpace(party.Street))
        {
            _Writer.WriteStartElement("cac", "AddressLine", Cac);
            _Element("Line", party.Street);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "Country", Cac);
        _Element("IdentificationCode", (party.Country ?? CountryCodes.CO).EnumToString());
        if (colombian)
        {
            _Code("Name", "Colombia", "languageID", "es");
        }
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteTaxTotals(string elementName, IEnumerable<LineTax> taxes)
    {
        foreach (var scheme in taxes.GroupBy(t => t.TaxScheme).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            _Writer.WriteStartElement("cac", elementName, Cac);
            _Amount("TaxAmount", scheme.Sum(t => t.Amount));
            foreach (var rate in scheme.GroupBy(t => t.Percent))
            {
                _WriteSubtotal(scheme.Key, rate.Key, rate.Sum(t => t.Basis), rate.Sum(t => t.Amount));
            }
            _Writer.WriteEndElement();
        }
    } // !_WriteTaxTotals()


    private void _WriteSubtotal(string scheme, decimal percent, decimal basis, decimal amount)
    {
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", basis);
        _Amount("TaxAmount", amount);
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Element("Percent", _Number(percent, 3, 2));
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", scheme);
        _Element("Name", TaxSchemes[scheme]);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteSubtotal()


    private void _WriteLine(Line line, bool isCreditNote)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", isCreditNote ? "CreditNoteLine" : "InvoiceLine", Cac);
        _Element("ID", line.ID);
        var note = string.Join("; ", (item.AssociatedDocument?.Notes ?? []).Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        _Element("Note", note.Length > 0 ? note : null);
        _Writer.WriteStartElement("cbc", isCreditNote ? "CreditedQuantity" : "InvoicedQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", line.Unit);
        _Writer.WriteString(_Number(line.Quantity, 6, 2));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);

        void allowanceCharges()
        {
            var no = 0;
            foreach (var (charge, amount) in new[] { (false, line.Allowance), (true, line.Charge) }.Where(a => a.Item2 != 0m))
            {
                no++;
                _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
                _Element("ID", no.ToString(CultureInfo.InvariantCulture));
                _Element("ChargeIndicator", charge ? "true" : "false");
                var reasons = item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator == charge).Select(a => a.Reason?.Trim()).Where(r => !string.IsNullOrEmpty(r)).Distinct();
                _Element("AllowanceChargeReason", string.Join("; ", reasons) is { Length: > 0 } reason ? reason : (charge ? "Cargo" : "Descuento"));
                _Element("MultiplierFactorNumeric", _Number(line.Gross == 0m ? 0m : amount * 100m / line.Gross, 2, 2));
                _Amount("Amount", amount);
                _Amount("BaseAmount", line.Gross);
                _Writer.WriteEndElement();
            }
        }
        void taxTotals(string elementName, IEnumerable<LineTax> taxes)
        {
            foreach (var tax in taxes)
            {
                _Writer.WriteStartElement("cac", elementName, Cac);
                _Amount("TaxAmount", tax.Amount);
                _WriteSubtotal(tax.TaxScheme, tax.Percent, tax.Basis, tax.Amount);
                _Writer.WriteEndElement();
            }
        }

        if (isCreditNote)
        {
            taxTotals("TaxTotal", line.Taxes.Where(t => !t.Withheld));
            allowanceCharges();
        }
        else
        {
            allowanceCharges();
            taxTotals("TaxTotal", line.Taxes.Where(t => !t.Withheld));
            taxTotals("WithholdingTaxTotal", line.Taxes.Where(t => t.Withheld));
        }

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", !string.IsNullOrWhiteSpace(item.Name) ? item.Name.Trim() : item.Description?.Trim());
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification", Cac);
            _Element("ID", item.SellerAssignedID.Trim());
            _Writer.WriteEndElement();
        }
        var gtin = (item.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && !string.IsNullOrWhiteSpace(item.GlobalID.ID);
        _Writer.WriteStartElement("cac", "StandardItemIdentification", Cac);
        if (gtin)
        {
            _Code("ID", item.GlobalID.ID.Trim(), "schemeID", "010", "schemeName", "GTIN", "schemeAgencyID", "9");
        }
        else
        {
            _Code("ID", !string.IsNullOrWhiteSpace(item.SellerAssignedID) ? item.SellerAssignedID.Trim() : line.ID, "schemeID", "999", "schemeName", "Estándar de adopción del contribuyente");
        }
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", line.Gross / line.Quantity, 6);
        _Writer.WriteStartElement("cbc", "BaseQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", line.Unit);
        _Writer.WriteString("1.00");
        _Writer.WriteEndElement();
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


    private void _Code(string name, string value, params string[] attributes)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        for (int i = 0; i + 1 < attributes.Length; i += 2)
        {
            _Writer.WriteAttributeString(attributes[i], attributes[i + 1]);
        }
        _Writer.WriteString(value);
        _Writer.WriteEndElement();
    } // !_Code()


    private void _StsCode(string name, string value, params string[] attributes)
    {
        _Writer.WriteStartElement("sts", name, Sts);
        for (int i = 0; i + 1 < attributes.Length; i += 2)
        {
            _Writer.WriteAttributeString(attributes[i], attributes[i + 1]);
        }
        _Writer.WriteString(value);
        _Writer.WriteEndElement();
    } // !_StsCode()


    private void _Amount(string name, decimal value, int maxDecimals = 2)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(_Number(value, maxDecimals, 2));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value, int maxDecimals, int minDecimals) => Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero)
        .ToString((minDecimals == 0 ? "0" : "0." + new string('0', minDecimals)) + (maxDecimals > minDecimals ? (minDecimals == 0 ? "." : string.Empty) + new string('#', maxDecimals - minDecimals) : string.Empty), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorDianWriter
