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
/// Writes the electronic invoice (электронный счёт-фактура, ESF) of the Kazakh tax authority in the import container of the IS ESF (InvoiceV2),
/// without the signature
/// </summary>
internal class InvoiceDescriptorEsfWriter : IInvoiceDescriptorWriter
{
    internal const string ContainerNs = "esf";
    internal const string InvoiceNs = "v2.esf";
    internal const string AbstractNs = "abstractInvoice.esf";

    /// <summary>
    /// Units of measure of the IS ESF classifier
    /// </summary>
    internal static readonly (QuantityCodes Code, string Unit)[] Units =
    [
        (QuantityCodes.H87, "796"), (QuantityCodes.C62, "796"), (QuantityCodes.KGM, "166"), (QuantityCodes.GRM, "163"), (QuantityCodes.TNE, "168"),
        (QuantityCodes.LTR, "112"), (QuantityCodes.MTR, "006"), (QuantityCodes.KMT, "008"), (QuantityCodes.MTK, "055"), (QuantityCodes.MTQ, "113"),
        (QuantityCodes.HUR, "356"), (QuantityCodes.DAY, "359"), (QuantityCodes.MON, "362"), (QuantityCodes.ANN, "366"), (QuantityCodes.SET, "839"),
        (QuantityCodes.E48, "5114")
    ];

    private XmlWriter _Writer;


    /// <summary>
    /// A line with its amounts, negative for the reduction of a credit note
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Quantity;
        public decimal UnitPrice;
        public decimal Net;
        public decimal Vat;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.EsfKazakhstan)
        {
            throw new UnsupportedException($"The ESF writer only writes format {ZUGFeRDFormats.EsfKazakhstan}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var lines = Lines(d);
        var foreign = (d.Buyer.Country != null) && (d.Buyer.Country != CountryCodes.KZ);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument(true);
            _Writer.WriteStartElement("esf", "invoiceContainer", ContainerNs);
            _Writer.WriteStartElement("invoiceSet");
            _Writer.WriteStartElement("v2", "invoice", InvoiceNs);
            _Writer.WriteAttributeString("xmlns", "a", null, AbstractNs);

            _Element("date", _Date(d.InvoiceDate.Value));
            _Element("invoiceType", d.Type == InvoiceType.Invoice ? "ORDINARY_INVOICE" : "ADDITIONAL_INVOICE");
            _Element("num", d.InvoiceNo.Trim());
            _Writer.WriteElementString("operatorFullname", _Cut(d.SellerContact?.Name, 200) ?? string.Empty);
            if (d.Type != InvoiceType.Invoice)
            {
                var related = Related(d);
                _Writer.WriteStartElement("relatedInvoice");
                _Element("date", _Date(related.Date));
                _Element("num", related.Number);
                _Writer.WriteEndElement(); // !relatedInvoice
            }
            _Element("turnoverDate", _Date((d.ActualDeliveryDate ?? d.InvoiceDate.Value).Date));
            _Element("addInf", string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n))));

            _Writer.WriteStartElement("customers");
            _Writer.WriteStartElement("customer");
            _Element("address", _Address(d.Buyer));
            _Element("countryCode", (d.Buyer.Country ?? CountryCodes.KZ).EnumToString());
            _Element("name", d.Buyer.Name);
            if (foreign)
            {
                _Writer.WriteStartElement("statuses");
                _Element("status", "NONRESIDENT");
                _Writer.WriteEndElement(); // !statuses
            }
            else
            {
                _Element("tin", Tin(d.Buyer, d.BuyerTaxRegistration));
            }
            _Writer.WriteEndElement(); // !customer
            _Writer.WriteEndElement(); // !customers

            var contract = d.ContractReferencedDocument;
            _Writer.WriteStartElement("deliveryTerm");
            if (!string.IsNullOrWhiteSpace(contract?.ID))
            {
                _Element("contractDate", contract.IssueDateTime.HasValue ? _Date(contract.IssueDateTime.Value) : null);
                _Element("contractNum", contract.ID);
            }
            _Element("hasContract", string.IsNullOrWhiteSpace(contract?.ID) ? "false" : "true");
            _Writer.WriteEndElement(); // !deliveryTerm

            _Writer.WriteStartElement("productSet");
            _Element("currencyCode", d.Currency.EnumToString());
            if (d.Currency != CurrencyCodes.KZT)
            {
                _Element("currencyRate", _Number(d.TaxExchangeRate ?? 0m, 6));
            }
            _Writer.WriteStartElement("products");
            foreach (var line in lines)
            {
                _WriteProduct(line);
            }
            _Writer.WriteEndElement(); // !products
            _Element("totalExciseAmount", "0");
            _Element("totalNdsAmount", _Number(lines.Sum(l => l.Vat), 2));
            _Element("totalPriceWithTax", _Number(lines.Sum(l => l.Net + l.Vat), 2));
            _Element("totalPriceWithoutTax", _Number(lines.Sum(l => l.Net), 2));
            _Element("totalTurnoverSize", _Number(lines.Sum(l => l.Net), 2));
            _Writer.WriteEndElement(); // !productSet

            _Writer.WriteStartElement("sellers");
            _Writer.WriteStartElement("seller");
            _Element("address", _Address(d.Seller));
            var account = d.CreditorBankAccounts.FirstOrDefault(a => Regex.IsMatch(a.IBAN?.Replace(" ", string.Empty) ?? string.Empty, "^[0-9A-Z]{20}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
            if (account != null)
            {
                _Element("bank", account.BankName);
                _Element("bik", Regex.IsMatch(account.BIC ?? string.Empty, "^[0-9A-Z]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? account.BIC : null);
                _Element("iik", account.IBAN.Replace(" ", string.Empty));
            }
            _Element("name", d.Seller.Name);
            _Element("tin", Tin(d.Seller, d.SellerTaxRegistration));
            _Writer.WriteEndElement(); // !seller
            _Writer.WriteEndElement(); // !sellers

            _Writer.WriteEndElement(); // !invoice
            _Writer.WriteEndElement(); // !invoiceSet
            _Writer.WriteEndElement(); // !invoiceContainer
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteProduct(Line line)
    {
        var item = line.Item;
        var hs = Hs(item);
        _Writer.WriteStartElement("product");
        _Element("catalogTruId", "1");
        _Element("description", item.Name);
        _Element("ndsAmount", _Number(line.Vat, 2));
        if (item.TaxCategoryCode != TaxCategoryCodes.E)
        {
            _Element("ndsRate", ((int)item.TaxPercent).ToString(CultureInfo.InvariantCulture));
        }
        _Element("priceWithTax", _Number(line.Net + line.Vat, 2));
        _Element("priceWithoutTax", _Number(line.Net, 2));
        _Element("quantity", _Number(line.Quantity, 6));
        _Element("truOriginCode", hs == null ? "6" : "5");
        _Element("turnoverSize", _Number(line.Net, 2));
        _Element("unitCode", hs);
        _Element("unitNomenclature", Units.FirstOrDefault(u => u.Code == item.UnitCode).Unit ?? (hs == null ? "5114" : "796"));
        _Element("unitPrice", _Number(line.UnitPrice, 6));
        _Writer.WriteEndElement(); // !product
    } // !_WriteProduct()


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
            return $"The ESF writer supports invoices and, as additional ESF, credit and debit notes, not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "An ESF needs its date.";
        }
        if (!Regex.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty, "^[0-9]{1,30}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The number of an ESF has up to 30 digits.";
        }
        if ((Tin(d.Seller, d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The seller needs its BIN or IIN (twelve digits, as tax registration or legal organization id) and its name.";
        }
        if (string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The ESF needs the name of the buyer.";
        }
        if (((d.Buyer.Country ?? CountryCodes.KZ) == CountryCodes.KZ) && (Tin(d.Buyer, d.BuyerTaxRegistration) == null))
        {
            return "A Kazakh buyer needs its BIN or IIN (twelve digits).";
        }
        if ((d.Currency != CurrencyCodes.KZT) && !(d.TaxExchangeRate > 0m))
        {
            return "An ESF in another currency than tenge needs the exchange rate (TaxExchangeRate).";
        }
        if ((d.Type != InvoiceType.Invoice) && (Related(d).Number == null))
        {
            return "An additional ESF refers to the ESF it changes (AddInvoiceReferencedDocument with its number of up to 30 digits and its date).";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "An ESF needs at least one line.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a name, a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S) switch
        {
            TaxCategoryCodes.S => (l.TaxPercent <= 0m) || (l.TaxPercent != Math.Truncate(l.TaxPercent)),
            TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.G or TaxCategoryCodes.K => l.TaxPercent != 0m,
            _ => true
        }))
        {
            return "The VAT of a line is a whole rate (category S), zero-rated (Z, G or K) or exempt (E).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)) || d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "An ESF has only line discounts: add charges as lines and spread document allowances over the lines.";
        }
        if (Lines(d).Any(l => (d.Type == InvoiceType.CreditNote ? -l.Net : l.Net) < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The BIN or IIN (twelve digits) of a party
    /// </summary>
    internal static string Tin(Party party, IEnumerable<TaxRegistration> registrations) => new[] { party?.SpecifiedLegalOrganization?.ID?.ID }
        .Concat((registrations ?? []).Select(r => r.No))
        .Select(v => Regex.Replace((v ?? string.Empty).Trim().ToUpperInvariant(), "^KZ|[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(v => v.Length == 12);


    /// <summary>
    /// The TN VED (HS) code of goods, up to ten digits; null for works and services
    /// </summary>
    internal static string Hs(TradeLineItem item) => item.GetDesignatedProductClassifications()
        .Where(c => c.ListID is DesignatedProductClassificationClassCodes.HS)
        .Select(c => Regex.Replace(c.ClassCode ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(c => (c.Length >= 4) && (c.Length <= 10));


    /// <summary>
    /// The ESF an additional ESF changes: its number and date
    /// </summary>
    internal static (string Number, DateTime Date) Related(InvoiceDescriptor d)
    {
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            var number = reference.ID?.Trim();
            if (Regex.IsMatch(number ?? string.Empty, "^[0-9]{1,30}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && reference.IssueDateTime.HasValue)
            {
                return (number, reference.IssueDateTime.Value);
            }
        }
        return (null, DateTime.MinValue);
    } // !Related()


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var sign = d.Type == InvoiceType.CreditNote ? -1m : 1m;
        return
        [
            .. _Items(d).Select(item =>
            {
                var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
                var discount = item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator)
                    .Sum(a => a.ActualAmount);
                var net = Math.Round((price * item.BilledQuantity) - discount, 2, MidpointRounding.AwayFromZero);
                return new Line
                {
                    Item = item,
                    Quantity = sign * item.BilledQuantity,
                    UnitPrice = Math.Round(discount == 0m ? price : net / item.BilledQuantity, 6,
                        MidpointRounding.AwayFromZero),
                    Net = sign * net,
                    Vat = sign * Math.Round(net * item.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero)
                };
            })
        ];
    } // !Lines()


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private static string _Address(Party party)
    {
        var parts = new[] { party?.Postcode, party?.City, party?.Street }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    } // !_Address()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Date(DateTime value) => value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    private static string _Number(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorEsfWriter
