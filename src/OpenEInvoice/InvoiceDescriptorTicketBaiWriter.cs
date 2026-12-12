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
/// Writes the TicketBAI invoice of the Basque provinces (Araba, Bizkaia and Gipuzkoa), version 1.2, without the XAdES signature
/// </summary>
internal class InvoiceDescriptorTicketBaiWriter : IInvoiceDescriptorWriter
{
    internal const string Ns = "urn:ticketbai:emision";

    private XmlWriter _Writer;


    /// <summary>
    /// An amount of the breakdown by kind of operation and tax treatment
    /// </summary>
    internal sealed class Part
    {
        public bool Goods;
        public TaxCategoryCodes Category;
        public decimal Percent;
        public string Reason;
        public decimal Amount;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.TicketBai)
        {
            throw new UnsupportedException($"The TicketBAI writer only writes format {ZUGFeRDFormats.TicketBai}");
        }

        Validate(descriptor, true);
        var settings = options?.TicketBai;
        if (_CheckSettings(settings) is { } error)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var sign = d.Type == InvoiceType.CreditNote ? -1m : 1m;
        var buyer = _HasBuyer(d);
        var foreign = buyer && (InvoiceDescriptorVerifactuWriter.Recipient(d).Nif == null);
        var parts = Parts(d);
        var total = parts.GroupBy(p => (Goods: foreign && p.Goods, p.Category, p.Percent)).Sum(g => _Round(g.Sum(p => p.Amount)) + _Tax(g.Key.Category, g.Key.Percent, _Round(g.Sum(p => p.Amount))));

        var xmlSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, xmlSettings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("T", "TicketBai", Ns);
            _Writer.WriteStartElement("Cabecera");
            _Element("IDVersionTBAI", "1.2");
            _Writer.WriteEndElement(); // !Cabecera

            _Writer.WriteStartElement("Sujetos");
            _Writer.WriteStartElement("Emisor");
            _Element("NIF", InvoiceDescriptorVerifactuWriter.Nif(d.Seller, d.SellerTaxRegistration));
            _Element("ApellidosNombreRazonSocial", _Cut(d.Seller.Name, 120));
            _Writer.WriteEndElement(); // !Emisor
            if (buyer)
            {
                var (nif, country, idType, id) = InvoiceDescriptorVerifactuWriter.Recipient(d);
                _Writer.WriteStartElement("Destinatarios");
                _Writer.WriteStartElement("IDDestinatario");
                if (nif != null)
                {
                    _Element("NIF", nif);
                }
                else
                {
                    _Writer.WriteStartElement("IDOtro");
                    _Element("CodigoPais", country);
                    _Element("IDType", idType);
                    _Element("ID", id);
                    _Writer.WriteEndElement(); // !IDOtro
                }
                _Element("ApellidosNombreRazonSocial", _Cut(d.Buyer.Name, 120));
                _Element("CodigoPostal", _Cut(d.Buyer.Postcode, 20));
                _Element("Direccion", _Cut(string.Join(", ", new[] { d.Buyer.Street, d.Buyer.City }.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim())), 250));
                _Writer.WriteEndElement(); // !IDDestinatario
                _Writer.WriteEndElement(); // !Destinatarios
            }
            _Element("VariosDestinatarios", "N");
            _Element("EmitidaPorTercerosODestinatario", "N");
            _Writer.WriteEndElement(); // !Sujetos

            _Writer.WriteStartElement("Factura");
            _Writer.WriteStartElement("CabeceraFactura");
            var (series, number) = SplitNumber(d.InvoiceNo);
            _Element("SerieFactura", series);
            _Element("NumFactura", number);
            _Element("FechaExpedicionFactura", _Date(d.InvoiceDate.Value));
            _Element("HoraExpedicionFactura", d.InvoiceDate.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            _Element("FacturaSimplificada", buyer ? "N" : "S");
            _Element("FacturaEmitidaSustitucionSimplificada", "N");
            if (d.Type != InvoiceType.Invoice)
            {
                _Writer.WriteStartElement("FacturaRectificativa");
                _Element("Codigo", buyer ? "R1" : "R5");
                _Element("Tipo", "I");
                _Writer.WriteEndElement(); // !FacturaRectificativa
                var corrected = InvoiceDescriptorVerifactuWriter.Corrected(d);
                if (corrected.Count > 0)
                {
                    _Writer.WriteStartElement("FacturasRectificadasSustituidas");
                    foreach (var reference in corrected)
                    {
                        var (s, n) = SplitNumber(reference.ID);
                        _Writer.WriteStartElement("IDFacturaRectificadaSustituida");
                        _Element("SerieFactura", s);
                        _Element("NumFactura", n);
                        _Element("FechaExpedicionFactura", _Date(reference.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !IDFacturaRectificadaSustituida
                    }
                    _Writer.WriteEndElement(); // !FacturasRectificadasSustituidas
                }
            }
            _Writer.WriteEndElement(); // !CabeceraFactura

            _Writer.WriteStartElement("DatosFactura");
            if (d.ActualDeliveryDate.HasValue && (d.ActualDeliveryDate.Value.Date != d.InvoiceDate.Value.Date))
            {
                _Element("FechaOperacion", _Date(d.ActualDeliveryDate.Value));
            }
            _Element("DescripcionFactura", _Cut(InvoiceDescriptorVerifactuWriter.Description(d), 250));
            _Writer.WriteStartElement("DetallesFactura");
            foreach (var item in _Items(d))
            {
                var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
                var discount = item.SpecifiedTradeAllowanceCharges.Sum(a => a.ChargeIndicator ? -a.ActualAmount : a.ActualAmount);
                var net = (price * item.BilledQuantity) - discount;
                var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
                _Writer.WriteStartElement("IDDetalleFactura");
                _Element("DescripcionDetalle", _Cut(item.Name, 250));
                _Element("Cantidad", _Decimal(sign * item.BilledQuantity, 8));
                _Element("ImporteUnitario", _Decimal(price, 8));
                if (discount != 0m)
                {
                    _Element("Descuento", _Decimal(sign * discount, 8));
                }
                _Element("ImporteTotal", _Decimal(sign * Math.Round(net * (1m + (category == TaxCategoryCodes.S ? item.TaxPercent / 100m : 0m)), 2, MidpointRounding.AwayFromZero), 8));
                _Writer.WriteEndElement(); // !IDDetalleFactura
            }
            _Writer.WriteEndElement(); // !DetallesFactura
            _Element("ImporteTotalFactura", _Amount(sign * total));
            _Writer.WriteStartElement("Claves");
            foreach (var key in parts.Select(p => p.Category == TaxCategoryCodes.G ? "02" : "01").Distinct().OrderBy(k => k, StringComparer.Ordinal))
            {
                _Writer.WriteStartElement("IDClave");
                _Element("ClaveRegimenIvaOpTrascendencia", key);
                _Writer.WriteEndElement(); // !IDClave
            }
            _Writer.WriteEndElement(); // !Claves
            _Writer.WriteEndElement(); // !DatosFactura

            _Writer.WriteStartElement("TipoDesglose");
            if (foreign)
            {
                _Writer.WriteStartElement("DesgloseTipoOperacion");
                foreach (var (goods, name) in new[] { (false, "PrestacionServicios"), (true, "Entrega") })
                {
                    var selection = parts.Where(p => p.Goods == goods).ToList();
                    if (selection.Count > 0)
                    {
                        _Writer.WriteStartElement(name);
                        _WriteBreakdown(selection, sign, true);
                        _Writer.WriteEndElement();
                    }
                }
                _Writer.WriteEndElement(); // !DesgloseTipoOperacion
            }
            else
            {
                _Writer.WriteStartElement("DesgloseFactura");
                _WriteBreakdown(parts, sign, false);
                _Writer.WriteEndElement(); // !DesgloseFactura
            }
            _Writer.WriteEndElement(); // !TipoDesglose
            _Writer.WriteEndElement(); // !Factura

            _Writer.WriteStartElement("HuellaTBAI");
            if (settings.PreviousInvoice is { } previous)
            {
                var (s, n) = SplitNumber(previous.InvoiceNo);
                _Writer.WriteStartElement("EncadenamientoFacturaAnterior");
                _Element("SerieFacturaAnterior", s);
                _Element("NumFacturaAnterior", n);
                _Element("FechaExpedicionFacturaAnterior", _Date(previous.InvoiceDate));
                _Element("SignatureValueFirmaFacturaAnterior", _Cut(previous.SignatureValue, 100));
                _Writer.WriteEndElement(); // !EncadenamientoFacturaAnterior
            }
            _Writer.WriteStartElement("Software");
            _Element("LicenciaTBAI", settings.License);
            _Writer.WriteStartElement("EntidadDesarrolladora");
            _Element("NIF", settings.DeveloperTaxId);
            _Writer.WriteEndElement(); // !EntidadDesarrolladora
            _Element("Nombre", settings.SoftwareName);
            _Element("Version", settings.SoftwareVersion);
            _Writer.WriteEndElement(); // !Software
            _Element("NumSerieDispositivo", settings.DeviceSerialNumber);
            _Writer.WriteEndElement(); // !HuellaTBAI

            _Writer.WriteEndElement(); // !TicketBai
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteBreakdown(List<Part> parts, decimal sign, bool foreign)
    {
        var groups = parts.GroupBy(p => (p.Category, p.Percent)).Select(g => (g.Key.Category, g.Key.Percent, Reason: g.Select(p => p.Reason).FirstOrDefault(r => r != null), Basis: _Round(g.Sum(p => p.Amount)))).ToList();
        var exempt = groups.Where(g => g.Category is TaxCategoryCodes.E or TaxCategoryCodes.G or TaxCategoryCodes.K).ToList();
        var taxed = groups.Where(g => g.Category is TaxCategoryCodes.S or TaxCategoryCodes.AE).ToList();
        var notSubject = groups.Where(g => g.Category == TaxCategoryCodes.O).ToList();

        if ((exempt.Count > 0) || (taxed.Count > 0))
        {
            _Writer.WriteStartElement("Sujeta");
            if (exempt.Count > 0)
            {
                _Writer.WriteStartElement("Exenta");
                foreach (var g in exempt)
                {
                    _Writer.WriteStartElement("DetalleExenta");
                    _Element("CausaExencion", g.Reason ?? (g.Category == TaxCategoryCodes.G ? "E2" : g.Category == TaxCategoryCodes.K ? "E5" : "E1"));
                    _Element("BaseImponible", _Amount(sign * g.Basis));
                    _Writer.WriteEndElement(); // !DetalleExenta
                }
                _Writer.WriteEndElement(); // !Exenta
            }
            if (taxed.Count > 0)
            {
                _Writer.WriteStartElement("NoExenta");
                foreach (var kind in taxed.GroupBy(g => g.Category).OrderBy(k => k.Key == TaxCategoryCodes.S ? 0 : 1))
                {
                    _Writer.WriteStartElement("DetalleNoExenta");
                    _Element("TipoNoExenta", kind.Key == TaxCategoryCodes.S ? "S1" : "S2");
                    _Writer.WriteStartElement("DesgloseIVA");
                    foreach (var g in kind)
                    {
                        _Writer.WriteStartElement("DetalleIVA");
                        _Element("BaseImponible", _Amount(sign * g.Basis));
                        _Element("TipoImpositivo", g.Percent.ToString("0.##", CultureInfo.InvariantCulture));
                        _Element("CuotaImpuesto", _Amount(sign * _Tax(g.Category, g.Percent, g.Basis)));
                        _Element("OperacionEnRecargoDeEquivalenciaORegimenSimplificado", "N");
                        _Writer.WriteEndElement(); // !DetalleIVA
                    }
                    _Writer.WriteEndElement(); // !DesgloseIVA
                    _Writer.WriteEndElement(); // !DetalleNoExenta
                }
                _Writer.WriteEndElement(); // !NoExenta
            }
            _Writer.WriteEndElement(); // !Sujeta
        }
        if (notSubject.Count > 0)
        {
            _Writer.WriteStartElement("NoSujeta");
            _Writer.WriteStartElement("DetalleNoSujeta");
            _Element("Causa", foreign ? "RL" : "OT");
            _Element("Importe", _Amount(sign * notSubject.Sum(g => g.Basis)));
            _Writer.WriteEndElement(); // !DetalleNoSujeta
            _Writer.WriteEndElement(); // !NoSujeta
        }
    } // !_WriteBreakdown()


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
            return $"The TicketBAI writer supports invoices and, as corrective invoices by differences, credit and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A TicketBAI invoice needs its issue date.";
        }
        if (SplitNumber(d.InvoiceNo).Number == null)
        {
            return "The invoice number has up to 20 characters, or is series/number with up to 20 characters each.";
        }
        if (d.Currency != CurrencyCodes.EUR)
        {
            return "A TicketBAI invoice is in euro.";
        }
        if ((InvoiceDescriptorVerifactuWriter.Nif(d.Seller, d.SellerTaxRegistration) is not { } nif) || !_IsTicketBaiNif(nif) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The issuer needs its name and its Spanish NIF (as tax registration or legal organization id).";
        }
        if (_HasBuyer(d) && (InvoiceDescriptorVerifactuWriter.Recipient(d).Id == null))
        {
            return "The recipient needs its Spanish NIF or, outside Spain, its country and VAT or other identification; leave the buyer out for a simplified invoice.";
        }
        var items = _Items(d);
        if (items.Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs its description.";
        }
        var parts = Parts(d);
        if (parts.Any(p => p.Category is not (TaxCategoryCodes.S or TaxCategoryCodes.AE or TaxCategoryCodes.E or TaxCategoryCodes.G or TaxCategoryCodes.K or TaxCategoryCodes.O)))
        {
            return "The VAT of a line is standard (S), reverse charge (AE), exempt (E, G for exports, K for intra-community supplies) or not subject (O); the equivalence surcharge is not supported.";
        }
        if (parts.Any(p => (p.Category == TaxCategoryCodes.S) && (p.Percent <= 0m)))
        {
            return "A standard rated line needs its rate.";
        }
        if (parts.Any(p => (p.Reason != null) && (string.CompareOrdinal(p.Reason, "E6") > 0)))
        {
            return "TicketBAI knows the causes of exemption E1 to E6.";
        }
        if (InvoiceDescriptorVerifactuWriter.Corrected(d).Any(r => SplitNumber(r.ID).Number == null))
        {
            return "The number of a corrected invoice has up to 20 characters, or is series/number.";
        }
        return null;
    } // !_Check()


    private static string _CheckSettings(TicketBaiSettings s)
    {
        if (s == null)
        {
            return "A TicketBAI invoice needs the invoicing software and the chain: pass TicketBaiSettings in the options (InvoiceOptionsBuilder.UseTicketBai).";
        }
        if (string.IsNullOrWhiteSpace(s.License) || (s.License.Trim().Length > 20) || !_IsTicketBaiNif(s.DeveloperTaxId?.Trim())
            || string.IsNullOrWhiteSpace(s.SoftwareName) || (s.SoftwareName.Trim().Length > 120) || string.IsNullOrWhiteSpace(s.SoftwareVersion) || (s.SoftwareVersion.Trim().Length > 20)
            || (s.DeviceSerialNumber?.Trim().Length > 30))
        {
            return "The software needs its TicketBAI licence (up to 20 characters), the NIF of its developer, its name and its version (up to 20 characters).";
        }
        if ((s.PreviousInvoice is { } p) && ((SplitNumber(p.InvoiceNo).Number == null) || string.IsNullOrWhiteSpace(p.SignatureValue)))
        {
            return "The previous invoice needs its number and the signature value of its signed document.";
        }
        return null;
    } // !_CheckSettings()


    /// <summary>
    /// Splits series/number at the last slash; a number without slash has no series
    /// </summary>
    internal static (string Series, string Number) SplitNumber(string value)
    {
        var text = value?.Trim() ?? string.Empty;
        var slash = text.LastIndexOf('/');
        var (series, number) = slash > 0 ? (text.Substring(0, slash).Trim(), text.Substring(slash + 1).Trim()) : (null, text);
        return (number.Length is >= 1 and <= 20) && ((series == null) || (series.Length <= 20)) ? (series, number)
            : (text.Length is >= 1 and <= 20) ? (null, text) : (null, null);
    } // !SplitNumber()


    /// <summary>
    /// The amounts of the lines and document allowances and charges with their kind of operation and tax treatment
    /// </summary>
    internal static List<Part> Parts(InvoiceDescriptor d)
    {
        var items = _Items(d);
        var parts = items.Select(item =>
        {
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var allowances = item.SpecifiedTradeAllowanceCharges.Sum(a => a.ChargeIndicator ? a.ActualAmount : -a.ActualAmount);
            var reason = Regex.IsMatch(item.TaxExemptionReason?.Trim() ?? string.Empty, "^E[1-8]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? item.TaxExemptionReason.Trim() : null;
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            return new Part
            {
                Goods = _IsGoods(item),
                Category = category,
                Percent = category == TaxCategoryCodes.S ? item.TaxPercent : 0m,
                Reason = reason,
                Amount = (price * item.BilledQuantity) + allowances
            };
        }).ToList();
        foreach (var a in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()))
        {
            var category = a.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            var percent = category == TaxCategoryCodes.S ? a.Tax?.Percent ?? 0m : 0m;
            parts.Add(new Part
            {
                Goods = parts.FirstOrDefault(p => (p.Category == category) && (p.Percent == percent))?.Goods ?? false,
                Category = category,
                Percent = percent,
                Amount = a.ChargeIndicator ? a.ActualAmount : -a.ActualAmount
            });
        }
        return parts;
    } // !Parts()


    /// <summary>
    /// Goods are lines with a customs tariff number or an exempt delivery of goods (export, intra-community supply); everything else is a service
    /// </summary>
    private static bool _IsGoods(TradeLineItem item) => (item.TaxCategoryCode is TaxCategoryCodes.G or TaxCategoryCodes.K)
        || item.GetDesignatedProductClassifications().Any(c => c.ListID == DesignatedProductClassificationClassCodes.HS);


    private static decimal _Tax(TaxCategoryCodes category, decimal percent, decimal basis) => category == TaxCategoryCodes.S ? _Round(basis * percent / 100m) : 0m;
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static bool _HasBuyer(InvoiceDescriptor d) => !string.IsNullOrWhiteSpace(d.Buyer?.Name);
    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];
    private static bool _IsTicketBaiNif(string value) => Regex.IsMatch(value ?? string.Empty, "^(([A-Z]\\d{7}[A-Z])|(\\d{8}[A-Z])|([A-Z]\\d{8}))$", RegexOptions.None, TimeSpan.FromSeconds(1));


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Date(DateTime value) => value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _Decimal(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0.00######", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorTicketBaiWriter
