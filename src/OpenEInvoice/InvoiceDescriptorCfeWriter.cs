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
/// Writes the Uruguayan electronic tax receipt (comprobante fiscal electrónico, CFE) of the Dirección General Impositiva (DGI):
/// e-Factura (111) and e-Ticket (101) with their credit (112, 102) and debit notes (113, 103), without the signature
/// </summary>
internal class InvoiceDescriptorCfeWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://cfe.dgi.gub.uy";
#pragma warning restore S5332

    /// <summary>
    /// The minimum (10 %) and basic (22 %) VAT rates
    /// </summary>
    internal const decimal MinimumRate = 10m;
    internal const decimal BasicRate = 22m;

    internal static readonly string[] Types = ["101", "102", "103", "111", "112", "113"];

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts and its billing indicator (1 exempt, 2 minimum rate, 3 basic rate)
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public decimal Price;
        public decimal Discount;
        public decimal Surcharge;
        public decimal Amount;
        public string BillingIndicator;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.CfeUruguay)
        {
            throw new UnsupportedException($"The CFE writer only writes format {ZUGFeRDFormats.CfeUruguay}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var ticket = type.StartsWith("10", StringComparison.Ordinal);
        var (series, number) = Number(d.InvoiceNo).Value;
        var lines = Lines(d);
        var charges = DocumentCharges(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("CFE", Ns);
            _Writer.WriteAttributeString("version", "1.0");
            _Writer.WriteStartElement(ticket ? "eTck" : "eFact", Ns);
            _Element("TmstFirma", d.InvoiceDate.Value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "-03:00");
            _Writer.WriteStartElement("Encabezado", Ns);

            _Writer.WriteStartElement("IdDoc", Ns);
            _Element("TipoCFE", type);
            _Element("Serie", series);
            _Element("Nro", number);
            _Element("FchEmis", _Date(d.InvoiceDate.Value));
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
            {
                _Element("PeriodoDesde", _Date(d.BillingPeriodStart.Value));
                _Element("PeriodoHasta", _Date(d.BillingPeriodEnd.Value));
            }
            var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
            var credit = due.HasValue && (due.Value.Date > d.InvoiceDate.Value.Date);
            _Element("FmaPago", credit ? "2" : "1");
            if (credit)
            {
                _Element("FchVenc", _Date(due.Value));
            }
            _Writer.WriteEndElement(); // !IdDoc

            _Writer.WriteStartElement("Emisor", Ns);
            _Element("RUCEmisor", Rut(d.SellerTaxRegistration));
            _Element("RznSoc", _Cut(d.Seller.Name, 150));
            _Element("NomComercial", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName, 30));
            _Element("GiroEmis", _Cut(d.Seller.Description, 60));
            _Element("CorreoEmisor", _Cut(d.SellerContact?.EmailAddress, 80));
            _Element("CdgDGISucur", d.Seller.BranchID.Trim());
            _Element("DomFiscal", _Cut(_Street(d.Seller), 70));
            _Element("Ciudad", _Cut(d.Seller.City, 30));
            _Element("Departamento", _Cut(_Department(d.Seller), 30));
            _Writer.WriteEndElement(); // !Emisor

            var buyer = Buyer(d);
            if (buyer.Type != null)
            {
                _Writer.WriteStartElement("Receptor", Ns);
                _Element("TipoDocRecep", buyer.Type);
                _Element("CodPaisRecep", buyer.Country);
                if (buyer.Type is "2" or "3")
                {
                    _Element("DocRecep", buyer.Number);
                }
                else
                {
                    _Element("DocRecepExt", _Cut(buyer.Number, 20));
                }
                _Element("RznSocRecep", _Cut(d.Buyer.Name, 150));
                _Element("DirRecep", _Cut(_Street(d.Buyer), 70));
                _Element("CiudadRecep", _Cut(d.Buyer.City, 30));
                _Element("DeptoRecep", _Cut(d.Buyer.CountrySubdivisionName, 30));
                if (buyer.Country != "UY")
                {
                    _Element("PaisRecep", _Cut(d.Buyer.Country?.EnumToString(), 30));
                }
                if (Regex.IsMatch(d.Buyer.Postcode?.Trim() ?? string.Empty, "^[0-9]{1,5}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
                {
                    _Element("CP", d.Buyer.Postcode.Trim());
                }
                _Element("CompraID", _Cut(d.OrderNo, 50));
                _Writer.WriteEndElement(); // !Receptor
            }

            _WriteTotals(d, lines, charges);
            _Writer.WriteEndElement(); // !Encabezado

            _Writer.WriteStartElement("Detalle", Ns);
            foreach (var line in lines)
            {
                _WriteLine(line);
            }
            _Writer.WriteEndElement(); // !Detalle

            if (charges.Count > 0)
            {
                _Writer.WriteStartElement("DscRcgGlobal", Ns);
                var no = 0;
                foreach (var (charge, reason, amount, indicator) in charges)
                {
                    no++;
                    _Writer.WriteStartElement("DRG_Item", Ns);
                    _Element("NroLinDR", no.ToString(CultureInfo.InvariantCulture));
                    _Element("TpoMovDR", charge ? "R" : "D");
                    _Element("TpoDR", "1");
                    _Element("GlosaDR", _Cut(reason, 50));
                    _Element("ValorDR", _Amount(amount));
                    _Element("IndFactDR", indicator);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !DscRcgGlobal
            }

            if (PaymentText(d.PaymentMeans?.TypeCode) is { } payment)
            {
                _Writer.WriteStartElement("MediosPago", Ns);
                _Writer.WriteStartElement("MedioPago", Ns);
                _Element("NroLinMP", "1");
                _Element("GlosaMP", payment);
                var paid = _Totals(lines, charges);
                _Element("ValorPago", _Amount(paid.Total + paid.NotBillable));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement(); // !MediosPago
            }

            var references = References(d).ToList();
            if (references.Count > 0)
            {
                _Writer.WriteStartElement("Referencia", Ns);
                var no = 0;
                foreach (var reference in references)
                {
                    no++;
                    _Writer.WriteStartElement("Referencia", Ns);
                    _Element("NroLinRef", no.ToString(CultureInfo.InvariantCulture));
                    _Element("TpoDocRef", reference.Type);
                    _Element("Serie", reference.Series);
                    _Element("NroCFERef", reference.Number);
                    _Element("RazonRef", _Cut(reference.Reason, 90));
                    _Element("FechaCFEref", reference.Date.HasValue ? _Date(reference.Date.Value) : null);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !Referencia
            }

            var authorization = d.NumberingAuthorization;
            _Writer.WriteStartElement("CAEData", Ns);
            _Element("CAE_ID", authorization.ID.Trim());
            _Element("DNro", authorization.From.Value.ToString(CultureInfo.InvariantCulture));
            _Element("HNro", authorization.To.Value.ToString(CultureInfo.InvariantCulture));
            _Element("FecVenc", _Date(authorization.EndDate.Value));
            _Writer.WriteEndElement(); // !CAEData

            _Writer.WriteEndElement(); // !eFact, eTck
            _Writer.WriteEndElement(); // !CFE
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
            return $"The CFE writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue || (Number(d.InvoiceNo) == null))
        {
            return "A CFE needs its date and its series and number (A-1234567: one or two letters, at most seven digits).";
        }
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) < 0))
        {
            return "The CFE type (BusinessProcess) must be 101, 102, 103 (e-Ticket) or 111, 112, 113 (e-Factura).";
        }
        var type = TypeOf(d);
        var expected = d.Type switch
        {
            InvoiceType.CreditNote => '2',
            InvoiceType.DebitNote => '3',
            _ => '1'
        };
        if (type[2] != expected)
        {
            return $"The CFE type {type} does not match a {d.Type}.";
        }
        if ((type[1] == '1') && (Buyer(d).Type != "2"))
        {
            return "An e-Factura needs a receiver with a Uruguayan RUT (tax registration FC or VA, 12 digits); write an e-Ticket otherwise.";
        }
        if ((d.Currency != CurrencyCodes.UYU) && !(d.TaxExchangeRate > 0m))
        {
            return "A currency other than Uruguayan pesos (UYU) needs the exchange rate (TaxExchangeRate, pesos per unit).";
        }
        if ((Rut(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The issuer needs its RUT (tax registration FC or VA, 12 digits) and its name.";
        }
        if (!Regex.IsMatch(d.Seller.BranchID?.Trim() ?? string.Empty, "^[0-9]{1,4}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || string.IsNullOrWhiteSpace(_Street(d.Seller)) || string.IsNullOrWhiteSpace(d.Seller.City))
        {
            return "The issuer needs its DGI branch code (Seller.BranchID), its address and its city.";
        }
        var authorization = d.NumberingAuthorization;
        if (!Regex.IsMatch(authorization?.ID?.Trim() ?? string.Empty, "^[0-9]{11}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || !authorization.From.HasValue || !authorization.To.HasValue || !authorization.EndDate.HasValue)
        {
            return "A CFE carries the authorization of its number range by the DGI (NumberingAuthorization: the 11 digit CAE number, From, To and EndDate).";
        }
        var number = long.Parse(Number(d.InvoiceNo).Value.Number, CultureInfo.InvariantCulture);
        if ((number < authorization.From.Value) || (number > authorization.To.Value))
        {
            return "The number of the CFE lies outside its authorized range (NumberingAuthorization From and To).";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > (type[1] == '1' ? 200 : 700)))
        {
            return "A CFE has 1 to 200 (e-Factura) or 700 (e-Ticket) lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a name, a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => Indicator(l.TaxCategoryCode, l.TaxPercent) == null))
        {
            return "The VAT of a line is 22 % (basic rate), 10 % (minimum rate), exempt (E, Z at 0 %) or, not billable, outside the scope (O).";
        }
        if (DocumentCharges(d).Any(c => c.Indicator == null))
        {
            return "The VAT of a document allowance or charge is 22 %, 10 %, exempt or outside the scope.";
        }
        if ((type[2] != '1') && !References(d).Any())
        {
            return "A credit or debit note refers to the CFE it modifies (AddInvoiceReferencedDocument with its series and number, A-1234).";
        }
        if (_Totals(Lines(d), DocumentCharges(d)).Total < 0m)
        {
            return "The total of a CFE must not be negative.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The CFE type: BusinessProcess if given, else e-Factura (11x) for a receiver with RUT and e-Ticket (10x) otherwise
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d)
    {
        var process = d.BusinessProcess?.Trim();
        if (!string.IsNullOrEmpty(process) && (Array.IndexOf(Types, process) >= 0))
        {
            return process;
        }
        var family = Buyer(d).Type == "2" ? "11" : "10";
        return family + d.Type switch
        {
            InvoiceType.CreditNote => "2",
            InvoiceType.DebitNote => "3",
            _ => "1"
        };
    } // !TypeOf()


    /// <summary>
    /// The series (one or two letters) and number (up to seven digits) of A-1234 or A1234
    /// </summary>
    internal static (string Series, string Number)? Number(string no)
    {
        var match = Regex.Match(no?.Trim() ?? string.Empty, "^([A-Z]{1,2}|[1-9][A-Z])[- ]?([0-9]{1,7})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success || (long.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) == 0))
        {
            return null;
        }
        return (match.Groups[1].Value, long.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
    } // !Number()


    internal static string Rut(IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
        .Select(r => Regex.Replace(r.No ?? string.Empty, @"^UY|[\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(r => Regex.IsMatch(r, "^[0-9]{12}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The receiver's document type (2 RUT, 3 cédula, 4 other), country and number
    /// </summary>
    internal static (string Type, string Country, string Number) Buyer(InvoiceDescriptor d)
    {
        if (d.Buyer == null)
        {
            return (null, null, null);
        }
        var country = d.Buyer.Country?.EnumToString() ?? "UY";
        if ((country == "UY") && (Rut(d.BuyerTaxRegistration) is { } rut))
        {
            return ("2", "UY", rut);
        }
        var registered = (d.BuyerTaxRegistration ?? []).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r)) ?? d.Buyer.ID?.ID?.Trim();
        if (string.IsNullOrEmpty(registered))
        {
            return (null, null, null);
        }
        var digits = Regex.Replace(registered, @"[\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if ((country == "UY") && Regex.IsMatch(digits, "^[0-9]{7,8}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return ("3", "UY", digits);
        }
        return ("4", country.Length == 2 ? country : "UY", registered);
    } // !Buyer()


    private static string _Street(Party party) => string.Join(" ", new[] { party?.Street, party?.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));


    private static string _Department(Party party) => string.IsNullOrWhiteSpace(party?.CountrySubdivisionName) ? party?.City : party.CountrySubdivisionName;


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The billing indicator: 1 exempt, 2 minimum rate (10 %), 3 basic rate (22 %), 6 not billable (outside the scope, not part of the total), null if not supported
    /// </summary>
    internal static string Indicator(TaxCategoryCodes? category, decimal percent) => (category ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when percent == BasicRate => "3",
        TaxCategoryCodes.S when percent == MinimumRate => "2",
        TaxCategoryCodes.E or TaxCategoryCodes.Z when percent == 0m => "1",
        TaxCategoryCodes.O when percent == 0m => "6",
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
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var surcharge = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                Price = price,
                Discount = discount,
                Surcharge = surcharge,
                Amount = _Round(item.BilledQuantity * price) - discount + surcharge,
                BillingIndicator = Indicator(item.TaxCategoryCode, item.TaxPercent)
            });
        }
        return lines;
    } // !Lines()


    internal static List<(bool Charge, string Reason, decimal Amount, string Indicator)> DocumentCharges(InvoiceDescriptor d) =>
    [
        .. d.GetTradeAllowances()
            .Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Where(c => c.ActualAmount != 0m)
            .Select(c => (c.ChargeIndicator,
                string.IsNullOrWhiteSpace(c.Reason) ? (c.ChargeIndicator ? "Recargo" : "Descuento") : c.Reason,
                _Round(c.ActualAmount), Indicator(c.Tax?.CategoryCode, c.Tax?.Percent ?? 0m)))
    ];


    /// <summary>
    /// The totals: exempt, net at the minimum and basic rate, their VAT, the total and the amount not billed
    /// </summary>
    private static (decimal Exempt, decimal NetMinimum, decimal NetBasic, decimal VatMinimum, decimal VatBasic, decimal Total, decimal NotBillable) _Totals(List<Line> lines,
        List<(bool Charge, string Reason, decimal Amount, string Indicator)> charges)
    {
        decimal net(string indicator) => lines.Where(l => l.BillingIndicator == indicator).Sum(l => l.Amount)
            + charges.Where(c => c.Indicator == indicator).Sum(c => c.Charge ? c.Amount : -c.Amount);
        var exempt = net("1");
        var minimum = net("2");
        var basic = net("3");
        var vatMinimum = _Round(minimum * MinimumRate / 100m);
        var vatBasic = _Round(basic * BasicRate / 100m);
        return (exempt, minimum, basic, vatMinimum, vatBasic, exempt + minimum + basic + vatMinimum + vatBasic, net("6"));
    } // !_Totals()


    /// <summary>
    /// The references: type, series, number, reason and date of the modified CFE
    /// </summary>
    internal static IEnumerable<(string Type, string Series, string Number, string Reason, DateTime? Date)> References(InvoiceDescriptor d)
    {
        var reason = d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        var family = TypeOf(d).Substring(0, 2);
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            if (Number(reference.ID) is not { } number)
            {
                continue;
            }
            var kind = reference.TypeCode switch
            {
                InvoiceType.CreditNote => "2",
                InvoiceType.DebitNote => "3",
                _ => "1"
            };
            yield return (family + kind, number.Series, number.Number, reason, reference.IssueDateTime);
        }
    } // !References()


    /// <summary>
    /// The description of the means of payment (GlosaMP)
    /// </summary>
    internal static string PaymentText(PaymentMeansTypeCodes? code) => code switch
    {
        null => null,
        PaymentMeansTypeCodes.InCash => "Efectivo",
        PaymentMeansTypeCodes.Cheque => "Cheque",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard => "Tarjeta de crédito",
        PaymentMeansTypeCodes.DebitCard => "Tarjeta de débito",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "Transferencia bancaria",
        _ => "Otro"
    };


    /// <summary>
    /// The unit (at most four characters): Unid, KG, LT, MT, H, else the UN/ECE code
    /// </summary>
    internal static string Unit(QuantityCodes? code)
    {
        var unit = code switch
        {
            null or QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => "Unid",
            QuantityCodes.KGM => "KG",
            QuantityCodes.LTR => "LT",
            QuantityCodes.MTR => "MT",
            QuantityCodes.HUR => "H",
            _ => code.Value.EnumToString()
        };
        return unit.Length <= 4 ? unit : "N/A";
    } // !Unit()


    private void _WriteTotals(InvoiceDescriptor d, List<Line> lines, List<(bool Charge, string Reason, decimal Amount, string Indicator)> charges)
    {
        var totals = _Totals(lines, charges);
        _Writer.WriteStartElement("Totales", Ns);
        _Element("TpoMoneda", d.Currency.EnumToString());
        if (d.Currency != CurrencyCodes.UYU)
        {
            _Element("TpoCambio", Math.Round(d.TaxExchangeRate.Value, 3, MidpointRounding.AwayFromZero).ToString("0.000", CultureInfo.InvariantCulture));
        }
        var hasExempt = lines.Any(l => l.BillingIndicator == "1") || charges.Any(c => c.Indicator == "1");
        var hasMinimum = lines.Any(l => l.BillingIndicator == "2") || charges.Any(c => c.Indicator == "2");
        var hasBasic = lines.Any(l => l.BillingIndicator == "3") || charges.Any(c => c.Indicator == "3");
        if (hasExempt)
        {
            _Element("MntNoGrv", _Amount(totals.Exempt));
        }
        if (hasMinimum)
        {
            _Element("MntNetoIvaTasaMin", _Amount(totals.NetMinimum));
        }
        if (hasBasic)
        {
            _Element("MntNetoIVATasaBasica", _Amount(totals.NetBasic));
        }
        if (hasMinimum)
        {
            _Element("IVATasaMin", MinimumRate.ToString("0.000", CultureInfo.InvariantCulture));
        }
        if (hasBasic)
        {
            _Element("IVATasaBasica", BasicRate.ToString("0.000", CultureInfo.InvariantCulture));
        }
        if (hasMinimum)
        {
            _Element("MntIVATasaMin", _Amount(totals.VatMinimum));
        }
        if (hasBasic)
        {
            _Element("MntIVATasaBasica", _Amount(totals.VatBasic));
        }
        _Element("MntTotal", _Amount(totals.Total));
        _Element("CantLinDet", lines.Count.ToString(CultureInfo.InvariantCulture));
        if (lines.Any(l => l.BillingIndicator == "6") || charges.Any(c => c.Indicator == "6"))
        {
            _Element("MontoNF", _Amount(totals.NotBillable));
        }
        _Element("MntPagar", _Amount(totals.Total + totals.NotBillable));
        _Writer.WriteEndElement(); // !Totales
    } // !_WriteTotals()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("Item", Ns);
        _Element("NroLinDet", line.LineNo.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("CodItem", Ns);
            _Element("TpoCod", "INT1");
            _Element("Cod", _Cut(item.SellerAssignedID, 35));
            _Writer.WriteEndElement();
        }
        _Element("IndFact", line.BillingIndicator);
        _Element("NomItem", _Cut(item.Name, 80));
        _Element("DscItem", _Cut(item.Description, 1000));
        _Element("Cantidad", Math.Round(item.BilledQuantity, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture));
        _Element("UniMed", Unit(item.UnitCode));
        _Element("PrecioUnitario", Math.Round(line.Price, 6, MidpointRounding.AwayFromZero).ToString("0.00####", CultureInfo.InvariantCulture));
        if (line.Discount != 0m)
        {
            _Element("DescuentoMonto", _Amount(line.Discount));
        }
        if (line.Surcharge != 0m)
        {
            _Element("RecargoMnt", _Amount(line.Surcharge));
        }
        _Element("MontoItem", _Amount(line.Amount));
        _Writer.WriteEndElement(); // !Item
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
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorCfeWriter
