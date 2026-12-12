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
/// Writes the electronic vouchers of the Costa Rican Ministerio de Hacienda (version 4.4): factura electrónica (01),
/// nota de débito (02), nota de crédito (03) and tiquete electrónico (04), without the XAdES signature
/// </summary>
internal class InvoiceDescriptorHaciendaCRWriter : IInvoiceDescriptorWriter
{
    internal const string NsBase = "https://cdn.comprobanteselectronicos.go.cr/xml-schemas/v4.4/";

    /// <summary>
    /// The VAT rates and their codes (CodigoTarifaIVA)
    /// </summary>
    internal static readonly (decimal Rate, string Code)[] VatRates = [(13m, "08"), (8m, "07"), (4m, "04"), (2m, "03"), (1m, "02"), (0.5m, "09")];

    /// <summary>
    /// The units that are services (TotalServ...)
    /// </summary>
    internal static readonly string[] ServiceUnits = ["Sp", "Spe", "h", "Min", "Os", "St", "Al", "Alc", "Cm", "I"];

    private XmlWriter _Writer;
    private string _Ns;


    /// <summary>
    /// A line with its amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public string UnitCode;
        public decimal Price;
        public decimal Gross;
        public decimal Discount;
        public decimal Net;
        public decimal Vat;
        public string RateCode;
        public decimal Rate;
        public bool IsExempt;
        public bool IsService;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.HaciendaCR)
        {
            throw new UnsupportedException($"The Hacienda writer only writes format {ZUGFeRDFormats.HaciendaCR}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var (root, ns) = Root(type);
        _Ns = NsBase + ns;
        var lines = Lines(d);
        var charges = d.GetTradeCharges().Where(c => c.ActualAmount != 0m).ToList();

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement(root, _Ns);
            _Element("Clave", Key(d));
            _Element("ProveedorSistemas", _Cut(d.IssuingSoftware?.ProviderID, 20) ?? Identification(d.SellerTaxRegistration, d.Seller).Number);
            _Element("CodigoActividadEmisor", ActivityCode(d));
            _Element("NumeroConsecutivo", Consecutive(d));
            _Element("FechaEmision", _DateTime(d.InvoiceDate.Value));

            _Writer.WriteStartElement("Emisor", _Ns);
            _Element("Nombre", _Cut(d.Seller.Name, 100));
            _WriteIdentification(Identification(d.SellerTaxRegistration, d.Seller));
            _Element("NombreComercial", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName, 80));
            _WriteLocation(d.Seller);
            _Element("CorreoElectronico", _Cut(SellerEmail(d), 160));
            _Writer.WriteEndElement(); // !Emisor

            var buyer = Identification(d.BuyerTaxRegistration, d.Buyer);
            if (buyer.Type != null)
            {
                _Writer.WriteStartElement("Receptor", _Ns);
                _Element("Nombre", _Cut(d.Buyer.Name, 100));
                _WriteIdentification(buyer);
                if (buyer.Type == "05")
                {
                    _Element("OtrasSenasExtranjero", _Cut(_Address(d.Buyer), 300));
                }
                else if (Location(d.Buyer) != null)
                {
                    _WriteLocation(d.Buyer);
                }
                _Element("CorreoElectronico", _Cut(d.BuyerContact?.EmailAddress, 160));
                _Writer.WriteEndElement(); // !Receptor
            }

            var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
            var days = due.HasValue ? (int)(due.Value.Date - d.InvoiceDate.Value.Date).TotalDays : 0;
            _Element("CondicionVenta", days > 0 ? "02" : "01");
            if (days > 0)
            {
                _Element("PlazoCredito", days.ToString(CultureInfo.InvariantCulture));
            }

            _Writer.WriteStartElement("DetalleServicio", _Ns);
            foreach (var line in lines)
            {
                _WriteLine(line);
            }
            _Writer.WriteEndElement(); // !DetalleServicio

            foreach (var charge in charges)
            {
                _Writer.WriteStartElement("OtrosCargos", _Ns);
                _Element("TipoDocumentoOC", "99");
                _Element("TipoDocumentoOTROS", "Otros cargos");
                _Element("Detalle", _Cut(string.IsNullOrWhiteSpace(charge.Reason) ? "Otros cargos" : charge.Reason, 160));
                if (charge.ChargePercentage.HasValue)
                {
                    _Element("PorcentajeOC", _Amount(charge.ChargePercentage.Value));
                }
                _Element("MontoCargo", _Amount(charge.ActualAmount));
                _Writer.WriteEndElement();
            }

            _WriteSummary(d, lines, charges.Sum(c => c.ActualAmount));

            foreach (var (docType, number, date, code, reason) in References(d))
            {
                _Writer.WriteStartElement("InformacionReferencia", _Ns);
                _Element("TipoDocIR", docType);
                _Element("Numero", _Cut(number, 50));
                _Element("FechaEmisionIR", _DateTime(date));
                _Element("Codigo", code);
                _Element("Razon", _Cut(reason, 180));
                _Writer.WriteEndElement();
            }

            var notes = d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Skip(type is "02" or "03" ? 1 : 0).ToList();
            if (notes.Count > 0)
            {
                _Writer.WriteStartElement("Otros", _Ns);
                foreach (var note in notes)
                {
                    _Element("OtroTexto", note);
                }
                _Writer.WriteEndElement();
            }

            _Writer.WriteEndElement(); // !root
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
            return $"The Hacienda writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue || (Consecutive(d) == null))
        {
            return "A comprobante needs its date and its number: branch, terminal and number (001-00001-1) or the 20 digit consecutive number.";
        }
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (process is not ("01" or "02" or "03" or "04")))
        {
            return "The voucher type (BusinessProcess) must be 01 (factura), 02 (nota de débito), 03 (nota de crédito) or 04 (tiquete).";
        }
        var type = TypeOf(d);
        var matches = d.Type switch
        {
            InvoiceType.CreditNote => type == "03",
            InvoiceType.DebitNote => type == "02",
            _ => type is "01" or "04"
        };
        if (!matches)
        {
            return $"The voucher type {type} does not match a {d.Type}.";
        }
        if ((d.Currency != CurrencyCodes.CRC) && !(d.TaxExchangeRate > 0m))
        {
            return "A currency other than colones (CRC) needs the exchange rate (TaxExchangeRate, colones per unit).";
        }
        if ((Identification(d.SellerTaxRegistration, d.Seller).Type is null or "05") || ((d.Seller.Name?.Trim().Length ?? 0) < 5))
        {
            return "The issuer needs its name (at least 5 characters) and its identification (tax registration FC or VA: cédula física 9 digits, jurídica 10, DIMEX 11 or 12, NITE 10).";
        }
        if ((Location(d.Seller) == null) || string.IsNullOrWhiteSpace(SellerEmail(d)))
        {
            return "The issuer needs its location (Postcode with province, canton and district, 10101, and the street, at least 5 characters) and its e-mail (SellerContact).";
        }
        if ((type != "03") && (ActivityCode(d) == null))
        {
            return "The issuer needs its economic activity code (SellerActivityCode, six characters).";
        }
        var buyer = Identification(d.BuyerTaxRegistration, d.Buyer);
        if ((type == "01") && (buyer.Type == null))
        {
            return "A factura needs an identified receiver; without one write a tiquete (BusinessProcess 04).";
        }
        if ((buyer.Type != null) && ((d.Buyer?.Name?.Trim().Length ?? 0) < 3))
        {
            return "The receiver needs its name (at least 3 characters).";
        }
        if ((type == "04") && (buyer.Type == "05"))
        {
            return "A tiquete has no foreign receiver; write a factura.";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > 1000))
        {
            return "A comprobante has 1 to 1000 lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || (l.Name?.Trim().Length ?? 0) < 3))
        {
            return "Every line needs a description (at least 3 characters), a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => Cabys(l) == null))
        {
            return "Every line needs its 13 digit CABYS code (a designated product classification).";
        }
        if (items.Any(l => _RateCode(l) == null))
        {
            return "The VAT of a line is 13, 8, 4, 2, 1 or 0.5 % (category S), 0 % (Z) or exempt (E).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)))
        {
            return "Lines have no charges; add them as lines.";
        }
        if (d.GetTradeAllowances().Any())
        {
            return "Comprobantes have no document allowances; give discounts on the lines.";
        }
        if (d.GetTradeCharges().Any(c => (c.Tax?.CategoryCode ?? TaxCategoryCodes.O) == TaxCategoryCodes.S && (c.Tax?.Percent ?? 0m) > 0m))
        {
            return "Document charges (other charges) carry no VAT; add taxed charges as lines.";
        }
        if (Lines(d).Any(l => l.Net < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        if ((type is "02" or "03") && !References(d).Any())
        {
            return "A credit or debit note refers to the voucher it modifies (AddInvoiceReferencedDocument with its key or number and date).";
        }
        if (References(d).Any(r => r.Date == DateTime.MinValue))
        {
            return "Every referenced voucher needs its date.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The voucher type: BusinessProcess if given, else 03 for a credit note, 02 for a debit note, 04 (tiquete) for an invoice without identified receiver, else 01
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d)
    {
        var process = d.BusinessProcess?.Trim();
        if (process is "01" or "02" or "03" or "04")
        {
            return process;
        }
        return d.Type switch
        {
            InvoiceType.CreditNote => "03",
            InvoiceType.DebitNote => "02",
            _ => Identification(d.BuyerTaxRegistration, d.Buyer).Type == null ? "04" : "01"
        };
    } // !TypeOf()


    internal static (string Element, string Namespace) Root(string type) => type switch
    {
        "02" => ("NotaDebitoElectronica", "notaDebitoElectronica"),
        "03" => ("NotaCreditoElectronica", "notaCreditoElectronica"),
        "04" => ("TiqueteElectronico", "tiqueteElectronico"),
        _ => ("FacturaElectronica", "facturaElectronica")
    };


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The 20 digit consecutive number: branch (3), terminal (5), voucher type (2) and number (10)
    /// </summary>
    internal static string Consecutive(InvoiceDescriptor d)
    {
        var no = Regex.Replace(d.InvoiceNo ?? string.Empty, @"\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (Regex.IsMatch(no, "^[0-9]{20}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return no.Substring(8, 2) == TypeOf(d) ? no : no.Substring(0, 8) + TypeOf(d) + no.Substring(10);
        }
        var match = Regex.Match(no, "^([0-9]{3})-?([0-9]{5})-([0-9]{1,10})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success || (long.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) == 0))
        {
            return null;
        }
        return match.Groups[1].Value + match.Groups[2].Value + TypeOf(d) + match.Groups[3].Value.PadLeft(10, '0');
    } // !Consecutive()


    /// <summary>
    /// The 50 digit key (clave): country 506, date (ddMMyy), identification (12), consecutive number (20), situation 1 (normal) and security code (8)
    /// </summary>
    internal static string Key(InvoiceDescriptor d)
    {
        var given = d.UniversallyUniqueIdentifier?.Trim();
        var consecutive = Consecutive(d);
        if (Regex.IsMatch(given ?? string.Empty, "^[0-9]{50}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (given.Substring(21, 20) == consecutive))
        {
            return given;
        }
        var code = Regex.IsMatch(given ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? given : consecutive.Substring(12);
        return "506" + d.InvoiceDate.Value.ToString("ddMMyy", CultureInfo.InvariantCulture) + Identification(d.SellerTaxRegistration, d.Seller).Number.PadLeft(12, '0')
            + consecutive + "1" + code;
    } // !Key()


    /// <summary>
    /// The identification type (01 cédula física, 02 cédula jurídica, 03 DIMEX, 04 NITE, 05 foreigner) and number
    /// </summary>
    internal static (string Type, string Number) Identification(IEnumerable<TaxRegistration> registrations, Party party)
    {
        var registered = (registrations ?? []).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
        if (registered == null)
        {
            return (null, null);
        }
        if ((party?.Country != null) && (party.Country != CountryCodes.CR))
        {
            return ("05", _Cut(registered, 20));
        }
        var digits = Regex.Replace(registered, @"^CR|[\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!Regex.IsMatch(digits, "^[0-9]{9,12}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return (null, null);
        }
        var type = digits.Length switch
        {
            9 => "01",
            10 when digits[0] == '3' => "02",
            10 => "04",
            _ => "03"
        };
        return (type, digits);
    } // !Identification()


    /// <summary>
    /// The location: province, canton and district from the five digit postcode (10101), the street as other details
    /// </summary>
    internal static (string Province, string Canton, string District, string Details)? Location(Party party)
    {
        var postcode = party?.Postcode?.Trim() ?? string.Empty;
        var details = _Address(party, false);
        if (!Regex.IsMatch(postcode, "^[1-7][0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || (details.Length < 5))
        {
            return null;
        }
        return (postcode.Substring(0, 1), postcode.Substring(1, 2), postcode.Substring(3, 2), details);
    } // !Location()


    private static string _Address(Party party, bool withCity = true) => party == null ? string.Empty
        : string.Join(", ", new[] { party.Street, party.Street2, party.AddressLine3, withCity ? party.City : null }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));


    internal static string SellerEmail(InvoiceDescriptor d) => string.IsNullOrWhiteSpace(d.SellerContact?.EmailAddress) ? null : d.SellerContact.EmailAddress.Trim();


    internal static string ActivityCode(InvoiceDescriptor d)
    {
        var code = d.SellerActivityCode?.Trim();
        return (code != null) && (code.Length == 6) ? code : null;
    } // !ActivityCode()


    /// <summary>
    /// The 13 digit CABYS code of a line, from a product classification
    /// </summary>
    internal static string Cabys(TradeLineItem item) => item.GetDesignatedProductClassifications().Select(c => c.ClassCode?.Trim())
        .FirstOrDefault(c => Regex.IsMatch(c ?? string.Empty, "^[0-9]{13}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    private static string _RateCode(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent > 0m => VatRates.Where(r => r.Rate == item.TaxPercent).Select(r => r.Code).FirstOrDefault(),
        TaxCategoryCodes.S or TaxCategoryCodes.Z when item.TaxPercent == 0m => "01",
        TaxCategoryCodes.E when item.TaxPercent == 0m => "10",
        _ => null
    };


    /// <summary>
    /// The unit: Unid, Sp (service), h, Min, Kg, L, else Otros
    /// </summary>
    internal static string Unit(QuantityCodes? code) => code switch
    {
        null or QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => "Unid",
        QuantityCodes.E48 or QuantityCodes.ACT => "Sp",
        QuantityCodes.HUR => "h",
        QuantityCodes.MIN => "Min",
        QuantityCodes.KGM => "Kg",
        QuantityCodes.LTR => "L",
        _ => "Otros"
    };


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in _Items(d))
        {
            no++;
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var gross = _Round(item.BilledQuantity * price);
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var net = gross - discount;
            var unit = Unit(item.UnitCode);
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                UnitCode = unit,
                Price = price,
                Gross = gross,
                Discount = discount,
                Net = net,
                Vat = _Round(net * item.TaxPercent / 100m),
                RateCode = _RateCode(item),
                Rate = item.TaxPercent,
                IsExempt = _RateCode(item) == "10",
                IsService = Array.IndexOf(ServiceUnits, unit) >= 0
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The references: type (TipoDocIR), number (key or consecutive number), date, code and reason
    /// </summary>
    internal static IEnumerable<(string Type, string Number, DateTime Date, string Code, string Reason)> References(InvoiceDescriptor d)
    {
        var reason = d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
            ?? (d.Type == InvoiceType.CreditNote ? "Nota de crédito" : "Nota de débito");
        var code = Regex.IsMatch(d.CreditNoteReasonCode?.Trim() ?? string.Empty, "^(0[1-9]|1[0-6]|99)$", RegexOptions.None, TimeSpan.FromSeconds(1))
            && d.CreditNoteReasonCode.Trim() != "03" ? d.CreditNoteReasonCode.Trim() : "04";
        foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            var id = reference.ID.Trim();
            var type = id.Length == 50 && Regex.IsMatch(id, "^[0-9]{50}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? id.Substring(29, 2)
                : (id.Length == 20 && Regex.IsMatch(id, "^[0-9]{20}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? id.Substring(8, 2) : null);
            type ??= reference.TypeCode switch
            {
                InvoiceType.CreditNote => "03",
                InvoiceType.DebitNote => "02",
                _ => "01"
            };
            yield return (type is "01" or "02" or "03" or "04" ? type : "01", id, reference.IssueDateTime ?? DateTime.MinValue,
                d.Type == InvoiceType.Invoice ? null : code, d.Type == InvoiceType.Invoice ? null : reason);
        }
    } // !References()


    internal static string PaymentMethod(PaymentMeansTypeCodes? code) => code switch
    {
        null => null,
        PaymentMeansTypeCodes.InCash => "01",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "02",
        PaymentMeansTypeCodes.Cheque => "03",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "04",
        _ => "99"
    };


    private void _WriteIdentification((string Type, string Number) identification)
    {
        _Writer.WriteStartElement("Identificacion", _Ns);
        _Element("Tipo", identification.Type);
        _Element("Numero", identification.Number);
        _Writer.WriteEndElement();
    } // !_WriteIdentification()


    private void _WriteLocation(Party party)
    {
        var location = Location(party).Value;
        _Writer.WriteStartElement("Ubicacion", _Ns);
        _Element("Provincia", location.Province);
        _Element("Canton", location.Canton);
        _Element("Distrito", location.District);
        _Element("OtrasSenas", _Cut(location.Details, 250));
        _Writer.WriteEndElement();
    } // !_WriteLocation()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("LineaDetalle", _Ns);
        _Element("NumeroLinea", line.LineNo.ToString(CultureInfo.InvariantCulture));
        _Element("CodigoCABYS", Cabys(item));
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("CodigoComercial", _Ns);
            _Element("Tipo", "01");
            _Element("Codigo", _Cut(item.SellerAssignedID, 20));
            _Writer.WriteEndElement();
        }
        _Element("Cantidad", Math.Round(item.BilledQuantity, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture));
        _Element("UnidadMedida", line.UnitCode);
        if ((line.UnitCode == "Otros") && item.UnitCode.HasValue)
        {
            _Element("UnidadMedidaComercial", item.UnitCode.Value.EnumToString());
        }
        _Element("Detalle", _Cut(item.Name, 200));
        _Element("PrecioUnitario", _Amount(line.Price));
        _Element("MontoTotal", _Amount(line.Gross));
        if (line.Discount > 0m)
        {
            var reason = item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Select(a => a.Reason?.Trim()).FirstOrDefault(r => r?.Length >= 3);
            _Writer.WriteStartElement("Descuento", _Ns);
            _Element("MontoDescuento", _Amount(line.Discount));
            _Element("CodigoDescuento", "07");
            _Element("NaturalezaDescuento", _Cut(reason, 80));
            _Writer.WriteEndElement();
        }
        _Element("SubTotal", _Amount(line.Net));
        _Element("BaseImponible", _Amount(line.Net));
        _Writer.WriteStartElement("Impuesto", _Ns);
        _Element("Codigo", "01");
        _Element("CodigoTarifaIVA", line.RateCode);
        _Element("Tarifa", line.Rate.ToString("0.##", CultureInfo.InvariantCulture));
        _Element("Monto", _Amount(line.Vat));
        _Writer.WriteEndElement(); // !Impuesto
        _Element("ImpuestoAsumidoEmisorFabrica", "0");
        _Element("ImpuestoNeto", _Amount(line.Vat));
        _Element("MontoTotalLinea", _Amount(line.Net + line.Vat));
        _Writer.WriteEndElement(); // !LineaDetalle
    } // !_WriteLine()


    private void _WriteSummary(InvoiceDescriptor d, List<Line> lines, decimal charges)
    {
        decimal sum(bool service, bool exempt) => lines.Where(l => l.IsService == service && l.IsExempt == exempt).Sum(l => l.Gross);
        var gross = lines.Sum(l => l.Gross);
        var discount = lines.Sum(l => l.Discount);
        var vat = lines.Sum(l => l.Vat);
        var total = gross - discount + vat + charges;

        _Writer.WriteStartElement("ResumenFactura", _Ns);
        _Writer.WriteStartElement("CodigoTipoMoneda", _Ns);
        _Element("CodigoMoneda", d.Currency.EnumToString());
        _Element("TipoCambio", d.Currency == CurrencyCodes.CRC ? "1" : _Amount(d.TaxExchangeRate.Value));
        _Writer.WriteEndElement();
        _Element("TotalServGravados", _Amount(sum(true, false)));
        _Element("TotalServExentos", _Amount(sum(true, true)));
        _Element("TotalMercanciasGravadas", _Amount(sum(false, false)));
        _Element("TotalMercanciasExentas", _Amount(sum(false, true)));
        _Element("TotalGravado", _Amount(sum(true, false) + sum(false, false)));
        _Element("TotalExento", _Amount(sum(true, true) + sum(false, true)));
        _Element("TotalVenta", _Amount(gross));
        _Element("TotalDescuentos", _Amount(discount));
        _Element("TotalVentaNeta", _Amount(gross - discount));
        foreach (var group in lines.GroupBy(l => l.RateCode))
        {
            _Writer.WriteStartElement("TotalDesgloseImpuesto", _Ns);
            _Element("Codigo", "01");
            _Element("CodigoTarifaIVA", group.Key);
            _Element("TotalMontoImpuesto", _Amount(group.Sum(l => l.Vat)));
            _Writer.WriteEndElement();
        }
        _Element("TotalImpuesto", _Amount(vat));
        if (charges != 0m)
        {
            _Element("TotalOtrosCargos", _Amount(charges));
        }
        if (PaymentMethod(d.PaymentMeans?.TypeCode) is { } method)
        {
            _Writer.WriteStartElement("MedioPago", _Ns);
            _Element("TipoMedioPago", method);
            if (method == "99")
            {
                _Element("MedioPagoOtros", "Otros");
            }
            _Element("TotalMedioPago", _Amount(total));
            _Writer.WriteEndElement();
        }
        _Element("TotalComprobante", _Amount(total));
        _Writer.WriteEndElement(); // !ResumenFactura
    } // !_WriteSummary()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, _Ns, value.Trim());
        }
    } // !_Element()


    /// <summary>
    /// The date and time in Costa Rica (UTC-6)
    /// </summary>
    private static string _DateTime(DateTime date) => date.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "-06:00";
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 5, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00###", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorHaciendaCRWriter
