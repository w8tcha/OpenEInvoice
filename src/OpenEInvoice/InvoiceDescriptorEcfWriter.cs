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
/// Writes the electronic tax voucher (e-CF, version 1.0) of the Dirección General de Impuestos Internos (DGII) of the Dominican Republic:
/// factura de crédito fiscal (31), factura de consumo (32), nota de débito (33) and nota de crédito (34), without the signature
/// </summary>
internal class InvoiceDescriptorEcfWriter : IInvoiceDescriptorWriter
{
    /// <summary>
    /// The ITBIS rates (percent): ITBIS1, ITBIS2, ITBIS3
    /// </summary>
    internal const decimal Rate1 = 18m;
    internal const decimal Rate2 = 16m;

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its billing indicator and amounts in the voucher currency
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string BillingIndicator;
        public decimal Price;
        public decimal Discount;
        public decimal Charge;
        public decimal Amount;
    }


    /// <summary>
    /// The totals in the voucher currency
    /// </summary>
    internal sealed class Totals
    {
        public decimal Taxable1;
        public decimal Taxable2;
        public decimal Taxable3;
        public decimal Exempt;
        public decimal Vat1;
        public decimal Vat2;
        public decimal NotBillable;
        public decimal TaxableTotal => Taxable1 + Taxable2 + Taxable3;
        public decimal VatTotal => Vat1 + Vat2;
        public decimal Total => TaxableTotal + Exempt + VatTotal;
        public bool Has1;
        public bool Has2;
        public bool Has3;
        public bool HasExempt;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.EcfDominicanRepublic)
        {
            throw new UnsupportedException($"The e-CF writer only writes format {ZUGFeRDFormats.EcfDominicanRepublic}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var foreign = d.Currency != CurrencyCodes.DOP;
        var rate = foreign ? d.TaxExchangeRate.Value : 1m;
        var lines = Lines(d, 1m);
        var totals = Sum(d, lines, 1m);
        var local = foreign ? Lines(d, rate) : lines;
        var localTotals = foreign ? Sum(d, local, rate) : totals;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("ECF");
            _Writer.WriteStartElement("Encabezado");
            _Element("Version", "1.0");

            _Writer.WriteStartElement("IdDoc");
            _Element("TipoeCF", type);
            _Element("eNCF", Encf(d));
            if (type == "34")
            {
                var reference = Reference(d);
                _Element("IndicadorNotaCredito", (d.InvoiceDate.Value.Date - reference.Date.Date).TotalDays > 30 ? "1" : "0");
            }
            else if (type is "31" or "33")
            {
                _Element("FechaVencimientoSecuencia", _Date(d.NumberingAuthorization.EndDate.Value));
            }
            _Element("IndicadorMontoGravado", "0");
            _Element("TipoIngresos", "01");
            var due = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue && (t.Value.Date > d.InvoiceDate.Value.Date));
            _Element("TipoPago", due.HasValue ? "2" : "1");
            if (due.HasValue)
            {
                _Element("FechaLimitePago", _Date(due.Value));
            }
            if ((type != "34") && (PaymentForm(d.PaymentMeans?.TypeCode) is { } form))
            {
                _Writer.WriteStartElement("TablaFormasPago");
                _Writer.WriteStartElement("FormaDePago");
                _Element("FormaPago", form);
                _Element("MontoPago", _Amount(localTotals.Total));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement(); // !TablaFormasPago
            }
            _Writer.WriteEndElement(); // !IdDoc

            _Writer.WriteStartElement("Emisor");
            _Element("RNCEmisor", Rnc(d.SellerTaxRegistration));
            _Element("RazonSocialEmisor", _Cut(d.Seller.Name, 150));
            _Element("NombreComercial", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName, 150));
            _Element("Sucursal", _Cut(d.Seller.BranchID, 20));
            _Element("DireccionEmisor", _Cut(_Street(d.Seller), 100));
            _Element("Municipio", _Code(d.Seller.City));
            _Element("Provincia", _Code(d.Seller.CountrySubdivisionName));
            _Element("CorreoEmisor", _Cut(d.SellerContact?.EmailAddress, 80));
            _Element("FechaEmision", _Date(d.InvoiceDate.Value));
            _Writer.WriteEndElement(); // !Emisor

            if ((type is "31" or "32") || _HasBuyer(d))
            {
                _Writer.WriteStartElement("Comprador");
                var buyerRnc = Rnc(d.BuyerTaxRegistration);
                if (buyerRnc != null)
                {
                    _Element("RNCComprador", buyerRnc);
                }
                else if (Foreign(d) is { } foreignId)
                {
                    _Element("IdentificadorExtranjero", foreignId);
                }
                _Element("RazonSocialComprador", _Cut(d.Buyer?.Name, 150));
                _Element("CorreoComprador", _Cut(d.BuyerContact?.EmailAddress, 80));
                _Element("DireccionComprador", _Cut(_Street(d.Buyer), 100));
                _Element("MunicipioComprador", _Code(d.Buyer?.City));
                _Element("ProvinciaComprador", _Code(d.Buyer?.CountrySubdivisionName));
                if (!string.IsNullOrWhiteSpace(d.OrderNo))
                {
                    if (d.OrderDate.HasValue)
                    {
                        _Element("FechaOrdenCompra", _Date(d.OrderDate.Value));
                    }
                    _Element("NumeroOrdenCompra", _Cut(d.OrderNo, 20));
                }
                _Writer.WriteEndElement(); // !Comprador
            }

            _Writer.WriteStartElement("Totales");
            _WriteTotals(localTotals, string.Empty);
            if (localTotals.NotBillable != 0m)
            {
                _Element("MontoNoFacturable", _Amount(localTotals.NotBillable));
            }
            _Writer.WriteEndElement(); // !Totales

            if (foreign)
            {
                _Writer.WriteStartElement("OtraMoneda");
                _Element("TipoMoneda", d.Currency.EnumToString());
                _Element("TipoCambio", rate.ToString("0.####", CultureInfo.InvariantCulture));
                _WriteTotals(totals, "OtraMoneda");
                _Writer.WriteEndElement(); // !OtraMoneda
            }
            _Writer.WriteEndElement(); // !Encabezado

            _Writer.WriteStartElement("DetallesItems");
            for (var i = 0; i < local.Count; i++)
            {
                _WriteLine(i + 1, local[i], foreign ? lines[i] : null);
            }
            _Writer.WriteEndElement(); // !DetallesItems

            var adjustments = _Adjustments(d);
            if (adjustments.Count > 0)
            {
                _Writer.WriteStartElement("DescuentosORecargos");
                var no = 0;
                foreach (var (charge, indicator) in adjustments)
                {
                    no++;
                    _Writer.WriteStartElement("DescuentoORecargo");
                    _Element("NumeroLinea", no.ToString(CultureInfo.InvariantCulture));
                    _Element("TipoAjuste", charge.ChargeIndicator ? "R" : "D");
                    _Element("DescripcionDescuentooRecargo", _Cut(charge.Reason, 45));
                    _Element("TipoValor", "$");
                    _Element("MontoDescuentooRecargo", _Amount(_Round(charge.ActualAmount * rate)));
                    if (foreign)
                    {
                        _Element("MontoDescuentooRecargoOtraMoneda", _Amount(_Round(charge.ActualAmount)));
                    }
                    _Element("IndicadorFacturacionDescuentooRecargo", indicator);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !DescuentosORecargos
            }

            if (type is "33" or "34")
            {
                var reference = Reference(d);
                _Writer.WriteStartElement("InformacionReferencia");
                _Element("NCFModificado", reference.Ncf);
                _Element("FechaNCFModificado", _Date(reference.Date));
                _Element("CodigoModificacion", ModificationCode(d));
                _Element("RazonModificacion", _Cut(d.Notes.Select(n => n.Content).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)), 90));
                _Writer.WriteEndElement(); // !InformacionReferencia
            }

            _Element("FechaHoraFirma", d.InvoiceDate.Value.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture));
            _Writer.WriteEndElement(); // !ECF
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
            return $"The e-CF writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "An e-CF needs its date.";
        }
        if (Encf(d) == null)
        {
            return "The invoice number is the e-NCF (E, the type 31 to 34 that fits the document and buyer, and 10 digits, e.g. E310000000001) or its sequence number of up to 10 digits.";
        }
        var type = TypeOf(d);
        if ((type is "31" or "33") && (d.NumberingAuthorization?.EndDate == null))
        {
            return "The expiry of the e-NCF sequence authorized by the DGII is needed on types 31 and 33 (NumberingAuthorization.EndDate).";
        }
        if ((Rnc(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(_Street(d.Seller)))
        {
            return "The issuer needs its RNC (9 digits, or a cédula of 11 digits; tax registration FC or VA), its name and its address.";
        }
        if ((type == "31") && ((Rnc(d.BuyerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Buyer?.Name)))
        {
            return "A factura de crédito fiscal (31) needs the buyer's RNC and name.";
        }
        if ((d.Currency != CurrencyCodes.DOP) && ((_Currencies.IndexOf(d.Currency.EnumToString()) < 0) || !(d.TaxExchangeRate is > 0m and < 1000m)))
        {
            return "A voucher in another currency than pesos (DOP) needs a currency the DGII lists (USD, EUR, CAD, GBP, ...) and its exchange rate (TaxExchangeRate, pesos per unit).";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "An e-CF needs at least one line.";
        }
        if (items.Count > 1000)
        {
            return "An e-CF has at most 1000 lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a name, a positive quantity and a price; notes are written with positive amounts.";
        }
        if (items.Any(l => Indicator(l.TaxCategoryCode, l.TaxPercent) == null))
        {
            return "The ITBIS of a line is 18 % or 16 % (category S), 0 % (Z), exempt (E at 0 %) or not billable (O).";
        }
        if (_Adjustments(d).Any(a => a.Indicator == null))
        {
            return "The ITBIS of a document allowance or charge is 18 %, 16 %, 0 % or exempt.";
        }
        if (d.GetTradeAllowances().Count() + d.GetTradeCharges().Count() > 20)
        {
            return "An e-CF has at most 20 document allowances and charges.";
        }
        var totals = Sum(d, Lines(d, 1m), 1m);
        if (Lines(d, 1m).Any(l => l.Amount < 0m) || totals.Taxable1 < 0m || totals.Taxable2 < 0m || totals.Taxable3 < 0m || totals.Exempt < 0m)
        {
            return "The discounts must not exceed the amounts they reduce.";
        }
        if (type is "33" or "34")
        {
            var reference = Reference(d);
            if ((reference.Ncf == null) || (reference.Date == DateTime.MinValue))
            {
                return "A credit or debit note refers to the modified voucher (AddInvoiceReferencedDocument with its NCF or e-NCF, 11 to 19 characters, and its date).";
            }
        }
        return null;
    } // !_Check()


    private static readonly List<string> _Currencies = ["BRL", "CAD", "CHF", "CHY", "XDR", "DKK", "EUR", "GBP", "JPY", "NOK", "SCP", "SEK", "USD", "VEF", "HTG", "MXN", "COP"];


    /// <summary>
    /// The voucher type: that of an e-NCF given as invoice number, else 34 for credit notes, 33 for debit notes,
    /// 31 for invoices to a buyer with RNC and 32 otherwise
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d)
    {
        var match = Regex.Match(d.InvoiceNo?.Trim().ToUpperInvariant() ?? string.Empty, "^E(3[1-4])[0-9]{10}$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (match.Success)
        {
            return match.Groups[1].Value;
        }
        return d.Type switch
        {
            InvoiceType.CreditNote => "34",
            InvoiceType.DebitNote => "33",
            _ => Rnc(d.BuyerTaxRegistration) != null ? "31" : "32"
        };
    } // !TypeOf()


    /// <summary>
    /// The e-NCF: the invoice number if it is one of the type of the document, else E, the type and the sequence number
    /// </summary>
    internal static string Encf(InvoiceDescriptor d)
    {
        var no = d.InvoiceNo?.Trim().ToUpperInvariant() ?? string.Empty;
        var type = TypeOf(d);
        var expected = d.Type switch
        {
            InvoiceType.CreditNote => new[] { "34" },
            InvoiceType.DebitNote => ["33"],
            _ => ["31", "32"]
        };
        if (Array.IndexOf(expected, type) < 0)
        {
            return null;
        }
        if (Regex.IsMatch(no, "^E3[1-4][0-9]{10}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return no;
        }
        return Regex.IsMatch(no, "^[0-9]{1,10}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (no.TrimStart('0').Length > 0) ? "E" + type + no.PadLeft(10, '0') : null;
    } // !Encf()


    /// <summary>
    /// The RNC (9 digits) or cédula (11 digits)
    /// </summary>
    internal static string Rnc(IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
        .Select(r => Regex.Replace(r.No ?? string.Empty, @"^DO|[\s.-]", string.Empty, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(r => Regex.IsMatch(r, "^([0-9]{9}|[0-9]{11})$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The identification of a foreign buyer (up to 20 characters)
    /// </summary>
    internal static string Foreign(InvoiceDescriptor d)
    {
        if ((d.Buyer?.Country == null) || (d.Buyer.Country == CountryCodes.DO))
        {
            return null;
        }
        var id = (d.BuyerTaxRegistration ?? []).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r)) ?? d.Buyer.ID?.ID?.Trim();
        return _Cut(id, 20);
    } // !Foreign()


    private static bool _HasBuyer(InvoiceDescriptor d) => !string.IsNullOrWhiteSpace(d.Buyer?.Name) || (Rnc(d.BuyerTaxRegistration) != null) || (Foreign(d) != null);


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The billing indicator: 1 ITBIS 18 %, 2 ITBIS 16 %, 3 ITBIS 0 %, 4 exempt, 0 not billable; null if not supported
    /// </summary>
    internal static string Indicator(TaxCategoryCodes? category, decimal? percent) => (category ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when percent == Rate1 => "1",
        TaxCategoryCodes.S when percent == Rate2 => "2",
        TaxCategoryCodes.Z or TaxCategoryCodes.S when percent == 0m => "3",
        TaxCategoryCodes.E when (percent ?? 0m) == 0m => "4",
        TaxCategoryCodes.O when (percent ?? 0m) == 0m => "0",
        _ => null
    };


    private static List<(AbstractTradeAllowanceCharge Charge, string Indicator)> _Adjustments(InvoiceDescriptor d) =>
    [
        .. d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>()
            .Concat(d.GetTradeCharges())
            .Select(c => (c,
                Indicator(c.Tax?.CategoryCode, c.Tax?.Percent) is { } indicator && indicator != "0" ? indicator : null))
    ];


    /// <summary>
    /// The lines, with their amounts multiplied by the exchange rate
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d, decimal rate)
    {
        var lines = new List<Line>();
        foreach (var item in _Items(d))
        {
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m) * rate;
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount) * rate);
            var charge = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount) * rate);
            price = Math.Round(price, 4, MidpointRounding.AwayFromZero);
            lines.Add(new Line
            {
                Item = item,
                BillingIndicator = Indicator(item.TaxCategoryCode, item.TaxPercent),
                Price = price,
                Discount = discount,
                Charge = charge,
                Amount = _Round(item.BilledQuantity * price) - discount + charge
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The totals: the taxable amounts per rate and the exempt amount with the document allowances and charges, and the ITBIS of each rate
    /// </summary>
    internal static Totals Sum(InvoiceDescriptor d, List<Line> lines, decimal rate)
    {
        var adjustments = _Adjustments(d);
        decimal net(string indicator) => lines.Where(l => l.BillingIndicator == indicator).Sum(l => l.Amount)
            + adjustments.Where(a => a.Indicator == indicator).Sum(a => (a.Charge.ChargeIndicator ? 1m : -1m) * _Round(a.Charge.ActualAmount * rate));
        bool has(string indicator) => lines.Any(l => l.BillingIndicator == indicator) || adjustments.Any(a => a.Indicator == indicator);
        var totals = new Totals
        {
            Taxable1 = net("1"),
            Taxable2 = net("2"),
            Taxable3 = net("3"),
            Exempt = net("4"),
            NotBillable = lines.Where(l => l.BillingIndicator == "0").Sum(l => l.Amount),
            Has1 = has("1"),
            Has2 = has("2"),
            Has3 = has("3"),
            HasExempt = has("4")
        };
        totals.Vat1 = _Round(totals.Taxable1 * Rate1 / 100m);
        totals.Vat2 = _Round(totals.Taxable2 * Rate2 / 100m);
        return totals;
    } // !Sum()


    /// <summary>
    /// The modified voucher: its NCF or e-NCF and date
    /// </summary>
    internal static (string Ncf, DateTime Date) Reference(InvoiceDescriptor d)
    {
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            var ncf = reference.ID?.Trim().ToUpperInvariant();
            if ((ncf?.Length is >= 11 and <= 19) && reference.IssueDateTime.HasValue)
            {
                return (ncf, reference.IssueDateTime.Value);
            }
        }
        return (null, DateTime.MinValue);
    } // !Reference()


    /// <summary>
    /// The modification code: CreditNoteReasonCode if 1 to 5 (1 cancels, 2 corrects text, 3 corrects amounts, 4 replaces a voucher
    /// issued in contingency, 5 refers to a consumer invoice), else 3
    /// </summary>
    internal static string ModificationCode(InvoiceDescriptor d) => Regex.IsMatch(d.CreditNoteReasonCode?.Trim() ?? string.Empty, "^[1-5]$", RegexOptions.None, TimeSpan.FromSeconds(1))
        ? d.CreditNoteReasonCode.Trim() : "3";


    /// <summary>
    /// The payment form: 1 cash, 2 cheque, transfer or deposit, 3 card, 4 sale on credit, 8 other
    /// </summary>
    internal static string PaymentForm(PaymentMeansTypeCodes? code) => code switch
    {
        null => null,
        PaymentMeansTypeCodes.InCash => "1",
        PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer
            or PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.PaymentToBankAccount => "2",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "3",
        _ => "8"
    };


    /// <summary>
    /// The unit code of the DGII, 43 (unit) by default
    /// </summary>
    internal static string Unit(QuantityCodes? code) => code switch
    {
        QuantityCodes.KGM => "21",
        QuantityCodes.LTR => "24",
        QuantityCodes.MTR => "26",
        QuantityCodes.MTK => "27",
        QuantityCodes.MTQ => "28",
        QuantityCodes.HUR => "19",
        QuantityCodes.DAY => "12",
        QuantityCodes.MIN => "30",
        QuantityCodes.SEC => "37",
        QuantityCodes.GRM => "17",
        QuantityCodes.MGM => "60",
        QuantityCodes.LBR => "23",
        QuantityCodes.ONZ => "61",
        QuantityCodes.TNE => "39",
        QuantityCodes.CMT => "8",
        QuantityCodes.MLT => "59",
        QuantityCodes.GLL => "15",
        QuantityCodes.KWH => "22",
        QuantityCodes.DZN => "13",
        QuantityCodes.PR => "32",
        QuantityCodes.XBX => "6",
        QuantityCodes.XPK => "31",
        QuantityCodes.XBG => "2",
        QuantityCodes.XBO => "5",
        _ => "43"
    };


    /// <summary>
    /// Whether a line is goods (1) or a service (2), by its unit
    /// </summary>
    internal static string GoodsOrService(QuantityCodes? code) => code is QuantityCodes.HUR or QuantityCodes.E48 or QuantityCodes.ACT or QuantityCodes.DAY or QuantityCodes.MON or QuantityCodes.MIN ? "2" : "1";


    private void _WriteTotals(Totals totals, string suffix)
    {
        var main = suffix.Length == 0;
        if (totals.Has1 || totals.Has2 || totals.Has3)
        {
            _Element("MontoGravadoTotal" + suffix, _Amount(totals.TaxableTotal));
        }
        if (totals.Has1)
        {
            _Element(main ? "MontoGravadoI1" : "MontoGravado1OtraMoneda", _Amount(totals.Taxable1));
        }
        if (totals.Has2)
        {
            _Element(main ? "MontoGravadoI2" : "MontoGravado2OtraMoneda", _Amount(totals.Taxable2));
        }
        if (totals.Has3)
        {
            _Element(main ? "MontoGravadoI3" : "MontoGravado3OtraMoneda", _Amount(totals.Taxable3));
        }
        if (totals.HasExempt)
        {
            _Element("MontoExento" + suffix, _Amount(totals.Exempt));
        }
        if (main)
        {
            if (totals.Has1)
            {
                _Element("ITBIS1", "18");
            }
            if (totals.Has2)
            {
                _Element("ITBIS2", "16");
            }
            if (totals.Has3)
            {
                _Element("ITBIS3", "0");
            }
        }
        if (totals.Has1 || totals.Has2 || totals.Has3)
        {
            _Element("TotalITBIS" + suffix, _Amount(totals.VatTotal));
        }
        if (totals.Has1)
        {
            _Element("TotalITBIS1" + suffix, _Amount(totals.Vat1));
        }
        if (totals.Has2)
        {
            _Element("TotalITBIS2" + suffix, _Amount(totals.Vat2));
        }
        if (totals.Has3)
        {
            _Element("TotalITBIS3" + suffix, _Amount(0m));
        }
        _Element("MontoTotal" + suffix, _Amount(totals.Total));
    } // !_WriteTotals()


    private void _WriteLine(int no, Line line, Line original)
    {
        var item = line.Item;
        _Writer.WriteStartElement("Item");
        _Element("NumeroLinea", no.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("TablaCodigosItem");
            _Writer.WriteStartElement("CodigosItem");
            _Element("TipoCodigo", "INTERNA");
            _Element("CodigoItem", _Cut(item.SellerAssignedID, 35));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !TablaCodigosItem
        }
        _Element("IndicadorFacturacion", line.BillingIndicator);
        _Element("NombreItem", _Cut(item.Name, 80));
        _Element("IndicadorBienoServicio", GoodsOrService(item.UnitCode));
        _Element("DescripcionItem", _Cut(item.Description, 1000));
        _Element("CantidadItem", _Amount(item.BilledQuantity));
        _Element("UnidadMedida", Unit(item.UnitCode));
        _Element("PrecioUnitarioItem", line.Price.ToString("0.00##", CultureInfo.InvariantCulture));
        if (line.Discount != 0m)
        {
            _Element("DescuentoMonto", _Amount(line.Discount));
            _Writer.WriteStartElement("TablaSubDescuento");
            _Writer.WriteStartElement("SubDescuento");
            _Element("TipoSubDescuento", "$");
            _Element("MontoSubDescuento", _Amount(line.Discount));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !TablaSubDescuento
        }
        if (line.Charge != 0m)
        {
            _Element("RecargoMonto", _Amount(line.Charge));
            _Writer.WriteStartElement("TablaSubRecargo");
            _Writer.WriteStartElement("SubRecargo");
            _Element("TipoSubRecargo", "$");
            _Element("MontoSubRecargo", _Amount(line.Charge));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !TablaSubRecargo
        }
        if (original != null)
        {
            _Writer.WriteStartElement("OtraMonedaDetalle");
            _Element("PrecioOtraMoneda", original.Price.ToString("0.00##", CultureInfo.InvariantCulture));
            if (original.Discount != 0m)
            {
                _Element("DescuentoOtraMoneda", _Amount(original.Discount));
            }
            if (original.Charge != 0m)
            {
                _Element("RecargoOtraMoneda", _Amount(original.Charge));
            }
            _Element("MontoItemOtraMoneda", _Amount(original.Amount));
            _Writer.WriteEndElement(); // !OtraMonedaDetalle
        }
        _Element("MontoItem", _Amount(line.Amount));
        _Writer.WriteEndElement(); // !Item
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value.Trim());
        }
    } // !_Element()


    private static string _Street(Party party) => party == null ? null
        : string.Join(" ", new[] { party.Street, party.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));


    /// <summary>
    /// A province or municipality code of the DGII (six digits), else nothing
    /// </summary>
    private static string _Code(string value) => Regex.IsMatch(value?.Trim() ?? string.Empty, "^[0-9]{6}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? value.Trim() : null;


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Date(DateTime value) => value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorEcfWriter
