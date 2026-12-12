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
/// Writes the Taiwanese e-invoice of the Ministry of Finance (MIG 4.1): the invoice (F0401) and, for credit notes, the allowance (G0401)
/// as uploaded to the e-invoice platform, without the envelope of the Turnkey
/// </summary>
internal class InvoiceDescriptorMigTaiwanWriter : IInvoiceDescriptorWriter
{
    internal const string InvoiceNs = "urn:GEINV:eInvoiceMessage:F0401:4.1";
    internal const string AllowanceNs = "urn:GEINV:eInvoiceMessage:G0401:4.1";
    internal const string Consumer = "0000000000";

    private XmlWriter _Writer;
    private string _Ns;


    /// <summary>
    /// A line with its amounts as written
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string TaxType;
        public decimal UnitPrice;
        public decimal Amount;
        public decimal Net;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.MigTaiwan)
        {
            throw new UnsupportedException($"The Taiwanese e-invoice writer only writes format {ZUGFeRDFormats.MigTaiwan}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            if (descriptor.Type == InvoiceType.CreditNote)
            {
                _WriteAllowance(descriptor);
            }
            else
            {
                _WriteInvoice(descriptor);
            }
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteInvoice(InvoiceDescriptor d)
    {
        _Ns = InvoiceNs;
        var consumer = IsConsumer(d);
        var lines = Lines(d, consumer);
        var types = lines.Select(l => l.TaxType).Distinct().ToList();
        var sales = _Round(lines.Where(l => l.TaxType == "1").Sum(l => l.Amount), 0);
        var free = _Round(lines.Where(l => l.TaxType == "3").Sum(l => l.Amount), 0);
        var zero = _Round(lines.Where(l => l.TaxType == "2").Sum(l => l.Amount), 0);
        var tax = consumer ? 0m : _Round(sales * 0.05m, 0);
        var reason = ZeroTaxReason(d);

        _Writer.WriteStartElement("Invoice", _Ns);
        _Writer.WriteStartElement("Main", _Ns);
        _Element("InvoiceNumber", d.InvoiceNo.Trim().ToUpperInvariant());
        _Element("InvoiceDate", d.InvoiceDate.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        _Element("InvoiceTime", d.InvoiceDate.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        _WriteRole("Seller", Ban(d.Seller, d.SellerTaxRegistration), d.Seller, d.SellerContact);
        _WriteRole("Buyer", consumer ? Consumer : Ban(d.Buyer, d.BuyerTaxRegistration), d.Buyer, d.BuyerContact);
        _Element("MainRemark", _Cut(string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n))), 200));
        if (reason != null)
        {
            _Element("CustomsClearanceMark", reason == "71" ? "2" : "1");
        }
        _Element("RelateNumber", _Cut(d.OrderNo, 20));
        _Element("InvoiceType", "07");
        _Element("DonateMark", "0");
        _Element("PrintMark", "Y");
        _Element("RandomNumber", RandomNumber(d));
        _Element("ZeroTaxRateReason", reason);
        _Writer.WriteEndElement(); // !Main

        _Writer.WriteStartElement("Details", _Ns);
        var no = 0;
        foreach (var line in lines)
        {
            _Writer.WriteStartElement("ProductItem", _Ns);
            _Element("Description", _Cut(line.Item.Name, 500));
            _Element("Quantity", _Number(line.Item.BilledQuantity));
            _Element("UnitPrice", _Number(line.UnitPrice));
            _Element("TaxType", line.TaxType);
            _Element("Amount", _Number(line.Amount));
            _Element("SequenceNumber", (++no).ToString("000", CultureInfo.InvariantCulture));
            _Element("Remark", _Cut(line.Item.Description, 120));
            _Element("RelateNumber", _Cut(line.Item.SellerAssignedID, 50));
            _Writer.WriteEndElement(); // !ProductItem
        }
        _Writer.WriteEndElement(); // !Details

        _Writer.WriteStartElement("Amount", _Ns);
        _Element("SalesAmount", _Number(sales));
        _Element("FreeTaxSalesAmount", _Number(free));
        _Element("ZeroTaxSalesAmount", _Number(zero));
        _Element("TaxType", types.Count == 1 ? types[0] : "9");
        _Element("TaxRate", types.Contains("1") ? "0.05" : "0");
        _Element("TaxAmount", _Number(tax));
        _Element("TotalAmount", _Number(sales + free + zero + tax));
        _Writer.WriteEndElement(); // !Amount
        _Writer.WriteEndElement(); // !Invoice
    } // !_WriteInvoice()


    private void _WriteAllowance(InvoiceDescriptor d)
    {
        _Ns = AllowanceNs;
        var consumer = IsConsumer(d);
        var lines = Lines(d, false);
        var original = Original(d);
        var taxes = lines.Select(l => l.TaxType == "1" ? _Round(l.Net * 0.05m, 0) : 0m).ToList();

        _Writer.WriteStartElement("Allowance", _Ns);
        _Writer.WriteStartElement("Main", _Ns);
        _Element("AllowanceNumber", d.InvoiceNo.Trim());
        _Element("AllowanceDate", d.InvoiceDate.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        _WriteRole("Seller", Ban(d.Seller, d.SellerTaxRegistration), d.Seller, d.SellerContact);
        _WriteRole("Buyer", consumer ? Consumer : Ban(d.Buyer, d.BuyerTaxRegistration), d.Buyer, d.BuyerContact);
        _Element("AllowanceType", "2");
        _Writer.WriteEndElement(); // !Main

        _Writer.WriteStartElement("Details", _Ns);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            _Writer.WriteStartElement("ProductItem", _Ns);
            _Element("OriginalInvoiceDate", original.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            _Element("OriginalInvoiceNumber", original.Number);
            _Element("OriginalDescription", _Cut(line.Item.Name, 500));
            _Element("Quantity", _Number(line.Item.BilledQuantity));
            _Element("UnitPrice", _Number(line.UnitPrice));
            _Element("Amount", _Number(line.Amount));
            _Element("Tax", _Number(taxes[i]));
            _Element("AllowanceSequenceNumber", (i + 1).ToString("000", CultureInfo.InvariantCulture));
            _Element("TaxType", line.TaxType);
            _Writer.WriteEndElement(); // !ProductItem
        }
        _Writer.WriteEndElement(); // !Details

        _Writer.WriteStartElement("Amount", _Ns);
        _Element("TaxAmount", _Number(taxes.Sum()));
        _Element("TotalAmount", _Number(lines.Sum(l => l.Amount)));
        _Writer.WriteEndElement(); // !Amount
        _Writer.WriteEndElement(); // !Allowance
    } // !_WriteAllowance()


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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote))
        {
            return $"The Taiwanese e-invoice writer writes invoices (F0401) and credit notes as allowances (G0401), not {d.Type}.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "An e-invoice needs its date.";
        }
        if (d.Currency != CurrencyCodes.TWD)
        {
            return "Taiwanese e-invoices are written in New Taiwan dollars (TWD).";
        }
        if ((d.Type == InvoiceType.Invoice) && !Regex.IsMatch(d.InvoiceNo?.Trim().ToUpperInvariant() ?? string.Empty, "^[A-Z]{2}[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The invoice number is the track of two letters and eight digits assigned by the Ministry of Finance, e.g. KZ10000002.";
        }
        if ((d.Type == InvoiceType.CreditNote) && ((d.InvoiceNo?.Trim().Length ?? 0) is 0 or > 16))
        {
            return "The number of an allowance has 1 to 16 characters.";
        }
        if ((d.Type == InvoiceType.CreditNote) && (Original(d).Number == null))
        {
            return "An allowance refers to the e-invoice it reduces (AddInvoiceReferencedDocument with its number and date).";
        }
        if ((Ban(d.Seller, d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(_Address(d.Seller)))
        {
            return "The seller needs its business administration number (BAN, eight digits, as tax registration or legal organization id), name and address.";
        }
        if (!IsConsumer(d) && string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "A business buyer needs its name.";
        }

        var items = _Items(d);
        if ((items.Count == 0) || (items.Count > 9999))
        {
            return "An e-invoice has 1 to 9999 lines.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a description, a positive quantity and a price.";
        }
        if (items.Any(l => _TaxType(l) == null))
        {
            return "The business tax of a line is 5 % (category S), zero-rated (Z) or exempt (E).";
        }
        if ((d.Type == InvoiceType.Invoice) && items.Any(l => _TaxType(l) == "2") && (ZeroTaxReason(d) == null))
        {
            return "Zero-rated lines need the reason of the zero rate (71 to 79) as TaxExemptionReason.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)) || d.GetTradeAllowances().Any() || d.GetTradeCharges().Any())
        {
            return "An e-invoice has only line discounts: add charges as lines and spread document allowances over the lines.";
        }
        if (Lines(d, false).Any(l => l.Net < 0m))
        {
            return "The discount of a line must not exceed its amount.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// A buyer without business administration number is a consumer (B2C): its prices include the business tax
    /// </summary>
    internal static bool IsConsumer(InvoiceDescriptor d) => Ban(d.Buyer, d.BuyerTaxRegistration) == null;


    /// <summary>
    /// The business administration number (統一編號, eight digits) of a party
    /// </summary>
    internal static string Ban(Party party, IEnumerable<TaxRegistration> registrations) => new[] { party?.SpecifiedLegalOrganization?.ID?.ID }
        .Concat((registrations ?? []).Select(r => r.No))
        .Select(v => Regex.Replace((v ?? string.Empty).Trim().ToUpperInvariant(), "^TW|[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
        .FirstOrDefault(v => (v.Length == 8) && (v != "00000000"));


    /// <summary>
    /// The anti-counterfeit random number: that in UniversallyUniqueIdentifier when it has four digits, else drawn at random
    /// </summary>
    internal static string RandomNumber(InvoiceDescriptor d)
    {
        var given = d.UniversallyUniqueIdentifier?.Trim();
        if (Regex.IsMatch(given ?? string.Empty, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return given;
        }
        var bytes = new byte[4];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(bytes);
        }
        return (BitConverter.ToUInt32(bytes, 0) % 10000u).ToString("0000", CultureInfo.InvariantCulture);
    } // !RandomNumber()


    /// <summary>
    /// The reason of the zero rate (71 to 79) of the first zero-rated line
    /// </summary>
    internal static string ZeroTaxReason(InvoiceDescriptor d) => _Items(d).Where(l => _TaxType(l) == "2").Select(l => l.TaxExemptionReason?.Trim())
        .FirstOrDefault(r => Regex.IsMatch(r ?? string.Empty, "^7[1-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)));


    /// <summary>
    /// The e-invoice an allowance reduces: its number and date
    /// </summary>
    internal static (string Number, DateTime Date) Original(InvoiceDescriptor d)
    {
        foreach (var reference in d.GetInvoiceReferencedDocuments())
        {
            var number = reference.ID?.Trim().ToUpperInvariant();
            if (Regex.IsMatch(number ?? string.Empty, "^[A-Z]{2}[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) && reference.IssueDateTime.HasValue)
            {
                return (number, reference.IssueDateTime.Value);
            }
        }
        return (null, DateTime.MinValue);
    } // !Original()


    /// <summary>
    /// The lines with their amounts: net for businesses and allowances, including the 5 % business tax for consumers
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d, bool consumer) =>
    [
        .. _Items(d).Select(item =>
        {
            var type = _TaxType(item) ?? "1";
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var discount = item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount);
            var net = Math.Round((price * item.BilledQuantity) - discount, 7, MidpointRounding.AwayFromZero);
            var factor = consumer && (type == "1") ? 1.05m : 1m;
            var unitPrice = Math.Round((discount == 0m ? price : net / item.BilledQuantity) * factor, 7,
                MidpointRounding.AwayFromZero);
            return new Line
            {
                Item = item,
                TaxType = type,
                UnitPrice = unitPrice,
                Amount = factor == 1m
                    ? net
                    : Math.Round(unitPrice * item.BilledQuantity, 7, MidpointRounding.AwayFromZero),
                Net = net
            };
        })
    ];


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    /// <summary>
    /// The tax type of a line: 1 taxable at 5 %, 2 zero-rated, 3 exempt; null if not supported
    /// </summary>
    private static string _TaxType(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent == 5m => "1",
        TaxCategoryCodes.Z when item.TaxPercent == 0m => "2",
        TaxCategoryCodes.E when item.TaxPercent == 0m => "3",
        _ => null
    };


    private void _WriteRole(string name, string identifier, Party party, Contact contact)
    {
        _Writer.WriteStartElement(name, _Ns);
        _Element("Identifier", identifier);
        _Element("Name", _Cut(party?.Name, 60) ?? "消費者");
        _Element("Address", _Cut(_Address(party), 100));
        _Element("PersonInCharge", _Cut(contact?.Name, 30));
        _Element("TelephoneNumber", _Cut(contact?.PhoneNo, 26));
        _Element("EmailAddress", _Cut(contact?.EmailAddress, 400));
        _Writer.WriteEndElement();
    } // !_WriteRole()


    private static string _Address(Party party)
    {
        if (string.IsNullOrWhiteSpace(party?.Street))
        {
            return null;
        }
        var city = party.City?.Trim();
        return string.IsNullOrEmpty(city) || party.Street.Contains(city) ? party.Street.Trim() : city + party.Street.Trim();
    } // !_Address()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, _Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value, 7).ToString("0.#######", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorMigTaiwanWriter
