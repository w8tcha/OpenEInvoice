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
/// Writes the Chilean electronic tax document (DTE) of the Servicio de Impuestos Internos (SII, DTE_v10): factura electrónica (33),
/// factura no afecta o exenta (34), nota de débito (56), nota de crédito (61) and the boletas electrónicas (39, 41) of sales to consumers,
/// without the electronic stamp (TED) and the signature
/// </summary>
internal class InvoiceDescriptorDteWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://www.sii.cl/SiiDte";
#pragma warning restore S5332

    /// <summary>
    /// The VAT rate of Chile (percent)
    /// </summary>
    internal const decimal VatRate = 19m;

    /// <summary>
    /// The supported document types
    /// </summary>
    internal static readonly string[] Types = ["33", "34", "56", "61", "39", "41"];

    /// <summary>
    /// The generic RUT of an anonymous consumer on a boleta
    /// </summary>
    internal const string ConsumerRut = "66666666-6";

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts in pesos
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public decimal Price;
        public long Discount;
        public long Surcharge;
        public long Amount;
        public bool IsExempt;
    }


    /// <summary>
    /// The totals: net (taxable), exempt, VAT and total
    /// </summary>
    internal sealed class Amounts
    {
        public long Net;
        public long ExemptAmount;
        public long Vat;
        public long Total;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.SiiDte)
        {
            throw new UnsupportedException($"The DTE writer only writes format {ZUGFeRDFormats.SiiDte}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var folio = long.Parse(d.InvoiceNo.Trim(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        var lines = Lines(d);
        var amounts = Totals(d, lines, type);

        // SII documents are encoded in ISO-8859-1
        var settings = new XmlWriterSettings { Encoding = Encoding.GetEncoding("ISO-8859-1"), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("DTE", Ns);
            _Writer.WriteAttributeString("version", "1.0");
            _Writer.WriteStartElement("Documento", Ns);
            _Writer.WriteAttributeString("ID", "DTE-" + type + "-" + folio);
            _Writer.WriteStartElement("Encabezado", Ns);

            if (IsBoleta(type))
            {
                _WriteBoletaHeader(d, type, folio, amounts);
            }
            else
            {
                _Writer.WriteStartElement("IdDoc", Ns);
                _Element("TipoDTE", type);
                _Element("Folio", folio);
                _Element("FchEmis", _Date(d.InvoiceDate.Value));
                var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
                var cash = d.PaymentMeans?.TypeCode == PaymentMeansTypeCodes.InCash;
                if (due.HasValue || cash)
                {
                    _Element("FmaPago", due.HasValue && (due.Value.Date > d.InvoiceDate.Value.Date) ? "2" : "1");
                }
                if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
                {
                    _Element("PeriodoDesde", _Date(d.BillingPeriodStart.Value));
                    _Element("PeriodoHasta", _Date(d.BillingPeriodEnd.Value));
                }
                _Element("MedioPago", PaymentMethod(d));
                var terms = d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).FirstOrDefault(t => !string.IsNullOrEmpty(t));
                _Element("TermPagoGlosa", _Cut(terms, 100));
                if (due.HasValue)
                {
                    _Element("FchVenc", _Date(due.Value));
                }
                _Writer.WriteEndElement(); // !IdDoc

                _Writer.WriteStartElement("Emisor", Ns);
                _Element("RUTEmisor", Rut(d.SellerTaxRegistration));
                _Element("RznSoc", _Cut(d.Seller.Name, 100));
                _Element("GiroEmis", _Cut(d.Seller.Description, 80));
                _Element("Telefono", _Cut(d.SellerContact?.PhoneNo, 20));
                _Element("CorreoEmisor", _Cut(d.SellerContact?.EmailAddress, 80));
                foreach (var code in ActivityCodes(d))
                {
                    _Element("Acteco", code);
                }
                if (!string.IsNullOrWhiteSpace(d.Seller.BranchID) && Regex.IsMatch(d.Seller.BranchID.Trim(), "^[0-9]{1,9}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
                {
                    _Element("CdgSIISucur", d.Seller.BranchID);
                }
                _Element("DirOrigen", _Cut(_Street(d.Seller), 70));
                _Element("CmnaOrigen", _Cut(Comuna(d.Seller), 20));
                _Element("CiudadOrigen", _Cut(d.Seller.City, 20));
                _Writer.WriteEndElement(); // !Emisor

                _Writer.WriteStartElement("Receptor", Ns);
                _Element("RUTRecep", Rut(d.BuyerTaxRegistration));
                _Element("RznSocRecep", _Cut(d.Buyer.Name, 100));
                _Element("GiroRecep", _Cut(d.Buyer.Description, 40));
                _Element("Contacto", _Cut(d.BuyerContact?.Name ?? d.BuyerContact?.PhoneNo, 80));
                _Element("CorreoRecep", _Cut(d.BuyerContact?.EmailAddress, 80));
                _Element("DirRecep", _Cut(_Street(d.Buyer), 70));
                _Element("CmnaRecep", _Cut(Comuna(d.Buyer), 20));
                _Element("CiudadRecep", _Cut(d.Buyer.City, 20));
                _Writer.WriteEndElement(); // !Receptor

                _Writer.WriteStartElement("Totales", Ns);
                if (type != "34")
                {
                    _Element("MntNeto", amounts.Net.ToString(CultureInfo.InvariantCulture));
                }
                if ((amounts.ExemptAmount != 0) || (type == "34"))
                {
                    _Element("MntExe", amounts.ExemptAmount.ToString(CultureInfo.InvariantCulture));
                }
                if (type != "34")
                {
                    _Element("TasaIVA", VatRate.ToString("0", CultureInfo.InvariantCulture));
                    _Element("IVA", amounts.Vat.ToString(CultureInfo.InvariantCulture));
                }
                _Element("MntTotal", amounts.Total.ToString(CultureInfo.InvariantCulture));
                _Writer.WriteEndElement(); // !Totales
            }
            _Writer.WriteEndElement(); // !Encabezado

            foreach (var line in lines)
            {
                _WriteLine(line, type);
            }

            var no = 0;
            foreach (var (charge, reason, amount, exempt) in DocumentCharges(d))
            {
                no++;
                _Writer.WriteStartElement("DscRcgGlobal", Ns);
                _Element("NroLinDR", no.ToString(CultureInfo.InvariantCulture));
                _Element("TpoMov", charge ? "R" : "D");
                _Element("GlosaDR", _Cut(reason, 45));
                _Element("TpoValor", "$");
                _Element("ValorDR", amount.ToString(CultureInfo.InvariantCulture));
                if (exempt && !IsExemptType(type))
                {
                    _Element("IndExeDR", "1");
                }
                _Writer.WriteEndElement();
            }

            no = 0;
            foreach (var reference in IsBoleta(type) ? [] : References(d))
            {
                no++;
                _Writer.WriteStartElement("Referencia", Ns);
                _Element("NroLinRef", no.ToString(CultureInfo.InvariantCulture));
                _Element("TpoDocRef", reference.Type);
                _Element("FolioRef", _Cut(reference.Folio, 18));
                _Element("FchRef", _Date(reference.Date));
                _Element("CodRef", reference.Code);
                _Element("RazonRef", _Cut(reference.Reason, 90));
                _Writer.WriteEndElement();
            }

            _Writer.WriteEndElement(); // !Documento
            _Writer.WriteEndElement(); // !DTE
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
            return $"The DTE writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue || !Regex.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty, "^[0-9]{1,10}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || (long.Parse(d.InvoiceNo.Trim(), CultureInfo.InvariantCulture) <= 0))
        {
            return "A DTE needs its date and its folio (InvoiceNo, a positive number of at most 10 digits, from the folios authorised by the SII).";
        }
        if (d.Currency != CurrencyCodes.CLP)
        {
            return "Domestic DTE are in Chilean pesos (CLP); export documents are not supported.";
        }
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) < 0))
        {
            return "The DTE type (BusinessProcess) must be 33 (factura), 34 (factura exenta), 56 (nota de débito), 61 (nota de crédito), 39 (boleta) or 41 (boleta exenta).";
        }
        var type = TypeOf(d);
        var matches = d.Type switch
        {
            InvoiceType.CreditNote => type == "61",
            InvoiceType.DebitNote => type == "56",
            _ => type is "33" or "34" or "39" or "41"
        };
        if (!matches)
        {
            return $"The DTE type {type} does not match a {d.Type}.";
        }
        if (IsBoleta(type))
        {
            if ((Rut(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
            {
                return "The issuer of a boleta needs its RUT (tax registration FC or VA, 76086428-5) and its name.";
            }
        }
        else if ((Rut(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Seller.Description))
        {
            return "The issuer needs its RUT (tax registration FC or VA, 76086428-5), its name and its line of business (giro, Seller.Description).";
        }
        else if (!ActivityCodes(d).Any())
        {
            return "The issuer needs its economic activity code (Acteco, SellerActivityCode, six digits; up to four separated by commas).";
        }
        else if (string.IsNullOrWhiteSpace(_Street(d.Seller)) || string.IsNullOrWhiteSpace(Comuna(d.Seller)))
        {
            return "The issuer needs its address and its comuna (AddressLine3, else City).";
        }
        else if ((Rut(d.BuyerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Buyer?.Name) || string.IsNullOrWhiteSpace(d.Buyer.Description)
            || string.IsNullOrWhiteSpace(_Street(d.Buyer)) || string.IsNullOrWhiteSpace(Comuna(d.Buyer)))
        {
            return "The receiver needs its RUT (tax registration FC or VA), name, line of business (giro, Buyer.Description), address and comuna.";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > (IsBoleta(type) ? 1000 : 60)))
        {
            return "A DTE has 1 to 60 lines, a boleta 1 to 1000.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a name, a positive quantity and a price; credit notes are written with positive amounts.";
        }
        foreach (var item in items)
        {
            if (Exempt(item) == null)
            {
                return "The VAT of a line is 19 % (category S) or none (E, Z, O, G: exempt or not subject).";
            }
            if (IsExemptType(type) && (Exempt(item) == false))
            {
                return "A factura exenta (34) or boleta exenta (41) has only exempt lines.";
            }
        }
        if (DocumentCharges(d).Any(c => c.Amount <= 0))
        {
            return "Document allowances and charges need an amount.";
        }
        var amounts = Totals(d, Lines(d), type);
        if ((amounts.Net < 0) || (amounts.ExemptAmount < 0))
        {
            return "The document allowances must not exceed the lines they reduce.";
        }
        if ((type is "56" or "61") && !References(d).Any())
        {
            return "A nota de crédito or débito refers to the document it modifies (AddInvoiceReferencedDocument with the folio and date).";
        }
        if (!IsBoleta(type) && References(d).Any(r => r.Date == DateTime.MinValue))
        {
            return "Every referenced document needs its date (IssueDateTime).";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The DTE type: BusinessProcess if given, else 61 for a credit note, 56 for a debit note, 34 for an invoice without taxable lines, else 33
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d)
    {
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) >= 0))
        {
            return process;
        }
        return d.Type switch
        {
            InvoiceType.CreditNote => "61",
            InvoiceType.DebitNote => "56",
            // a sale to a consumer without RUT is a boleta
            _ => Rut(d.BuyerTaxRegistration) == null
                ? (_Items(d).Count > 0 && _Items(d).All(l => Exempt(l) == true) ? "41" : "39")
                : (_Items(d).Count > 0 && _Items(d).All(l => Exempt(l) == true) ? "34" : "33")
        };
    } // !TypeOf()


    /// <summary>
    /// The boletas electrónicas: 39 (afecta) and 41 (exenta)
    /// </summary>
    internal static bool IsBoleta(string type) => type is "39" or "41";


    /// <summary>
    /// The types without VAT: factura exenta (34) and boleta exenta (41)
    /// </summary>
    internal static bool IsExemptType(string type) => type is "34" or "41";


    /// <summary>
    /// The header of a boleta (EnvioBOLETA_v11): the line amounts are net (IndMntNeto 2), the consumer is optional
    /// </summary>
    private void _WriteBoletaHeader(InvoiceDescriptor d, string type, string folio, Amounts amounts)
    {
        _Writer.WriteStartElement("IdDoc", Ns);
        _Element("TipoDTE", type);
        _Element("Folio", folio);
        _Element("FchEmis", _Date(d.InvoiceDate.Value));
        _Element("IndServicio", "3");
        if (type == "39")
        {
            _Element("IndMntNeto", "2");
        }
        if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _Element("PeriodoDesde", _Date(d.BillingPeriodStart.Value));
            _Element("PeriodoHasta", _Date(d.BillingPeriodEnd.Value));
        }
        var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
        if (due.HasValue)
        {
            _Element("FchVenc", _Date(due.Value));
        }
        _Writer.WriteEndElement(); // !IdDoc

        _Writer.WriteStartElement("Emisor", Ns);
        _Element("RUTEmisor", Rut(d.SellerTaxRegistration));
        _Element("RznSocEmisor", _Cut(d.Seller.Name, 100));
        _Element("GiroEmisor", _Cut(d.Seller.Description, 80));
        if (!string.IsNullOrWhiteSpace(d.Seller.BranchID) && Regex.IsMatch(d.Seller.BranchID.Trim(), "^[0-9]{1,9}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            _Element("CdgSIISucur", d.Seller.BranchID);
        }
        _Element("DirOrigen", _Cut(_Street(d.Seller), 70));
        _Element("CmnaOrigen", _Cut(Comuna(d.Seller), 20));
        _Element("CiudadOrigen", _Cut(d.Seller.City, 20));
        _Writer.WriteEndElement(); // !Emisor

        _Writer.WriteStartElement("Receptor", Ns);
        var rut = Rut(d.BuyerTaxRegistration) ?? ConsumerRut;
        _Element("RUTRecep", rut);
        if ((d.Buyer != null) && (rut != ConsumerRut || !string.IsNullOrWhiteSpace(d.Buyer.Name)))
        {
            _Element("RznSocRecep", _Cut(d.Buyer.Name, 100));
            _Element("Contacto", _Cut(d.BuyerContact?.Name ?? d.BuyerContact?.PhoneNo, 80));
            _Element("CorreoRecep", _Cut(d.BuyerContact?.EmailAddress, 80));
            _Element("DirRecep", _Cut(_Street(d.Buyer), 70));
            _Element("CmnaRecep", _Cut(Comuna(d.Buyer), 20));
            _Element("CiudadRecep", _Cut(d.Buyer.City, 20));
        }
        _Writer.WriteEndElement(); // !Receptor

        _Writer.WriteStartElement("Totales", Ns);
        if (type == "39")
        {
            _Element("MntNeto", amounts.Net.ToString(CultureInfo.InvariantCulture));
        }
        if ((amounts.ExemptAmount != 0) || (type == "41"))
        {
            _Element("MntExe", amounts.ExemptAmount.ToString(CultureInfo.InvariantCulture));
        }
        if (type == "39")
        {
            _Element("IVA", amounts.Vat.ToString(CultureInfo.InvariantCulture));
        }
        _Element("MntTotal", amounts.Total.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteEndElement(); // !Totales
    } // !_WriteBoletaHeader()


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The RUT with check digit, without dots: 76086428-5
    /// </summary>
    internal static string Rut(IEnumerable<TaxRegistration> registrations)
    {
        return (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
            .Select(r => Regex.Replace((r.No ?? string.Empty).ToUpperInvariant(), @"^CL|[\s.]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .FirstOrDefault(IsValidRut);
    } // !Rut()


    /// <summary>
    /// Checks the format and the check digit (modulo 11) of a RUT
    /// </summary>
    internal static bool IsValidRut(string rut)
    {
        var match = Regex.Match(rut ?? string.Empty, "^([0-9]{1,8})-([0-9K])$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            return false;
        }
        var sum = 0;
        var factor = 2;
        var body = match.Groups[1].Value;
        for (var i = body.Length - 1; i >= 0; i--)
        {
            sum += (body[i] - '0') * factor;
            factor = factor == 7 ? 2 : factor + 1;
        }
        var check = 11 - (sum % 11);
        var expected = check switch
        {
            11 => "0",
            10 => "K",
            _ => check.ToString(CultureInfo.InvariantCulture)
        };
        return expected == match.Groups[2].Value;
    } // !IsValidRut()


    /// <summary>
    /// The economic activity codes (Acteco): up to four six digit codes in SellerActivityCode, separated by commas or spaces
    /// </summary>
    internal static IEnumerable<string> ActivityCodes(InvoiceDescriptor d) => (d.SellerActivityCode ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
        .Select(c => c.Trim()).Where(c => Regex.IsMatch(c, "^[0-9]{5,6}$", RegexOptions.None, TimeSpan.FromSeconds(1))).Take(4);


    /// <summary>
    /// The comuna: AddressLine3, else the city
    /// </summary>
    internal static string Comuna(Party party) => string.IsNullOrWhiteSpace(party?.AddressLine3) ? party?.City?.Trim() : party.AddressLine3.Trim();


    private static string _Street(Party party) => string.Join(" ", new[] { party?.Street, party?.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));


    /// <summary>
    /// Whether a line is exempt (true), taxable at 19 % (false), or not supported (null)
    /// </summary>
    internal static bool? Exempt(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent == VatRate => false,
        TaxCategoryCodes.E or TaxCategoryCodes.Z or TaxCategoryCodes.O or TaxCategoryCodes.G when item.TaxPercent == 0m => true,
        _ => null
    };


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in _Items(d))
        {
            no++;
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var discount = _Peso(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var surcharge = _Peso(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                Price = price,
                Discount = discount,
                Surcharge = surcharge,
                Amount = _Peso(item.BilledQuantity * price) - discount + surcharge,
                IsExempt = Exempt(item) == true
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The document allowances (D) and charges (R) in pesos, and whether they apply to exempt amounts
    /// </summary>
    internal static List<(bool Charge, string Reason, long Amount, bool Exempt)> DocumentCharges(InvoiceDescriptor d)
    {
        var result = new List<(bool, string, long, bool)>();
        foreach (var charge in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Where(c => c.ActualAmount != 0m))
        {
            var exempt = (charge.Tax?.CategoryCode ?? TaxCategoryCodes.S) is TaxCategoryCodes.E or TaxCategoryCodes.Z or TaxCategoryCodes.O or TaxCategoryCodes.G;
            result.Add((charge.ChargeIndicator, string.IsNullOrWhiteSpace(charge.Reason) ? (charge.ChargeIndicator ? "Recargo" : "Descuento") : charge.Reason, _Peso(charge.ActualAmount), exempt));
        }
        return result;
    } // !DocumentCharges()


    internal static Amounts Totals(InvoiceDescriptor d, List<Line> lines, string type)
    {
        var charges = DocumentCharges(d);
        long adjust(bool exempt) => charges.Where(c => c.Exempt == exempt).Sum(c => c.Charge ? c.Amount : -c.Amount);
        var net = IsExemptType(type) ? 0 : lines.Where(l => !l.IsExempt).Sum(l => l.Amount) + adjust(false);
        var exempt = lines.Where(l => l.IsExempt || IsExemptType(type)).Sum(l => l.Amount) + adjust(true) + (IsExemptType(type) ? adjust(false) : 0);
        var vat = _Peso(net * VatRate / 100m);
        return new Amounts { Net = net, ExemptAmount = exempt, Vat = vat, Total = net + exempt + vat };
    } // !Totals()


    /// <summary>
    /// The references: the type (TpoDocRef), folio, date, code (CodRef: 1 cancels, 2 corrects text, 3 corrects amounts) and reason
    /// </summary>
    internal static IEnumerable<(string Type, string Folio, DateTime Date, string Code, string Reason)> References(InvoiceDescriptor d)
    {
        var reason = d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        var code = d.CreditNoteReasonCode?.Trim() is "1" or "2" or "3" ? d.CreditNoteReasonCode.Trim() : (d.Type == InvoiceType.Invoice ? null : "3");
        foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            var type = reference.TypeCode switch
            {
                InvoiceType.CreditNote => "61",
                InvoiceType.DebitNote => "56",
                _ => "33"
            };
            yield return (type, reference.ID.Trim(), reference.IssueDateTime ?? DateTime.MinValue, code, reason);
        }
        if (!string.IsNullOrWhiteSpace(d.OrderNo))
        {
            yield return ("801", d.OrderNo.Trim(), d.OrderDate ?? d.InvoiceDate.Value, null, null);
        }
    } // !References()


    internal static string PaymentMethod(InvoiceDescriptor d) => d.PaymentMeans?.TypeCode switch
    {
        PaymentMeansTypeCodes.InCash => "EF",
        PaymentMeansTypeCodes.Cheque => "CH",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "TC",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "PE",
        null => null,
        _ => "OT"
    };


    /// <summary>
    /// The unit: UN pieces, KG, LT, MT, HR, else the UN/ECE code if it has at most four characters
    /// </summary>
    internal static string Unit(QuantityCodes? code)
    {
        var unit = code switch
        {
            QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => "UN",
            QuantityCodes.KGM => "KG",
            QuantityCodes.LTR => "LT",
            QuantityCodes.MTR => "MT",
            QuantityCodes.HUR => "HR",
            null => null,
            _ => code.Value.EnumToString()
        };
        return (unit != null) && (unit.Length <= 4) ? unit : null;
    } // !Unit()


    private void _WriteLine(Line line, string type)
    {
        var item = line.Item;
        _Writer.WriteStartElement("Detalle", Ns);
        _Element("NroLinDet", line.LineNo.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("CdgItem", Ns);
            _Element("TpoCodigo", "INT1");
            _Element("VlrCodigo", _Cut(item.SellerAssignedID, 35));
            _Writer.WriteEndElement();
        }
        if (line.IsExempt && !IsExemptType(type))
        {
            _Element("IndExe", "1");
        }
        _Element("NmbItem", _Cut(item.Name, 80));
        _Element("DscItem", _Cut(item.Description, 1000));
        _Element("QtyItem", _Decimal(item.BilledQuantity));
        _Element("UnmdItem", Unit(item.UnitCode));
        if (line.Price > 0m)
        {
            _Element("PrcItem", _Decimal(line.Price));
        }
        if (line.Discount > 0)
        {
            _Element("DescuentoMonto", line.Discount.ToString(CultureInfo.InvariantCulture));
        }
        if (line.Surcharge > 0)
        {
            _Element("RecargoMonto", line.Surcharge.ToString(CultureInfo.InvariantCulture));
        }
        _Element("MontoItem", line.Amount.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteEndElement(); // !Detalle
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static long _Peso(decimal value) => (long)Math.Round(value, 0, MidpointRounding.AwayFromZero);
    private static string _Decimal(decimal value) => Math.Round(value, 6, MidpointRounding.AwayFromZero).ToString("0.######", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorDteWriter
