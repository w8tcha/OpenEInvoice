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
/// Writes the tax invoice (podatkova nakladna) of Ukraine, form J1201016 of the State Tax Service, as XML in windows-1251
/// </summary>
internal class InvoiceDescriptorPnUaWriter : IInvoiceDescriptorWriter
{
    /// <summary>
    /// The conditional tax number of a buyer that is not a VAT payer (reason 02) and of an export (reason 07)
    /// </summary>
    internal const string NonPayerNumber = "100000000000";
    internal const string ExportNumber = "300000000000";
    internal const string NonPayerName = "Неплатник";

    /// <summary>
    /// The benefit code of an exempt line whose benefit is not in the directory of tax benefits
    /// </summary>
    internal const string NoBenefitCode = "99999999";

    /// <summary>
    /// The names of the product characteristics that carry fields of a line: the DKPP code of a service, the benefit code of an exempt supply,
    /// and the unit (KSPOVO code and its Ukrainian name) for units not mapped here
    /// </summary>
    internal const string DkppCode = "DKPP";
    internal const string BenefitCode = "benefitCode";
    internal const string UnitCode = "KSPOVO";
    internal const string UnitName = "unitName";

    /// <summary>
    /// The product characteristic with the reason of the correction of a line, and the reasons: 101 change of price, 102 change of quantity, 103 return of goods or advance payments
    /// </summary>
    internal const string ReasonCode = "reasonCode";
    internal const string PriceChange = "101";
    internal const string QuantityReason = "102";
    internal const string ReturnReason = "103";

    /// <summary>
    /// The rates with the elements of their corrected supply in section A of a correction
    /// </summary>
    internal static readonly (string Code, string Basis)[] CorrectionBases =
    [
        ("20", "R01G9"),
        ("7", "R01G111"),
        ("14", "R01G14"),
        ("901", "R006G03"),
        ("902", "R007G03"),
        ("903", "R01G11")
    ];

    /// <summary>
    /// The units of measure with their code (KSPOVO, DK 011-96) and Ukrainian name
    /// </summary>
    internal static readonly (QuantityCodes Unit, string Code, string Name)[] Units =
    [
        (QuantityCodes.H87, "2009", "шт"),
        (QuantityCodes.C62, "2009", "шт"),
        (QuantityCodes.DZN, "2136", "дюжина"),
        (QuantityCodes.KGM, "0301", "кг"),
        (QuantityCodes.GRM, "0303", "г"),
        (QuantityCodes.TNE, "0306", "т"),
        (QuantityCodes.LTR, "0138", "л"),
        (QuantityCodes.MLT, "0144", "мл"),
        (QuantityCodes.MMT, "0105", "мм"),
        (QuantityCodes.CMT, "0104", "см"),
        (QuantityCodes.MTR, "0101", "м"),
        (QuantityCodes.KMT, "0102", "км"),
        (QuantityCodes.MTK, "0123", "м2"),
        (QuantityCodes.MTQ, "0134", "м3"),
        (QuantityCodes.HUR, "0175", "год"),
        (QuantityCodes.MIN, "0176", "хв"),
        (QuantityCodes.DAY, "0174", "доба"),
        (QuantityCodes.KWH, "0415", "кВт·год")
    ];

    /// <summary>
    /// The rates (code of graph 8) with the elements of their supply and their tax in section A
    /// </summary>
    internal static readonly (string Code, string Basis, string Tax)[] Rates =
    [
        ("20", "R01G7", "R03G7"),
        ("7", "R01G109", "R03G109"),
        ("14", "R01G14", "R03G14"),
        ("901", "R01G9", null),
        ("902", "R01G8", null),
        ("903", "R01G10", null)
    ];


    internal sealed class Line
    {
        public TradeLineItem Item;
        public string Rate;
        public decimal Price;
        public decimal Basis;
        public decimal Tax;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.PnUa)
        {
            throw new UnsupportedException($"The Ukrainian tax invoice writer only writes format {ZUGFeRDFormats.PnUa}");
        }

        var settings = options?.PnUa ?? new PnUaSettings();
        var error = _Check(descriptor, settings);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var lines = Lines(d);
        var reason = ReasonOf(d);
        var date = d.InvoiceDate.Value.ToString("ddMMyyyy", CultureInfo.InvariantCulture);
        var (number, special) = NumberOf(d.InvoiceNo);
        var office = int.Parse(settings.TaxOfficeCode.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
        var sellerId = LegalId(d.Seller);
        // a credit or debit note is a correction (form J1201216) with the differences signed
        var correction = IsCorrection(d);
        var sign = d.Type == InvoiceType.CreditNote ? -1m : 1m;

        var text = new StringBuilder();
        var xmlSettings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, IndentChars = "  ", NewLineChars = "\r\n" };
        using (var writer = XmlWriter.Create(new StringWriter(text, CultureInfo.InvariantCulture), xmlSettings))
        {
            writer.WriteStartElement("DECLAR");
            writer.WriteAttributeString("xmlns", "xsi", null, "http://www.w3.org/2001/XMLSchema-instance");
            writer.WriteAttributeString("xsi", "noNamespaceSchemaLocation", "http://www.w3.org/2001/XMLSchema-instance", correction ? "J1201216.xsd" : "J1201016.xsd");

            writer.WriteStartElement("DECLARHEAD");
            writer.WriteElementString("TIN", sellerId);
            writer.WriteElementString("C_DOC", "J12");
            writer.WriteElementString("C_DOC_SUB", correction ? "012" : "010");
            writer.WriteElementString("C_DOC_VER", "16");
            writer.WriteElementString("C_DOC_TYPE", "0");
            writer.WriteElementString("C_DOC_CNT", number);
            writer.WriteElementString("C_REG", (office / 100).ToString(CultureInfo.InvariantCulture));
            writer.WriteElementString("C_RAJ", (office % 100).ToString(CultureInfo.InvariantCulture));
            writer.WriteElementString("PERIOD_MONTH", d.InvoiceDate.Value.Month.ToString(CultureInfo.InvariantCulture));
            writer.WriteElementString("PERIOD_TYPE", "1");
            writer.WriteElementString("PERIOD_YEAR", d.InvoiceDate.Value.Year.ToString(CultureInfo.InvariantCulture));
            writer.WriteElementString("C_STI_ORIG", office.ToString(CultureInfo.InvariantCulture));
            writer.WriteElementString("C_DOC_STAN", "1");
            writer.WriteElementString("D_FILL", date);
            if (!string.IsNullOrWhiteSpace(settings.Software))
            {
                writer.WriteElementString("SOFTWARE", settings.Software.Trim());
            }
            writer.WriteEndElement(); // !DECLARHEAD

            writer.WriteStartElement("DECLARBODY");
            if (correction)
            {
                // a decrease to a VAT payer is registered by the buyer, any other correction by the seller
                writer.WriteElementString((sign < 0m) && (reason == null) ? "HERPN" : "HERPN0", "1");
            }
            if (reason != null)
            {
                writer.WriteElementString("HORIG1", "1");
                writer.WriteElementString("HTYPR", reason);
            }
            if ((reason == "07") && !string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID) && d.ContractReferencedDocument.IssueDateTime.HasValue)
            {
                writer.WriteElementString("R001G1D", d.ContractReferencedDocument.IssueDateTime.Value.ToString("ddMMyyyy", CultureInfo.InvariantCulture));
                writer.WriteElementString("R001G2S", d.ContractReferencedDocument.ID.Trim());
            }
            writer.WriteElementString("HFILL", date);
            writer.WriteElementString("HNUM", number);
            if (special != null)
            {
                writer.WriteElementString("HNUM1", special);
            }
            if (correction)
            {
                var corrected = InvoiceDescriptorDteSvWriter.Reference(d);
                var (correctedNumber, correctedSpecial) = NumberOf(corrected.ID);
                writer.WriteElementString("HPODFILL", corrected.IssueDateTime.Value.ToString("ddMMyyyy", CultureInfo.InvariantCulture));
                writer.WriteElementString("HPODNUM", correctedNumber);
                if (correctedSpecial != null)
                {
                    writer.WriteElementString("HPODNUM1", correctedSpecial);
                }
            }
            writer.WriteElementString("HNAMESEL", d.Seller.Name.Trim());
            writer.WriteElementString("HNAMEBUY", reason == "02" ? NonPayerName : d.Buyer.Name.Trim());
            writer.WriteElementString("HKSEL", VatNumber(d.SellerTaxRegistration));
            writer.WriteElementString("HTINSEL", sellerId);
            writer.WriteElementString("HKS", IdKind(sellerId));
            writer.WriteElementString("HKBUY", reason switch { "02" => NonPayerNumber, "07" => ExportNumber, _ => VatNumber(d.BuyerTaxRegistration) });
            var buyerId = reason == null ? LegalId(d.Buyer) : null;
            if (buyerId != null)
            {
                writer.WriteElementString("HTINBUY", buyerId);
                writer.WriteElementString("HKB", IdKind(buyerId));
            }

            if (correction)
            {
                _WriteCorrection(writer, lines, sign);
            }
            else
            {
                _WriteInvoice(writer, lines);
            }

            writer.WriteElementString("HBOS", (string.IsNullOrWhiteSpace(settings.SignerName) ? d.SellerContact.Name : settings.SignerName).Trim());
            writer.WriteElementString("HKBOS", settings.SignerTaxNumber.Trim());
            var exemption = lines.Where(l => l.Rate == "903").Select(l => l.Item.TaxExemptionReason?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
            if (exemption != null)
            {
                writer.WriteElementString("R003G10S", exemption);
            }
            writer.WriteEndElement(); // !DECLARBODY
            writer.WriteEndElement(); // !DECLAR
        }

        var bytes = Windows1251.Encode("<?xml version=\"1.0\" encoding=\"windows-1251\"?>\r\n" + text + "\r\n");
        stream.Write(bytes, 0, bytes.Length);
        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    /// <summary>
    /// Section A and table of a tax invoice
    /// </summary>
    private static void _WriteInvoice(XmlWriter writer, List<Line> lines)
    {
        var tax = Rates.Where(r => r.Tax != null).Sum(r => _Round(lines.Where(l => l.Rate == r.Code).Sum(l => l.Tax)));
        writer.WriteElementString("R04G11", _Amount(lines.Sum(l => l.Basis) + tax));
        writer.WriteElementString("R03G11", _Amount(tax));
        foreach (var rate in Rates.Where(r => r.Tax != null && lines.Any(l => l.Rate == r.Code)))
        {
            writer.WriteElementString(rate.Tax, _Amount(lines.Where(l => l.Rate == rate.Code).Sum(l => l.Tax)));
        }
        foreach (var rate in Rates.Where(r => lines.Any(l => l.Rate == r.Code)))
        {
            writer.WriteElementString(rate.Basis, _Amount(lines.Where(l => l.Rate == rate.Code).Sum(l => l.Basis)));
        }

        // the table is written by columns, in the order of the schema
        _Column(writer, "RXXXXG3S", lines, l => string.IsNullOrWhiteSpace(l.Item.Name) ? l.Item.Description.Trim() : l.Item.Name.Trim());
        _Column(writer, "RXXXXG4", lines, l => InvoiceDescriptorFbrDiWriter.HsCode(l.Item));
        _Column(writer, "RXXXXG33", lines, l => InvoiceDescriptorFbrDiWriter.Characteristic(l.Item, DkppCode));
        _Column(writer, "RXXXXG4S", lines, l => UnitOf(l.Item).Name);
        _Column(writer, "RXXXXG105_2S", lines, l => UnitOf(l.Item).Code);
        _Column(writer, "RXXXXG5", lines, l => _Plain(l.Item.BilledQuantity));
        _Column(writer, "RXXXXG6", lines, l => _Plain(l.Price));
        _Column(writer, "RXXXXG008", lines, l => l.Rate);
        _Column(writer, "RXXXXG009", lines, l => l.Rate == "903" ? InvoiceDescriptorFbrDiWriter.Characteristic(l.Item, BenefitCode) ?? NoBenefitCode : null);
        _Column(writer, "RXXXXG010", lines, l => _Amount(l.Basis));
        _Column(writer, "RXXXXG11_10", lines, l => _Plain(l.Tax));
    } // !_WriteInvoice()


    /// <summary>
    /// Section A and table of a correction: the differences, negative for a credit note.
    /// A price change (reason 101) gives the change of the price and the quantity it applies to, any other reason the change of the quantity at the price.
    /// </summary>
    private static void _WriteCorrection(XmlWriter writer, List<Line> lines, decimal sign)
    {
        var tax = Rates.Where(r => r.Tax != null).Sum(r => _Round(lines.Where(l => l.Rate == r.Code).Sum(l => l.Tax)));
        writer.WriteElementString("R001G03", _Amount(sign * tax));
        foreach (var (code, element) in new[] { ("20", "R02G9"), ("7", "R02G111"), ("14", "R03G14") }.Where(r => lines.Any(l => l.Rate == r.Item1)))
        {
            writer.WriteElementString(element, _Amount(sign * lines.Where(l => l.Rate == code).Sum(l => l.Tax)));
        }
        foreach (var (code, element) in CorrectionBases.Where(r => lines.Any(l => l.Rate == r.Code)))
        {
            writer.WriteElementString(element, _Amount(sign * lines.Where(l => l.Rate == code).Sum(l => l.Basis)));
        }

        var index = lines.Select((line, i) => (line, i)).ToDictionary(p => p.line, p => p.i + 1);
        _Column(writer, "RXXXXG001", lines, l => CorrectedRow(l.Item, index[l]));
        _Column(writer, "RXXXXG21", lines, l => ReasonCodeOf(l.Item, sign));
        _Column(writer, "RXXXXG22", lines, l => index[l].ToString(CultureInfo.InvariantCulture));
        _Column(writer, "RXXXXG3S", lines, l => string.IsNullOrWhiteSpace(l.Item.Name) ? l.Item.Description.Trim() : l.Item.Name.Trim());
        _Column(writer, "RXXXXG4", lines, l => InvoiceDescriptorFbrDiWriter.HsCode(l.Item));
        _Column(writer, "RXXXXG33", lines, l => InvoiceDescriptorFbrDiWriter.Characteristic(l.Item, DkppCode));
        _Column(writer, "RXXXXG4S", lines, l => UnitOf(l.Item).Name);
        _Column(writer, "RXXXXG105_2S", lines, l => UnitOf(l.Item).Code);
        _Column(writer, "RXXXXG5", lines, l => ReasonCodeOf(l.Item, sign) == PriceChange ? null : _Plain(sign * l.Item.BilledQuantity));
        _Column(writer, "RXXXXG6", lines, l => ReasonCodeOf(l.Item, sign) == PriceChange ? null : _Plain(l.Price));
        _Column(writer, "RXXXXG7", lines, l => ReasonCodeOf(l.Item, sign) == PriceChange ? _Plain(sign * l.Price) : null);
        _Column(writer, "RXXXXG8", lines, l => ReasonCodeOf(l.Item, sign) == PriceChange ? _Plain(l.Item.BilledQuantity) : null);
        _Column(writer, "RXXXXG008", lines, l => l.Rate);
        _Column(writer, "RXXXXG009", lines, l => l.Rate == "903" ? InvoiceDescriptorFbrDiWriter.Characteristic(l.Item, BenefitCode) ?? NoBenefitCode : null);
        _Column(writer, "RXXXXG010", lines, l => _Amount(sign * l.Basis));
        _Column(writer, "RXXXXG11_10", lines, l => _Plain(sign * l.Tax));
    } // !_WriteCorrection()


    internal static bool IsCorrection(InvoiceDescriptor d) => d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote;


    /// <summary>
    /// The row of the corrected tax invoice: the line id of the invoice referenced by the line, else the position of the line
    /// </summary>
    internal static string CorrectedRow(TradeLineItem item, int position)
    {
        var row = item.InvoiceReferencedDocuments.Select(r => r.LineID?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
        return (row != null) && Regex.IsMatch(row, "^[1-9][0-9]{0,6}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? row : position.ToString(CultureInfo.InvariantCulture);
    } // !CorrectedRow()


    /// <summary>
    /// The reason of the correction of a line: the product characteristic reasonCode, else 103 (return) for a decrease and 102 (change of quantity) for an increase
    /// </summary>
    internal static string ReasonCodeOf(TradeLineItem item, decimal sign)
    {
        var code = InvoiceDescriptorFbrDiWriter.Characteristic(item, ReasonCode);
        return code ?? (sign < 0m ? ReturnReason : QuantityReason);
    } // !ReasonCodeOf()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor, new PnUaSettings { TaxOfficeCode = "2650", SignerTaxNumber = "1234567890", SignerName = "-" });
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


    private static string _Check(InvoiceDescriptor d, PnUaSettings settings)
    {
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"The Ukrainian tax invoice (J1201016) is an invoice and its correction (J1201216) a credit or debit note, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A tax invoice requires its date (InvoiceDate).";
        }
        if (d.Currency != CurrencyCodes.UAH)
        {
            return "A tax invoice is drawn up in hryvnias (UAH).";
        }
        if (NumberOf(d.InvoiceNo).Number == null)
        {
            return "The number of a tax invoice is its sequence of up to seven digits, optionally with a special code /2 to /7 (e.g. 123 or 123/7).";
        }
        if (!Regex.IsMatch(settings.TaxOfficeCode?.Trim() ?? string.Empty, "^((2[0-8][0-9]{2})|(1[0-9]{3})|([1-9][0-9]{2}))$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The tax office of the seller (PnUaSettings.TaxOfficeCode, e.g. 2650) is required.";
        }
        if (!Regex.IsMatch(settings.SignerTaxNumber?.Trim() ?? string.Empty, "^([0-9]{10}|[0-9]{9}|[А-ЯІЄЇҐ]{2}[0-9]{6})$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || (string.IsNullOrWhiteSpace(settings.SignerName) && string.IsNullOrWhiteSpace(d.SellerContact?.Name)))
        {
            return "The person who draws up the tax invoice needs a name (PnUaSettings.SignerName or SellerContact.Name) and a tax number (PnUaSettings.SignerTaxNumber, ten digits).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || (VatNumber(d.SellerTaxRegistration) == null) || (LegalId(d.Seller) == null))
        {
            return "The seller needs its name, its VAT payer number (tax registration VA, twelve digits) and its EDRPOU code or tax number (SpecifiedLegalOrganization.ID).";
        }
        var reason = ReasonOf(d);
        if ((reason != "02") && string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The tax invoice needs the name of the buyer.";
        }
        var items = InvoiceDescriptorDteSvWriter.Items(d);
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "A tax invoice requires at least one line, every line with a positive quantity and a price.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a description.";
        }
        if (items.Any(l => RateOf(l) == null))
        {
            return "The VAT of a line is 20 %, 14 % or 7 % (category S or AA), 0 % (Z, or G for an export) or exempt (E).";
        }
        if (items.Any(l => RateOf(l) == "901") && items.Any(l => RateOf(l) != "901"))
        {
            return "An export (category G) is written in a tax invoice of its own.";
        }
        if (items.Any(l => UnitOf(l).Code == null))
        {
            return "The unit of every line is a unit with a KSPOVO code; for other units give the product characteristics KSPOVO (four digits) and unitName.";
        }
        if (items.Any(l => InvoiceDescriptorFbrDiWriter.HsCode(l) is { } hs && !Regex.IsMatch(hs, "^([0-9]{10}|[0-9]{8}|[0-9]{6}|[0-9]{4}|00[0-9]{3}|0)$", RegexOptions.None, TimeSpan.FromSeconds(1))))
        {
            return "The UKTZED code of a line (HS classification) has 4, 6, 8 or 10 digits.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator && a.ActualAmount != 0m)))
        {
            return "The tax invoice has no charges on the lines; add them to the price.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "The tax invoice has no document level allowances or charges; give discounts on the lines.";
        }
        if (Lines(d).Any(l => l.Basis < 0m))
        {
            return "The amount of a line must not be negative.";
        }
        if (IsCorrection(d))
        {
            var corrected = InvoiceDescriptorDteSvWriter.Reference(d);
            if ((corrected == null) || !corrected.IssueDateTime.HasValue || (NumberOf(corrected.ID).Number == null))
            {
                return "A correction needs the tax invoice it corrects (AddInvoiceReferencedDocument with its number, e.g. 125 or 125/7, and date).";
            }
            if (items.Any(l => !Regex.IsMatch(ReasonCodeOf(l, 1m), "^[1-9][0-9]{0,2}$", RegexOptions.None, TimeSpan.FromSeconds(1))))
            {
                return "The reason of the correction of a line (product characteristic reasonCode) is a code such as 101 (price), 102 (quantity) or 103 (return).";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The number of the tax invoice and its special code (HNUM1), e.g. 123/7
    /// </summary>
    internal static (string Number, string Special) NumberOf(string invoiceNo)
    {
        var match = Regex.Match(invoiceNo?.Trim() ?? string.Empty, "^0*([1-9][0-9]{0,6})(/([2-7]))?$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? (match.Groups[1].Value, match.Groups[3].Success ? match.Groups[3].Value : null) : (null, null);
    } // !NumberOf()


    /// <summary>
    /// The reason why the tax invoice is not given to the buyer: 07 export, 02 a buyer that is not a VAT payer, else none
    /// </summary>
    internal static string ReasonOf(InvoiceDescriptor d)
    {
        if (InvoiceDescriptorDteSvWriter.Items(d).Any(l => RateOf(l) == "901"))
        {
            return "07";
        }
        return VatNumber(d.BuyerTaxRegistration) == null ? "02" : null;
    } // !ReasonOf()


    /// <summary>
    /// The VAT payer number (IPN, tax registration VA): twelve digits
    /// </summary>
    internal static string VatNumber(IEnumerable<TaxRegistration> registrations)
    {
        var no = (registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.VA).Select(r => r.No?.Replace(" ", string.Empty)).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        if (no != null && no.StartsWith("UA", StringComparison.OrdinalIgnoreCase))
        {
            no = no.Substring(2);
        }
        return (no != null) && Regex.IsMatch(no, "^[0-9]{12}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (no != NonPayerNumber) && (no != ExportNumber) ? no : null;
    } // !VatNumber()


    /// <summary>
    /// The EDRPOU code, tax number or passport of a party (SpecifiedLegalOrganization.ID)
    /// </summary>
    internal static string LegalId(Party party)
    {
        var id = party?.SpecifiedLegalOrganization?.ID?.ID?.Replace(" ", string.Empty);
        return (id != null) && Regex.IsMatch(id, "^([0-9]{5,10}|[А-ЯІЄЇҐ]{2}[0-9]{6})$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? id : null;
    } // !LegalId()


    /// <summary>
    /// The kind of a party identifier: 1 EDRPOU, 2 tax number of a person (DRFO), 3 registration number of the tax office, 4 passport
    /// </summary>
    internal static string IdKind(string id) => id.Length switch
    {
        8 => "1",
        10 => "2",
        _ => char.IsDigit(id[0]) && id.Length != 9 ? "3" : "4"
    };


    /// <summary>
    /// The code of the rate (graph 8): 20, 14 or 7, 901 export at 0 %, 902 0 % in Ukraine, 903 exempt
    /// </summary>
    internal static string RateOf(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S or TaxCategoryCodes.AA when item.TaxPercent is 20m or 14m or 7m => ((int)item.TaxPercent).ToString(CultureInfo.InvariantCulture),
        TaxCategoryCodes.G => "901",
        TaxCategoryCodes.Z => "902",
        TaxCategoryCodes.E => "903",
        _ => null
    };


    internal static (string Code, string Name) UnitOf(TradeLineItem item)
    {
        var code = InvoiceDescriptorFbrDiWriter.Characteristic(item, UnitCode);
        if ((code != null) && Regex.IsMatch(code, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return (code, InvoiceDescriptorFbrDiWriter.Characteristic(item, UnitName) ?? Units.Where(u => u.Code == code).Select(u => u.Name).FirstOrDefault());
        }
        var unit = item.UnitCode ?? QuantityCodes.H87;
        return Units.Where(u => u.Unit == unit).Select(u => (u.Code, u.Name)).FirstOrDefault();
    } // !UnitOf()


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        foreach (var item in InvoiceDescriptorDteSvWriter.Items(d))
        {
            var rate = RateOf(item);
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var price = Math.Round(item.NetUnitPrice / basis, 12, MidpointRounding.AwayFromZero);
            var amount = _Round(item.BilledQuantity * price) - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var percent = rate is "20" or "14" or "7" ? item.TaxPercent : 0m;
            lines.Add(new Line { Item = item, Rate = rate, Price = price, Basis = amount, Tax = Math.Round(amount * percent / 100m, 6, MidpointRounding.AwayFromZero) });
        }
        return lines;
    } // !Lines()


    private static void _Column(XmlWriter writer, string name, List<Line> lines, Func<Line, string> value)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var text = value(lines[i]);
            if (!string.IsNullOrEmpty(text))
            {
                writer.WriteStartElement(name);
                writer.WriteAttributeString("ROWNUM", (i + 1).ToString(CultureInfo.InvariantCulture));
                writer.WriteString(text);
                writer.WriteEndElement();
            }
        }
    } // !_Column()


    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);


    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);


    /// <summary>
    /// A number without trailing zeros (up to twelve decimals)
    /// </summary>
    private static string _Plain(decimal value) => value.ToString("0.############", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorPnUaWriter
