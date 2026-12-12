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
/// Writes the electronic document (DE, SIFEN version 150) of the Subsecretaría de Estado de Tributación (SET, now DNIT) of Paraguay:
/// factura electrónica, nota de crédito and nota de débito, without the signature and the QR code
/// </summary>
internal class InvoiceDescriptorSifenWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://ekuatia.set.gov.py/sifen/xsd";
#pragma warning restore S5332

    internal static readonly string[] Departments =
    [
        "CAPITAL", "CONCEPCION", "SAN PEDRO", "CORDILLERA", "GUAIRA", "CAAGUAZU", "CAAZAPA", "ITAPUA", "MISIONES", "PARAGUARI",
        "ALTO PARANA", "CENTRAL", "NEEMBUCU", "AMAMBAY", "PTE. HAYES", "BOQUERON", "ALTO PARAGUAY", "CANINDEYU", "CHACO", "NUEVA ASUNCION"
    ];

    internal static readonly (QuantityCodes Code, string Number, string Name)[] Units =
    [
        (QuantityCodes.C62, "77", "UNI"), (QuantityCodes.KGM, "83", "kg"), (QuantityCodes.GRM, "86", "g"), (QuantityCodes.LTR, "89", "LT"),
        (QuantityCodes.MLT, "88", "ML"), (QuantityCodes.MTR, "87", "m"), (QuantityCodes.MTK, "109", "M2"), (QuantityCodes.MTQ, "110", "M3"),
        (QuantityCodes.CMT, "91", "CM"), (QuantityCodes.KMT, "625", "Km"), (QuantityCodes.TNE, "99", "TN"), (QuantityCodes.HUR, "100", "Hs"),
        (QuantityCodes.MIN, "101", "Mi"), (QuantityCodes.SEC, "666", "Se"), (QuantityCodes.DAY, "102", "Di"), (QuantityCodes.MON, "98", "ME"),
        (QuantityCodes.ANN, "97", "AA"), (QuantityCodes.DZN, "113", "DOC"), (QuantityCodes.GLL, "114", "GLL")
    ];

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts including VAT
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Rate;
        public string Affectation;
        public decimal UnitPrice;
        public decimal Gross;
        public decimal UnitDiscount;
        public decimal Total;
        public decimal Taxable;
        public decimal Vat;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.SifenParaguay)
        {
            throw new UnsupportedException($"The SIFEN writer only writes format {ZUGFeRDFormats.SifenParaguay}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var lines = Lines(d);
        var decimals = _Decimals(d);
        var number = Number(d.InvoiceNo);
        var (ruc, check) = Ruc(d.SellerTaxRegistration);
        var cdc = Cdc(d);
        var currency = d.Currency.EnumToString();

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("rDE", Ns);
            _Element("dVerFor", "150");
            _Writer.WriteStartElement("DE", Ns);
            _Writer.WriteAttributeString("Id", cdc);
            _Element("dDVId", cdc.Substring(43));
            _Element("dFecFirma", _DateTime(d.InvoiceDate.Value));
            _Element("dSisFact", "1");

            _Writer.WriteStartElement("gOpeDE", Ns);
            _Element("iTipEmi", "1");
            _Element("dDesTipEmi", "Normal");
            _Element("dCodSeg", cdc.Substring(34, 9));
            _Writer.WriteEndElement(); // !gOpeDE

            _Writer.WriteStartElement("gTimb", Ns);
            _Element("iTiDE", type);
            _Element("dDesTiDE", type switch { "5" => "Nota de crédito electrónica", "6" => "Nota de débito electrónica", _ => "Factura electrónica" });
            _Element("dNumTim", d.NumberingAuthorization.ID.Trim());
            _Element("dEst", number.Establishment);
            _Element("dPunExp", number.Point);
            _Element("dNumDoc", number.Number);
            _Element("dFeIniT", d.NumberingAuthorization.StartDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            _Writer.WriteEndElement(); // !gTimb

            _Writer.WriteStartElement("gDatGralOpe", Ns);
            _Element("dFeEmiDE", _DateTime(d.InvoiceDate.Value));
            _Writer.WriteStartElement("gOpeCom", Ns);
            if (type == "1")
            {
                var kind = lines.All(l => _IsService(l.Item.UnitCode)) ? 2 : (lines.Any(l => _IsService(l.Item.UnitCode)) ? 3 : 1);
                _Element("iTipTra", kind.ToString(CultureInfo.InvariantCulture));
                _Element("dDesTipTra", kind switch { 2 => "Prestación de servicios", 3 => "Mixto (Venta de mercadería y servicios)", _ => "Venta de mercadería" });
            }
            _Element("iTImp", "1");
            _Element("dDesTImp", "IVA");
            _Element("cMoneOpe", currency);
            _Element("dDesMoneOpe", CurrencyName(d.Currency));
            if (d.Currency != CurrencyCodes.PYG)
            {
                _Element("dCondTiCam", "1");
                _Element("dTiCam", d.TaxExchangeRate.Value.ToString("0.####", CultureInfo.InvariantCulture));
            }
            _Writer.WriteEndElement(); // !gOpeCom

            _Writer.WriteStartElement("gEmis", Ns);
            _Element("dRucEm", ruc);
            _Element("dDVEmi", check);
            _Element("iTipCont", _ContributorType(ruc));
            _Element("dNomEmi", _Cut(d.Seller.Name, 255));
            _Element("dNomFanEmi", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName, 255));
            _WriteAddress(d.Seller, "dDirEmi", "dNumCas", "cDepEmi", "dDesDepEmi", "cCiuEmi", "dDesCiuEmi");
            _Element("dTelEmi", d.SellerContact.PhoneNo.Trim());
            _Element("dEmailE", d.SellerContact.EmailAddress.Trim());
            _Element("dDenSuc", _Cut(d.Seller.BranchID, 30));
            foreach (var activity in d.SellerActivityCode.Split(',').Select(a => a.Trim()).Where(a => a.Length > 0).Take(9))
            {
                _Writer.WriteStartElement("gActEco", Ns);
                _Element("cActEco", activity);
                _Element("dDesActEco", _Cut(d.Seller.Description, 300));
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !gEmis

            _WriteReceiver(d);
            _Writer.WriteEndElement(); // !gDatGralOpe

            _Writer.WriteStartElement("gDtipDE", Ns);
            if (type == "1")
            {
                _Writer.WriteStartElement("gCamFE", Ns);
                _Element("iIndPres", "1");
                _Element("dDesIndPres", "Operación presencial");
                _Writer.WriteEndElement(); // !gCamFE
            }
            else
            {
                var reason = Reason(d);
                _Writer.WriteStartElement("gCamNCDE", Ns);
                _Element("iMotEmi", reason.Code);
                _Element("dDesMotEmi", reason.Text);
                _Writer.WriteEndElement(); // !gCamNCDE
            }
            if (type == "1")
            {
                _WriteCondition(d, lines);
            }
            foreach (var line in lines)
            {
                _WriteLine(line, decimals);
            }
            _Writer.WriteEndElement(); // !gDtipDE

            _WriteTotals(d, lines, decimals);

            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("gCamGen", Ns);
                _Element("dOrdCompra", _Cut(d.OrderNo, 15));
                _Writer.WriteEndElement(); // !gCamGen
            }
            if (type != "1")
            {
                _Writer.WriteStartElement("gCamDEAsoc", Ns);
                _Element("iTipDocAso", "1");
                _Element("dDesTipDocAso", "Electrónico");
                _Element("dCdCDERef", Reference(d));
                _Writer.WriteEndElement(); // !gCamDEAsoc
            }

            _Writer.WriteEndElement(); // !DE
            _Writer.WriteEndElement(); // !rDE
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"The SIFEN writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A DE needs its date.";
        }
        if (Number(d.InvoiceNo).Number == null)
        {
            return "The invoice number is establishment, point of issue and number: 001-001-0000001.";
        }
        if (!Regex.IsMatch(d.NumberingAuthorization?.ID?.Trim() ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || !d.NumberingAuthorization.StartDate.HasValue)
        {
            return "The timbrado is needed: NumberingAuthorization with its 8 digit number (ID) and the start of its validity (StartDate).";
        }
        if ((Ruc(d.SellerTaxRegistration).Number == null) || ((d.Seller?.Name?.Trim().Length ?? 0) < 4))
        {
            return "The issuer needs its RUC (number and check digit, 80069563-1; tax registration FC or VA) and its name.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller.Street) || (Department(d.Seller.CountrySubdivisionName) == 0)
            || !Regex.IsMatch(d.Seller.AddressLine3?.Trim() ?? string.Empty, "^[1-9][0-9]{0,4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || string.IsNullOrWhiteSpace(d.Seller.City))
        {
            return "The issuer needs its address with department (CountrySubdivisionName, code 1 to 20 or name), city (City) and the city code of the SET (AddressLine3).";
        }
        if (!Regex.IsMatch(d.SellerContact?.PhoneNo?.Trim() ?? string.Empty, "^.{6,15}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || string.IsNullOrWhiteSpace(d.SellerContact?.EmailAddress))
        {
            return "The issuer needs its phone number (6 to 15 characters) and e-mail address (SellerContact).";
        }
        if (string.IsNullOrWhiteSpace(d.SellerActivityCode) || string.IsNullOrWhiteSpace(d.Seller.Description))
        {
            return "The issuer needs its economic activity: its code (SellerActivityCode) and description (Seller.Description).";
        }
        if ((d.Currency != CurrencyCodes.PYG) && !(d.TaxExchangeRate > 0m))
        {
            return "A DE in another currency than guaraníes (PYG) needs the exchange rate (TaxExchangeRate, guaraníes per unit).";
        }
        if (_IsForeign(d) && (InvoiceDescriptorFacturaeWriter.Alpha3(d.Buyer.Country) == null))
        {
            return "The country of a foreign buyer is not known.";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > 999))
        {
            return "A DE has 1 to 999 lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a description, a positive quantity and a price; notes are written with positive amounts.";
        }
        if (items.Any(l => _Affectation(l) == null))
        {
            return "The IVA of a line is 10 % or 5 % (category S), exonerated (Z at 0 %) or exempt (E at 0 %).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)) || d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "A DE has only line discounts: add charges as lines and spread document allowances over the lines.";
        }
        if (Lines(d).Any(l => l.Total < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        if (d.RoundingAmount is > 0m or <= -10000m)
        {
            return "The rounding of the total (RoundingAmount) reduces it by less than 10000.";
        }
        if ((d.Type != InvoiceType.Invoice) && (Reference(d) == null))
        {
            return "A credit or debit note refers to the electronic document it modifies (AddInvoiceReferencedDocument with its CDC of 44 digits).";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The rounding that reduces the total (dRedon): the negative RoundingAmount
    /// </summary>
    internal static decimal Rounding(InvoiceDescriptor d) => d.RoundingAmount is < 0m ? -d.RoundingAmount.Value : 0m;


    internal static string TypeOf(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "5",
        InvoiceType.DebitNote => "6",
        _ => "1"
    };


    /// <summary>
    /// The number: establishment, point of issue and number (001-001-0000001)
    /// </summary>
    internal static (string Establishment, string Point, string Number) Number(string invoiceNo)
    {
        var match = Regex.Match(invoiceNo?.Trim() ?? string.Empty, "^([0-9]{3})-([0-9]{3})-([0-9]{1,7})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success || (match.Groups[1].Value == "000") || (match.Groups[2].Value == "000") || (match.Groups[3].Value.TrimStart('0').Length == 0))
        {
            return (null, null, null);
        }
        return (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value.PadLeft(7, '0'));
    } // !Number()


    /// <summary>
    /// The RUC and its check digit: given as 80069563-1, or the number alone, whose check digit is calculated
    /// </summary>
    internal static (string Number, string Check) Ruc(IEnumerable<TaxRegistration> registrations)
    {
        foreach (var registration in (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA))
        {
            var match = Regex.Match(Regex.Replace(registration.No ?? string.Empty, @"^PY|[\s.]", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)),
                "^([1-9][0-9]{2,7})(?:-([0-9]))?$", RegexOptions.None, TimeSpan.FromSeconds(1));
            if (match.Success)
            {
                return (match.Groups[1].Value, match.Groups[2].Success ? match.Groups[2].Value : CheckDigit(match.Groups[1].Value));
            }
        }
        return (null, null);
    } // !Ruc()


    /// <summary>
    /// The check digit (modulus 11, weights 2 to 11 from the right) of the RUC and the CDC
    /// </summary>
    internal static string CheckDigit(string digits)
    {
        var total = 0;
        var weight = 2;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            total += (digits[i] - '0') * weight;
            weight = weight == 11 ? 2 : weight + 1;
        }
        var rest = total % 11;
        return (rest > 1 ? 11 - rest : 0).ToString(CultureInfo.InvariantCulture);
    } // !CheckDigit()


    /// <summary>
    /// The control code (CDC) of 44 digits: type, RUC, check digit, establishment, point, number, contributor type, date, type of issue,
    /// security code and check digit. The security code is that of the CDC in UniversallyUniqueIdentifier, else drawn at random.
    /// </summary>
    internal static string Cdc(InvoiceDescriptor d)
    {
        var (ruc, check) = Ruc(d.SellerTaxRegistration);
        var number = Number(d.InvoiceNo);
        var given = d.UniversallyUniqueIdentifier?.Trim() ?? string.Empty;
        var code = Regex.IsMatch(given, "^[0-9]{44}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (given.Substring(34, 9) != "000000000") ? given.Substring(34, 9) : _RandomCode();
        var cdc = TypeOf(d).PadLeft(2, '0') + ruc.PadLeft(8, '0') + check + number.Establishment + number.Point + number.Number + _ContributorType(ruc)
            + d.InvoiceDate.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "1" + code;
        return cdc + CheckDigit(cdc);
    } // !Cdc()


    private static string _RandomCode()
    {
        var bytes = new byte[4];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(bytes);
        }
        return ((BitConverter.ToUInt32(bytes, 0) % 999999999u) + 1u).ToString("000000000", CultureInfo.InvariantCulture);
    } // !_RandomCode()


    /// <summary>
    /// The contributor type: 2 (legal person) for a RUC from 80000000, else 1 (natural person)
    /// </summary>
    private static string _ContributorType(string ruc) => (ruc.Length == 8) && ruc.StartsWith("8", StringComparison.Ordinal) ? "2" : "1";


    /// <summary>
    /// The department code (1 to 20) of a code or name, 0 if unknown
    /// </summary>
    internal static int Department(string value)
    {
        var text = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            return code is >= 1 and <= 20 ? code : 0;
        }
        var plain = new string([
            .. text.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        ]);
        return Array.IndexOf(Departments, plain) + 1;
    } // !Department()


    internal static string CurrencyName(CurrencyCodes currency) => currency switch
    {
        CurrencyCodes.PYG => "Guarani",
        CurrencyCodes.USD => "US Dollar",
        CurrencyCodes.EUR => "Euro",
        CurrencyCodes.BRL => "Brazilian Real",
        CurrencyCodes.ARS => "Argentine Peso",
        _ => currency.EnumToString()
    };


    /// <summary>
    /// The reason of a note: CreditNoteReasonCode 1 to 8 (1 return and price adjustment, 2 return, 3 discount, 4 bonus, 5 bad debt,
    /// 6 cost recovery, 7 expense recovery, 8 price adjustment), else 1 for a credit note and 8 for a debit note
    /// </summary>
    internal static (string Code, string Text) Reason(InvoiceDescriptor d)
    {
        string[] texts = ["Devolución y Ajuste de precios", "Devolución", "Descuento", "Bonificación", "Crédito incobrable", "Recupero de costo", "Recupero de gasto", "Ajuste de precio"];
        var code = Regex.IsMatch(d.CreditNoteReasonCode?.Trim() ?? string.Empty, "^[1-8]$", RegexOptions.None, TimeSpan.FromSeconds(1))
            ? int.Parse(d.CreditNoteReasonCode.Trim(), CultureInfo.InvariantCulture) : (d.Type == InvoiceType.DebitNote ? 8 : 1);
        return (code.ToString(CultureInfo.InvariantCulture), texts[code - 1]);
    } // !Reason()


    /// <summary>
    /// The CDC of the modified electronic document
    /// </summary>
    internal static string Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments()
        .Select(r => r.ID?.Trim())
        .FirstOrDefault(r => Regex.IsMatch(r ?? string.Empty, "^[0-9]{44}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private static bool _IsForeign(InvoiceDescriptor d) => (d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.PY);


    private static bool _IsService(QuantityCodes? code) => code is QuantityCodes.HUR or QuantityCodes.E48 or QuantityCodes.ACT or QuantityCodes.DAY or QuantityCodes.MON or QuantityCodes.MIN;


    /// <summary>
    /// The IVA affectation: 1 taxed (10 % or 5 %), 2 exonerated, 3 exempt; null if not supported
    /// </summary>
    private static string _Affectation(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent is 10m or 5m => "1",
        TaxCategoryCodes.Z when item.TaxPercent == 0m => "2",
        TaxCategoryCodes.E when item.TaxPercent == 0m => "3",
        _ => null
    };


    /// <summary>
    /// Decimals of the amounts: none for guaraníes, else two
    /// </summary>
    private static int _Decimals(InvoiceDescriptor d) => d.Currency == CurrencyCodes.PYG ? 0 : 2;


    /// <summary>
    /// The lines with their prices including IVA: the net prices multiplied by 1.10 or 1.05
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var decimals = _Decimals(d);
        var lines = new List<Line>();
        foreach (var item in _Items(d))
        {
            var affectation = _Affectation(item) ?? "3";
            var rate = affectation == "1" ? item.TaxPercent : 0m;
            var factor = 1m + (rate / 100m);
            var price = Math.Round(item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m) * factor, decimals == 0 ? 0 : 4, MidpointRounding.AwayFromZero);
            var discount = Math.Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount) * factor, decimals, MidpointRounding.AwayFromZero);
            var unitDiscount = Math.Round(discount / item.BilledQuantity, 8, MidpointRounding.AwayFromZero);
            var gross = Math.Round(price * item.BilledQuantity, decimals, MidpointRounding.AwayFromZero);
            var total = Math.Round((price - unitDiscount) * item.BilledQuantity, decimals, MidpointRounding.AwayFromZero);
            var taxable = affectation == "1" ? Math.Round(total / factor, decimals, MidpointRounding.AwayFromZero) : 0m;
            lines.Add(new Line
            {
                Item = item,
                Rate = rate,
                Affectation = affectation,
                UnitPrice = price,
                Gross = gross,
                UnitDiscount = unitDiscount,
                Total = total,
                Taxable = taxable,
                Vat = affectation == "1" ? total - taxable : 0m
            });
        }
        return lines;
    } // !Lines()


    private void _WriteAddress(Party party, string street, string house, string department, string departmentName, string city, string cityName)
    {
        var match = Regex.Match(party.Street.Trim(), @"\s([0-9]{1,6})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        _Element(street, _Cut(string.Join(" ", new[] { party.Street, party.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())), 255));
        _Element(house, match.Success ? match.Groups[1].Value : "0");
        var code = Department(party.CountrySubdivisionName);
        if ((code > 0) && Regex.IsMatch(party.AddressLine3?.Trim() ?? string.Empty, "^[1-9][0-9]{0,4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && !string.IsNullOrWhiteSpace(party.City))
        {
            _Element(department, code.ToString(CultureInfo.InvariantCulture));
            _Element(departmentName, Departments[code - 1]);
            _Element(city, party.AddressLine3.Trim());
            _Element(cityName, _Cut(party.City, 30));
        }
    } // !_WriteAddress()


    private void _WriteReceiver(InvoiceDescriptor d)
    {
        var (ruc, check) = _IsForeign(d) ? (null, null) : Ruc(d.BuyerTaxRegistration);
        var foreign = _IsForeign(d);
        var cedula = Regex.Replace(d.Buyer?.ID?.SchemeID == null ? d.Buyer?.ID?.ID ?? string.Empty : string.Empty, @"[\s.]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        var foreignId = foreign ? Regex.Replace((d.BuyerTaxRegistration ?? []).Select(r => r.No).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)) ?? d.Buyer.ID?.ID ?? string.Empty,
            "[^0-9A-Za-z-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)) : string.Empty;
        var named = (d.Buyer?.Name?.Trim().Length ?? 0) >= 4;

        _Writer.WriteStartElement("gDatRec", Ns);
        _Element("iNatRec", ruc != null ? "1" : "2");
        _Element("iTiOpe", foreign ? "4" : (ruc != null ? "1" : "2"));
        _Element("cPaisRec", foreign ? InvoiceDescriptorFacturaeWriter.Alpha3(d.Buyer.Country) : "PRY");
        _Element("dDesPaisRe", foreign ? _CountryName(d.Buyer.Country.Value) : "Paraguay");
        if (ruc != null)
        {
            _Element("iTiContRec", _ContributorType(ruc));
            _Element("dRucRec", ruc);
            _Element("dDVRec", check);
        }
        else if (foreign && (foreignId.Length > 0))
        {
            _Element("iTipIDRec", "3");
            _Element("dDTipIDRec", "Cédula extranjera");
            _Element("dNumIDRec", _Cut(foreignId, 20));
        }
        else if (!foreign && Regex.IsMatch(cedula, "^[0-9]{1,20}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && named)
        {
            _Element("iTipIDRec", "1");
            _Element("dDTipIDRec", "Cédula paraguaya");
            _Element("dNumIDRec", cedula);
        }
        else
        {
            _Element("iTipIDRec", "5");
            _Element("dDTipIDRec", "Innominado");
            _Element("dNumIDRec", "0");
        }
        var anonymous = (ruc == null) && !(foreign && (foreignId.Length > 0)) && !(Regex.IsMatch(cedula, "^[0-9]{1,20}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && named);
        _Element("dNomRec", anonymous || !named ? "Sin Nombre" : _Cut(d.Buyer.Name, 255));
        if (!anonymous && !string.IsNullOrWhiteSpace(d.Buyer?.Street))
        {
            _WriteAddress(d.Buyer, "dDirRec", "dNumCasRec", "cDepRec", "dDesDepRec", "cCiuRec", "dDesCiuRec");
        }
        if (!anonymous && Regex.IsMatch(d.BuyerContact?.PhoneNo?.Trim() ?? string.Empty, "^.{6,15}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            _Element("dTelRec", d.BuyerContact.PhoneNo.Trim());
        }
        if (!anonymous)
        {
            _Element("dEmailRec", _Cut(d.BuyerContact?.EmailAddress, 80));
        }
        _Writer.WriteEndElement(); // !gDatRec
    } // !_WriteReceiver()


    private static string _CountryName(CountryCodes country)
    {
        try
        {
            var name = new RegionInfo(country.EnumToString()).EnglishName;
            return name.Length >= 4 ? _Cut(name, 50) : "País " + InvoiceDescriptorFacturaeWriter.Alpha3(country);
        }
        catch (ArgumentException)
        {
            return "País " + InvoiceDescriptorFacturaeWriter.Alpha3(country);
        }
    } // !_CountryName()


    private void _WriteCondition(InvoiceDescriptor d, List<Line> lines)
    {
        var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue && (t.Value.Date > d.InvoiceDate.Value.Date));
        _Writer.WriteStartElement("gCamCond", Ns);
        _Element("iCondOpe", due.HasValue ? "2" : "1");
        _Element("dDCondOpe", due.HasValue ? "Crédito" : "Contado");
        if (due.HasValue)
        {
            _Writer.WriteStartElement("gPagCred", Ns);
            _Element("iCondCred", "1");
            _Element("dDCondCred", "Plazo");
            _Element("dPlazoCre", $"{(due.Value.Date - d.InvoiceDate.Value.Date).TotalDays.ToString(CultureInfo.InvariantCulture)} días");
            _Writer.WriteEndElement(); // !gPagCred
        }
        else
        {
            var (code, text) = PaymentType(d.PaymentMeans?.TypeCode);
            _Writer.WriteStartElement("gPaConEIni", Ns);
            _Element("iTiPago", code);
            _Element("dDesTiPag", text);
            _Element("dMonTiPag", _Amount(lines.Sum(l => l.Total) - Rounding(d), 4));
            _Element("cMoneTiPag", d.Currency.EnumToString());
            _Element("dDMoneTiPag", CurrencyName(d.Currency));
            if (d.Currency != CurrencyCodes.PYG)
            {
                _Element("dTiCamTiPag", d.TaxExchangeRate.Value.ToString("0.####", CultureInfo.InvariantCulture));
            }
            if (code is "3" or "4")
            {
                _Writer.WriteStartElement("gPagTarCD", Ns);
                _Element("iDenTarj", "99");
                _Element("dDesDenTarj", "Otro");
                _Element("iForProPa", "1");
                _Writer.WriteEndElement(); // !gPagTarCD
            }
            _Writer.WriteEndElement(); // !gPaConEIni
        }
        _Writer.WriteEndElement(); // !gCamCond
    } // !_WriteCondition()


    /// <summary>
    /// The payment type of a sale in cash: 1 cash (also without payment means), 3 credit card, 4 debit card, 5 transfer, 21 other electronic payment
    /// </summary>
    internal static (string Code, string Text) PaymentType(PaymentMeansTypeCodes? code) => code switch
    {
        null or PaymentMeansTypeCodes.InCash => ("1", "Efectivo"),
        PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.BankCard => ("3", "Tarjeta de crédito"),
        PaymentMeansTypeCodes.DebitCard => ("4", "Tarjeta de débito"),
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => ("5", "Transferencia"),
        _ => ("21", "Pago Electrónico")
    };


    private void _WriteLine(Line line, int decimals)
    {
        var item = line.Item;
        var unit = Units.FirstOrDefault(u => u.Code == item.UnitCode);
        if (unit.Number == null)
        {
            unit = Units[0];
        }
        _Writer.WriteStartElement("gCamItem", Ns);
        _Element("dCodInt", _Cut(string.IsNullOrWhiteSpace(item.SellerAssignedID) ? item.AssociatedDocument?.LineID ?? "1" : item.SellerAssignedID, 50));
        _Element("dDesProSer", _Cut(item.Name, 2000));
        _Element("cUniMed", unit.Number);
        _Element("dDesUniMed", unit.Name);
        _Element("dCantProSer", item.BilledQuantity.ToString("0.########", CultureInfo.InvariantCulture));
        _Element("dInfItem", _Cut(item.Description, 500));
        _Writer.WriteStartElement("gValorItem", Ns);
        _Element("dPUniProSer", _Amount(line.UnitPrice, 8));
        _Element("dTotBruOpeItem", _Amount(line.Gross, decimals));
        _Writer.WriteStartElement("gValorRestaItem", Ns);
        _Element("dDescItem", _Amount(line.UnitDiscount, 8));
        if (line.UnitDiscount != 0m)
        {
            _Element("dPorcDesIt", _Amount(line.UnitPrice == 0m ? 0m : Math.Round(line.UnitDiscount * 100m / line.UnitPrice, 8, MidpointRounding.AwayFromZero), 8));
        }
        _Element("dDescGloItem", "0");
        _Element("dTotOpeItem", _Amount(line.Total, decimals));
        _Writer.WriteEndElement(); // !gValorRestaItem
        _Writer.WriteEndElement(); // !gValorItem
        _Writer.WriteStartElement("gCamIVA", Ns);
        _Element("iAfecIVA", line.Affectation);
        _Element("dDesAfecIVA", line.Affectation switch { "1" => "Gravado IVA", "2" => "Exonerado (Art. 100 - Ley 6380/2019)", _ => "Exento" });
        _Element("dPropIVA", line.Affectation == "1" ? "100" : "0");
        _Element("dTasaIVA", line.Rate.ToString("0", CultureInfo.InvariantCulture));
        _Element("dBasGravIVA", _Amount(line.Taxable, decimals));
        _Element("dLiqIVAItem", _Amount(line.Vat, decimals));
        _Element("dBasExe", "0");
        _Writer.WriteEndElement(); // !gCamIVA
        _Writer.WriteEndElement(); // !gCamItem
    } // !_WriteLine()


    private void _WriteTotals(InvoiceDescriptor d, List<Line> lines, int decimals)
    {
        decimal sum(Func<Line, bool> filter, Func<Line, decimal> value) => lines.Where(filter).Sum(value);
        var total = lines.Sum(l => l.Total);
        var rounding = Rounding(d);
        var discount = Math.Round(lines.Sum(l => l.UnitDiscount * l.Item.BilledQuantity), decimals, MidpointRounding.AwayFromZero);
        _Writer.WriteStartElement("gTotSub", Ns);
        if (lines.Any(l => l.Affectation == "3"))
        {
            _Element("dSubExe", _Amount(sum(l => l.Affectation == "3", l => l.Total), decimals));
        }
        if (lines.Any(l => l.Affectation == "2"))
        {
            _Element("dSubExo", _Amount(sum(l => l.Affectation == "2", l => l.Total), decimals));
        }
        if (lines.Any(l => l.Rate == 5m))
        {
            _Element("dSub5", _Amount(sum(l => l.Rate == 5m, l => l.Total), decimals));
        }
        if (lines.Any(l => l.Rate == 10m))
        {
            _Element("dSub10", _Amount(sum(l => l.Rate == 10m, l => l.Total), decimals));
        }
        _Element("dTotOpe", _Amount(total, decimals));
        _Element("dTotDesc", _Amount(discount, decimals));
        _Element("dTotDescGlotem", "0");
        _Element("dTotAntItem", "0");
        _Element("dTotAnt", "0");
        _Element("dPorcDescTotal", "0");
        _Element("dDescTotal", _Amount(discount, decimals));
        _Element("dAnticipo", "0");
        _Element("dRedon", _Amount(rounding, 4));
        _Element("dTotGralOpe", _Amount(total - rounding, decimals));
        if (lines.Any(l => l.Rate == 5m))
        {
            _Element("dIVA5", _Amount(sum(l => l.Rate == 5m, l => l.Vat), decimals));
        }
        if (lines.Any(l => l.Rate == 10m))
        {
            _Element("dIVA10", _Amount(sum(l => l.Rate == 10m, l => l.Vat), decimals));
        }
        _Element("dTotIVA", _Amount(lines.Sum(l => l.Vat), decimals));
        if (lines.Any(l => l.Rate == 5m))
        {
            _Element("dBaseGrav5", _Amount(sum(l => l.Rate == 5m, l => l.Taxable), decimals));
        }
        if (lines.Any(l => l.Rate == 10m))
        {
            _Element("dBaseGrav10", _Amount(sum(l => l.Rate == 10m, l => l.Taxable), decimals));
        }
        _Element("dTBasGraIVA", _Amount(lines.Sum(l => l.Taxable), decimals));
        if (d.Currency != CurrencyCodes.PYG)
        {
            _Element("dTotalGs", _Amount(Math.Round((total - rounding) * d.TaxExchangeRate.Value, 0, MidpointRounding.AwayFromZero), 0));
        }
        _Writer.WriteEndElement(); // !gTotSub
    } // !_WriteTotals()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Amount(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0." + new string('#', Math.Max(decimals, 1)), CultureInfo.InvariantCulture);
    private static string _DateTime(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorSifenWriter
