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
/// Writes the Guatemalan electronic tax document (DTE) of the Superintendencia de Administración Tributaria (SAT, FEL 0.2.0):
/// factura (FACT), nota de crédito (NCRE) and nota de débito (NDEB), before its certification and without the signature
/// </summary>
internal class InvoiceDescriptorFelWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifiers, not URLs
    internal const string Ns = "http://www.sat.gob.gt/dte/fel/0.2.0";
    internal const string NsNote = "http://www.sat.gob.gt/face2/ComplementoReferenciaNota/0.1.0";
#pragma warning restore S5332

    /// <summary>
    /// The VAT rate of Guatemala (percent); prices in a DTE include it
    /// </summary>
    internal const decimal VatRate = 12m;

    private XmlWriter _Writer;
    private bool _Small;


    /// <summary>
    /// A line with its amounts including VAT and its taxable amount and VAT
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public int LineNo;
        public decimal UnitPrice;
        public decimal Price;
        public decimal Discount;
        public decimal Total;
        public decimal Taxable;
        public decimal Vat;
        public bool IsExempt;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.FelGuatemala)
        {
            throw new UnsupportedException($"The FEL writer only writes format {ZUGFeRDFormats.FelGuatemala}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var lines = Lines(d);
        _Small = SmallTaxpayer(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("dte", "GTDocumento", Ns);
            _Writer.WriteAttributeString("xmlns", "ds", null, "http://www.w3.org/2000/09/xmldsig#");
            _Writer.WriteAttributeString("Version", "0.1");
            _Writer.WriteStartElement("dte", "SAT", Ns);
            _Writer.WriteAttributeString("ClaseDocumento", "dte");
            _Writer.WriteStartElement("dte", "DTE", Ns);
            _Writer.WriteAttributeString("ID", "DatosCertificados");
            _Writer.WriteStartElement("dte", "DatosEmision", Ns);
            _Writer.WriteAttributeString("ID", "DatosEmision");

            _Writer.WriteStartElement("dte", "DatosGenerales", Ns);
            _Writer.WriteAttributeString("Tipo", type);
            _Writer.WriteAttributeString("FechaHoraEmision", d.InvoiceDate.Value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "-06:00");
            _Writer.WriteAttributeString("CodigoMoneda", d.Currency.EnumToString());
            _Writer.WriteEndElement(); // !DatosGenerales

            _Writer.WriteStartElement("dte", "Emisor", Ns);
            _Writer.WriteAttributeString("NITEmisor", Nit(d.SellerTaxRegistration));
            _Writer.WriteAttributeString("NombreEmisor", _Cut(d.Seller.Name, 400));
            _Writer.WriteAttributeString("CodigoEstablecimiento", int.Parse(d.Seller.BranchID.Trim(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
            _Writer.WriteAttributeString("NombreComercial", _Cut(d.Seller.SpecifiedLegalOrganization?.TradingBusinessName ?? d.Seller.Name, 255));
            if (!string.IsNullOrWhiteSpace(d.SellerContact?.EmailAddress))
            {
                _Writer.WriteAttributeString("CorreoEmisor", d.SellerContact.EmailAddress.Trim());
            }
            _Writer.WriteAttributeString("AfiliacionIVA", _Small ? "PEQ" : "GEN");
            _WriteAddress("DireccionEmisor", d.Seller);
            _Writer.WriteEndElement(); // !Emisor

            var buyer = Buyer(d);
            _Writer.WriteStartElement("dte", "Receptor", Ns);
            _Writer.WriteAttributeString("IDReceptor", buyer.Id);
            if (buyer.Special != null)
            {
                _Writer.WriteAttributeString("TipoEspecial", buyer.Special);
            }
            _Writer.WriteAttributeString("NombreReceptor", _Cut(string.IsNullOrWhiteSpace(d.Buyer?.Name) ? "Consumidor Final" : d.Buyer.Name, 400));
            if (!string.IsNullOrWhiteSpace(d.BuyerContact?.EmailAddress))
            {
                _Writer.WriteAttributeString("CorreoReceptor", d.BuyerContact.EmailAddress.Trim());
            }
            if (!string.IsNullOrWhiteSpace(d.Buyer?.Street))
            {
                _WriteAddress("DireccionReceptor", d.Buyer);
            }
            _Writer.WriteEndElement(); // !Receptor

            var phrases = Phrases(d, lines);
            if (phrases.Count > 0)
            {
                _Writer.WriteStartElement("dte", "Frases", Ns);
                foreach (var (phrase, scenario) in phrases)
                {
                    _Writer.WriteStartElement("dte", "Frase", Ns);
                    _Writer.WriteAttributeString("TipoFrase", phrase);
                    _Writer.WriteAttributeString("CodigoEscenario", scenario);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !Frases
            }

            _Writer.WriteStartElement("dte", "Items", Ns);
            foreach (var line in lines)
            {
                _WriteLine(line);
            }
            _Writer.WriteEndElement(); // !Items

            _Writer.WriteStartElement("dte", "Totales", Ns);
            if (!_Small)
            {
                _Writer.WriteStartElement("dte", "TotalImpuestos", Ns);
                _Writer.WriteStartElement("dte", "TotalImpuesto", Ns);
                _Writer.WriteAttributeString("NombreCorto", "IVA");
                _Writer.WriteAttributeString("TotalMontoImpuesto", _Number(lines.Sum(l => l.Vat)));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement(); // !TotalImpuestos
            }
            _Element("GranTotal", _Number(lines.Sum(l => l.Total)));
            _Writer.WriteEndElement(); // !Totales

            if (type is "NCRE" or "NDEB")
            {
                var reference = Reference(d);
                _Writer.WriteStartElement("dte", "Complementos", Ns);
                _Writer.WriteStartElement("dte", "Complemento", Ns);
                _Writer.WriteAttributeString("IDComplemento", "ReferenciasNota");
                _Writer.WriteAttributeString("NombreComplemento", "ReferenciasNota");
                _Writer.WriteAttributeString("URIComplemento", NsNote);
                _Writer.WriteStartElement("cno", "ReferenciasNota", NsNote);
                _Writer.WriteAttributeString("Version", "0");
                _Writer.WriteAttributeString("NumeroAutorizacionDocumentoOrigen", reference.Uuid);
                _Writer.WriteAttributeString("FechaEmisionDocumentoOrigen", reference.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                _Writer.WriteAttributeString("MotivoAjuste", _Cut(Reason(d), 200));
                _Writer.WriteAttributeString("SerieDocumentoOrigen", reference.Series);
                _Writer.WriteAttributeString("NumeroDocumentoOrigen", reference.Number);
                _Writer.WriteEndElement(); // !ReferenciasNota
                _Writer.WriteEndElement(); // !Complemento
                _Writer.WriteEndElement(); // !Complementos
            }

            _Writer.WriteEndElement(); // !DatosEmision
            _Writer.WriteEndElement(); // !DTE
            _Writer.WriteEndElement(); // !SAT
            _Writer.WriteEndElement(); // !GTDocumento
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
            return $"The FEL writer supports invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A DTE needs its date.";
        }
        if ((Nit(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The issuer needs its NIT (tax registration FC or VA, digits with check digit, 12345678 or 1234567K) and its name.";
        }
        if (!Regex.IsMatch(d.Seller.BranchID?.Trim() ?? string.Empty, "^0*[1-9][0-9]{0,3}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || string.IsNullOrWhiteSpace(d.Seller.Street) || string.IsNullOrWhiteSpace(d.Seller.City))
        {
            return "The issuer needs its establishment code (Seller.BranchID, 1 to 9999), its address and its municipality (City).";
        }
        if (Buyer(d).Id == null)
        {
            return "The receiver's NIT is digits with check digit; a CUI (13 digits) is given as Buyer.ID, a foreign receiver needs its identification.";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "A DTE needs at least one line.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a description, a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => _IsExempt(l) == null))
        {
            return "The VAT of a line is 12 % (category S) or exempt (E or Z at 0 %); a small taxpayer (pequeño contribuyente) has all lines outside the scope (O at 0 %).";
        }
        if (items.Any(l => l.TaxCategoryCode == TaxCategoryCodes.O) && !SmallTaxpayer(d))
        {
            return "Category O (small taxpayer, pequeño contribuyente) applies to all lines or none.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)))
        {
            return "A DTE has no line charges; add them as lines.";
        }
        if (d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "A DTE has no document allowances or charges; give discounts on the lines.";
        }
        if (Lines(d).Any(l => l.Total < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        if (d.Type != InvoiceType.Invoice)
        {
            var reference = Reference(d);
            if ((reference.Uuid == null) || (reference.Series == null) || (reference.Date == DateTime.MinValue))
            {
                return "A credit or debit note refers to the certified DTE it modifies (AddInvoiceReferencedDocument with its series and number, SERIE-123, its date and, as UniversallyUniqueIdentifier, its authorization number).";
            }
        }
        return null;
    } // !_Check()


    internal static string TypeOf(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "NCRE",
        InvoiceType.DebitNote => "NDEB",
        _ => SmallTaxpayer(d) ? "FPEQ" : "FACT"
    };


    /// <summary>
    /// Whether the issuer is a small taxpayer (pequeño contribuyente, FPEQ): all lines are outside the scope of VAT (category O)
    /// </summary>
    internal static bool SmallTaxpayer(InvoiceDescriptor d)
    {
        var items = _Items(d);
        return (items.Count > 0) && items.All(l => l.TaxCategoryCode == TaxCategoryCodes.O);
    } // !SmallTaxpayer()


    /// <summary>
    /// The NIT: digits and check digit (0-9 or K), without hyphen
    /// </summary>
    internal static string Nit(IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
        .Select(r => Regex.Replace((r.No ?? string.Empty).ToUpperInvariant(), @"^GT|[\s.-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(r => Regex.IsMatch(r, "^[1-9][0-9]{0,11}[0-9K]$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The receiver: its NIT, a CUI (13 digit personal identification, Buyer.ID without scheme), a foreign identification (EXT) or CF (final consumer)
    /// </summary>
    internal static (string Id, string Special) Buyer(InvoiceDescriptor d)
    {
        var foreign = (d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.GT);
        var registered = (d.BuyerTaxRegistration ?? []).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r));
        if (foreign)
        {
            var id = registered ?? d.Buyer.ID?.ID?.Trim();
            var cleaned = id == null ? null : Regex.Replace(id.ToUpperInvariant(), @"[^A-Z0-9&%\-/#=]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
            return cleaned?.Length is >= 3 and <= 18 ? (cleaned, "EXT") : (null, null);
        }
        if (Nit(d.BuyerTaxRegistration) is { } nit)
        {
            return (nit, null);
        }
        var cui = Regex.Replace(d.Buyer?.ID?.SchemeID == null ? d.Buyer?.ID?.ID ?? string.Empty : string.Empty, @"[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (Regex.IsMatch(cui, "^[1-9][0-9]{11,12}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return (cui, "CUI");
        }
        return (registered == null) && (cui.Length == 0) ? ("CF", null) : (null, null);
    } // !Buyer()


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private static bool? _IsExempt(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent == VatRate => false,
        TaxCategoryCodes.E or TaxCategoryCodes.Z or TaxCategoryCodes.O when item.TaxPercent == 0m => true,
        _ => null
    };


    /// <summary>
    /// The lines with their amounts including VAT: the net amounts are multiplied by 1.12 exactly
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in _Items(d))
        {
            no++;
            var exempt = _IsExempt(item) == true;
            var factor = exempt ? 1m : 1m + (VatRate / 100m);
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var discount = Math.Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount), 2, MidpointRounding.AwayFromZero);
            var net = Math.Round(item.BilledQuantity * price, 2, MidpointRounding.AwayFromZero) - discount;
            var total = net * factor;
            lines.Add(new Line
            {
                Item = item,
                LineNo = no,
                UnitPrice = price * factor,
                Price = (net + discount) * factor,
                Discount = discount * factor,
                Total = total,
                Taxable = net,
                Vat = total - net,
                IsExempt = exempt
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The phrases (type and scenario): those of BusinessProcess when given as pairs ("1-1 4-1"), else ISR on quarterly payments (1-1) or, for a small taxpayer, its regime (3-1) on invoices, and
    /// the exemption (4-1) when a line is exempt
    /// </summary>
    internal static List<(string Phrase, string Scenario)> Phrases(InvoiceDescriptor d, List<Line> lines)
    {
        if (_GivenPhrases(d) is { Count: > 0 } given)
        {
            return given;
        }
        var phrases = new List<(string, string)>();
        var small = SmallTaxpayer(d);
        if (d.Type == InvoiceType.Invoice)
        {
            phrases.Add(small ? ("3", "1") : ("1", "1"));
        }
        if (!small && lines.Any(l => l.IsExempt))
        {
            phrases.Add(("4", "1"));
        }
        return phrases;
    } // !Phrases()


    private static List<(string, string)> _GivenPhrases(InvoiceDescriptor d)
    {
        var process = d.BusinessProcess?.Trim();
        if (string.IsNullOrEmpty(process) || !Regex.IsMatch(process, "^([0-9]{1,2}-[0-9]{1,2})( [0-9]{1,2}-[0-9]{1,2})*$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return [];
        }
        return [.. process.Split(' ').Select(p => p.Split('-')).Select(p => (p[0], p[1]))];
    } // !_GivenPhrases()


    /// <summary>
    /// The modified DTE: its authorization number (UUID), series and number, and date
    /// </summary>
    internal static (string Uuid, string Series, string Number, DateTime Date) Reference(InvoiceDescriptor d)
    {
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            var uuid = reference.UniversallyUniqueIdentifier?.Trim().ToUpperInvariant();
            var match = Regex.Match(reference.ID?.Trim() ?? string.Empty, "^(.{1,20})-([0-9]{1,15})$", RegexOptions.None, TimeSpan.FromSeconds(1));
            if (Regex.IsMatch(uuid ?? string.Empty, "^[0-9A-F]{8}-([0-9A-F]{4}-){3}[0-9A-F]{12}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && match.Success)
            {
                return (uuid, match.Groups[1].Value, match.Groups[2].Value, reference.IssueDateTime ?? DateTime.MinValue);
            }
        }
        return (null, null, null, DateTime.MinValue);
    } // !Reference()


    internal static string Reason(InvoiceDescriptor d) => d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
        ?? (d.Type == InvoiceType.CreditNote ? "Nota de crédito" : "Nota de débito");


    /// <summary>
    /// The unit (at most three characters): UNI, KG, LT, M, HR, else the UN/ECE code
    /// </summary>
    internal static string Unit(QuantityCodes? code)
    {
        var unit = code switch
        {
            null or QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.XPP => "UNI",
            QuantityCodes.KGM => "KG",
            QuantityCodes.LTR => "LT",
            QuantityCodes.MTR => "M",
            QuantityCodes.HUR => "HR",
            _ => code.Value.EnumToString()
        };
        return unit.Length <= 3 ? unit : "UNI";
    } // !Unit()


    /// <summary>
    /// Whether a line is a service (S) or goods (B), by its unit
    /// </summary>
    internal static string GoodsOrService(QuantityCodes? code) => code is QuantityCodes.HUR or QuantityCodes.E48 or QuantityCodes.ACT or QuantityCodes.DAY or QuantityCodes.MON or QuantityCodes.MIN ? "S" : "B";


    private void _WriteAddress(string name, Party party)
    {
        _Writer.WriteStartElement("dte", name, Ns);
        _Element("Direccion", _Cut(string.Join(" ", new[] { party.Street, party.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())), 200));
        var postcode = Regex.Replace(party.Postcode ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        _Element("CodigoPostal", postcode.Length > 0 ? postcode : "0");
        _Element("Municipio", _Cut(party.City, 100) ?? "Guatemala");
        _Element("Departamento", _Cut(string.IsNullOrWhiteSpace(party.CountrySubdivisionName) ? party.City : party.CountrySubdivisionName, 100) ?? "Guatemala");
        _Element("Pais", party.Country?.EnumToString() ?? "GT");
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteLine(Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("dte", "Item", Ns);
        _Writer.WriteAttributeString("NumeroLinea", line.LineNo.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteAttributeString("BienOServicio", GoodsOrService(item.UnitCode));
        _Element("Cantidad", _Number(item.BilledQuantity));
        _Element("UnidadMedida", Unit(item.UnitCode));
        _Element("Descripcion", item.Name.Trim());
        _Element("PrecioUnitario", _Number(line.UnitPrice));
        _Element("Precio", _Number(line.Price));
        _Element("Descuento", _Number(line.Discount));
        if (!_Small)
        {
            _Writer.WriteStartElement("dte", "Impuestos", Ns);
            _Writer.WriteStartElement("dte", "Impuesto", Ns);
            _Element("NombreCorto", "IVA");
            _Element("CodigoUnidadGravable", line.IsExempt ? "2" : "1");
            _Element("MontoGravable", _Number(line.Taxable));
            _Element("MontoImpuesto", _Number(line.Vat));
            _Writer.WriteEndElement(); // !Impuesto
            _Writer.WriteEndElement(); // !Impuestos
        }
        _Element("Total", _Number(line.Total));
        _Writer.WriteEndElement(); // !Item
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("dte", name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Number(decimal value) => Math.Round(value, 10, MidpointRounding.AwayFromZero).ToString("0.##########", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorFelWriter
