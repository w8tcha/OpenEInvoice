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
/// Writes the electronic vouchers (comprobantes electrónicos) of the Ecuadorian Servicio de Rentas Internas (SRI):
/// factura (01, version 1.1.0), nota de crédito (04, version 1.1.0) and nota de débito (05, version 1.0.0), without the XAdES signature
/// </summary>
internal class InvoiceDescriptorSriWriter : IInvoiceDescriptorWriter
{
    /// <summary>
    /// The VAT rates and their SRI percentage codes (codigoPorcentaje of tax 2, IVA)
    /// </summary>
    internal static readonly (decimal Rate, string Code)[] VatRates = [(15m, "4"), (12m, "2"), (14m, "3"), (13m, "10"), (5m, "5")];

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Discount;
        public decimal Net;
        public decimal Vat;
        public string PercentageCode;
        public decimal Rate;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.SriEcuador)
        {
            throw new UnsupportedException($"The SRI writer only writes format {ZUGFeRDFormats.SriEcuador}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var lines = Lines(d);
        var net = lines.Sum(l => l.Net);
        var vat = lines.Sum(l => l.Vat);
        var total = net + vat;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            var root = type switch
            {
                "04" => "notaCredito",
                "05" => "notaDebito",
                _ => "factura"
            };
            _Writer.WriteStartElement(root);
            _Writer.WriteAttributeString("id", "comprobante");
            _Writer.WriteAttributeString("version", type == "05" ? "1.0.0" : "1.1.0");

            _WriteInfoTributaria(d, type);

            var buyer = Buyer(d);
            switch (type)
            {
                case "01":
                    _Writer.WriteStartElement("infoFactura");
                    _Element("fechaEmision", _Date(d.InvoiceDate.Value));
                    _Element("dirEstablecimiento", _Cut(Address(d.Seller), 300));
                    _Element("tipoIdentificacionComprador", buyer.Type);
                    _Element("razonSocialComprador", _Cut(buyer.Name, 300));
                    _Element("identificacionComprador", buyer.Id);
                    _Element("direccionComprador", _Cut(Address(d.Buyer), 300));
                    _Element("totalSinImpuestos", _Amount(net));
                    _Element("totalDescuento", _Amount(lines.Sum(l => l.Discount)));
                    _WriteTotalTaxes(lines, true);
                    _Element("propina", "0.00");
                    _Element("importeTotal", _Amount(total));
                    _Element("moneda", "DOLAR");
                    _WritePayments(d, total);
                    _Writer.WriteEndElement(); // !infoFactura
                    break;
                case "04":
                case "05":
                    var reference = Reference(d);
                    _Writer.WriteStartElement(type == "04" ? "infoNotaCredito" : "infoNotaDebito");
                    _Element("fechaEmision", _Date(d.InvoiceDate.Value));
                    _Element("dirEstablecimiento", _Cut(Address(d.Seller), 300));
                    _Element("tipoIdentificacionComprador", buyer.Type);
                    _Element("razonSocialComprador", _Cut(buyer.Name, 300));
                    _Element("identificacionComprador", buyer.Id);
                    _Element("codDocModificado", "01");
                    _Element("numDocModificado", reference.Number);
                    _Element("fechaEmisionDocSustento", _Date(reference.Date));
                    _Element("totalSinImpuestos", _Amount(net));
                    if (type == "04")
                    {
                        _Element("valorModificacion", _Amount(total));
                        _Element("moneda", "DOLAR");
                        _WriteTotalTaxes(lines, false);
                        _Element("motivo", _Cut(Reason(d), 300));
                    }
                    else
                    {
                        _Writer.WriteStartElement("impuestos");
                        foreach (var group in _Groups(lines))
                        {
                            _Writer.WriteStartElement("impuesto");
                            _Element("codigo", "2");
                            _Element("codigoPorcentaje", group.Code);
                            _Element("tarifa", _Rate(group.Rate));
                            _Element("baseImponible", _Amount(group.Net));
                            _Element("valor", _Amount(group.Vat));
                            _Writer.WriteEndElement();
                        }
                        _Writer.WriteEndElement(); // !impuestos
                        _Element("valorTotal", _Amount(total));
                        _WritePayments(d, total);
                    }
                    _Writer.WriteEndElement(); // !infoNotaCredito, infoNotaDebito
                    break;
            }

            if (type == "05")
            {
                _Writer.WriteStartElement("motivos");
                foreach (var line in lines)
                {
                    _Writer.WriteStartElement("motivo");
                    _Element("razon", _Cut(line.Item.Name, 300));
                    _Element("valor", _Amount(line.Net));
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !motivos
            }
            else
            {
                _Writer.WriteStartElement("detalles");
                foreach (var line in lines)
                {
                    _WriteLine(line, type);
                }
                _Writer.WriteEndElement(); // !detalles
            }

            var additional = Additional(d).ToList();
            if (additional.Count > 0)
            {
                _Writer.WriteStartElement("infoAdicional");
                foreach (var (name, value) in additional)
                {
                    _Writer.WriteStartElement("campoAdicional");
                    _Writer.WriteAttributeString("nombre", name);
                    _Writer.WriteString(value);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !infoAdicional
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
            return $"The SRI writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue || (Number(d.InvoiceNo) == null))
        {
            return "A comprobante needs its date and its number: establecimiento, punto de emisión and secuencial (001-001-000000123).";
        }
        if (d.Currency != CurrencyCodes.USD)
        {
            return "Comprobantes are in US dollars (USD).";
        }
        if (Ruc(d.SellerTaxRegistration) == null || string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(Address(d.Seller)))
        {
            return "The issuer needs its RUC (tax registration FC or VA, 13 digits ending in 001), its name and its address.";
        }
        var key = d.UniversallyUniqueIdentifier?.Trim();
        if (!string.IsNullOrEmpty(key) && !Regex.IsMatch(key, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && !IsValidAccessKey(key))
        {
            return "The access key (UniversallyUniqueIdentifier) is 49 digits with a valid check digit, or the eight digit numeric code that goes into it.";
        }
        var buyer = Buyer(d);
        if (buyer.Type == null)
        {
            return "The buyer needs a RUC (13 digits ending in 001), a cédula (10 digits), a passport (ID) or, from abroad, its identification; without one it is a final consumer.";
        }
        if ((buyer.Type == "07") && (d.Type != InvoiceType.Invoice))
        {
            return "Credit and debit notes need an identified buyer, not a final consumer.";
        }
        if ((buyer.Type != "07") && string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The buyer needs its name.";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "A comprobante needs at least one line.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a description, a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => _Code(l) == null))
        {
            return "The VAT of a line is 15, 12, 14, 13 or 5 % (category S), 0 % (Z), not subject (O) or exempt (E).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)))
        {
            return "Comprobantes have no line charges; add them as lines.";
        }
        if (d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "Comprobantes have no document allowances or charges; give discounts on the lines.";
        }
        if (Lines(d).Any(l => l.Net < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        if (d.Type != InvoiceType.Invoice)
        {
            var reference = Reference(d);
            if ((reference.Number == null) || (reference.Date == DateTime.MinValue))
            {
                return "A credit or debit note refers to the invoice it modifies (AddInvoiceReferencedDocument with its number 001-001-000000123 and date).";
            }
        }
        return null;
    } // !_Check()


    internal static string TypeOf(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "04",
        InvoiceType.DebitNote => "05",
        _ => "01"
    };


    /// <summary>
    /// The establecimiento, punto de emisión and secuencial (padded to nine digits) of a number like 001-001-123, else null
    /// </summary>
    internal static (string Establishment, string Point, string Sequence)? Number(string no)
    {
        var match = Regex.Match(no?.Trim() ?? string.Empty, "^([0-9]{3})-([0-9]{3})-([0-9]{1,9})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success || (long.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) == 0))
        {
            return null;
        }
        return (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value.PadLeft(9, '0'));
    } // !Number()


    private static string _FullNumber(string no) => Number(no) is { } n ? $"{n.Establishment}-{n.Point}-{n.Sequence}" : null;


    internal static string Ruc(IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
        .Select(r => Regex.Replace(r.No ?? string.Empty, @"^EC|[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(r => Regex.IsMatch(r, "^[0-9]{10}001$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The buyer's identification type (04 RUC, 05 cédula, 06 passport, 07 final consumer, 08 foreign), name and number
    /// </summary>
    internal static (string Type, string Name, string Id) Buyer(InvoiceDescriptor d)
    {
        var ruc = Ruc(d.BuyerTaxRegistration);
        if (ruc != null)
        {
            return ("04", d.Buyer.Name, ruc);
        }
        var foreign = (d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.EC);
        var registered = (d.BuyerTaxRegistration ?? []).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
        if (foreign && (registered ?? d.Buyer.ID?.ID) is { } foreignId)
        {
            return ("08", d.Buyer.Name, _Cut(foreignId, 20));
        }
        var cedula = (d.BuyerTaxRegistration ?? []).Select(r => Regex.Replace(r.No ?? string.Empty, @"[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .FirstOrDefault(r => Regex.IsMatch(r, "^[0-9]{10}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
        if (cedula != null)
        {
            return ("05", d.Buyer.Name, cedula);
        }
        if (!string.IsNullOrWhiteSpace(d.Buyer?.ID?.ID))
        {
            return ("06", d.Buyer.Name, _Cut(d.Buyer.ID.ID, 20));
        }
        if (registered != null)
        {
            return (null, null, null);
        }
        return ("07", "CONSUMIDOR FINAL", "9999999999999");
    } // !Buyer()


    internal static string Address(Party party) => party == null ? null
        : string.Join(", ", new[] { party.Street, party.Street2, party.AddressLine3, party.City }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The SRI percentage code of the VAT of a line, null if not supported
    /// </summary>
    private static string _Code(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent > 0m => VatRates.Where(r => r.Rate == item.TaxPercent).Select(r => r.Code).FirstOrDefault(),
        TaxCategoryCodes.S or TaxCategoryCodes.Z when item.TaxPercent == 0m => "0",
        TaxCategoryCodes.O when item.TaxPercent == 0m => "6",
        TaxCategoryCodes.E when item.TaxPercent == 0m => "7",
        _ => null
    };


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        foreach (var item in _Items(d))
        {
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var net = _Round(_Round(item.BilledQuantity * price) - discount);
            var rate = item.TaxPercent;
            lines.Add(new Line
            {
                Item = item,
                Discount = discount,
                Net = net,
                Vat = _Round(net * rate / 100m),
                PercentageCode = _Code(item),
                Rate = rate
            });
        }
        return lines;
    } // !Lines()


    private static List<(string Code, decimal Rate, decimal Net, decimal Vat)> _Groups(List<Line> lines) =>
    [
        .. lines.GroupBy(l => l.PercentageCode)
            .Select(g => (g.Key, g.First().Rate, g.Sum(l => l.Net), g.Sum(l => l.Vat)))
    ];


    /// <summary>
    /// The number and date of the invoice a credit or debit note modifies
    /// </summary>
    internal static (string Number, DateTime Date) Reference(InvoiceDescriptor d)
    {
        var reference = d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));
        return reference == null ? (null, DateTime.MinValue) : (_FullNumber(reference.ID), reference.IssueDateTime ?? DateTime.MinValue);
    } // !Reference()


    internal static string Reason(InvoiceDescriptor d) => d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
        ?? (d.Type == InvoiceType.CreditNote ? "Nota de crédito" : "Nota de débito");


    /// <summary>
    /// The additional fields: the buyer's e-mail and phone, and the notes (on credit notes after the first, which is the reason)
    /// </summary>
    internal static IEnumerable<(string Name, string Value)> Additional(InvoiceDescriptor d)
    {
        var fields = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(d.BuyerContact?.EmailAddress))
        {
            fields.Add(("Email", d.BuyerContact.EmailAddress.Trim()));
        }
        if (!string.IsNullOrWhiteSpace(d.BuyerContact?.PhoneNo))
        {
            fields.Add(("Telefono", d.BuyerContact.PhoneNo.Trim()));
        }
        var notes = d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Skip(d.Type == InvoiceType.CreditNote ? 1 : 0);
        foreach (var note in notes)
        {
            fields.Add(("Nota", _Cut(Regex.Replace(note, @"\s*\n\s*", " ", RegexOptions.None, TimeSpan.FromSeconds(1)), 300)));
        }
        return fields.Take(15);
    } // !Additional()


    /// <summary>
    /// The access key (clave de acceso): date, type, RUC, environment, series, sequence, numeric code, emission type and check digit
    /// </summary>
    internal static string AccessKey(InvoiceDescriptor d)
    {
        var given = d.UniversallyUniqueIdentifier?.Trim();
        if (IsValidAccessKey(given))
        {
            return given;
        }
        var no = Number(d.InvoiceNo).Value;
        var code = Regex.IsMatch(given ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? given : no.Sequence.Substring(1);
        var key = d.InvoiceDate.Value.ToString("ddMMyyyy", CultureInfo.InvariantCulture) + TypeOf(d) + Ruc(d.SellerTaxRegistration)
            + (d.TestEnvironment ? "1" : "2") + no.Establishment + no.Point + no.Sequence + code + "1";
        return key + CheckDigit(key);
    } // !AccessKey()


    internal static bool IsValidAccessKey(string key) => Regex.IsMatch(key ?? string.Empty, "^[0-9]{49}$", RegexOptions.None, TimeSpan.FromSeconds(1))
        && (CheckDigit(key.Substring(0, 48)) == key.Substring(48));


    /// <summary>
    /// Modulo 11 with the weights 2 to 7 from the right; 11 becomes 0 and 10 becomes 1
    /// </summary>
    internal static string CheckDigit(string digits)
    {
        var sum = 0;
        for (int i = digits.Length - 1, weight = 2; i >= 0; i--, weight = weight == 7 ? 2 : weight + 1)
        {
            sum += (digits[i] - '0') * weight;
        }
        var check = 11 - (sum % 11);
        return check switch
        {
            11 => "0",
            10 => "1",
            _ => check.ToString(CultureInfo.InvariantCulture)
        };
    } // !CheckDigit()


    /// <summary>
    /// The SRI payment form: 01 without the financial system (cash), 16 debit card, 19 credit card, 20 other with the financial system
    /// </summary>
    internal static string PaymentForm(PaymentMeansTypeCodes? code) => code switch
    {
        null or PaymentMeansTypeCodes.InCash => "01",
        PaymentMeansTypeCodes.DebitCard => "16",
        PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.BankCard => "19",
        _ => "20"
    };


    private void _WriteInfoTributaria(InvoiceDescriptor d, string type)
    {
        var no = Number(d.InvoiceNo).Value;
        _Writer.WriteStartElement("infoTributaria");
        _Element("ambiente", d.TestEnvironment ? "1" : "2");
        _Element("tipoEmision", "1");
        _Element("razonSocial", _Cut(d.Seller.Name, 300));
        _Element("nombreComercial", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName, 300));
        _Element("ruc", Ruc(d.SellerTaxRegistration));
        _Element("claveAcceso", AccessKey(d));
        _Element("codDoc", type);
        _Element("estab", no.Establishment);
        _Element("ptoEmi", no.Point);
        _Element("secuencial", no.Sequence);
        _Element("dirMatriz", _Cut(Address(d.Seller), 300));
        _Writer.WriteEndElement(); // !infoTributaria
    } // !_WriteInfoTributaria()


    private void _WriteTotalTaxes(List<Line> lines, bool withRate)
    {
        _Writer.WriteStartElement("totalConImpuestos");
        foreach (var group in _Groups(lines))
        {
            _Writer.WriteStartElement("totalImpuesto");
            _Element("codigo", "2");
            _Element("codigoPorcentaje", group.Code);
            _Element("baseImponible", _Amount(group.Net));
            if (withRate)
            {
                _Element("tarifa", _Rate(group.Rate));
            }
            _Element("valor", _Amount(group.Vat));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !totalConImpuestos
    } // !_WriteTotalTaxes()


    private void _WritePayments(InvoiceDescriptor d, decimal total)
    {
        _Writer.WriteStartElement("pagos");
        _Writer.WriteStartElement("pago");
        _Element("formaPago", PaymentForm(d.PaymentMeans?.TypeCode));
        _Element("total", _Amount(total));
        var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
        if (due.HasValue && (due.Value.Date > d.InvoiceDate.Value.Date))
        {
            _Element("plazo", ((int)(due.Value.Date - d.InvoiceDate.Value.Date).TotalDays).ToString(CultureInfo.InvariantCulture));
            _Element("unidadTiempo", "dias");
        }
        _Writer.WriteEndElement(); // !pago
        _Writer.WriteEndElement(); // !pagos
    } // !_WritePayments()


    private void _WriteLine(Line line, string type)
    {
        var item = line.Item;
        _Writer.WriteStartElement("detalle");
        _Element(type == "04" ? "codigoInterno" : "codigoPrincipal", _Cut(item.SellerAssignedID, 25));
        _Element(type == "04" ? "codigoAdicional" : "codigoAuxiliar", _Cut(item.GlobalID?.ID ?? item.BuyerAssignedID, 25));
        _Element("descripcion", _Cut(item.Name, 300));
        if (type == "01")
        {
            _Element("unidadMedida", item.UnitCode.HasValue ? item.UnitCode.Value.EnumToString() : null);
        }
        _Element("cantidad", _Decimal(item.BilledQuantity));
        _Element("precioUnitario", _Decimal(item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m)));
        _Element("descuento", _Amount(line.Discount));
        _Element("precioTotalSinImpuesto", _Amount(line.Net));
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            _Writer.WriteStartElement("detallesAdicionales");
            _Writer.WriteStartElement("detAdicional");
            _Writer.WriteAttributeString("nombre", "Detalle");
            _Writer.WriteAttributeString("valor", _Cut(Regex.Replace(item.Description, @"\s*\n\s*", " ", RegexOptions.None, TimeSpan.FromSeconds(1)), 300));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("impuestos");
        _Writer.WriteStartElement("impuesto");
        _Element("codigo", "2");
        _Element("codigoPorcentaje", line.PercentageCode);
        _Element("tarifa", _Rate(line.Rate));
        _Element("baseImponible", _Amount(line.Net));
        _Element("valor", _Amount(line.Vat));
        _Writer.WriteEndElement(); // !impuesto
        _Writer.WriteEndElement(); // !impuestos
        _Writer.WriteEndElement(); // !detalle
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value.Trim());
        }
    } // !_Element()


    private static string _Date(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Rate(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string _Decimal(decimal value) => Math.Round(value, 6, MidpointRounding.AwayFromZero).ToString("0.00####", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorSriWriter
