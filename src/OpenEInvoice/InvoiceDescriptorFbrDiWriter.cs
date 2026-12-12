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
/// Writes the JSON document of Digital Invoicing (DI) of the Federal Board of Revenue (FBR) of Pakistan:
/// a sale invoice or debit note as posted to the DI API (technical specification v1.12)
/// </summary>
internal class InvoiceDescriptorFbrDiWriter : IInvoiceDescriptorWriter
{
    /// <summary>
    /// The names of the product characteristics that carry DI fields of a line
    /// </summary>
    internal const string SaleType = "saleType";
    internal const string UnitName = "uoM";
    internal const string Rate = "rate";
    internal const string SroScheduleNo = "sroScheduleNo";
    internal const string SroItemSerialNo = "sroItemSerialNo";
    internal const string FixedNotifiedValue = "fixedNotifiedValueOrRetailPrice";

    /// <summary>
    /// The scheme names of the other taxes of a line (TradeLineItem.AdditionalTaxes)
    /// </summary>
    internal const string FurtherTax = "FurtherTax";
    internal const string ExtraTax = "ExtraTax";
    internal const string Fed = "FED";
    internal const string Withheld = "SalesTaxWithheld";

    /// <summary>
    /// The sale types written when a line has none
    /// </summary>
    internal const string StandardRate = "Goods at standard rate (default)";
    internal const string ReducedRate = "Goods at Reduced Rate";
    internal const string ExemptGoods = "Exempt Goods";
    internal const string ZeroRate = "Goods at zero-rate";

    /// <summary>
    /// The standard rate of sales tax (percent)
    /// </summary>
    internal const decimal StandardPercent = 18m;

    /// <summary>
    /// The units of measure of the DI reference API (uom) that are known for a UN/ECE unit
    /// </summary>
    internal static readonly (QuantityCodes Code, string Name)[] Units =
    [
        (QuantityCodes.H87, "Numbers, pieces, units"),
        (QuantityCodes.C62, "Numbers, pieces, units"),
        (QuantityCodes.KGM, "KG"),
        (QuantityCodes.MTK, "Square Metre")
    ];


    /// <summary>
    /// A line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Value;
        public decimal Discount;
        public decimal SalesTax;
        public decimal WithheldAmount;
        public decimal Further;
        public decimal Extra;
        public decimal FedAmount;
        public decimal Total => Value + SalesTax + Further + Extra + FedAmount;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.FbrDi)
        {
            throw new UnsupportedException($"The FBR DI writer only writes format {ZUGFeRDFormats.FbrDi}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        using (var json = new JsonOutput(stream))
        {
            json.String("invoiceType", d.Type == InvoiceType.DebitNote ? "Debit Note" : "Sale Invoice");
            json.String("invoiceDate", d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            json.String("sellerNTNCNIC", TaxNumber(d.SellerTaxRegistration));
            json.String("sellerBusinessName", d.Seller.Name);
            json.String("sellerProvince", d.Seller.CountrySubdivisionName);
            json.String("sellerAddress", Address(d.Seller));
            json.String("buyerNTNCNIC", TaxNumber(d.BuyerTaxRegistration));
            json.String("buyerBusinessName", d.Buyer.Name);
            json.String("buyerProvince", d.Buyer.CountrySubdivisionName);
            json.String("buyerAddress", Address(d.Buyer));
            json.String("buyerRegistrationType", TaxNumber(d.BuyerTaxRegistration) == null ? "Unregistered" : "Registered");
            if (d.Type == InvoiceType.DebitNote)
            {
                json.String("invoiceRefNo", Reference(d).ID);
            }
            json.String("scenarioId", options?.FbrDi?.ScenarioId);
            json.StartArray("items");
            foreach (var line in Lines(d))
            {
                var item = line.Item;
                json.StartItem();
                json.String("hsCode", HsCode(item));
                json.String("productDescription", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
                json.String("rate", RateOf(item));
                json.String("uoM", UnitOf(item));
                json.Number("quantity", item.BilledQuantity, 4);
                json.Number("totalValues", line.Total, 2);
                json.Number("valueSalesExcludingST", line.Value, 2);
                json.Number("fixedNotifiedValueOrRetailPrice", decimal.TryParse(Characteristic(item, FixedNotifiedValue), NumberStyles.Float, CultureInfo.InvariantCulture, out var fixedValue) ? fixedValue : 0m, 2);
                json.Number("salesTaxApplicable", line.SalesTax, 2);
                json.Number("salesTaxWithheldAtSource", line.WithheldAmount, 2);
                json.Number("extraTax", line.Extra, 2);
                json.Number("furtherTax", line.Further, 2);
                json.String("sroScheduleNo", Characteristic(item, SroScheduleNo));
                json.Number("fedPayable", line.FedAmount, 2);
                json.Number("discount", line.Discount, 2);
                json.String("saleType", SaleTypeOf(item));
                json.String("sroItemSerialNo", Characteristic(item, SroItemSerialNo));
                json.End();
            }
            json.End(); // !items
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice or InvoiceType.DebitNote))
        {
            return $"FBR Digital Invoicing supports sale invoices and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "FBR Digital Invoicing requires the invoice date.";
        }
        if (d.Currency != CurrencyCodes.PKR)
        {
            return "FBR Digital Invoicing documents are in Pakistani rupees (PKR).";
        }
        if ((TaxNumber(d.SellerTaxRegistration) == null) || _MissingParty(d.Seller))
        {
            return "The seller needs its NTN or CNIC (tax registration FC or VA, 7 or 13 digits), its name, its province (CountrySubdivisionName) and its address.";
        }
        if (_MissingParty(d.Buyer))
        {
            return "The buyer needs its name, its province (CountrySubdivisionName) and its address.";
        }
        if (d.BuyerTaxRegistration.Any(r => !string.IsNullOrWhiteSpace(r.No)) && (TaxNumber(d.BuyerTaxRegistration) == null))
        {
            return "The NTN or CNIC of a registered buyer has 7 or 13 digits.";
        }
        var items = Items(d);
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "FBR Digital Invoicing requires at least one line, every line with a positive quantity and a price.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a description.";
        }
        if (items.Any(l => HsCode(l) == null))
        {
            return "Every line needs its HS code (AddDesignatedProductClassification with DesignatedProductClassificationClassCodes.HS).";
        }
        if (items.Any(l => UnitOf(l) == null))
        {
            return "The unit of a line has no DI name: give the name of the DI reference API (uom) as product characteristic uoM.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator && a.ActualAmount != 0m)))
        {
            return "FBR Digital Invoicing has no charges on the lines; add them to the price.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "FBR Digital Invoicing has no document level allowances or charges; give discounts on the lines.";
        }
        if (items.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => !t.Withheld && (_Scheme(t) == null)))
        {
            return "The other taxes of a line (AdditionalTaxes) are FurtherTax, ExtraTax or FED (SchemeName), or sales tax withheld at source (Withheld).";
        }
        if ((d.Type == InvoiceType.DebitNote) && (Reference(d) == null))
        {
            return "A debit note needs the FBR invoice number of the original invoice (AddInvoiceReferencedDocument).";
        }
        return null;
    } // !_Check()


    private static bool _MissingParty(Party party) => string.IsNullOrWhiteSpace(party?.Name) || string.IsNullOrWhiteSpace(party.CountrySubdivisionName) || (Address(party) == null);


    internal static List<TradeLineItem> Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    internal static InvoiceReferencedDocument Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));


    /// <summary>
    /// The NTN (7 digits) or CNIC (13 digits) of a party, without dashes
    /// </summary>
    internal static string TaxNumber(IEnumerable<TaxRegistration> registrations)
    {
        var list = (registrations ?? []).Where(r => !string.IsNullOrWhiteSpace(r.No)).ToList();
        var no = (list.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.FC) ?? list.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA))?.No;
        no = Regex.Replace(no ?? string.Empty, @"[\s-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        return Regex.IsMatch(no, "^([0-9]{7}|[0-9]{13})$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? no : null;
    } // !TaxNumber()


    internal static string Address(Party party)
    {
        var parts = new[] { party?.Street, party?.Street2, party?.City }.Select(p => p?.Trim()).Where(p => !string.IsNullOrEmpty(p)).ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    } // !Address()


    internal static string Characteristic(TradeLineItem item, string name) =>
        item.ApplicableProductCharacteristics.Where(c => c.Description == name).Select(c => c.Value?.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));


    internal static string HsCode(TradeLineItem item) => item.GetDesignatedProductClassifications()
        .Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS).Select(c => c.ClassCode?.Trim()).FirstOrDefault(c => !string.IsNullOrEmpty(c));


    internal static string UnitOf(TradeLineItem item)
    {
        var name = Characteristic(item, UnitName);
        if (name != null)
        {
            return name;
        }
        var code = item.UnitCode ?? QuantityCodes.H87;
        return Units.Where(u => u.Code == code).Select(u => u.Name).FirstOrDefault();
    } // !UnitOf()


    /// <summary>
    /// The rate as described by the DI reference API (e.g. 18%, Exempt)
    /// </summary>
    internal static string RateOf(TradeLineItem item) => Characteristic(item, Rate) ?? DefaultRate(item.TaxCategoryCode, item.TaxPercent);


    internal static string DefaultRate(TaxCategoryCodes? category, decimal percent) =>
        category == TaxCategoryCodes.E ? "Exempt" : percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";


    internal static string SaleTypeOf(TradeLineItem item) => Characteristic(item, SaleType) ?? DefaultSaleType(item.TaxCategoryCode, item.TaxPercent);


    /// <summary>
    /// The sale type of goods by the tax category and rate
    /// </summary>
    internal static string DefaultSaleType(TaxCategoryCodes? category, decimal percent) => category switch
    {
        TaxCategoryCodes.E => ExemptGoods,
        TaxCategoryCodes.Z => ZeroRate,
        _ when percent == 0m => ZeroRate,
        _ when percent < StandardPercent => ReducedRate,
        _ => StandardRate
    };


    private static string _Scheme(TradeLineItemTax tax)
    {
        var name = tax.SchemeName?.Trim();
        return new[] { FurtherTax, ExtraTax, Fed }.FirstOrDefault(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
    } // !_Scheme()


    private static decimal _Amount(TradeLineItemTax tax, TradeLineItem item, decimal value)
    {
        if (tax.TaxAmount.HasValue)
        {
            return tax.TaxAmount.Value;
        }
        if (tax.Percent.HasValue)
        {
            return value * tax.Percent.Value / 100m;
        }
        return (tax.PerUnitAmount ?? 0m) * item.BilledQuantity;
    } // !_Amount()


    /// <summary>
    /// The lines: the value excluding sales tax is the quantity times the price less the discount
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        foreach (var item in Items(d))
        {
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var value = _Round(item.BilledQuantity * item.NetUnitPrice / basis) - discount;
            var percent = item.TaxCategoryCode is TaxCategoryCodes.E or TaxCategoryCodes.Z ? 0m : item.TaxPercent;
            var taxes = item.AdditionalTaxes ?? [];
            decimal sum(string scheme) => _Round(taxes.Where(t => !t.Withheld && (_Scheme(t) == scheme)).Sum(t => _Amount(t, item, value)));
            lines.Add(new Line
            {
                Item = item,
                Value = value,
                Discount = discount,
                SalesTax = _Round(value * percent / 100m),
                WithheldAmount = _Round(taxes.Where(t => t.Withheld).Sum(t => _Amount(t, item, value))),
                Further = sum(FurtherTax),
                Extra = sum(ExtraTax),
                FedAmount = sum(Fed)
            });
        }
        return lines;
    } // !Lines()


    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorFbrDiWriter
