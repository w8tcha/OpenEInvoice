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
/// Writes the Core Invoice and the Credit Note of the Digital Business Networks Alliance (DBNAlliance, United States):
/// UBL 2.3 with the X12 code lists for units of measure, payment means and tax types
/// </summary>
internal class InvoiceDescriptorDbnaWriter : IInvoiceDescriptorWriter
{
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string InvoiceCustomization = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2::Invoice##DBNAlliance-1.0-data-Core";
    internal const string CreditNoteCustomization = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2::CreditNote##DBNAlliance-1.0-data-Core";

    /// <summary>
    /// The scheme of the tax category: the X12 tax type code list (the profile does not name the value)
    /// </summary>
    internal const string TaxTypeScheme = "X12TaxType";

    /// <summary>
    /// The scheme of a federal employer identification number
    /// </summary>
    internal const string EinScheme = "US:EIN";

    /// <summary>
    /// The units of measure of UN/ECE recommendation 20 with their X12 code
    /// </summary>
    internal static readonly (QuantityCodes Unit, string Code)[] Units =
    [
        (QuantityCodes.H87, "EA"), (QuantityCodes.C62, "EA"), (QuantityCodes.HUR, "HR"), (QuantityCodes.MIN, "MJ"), (QuantityCodes.DAY, "DA"),
        (QuantityCodes.WEE, "WK"), (QuantityCodes.MON, "MO"), (QuantityCodes.KGM, "KG"), (QuantityCodes.GRM, "GR"), (QuantityCodes.LBR, "LB"),
        (QuantityCodes.TNE, "MP"), (QuantityCodes.LTR, "LT"), (QuantityCodes.MLT, "ML"), (QuantityCodes.GLL, "GA"), (QuantityCodes.MTR, "MR"),
        (QuantityCodes.CMT, "CM"), (QuantityCodes.FOT, "FT"), (QuantityCodes.INH, "IN"), (QuantityCodes.YRD, "YD"), (QuantityCodes.MTK, "SM"),
        (QuantityCodes.FTK, "SF"), (QuantityCodes.DZN, "DZ"), (QuantityCodes.XPK, "PK"), (QuantityCodes.XBX, "BX"), (QuantityCodes.XCS, "CA")
    ];

    /// <summary>
    /// The tax types of UN/ECE 5153 with their X12 tax type code
    /// </summary>
    internal static readonly (TaxTypes Type, string Code)[] TaxCodes =
    [
        (TaxTypes.SIT, "ST"), (TaxTypes.LOC, "LT"), (TaxTypes.FET, "FT"), (TaxTypes.VAT, "VA"), (TaxTypes.GST, "GS"), (TaxTypes.OTH, "OT")
    ];

    /// <summary>
    /// The payment means codes of the profile that are UN/ECE 4461 codes as well
    /// </summary>
    internal static readonly int[] PaymentCodes =
    [
        1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39,
        40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 52, 54, 55, 56, 57, 58, 61, 63, 64, 65, 67, 68, 70, 71, 72, 73, 74, 75, 76, 77
    ];

    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// A tax of a line or a subtotal of the document
    /// </summary>
    internal sealed class LineTax
    {
        public string Code;
        public decimal? Percent;
        public decimal Basis;
        public decimal Amount;
    }


    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Price;
        public decimal Net;
        public List<AbstractTradeAllowanceCharge> AllowanceCharges;
        public List<LineTax> Taxes;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Dbna)
        {
            throw new UnsupportedException($"The DBNAlliance writer only writes format {ZUGFeRDFormats.Dbna}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var credit = d.Type == InvoiceType.CreditNote;
        var kind = credit ? "CreditNote" : "Invoice";
        var settings = options?.Dbna ?? new DbnaSettings();
        _Currency = d.Currency.EnumToString();
        var lines = Lines(d);
        var subtotals = lines.SelectMany(l => l.Taxes).GroupBy(t => (t.Code, t.Percent))
            .Select(g => new LineTax { Code = g.Key.Code, Percent = g.Key.Percent, Basis = g.Sum(t => t.Basis), Amount = g.Sum(t => t.Amount) }).ToList();
        var allowanceCharges = _DocumentAllowanceCharges(d);
        var lineExtension = lines.Sum(l => l.Net);
        var allowances = allowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => _Round(a.ActualAmount));
        var charges = allowanceCharges.Where(a => a.ChargeIndicator).Sum(a => _Round(a.ActualAmount));
        var tax = subtotals.Sum(s => s.Amount);
        var taxExclusive = lineExtension - allowances + charges;
        var prepaid = _Round(d.TotalPrepaidAmount ?? 0m);

        var xmlSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, xmlSettings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement(kind, $"urn:oasis:names:specification:ubl:schema:xsd:{kind}-2");
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);

            _Element("UBLVersionID", "2.3");
            _Element("CustomizationID", credit ? CreditNoteCustomization : InvoiceCustomization);
            _Element("ProfileID", string.IsNullOrWhiteSpace(settings.ProfileID) ? "bdx:noprocess" : settings.ProfileID);
            _Element("ID", d.InvoiceNo);
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            var dueDate = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
            if (!credit && dueDate.HasValue)
            {
                _Element("DueDate", _Date(dueDate.Value));
            }
            var notes = d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
            _Element("Note", notes.Count == 0 ? null : string.Join("\n", notes));
            _Element("DocumentCurrencyCode", _Currency);
            _Element("AccountingCost", d.GetReceivableSpecifiedTradeAccountingAccounts().Select(a => a.TradeAccountID).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a)));
            _Element("BuyerReference", d.ReferenceOrderNo);
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", Cac);
                _Element("StartDate", _Date(d.BillingPeriodStart.Value));
                _Element("EndDate", _Date(d.BillingPeriodEnd.Value));
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderReference", Cac);
                _Element("ID", d.OrderNo);
                _Element("SalesOrderID", d.SellerOrderReferencedDocument?.ID);
                _Writer.WriteEndElement();
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Writer.WriteStartElement("cac", "BillingReference", Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                _Element("ID", reference.ID);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.DespatchAdviceReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("cac", "DespatchDocumentReference", Cac);
                _Element("ID", d.DespatchAdviceReferencedDocument.ID);
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("cac", "ContractDocumentReference", Cac);
                _Element("ID", d.ContractReferencedDocument.ID);
                _Writer.WriteEndElement();
            }

            _WriteParty("AccountingSupplierParty", d.Seller, d.SellerContact, d.SellerTaxRegistration);
            _WriteParty("AccountingCustomerParty", d.Buyer, d.BuyerContact, d.BuyerTaxRegistration);
            _WriteDelivery(d);
            _WritePaymentMeans(d);
            foreach (var terms in d.GetTradePaymentTerms().Where(t => !string.IsNullOrWhiteSpace(t.Description)))
            {
                _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
                _Element("Note", terms.Description);
                _Writer.WriteEndElement();
            }
            foreach (var charge in allowanceCharges)
            {
                _WriteAllowanceCharge(charge, true);
            }

            if (subtotals.Count > 0)
            {
                _Writer.WriteStartElement("cac", "TaxTotal", Cac);
                _Amount("TaxAmount", tax);
                foreach (var subtotal in subtotals)
                {
                    _WriteSubtotal(subtotal);
                }
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", lineExtension);
            _Amount("TaxExclusiveAmount", taxExclusive);
            _Amount("TaxInclusiveAmount", taxExclusive + tax);
            if (allowanceCharges.Any(a => !a.ChargeIndicator))
            {
                _Amount("AllowanceTotalAmount", allowances);
            }
            if (allowanceCharges.Any(a => a.ChargeIndicator))
            {
                _Amount("ChargeTotalAmount", charges);
            }
            if (prepaid != 0m)
            {
                _Amount("PrepaidAmount", prepaid);
            }
            _Amount("PayableAmount", taxExclusive + tax - prepaid);
            _Writer.WriteEndElement();

            var no = 0;
            foreach (var line in lines)
            {
                _WriteLine(credit, ++no, line);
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
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice or InvoiceType.CreditNote))
        {
            return $"The DBNAlliance profiles are an invoice and a credit note, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "A DBNAlliance invoice requires its number and date.";
        }
        foreach (var (party, registrations, role) in new[] { (d.Seller, d.SellerTaxRegistration, "seller"), (d.Buyer, d.BuyerTaxRegistration, "buyer") })
        {
            if (string.IsNullOrWhiteSpace(party?.Name))
            {
                return $"The {role} needs a name.";
            }
            if (Identifier(party, registrations).ID == null)
            {
                return $"The {role} needs an identifier: a global id with scheme DUNS, GLN or LEI, or its federal employer identification number (tax registration FC).";
            }
            if (!party.Country.HasValue)
            {
                return $"The address of the {role} needs its country.";
            }
        }
        var items = InvoiceDescriptorCamInvoiceWriter.Items(d);
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "A DBNAlliance invoice requires at least one line, every line with a positive quantity and a price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs an item name.";
        }
        if (items.Any(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S && (l.TaxPercent > 0m) && (TaxCode(l.TaxType) == null)))
        {
            return "The tax of a line is a sales tax (tax type SIT state, LOC local), FET, VAT, GST or OTH; other taxes of the line are AdditionalTaxes with an X12 tax type code as SchemeName.";
        }
        if (items.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => t.Withheld || (AdditionalTaxCode(t) == null) || (!t.TaxAmount.HasValue && !t.Percent.HasValue && !t.PerUnitAmount.HasValue)))
        {
            return "The other taxes of a line (AdditionalTaxes) need an X12 tax type code (SchemeName, e.g. ST, LT, CT) or a known tax type, and a rate or amount; withheld taxes are not supported.";
        }
        return null;
    } // !_Check()


    internal static string TaxCode(TaxTypes? type) => TaxCodes.Where(t => t.Type == (type ?? TaxTypes.VAT)).Select(t => t.Code).FirstOrDefault();


    internal static string AdditionalTaxCode(TradeLineItemTax tax)
    {
        var scheme = tax.SchemeName?.Trim().ToUpperInvariant();
        if ((scheme != null) && Regex.IsMatch(scheme, "^[A-Z0-9]{2}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return scheme;
        }
        return TaxCode(tax.TypeCode);
    } // !AdditionalTaxCode()


    internal static string UnitCode(QuantityCodes? unit) => Units.Where(u => u.Unit == (unit ?? QuantityCodes.H87)).Select(u => u.Code).FirstOrDefault();


    internal static string Digits(string value) => Regex.Replace(value ?? string.Empty, "[^0-9A-Za-z]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));


    /// <summary>
    /// The scheme name of a global id: DUNS, GLN or LEI
    /// </summary>
    internal static string SchemeOf(GlobalIDSchemeIdentifiers? scheme) => scheme switch
    {
        GlobalIDSchemeIdentifiers.DUNS => "DUNS",
        GlobalIDSchemeIdentifiers.GLN => "GLN",
        GlobalIDSchemeIdentifiers.Lei => "LEI",
        _ => null
    };


    internal static string Ein(IEnumerable<TaxRegistration> registrations)
    {
        var no = Digits((registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)));
        return no.Length == 0 ? null : no;
    } // !Ein()


    /// <summary>
    /// The identifier of a party: its global id with scheme DUNS, GLN or LEI, else its federal employer identification number
    /// </summary>
    internal static (string Scheme, string ID) Identifier(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var scheme = SchemeOf(party?.GlobalID?.SchemeID);
        if ((scheme != null) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            return (scheme, Digits(party.GlobalID.ID));
        }
        var ein = Ein(registrations);
        return ein == null ? (null, null) : (EinScheme, ein);
    } // !Identifier()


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
    /// The lines with their amounts and taxes: the tax of the line if it is taxed, then its other taxes
    /// </summary>
    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        foreach (var item in InvoiceDescriptorCamInvoiceWriter.Items(d))
        {
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var price = Math.Round(item.NetUnitPrice / basis, 6, MidpointRounding.AwayFromZero);
            var allowanceCharges = item.SpecifiedTradeAllowanceCharges.Where(a => a.ActualAmount != 0m).ToList();
            var net = _Round(item.BilledQuantity * price) + allowanceCharges.Sum(a => (a.ChargeIndicator ? 1m : -1m) * _Round(a.ActualAmount));
            var taxes = new List<LineTax>();
            if (((item.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S) && (item.TaxPercent > 0m))
            {
                taxes.Add(new LineTax { Code = TaxCode(item.TaxType), Percent = item.TaxPercent, Basis = net, Amount = _Round(net * item.TaxPercent / 100m) });
            }
            taxes.AddRange((item.AdditionalTaxes ?? []).Select(t => new LineTax { Code = AdditionalTaxCode(t), Percent = t.Percent, Basis = net, Amount = _Round(OtherTax(t, item, net)) }));
            lines.Add(new Line { Item = item, Price = price, Net = net, AllowanceCharges = allowanceCharges, Taxes = taxes });
        }
        return lines;
    } // !Lines()


    private static List<AbstractTradeAllowanceCharge> _DocumentAllowanceCharges(InvoiceDescriptor d) =>
    [
        .. d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges())
            .Where(a => a.ActualAmount != 0m)
    ];


    private void _WriteParty(string role, Party party, Contact contact, List<TaxRegistration> registrations)
    {
        _Writer.WriteStartElement("cac", role, Cac);
        _Writer.WriteStartElement("cac", "Party", Cac);
        var (scheme, id) = Identifier(party, registrations);
        _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeID", scheme);
        _Writer.WriteString(id);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();

        _Writer.WriteStartElement("cac", "PartyName", Cac);
        var tradingName = party.SpecifiedLegalOrganization?.TradingBusinessName;
        _Element("Name", string.IsNullOrWhiteSpace(tradingName) ? party.Name : tradingName);
        _Writer.WriteEndElement();

        _WriteAddress("PostalAddress", party);

        var legalId = party.SpecifiedLegalOrganization?.ID?.ID;
        var legalScheme = SchemeOf(party.SpecifiedLegalOrganization?.ID?.SchemeID);
        if (string.IsNullOrWhiteSpace(legalId))
        {
            legalId = Ein(registrations);
            legalScheme = legalId == null ? null : EinScheme;
        }
        if (!string.IsNullOrWhiteSpace(legalId))
        {
            _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
            _Element("RegistrationName", party.Name);
            _Writer.WriteStartElement("cbc", "CompanyID", Cbc);
            if (legalScheme != null)
            {
                _Writer.WriteAttributeString("schemeID", legalScheme);
            }
            _Writer.WriteString(legalId.Trim());
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }

        if (!string.IsNullOrWhiteSpace(contact?.Name) || !string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            _Writer.WriteStartElement("cac", "Contact", Cac);
            _Element("Name", contact.Name);
            _Element("Telephone", contact.PhoneNo);
            _Element("ElectronicMail", contact.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement(); // !role
    } // !_WriteParty()


    private void _WriteAddress(string name, Party party)
    {
        _Writer.WriteStartElement("cac", name, Cac);
        _Element("CityName", party.City);
        _Element("PostalZone", party.Postcode);
        _Element("CountrySubentityCode", party.CountrySubdivisionName);
        foreach (var street in new[] { party.Street, party.Street2 }.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            _Writer.WriteStartElement("cac", "AddressLine", Cac);
            _Element("Line", street);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "Country", Cac);
        _Element("IdentificationCode", (party.Country ?? CountryCodes.US).EnumToString());
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteDelivery(InvoiceDescriptor d)
    {
        var shipTo = d.ShipTo;
        if (!d.ActualDeliveryDate.HasValue && (shipTo == null))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "Delivery", Cac);
        if (d.ActualDeliveryDate.HasValue)
        {
            _Element("ActualDeliveryDate", _Date(d.ActualDeliveryDate.Value));
        }
        if (shipTo?.Country != null)
        {
            _Writer.WriteStartElement("cac", "DeliveryLocation", Cac);
            _WriteAddress("Address", shipTo);
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(shipTo?.Name))
        {
            _Writer.WriteStartElement("cac", "DeliveryParty", Cac);
            _Writer.WriteStartElement("cac", "PartyName", Cac);
            _Element("Name", shipTo.Name);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteDelivery()


    /// <summary>
    /// The payment means: its UN/ECE code if the profile lists it, else ZZ (mutually defined)
    /// </summary>
    internal static string PaymentCode(PaymentMeansTypeCodes? code)
    {
        var value = code.HasValue ? (int)code.Value : 0;
        return Array.IndexOf(PaymentCodes, value) >= 0 ? value.ToString("00", CultureInfo.InvariantCulture) : "ZZ";
    } // !PaymentCode()


    private void _WritePaymentMeans(InvoiceDescriptor d)
    {
        var accounts = d.GetCreditorFinancialAccounts();
        if ((d.PaymentMeans?.TypeCode == null) && (accounts.Count == 0))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "PaymentMeans", Cac);
        _Element("PaymentMeansCode", PaymentCode(d.PaymentMeans?.TypeCode));
        _Element("PaymentID", d.PaymentReference);
        var account = accounts.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.ID) || !string.IsNullOrWhiteSpace(a.IBAN));
        if (account != null)
        {
            _Writer.WriteStartElement("cac", "PayeeFinancialAccount", Cac);
            _Element("ID", string.IsNullOrWhiteSpace(account.ID) ? account.IBAN : account.ID);
            _Element("Name", account.Name);
            var routing = string.IsNullOrWhiteSpace(account.Bankleitzahl) ? account.BIC : account.Bankleitzahl;
            if (!string.IsNullOrWhiteSpace(routing))
            {
                _Writer.WriteStartElement("cac", "FinancialInstitutionBranch", Cac);
                _Element("ID", routing);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WritePaymentMeans()


    private void _WriteAllowanceCharge(AbstractTradeAllowanceCharge charge, bool document)
    {
        _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
        _Element("ChargeIndicator", charge.ChargeIndicator ? "true" : "false");
        _Element("AllowanceChargeReason", charge.Reason);
        if (charge.ChargePercentage.HasValue)
        {
            _Element("MultiplierFactorNumeric", charge.ChargePercentage.Value.ToString("0.####", CultureInfo.InvariantCulture));
        }
        _Amount("Amount", charge.ActualAmount);
        if (charge.BasisAmount.HasValue && (document || charge.ChargePercentage.HasValue))
        {
            _Amount("BaseAmount", charge.BasisAmount.Value);
        }
        _Writer.WriteEndElement();
    } // !_WriteAllowanceCharge()


    private void _WriteSubtotal(LineTax tax)
    {
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", tax.Basis);
        _Amount("TaxAmount", tax.Amount);
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeID", TaxTypeScheme);
        _Writer.WriteString(tax.Code);
        _Writer.WriteEndElement();
        if (tax.Percent.HasValue)
        {
            _Element("Percent", tax.Percent.Value.ToString("0.0###", CultureInfo.InvariantCulture));
        }
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Element("ID", "TAX");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteSubtotal()


    private void _WriteLine(bool credit, int no, Line line)
    {
        var item = line.Item;
        _Writer.WriteStartElement("cac", credit ? "CreditNoteLine" : "InvoiceLine", Cac);
        _Element("ID", no.ToString(CultureInfo.InvariantCulture));
        var notes = item.AssociatedDocument?.Notes?.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? [];
        _Element("Note", notes.Count == 0 ? null : string.Join("\n", notes));
        _Writer.WriteStartElement("cbc", credit ? "CreditedQuantity" : "InvoicedQuantity", Cbc);
        if (UnitCode(item.UnitCode) is { } unit)
        {
            _Writer.WriteAttributeString("unitCode", unit);
        }
        _Writer.WriteString(item.BilledQuantity.ToString("0.####", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);
        _Element("AccountingCost", item.ReceivableSpecifiedTradeAccountingAccounts?.Select(a => a.TradeAccountID).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a)));
        var orderLine = item.BuyerOrderReferencedDocument?.LineID;
        if (!string.IsNullOrWhiteSpace(orderLine))
        {
            _Writer.WriteStartElement("cac", "OrderLineReference", Cac);
            _Element("LineID", orderLine);
            _Writer.WriteEndElement();
        }
        if (!credit)
        {
            _WriteLineAllowanceCharges(line);
        }
        if (line.Taxes.Count > 0)
        {
            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", line.Taxes.Sum(t => t.Amount));
            foreach (var tax in line.Taxes)
            {
                _WriteSubtotal(tax);
            }
            _Writer.WriteEndElement();
        }
        if (credit)
        {
            _WriteLineAllowanceCharges(line);
        }

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", item.Description);
        _Element("Name", item.Name);
        foreach (var (name, id) in new[] { ("BuyersItemIdentification", item.BuyerAssignedID), ("SellersItemIdentification", item.SellerAssignedID) })
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                _Writer.WriteStartElement("cac", name, Cac);
                _Element("ID", id);
                _Writer.WriteEndElement();
            }
        }
        if (!string.IsNullOrWhiteSpace(item.GlobalID?.ID) && item.GlobalID.SchemeID is GlobalIDSchemeIdentifiers.EAN)
        {
            _Writer.WriteStartElement("cac", "StandardItemIdentification", Cac);
            _Writer.WriteStartElement("cbc", "ID", Cbc);
            _Writer.WriteAttributeString("schemeID", "GTIN");
            _Writer.WriteString(item.GlobalID.ID.Trim());
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", line.Price, true);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteLine()


    private void _WriteLineAllowanceCharges(Line line)
    {
        foreach (var charge in line.AllowanceCharges)
        {
            _WriteAllowanceCharge(charge, false);
        }
    } // !_WriteLineAllowanceCharges()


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
} // !InvoiceDescriptorDbnaWriter
