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
/// Writes the Jordanian JoFotara e-invoice of the Income and Sales Tax Department (UBL 2.1, profile reporting:1.0): income, general sales tax and special tax invoices and returns
/// </summary>
internal class InvoiceDescriptorJoFotaraWriter : IInvoiceDescriptorWriter
{
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    internal const string ProfileID = "reporting:1.0";

    /// <summary>
    /// The general sales tax rates (percent)
    /// </summary>
    internal static readonly decimal[] Rates = [1m, 2m, 3m, 4m, 5m, 7m, 8m, 10m, 16m];

    /// <summary>
    /// The governorates (CountrySubentityCode)
    /// </summary>
    internal static readonly string[] Governorates = ["JO-AJ", "JO-AM", "JO-AQ", "JO-AT", "JO-AZ", "JO-BA", "JO-IR", "JO-JA", "JO-KA", "JO-MA", "JO-MD", "JO-MN"];

    private XmlWriter _Writer;


    /// <summary>
    /// The tax track of an invoice: income (no sales tax), general sales tax or special tax
    /// </summary>
    internal enum Track
    {
        Income = 1,
        Sales = 2,
        Special = 3
    }


    /// <summary>
    /// An invoice line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Price;
        public decimal Gross;
        public decimal Discount;
        public decimal Net;
        public decimal Special;
        public decimal Tax;
        public string CategoryCode;
        public decimal Percent;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.JoFotara)
        {
            throw new UnsupportedException($"The JoFotara writer only writes format {ZUGFeRDFormats.JoFotara}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var track = TrackOf(d);
        var taxed = track != Track.Income;
        var credit = d.Type == InvoiceType.CreditNote;
        var salesReturn = credit && (track == Track.Sales);
        var lines = Lines(d, track);
        var totals = Totals(lines);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("Invoice", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);
            _Writer.WriteAttributeString("xmlns", "ext", null, Ext);

            _Element("ProfileID", ProfileID);
            _Element("ID", d.InvoiceNo);
            _Element("UUID", d.UniversallyUniqueIdentifier);
            _Element("IssueDate", d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            _Writer.WriteStartElement("cbc", "InvoiceTypeCode", Cbc);
            _Writer.WriteAttributeString("name", TypeName(d, track));
            _Writer.WriteString(credit ? "381" : "388");
            _Writer.WriteEndElement();
            var note = string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
            _Element("Note", Regex.Replace(note, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)));
            _Element("DocumentCurrencyCode", "JOD");
            _Element("TaxCurrencyCode", "JOD");
            if (credit)
            {
                var reference = Reference(d);
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID);
                _Element("UUID", reference.UniversallyUniqueIdentifier);
                _Element("DocumentDescription", _Number(reference.TotalAmount.Value));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            _Writer.WriteStartElement("cac", "AdditionalDocumentReference", Cac);
            _Element("ID", "ICV");
            _Element("UUID", d.InvoiceCounter.Value.ToString(CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();

            // seller: tax number and registered name
            _Writer.WriteStartElement("cac", "AccountingSupplierParty", Cac);
            _Writer.WriteStartElement("cac", "Party", Cac);
            _WriteCountry(null, null, CountryCodes.JO);
            _WritePartyTaxScheme(TaxNumber(d.SellerTaxRegistration));
            _WriteLegalEntity(d.Seller.Name);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();

            var (scheme, buyerID) = BuyerIdentity(d);
            _Writer.WriteStartElement("cac", "AccountingCustomerParty", Cac);
            _Writer.WriteStartElement("cac", "Party", Cac);
            _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
            _Writer.WriteStartElement("cbc", "ID", Cbc);
            _Writer.WriteAttributeString("schemeID", scheme);
            _Writer.WriteString(buyerID);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _WriteCountry(d.Buyer?.Postcode, taxed ? Governorate(d.Buyer) : null, d.Buyer?.Country ?? CountryCodes.JO);
            _WritePartyTaxScheme(taxed ? buyerID : null);
            _WriteLegalEntity(d.Buyer?.Name);
            _Writer.WriteEndElement(); // !Party
            if (!string.IsNullOrWhiteSpace(d.BuyerContact?.PhoneNo))
            {
                _Writer.WriteStartElement("cac", "AccountingContact", Cac);
                _Element("Telephone", d.BuyerContact.PhoneNo);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !AccountingCustomerParty

            // the income source sequence of the seller
            _Writer.WriteStartElement("cac", "SellerSupplierParty", Cac);
            _Writer.WriteStartElement("cac", "Party", Cac);
            _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
            _Element("ID", d.Seller.BranchID);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();

            if (credit)
            {
                // the reason of the return
                _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
                _Writer.WriteStartElement("cbc", "PaymentMeansCode", Cbc);
                _Writer.WriteAttributeString("listID", "UN/ECE 4461");
                _Writer.WriteString("10");
                _Writer.WriteEndElement();
                _Element("InstructionNote", Reason(d));
                _Writer.WriteEndElement();
            }

            // the document discount is the sum of the line discounts
            _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
            _Element("ChargeIndicator", "false");
            _Element("AllowanceChargeReason", "discount");
            _Amount("Amount", totals.Discount);
            _Writer.WriteEndElement();

            if (taxed)
            {
                _Writer.WriteStartElement("cac", "TaxTotal", Cac);
                _Amount("TaxAmount", totals.Tax);
                if (salesReturn)
                {
                    foreach (var group in lines.GroupBy(l => (l.CategoryCode, l.Percent)))
                    {
                        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
                        _Amount("TaxableAmount", group.Sum(l => l.Net));
                        _Amount("TaxAmount", group.Sum(l => l.Tax));
                        _WriteTaxCategory(group.Key.CategoryCode, group.Key.Percent, "VAT");
                        _Writer.WriteEndElement();
                    }
                }
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", Cac);
            _Amount("TaxExclusiveAmount", totals.Gross);
            _Amount("TaxInclusiveAmount", totals.Inclusive);
            _Amount("AllowanceTotalAmount", totals.Discount);
            if (salesReturn)
            {
                _Amount("PrepaidAmount", 0m);
            }
            _Amount("PayableAmount", totals.Inclusive);
            _Writer.WriteEndElement();

            foreach (var line in lines)
            {
                _WriteLine(line, track, salesReturn);
            }

            _Writer.WriteEndElement(); // !Invoice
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote))
        {
            return $"JoFotara supports invoices and returns (credit notes), not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "JoFotara requires the invoice number and date.";
        }
        if (!Guid.TryParse(d.UniversallyUniqueIdentifier?.Trim(), out _))
        {
            return "JoFotara requires a new UUID for every document (UniversallyUniqueIdentifier, e.g. Guid.NewGuid().ToString()).";
        }
        if (d.InvoiceCounter is not > 0)
        {
            return "JoFotara requires the invoice counter (InvoiceCounter, 1, 2, 3, ...).";
        }
        if (d.Currency != CurrencyCodes.JOD)
        {
            return "JoFotara invoices are in Jordanian dinar (JOD).";
        }
        if ((TaxNumber(d.SellerTaxRegistration) == null) || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The seller needs its registered name and its tax number (tax registration VA or FC, digits).";
        }
        if (!Regex.IsMatch(d.Seller.BranchID?.Trim() ?? string.Empty, "^[0-9]+$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The seller needs the income source sequence of the JoFotara portal (Seller.BranchID, digits).";
        }
        var (scheme, _) = BuyerIdentity(d);
        if (scheme == null)
        {
            return "The buyer id must be digits: the tax number (tax registration), or the national or personal number (legal organization id with RegistrationTypeCode NIN or PN).";
        }

        var track = TrackOf(d);
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "JoFotara requires at least one line, every line with a positive quantity and a price; returns are written with positive amounts.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a name.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator && a.ActualAmount != 0m)))
        {
            return "JoFotara has no charges on the lines; add them as lines.";
        }
        if (d.GetTradeAllowances().Any(a => a.ActualAmount != 0m) || d.GetTradeCharges().Any(c => c.ActualAmount != 0m))
        {
            return "JoFotara has no document level allowances or charges; spread discounts over the lines.";
        }
        var lineIDs = Lines(d, track).Select(l => l.ID).ToList();
        if (lineIDs.Distinct().Count() != lineIDs.Count)
        {
            return "The line ids must be unique.";
        }
        foreach (var item in items)
        {
            if (track == Track.Income)
            {
                if (item.TaxPercent != 0m)
                {
                    return "A seller without sales tax registration (VA) issues income invoices, whose lines bear no sales tax.";
                }
            }
            else if (Category(item) == null)
            {
                return "The sales tax of a line is the standard rate (category S at 1, 2, 3, 4, 5, 7, 8, 10 or 16 %), exempt (E) or zero rated (Z, 0 %).";
            }
            if ((item.AdditionalTaxes?.Count > 0) && (track != Track.Special))
            {
                return "Special tax (AdditionalTaxes) is only for sellers registered for sales tax.";
            }
        }
        var payable = Totals(Lines(d, track)).Inclusive;
        var (_, buyerID) = BuyerIdentity(d);
        if (string.IsNullOrWhiteSpace(d.Buyer?.Name) && ((TypeName(d, track)[1] == '2') || (payable > 10000m) || (buyerID != "0")))
        {
            return "The buyer needs a name for receivable invoices, cash invoices above JOD 10,000 and identified buyers.";
        }
        if (d.Type == InvoiceType.CreditNote)
        {
            var reference = Reference(d);
            if ((reference == null) || !Guid.TryParse(reference.UniversallyUniqueIdentifier?.Trim(), out _) || reference.TotalAmount is not > 0m)
            {
                return "A return needs the original invoice (AddInvoiceReferencedDocument) with its number, its UUID (UniversallyUniqueIdentifier) and its total (TotalAmount).";
            }
            if (Reason(d) == null)
            {
                return "A return needs its reason as first note.";
            }
            if (payable > reference.TotalAmount.Value)
            {
                return "A return must not exceed the total of the original invoice.";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The track: special tax if a line has additional taxes, general sales tax if the seller is registered for it (VA), else income
    /// </summary>
    internal static Track TrackOf(InvoiceDescriptor d)
    {
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if (items.Any(l => l.AdditionalTaxes?.Count > 0))
        {
            return Track.Special;
        }
        return d.SellerTaxRegistration.Any(r => r.SchemeID == TaxRegistrationSchemeID.VA) ? Track.Sales : Track.Income;
    } // !TrackOf()


    /// <summary>
    /// The name of the type code: 0, then 1 for cash or 2 for receivable (with payment terms), then the track
    /// </summary>
    internal static string TypeName(InvoiceDescriptor d, Track track)
    {
        var receivable = d.GetTradePaymentTerms().Count > 0;
        return "0" + (receivable ? "2" : "1") + ((int)track).ToString(CultureInfo.InvariantCulture);
    } // !TypeName()


    internal static InvoiceReferencedDocument Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));


    internal static string Reason(InvoiceDescriptor d) => d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));


    internal static string TaxNumber(IEnumerable<TaxRegistration> registrations)
    {
        var no = (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.VA or TaxRegistrationSchemeID.FC)
            .Select(r => Regex.Replace(r.No ?? string.Empty, @"^JO|\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1))).FirstOrDefault(n => n.Length > 0);
        return (no != null) && Regex.IsMatch(no, "^[0-9]+$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? no : null;
    } // !TaxNumber()


    /// <summary>
    /// The id of the buyer: the tax number (TN), the national (NIN) or personal number (PN), or 0 for a walk-in customer
    /// </summary>
    internal static (string Scheme, string ID) BuyerIdentity(InvoiceDescriptor d)
    {
        if (d.BuyerTaxRegistration.Count > 0)
        {
            var tin = TaxNumber(d.BuyerTaxRegistration);
            return tin == null ? (null, null) : ("TN", tin);
        }
        var organization = d.Buyer?.SpecifiedLegalOrganization;
        var id = organization?.ID?.ID?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return ("TN", "0");
        }
        var scheme = organization.RegistrationTypeCode?.Trim() ?? "NIN";
        return (scheme is "NIN" or "PN" or "TN") && Regex.IsMatch(id, "^[0-9]+$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? (scheme, id) : (null, null);
    } // !BuyerIdentity()


    internal static string Governorate(Party party)
    {
        var code = party?.CountrySubdivisionName?.Trim().ToUpperInvariant();
        return Array.IndexOf(Governorates, code) >= 0 ? code : null;
    } // !Governorate()


    /// <summary>
    /// The JoFotara tax category: S standard, Z exempt, O zero rated
    /// </summary>
    internal static string Category(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when Array.IndexOf(Rates, item.TaxPercent) >= 0 => "S",
        TaxCategoryCodes.E => "Z",
        TaxCategoryCodes.Z when item.TaxPercent == 0m => "O",
        _ => null
    };


    internal static List<Line> Lines(InvoiceDescriptor d, Track track)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var price = item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m);
            var gross = _Round(item.BilledQuantity * price);
            var discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            var net = gross - discount;
            var special = track == Track.Special ? _Round((item.AdditionalTaxes ?? []).Sum(t => SpecialTax(t, item, net))) : 0m;
            var category = track == Track.Income ? null : Category(item);
            var percent = category == "S" ? item.TaxPercent : 0m;
            var id = item.AssociatedDocument?.LineID?.Trim();
            lines.Add(new Line
            {
                Item = item,
                ID = string.IsNullOrEmpty(id) ? no.ToString(CultureInfo.InvariantCulture) : id,
                Price = price,
                Gross = gross,
                Discount = discount,
                Net = net,
                Special = special,
                Tax = _Round((net + special) * percent / 100m),
                CategoryCode = category,
                Percent = percent
            });
        }
        return lines;
    } // !Lines()


    /// <summary>
    /// The special tax of a line: its amount, else its rate on the line amount, else its amount per unit
    /// </summary>
    internal static decimal SpecialTax(TradeLineItemTax tax, TradeLineItem item, decimal net)
    {
        if (tax.TaxAmount.HasValue)
        {
            return tax.TaxAmount.Value;
        }
        if (tax.Percent.HasValue)
        {
            return net * tax.Percent.Value / 100m;
        }
        return (tax.PerUnitAmount ?? 0m) * item.BilledQuantity;
    } // !SpecialTax()


    internal static (decimal Gross, decimal Discount, decimal Tax, decimal Inclusive) Totals(List<Line> lines)
    {
        var gross = lines.Sum(l => l.Gross);
        var discount = lines.Sum(l => l.Discount);
        var tax = lines.Sum(l => l.Tax);
        return (gross, discount, tax, gross - discount + lines.Sum(l => l.Special) + tax);
    } // !Totals()


    private void _WriteLine(Line line, Track track, bool salesReturn)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", "InvoiceLine", Cac);
        _Element("ID", line.ID);
        _Writer.WriteStartElement("cbc", "InvoicedQuantity", Cbc);
        _Writer.WriteAttributeString("unitCode", "PCE");
        _Writer.WriteString(item.BilledQuantity.ToString("0.000###", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        if (track != Track.Income)
        {
            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", line.Tax);
            _Amount("RoundingAmount", line.Net + line.Special + line.Tax);
            if (track == Track.Special)
            {
                _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
                _Amount("TaxableAmount", line.Net);
                _Amount("TaxAmount", line.Special);
                _WriteTaxCategory("S", null, "OTH");
                _Writer.WriteEndElement();
            }
            _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
            if (salesReturn || (track == Track.Special))
            {
                _Amount("TaxableAmount", line.Net);
            }
            _Amount("TaxAmount", line.Tax);
            _WriteTaxCategory(line.CategoryCode, line.Percent, "VAT");
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !TaxTotal
        }
        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Name", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", line.Price, true);
        if (salesReturn)
        {
            _Writer.WriteStartElement("cbc", "BaseQuantity", Cbc);
            _Writer.WriteAttributeString("unitCode", "C62");
            _Writer.WriteString("1");
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
        _Element("ChargeIndicator", "false");
        _Element("AllowanceChargeReason", "DISCOUNT");
        _Amount("Amount", line.Discount);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Price
        _Writer.WriteEndElement(); // !InvoiceLine
    } // !_WriteLine()


    private void _WriteTaxCategory(string category, decimal? percent, string scheme)
    {
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeAgencyID", "6");
        _Writer.WriteAttributeString("schemeID", "UN/ECE 5305");
        _Writer.WriteString(category);
        _Writer.WriteEndElement();
        if (percent.HasValue)
        {
            _Element("Percent", percent.Value.ToString("0.00", CultureInfo.InvariantCulture));
        }
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeAgencyID", "6");
        _Writer.WriteAttributeString("schemeID", "UN/ECE 5153");
        _Writer.WriteString(scheme);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteTaxCategory()


    private void _WriteCountry(string postcode, string governorate, CountryCodes country)
    {
        _Writer.WriteStartElement("cac", "PostalAddress", Cac);
        _Element("PostalZone", postcode);
        _Element("CountrySubentityCode", governorate);
        _Writer.WriteStartElement("cac", "Country", Cac);
        _Element("IdentificationCode", country.EnumToString());
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteCountry()


    private void _WritePartyTaxScheme(string companyID)
    {
        _Writer.WriteStartElement("cac", "PartyTaxScheme", Cac);
        _Element("CompanyID", companyID);
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", "VAT");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WritePartyTaxScheme()


    private void _WriteLegalEntity(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
            _Element("RegistrationName", name);
            _Writer.WriteEndElement();
        }
    } // !_WriteLegalEntity()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("cbc", name, Cbc, value.Trim());
        }
    } // !_Element()


    /// <summary>
    /// An amount in fils (three decimals); JoFotara writes the currency as JO
    /// </summary>
    private void _Amount(string name, decimal value, bool price = false)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", "JO");
        _Writer.WriteString(price ? Math.Round(value, 6, MidpointRounding.AwayFromZero).ToString("0.000###", CultureInfo.InvariantCulture) : _Number(value));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static decimal _Round(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value).ToString("0.000", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorJoFotaraWriter
