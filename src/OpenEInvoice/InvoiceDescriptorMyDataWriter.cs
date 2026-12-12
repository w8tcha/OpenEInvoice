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
/// Writes the Greek myDATA invoice of the Independent Authority for Public Revenue (AADE, InvoicesDoc v2.0.2):
/// sales and service invoices, credit invoices and retail receipts, as transmitted to the myDATA REST API
/// </summary>
internal class InvoiceDescriptorMyDataWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://www.aade.gr/myDATA/invoice/v1.0";
#pragma warning restore S5332
    internal const string Icls = "https://www.aade.gr/myDATA/incomeClassificaton/v1.0";

    /// <summary>
    /// The supported document types: sales invoices (1.x), service invoices (2.x), credit invoices (5.x) and retail documents (11.x)
    /// </summary>
    internal static readonly string[] Types = ["1.1", "1.2", "1.3", "2.1", "2.2", "2.3", "5.1", "5.2", "11.1", "11.2", "11.3", "11.4"];

    /// <summary>
    /// The VAT categories by rate (24, 13, 6, 17, 9, 4 and 3 %); 7 is 0 % with an exemption category
    /// </summary>
    internal static readonly Dictionary<decimal, int> VatCategories = new() { [24m] = 1, [13m] = 2, [6m] = 3, [17m] = 4, [9m] = 5, [4m] = 6, [3m] = 9 };

    /// <summary>
    /// The income classification types (E3 codes) of the schema
    /// </summary>
    internal static readonly string[] ClassificationTypes = ["E3_106", "E3_205", "E3_210", "E3_305", "E3_310", "E3_318", "E3_561_001", "E3_561_002", "E3_561_003",
        "E3_561_004", "E3_561_005", "E3_561_006", "E3_561_007", "E3_562", "E3_563", "E3_564", "E3_565", "E3_566", "E3_567", "E3_568", "E3_570", "E3_595", "E3_596",
        "E3_597", "E3_880_001", "E3_880_002", "E3_880_003", "E3_880_004", "E3_881_001", "E3_881_002", "E3_881_003", "E3_881_004", "E3_598_001", "E3_598_003"];

    internal static readonly CountryCodes[] EuCountries = [CountryCodes.AT, CountryCodes.BE, CountryCodes.BG, CountryCodes.CY, CountryCodes.CZ, CountryCodes.DE, CountryCodes.DK,
        CountryCodes.EE, CountryCodes.ES, CountryCodes.FI, CountryCodes.FR, CountryCodes.HR, CountryCodes.HU, CountryCodes.IE, CountryCodes.IT, CountryCodes.LT, CountryCodes.LU,
        CountryCodes.LV, CountryCodes.MT, CountryCodes.NL, CountryCodes.PL, CountryCodes.PT, CountryCodes.RO, CountryCodes.SE, CountryCodes.SI, CountryCodes.SK];

    private static readonly Regex _Classification = new(@"^(?:(E3_[0-9_]+)\s+)?(category1_(?:[1-9]|10|95))$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private XmlWriter _Writer;


    /// <summary>
    /// An invoice line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public decimal Net;
        public decimal Vat;
        public int VatCategoryCode;
        public int? Exemption;
        public string IncomeType;
        public string IncomeCategory;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.MyData)
        {
            throw new UnsupportedException($"The myDATA writer only writes format {ZUGFeRDFormats.MyData}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var lines = Lines(d, type);
        var net = lines.Sum(l => l.Net);
        var vat = lines.Sum(l => l.Vat);
        var (series, aa) = Number(d.InvoiceNo);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("InvoicesDoc", Ns);
            _Writer.WriteAttributeString("xmlns", "icls", null, Icls);
            _Writer.WriteStartElement("invoice", Ns);

            // the issuer: a Greek business, identified by its tax number (name and address are not accepted)
            _Writer.WriteStartElement("issuer", Ns);
            _Element("vatNumber", TaxNumber(d.SellerTaxRegistration, CountryCodes.GR));
            _Element("country", "GR");
            _Element("branch", Branch(d.Seller));
            _Writer.WriteEndElement();

            if (HasCounterpart(type, d))
            {
                var country = d.Buyer.Country ?? CountryCodes.GR;
                _Writer.WriteStartElement("counterpart", Ns);
                _Element("vatNumber", TaxNumber(d.BuyerTaxRegistration, country));
                _Element("country", country.EnumToString());
                _Element("branch", Branch(d.Buyer));
                if (country != CountryCodes.GR)
                {
                    _Element("name", _Cut(d.Buyer.Name, 200));
                }
                if (!string.IsNullOrWhiteSpace(d.Buyer.Postcode) && !string.IsNullOrWhiteSpace(d.Buyer.City))
                {
                    _Writer.WriteStartElement("address", Ns);
                    _Element("street", _Cut(d.Buyer.Street, 150));
                    _Element("postalCode", d.Buyer.Postcode);
                    _Element("city", _Cut(d.Buyer.City, 150));
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !counterpart
            }

            _Writer.WriteStartElement("invoiceHeader", Ns);
            _Element("series", series);
            _Element("aa", aa);
            _Element("issueDate", d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            _Element("invoiceType", type);
            _Element("currency", d.Currency.EnumToString());
            if (d.Currency != CurrencyCodes.EUR)
            {
                _Element("exchangeRate", Math.Round(d.TaxExchangeRate.Value, 5, MidpointRounding.AwayFromZero).ToString("0.0####", CultureInfo.InvariantCulture));
            }
            if (type == "5.1")
            {
                foreach (var mark in Marks(d))
                {
                    _Element("correlatedInvoices", mark);
                }
            }
            _Writer.WriteEndElement(); // !invoiceHeader

            var method = PaymentMethod(d);
            if (method.HasValue)
            {
                _Writer.WriteStartElement("paymentMethods", Ns);
                _Writer.WriteStartElement("paymentMethodDetails", Ns);
                _Element("type", method.Value.ToString(CultureInfo.InvariantCulture));
                _Element("amount", _Number(net + vat));
                _Element("paymentMethodInfo", PaymentInfo(d));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }

            foreach (var line in lines)
            {
                _WriteLine(line);
            }

            _Writer.WriteStartElement("invoiceSummary", Ns);
            _Element("totalNetValue", _Number(net));
            _Element("totalVatAmount", _Number(vat));
            foreach (var total in new[] { "totalWithheldAmount", "totalFeesAmount", "totalStampDutyAmount", "totalOtherTaxesAmount", "totalDeductionsAmount" })
            {
                _Element(total, "0.00");
            }
            _Element("totalGrossValue", _Number(net + vat));
            foreach (var group in lines.GroupBy(l => (l.IncomeType, l.IncomeCategory)))
            {
                _WriteClassification(group.Key.IncomeType, group.Key.IncomeCategory, group.Sum(l => l.Net));
            }
            _Writer.WriteEndElement(); // !invoiceSummary

            _Writer.WriteEndElement(); // !invoice
            _Writer.WriteEndElement(); // !InvoicesDoc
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
            return $"myDATA supports invoices and credit invoices, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "myDATA requires the invoice number and date.";
        }
        var (series, aa) = Number(d.InvoiceNo);
        if ((series.Length > 50) || (aa.Length > 50))
        {
            return "The series and the number of a myDATA document have at most 50 characters each.";
        }
        if (((d.Seller?.Country ?? CountryCodes.GR) != CountryCodes.GR) || !_IsAfm(TaxNumber(d.SellerTaxRegistration, CountryCodes.GR)))
        {
            return "The issuer is a Greek business with its tax number (AFM, 9 digits, tax registration VA or FC).";
        }
        if ((d.Currency != CurrencyCodes.EUR) && d.TaxExchangeRate is not (> 0m and <= 50000m))
        {
            return "For a currency other than EUR the exchange rate to the euro (TaxExchangeRate) is required.";
        }
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) < 0))
        {
            return "The myDATA document type (BusinessProcess) must be a sales invoice (1.1 to 1.3), a service invoice (2.1 to 2.3), a credit invoice (5.1, 5.2) or a retail document (11.1 to 11.4).";
        }
        var type = TypeOf(d);
        var credit = type is "5.1" or "5.2" or "11.4";
        if (credit != (d.Type == InvoiceType.CreditNote))
        {
            return $"The document type {type} does not match a {d.Type}.";
        }

        var buyerCountry = d.Buyer?.Country ?? CountryCodes.GR;
        var buyerVat = TaxNumber(d.BuyerTaxRegistration, buyerCountry);
        if ((type[0] is ('1' or '2' or '5')) && !type.StartsWith("11", StringComparison.Ordinal))
        {
            if (string.IsNullOrEmpty(buyerVat))
            {
                return $"A document of type {type} needs the tax number of the buyer (tax registration VA); use a retail document (11.x) for consumers.";
            }
            var expected = Region(buyerCountry);
            if ((type is not ("5.1" or "5.2")) && (type[2] != expected))
            {
                return $"The document type {type} does not match the buyer country {buyerCountry.EnumToString()}: x.1 is domestic, x.2 is another EU country, x.3 is a third country.";
            }
        }
        if (HasCounterpart(type, d))
        {
            if ((buyerCountry == CountryCodes.GR) && !_IsAfm(buyerVat))
            {
                return "A Greek buyer is identified by its tax number (AFM, 9 digits).";
            }
            if ((buyerCountry != CountryCodes.GR) && (string.IsNullOrWhiteSpace(d.Buyer.Name) || string.IsNullOrWhiteSpace(d.Buyer.Postcode) || string.IsNullOrWhiteSpace(d.Buyer.City)))
            {
                return "A foreign buyer needs its name, postcode and city.";
            }
        }
        if ((type == "5.1") && !Marks(d).Any())
        {
            return "A correlated credit invoice (5.1) needs the MARK of the original invoice (AddInvoiceReferencedDocument with the MARK as id); use 5.2 without one.";
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "myDATA requires at least one line, every line with a positive quantity and a price; credit invoices are written with positive amounts.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "myDATA has no document level allowances or charges; spread them over the lines.";
        }
        foreach (var item in items)
        {
            if (VatCategory(item) == null)
            {
                return "The VAT of a line is a Greek rate (24, 13, 6, 17, 9, 4 or 3 %) or 0 % with a reason (category E, Z, K, G, AE or O; an exemption category 1 to 31 as TaxExemptionReason).";
            }
            var classification = _ExplicitClassification(item);
            if ((classification.Code != null) && ((classification.Category == null) || ((classification.Type != null) && (Array.IndexOf(ClassificationTypes, classification.Type) < 0))))
            {
                return "The income classification of a line (designated product classification ZZZ) is a category (category1_1 to category1_10, category1_95), optionally preceded by an E3 code, e.g. \"E3_561_001 category1_1\".";
            }
        }
        if (Lines(d, type).Any(l => l.Net < 0m))
        {
            return "The net value of a line must not be negative.";
        }
        if ((d.PaymentMeans?.TypeCode != null) && !PaymentMethod(d).HasValue)
        {
            return "The payment means must be cash (10), cheque (20), a credit transfer or direct debit (30, 31, 42, 49, 58, 59), a card (48, 54, 55), online payment (68) or on credit (1, 97).";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The document type: BusinessProcess if given, else derived from the type, the buyer and the classification of the lines
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d)
    {
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) >= 0))
        {
            return process;
        }
        var country = d.Buyer?.Country ?? CountryCodes.GR;
        var b2b = !string.IsNullOrEmpty(TaxNumber(d.BuyerTaxRegistration, country));
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        var services = (items.Count > 0) && items.All(l => _ExplicitClassification(l).Category == "category1_3");
        if (d.Type == InvoiceType.CreditNote)
        {
            if (!b2b)
            {
                return "11.4";
            }
            return Marks(d).Any() ? "5.1" : "5.2";
        }
        if (!b2b)
        {
            return services ? "11.2" : "11.1";
        }
        return (services ? "2." : "1.") + Region(country);
    } // !TypeOf()


    /// <summary>
    /// 1 domestic, 2 another member state of the EU, 3 a third country
    /// </summary>
    internal static char Region(CountryCodes country)
    {
        if (country == CountryCodes.GR)
        {
            return '1';
        }
        return Array.IndexOf(EuCountries, country) >= 0 ? '2' : '3';
    } // !Region()


    /// <summary>
    /// Whether the counterpart is written: always for invoices and credit invoices, for retail documents only on simplified invoices with a buyer tax number
    /// </summary>
    internal static bool HasCounterpart(string type, InvoiceDescriptor d)
    {
        if (type is "11.1" or "11.2" or "11.4")
        {
            return false;
        }
        return (d.Buyer != null) && !string.IsNullOrEmpty(TaxNumber(d.BuyerTaxRegistration, d.Buyer.Country ?? CountryCodes.GR));
    } // !HasCounterpart()


    /// <summary>
    /// The series and the number: the part before the last hyphen is the series, else the series is 0
    /// </summary>
    internal static (string Series, string Aa) Number(string invoiceNo)
    {
        var no = invoiceNo?.Trim() ?? string.Empty;
        var dash = no.LastIndexOf('-');
        if ((dash > 0) && (dash < no.Length - 1))
        {
            return (no.Substring(0, dash), no.Substring(dash + 1));
        }
        return ("0", no);
    } // !Number()


    /// <summary>
    /// The MARKs (registration numbers of myDATA) of the referenced invoices
    /// </summary>
    internal static IEnumerable<string> Marks(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().Select(r => r.ID?.Trim())
        .Where(id => !string.IsNullOrEmpty(id) && Regex.IsMatch(id, "^[0-9]{1,18}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The tax number, without the country prefix (EL for Greece)
    /// </summary>
    internal static string TaxNumber(IEnumerable<TaxRegistration> registrations, CountryCodes country)
    {
        var prefix = country == CountryCodes.GR ? "(EL|GR)" : country.EnumToString();
        return (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.VA or TaxRegistrationSchemeID.FC)
            .Select(r => Regex.Replace(Regex.Replace(r.No ?? string.Empty, @"\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)), "^" + prefix, string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .FirstOrDefault(n => n.Length > 0);
    } // !TaxNumber()


    internal static string Branch(Party party)
    {
        var branch = party?.BranchID?.Trim();
        return !string.IsNullOrEmpty(branch) && Regex.IsMatch(branch, "^[0-9]{1,9}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? int.Parse(branch, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) : "0";
    } // !Branch()


    /// <summary>
    /// The VAT category and, at 0 %, the exemption category
    /// </summary>
    internal static (int Category, int? Exemption)? VatCategory(TradeLineItem item)
    {
        var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
        if (category is TaxCategoryCodes.S or TaxCategoryCodes.AA)
        {
            return VatCategories.TryGetValue(item.TaxPercent, out var vatCategory) ? (vatCategory, null) : null;
        }
        if (item.TaxPercent != 0m)
        {
            return null;
        }
        var reason = item.TaxExemptionReason?.Trim();
        if (!string.IsNullOrEmpty(reason) && Regex.IsMatch(reason, "^[0-9]{1,2}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            var no = int.Parse(reason, CultureInfo.InvariantCulture);
            return no is >= 1 and <= 31 ? (7, no) : null;
        }
        return (category, item.TaxExemptionReasonCode) switch
        {
            (TaxCategoryCodes.K, _) or (_, TaxExemptionReasonCodes.VATEX_EU_IC) => (7, 14),
            (TaxCategoryCodes.G, _) or (_, TaxExemptionReasonCodes.VATEX_EU_G) => (7, 8),
            (TaxCategoryCodes.AE, _) or (_, TaxExemptionReasonCodes.VATEX_EU_AE) => (7, 16),
            (TaxCategoryCodes.O, _) => (7, 1),
            (TaxCategoryCodes.E or TaxCategoryCodes.Z, _) => (7, 27),
            _ => null
        };
    } // !VatCategory()


    private static (string Code, string Type, string Category) _ExplicitClassification(TradeLineItem item)
    {
        var code = item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.ZZZ)
            .Select(c => c.ClassCode?.Trim()).FirstOrDefault(c => !string.IsNullOrEmpty(c));
        if (code == null)
        {
            return (null, null, null);
        }
        var match = _Classification.Match(code);
        return match.Success ? (code, match.Groups[1].Success ? match.Groups[1].Value : null, match.Groups[2].Value) : (code, null, null);
    } // !_ExplicitClassification()


    /// <summary>
    /// The default E3 code of a document type: wholesale, retail, intra-community or third country sales
    /// </summary>
    internal static string DefaultClassificationType(string type, InvoiceDescriptor d)
    {
        if (type.StartsWith("11", StringComparison.Ordinal))
        {
            return "E3_561_003";
        }
        return Region(d.Buyer?.Country ?? CountryCodes.GR) switch
        {
            '2' => "E3_561_005",
            '3' => "E3_561_006",
            _ => "E3_561_001"
        };
    } // !DefaultClassificationType()


    internal static List<Line> Lines(InvoiceDescriptor d, string type)
    {
        var lines = new List<Line>();
        var no = 0;
        var serviceType = type is "2.1" or "2.2" or "2.3" or "11.2";
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var net = _Round(item.BilledQuantity * price)
                - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount))
                + _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            var vat = VatCategory(item) ?? (8, (int?)null);
            var percent = VatCategories.FirstOrDefault(c => c.Value == vat.Category).Key;
            var classification = _ExplicitClassification(item);
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                Net = net,
                Vat = _Round(net * percent / 100m),
                VatCategoryCode = vat.Category,
                Exemption = vat.Exemption,
                IncomeType = classification.Category != null ? classification.Type ?? DefaultClassificationType(type, d) : DefaultClassificationType(type, d),
                IncomeCategory = classification.Category ?? (serviceType ? "category1_3" : "category1_1")
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The payment method: 1 domestic and 2 foreign payment account, 3 cash, 4 cheque, 5 on credit, 6 web banking, 7 POS / e-POS
    /// </summary>
    internal static int? PaymentMethod(InvoiceDescriptor d)
    {
        var account = d.GetCreditorFinancialAccounts().Select(a => a.IBAN?.Trim()).FirstOrDefault(i => !string.IsNullOrEmpty(i));
        var domestic = (account == null) || account.StartsWith("GR", StringComparison.OrdinalIgnoreCase);
        return d.PaymentMeans?.TypeCode switch
        {
            PaymentMeansTypeCodes.InCash => 3,
            PaymentMeansTypeCodes.Cheque => 4,
            PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.DebitTransferNonSEPA or PaymentMeansTypeCodes.PaymentToBankAccount
                or PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.SEPADirectDebit => domestic ? 1 : 2,
            PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => 7,
            PaymentMeansTypeCodes.OnlinePaymentService => 6,
            PaymentMeansTypeCodes.InstrumentNotDefined or PaymentMeansTypeCodes.ClearingBetweenPartners => 5,
            _ => null
        };
    } // !PaymentMethod()


    internal static string PaymentInfo(InvoiceDescriptor d)
    {
        var account = d.GetCreditorFinancialAccounts().Select(a => a.IBAN?.Trim()).FirstOrDefault(i => !string.IsNullOrEmpty(i));
        return PaymentMethod(d) is 1 or 2 && (account != null) ? account : d.PaymentMeans?.Information;
    } // !PaymentInfo()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("invoiceDetails", Ns);
        _Element("lineNumber", line.LineNo.ToString(CultureInfo.InvariantCulture));
        var taric = item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS)
            .Select(c => Regex.Replace(c.ClassCode ?? string.Empty, @"\D", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1))).FirstOrDefault(c => c.Length == 10);
        _Element("TaricNo", taric);
        _Element("itemCode", _Cut(item.SellerAssignedID, 50));
        _Element("itemDescr", _Cut(string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name, 300));
        _Element("quantity", item.BilledQuantity.ToString("0.######", CultureInfo.InvariantCulture));
        var unit = Unit(item.UnitCode);
        if (unit.HasValue)
        {
            _Element("measurementUnit", unit.Value.ToString(CultureInfo.InvariantCulture));
        }
        _Element("netValue", _Number(line.Net));
        _Element("vatCategory", line.VatCategoryCode.ToString(CultureInfo.InvariantCulture));
        _Element("vatAmount", _Number(line.Vat));
        if (line.Exemption.HasValue)
        {
            _Element("vatExemptionCategory", line.Exemption.Value.ToString(CultureInfo.InvariantCulture));
        }
        if (!string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Description))
        {
            _Element("lineComments", _Cut(item.Description, 150));
        }
        _WriteClassification(line.IncomeType, line.IncomeCategory, line.Net);
        _Writer.WriteEndElement(); // !invoiceDetails
    } // !_WriteLine()


    /// <summary>
    /// The measurement unit: 1 pieces, 2 kilograms, 3 litres, 4 metres, 5 square metres, 6 cubic metres
    /// </summary>
    internal static int? Unit(QuantityCodes? code) => code switch
    {
        QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => 1,
        QuantityCodes.KGM => 2,
        QuantityCodes.LTR => 3,
        QuantityCodes.MTR => 4,
        QuantityCodes.MTK => 5,
        QuantityCodes.MTQ => 6,
        _ => null
    };


    private void _WriteClassification(string type, string category, decimal amount)
    {
        _Writer.WriteStartElement("incomeClassification", Ns);
        _Writer.WriteElementString("icls", "classificationType", Icls, type);
        _Writer.WriteElementString("icls", "classificationCategory", Icls, category);
        _Writer.WriteElementString("icls", "amount", Icls, _Number(amount));
        _Writer.WriteEndElement();
    } // !_WriteClassification()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static bool _IsAfm(string no) => !string.IsNullOrEmpty(no) && Regex.IsMatch(no, "^[0-9]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorMyDataWriter
