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
/// Writes the billing record (registro de facturación de alta) of the Spanish VERI*FACTU system as the message to the tax agency,
/// with the fingerprint of the hash chain and without the SOAP envelope and signature
/// </summary>
internal class InvoiceDescriptorVerifactuWriter : IInvoiceDescriptorWriter
{
    internal const string LrNs = "https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroLR.xsd";
    internal const string InfoNs = "https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroInformacion.xsd";

    private XmlWriter _Writer;


    /// <summary>
    /// A line of the breakdown: the tax treatment with its base and tax
    /// </summary>
    internal sealed class Detail
    {
        public string Regime;
        public string Qualification;
        public string Exemption;
        public decimal? Rate;
        public decimal Basis;
        public decimal Tax;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Verifactu)
        {
            throw new UnsupportedException($"The VERI*FACTU writer only writes format {ZUGFeRDFormats.Verifactu}");
        }

        Validate(descriptor, true);
        var settings = options?.Verifactu;
        if (_CheckSettings(settings) is { } error)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var nif = Nif(d.Seller, d.SellerTaxRegistration);
        var number = d.InvoiceNo.Trim();
        var date = _Date(d.InvoiceDate.Value);
        var details = Details(d);
        var type = InvoiceType(d);
        var taxTotal = _Amount(details.Sum(x => x.Tax));
        var total = _Amount(details.Sum(x => x.Basis + x.Tax));
        var generated = settings.GeneratedAt ?? DateTimeOffset.Now;
        var timestamp = generated.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        var previous = settings.PreviousRecord;
        var hash = Hash(nif, number, date, type, taxTotal, total, previous?.Hash?.Trim(), timestamp);

        var xmlSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, xmlSettings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("sfLR", "RegFactuSistemaFacturacion", LrNs);
            _Writer.WriteAttributeString("xmlns", "sf", null, InfoNs);
            _Writer.WriteStartElement("sfLR", "Cabecera", LrNs);
            _Writer.WriteStartElement("sf", "ObligadoEmision", InfoNs);
            _Element("NombreRazon", _Cut(d.Seller.Name, 120));
            _Element("NIF", nif);
            _Writer.WriteEndElement(); // !ObligadoEmision
            _Writer.WriteEndElement(); // !Cabecera

            _Writer.WriteStartElement("sfLR", "RegistroFactura", LrNs);
            _Writer.WriteStartElement("sf", "RegistroAlta", InfoNs);
            _Element("IDVersion", "1.0");
            _Writer.WriteStartElement("sf", "IDFactura", InfoNs);
            _Element("IDEmisorFactura", nif);
            _Element("NumSerieFactura", number);
            _Element("FechaExpedicionFactura", date);
            _Writer.WriteEndElement(); // !IDFactura
            _Element("NombreRazonEmisor", _Cut(d.Seller.Name, 120));
            _Element("TipoFactura", type);
            if (type.StartsWith("R", StringComparison.Ordinal))
            {
                _Element("TipoRectificativa", "I");
                var corrected = Corrected(d);
                if (corrected.Count > 0)
                {
                    _Writer.WriteStartElement("sf", "FacturasRectificadas", InfoNs);
                    foreach (var reference in corrected)
                    {
                        _Writer.WriteStartElement("sf", "IDFacturaRectificada", InfoNs);
                        _Element("IDEmisorFactura", nif);
                        _Element("NumSerieFactura", reference.ID.Trim());
                        _Element("FechaExpedicionFactura", _Date(reference.IssueDateTime.Value));
                        _Writer.WriteEndElement(); // !IDFacturaRectificada
                    }
                    _Writer.WriteEndElement(); // !FacturasRectificadas
                }
            }
            if (d.ActualDeliveryDate.HasValue && (d.ActualDeliveryDate.Value.Date != d.InvoiceDate.Value.Date))
            {
                _Element("FechaOperacion", _Date(d.ActualDeliveryDate.Value));
            }
            _Element("DescripcionOperacion", Description(d));

            if (_HasBuyer(d))
            {
                _Writer.WriteStartElement("sf", "Destinatarios", InfoNs);
                _Writer.WriteStartElement("sf", "IDDestinatario", InfoNs);
                _Element("NombreRazon", _Cut(d.Buyer.Name, 120));
                var (buyerNif, country, idType, id) = Recipient(d);
                if (buyerNif != null)
                {
                    _Element("NIF", buyerNif);
                }
                else
                {
                    _Writer.WriteStartElement("sf", "IDOtro", InfoNs);
                    _Element("CodigoPais", country);
                    _Element("IDType", idType);
                    _Element("ID", id);
                    _Writer.WriteEndElement(); // !IDOtro
                }
                _Writer.WriteEndElement(); // !IDDestinatario
                _Writer.WriteEndElement(); // !Destinatarios
            }

            _Writer.WriteStartElement("sf", "Desglose", InfoNs);
            foreach (var detail in details)
            {
                _Writer.WriteStartElement("sf", "DetalleDesglose", InfoNs);
                _Element("ClaveRegimen", detail.Regime);
                _Element(detail.Exemption != null ? "OperacionExenta" : "CalificacionOperacion", detail.Exemption ?? detail.Qualification);
                if (detail.Rate.HasValue)
                {
                    _Element("TipoImpositivo", detail.Rate.Value.ToString("0.##", CultureInfo.InvariantCulture));
                }
                _Element("BaseImponibleOimporteNoSujeto", _Amount(detail.Basis));
                if (detail.Rate.HasValue)
                {
                    _Element("CuotaRepercutida", _Amount(detail.Tax));
                }
                _Writer.WriteEndElement(); // !DetalleDesglose
            }
            _Writer.WriteEndElement(); // !Desglose
            _Element("CuotaTotal", taxTotal);
            _Element("ImporteTotal", total);

            _Writer.WriteStartElement("sf", "Encadenamiento", InfoNs);
            if (previous == null)
            {
                _Element("PrimerRegistro", "S");
            }
            else
            {
                _Writer.WriteStartElement("sf", "RegistroAnterior", InfoNs);
                _Element("IDEmisorFactura", previous.IssuerTaxId.Trim());
                _Element("NumSerieFactura", previous.InvoiceNo.Trim());
                _Element("FechaExpedicionFactura", _Date(previous.InvoiceDate));
                _Element("Huella", previous.Hash.Trim());
                _Writer.WriteEndElement(); // !RegistroAnterior
            }
            _Writer.WriteEndElement(); // !Encadenamiento

            _Writer.WriteStartElement("sf", "SistemaInformatico", InfoNs);
            _Element("NombreRazon", _Cut(settings.ProducerName, 120));
            _Element("NIF", settings.ProducerTaxId.Trim());
            _Element("NombreSistemaInformatico", settings.SystemName.Trim());
            _Element("IdSistemaInformatico", settings.SystemId.Trim());
            _Element("Version", settings.SystemVersion.Trim());
            _Element("NumeroInstalacion", settings.InstallationNumber.Trim());
            _Element("TipoUsoPosibleSoloVerifactu", settings.OnlyVerifactu ? "S" : "N");
            _Element("TipoUsoPosibleMultiOT", settings.MultipleTaxpayersPossible ? "S" : "N");
            _Element("IndicadorMultiplesOT", settings.MultipleTaxpayersInUse ? "S" : "N");
            _Writer.WriteEndElement(); // !SistemaInformatico
            _Element("FechaHoraHusoGenRegistro", timestamp);
            _Element("TipoHuella", "01");
            _Element("Huella", hash);
            _Writer.WriteEndElement(); // !RegistroAlta
            _Writer.WriteEndElement(); // !RegistroFactura
            _Writer.WriteEndElement(); // !RegFactuSistemaFacturacion
            _Writer.WriteEndDocument();
        }

        settings.LastRecord = new VerifactuRecordReference { IssuerTaxId = nif, InvoiceNo = number, InvoiceDate = d.InvoiceDate.Value.Date, Hash = hash };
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
        if (d.Type is not (OpenEInvoice.InvoiceType.Invoice or OpenEInvoice.InvoiceType.CreditNote or OpenEInvoice.InvoiceType.DebitNote))
        {
            return $"The VERI*FACTU writer supports invoices and, as corrective invoices by differences, credit and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A billing record needs the issue date of the invoice.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 60))
        {
            return "The number and series of the invoice has up to 60 characters.";
        }
        if (d.Currency != CurrencyCodes.EUR)
        {
            return "A billing record is in euro.";
        }
        if ((Nif(d.Seller, d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The issuer needs its name and its Spanish NIF (nine characters, as tax registration or legal organization id).";
        }
        if (_HasBuyer(d) && (Recipient(d).Id == null))
        {
            return "The recipient needs its Spanish NIF or, outside Spain, its country and VAT or other identification; leave the buyer out for a simplified invoice.";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        var categories = items.Select(l => l.TaxCategoryCode ?? TaxCategoryCodes.S)
            .Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Select(a => a.Tax?.CategoryCode ?? TaxCategoryCodes.S));
        if (categories.Any(c => c is not (TaxCategoryCodes.S or TaxCategoryCodes.AE or TaxCategoryCodes.E or TaxCategoryCodes.G or TaxCategoryCodes.K or TaxCategoryCodes.O)))
        {
            return "The VAT of a line is standard (S), reverse charge (AE), exempt (E, G for exports, K for intra-community supplies) or not subject (O); IGIC, IPSI and the equivalence surcharge are not supported.";
        }
        if (items.Any(l => ((l.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S) && (l.TaxPercent <= 0m)))
        {
            return "A standard rated line needs its rate.";
        }
        if (Details(d).Count > 12)
        {
            return "A billing record has up to twelve combinations of tax treatment and rate.";
        }
        if (Corrected(d).Any(r => r.ID.Trim().Length > 60))
        {
            return "The number of a corrected invoice has up to 60 characters.";
        }
        return null;
    } // !_Check()


    private static string _CheckSettings(VerifactuSettings s)
    {
        if (s == null)
        {
            return "A VERI*FACTU billing record needs the invoicing system and the hash chain: pass VerifactuSettings in the options (InvoiceOptionsBuilder.UseVerifactu).";
        }
        if (string.IsNullOrWhiteSpace(s.ProducerName) || !_IsNif(s.ProducerTaxId?.Trim()))
        {
            return "The invoicing system needs the name and the Spanish NIF of its producer.";
        }
        if (string.IsNullOrWhiteSpace(s.SystemName) || (s.SystemName.Trim().Length > 30) || string.IsNullOrWhiteSpace(s.SystemId) || (s.SystemId.Trim().Length > 2)
            || string.IsNullOrWhiteSpace(s.SystemVersion) || (s.SystemVersion.Trim().Length > 50) || string.IsNullOrWhiteSpace(s.InstallationNumber) || (s.InstallationNumber.Trim().Length > 100))
        {
            return "The invoicing system needs its name (up to 30 characters), its identifier (up to two characters), its version and the number of the installation.";
        }
        var p = s.PreviousRecord;
        if ((p != null) && (!_IsNif(p.IssuerTaxId?.Trim()) || string.IsNullOrWhiteSpace(p.InvoiceNo) || (p.InvoiceNo.Trim().Length > 60)
            || !Regex.IsMatch(p.Hash?.Trim() ?? string.Empty, "^[0-9A-F]{64}$", RegexOptions.None, TimeSpan.FromSeconds(1))))
        {
            return "The previous record needs the NIF of its issuer, its invoice number and its fingerprint (64 upper case hexadecimal characters).";
        }
        return null;
    } // !_CheckSettings()


    /// <summary>
    /// The fingerprint (SHA-256, upper case hexadecimal) of a billing record of issue
    /// </summary>
    internal static string Hash(string nif, string number, string date, string type, string taxTotal, string total, string previousHash, string timestamp)
    {
        var input = $"IDEmisorFactura={nif}&NumSerieFactura={number}&FechaExpedicionFactura={date}&TipoFactura={type}&CuotaTotal={taxTotal}"
            + $"&ImporteTotal={total}&Huella={previousHash}&FechaHoraHusoGenRegistro={timestamp}";
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(input)).Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
    } // !Hash()


    /// <summary>
    /// The Spanish NIF of a party: nine characters, without the country prefix of a VAT number
    /// </summary>
    internal static string Nif(Party party, IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .Select(r => r.No)
        .Concat([party?.SpecifiedLegalOrganization?.ID?.ID])
        .Select(v => Regex.Replace((v ?? string.Empty).Trim().ToUpperInvariant(), "^ES|[\\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(_IsNif);


    /// <summary>
    /// The recipient: its Spanish NIF, or its country with the type and value of another identification
    /// </summary>
    internal static (string Nif, string Country, string IdType, string Id) Recipient(InvoiceDescriptor d)
    {
        var country = d.Buyer.Country;
        if ((country is null or CountryCodes.ES) && (Nif(d.Buyer, d.BuyerTaxRegistration) is { } nif))
        {
            return (nif, null, null, nif);
        }
        if (country is null or CountryCodes.ES)
        {
            return (null, null, null, null);
        }
        var vat = d.BuyerTaxRegistration.FirstOrDefault(r => (r.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(r.No))?.No.Trim();
        if ((vat != null) && (vat.Length <= 20))
        {
            return (null, country.Value.EnumToString(), "02", vat);
        }
        var other = d.Buyer.SpecifiedLegalOrganization?.ID?.ID?.Trim()
            ?? d.BuyerTaxRegistration.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.No))?.No.Trim();
        return (other != null) && (other.Length <= 20) ? (null, country.Value.EnumToString(), "04", other) : (null, null, null, null);
    } // !Recipient()


    /// <summary>
    /// F1 for an invoice, F2 for a simplified invoice without recipient, R1 (R5 when simplified) for a corrective invoice
    /// </summary>
    internal static string InvoiceType(InvoiceDescriptor d) => d.Type == OpenEInvoice.InvoiceType.Invoice
        ? (_HasBuyer(d) ? "F1" : "F2")
        : (_HasBuyer(d) ? "R1" : "R5");


    internal static List<InvoiceReferencedDocument> Corrected(InvoiceDescriptor d) => d.Type == OpenEInvoice.InvoiceType.Invoice ? []
        :
        [
            .. d.GetInvoiceReferencedDocuments()
                .Where(r => !string.IsNullOrWhiteSpace(r.ID) && r.IssueDateTime.HasValue)
        ];


    /// <summary>
    /// The description of the operation: the notes, else the names of the lines
    /// </summary>
    internal static string Description(InvoiceDescriptor d)
    {
        var notes = string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        var text = notes.Length > 0 ? notes : string.Join(", ", _Items(d).Select(l => l.Name?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct());
        return _Cut(text.Length > 0 ? text : d.InvoiceNo, 500);
    } // !Description()


    /// <summary>
    /// The breakdown by tax treatment and rate, negative for a credit note
    /// </summary>
    internal static List<Detail> Details(InvoiceDescriptor d)
    {
        var sign = d.Type == OpenEInvoice.InvoiceType.CreditNote ? -1m : 1m;
        var foreign = _HasBuyer(d) && (d.Buyer.Country is { } c) && (c != CountryCodes.ES);
        var amounts = _Items(d).Select(item =>
        {
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var allowances = item.SpecifiedTradeAllowanceCharges.Sum(a => a.ChargeIndicator ? a.ActualAmount : -a.ActualAmount);
            var reason = Regex.IsMatch(item.TaxExemptionReason?.Trim() ?? string.Empty, "^E[1-8]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? item.TaxExemptionReason.Trim() : null;
            return (Category: item.TaxCategoryCode ?? TaxCategoryCodes.S, Percent: item.TaxPercent, Reason: reason, Amount: (price * item.BilledQuantity) + allowances);
        }).Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges())
            .Select(a => (Category: a.Tax?.CategoryCode ?? TaxCategoryCodes.S, Percent: a.Tax?.Percent ?? 0m, Reason: (string)null, Amount: a.ChargeIndicator ? a.ActualAmount : -a.ActualAmount)));

        var result = new List<Detail>();
        foreach (var group in amounts.GroupBy(a => (a.Category, Percent: a.Category == TaxCategoryCodes.S ? a.Percent : 0m)))
        {
            var category = group.Key.Category;
            var reason = group.Select(a => a.Reason).FirstOrDefault(r => r != null);
            var basis = Math.Round(group.Sum(a => a.Amount), 2, MidpointRounding.AwayFromZero);
            var detail = new Detail { Regime = category == TaxCategoryCodes.G ? "02" : "01", Basis = sign * basis };
            switch (category)
            {
                case TaxCategoryCodes.S:
                    detail.Qualification = "S1";
                    detail.Rate = group.Key.Percent;
                    detail.Tax = sign * Math.Round(basis * group.Key.Percent / 100m, 2, MidpointRounding.AwayFromZero);
                    break;
                case TaxCategoryCodes.AE:
                    detail.Qualification = "S2";
                    detail.Rate = 0m;
                    break;
                case TaxCategoryCodes.O:
                    detail.Qualification = foreign ? "N2" : "N1";
                    break;
                default:
                    detail.Exemption = reason ?? (category == TaxCategoryCodes.G ? "E2" : category == TaxCategoryCodes.K ? "E5" : "E1");
                    break;
            }
            result.Add(detail);
        }
        return result;
    } // !Details()


    private static bool _HasBuyer(InvoiceDescriptor d) => !string.IsNullOrWhiteSpace(d.Buyer?.Name);
    private static bool _IsNif(string value) => Regex.IsMatch(value ?? string.Empty, "^[0-9A-Z]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("sf", name, InfoNs, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Date(DateTime value) => value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
    private static string _Amount(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorVerifactuWriter
