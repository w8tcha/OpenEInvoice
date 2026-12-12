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
using System.Text.RegularExpressions;

namespace OpenEInvoice;

/// <summary>
/// Writes the Documento Tributario Electrónico (DTE) of El Salvador as JSON: factura (01, version 2), comprobante de crédito fiscal (03, version 4),
/// nota de crédito (05, version 4) and nota de débito (06, version 4)
/// </summary>
internal class InvoiceDescriptorDteSvWriter : IInvoiceDescriptorWriter
{
    internal const decimal IvaPercent = 13m;
    internal const string IvaCode = "20";
    internal const string IvaName = "Impuesto al Valor Agregado 13%";

    /// <summary>
    /// The names of the product characteristics that carry DTE fields of a line
    /// </summary>
    internal const string ItemType = "tipoItem";
    internal const string UnitCode = "uniMedida";

    /// <summary>
    /// The unit of measure (CAT-014) written for pieces, else 99 (other)
    /// </summary>
    internal const int UnitPiece = 59;
    internal const int UnitOther = 99;

    /// <summary>
    /// The identity documents of a receiver (CAT-022): 36 NIT, 13 DUI, 02 residence card, 03 passport, 37 other
    /// </summary>
    internal static readonly string[] DocumentTypes = ["36", "13", "02", "03", "37"];


    /// <summary>
    /// A line with its amounts: for a factura the price and amounts include IVA
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Price;
        public decimal Discount;
        public decimal NotSubject;
        public decimal Exempt;
        public decimal Taxed;
        public decimal Iva;
        public decimal Withheld;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.DteSv)
        {
            throw new UnsupportedException($"The El Salvador DTE writer only writes format {ZUGFeRDFormats.DteSv}");
        }

        var settings = options?.DteSv ?? new DteSvSettings();
        var error = _Check(descriptor, settings);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var type = TypeOf(d);
        var factura = type == "01";
        var note = type is "05" or "06";
        var lines = Lines(d, factura);
        var reference = Reference(d);

        using (var json = new JsonOutput(stream))
        {
            json.StartObject("identificacion");
            json.Number("version", factura ? 2 : 4, 0);
            json.String("ambiente", settings.Environment);
            json.String("tipoDte", type);
            json.String("numeroControl", ControlNumber(d, type, settings));
            json.String("codigoGeneracion", d.UniversallyUniqueIdentifier.Trim().ToUpperInvariant());
            json.Number("tipoModelo", 1, 0);
            json.Number("tipoOperacion", 1, 0);
            json.Null("tipoContingencia");
            json.Null("motivoContin");
            json.String("fecEmi", d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            json.String("horEmi", d.InvoiceDate.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            json.String("tipoMoneda", "USD");
            if (note)
            {
                json.Null("fusion");
            }
            json.End();

            if (note)
            {
                json.StartArray("documentoRelacionado");
                foreach (var document in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
                {
                    json.StartItem();
                    json.String("tipoDocumento", "03");
                    json.Number("tipoGeneracion", 2, 0);
                    json.String("numeroDocumento", document.ID.Trim());
                    json.String("fechaEmision", document.IssueDateTime.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    json.End();
                }
                json.End();
            }
            else
            {
                json.Null("documentoRelacionado");
            }

            json.StartObject("emisor");
            json.String("nit", Nit(d.SellerTaxRegistration));
            json.StringOrNull("nrc", Nrc(d.SellerTaxRegistration));
            json.String("nombre", d.Seller.Name);
            json.String("codActividad", d.SellerActivityCode);
            json.String("descActividad", d.SellerActivityDescription);
            json.StringOrNull("nombreComercial", d.Seller.SpecifiedLegalOrganization?.TradingBusinessName);
            _WriteAddress(json, d.Seller);
            json.String("telefono", d.SellerContact?.PhoneNo);
            json.String("correo", d.SellerContact?.EmailAddress);
            if (!note)
            {
                json.StringOrNull("codEstable", settings.EstablishmentCode);
                json.StringOrNull("codPuntoVenta", settings.PointOfSaleCode);
            }
            json.End();

            _WriteReceiver(json, d, type);

            if (!note)
            {
                json.Null("otrosDocumentos");
            }
            json.Null("ventaTercero");

            json.StartArray("cuerpoDocumento");
            var no = 0;
            foreach (var line in lines)
            {
                var item = line.Item;
                json.StartItem();
                json.Number("numItem", ++no, 0);
                json.Number("tipoItem", int.TryParse(InvoiceDescriptorFbrDiWriter.Characteristic(item, ItemType), NumberStyles.None, CultureInfo.InvariantCulture, out var itemType) ? itemType : 1, 0);
                if (note)
                {
                    json.String("numeroDocumento", reference.ID.Trim());
                }
                else
                {
                    json.Null("numeroDocumento");
                }
                json.Number("cantidad", item.BilledQuantity, 8);
                json.StringOrNull("codigo", item.SellerAssignedID);
                json.Null("codTributo");
                json.Number("uniMedida", UnitOf(item), 0);
                json.String("descripcion", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
                json.Number("precioUni", line.Price, 8);
                json.Number("montoDescu", line.Discount, 2);
                json.Number("ventaNoSuj", line.NotSubject, 2);
                json.Number("ventaExenta", line.Exempt, 2);
                json.Number("ventaGravada", line.Taxed, 2);
                if (!factura && (line.Taxed != 0m))
                {
                    json.StartArray("tributos");
                    json.StringItem(IvaCode);
                    json.End();
                }
                else
                {
                    json.Null("tributos");
                }
                if (note)
                {
                    json.Number("ivaRete", line.Withheld, 2);
                    json.Number("ivaPerci", 0m, 2);
                    json.Number("totalIva", line.Iva, 2);
                }
                else
                {
                    json.Number("psv", 0m, 2);
                }
                json.Number("noGravado", 0m, 2);
                if (factura)
                {
                    json.Number("ivaItem", line.Iva, 2);
                }
                json.End();
            }
            json.End(); // !cuerpoDocumento

            _WriteSummary(json, d, type, lines);
            json.Null("apendice");
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor, new DteSvSettings());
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


    private static string _Check(InvoiceDescriptor d, DteSvSettings settings)
    {
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"The El Salvador DTE supports invoices (factura, comprobante de crédito fiscal), credit and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A DTE requires the date and time of issue (InvoiceDate).";
        }
        if (d.Currency != CurrencyCodes.USD)
        {
            return "DTE are issued in US dollars (USD).";
        }
        if (!Guid.TryParse(d.UniversallyUniqueIdentifier?.Trim(), out _))
        {
            return "A DTE requires its generation code, a new UUID (UniversallyUniqueIdentifier).";
        }
        var type = TypeOf(d);
        if (ControlNumber(d, type, settings) == null)
        {
            return "The invoice number is the control number (DTE-" + type + "-M001P001-000000000000001) or its sequence of up to 15 digits; the establishment (M, B, S or P and three digits) and point of sale (P and three digits) are set in DteSvSettings.";
        }
        if (settings.Environment is not ("00" or "01"))
        {
            return "The environment (DteSvSettings.Environment) is 00 (test) or 01 (production).";
        }
        if ((Nit(d.SellerTaxRegistration) == null) || ((type != "05") && (type != "06") && (Nrc(d.SellerTaxRegistration) == null)))
        {
            return "The seller needs its NIT (tax registration FC, 9 or 14 digits) and NRC (tax registration VA).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.SellerActivityCode) || string.IsNullOrWhiteSpace(d.SellerActivityDescription))
        {
            return "The seller needs its name and its economic activity (SellerActivityCode, SellerActivityDescription).";
        }
        if (_MissingAddress(d.Seller) || string.IsNullOrWhiteSpace(d.SellerContact?.PhoneNo) || string.IsNullOrWhiteSpace(d.SellerContact?.EmailAddress))
        {
            return "The seller needs its address with the codes of department (CountrySubdivisionName), municipality (CityCode) and district (DistrictCode), its phone and its e-mail (SellerContact).";
        }
        if (type != "01")
        {
            if (string.IsNullOrWhiteSpace(d.Buyer?.Name) || string.IsNullOrWhiteSpace(d.BuyerActivityCode) || string.IsNullOrWhiteSpace(d.BuyerActivityDescription) || _MissingAddress(d.Buyer))
            {
                return "The buyer of a comprobante de crédito fiscal or note needs its name, its economic activity (BuyerActivityCode, BuyerActivityDescription) and its address with the codes of department, municipality and district.";
            }
            if ((type == "03") && ((Nit(d.BuyerTaxRegistration) == null) || (Nrc(d.BuyerTaxRegistration) == null)))
            {
                return "The buyer of a comprobante de crédito fiscal needs its NIT (FC) and NRC (VA).";
            }
            if ((type != "03") && (ReceiverDocument(d.Buyer, d.BuyerTaxRegistration).Number == null))
            {
                return "The buyer of a note needs its NIT (tax registration FC) or identity document (legal organization id with type 13, 02, 03 or 37).";
            }
        }
        var items = Items(d);
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "A DTE requires at least one line, every line with a positive quantity and a price.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a description.";
        }
        if (items.Any(l => Category(l) == null))
        {
            return "The IVA of a line is 13 % (category S), exempt (E) or not subject (O).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator && a.ActualAmount != 0m)))
        {
            return "The DTE has no charges on the lines; add them to the price.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "The DTE has no document level allowances or charges here; give discounts on the lines.";
        }
        if (items.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => !t.Withheld))
        {
            return "The only other tax of a line is IVA withheld (AdditionalTaxes with Withheld = true).";
        }
        if (type is "05" or "06")
        {
            var references = d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)).ToList();
            if ((references.Count == 0) || references.Any(r => !r.IssueDateTime.HasValue))
            {
                return "A note needs the comprobante de crédito fiscal it corrects (AddInvoiceReferencedDocument with its generation code and date).";
            }
        }
        return null;
    } // !_Check()


    private static bool _MissingAddress(Party party) => (party == null) || string.IsNullOrWhiteSpace(party.CountrySubdivisionName) || string.IsNullOrWhiteSpace(party.CityCode)
        || string.IsNullOrWhiteSpace(party.DistrictCode) || (InvoiceDescriptorFbrDiWriter.Address(new Party { Street = party.Street, Street2 = party.Street2 }) == null);


    /// <summary>
    /// The type of DTE: 05 credit note, 06 debit note, 03 comprobante de crédito fiscal for a buyer with NRC, else 01 factura
    /// </summary>
    internal static string TypeOf(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "05",
        InvoiceType.DebitNote => "06",
        _ => Nrc(d.BuyerTaxRegistration) != null ? "03" : "01"
    };


    internal static List<TradeLineItem> Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    internal static InvoiceReferencedDocument Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));


    private static string _Digits(string value) => Regex.Replace(value ?? string.Empty, @"[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));


    /// <summary>
    /// The NIT (tax registration FC): 14 or 9 digits
    /// </summary>
    internal static string Nit(IEnumerable<TaxRegistration> registrations)
    {
        var no = _Digits((registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)));
        return Regex.IsMatch(no, "^([0-9]{14}|[0-9]{9})$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? no : null;
    } // !Nit()


    /// <summary>
    /// The NRC (tax registration VA): 2 to 8 digits
    /// </summary>
    internal static string Nrc(IEnumerable<TaxRegistration> registrations)
    {
        var no = _Digits((registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.VA).Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)));
        return Regex.IsMatch(no, "^[0-9]{2,8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? no : null;
    } // !Nrc()


    /// <summary>
    /// The identity document of a receiver: NIT (36), else the legal organization id with its type (CAT-022, default 13 DUI)
    /// </summary>
    internal static (string Type, string Number) ReceiverDocument(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var nit = Nit(registrations);
        if (nit != null)
        {
            return ("36", nit);
        }
        var id = party?.SpecifiedLegalOrganization?.ID?.ID?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return (null, null);
        }
        var type = party.SpecifiedLegalOrganization.RegistrationTypeCode?.Trim() ?? "13";
        return Array.IndexOf(DocumentTypes, type) >= 0 ? (type, id) : (null, null);
    } // !ReceiverDocument()


    /// <summary>
    /// The control number: the invoice number if it is one, else built from establishment, point of sale and the sequence in the invoice number
    /// </summary>
    internal static string ControlNumber(InvoiceDescriptor d, string type, DteSvSettings settings)
    {
        var no = d.InvoiceNo?.Trim() ?? string.Empty;
        if (Regex.IsMatch(no, $"^DTE-{type}-[MBSP][0-9]{{3}}P[0-9]{{3}}-[0-9]{{15}}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return no;
        }
        if (!Regex.IsMatch(no, "^[0-9]{1,15}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || !Regex.IsMatch(settings.Establishment ?? string.Empty, "^[MBSP][0-9]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || !Regex.IsMatch(settings.PointOfSale ?? string.Empty, "^P[0-9]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return null;
        }
        return $"DTE-{type}-{settings.Establishment}{settings.PointOfSale}-{no.PadLeft(15, '0')}";
    } // !ControlNumber()


    /// <summary>
    /// The category of a line: S taxed at 13 %, E exempt, O not subject
    /// </summary>
    internal static TaxCategoryCodes? Category(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent == IvaPercent => TaxCategoryCodes.S,
        TaxCategoryCodes.E => TaxCategoryCodes.E,
        TaxCategoryCodes.O => TaxCategoryCodes.O,
        _ => null
    };


    internal static int UnitOf(TradeLineItem item)
    {
        if (int.TryParse(InvoiceDescriptorFbrDiWriter.Characteristic(item, UnitCode), NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            return code;
        }
        return item.UnitCode is null or QuantityCodes.H87 or QuantityCodes.C62 ? UnitPiece : UnitOther;
    } // !UnitOf()


    /// <summary>
    /// The lines; in a factura the price, discount and taxed sale include IVA, of which ivaItem is the part of IVA
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d, bool factura)
    {
        var lines = new List<Line>();
        foreach (var item in Items(d))
        {
            var category = Category(item) ?? TaxCategoryCodes.S;
            var factor = factura && (category == TaxCategoryCodes.S) ? 1m + (IvaPercent / 100m) : 1m;
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var price = Math.Round(item.NetUnitPrice / basis * factor, 8, MidpointRounding.AwayFromZero);
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount) * factor);
            var amount = _Round(item.BilledQuantity * price) - discount;
            var line = new Line { Item = item, Price = price, Discount = discount };
            switch (category)
            {
                case TaxCategoryCodes.E:
                    line.Exempt = amount;
                    break;
                case TaxCategoryCodes.O:
                    line.NotSubject = amount;
                    break;
                default:
                    line.Taxed = amount;
                    line.Iva = factura ? _Round(amount * IvaPercent / (100m + IvaPercent)) : _Round(amount * IvaPercent / 100m);
                    break;
            }
            line.Withheld = _Round((item.AdditionalTaxes ?? []).Where(t => t.Withheld).Sum(t => t.TaxAmount ?? (t.Percent.HasValue ? (line.Taxed - (factura ? line.Iva : 0m)) * t.Percent.Value / 100m : 0m)));
            lines.Add(line);
        }
        return lines;
    } // !Lines()


    private static void _WriteAddress(JsonOutput json, Party party)
    {
        json.StartObject("direccion");
        json.String("departamento", party.CountrySubdivisionName);
        json.String("municipio", party.CityCode);
        json.String("distrito", party.DistrictCode);
        json.String("complemento", InvoiceDescriptorFbrDiWriter.Address(new Party { Street = party.Street, Street2 = party.Street2 }));
        json.End();
    } // !_WriteAddress()


    private static void _WriteReceiver(JsonOutput json, InvoiceDescriptor d, string type)
    {
        var buyer = d.Buyer;
        json.StartObject("receptor");
        if (type == "03")
        {
            json.String("nit", Nit(d.BuyerTaxRegistration));
        }
        else
        {
            var (documentType, number) = ReceiverDocument(buyer, d.BuyerTaxRegistration);
            json.StringOrNull("tipoDocumento", documentType);
            json.StringOrNull("numDocumento", number);
        }
        json.StringOrNull("nrc", Nrc(d.BuyerTaxRegistration));
        json.StringOrNull("nombre", buyer?.Name);
        json.StringOrNull("codActividad", d.BuyerActivityCode);
        json.StringOrNull("descActividad", d.BuyerActivityDescription);
        if (type != "01")
        {
            json.StringOrNull("nombreComercial", buyer?.SpecifiedLegalOrganization?.TradingBusinessName);
        }
        if (_MissingAddress(buyer))
        {
            json.Null("direccion");
        }
        else
        {
            _WriteAddress(json, buyer);
        }
        json.StringOrNull("telefono", d.BuyerContact?.PhoneNo);
        json.StringOrNull("correo", d.BuyerContact?.EmailAddress);
        json.End();
    } // !_WriteReceiver()


    private static void _WriteSummary(JsonOutput json, InvoiceDescriptor d, string type, List<Line> lines)
    {
        var factura = type == "01";
        var note = type is "05" or "06";
        var notSubject = lines.Sum(l => l.NotSubject);
        var exempt = lines.Sum(l => l.Exempt);
        var taxed = lines.Sum(l => l.Taxed);
        var sales = notSubject + exempt + taxed;
        var iva = lines.Sum(l => l.Iva);
        var withheld = lines.Sum(l => l.Withheld);
        var total = factura ? sales : sales + iva;

        json.StartObject("resumen");
        json.Number("totalNoSuj", notSubject, 2);
        json.Number("totalExenta", exempt, 2);
        json.Number("totalGravada", taxed, 2);
        json.Number("subTotalVentas", sales, 2);
        if (!note)
        {
            json.Number("descuNoSuj", 0m, 2);
            json.Number("descuExenta", 0m, 2);
            json.Number("descuGravada", 0m, 2);
            json.Number("porcentajeDescuento", 0m, 2);
        }
        json.Number("totalDescu", lines.Sum(l => l.Discount), 2);
        if (!factura && (iva != 0m))
        {
            json.StartArray("tributos");
            json.StartItem();
            json.String("codigo", IvaCode);
            json.String("descripcion", IvaName);
            json.Number("valor", iva, 2);
            json.End();
            json.End();
        }
        else
        {
            json.Null("tributos");
        }
        if (!note)
        {
            json.Number("subTotal", sales, 2);
        }
        if (!factura)
        {
            json.Number("ivaPerci", 0m, 2);
        }
        json.Number("ivaRete", withheld, 2);
        json.Number("montoTotalOperacion", total, 2);
        json.Number("totalNoGravado", 0m, 2);
        json.Number("totalPagar", total - withheld, 2);
        json.Null("totalLetras");
        if (factura || note)
        {
            json.Number("totalIva", iva, 2);
        }
        if (!note)
        {
            json.Number("saldoFavor", 0m, 2);
        }
        var credit = d.GetTradePaymentTerms().Count > 0;
        json.Number("condicionOperacion", credit ? 2 : 1, 0);
        if (!note)
        {
            json.Null("pagos");
        }
        if (type != "05")
        {
            json.Null("numPagoElectronico");
        }
        if (note)
        {
            json.Null("codigoRetencionMH");
        }
        var notes = string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        json.StringOrNull("observaciones", notes);
        json.End();
    } // !_WriteSummary()


    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorDteSvWriter
