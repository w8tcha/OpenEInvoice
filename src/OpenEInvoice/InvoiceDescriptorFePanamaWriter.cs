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
/// Writes the electronic invoice (factura electrónica, version 1.00) of the Dirección General de Ingresos (DGI) of Panama:
/// factura de operación interna, nota de crédito and nota de débito referring to an electronic invoice, without the signature and the QR code
/// </summary>
internal class InvoiceDescriptorFePanamaWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://dgi-fep.mef.gob.pa";
#pragma warning restore S5332

    internal static readonly (QuantityCodes Code, string Unit)[] Units =
    [
        (QuantityCodes.C62, "und"), (QuantityCodes.KGM, "kg"), (QuantityCodes.GRM, "g"), (QuantityCodes.LTR, "l"), (QuantityCodes.MLT, "ml"),
        (QuantityCodes.MTR, "m"), (QuantityCodes.MTK, "m2"), (QuantityCodes.MTQ, "m3"), (QuantityCodes.CMT, "cm"), (QuantityCodes.KMT, "km"),
        (QuantityCodes.LBR, "lb"), (QuantityCodes.ONZ, "oz"), (QuantityCodes.GLL, "gal"), (QuantityCodes.HUR, "Hora"), (QuantityCodes.MIN, "Min"),
        (QuantityCodes.SEC, "Seg"), (QuantityCodes.DAY, "Dia"), (QuantityCodes.WEE, "Semana"), (QuantityCodes.MON, "Mes"), (QuantityCodes.ANN, "Ano"),
        (QuantityCodes.DZN, "Docena"), (QuantityCodes.KWH, "kWh"), (QuantityCodes.XBX, "Caja"), (QuantityCodes.XPK, "Paquete")
    ];

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string RateCode;
        public decimal Price;
        public decimal UnitDiscount;
        public decimal Net;
        public decimal Vat;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.FePanama)
        {
            throw new UnsupportedException($"The Panamanian FE writer only writes format {ZUGFeRDFormats.FePanama}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var lines = Lines(d);
        var total = lines.Sum(l => l.Net + l.Vat);
        var cufe = Cufe(d);
        var number = Number(d.InvoiceNo);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("rFE", Ns);
            _Element("dVerForm", "1.00");
            _Element("dId", cufe);

            _Writer.WriteStartElement("gDGen", Ns);
            _Element("iAmb", d.TestEnvironment ? "2" : "1");
            _Element("iTpEmis", "01");
            _Element("iDoc", DocumentType(d));
            _Element("dNroDF", number.Number);
            _Element("dPtoFacDF", number.Point);
            _Element("dSeg", cufe.Substring(56, 9));
            _Element("dFechaEm", _DateTime(d.InvoiceDate.Value));
            _Element("iNatOp", "01");
            _Element("iTipoOp", "1");
            _Element("iDest", "1");
            _Element("iFormCAFE", "1");
            _Element("iEntCAFE", "1");
            _Element("dEnvFE", "1");
            _Element("iProGen", "1");
            _Element("iTipoTranVenta", "1");
            _Element("dInfEmFE", _Cut(string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n))), 5000));

            var seller = Ruc(d.SellerTaxRegistration);
            _Writer.WriteStartElement("gEmis", Ns);
            _WriteRuc("gRucEmi", seller);
            _Element("dNombEm", _Cut(d.Seller.Name, 200));
            _Element("dSucEm", Branch(d.Seller.BranchID));
            _Element("dCoordEm", d.Seller.Coordinates.Trim());
            _Element("dDirecEm", _Cut(d.Seller.Street, 100));
            _WriteLocation("gUbiEm", d.Seller);
            _Element("dTfnEm", Phone(d.SellerContact?.PhoneNo));
            _Element("dCorElectEmi", _Cut(d.SellerContact?.EmailAddress, 100));
            _Writer.WriteEndElement(); // !gEmis

            _WriteReceiver(d);

            if (d.Type != InvoiceType.Invoice)
            {
                var reference = Reference(d);
                _Writer.WriteStartElement("gDFRef", Ns);
                _WriteRuc("gRucEmDFRef", seller);
                _Element("dNombEmRef", _Cut(d.Seller.Name, 200));
                _Element("dFechaDFRef", _DateTime(reference.Date));
                _Writer.WriteStartElement("gDFRefNum", Ns);
                _Writer.WriteStartElement("gDFRefFE", Ns);
                _Element("dCUFERef", reference.Cufe);
                _Writer.WriteEndElement(); // !gDFRefFE
                _Writer.WriteEndElement(); // !gDFRefNum
                _Writer.WriteEndElement(); // !gDFRef
            }
            _Writer.WriteEndElement(); // !gDGen

            var no = 0;
            foreach (var line in lines)
            {
                _WriteLine(++no, line);
            }

            var due = Due(d);
            _Writer.WriteStartElement("gTot", Ns);
            _Element("dTotNeto", _Total(lines.Sum(l => l.Net)));
            _Element("dTotITBMS", _Total(lines.Sum(l => l.Vat)));
            _Element("dTotGravado", _Total(lines.Sum(l => l.Vat)));
            _Element("dVTot", _Total(total));
            _Element("dTotRec", _Total(total));
            _Element("iPzPag", due.HasValue ? "2" : "1");
            _Element("dNroItems", lines.Count.ToString(CultureInfo.InvariantCulture));
            _Element("dVTotItems", _Total(total));
            var (form, text) = PaymentForm(d, due.HasValue);
            _Writer.WriteStartElement("gFormaPago", Ns);
            _Element("iFormaPago", form);
            _Element("dFormaPagoDesc", text);
            _Element("dVlrCuota", _Total(total));
            _Writer.WriteEndElement(); // !gFormaPago
            if (due.HasValue)
            {
                _Writer.WriteStartElement("gPagPlazo", Ns);
                _Element("dSecItem", "1");
                _Element("dFecItPlazo", _DateTime(due.Value));
                _Element("dValItPlazo", _Total(total));
                _Writer.WriteEndElement(); // !gPagPlazo
            }
            _Writer.WriteEndElement(); // !gTot

            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("gPedComGl", Ns);
                _Element("dNroPed", _Cut(d.OrderNo, 12));
                _Writer.WriteEndElement(); // !gPedComGl
            }

            _Writer.WriteEndElement(); // !rFE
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
            return $"The Panamanian FE writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "An FE needs its date.";
        }
        if (Number(d.InvoiceNo).Number == null)
        {
            return "The invoice number is the number of up to 10 digits, optionally preceded by the point of invoicing: 001-0000000064.";
        }
        if ((Ruc(d.SellerTaxRegistration).Number == null) || ((d.Seller?.Name?.Trim().Length ?? 0) < 2))
        {
            return "The issuer needs its RUC with its two digit check digit (tax registration FC or VA, e.g. 155596713-2-2015 DV 59) and its name.";
        }
        if (Branch(d.Seller.BranchID) == null)
        {
            return "The branch code (Seller.BranchID) has four letters or digits, 0000 for the head office.";
        }
        if (!Regex.IsMatch(d.Seller.Coordinates?.Trim() ?? string.Empty, @"^[-+]?[0-9]{1,2}\.[0-9]{4,6},-[0-9]{2}\.[0-9]{4,6}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The issuer needs the coordinates of its branch (Seller.Coordinates, e.g. +8.9824,-79.5199).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller.Street) || !_HasLocation(d.Seller))
        {
            return "The issuer needs its address with the location code of the DGI (AddressLine3, province-district-corregimiento, e.g. 8-8-1), province (CountrySubdivisionName), district (City) and corregimiento (Street2, else the district).";
        }
        if (Phone(d.SellerContact?.PhoneNo) == null)
        {
            return "The issuer needs its phone number of 7 or 8 digits (SellerContact.PhoneNo).";
        }
        if (_ReceiverType(d) == "01" && (string.IsNullOrWhiteSpace(d.Buyer.Street) || !_HasLocation(d.Buyer)))
        {
            return "A receiver with RUC needs its address and location (AddressLine3, CountrySubdivisionName, City) like the issuer.";
        }
        if ((_ReceiverType(d) == "04") && string.IsNullOrWhiteSpace(_ForeignId(d)))
        {
            return "A foreign receiver needs its identification (tax registration or Buyer.ID).";
        }
        if (((d.BuyerTaxRegistration?.Count ?? 0) > 0) && (_ReceiverType(d) == "02") && !string.IsNullOrWhiteSpace(d.BuyerTaxRegistration[0].No))
        {
            return "The RUC of a Panamanian receiver needs its two digit check digit (e.g. 8-123-456 DV 12).";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > 1000))
        {
            return "An FE has 1 to 1000 lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || (l.Name?.Trim().Length ?? 0) < 2))
        {
            return "Every line needs a description, a positive quantity and a price; notes are written with positive amounts.";
        }
        if (items.Any(l => _RateCode(l) == null))
        {
            return "The ITBMS of a line is 7 %, 10 % or 15 % (category S) or exempt (E or Z at 0 %).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)) || d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "An FE has only line discounts: add charges as lines and spread document allowances over the lines.";
        }
        if (Lines(d).Any(l => l.Net < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        if (d.Type != InvoiceType.Invoice)
        {
            var reference = Reference(d);
            if ((reference.Cufe == null) || (reference.Date == DateTime.MinValue))
            {
                return "A credit or debit note refers to the electronic invoice it modifies (AddInvoiceReferencedDocument with its CUFE of 66 characters and its date).";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The document type: 01 invoice, 04 credit note and 05 debit note referring to an electronic invoice
    /// </summary>
    internal static string DocumentType(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "04",
        InvoiceType.DebitNote => "05",
        _ => "01"
    };


    /// <summary>
    /// Point of invoicing and number: 001-0000000064, or the number alone at point 001
    /// </summary>
    internal static (string Point, string Number) Number(string invoiceNo)
    {
        var match = Regex.Match(invoiceNo?.Trim() ?? string.Empty, "^(?:([0-9]{3})-)?([0-9]{1,10})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success || (match.Groups[2].Value.TrimStart('0').Length == 0) || (match.Groups[1].Value == "000"))
        {
            return (null, null);
        }
        return (match.Groups[1].Success ? match.Groups[1].Value : "001", match.Groups[2].Value.PadLeft(10, '0'));
    } // !Number()


    /// <summary>
    /// The RUC, its check digit (two digits, given after DV) and its type: 1 natural person (a cédula such as 8-123-456, or PE-, E-, N-, AV, NT, PI),
    /// else 2 legal person
    /// </summary>
    internal static (string Type, string Number, string Check) Ruc(IEnumerable<TaxRegistration> registrations)
    {
        foreach (var registration in (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA))
        {
            var match = Regex.Match(registration.No?.Trim().ToUpperInvariant() ?? string.Empty, @"^([0-9A-Z-]{5,20}?)\s*-?\s*DV\s*([0-9]{1,2})$", RegexOptions.None, TimeSpan.FromSeconds(1));
            if (match.Success)
            {
                var ruc = match.Groups[1].Value.Trim('-');
                var natural = Regex.IsMatch(ruc, "^([0-9]{1,2}|PE|E|N)-[0-9]+-[0-9]+$|^([0-9]{1,2})?-?(AV|NT|PI)-", RegexOptions.None, TimeSpan.FromSeconds(1));
                return (natural ? "1" : "2", ruc, match.Groups[2].Value.PadLeft(2, '0'));
            }
        }
        return (null, null, null);
    } // !Ruc()


    internal static string Branch(string branch)
    {
        var value = string.IsNullOrWhiteSpace(branch) ? "0000" : branch.Trim();
        if (Regex.IsMatch(value, "^[0-9]{1,4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            value = value.PadLeft(4, '0');
        }
        return Regex.IsMatch(value, "^[a-zA-Z0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? value : null;
    } // !Branch()


    /// <summary>
    /// The phone number as 123-4567 or 1234-5678
    /// </summary>
    internal static string Phone(string phone)
    {
        var digits = Regex.Replace(phone ?? string.Empty, @"^\+?507|[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        return digits.Length switch
        {
            7 => digits.Substring(0, 3) + "-" + digits.Substring(3),
            8 => digits.Substring(0, 4) + "-" + digits.Substring(4),
            _ => null
        };
    } // !Phone()


    /// <summary>
    /// The CUFE: FE, document type, RUC type, RUC (20 positions), -DV, branch, date, number, point, type of issue, environment, security code
    /// and the Luhn check digit (letters and hyphens counted by the last digit of their ASCII code). The security code is that of the CUFE in
    /// UniversallyUniqueIdentifier, else drawn at random.
    /// </summary>
    internal static string Cufe(InvoiceDescriptor d)
    {
        var ruc = Ruc(d.SellerTaxRegistration);
        var number = Number(d.InvoiceNo);
        var given = d.UniversallyUniqueIdentifier?.Trim().ToUpperInvariant() ?? string.Empty;
        var code = Regex.IsMatch(given, "^FE.{54}[0-9]{9}[0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (given.Substring(56, 9) != "000000000") ? given.Substring(56, 9) : _RandomCode();
        var body = DocumentType(d) + ruc.Type + ruc.Number.PadLeft(20, '0') + "-" + ruc.Check + Branch(d.Seller.BranchID)
            + d.InvoiceDate.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + number.Number + number.Point + "01" + (d.TestEnvironment ? "2" : "1") + code;
        return "FE" + body + CheckDigit(body);
    } // !Cufe()


    /// <summary>
    /// The Luhn (modulus 10) check digit, letters and hyphens counted by the last digit of their ASCII code
    /// </summary>
    internal static string CheckDigit(string body)
    {
        var sum = 0;
        var twice = true;
        for (var i = body.Length - 1; i >= 0; i--)
        {
            var digit = char.IsDigit(body[i]) ? body[i] - '0' : body[i] % 10;
            if (twice)
            {
                digit *= 2;
                digit = digit > 9 ? digit - 9 : digit;
            }
            sum += digit;
            twice = !twice;
        }
        return ((10 - (sum % 10)) % 10).ToString(CultureInfo.InvariantCulture);
    } // !CheckDigit()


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
    /// The modified electronic invoice: its CUFE and date
    /// </summary>
    internal static (string Cufe, DateTime Date) Reference(InvoiceDescriptor d)
    {
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            var cufe = reference.ID?.Trim().ToUpperInvariant();
            if (Regex.IsMatch(cufe ?? string.Empty, "^FE[A-Z0-9-]{64}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && reference.IssueDateTime.HasValue)
            {
                return (cufe, reference.IssueDateTime.Value);
            }
        }
        return (null, DateTime.MinValue);
    } // !Reference()


    internal static DateTime? Due(InvoiceDescriptor d) => d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue && (t.Value.Date > d.InvoiceDate.Value.Date));


    /// <summary>
    /// The payment form: 01 credit (a due date after the invoice date), 02 cash, 03 credit card, 04 debit card, 08 transfer, 09 cheque, 99 other
    /// </summary>
    internal static (string Code, string Text) PaymentForm(InvoiceDescriptor d, bool credit)
    {
        if (credit)
        {
            return ("01", null);
        }
        return d.PaymentMeans?.TypeCode switch
        {
            null or PaymentMeansTypeCodes.InCash => ("02", null),
            PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.BankCard => ("03", null),
            PaymentMeansTypeCodes.DebitCard => ("04", null),
            PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => ("08", null),
            PaymentMeansTypeCodes.Cheque => ("09", null),
            _ => ("99", "Otra forma de pago")
        };
    } // !PaymentForm()


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private static bool _HasLocation(Party party) => Regex.IsMatch(party?.AddressLine3?.Trim() ?? string.Empty, "^[0-9]{1,2}-[0-9]{1,2}-[0-9]{1,2}$", RegexOptions.None, TimeSpan.FromSeconds(1))
        && !string.IsNullOrWhiteSpace(party.CountrySubdivisionName) && !string.IsNullOrWhiteSpace(party.City);


    /// <summary>
    /// The receiver type: 01 taxpayer (RUC with check digit), 04 foreign, else 02 final consumer
    /// </summary>
    private static string _ReceiverType(InvoiceDescriptor d)
    {
        if ((d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.PA))
        {
            return "04";
        }
        return Ruc(d.BuyerTaxRegistration).Number != null ? "01" : "02";
    } // !_ReceiverType()


    private static string _ForeignId(InvoiceDescriptor d) => _Cut((d.BuyerTaxRegistration ?? []).Select(r => r.No).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)) ?? d.Buyer?.ID?.ID, 50);


    /// <summary>
    /// The ITBMS rate code: 00 exempt, 01 7 %, 02 10 %, 03 15 %; null if not supported
    /// </summary>
    private static string _RateCode(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent == 7m => "01",
        TaxCategoryCodes.S when item.TaxPercent == 10m => "02",
        TaxCategoryCodes.S when item.TaxPercent == 15m => "03",
        TaxCategoryCodes.E or TaxCategoryCodes.Z when item.TaxPercent == 0m => "00",
        _ => null
    };


    internal static List<Line> Lines(InvoiceDescriptor d) =>
    [
        .. _Items(d).Select(item =>
        {
            var price = Math.Round(item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m), 6,
                MidpointRounding.AwayFromZero);
            var discount = item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount);
            var unitDiscount = Math.Round(discount / item.BilledQuantity, 6, MidpointRounding.AwayFromZero);
            var net = Math.Round((price - unitDiscount) * item.BilledQuantity, 2, MidpointRounding.AwayFromZero);
            return new Line
            {
                Item = item,
                RateCode = _RateCode(item) ?? "00",
                Price = price,
                UnitDiscount = unitDiscount,
                Net = net,
                Vat = Math.Round(net * item.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero)
            };
        })
    ];


    private void _WriteRuc(string name, (string Type, string Number, string Check) ruc)
    {
        _Writer.WriteStartElement(name, Ns);
        _Element("dTipoRuc", ruc.Type);
        _Element("dRuc", ruc.Number);
        _Element("dDV", ruc.Check);
        _Writer.WriteEndElement();
    } // !_WriteRuc()


    private void _WriteLocation(string name, Party party)
    {
        _Writer.WriteStartElement(name, Ns);
        _Element("dCodUbi", party.AddressLine3.Trim());
        _Element("dCorreg", _Cut(string.IsNullOrWhiteSpace(party.Street2) ? party.City : party.Street2, 50).ToUpperInvariant());
        _Element("dDistr", _Cut(party.City, 50).ToUpperInvariant());
        _Element("dProv", _Cut(party.CountrySubdivisionName, 50).ToUpperInvariant());
        _Writer.WriteEndElement();
    } // !_WriteLocation()


    private void _WriteReceiver(InvoiceDescriptor d)
    {
        var type = _ReceiverType(d);
        _Writer.WriteStartElement("gDatRec", Ns);
        _Element("iTipoRec", type);
        if (type == "01")
        {
            var ruc = Ruc(d.BuyerTaxRegistration);
            _Writer.WriteStartElement("gRucRec", Ns);
            _Element("dTipoRuc", ruc.Type);
            _Element("dRuc", ruc.Number);
            _Element("dDV", ruc.Check);
            _Writer.WriteEndElement(); // !gRucRec
        }
        var name = (d.Buyer?.Name?.Trim().Length ?? 0) >= 2 ? _Cut(d.Buyer.Name, 200) : null;
        _Element("dNombRec", type == "02" ? name ?? "CONSUMIDOR FINAL" : name);
        if (type != "04")
        {
            _Element("dDirecRec", _Cut(d.Buyer?.Street, 100));
            if (_HasLocation(d.Buyer))
            {
                _WriteLocation("gUbiRec", d.Buyer);
            }
        }
        else
        {
            _Writer.WriteStartElement("gIdExt", Ns);
            _Element("dIdExt", _ForeignId(d));
            _Element("dPaisExt", _CountryName(d.Buyer.Country.Value));
            _Writer.WriteEndElement(); // !gIdExt
        }
        _Element("dTfnRec", Phone(d.BuyerContact?.PhoneNo));
        _Element("dCorElectRec", _Cut(d.BuyerContact?.EmailAddress, 100));
        _Element("cPaisRec", (d.Buyer?.Country ?? CountryCodes.PA).EnumToString());
        _Writer.WriteEndElement(); // !gDatRec
    } // !_WriteReceiver()


    private static string _CountryName(CountryCodes country)
    {
        try
        {
            return _Cut(new RegionInfo(country.EnumToString()).EnglishName, 100);
        }
        catch (ArgumentException)
        {
            return country.EnumToString();
        }
    } // !_CountryName()


    private void _WriteLine(int no, Line line)
    {
        var item = line.Item;
        var unit = Units.FirstOrDefault(u => u.Code == item.UnitCode).Unit ?? "und";
        _Writer.WriteStartElement("gItem", Ns);
        _Element("dSecItem", no.ToString(CultureInfo.InvariantCulture));
        _Element("dDescProd", _Cut(item.Name, 500));
        _Element("dCodProd", _Cut(item.SellerAssignedID, 20));
        _Element("cUnidad", unit);
        _Element("dCantCodInt", item.BilledQuantity.ToString("0.######", CultureInfo.InvariantCulture));
        _Element("dInfEmFE", _Cut(item.Description, 5000));
        _Writer.WriteStartElement("gPrecios", Ns);
        _Element("dPrUnit", _Amount(line.Price));
        if (line.UnitDiscount != 0m)
        {
            _Element("dPrUnitDesc", _Amount(line.UnitDiscount));
        }
        _Element("dPrItem", _Amount(line.Net));
        _Element("dValTotItem", _Amount(line.Net + line.Vat));
        _Writer.WriteEndElement(); // !gPrecios
        _Writer.WriteStartElement("gITBMSItem", Ns);
        _Element("dTasaITBMS", line.RateCode);
        _Element("dValITBMS", _Amount(line.Vat));
        _Writer.WriteEndElement(); // !gITBMSItem
        _Writer.WriteEndElement(); // !gItem
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Amount(decimal value) => value.ToString("0.00####", CultureInfo.InvariantCulture);
    private static string _Total(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _DateTime(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "-05:00";
} // !InvoiceDescriptorFePanamaWriter
