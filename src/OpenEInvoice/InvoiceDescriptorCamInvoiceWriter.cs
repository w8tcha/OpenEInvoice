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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Cambodian CamInvoice e-invoice of the General Department of Taxation (GDT): a UBL 2.1 invoice, credit note or debit note
/// with value added tax and the other taxes of a line (specific tax, public lighting tax, accommodation tax)
/// </summary>
internal class InvoiceDescriptorCamInvoiceWriter : IInvoiceDescriptorWriter
{
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    /// <summary>
    /// The taxes besides VAT: specific tax, public lighting tax and accommodation tax
    /// </summary>
    internal static readonly string[] OtherSchemes = ["SP", "PLT", "AT"];

    /// <summary>
    /// The company id written when a party has no Ministry of Commerce registration
    /// </summary>
    internal const string NoCompanyID = "0000";

    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// A tax of a line, or a subtotal of the document
    /// </summary>
    internal sealed class LineTax
    {
        public string Scheme;
        public string Category;
        public decimal? Percent;
        public decimal Basis;
        public decimal Amount;
    }


    /// <summary>
    /// An invoice line with its calculated amounts; the other taxes come first, VAT last
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Price;
        public decimal Net;
        public List<AbstractTradeAllowanceCharge> AllowanceCharges;
        public List<LineTax> Taxes;
        public LineTax Vat => Taxes[Taxes.Count - 1];
    }


    /// <summary>
    /// The document totals
    /// </summary>
    internal sealed class Totals
    {
        public List<LineTax> Subtotals;
        public List<AbstractTradeAllowanceCharge> AllowanceCharges;
        public decimal LineExtension;
        public decimal Allowances;
        public decimal Charges;
        public decimal TaxExclusive;
        public decimal Tax;
        public decimal TaxInclusive;
        public decimal Prepaid;
        public decimal Payable;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.CamInvoice)
        {
            throw new UnsupportedException($"The CamInvoice writer only writes format {ZUGFeRDFormats.CamInvoice}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var kind = Kind(d);
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var totals = Calculate(d, lines);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement(kind, $"urn:oasis:names:specification:ubl:schema:xsd:{kind}-2");
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);

            _Element("UBLVersionID", "2.1");
            _Element("ID", d.InvoiceNo);
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            if (kind == "Invoice")
            {
                var dueDate = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
                if (dueDate.HasValue)
                {
                    _Element("DueDate", _Date(dueDate.Value));
                }
                _Writer.WriteStartElement("cbc", "InvoiceTypeCode", Cbc);
                _Writer.WriteAttributeString("listID", "UN/ECE 1001 Subset");
                _Writer.WriteString(d.Type == InvoiceType.TaxInvoice ? "388" : "380");
                _Writer.WriteEndElement();
            }
            else
            {
                _Element("Note", Reason(d));
            }
            _Element("DocumentCurrencyCode", _Currency);
            if (kind != "Invoice")
            {
                var reference = Reference(d);
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID);
                _Element("UUID", reference.UniversallyUniqueIdentifier);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            foreach (var document in d.GetAdditionalReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _WriteAdditionalDocument(document);
            }

            _WriteParty("AccountingSupplierParty", d.Seller, d.SellerContact, d.SellerTaxRegistration, d.SellerElectronicAddress);
            _WriteParty("AccountingCustomerParty", d.Buyer, d.BuyerContact, d.BuyerTaxRegistration, d.BuyerElectronicAddress);

            // the three UBL documents order these elements differently
            switch (kind)
            {
                case "Invoice":
                    _WritePaymentTerms(d);
                    _WriteAllowanceCharges(totals.AllowanceCharges);
                    _WriteExchangeRate(d);
                    break;
                case "CreditNote":
                    _WritePaymentTerms(d);
                    _WriteExchangeRate(d);
                    _WriteAllowanceCharges(totals.AllowanceCharges);
                    break;
                default:
                    _WriteAllowanceCharges(totals.AllowanceCharges);
                    _WritePaymentTerms(d);
                    _WriteExchangeRate(d);
                    break;
            }

            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", totals.Tax);
            foreach (var subtotal in totals.Subtotals)
            {
                _WriteSubtotal(subtotal);
            }
            _Writer.WriteEndElement();

            _Writer.WriteStartElement("cac", kind == "DebitNote" ? "RequestedMonetaryTotal" : "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", totals.LineExtension);
            _Amount("TaxExclusiveAmount", totals.TaxExclusive);
            _Amount("TaxInclusiveAmount", totals.TaxInclusive);
            if (totals.AllowanceCharges.Any(a => !a.ChargeIndicator))
            {
                _Amount("AllowanceTotalAmount", totals.Allowances);
            }
            if (totals.AllowanceCharges.Any(a => a.ChargeIndicator))
            {
                _Amount("ChargeTotalAmount", totals.Charges);
            }
            if (totals.Prepaid != 0m)
            {
                _Amount("PrepaidAmount", totals.Prepaid);
            }
            _Amount("PayableAmount", totals.Payable);
            _Writer.WriteEndElement();

            foreach (var line in lines)
            {
                _WriteLine(kind, line);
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"CamInvoice supports invoices (Invoice, TaxInvoice), credit notes and debit notes, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "CamInvoice requires the document number and date.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || (CamInvoiceID(d.Seller, d.SellerElectronicAddress) == null))
        {
            return "The seller needs its registered name (Name) and its CamInvoice ID (Seller.ID, e.g. KHUID00001234, or the electronic address).";
        }
        if (TaxNumber(d.SellerTaxRegistration) == null)
        {
            return "The seller needs its VAT number (VATTIN, tax registration VA or FC).";
        }
        if (string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The buyer needs a name.";
        }
        if ((d.Currency != CurrencyCodes.KHR) && (d.TaxExchangeRate is not > 0m))
        {
            return "An invoice in another currency than Khmer riel needs the riel per unit of the currency from the National Bank of Cambodia (TaxExchangeRate).";
        }

        var items = Items(d);
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "CamInvoice requires at least one line, every line with a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a name.";
        }
        if (items.Any(l => VatCategory(l) == null))
        {
            return "The VAT of a line is standard rated (category S with a rate) or zero rated (category Z, 0 %).";
        }
        if (items.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => (SchemeOf(t) == null) || (!t.TaxAmount.HasValue && !t.Percent.HasValue && !t.PerUnitAmount.HasValue)))
        {
            return "The other taxes of a line (AdditionalTaxes) need their scheme (SchemeName SP for specific tax, PLT for public lighting tax, AT for accommodation tax) and a rate or amount.";
        }
        var lines = Lines(d);
        var groups = _VatGroups(lines);
        if (_DocumentAllowanceCharges(d).Any(c => _GroupOf(groups, c) == null))
        {
            return "Every document allowance or charge needs the VAT category and rate of a line.";
        }
        if (d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote)
        {
            if (Reference(d) == null)
            {
                return "A credit or debit note needs the original invoice (AddInvoiceReferencedDocument).";
            }
            if (Reason(d) == null)
            {
                return "A credit or debit note needs its reason as note.";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The UBL document: Invoice, CreditNote or DebitNote
    /// </summary>
    internal static string Kind(InvoiceDescriptor d) => d.Type switch
    {
        InvoiceType.CreditNote => "CreditNote",
        InvoiceType.DebitNote => "DebitNote",
        _ => "Invoice"
    };


    internal static List<TradeLineItem> Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    internal static InvoiceReferencedDocument Reference(InvoiceDescriptor d) => d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));


    internal static string Reason(InvoiceDescriptor d)
    {
        var notes = d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
        return notes.Count == 0 ? null : string.Join(" ", notes);
    } // !Reason()


    /// <summary>
    /// The CamInvoice ID of a party: its id, else its electronic address
    /// </summary>
    internal static string CamInvoiceID(Party party, ElectronicAddress address)
    {
        var id = party?.ID?.ID?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            id = address?.Address?.Trim();
        }
        return string.IsNullOrEmpty(id) ? null : id;
    } // !CamInvoiceID()


    internal static string TaxNumber(IEnumerable<TaxRegistration> registrations)
    {
        var list = (registrations ?? []).Where(r => !string.IsNullOrWhiteSpace(r.No)).ToList();
        return (list.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA) ?? list.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.FC))?.No.Trim();
    } // !TaxNumber()


    /// <summary>
    /// The VAT category of a line: S standard rated, Z zero rated
    /// </summary>
    internal static string VatCategory(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent > 0m => "S",
        TaxCategoryCodes.Z when item.TaxPercent == 0m => "Z",
        _ => null
    };


    /// <summary>
    /// The scheme of another tax of a line: SP, PLT or AT
    /// </summary>
    internal static string SchemeOf(TradeLineItemTax tax)
    {
        var scheme = tax.SchemeName?.Trim().ToUpperInvariant();
        return Array.IndexOf(OtherSchemes, scheme) >= 0 ? scheme : null;
    } // !Scheme()


    /// <summary>
    /// Another tax of a line: its amount, else its rate on the line amount, else its amount per unit
    /// </summary>
    internal static decimal OtherTax(TradeLineItemTax tax, TradeLineItem item, decimal net)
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
    } // !OtherTax()


    /// <summary>
    /// The lines with their amounts; VAT is charged on the line amount plus the other taxes of the line
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in Items(d))
        {
            no++;
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var price = Math.Round(item.NetUnitPrice / basis, 6, MidpointRounding.AwayFromZero);
            var allowanceCharges = item.SpecifiedTradeAllowanceCharges.Where(a => a.ActualAmount != 0m).ToList();
            var net = _Round(item.BilledQuantity * price) + allowanceCharges.Sum(a => (a.ChargeIndicator ? 1m : -1m) * _Round(a.ActualAmount));
            var taxes = (item.AdditionalTaxes ?? []).Select(t => new LineTax
            {
                Scheme = SchemeOf(t),
                Category = "S",
                Percent = t.Percent,
                Basis = net,
                Amount = _Round(OtherTax(t, item, net))
            }).ToList();
            var category = VatCategory(item) ?? "S";
            var percent = category == "Z" ? 0m : item.TaxPercent;
            var vatBasis = net + taxes.Sum(t => t.Amount);
            taxes.Add(new LineTax { Scheme = "VAT", Category = category, Percent = percent, Basis = vatBasis, Amount = _Round(vatBasis * percent / 100m) });
            lines.Add(new Line
            {
                Item = item,
                ID = no.ToString(CultureInfo.InvariantCulture),
                Price = price,
                Net = net,
                AllowanceCharges = allowanceCharges,
                Taxes = taxes
            });
        }
        return lines;
    } // !Lines()


    private static List<AbstractTradeAllowanceCharge> _DocumentAllowanceCharges(InvoiceDescriptor d) =>
    [
        .. d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges())
            .Where(a => a.ActualAmount != 0m)
    ];


    private static List<LineTax> _VatGroups(List<Line> lines) =>
    [
        .. lines.GroupBy(l => (l.Vat.Category, l.Vat.Percent))
            .Select(g => new LineTax
            {
                Scheme = "VAT", Category = g.Key.Category, Percent = g.Key.Percent, Basis = g.Sum(l => l.Vat.Basis),
                Amount = g.Sum(l => l.Vat.Amount)
            })
    ];


    /// <summary>
    /// The VAT subtotal a document allowance or charge belongs to: by its category and rate, else the only one
    /// </summary>
    private static LineTax _GroupOf(List<LineTax> groups, AbstractTradeAllowanceCharge charge)
    {
        var category = charge.Tax?.CategoryCode switch
        {
            TaxCategoryCodes.S => "S",
            TaxCategoryCodes.Z => "Z",
            _ => null
        };
        if (category != null)
        {
            var percent = category == "Z" ? 0m : charge.Tax.Percent;
            var match = groups.FirstOrDefault(g => (g.Category == category) && (g.Percent == percent));
            if (match != null)
            {
                return match;
            }
        }
        return groups.Count == 1 ? groups[0] : null;
    } // !_GroupOf()


    /// <summary>
    /// The subtotals (VAT first, then the other taxes) and the totals; a document allowance or charge changes the VAT basis of its category
    /// </summary>
    internal static Totals Calculate(InvoiceDescriptor d, List<Line> lines)
    {
        var allowanceCharges = _DocumentAllowanceCharges(d);
        var subtotals = _VatGroups(lines);
        foreach (var charge in allowanceCharges)
        {
            var group = _GroupOf(subtotals, charge);
            var amount = (charge.ChargeIndicator ? 1m : -1m) * _Round(charge.ActualAmount);
            group.Basis += amount;
            group.Amount += _Round(amount * group.Percent.Value / 100m);
        }
        subtotals.AddRange(lines.SelectMany(l => l.Taxes.Take(l.Taxes.Count - 1)).GroupBy(t => (t.Scheme, t.Percent))
            .Select(g => new LineTax { Scheme = g.Key.Scheme, Category = "S", Percent = g.Key.Percent, Basis = g.Sum(t => t.Basis), Amount = g.Sum(t => t.Amount) }));

        var totals = new Totals
        {
            Subtotals = subtotals,
            AllowanceCharges = allowanceCharges,
            LineExtension = lines.Sum(l => l.Net),
            Allowances = allowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => _Round(a.ActualAmount)),
            Charges = allowanceCharges.Where(a => a.ChargeIndicator).Sum(a => _Round(a.ActualAmount)),
            Tax = subtotals.Sum(s => s.Amount),
            Prepaid = _Round(d.TotalPrepaidAmount ?? 0m)
        };
        totals.TaxExclusive = totals.LineExtension - totals.Allowances + totals.Charges;
        totals.TaxInclusive = totals.TaxExclusive + totals.Tax;
        totals.Payable = totals.TaxInclusive - totals.Prepaid;
        return totals;
    } // !Calculate()


    private void _WriteAdditionalDocument(AdditionalReferencedDocument document)
    {
        _Writer.WriteStartElement("cac", "AdditionalDocumentReference", Cac);
        _Element("ID", document.ID);
        _Element("DocumentDescription", document.Name);
        if ((document.AttachmentBinaryObject?.Length > 0) || !string.IsNullOrWhiteSpace(document.URIID))
        {
            _Writer.WriteStartElement("cac", "Attachment", Cac);
            if (document.AttachmentBinaryObject?.Length > 0)
            {
                _Writer.WriteStartElement("cbc", "EmbeddedDocumentBinaryObject", Cbc);
                _Writer.WriteAttributeString("mimeCode", document.MimeType);
                if (!string.IsNullOrWhiteSpace(document.Filename))
                {
                    _Writer.WriteAttributeString("filename", document.Filename);
                }
                _Writer.WriteBase64(document.AttachmentBinaryObject, 0, document.AttachmentBinaryObject.Length);
                _Writer.WriteEndElement();
            }
            else
            {
                _Writer.WriteStartElement("cac", "ExternalReference", Cac);
                _Element("URI", document.URIID);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteAdditionalDocument()


    private void _WriteParty(string element, Party party, Contact contact, IEnumerable<TaxRegistration> registrations, ElectronicAddress address)
    {
        _Writer.WriteStartElement("cac", element, Cac);
        _Writer.WriteStartElement("cac", "Party", Cac);
        _Element("EndpointID", CamInvoiceID(party, address));
        var tradingName = party?.SpecifiedLegalOrganization?.TradingBusinessName;
        if (!string.IsNullOrWhiteSpace(tradingName))
        {
            _Writer.WriteStartElement("cac", "PartyName", Cac);
            _Element("Name", tradingName);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "PostalAddress", Cac);
        _Element("StreetName", party?.Street);
        _Element("AdditionalStreetName", party?.Street2);
        _Element("CityName", party?.City);
        _Element("PostalZone", party?.Postcode);
        if (party?.Country.HasValue == true)
        {
            _Writer.WriteStartElement("cac", "Country", Cac);
            _Element("IdentificationCode", party.Country.Value.EnumToString());
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !PostalAddress
        var tin = TaxNumber(registrations);
        if (tin != null)
        {
            _Writer.WriteStartElement("cac", "PartyTaxScheme", Cac);
            _Element("CompanyID", tin);
            _Writer.WriteStartElement("cac", "TaxScheme", Cac);
            _Element("ID", "VAT");
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
        _Element("RegistrationName", party?.Name);
        var companyID = party?.SpecifiedLegalOrganization?.ID?.ID;
        _Element("CompanyID", string.IsNullOrWhiteSpace(companyID) ? NoCompanyID : companyID);
        _Writer.WriteEndElement();
        var name = string.IsNullOrWhiteSpace(contact?.Name) ? party?.ContactName : contact.Name;
        if (!string.IsNullOrWhiteSpace(name) || !string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            _Writer.WriteStartElement("cac", "Contact", Cac);
            _Element("Name", name);
            _Element("Telephone", contact?.PhoneNo);
            _Element("ElectronicMail", contact?.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteParty()


    private void _WritePaymentTerms(InvoiceDescriptor d)
    {
        var note = string.Join(" ", d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        if (note.Length > 0)
        {
            _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
            _Element("Note", note);
            _Writer.WriteEndElement();
        }
    } // !_WritePaymentTerms()


    private void _WriteAllowanceCharges(IEnumerable<AbstractTradeAllowanceCharge> allowanceCharges)
    {
        foreach (var charge in allowanceCharges)
        {
            _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
            _Element("ChargeIndicator", charge.ChargeIndicator ? "true" : "false");
            _Element("AllowanceChargeReason", charge.Reason);
            _Amount("Amount", charge.ActualAmount);
            _Writer.WriteEndElement();
        }
    } // !_WriteAllowanceCharges()


    private void _WriteExchangeRate(InvoiceDescriptor d)
    {
        if (d.Currency != CurrencyCodes.KHR)
        {
            _Writer.WriteStartElement("cac", "TaxExchangeRate", Cac);
            _Element("SourceCurrencyCode", d.Currency.EnumToString());
            _Element("TargetCurrencyCode", "KHR");
            _Element("CalculationRate", d.TaxExchangeRate.Value.ToString("0.######", CultureInfo.InvariantCulture));
            _Writer.WriteEndElement();
        }
    } // !_WriteExchangeRate()


    private void _WriteSubtotal(LineTax tax)
    {
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", tax.Basis);
        _Amount("TaxAmount", tax.Amount);
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Element("ID", tax.Category);
        if (tax.Percent.HasValue)
        {
            _Element("Percent", tax.Percent.Value.ToString("0.##", CultureInfo.InvariantCulture));
        }
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", tax.Scheme);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !TaxCategory
        _Writer.WriteEndElement();
    } // !_WriteSubtotal()


    private void _WriteLine(string kind, Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", kind + "Line", Cac);
        _Element("ID", line.ID);
        _Writer.WriteStartElement("cbc", kind switch { "CreditNote" => "CreditedQuantity", "DebitNote" => "DebitedQuantity", _ => "InvoicedQuantity" }, Cbc);
        _Writer.WriteAttributeString("unitCode", item.UnitCode?.EnumToString() ?? "C62");
        _Writer.WriteString(item.BilledQuantity.ToString("0.######", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        // an invoice line has its allowances and charges before the taxes, credit and debit note lines after them
        if (kind == "Invoice")
        {
            _WriteAllowanceCharges(line.AllowanceCharges);
        }
        _Writer.WriteStartElement("cac", "TaxTotal", Cac);
        _Amount("TaxAmount", line.Taxes.Sum(t => t.Amount));
        foreach (var tax in line.Taxes)
        {
            _WriteSubtotal(tax);
        }
        _Writer.WriteEndElement();
        if (kind != "Invoice")
        {
            _WriteAllowanceCharges(line.AllowanceCharges);
        }

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", item.Description);
        _Element("Name", string.IsNullOrWhiteSpace(item.Name) ? item.Description : item.Name);
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification", Cac);
            _Element("ID", item.SellerAssignedID);
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(item.GlobalID?.ID))
        {
            _Writer.WriteStartElement("cac", "StandardItemIdentification", Cac);
            _Writer.WriteStartElement("cbc", "ID", Cbc);
            if (item.GlobalID.SchemeID.HasValue)
            {
                _Writer.WriteAttributeString("schemeID", item.GlobalID.SchemeID.Value.EnumToString());
            }
            _Writer.WriteString(item.GlobalID.ID.Trim());
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        if (item.OriginTradeCountry.HasValue)
        {
            _Writer.WriteStartElement("cac", "OriginCountry", Cac);
            _Element("IdentificationCode", item.OriginTradeCountry.Value.EnumToString());
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", line.Price, true);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Line
    } // !_WriteLine()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("cbc", name, Cbc, value.Trim());
        }
    } // !_Element()


    private void _Amount(string name, decimal value, bool price = false)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(price ? value.ToString("0.00####", CultureInfo.InvariantCulture) : _Round(value).ToString("0.00", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorCamInvoiceWriter
