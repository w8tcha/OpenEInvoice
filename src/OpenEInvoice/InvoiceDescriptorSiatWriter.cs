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
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Bolivian invoice of the SIAT online invoicing of the SIN: the factura compra-venta (document sector 1), electronic
/// (without the signature) or computerised
/// </summary>
internal class InvoiceDescriptorSiatWriter : IInvoiceDescriptorWriter
{
    internal const decimal VatRate = 13m;
    private static readonly char[] _Separators = [',', ';'];
    private const string _Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>
    /// UN/ECE units and the SIN catalogue of units (sincronizarParametricaUnidadMedida)
    /// </summary>
    internal static readonly Dictionary<QuantityCodes, int> Units = new()
    {
        [QuantityCodes.H87] = 57, [QuantityCodes.C62] = 57, [QuantityCodes.EA] = 57, [QuantityCodes.E48] = 58,
        [QuantityCodes.XBX] = 6, [QuantityCodes.XBO] = 5, [QuantityCodes.XBG] = 4, [QuantityCodes.XPK] = 42, [QuantityCodes.XRO] = 70,
        [QuantityCodes.CMK] = 8, [QuantityCodes.CMQ] = 9, [QuantityCodes.CMT] = 10, [QuantityCodes.DZN] = 14, [QuantityCodes.GRM] = 17,
        [QuantityCodes.SET] = 21, [QuantityCodes.KGM] = 22, [QuantityCodes.KMT] = 23, [QuantityCodes.KWH] = 24, [QuantityCodes.KT] = 25,
        [QuantityCodes.LBR] = 27, [QuantityCodes.LTR] = 28, [QuantityCodes.MWH] = 29, [QuantityCodes.MTR] = 30, [QuantityCodes.MTK] = 31,
        [QuantityCodes.MTQ] = 32, [QuantityCodes.MGM] = 33, [QuantityCodes.MLT] = 34, [QuantityCodes.MMT] = 35, [QuantityCodes.ONZ] = 40,
        [QuantityCodes.PR] = 43, [QuantityCodes.FOT] = 44, [QuantityCodes.FTK] = 45, [QuantityCodes.FTQ] = 46, [QuantityCodes.INH] = 50,
        [QuantityCodes.TNE] = 55, [QuantityCodes.GLL] = 59, [QuantityCodes.YRD] = 60, [QuantityCodes.YDK] = 61, [QuantityCodes.DAY] = 67,
        [QuantityCodes.MON] = 68, [QuantityCodes.HUR] = 71
    };

    private XmlWriter _Writer;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Siat)
        {
            throw new UnsupportedException($"The SIAT writer only writes format {ZUGFeRDFormats.Siat}");
        }

        var settings = options?.Siat;
        var error = _Check(descriptor, settings);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var issued = IssueDateTime(d);
        var lines = Lines(d);
        var subtotals = lines.ToDictionary(l => l, GrossSubtotal);
        var discount = Math.Round(d.GetTradeAllowances().Sum(a => a.AmountIncludingVAT ?? (a.ActualAmount * (1m + (VatRate / 100m)))), 2, MidpointRounding.AwayFromZero);
        var total = subtotals.Values.Sum() - discount;
        var buyer = BuyerDocument(d);

        var xmlSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, xmlSettings))
        {
            _Writer.WriteStartDocument(true);
            var root = settings.Modality == SiatModality.Electronic ? "facturaElectronicaCompraVenta" : "facturaComputarizadaCompraVenta";
            _Writer.WriteStartElement(root);
            _Writer.WriteAttributeString("xmlns", "xsi", null, _Xsi);
            _Writer.WriteAttributeString("noNamespaceSchemaLocation", _Xsi, root + ".xsd");

            _Writer.WriteStartElement("cabecera");
            _Element("nitEmisor", Nit(d.SellerTaxRegistration));
            _Element("razonSocialEmisor", d.Seller.Name.Trim());
            _Element("municipio", d.Seller.City.Trim());
            _Element("telefono", _Cut(d.SellerContact?.PhoneNo, 25));
            _Element("numeroFactura", long.Parse(d.InvoiceNo.Trim(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
            _Element("cuf", Cuf(d, settings));
            _Element("cufd", settings.Cufd.Trim());
            _Element("codigoSucursal", settings.Branch.ToString(CultureInfo.InvariantCulture));
            _Element("direccion", d.Seller.Street.Trim());
            _Element("codigoPuntoVenta", settings.PointOfSale?.ToString(CultureInfo.InvariantCulture));
            _Element("fechaEmision", issued.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture));
            _Element("nombreRazonSocial", _Cut(d.Buyer?.Name, 500));
            _Element("codigoTipoDocumentoIdentidad", buyer.Type.ToString(CultureInfo.InvariantCulture));
            _Element("numeroDocumento", buyer.Number);
            _Element("complemento", null);
            _Element("codigoCliente", _Cut(d.Buyer?.ID?.ID, 100) ?? buyer.Number);
            var card = CardNumber(d);
            _Element("codigoMetodoPago", PaymentMethod(d).ToString(CultureInfo.InvariantCulture));
            _Element("numeroTarjeta", card);
            _Element("montoTotal", _Amount(total));
            _Element("montoTotalSujetoIva", _Amount(total));
            _Element("codigoMoneda", "1");
            _Element("tipoCambio", "1");
            _Element("montoTotalMoneda", _Amount(total));
            _Element("montoGiftCard", null);
            _Element("descuentoAdicional", discount != 0m ? _Amount(discount) : null);
            _Element("codigoExcepcion", settings.ExceptionCode?.ToString(CultureInfo.InvariantCulture));
            _Element("cafc", _Cut(settings.Cafc, 50));
            _Element("leyenda", settings.Legend.Trim());
            _Element("usuario", settings.User.Trim());
            _Element("codigoDocumentoSector", "1");
            _Writer.WriteEndElement(); // !cabecera

            var activity = ActivityCode(d);
            var number = 0;
            foreach (var line in lines)
            {
                number++;
                var price = GrossPrice(line);
                var lineDiscount = Math.Round((price * line.BilledQuantity) - subtotals[line], 2, MidpointRounding.AwayFromZero);
                _Writer.WriteStartElement("detalle");
                _Element("actividadEconomica", activity);
                _Element("codigoProductoSin", ProductCode(line));
                _Element("codigoProducto", _Cut(line.SellerAssignedID, 50) ?? _Cut(line.GlobalID?.ID, 50) ?? number.ToString(CultureInfo.InvariantCulture));
                _Element("descripcion", _Cut(line.Name, 500));
                _Element("cantidad", line.BilledQuantity.ToString("0.#####", CultureInfo.InvariantCulture));
                _Element("unidadMedida", Unit(line.UnitCode).ToString(CultureInfo.InvariantCulture));
                _Element("precioUnitario", _Amount(price));
                _Element("montoDescuento", lineDiscount != 0m ? _Amount(lineDiscount) : null);
                _Element("subTotal", _Amount(subtotals[line]));
                _Element("numeroSerie", null);
                _Element("numeroImei", null);
                _Writer.WriteEndElement(); // !detalle
            }

            _Writer.WriteEndElement(); // !root
            _Writer.WriteEndDocument();
            _Writer.Flush();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    /// <summary>
    /// Writes the element, or the element with xsi:nil when there is no value: the schema expects every element
    /// </summary>
    private void _Element(string name, string value)
    {
        _Writer.WriteStartElement(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteAttributeString("xsi", "nil", _Xsi, "true");
        }
        else
        {
            _Writer.WriteString(value);
        }
        _Writer.WriteEndElement();
    } // !_Element()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        // the settings come with the options when saving
        var error = _Check(descriptor, new SiatSettings { Cufd = "-", Cuf = "-", Legend = "-", User = "-" });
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


    private static string _Check(InvoiceDescriptor d, SiatSettings settings)
    {
        if (settings == null || string.IsNullOrWhiteSpace(settings.Cufd) || (string.IsNullOrWhiteSpace(settings.Cuf) && string.IsNullOrWhiteSpace(settings.ControlCode))
            || string.IsNullOrWhiteSpace(settings.Legend) || string.IsNullOrWhiteSpace(settings.User))
        {
            return "A SIAT invoice needs the SiatSettings (InvoiceOptionsBuilder.UseSiat): CUFD with its control code (or the CUF), legend and user.";
        }
        if ((settings.Branch < 0) || (settings.PointOfSale is < 0) || (settings.EmissionType is < 1 or > 3))
        {
            return "Branch and point of sale are not negative, the emission type is 1 (online), 2 (offline) or 3 (bulk).";
        }
        if (d.Type != InvoiceType.Invoice)
        {
            return $"The SIAT writer supports the factura compra-venta, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue || !Regex.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty, "^[0-9]{1,10}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || (long.Parse(d.InvoiceNo.Trim(), CultureInfo.InvariantCulture) < 1))
        {
            return "The invoice needs its date and its number (InvoiceNo, a positive number of at most 10 digits).";
        }
        if (d.Currency != CurrencyCodes.BOB)
        {
            return "SIAT invoices are written in bolivianos (BOB).";
        }
        if ((Nit(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Seller.City)
            || string.IsNullOrWhiteSpace(d.Seller.Street))
        {
            return "The seller needs its NIT (tax registration FC or VA), name, municipality (City) and address (Street).";
        }
        if (ActivityCode(d) == null)
        {
            return "The seller needs its economic activity code (SellerActivityCode, as registered with the SIN).";
        }
        if (BuyerDocument(d).Number == null)
        {
            return "The buyer needs its NIT (tax registration FC or VA) or identity card (Buyer.ID).";
        }
        var lines = Lines(d);
        if (lines.Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        if (lines.Any(l => string.IsNullOrWhiteSpace(l.Name) || (l.BilledQuantity <= 0m) || (l.TaxPercent != VatRate)))
        {
            return "Every line needs a name, a positive quantity and the IVA of 13 % (S).";
        }
        if (lines.Any(l => ProductCode(l) == null))
        {
            return "Every line needs the SIN product code (codigoProductoSin) as product classification with list ZZZ.";
        }
        if (lines.Any(l => l.GetSpecifiedTradeCharges().Any()) || d.GetTradeCharges().Any())
        {
            return "Charges are not supported by the SIAT writer.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The CUF: NIT, date and time, branch, modality, emission type, invoice type, document sector, number and point of sale, with
    /// the module 11 check digit, in base 16, followed by the control code of the CUFD
    /// </summary>
    internal static string Cuf(InvoiceDescriptor d, SiatSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.Cuf))
        {
            return settings.Cuf.Trim();
        }
        var value = Nit(d.SellerTaxRegistration).PadLeft(13, '0')
            + IssueDateTime(d).ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture)
            + settings.Branch.ToString(CultureInfo.InvariantCulture).PadLeft(4, '0')
            + ((int)settings.Modality).ToString(CultureInfo.InvariantCulture)
            + settings.EmissionType.ToString(CultureInfo.InvariantCulture)
            + "1"   // factura con derecho a crédito fiscal
            + "01"  // factura compra-venta
            + long.Parse(d.InvoiceNo.Trim(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture).PadLeft(10, '0')
            + (settings.PointOfSale ?? 0).ToString(CultureInfo.InvariantCulture).PadLeft(4, '0');
        return CufCode(value) + settings.ControlCode.Trim();
    } // !Cuf()


    /// <summary>
    /// The 53 digits with the module 11 check digit, in base 16
    /// </summary>
    internal static string CufCode(string digits)
    {
        var sum = 0;
        var factor = 2;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            sum += factor * (digits[i] - '0');
            if (++factor > 9)
            {
                factor = 2;
            }
        }
        var check = sum % 11;
        var withCheck = digits + (check == 10 ? "1" : check.ToString(CultureInfo.InvariantCulture));
        return BigInteger.Parse(withCheck, CultureInfo.InvariantCulture).ToString("X", CultureInfo.InvariantCulture).TrimStart('0');
    } // !CufCode()


    internal static DateTime IssueDateTime(InvoiceDescriptor d)
    {
        var date = d.InvoiceDate.Value.Date;
        return TimeSpan.TryParseExact(d.InvoiceIssueTime?.Trim() ?? string.Empty, [@"hh\:mm\:ss", @"hh\:mm\:ss\.fff", @"hh\:mm"], CultureInfo.InvariantCulture, out var time)
            ? date + time
            : d.InvoiceDate.Value;
    } // !IssueDateTime()


    internal static string Nit(IEnumerable<TaxRegistration> registrations) => registrations?
        .Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
        .Select(r => Regex.Replace(r.No ?? string.Empty, "[\\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .Select(n => n.StartsWith("BO", StringComparison.OrdinalIgnoreCase) ? n.Substring(2) : n)
        .FirstOrDefault(n => Regex.IsMatch(n, "^[0-9]{5,13}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (n.TrimStart('0').Length > 0));


    /// <summary>
    /// The document of the buyer: 5 NIT, else 1 identity card (CI, Buyer.ID)
    /// </summary>
    internal static (int Type, string Number) BuyerDocument(InvoiceDescriptor d)
    {
        if (Nit(d.BuyerTaxRegistration) is { } nit)
        {
            return (5, nit);
        }
        var id = d.Buyer?.ID?.ID?.Trim();
        return (1, string.IsNullOrEmpty(id) ? null : (id.Length > 20 ? id.Substring(0, 20) : id));
    } // !BuyerDocument()


    internal static string ActivityCode(InvoiceDescriptor d) => (d.SellerActivityCode ?? string.Empty).Split(_Separators)
        .Select(c => c.Trim()).FirstOrDefault(c => Regex.IsMatch(c, "^[0-9]{1,10}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    internal static string ProductCode(TradeLineItem line) => line.DesignatedProductClassifications?
        .Where(c => c.ListID == DesignatedProductClassificationClassCodes.ZZZ)
        .Select(c => c.ClassCode?.Trim())
        .FirstOrDefault(c => Regex.IsMatch(c ?? string.Empty, "^[1-9][0-9]{0,9}$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    internal static int Unit(QuantityCodes? code) => code.HasValue && Units.TryGetValue(code.Value, out var unit) ? unit : 62;


    /// <summary>
    /// The method of payment of the SIN catalogue: 1 cash, 2 card, 3 cheque, 7 bank transfer, else 5 other
    /// </summary>
    internal static int PaymentMethod(InvoiceDescriptor d) => d.PaymentMeans?.TypeCode switch
    {
        PaymentMeansTypeCodes.InCash => 1,
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard when CardNumber(d) != null => 2,
        PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.BankCheque => 3,
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => 7,
        _ => 5
    };


    /// <summary>
    /// The card number as the SIN expects it: the first and last four digits, zeros in between
    /// </summary>
    internal static string CardNumber(InvoiceDescriptor d)
    {
        var digits = Regex.Replace(d.PaymentMeans?.FinancialCard?.Id ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        return digits.Length >= 8 ? digits.Substring(0, 4) + new string('0', digits.Length - 8) + digits.Substring(digits.Length - 4) : null;
    } // !CardNumber()


    internal static List<TradeLineItem> Lines(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The unit price including the IVA: as given, else calculated from the net price
    /// </summary>
    internal static decimal GrossPrice(TradeLineItem line) => Math.Round(line.NetUnitPriceIncludingVAT
        ?? (line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m) * (1m + (VatRate / 100m))), 2, MidpointRounding.AwayFromZero);


    /// <summary>
    /// The line amount including the IVA: as given, else calculated from the net amount
    /// </summary>
    internal static decimal GrossSubtotal(TradeLineItem line)
    {
        if (line.LineTotalAmountIncludingTax.HasValue)
        {
            return Math.Round(line.LineTotalAmountIncludingTax.Value, 2, MidpointRounding.AwayFromZero);
        }
        var discount = line.GetSpecifiedTradeAllowances().Sum(a => a.AmountIncludingVAT ?? (a.ActualAmount * (1m + (VatRate / 100m))));
        return Math.Round((GrossPrice(line) * line.BilledQuantity) - discount, 2, MidpointRounding.AwayFromZero);
    } // !GrossSubtotal()


    private static string _Amount(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
} // !InvoiceDescriptorSiatWriter
