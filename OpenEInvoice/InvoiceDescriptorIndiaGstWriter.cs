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
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the Indian GST e-invoice (JSON according to schema INV-01 version 1.1 of the Invoice Registration Portal) before registration
/// </summary>
internal class InvoiceDescriptorIndiaGstWriter : IInvoiceDescriptorWriter
{
    internal const string SchemaVersion = "1.1";
    internal const string OtherCountry = "96";
    internal const string UnregisteredPerson = "URP";
    private static readonly decimal[] _Rates = [0m, 0.1m, 0.25m, 1m, 1.5m, 3m, 5m, 6m, 7.5m, 12m, 18m, 28m, 40m];
    private static readonly Regex _Gstin = new("^[0-9]{2}[0-9A-Z]{13}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>
    /// GST state codes and names
    /// </summary>
    internal static readonly Dictionary<string, string> States = new()
    {
        ["01"] = "Jammu and Kashmir", ["02"] = "Himachal Pradesh", ["03"] = "Punjab", ["04"] = "Chandigarh", ["05"] = "Uttarakhand", ["06"] = "Haryana",
        ["07"] = "Delhi", ["08"] = "Rajasthan", ["09"] = "Uttar Pradesh", ["10"] = "Bihar", ["11"] = "Sikkim", ["12"] = "Arunachal Pradesh",
        ["13"] = "Nagaland", ["14"] = "Manipur", ["15"] = "Mizoram", ["16"] = "Tripura", ["17"] = "Meghalaya", ["18"] = "Assam",
        ["19"] = "West Bengal", ["20"] = "Jharkhand", ["21"] = "Odisha", ["22"] = "Chhattisgarh", ["23"] = "Madhya Pradesh", ["24"] = "Gujarat",
        ["26"] = "Dadra and Nagar Haveli and Daman and Diu", ["27"] = "Maharashtra", ["29"] = "Karnataka", ["30"] = "Goa", ["31"] = "Lakshadweep",
        ["32"] = "Kerala", ["33"] = "Tamil Nadu", ["34"] = "Puducherry", ["35"] = "Andaman and Nicobar Islands", ["36"] = "Telangana",
        ["37"] = "Andhra Pradesh", ["38"] = "Ladakh", ["97"] = "Other Territory"
    };

    /// <summary>
    /// Units of measure: UN/ECE recommendation 20 to the GST unit quantity codes (UQC)
    /// </summary>
    internal static readonly Dictionary<QuantityCodes, string> Units = new()
    {
        [QuantityCodes.C62] = "NOS", [QuantityCodes.H87] = "PCS", [QuantityCodes.XPP] = "PCS", [QuantityCodes.KGM] = "KGS", [QuantityCodes.GRM] = "GMS",
        [QuantityCodes.TNE] = "TON", [QuantityCodes.MTR] = "MTR", [QuantityCodes.CMT] = "CMS", [QuantityCodes.KMT] = "KME", [QuantityCodes.LTR] = "LTR",
        [QuantityCodes.MLT] = "MLT", [QuantityCodes.MTK] = "SQM", [QuantityCodes.MTQ] = "CBM", [QuantityCodes.DZN] = "DOZ", [QuantityCodes.SET] = "SET",
        [QuantityCodes.PR] = "PRS", [QuantityCodes.ZZ] = "OTH"
    };

    private XmlDictionaryWriter _Writer;
    private decimal _Rate;


    /// <summary>
    /// An item line with its amounts in INR
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal Quantity;
        public decimal UnitPrice;
        public decimal Total;
        public decimal Discount;
        public decimal Assessable => Total - Discount;
        public decimal Rate;
        public decimal Igst;
        public decimal Cgst;
        public decimal Sgst;
        public decimal CessRate;
        public decimal Cess;
        public decimal StateCessRate;
        public decimal StateCess;
        public decimal Value => Assessable + Igst + Cgst + Sgst + Cess + StateCess;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.IndiaGst)
        {
            throw new UnsupportedException($"The India GST writer only writes format {ZUGFeRDFormats.IndiaGst}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Rate = d.Currency == CurrencyCodes.INR ? 1m : d.TaxExchangeRate.Value;
        var export = IsExport(d);
        var sellerState = State(d.Seller, d.SellerTaxRegistration);
        var buyerState = export ? OtherCountry : State(d.Buyer, d.BuyerTaxRegistration);
        var placeOfSupply = export ? OtherCountry : (d.ShipTo != null && State(d.ShipTo, null) is { } shipState ? shipState : buyerState);
        var lines = Lines(d, intraState: !export && (sellerState == placeOfSupply));
        var otherCharges = _Round(d.GetTradeCharges().Sum(c => c.ActualAmount) * _Rate);
        var rounding = _Round(d.RoundingAmount ?? 0m);
        var total = lines.Sum(l => l.Value) + otherCharges + rounding;

        using (_Writer = JsonReaderWriterFactory.CreateJsonWriter(stream, new UTF8Encoding(false), false, true, "  "))
        {
            _Writer.WriteStartElement("root");
            _Writer.WriteAttributeString("type", "object");
            _String("Version", SchemaVersion);

            _StartObject("TranDtls");
            _String("TaxSch", "GST");
            _String("SupTyp", export ? (lines.Any(l => l.Igst != 0m) ? "EXPWP" : "EXPWOP") : "B2B");
            _String("RegRev", "N");
            _String("IgstOnIntra", "N");
            _Writer.WriteEndElement();

            _StartObject("DocDtls");
            _String("Typ", d.Type switch { InvoiceType.CreditNote => "CRN", InvoiceType.DebitNote => "DBN", _ => "INV" });
            _String("No", d.InvoiceNo.Trim());
            _String("Dt", _Date(d.InvoiceDate.Value));
            _Writer.WriteEndElement();

            _StartObject("SellerDtls");
            _String("Gstin", Gstin(d.SellerTaxRegistration));
            _WriteParty(d.Seller, null, sellerState, d.SellerContact, false);
            _Writer.WriteEndElement();

            _StartObject("BuyerDtls");
            _String("Gstin", export ? UnregisteredPerson : Gstin(d.BuyerTaxRegistration));
            _WriteParty(d.Buyer, placeOfSupply, buyerState, d.BuyerContact, export);
            _Writer.WriteEndElement();

            if (d.ShipTo != null && !string.IsNullOrWhiteSpace(d.ShipTo.Name) && !export)
            {
                _StartObject("ShipDtls");
                _String("LglNm", d.ShipTo.Name);
                _String("Addr1", d.ShipTo.Street);
                _String("Loc", d.ShipTo.City);
                _Number("Pin", _Pin(d.ShipTo.Postcode), 0);
                _String("Stcd", State(d.ShipTo, null));
                _Writer.WriteEndElement();
            }

            _StartArray("ItemList");
            var no = 0;
            foreach (var line in lines)
            {
                no++;
                var item = line.Item;
                var hsn = Hsn(item);
                _Writer.WriteStartElement("item");
                _Writer.WriteAttributeString("type", "object");
                _String("SlNo", no.ToString(CultureInfo.InvariantCulture));
                _String("PrdDesc", _Limit(!string.IsNullOrWhiteSpace(item.Name) ? item.Name : item.Description, 300));
                _String("IsServc", hsn.StartsWith("99", StringComparison.Ordinal) ? "Y" : "N");
                _String("HsnCd", hsn);
                if (item.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN)
                {
                    _String("Barcde", item.GlobalID.ID);
                }
                _Number("Qty", line.Quantity, 3);
                _String("Unit", Units.TryGetValue(item.UnitCode ?? QuantityCodes.C62, out var unit) ? unit : "OTH");
                _Number("UnitPrice", line.UnitPrice, 3);
                _Number("TotAmt", line.Total, 2);
                _Number("Discount", line.Discount, 2);
                _Number("AssAmt", line.Assessable, 2);
                _Number("GstRt", line.Rate, 3);
                _Number("IgstAmt", line.Igst, 2);
                _Number("CgstAmt", line.Cgst, 2);
                _Number("SgstAmt", line.Sgst, 2);
                _Number("CesRt", line.CessRate, 3);
                _Number("CesAmt", line.Cess, 2);
                _Number("StateCesRt", line.StateCessRate, 3);
                _Number("StateCesAmt", line.StateCess, 2);
                _Number("TotItemVal", line.Value, 2);
                if (!string.IsNullOrWhiteSpace(item.BuyerOrderReferencedDocument?.LineID))
                {
                    _String("OrdLineRef", _Limit(item.BuyerOrderReferencedDocument.LineID, 50));
                }
                if (item.OriginTradeCountry.HasValue)
                {
                    _String("OrgCntry", item.OriginTradeCountry.Value.EnumToString());
                }
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !ItemList

            _StartObject("ValDtls");
            _Number("AssVal", lines.Sum(l => l.Assessable), 2);
            _Number("CgstVal", lines.Sum(l => l.Cgst), 2);
            _Number("SgstVal", lines.Sum(l => l.Sgst), 2);
            _Number("IgstVal", lines.Sum(l => l.Igst), 2);
            _Number("CesVal", lines.Sum(l => l.Cess), 2);
            _Number("StCesVal", lines.Sum(l => l.StateCess), 2);
            _Number("Discount", 0m, 2);
            _Number("OthChrg", otherCharges, 2);
            _Number("RndOffAmt", rounding, 2);
            _Number("TotInvVal", total, 2);
            if (d.Currency != CurrencyCodes.INR)
            {
                _Number("TotInvValFc", _Round(total / _Rate), 2);
            }
            _Writer.WriteEndElement(); // !ValDtls

            _WritePayment(d);
            _WriteReferences(d);

            if (export)
            {
                _StartObject("ExpDtls");
                if (d.Currency != CurrencyCodes.INR)
                {
                    _String("ForCur", d.Currency.EnumToString());
                }
                _String("CntCode", d.Buyer.Country.Value.EnumToString());
                _Writer.WriteEndElement();
            }

            _Writer.WriteEndElement(); // !root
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
            return $"The GST e-invoice knows invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (!Regex.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty, "^[a-zA-Z1-9][a-zA-Z0-9/-]{0,15}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number (up to 16 letters, digits, / and -, not starting with 0, /, or -) and the invoice date are required.";
        }
        if ((d.Currency != CurrencyCodes.INR) && ((d.TaxCurrency != CurrencyCodes.INR) || !d.TaxExchangeRate.HasValue))
        {
            return "For a currency other than INR the exchange rate to INR (TaxCurrency INR and TaxExchangeRate) is required; the e-invoice is in INR.";
        }
        if (Gstin(d.SellerTaxRegistration) == null)
        {
            return "The seller needs its GSTIN (tax registration VA or FC, 15 characters).";
        }
        foreach (var (party, role) in new[] { (d.Seller, "seller"), (d.Buyer, "buyer") })
        {
            if (string.IsNullOrWhiteSpace(party?.Name) || (party.Name.Trim().Length < 3) || string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City))
            {
                return $"The {role} needs a name (at least three characters), street and city.";
            }
        }
        if (_Pin(d.Seller.Postcode) == null)
        {
            return "The seller needs a six digit PIN code.";
        }
        if (!IsExport(d))
        {
            if (Gstin(d.BuyerTaxRegistration) == null)
            {
                return "The GST e-invoice is for supplies to registered persons (buyer GSTIN as tax registration VA or FC) and exports.";
            }
            if (_Pin(d.Buyer.Postcode) == null)
            {
                return "The buyer needs a six digit PIN code.";
            }
        }
        if ((d.ShipTo != null) && !string.IsNullOrWhiteSpace(d.ShipTo.Name) && !IsExport(d) && ((State(d.ShipTo, null) == null) || (_Pin(d.ShipTo.Postcode) == null)))
        {
            return "The ship-to party needs its state (CountrySubdivisionName, GST state code or name) and PIN code.";
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "The GST e-invoice requires at least one item, every item with a positive quantity and price; credit notes are written with positive amounts.";
        }
        if (items.Any(l => Hsn(l) == null))
        {
            return "Every item needs its HSN or SAC code (4, 6 or 8 digits) as product classification with list HS.";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator)))
        {
            return "Item charges cannot be expressed in the GST e-invoice; include them in the price or add them as an item.";
        }
        foreach (var item in items)
        {
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            if (category is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O or TaxCategoryCodes.G or TaxCategoryCodes.K))
            {
                return "Reverse charge and the other VAT categories are not supported; use S with the GST rate, or Z, E, O, G for nil rated, exempt and non-GST supplies.";
            }
            if ((category == TaxCategoryCodes.S) && !_Rates.Contains(item.TaxPercent))
            {
                return $"{item.TaxPercent} % is no GST rate.";
            }
            if ((item.AdditionalTaxes ?? []).Any(t => !t.Percent.HasValue || (_CessScheme(t) == null)))
            {
                return "Further item taxes must be the compensation cess (SchemeName CESS) or a state cess (SchemeName STATECESS) with a rate.";
            }
        }
        if (d.GetTradeCharges().Any(c => (c.Tax?.CategoryCode ?? TaxCategoryCodes.S) != TaxCategoryCodes.O))
        {
            return "Document level charges are written as other charges without GST (category O); charges with GST must be items.";
        }
        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            if (!items.Any(l => ((l.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && ((category != TaxCategoryCodes.S) || (l.TaxPercent == (allowance.Tax?.Percent ?? 0m)))))
            {
                return "Document level allowances are written as item discounts of the items with the same category and rate, and there is no such item.";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// Export: a buyer outside India
    /// </summary>
    internal static bool IsExport(InvoiceDescriptor d) => (d.Buyer?.Country is { } country) && (country != CountryCodes.IN);


    internal static string Gstin(IEnumerable<TaxRegistration> registrations) => (registrations ?? [])
        .OrderBy(r => r.SchemeID == TaxRegistrationSchemeID.VA ? 0 : 1)
        .Select(r => (r.No ?? string.Empty).Trim().ToUpperInvariant()).FirstOrDefault(n => _Gstin.IsMatch(n));


    /// <summary>
    /// GST state code of a party: from its GSTIN, else from CountrySubdivisionName (code or name)
    /// </summary>
    internal static string State(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var gstin = Gstin(registrations);
        if (gstin != null)
        {
            return gstin.Substring(0, 2);
        }
        var subdivision = party?.CountrySubdivisionName?.Trim() ?? string.Empty;
        if (Regex.IsMatch(subdivision, "^[0-9]{1,2}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            var code = subdivision.PadLeft(2, '0');
            return States.ContainsKey(code) ? code : null;
        }
        return States.FirstOrDefault(s => string.Equals(s.Value, subdivision, StringComparison.OrdinalIgnoreCase)).Key;
    } // !State()


    /// <summary>
    /// HSN or SAC code of an item: the product classification with list HS
    /// </summary>
    internal static string Hsn(TradeLineItem item)
    {
        var code = item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.HS)
            .Select(c => Regex.Replace(c.ClassCode ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1))).FirstOrDefault(c => c.Length > 0);
        return (code != null) && (code.Length is 4 or 6 or 8) && (code.Trim('0').Length > 0) ? code : null;
    } // !Hsn()


    private static string _CessScheme(TradeLineItemTax tax) => tax.SchemeName?.Trim().ToUpperInvariant() switch
    {
        "CESS" or "COMPENSATION CESS" => "CESS",
        "STATECESS" or "STATE CESS" => "STATECESS",
        _ => null
    };


    /// <summary>
    /// The items in INR with GST split into IGST or CGST and SGST; document level allowances are spread as discounts
    /// </summary>
    internal List<Line> Lines(InvoiceDescriptor d, bool intraState)
    {
        var lines = new List<Line>();
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            var unitPrice = Math.Round(item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m) * _Rate, 3, MidpointRounding.AwayFromZero);
            var total = _Round(item.BilledQuantity * unitPrice);
            lines.Add(new Line
            {
                Item = item,
                Quantity = item.BilledQuantity,
                UnitPrice = unitPrice,
                Total = total,
                Discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount) * _Rate),
                Rate = category == TaxCategoryCodes.S ? item.TaxPercent : 0m
            });
        }

        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            var targets = lines.Where(l => ((l.Item.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && ((category != TaxCategoryCodes.S) || (l.Rate == (allowance.Tax?.Percent ?? 0m)))).ToList();
            var amount = _Round(allowance.ActualAmount * _Rate);
            var basis = targets.Sum(l => l.Assessable);
            var remaining = amount;
            for (int i = 0; i < targets.Count; i++)
            {
                var share = i == targets.Count - 1 ? remaining : _Round(amount * (basis == 0m ? 1m / targets.Count : targets[i].Assessable / basis));
                targets[i].Discount += share;
                remaining -= share;
            }
        }

        foreach (var line in lines)
        {
            if (intraState)
            {
                line.Cgst = _Round(line.Assessable * line.Rate / 200m);
                line.Sgst = line.Cgst;
            }
            else
            {
                line.Igst = _Round(line.Assessable * line.Rate / 100m);
            }
            foreach (var tax in line.Item.AdditionalTaxes ?? [])
            {
                var amount = _Round(line.Assessable * tax.Percent.Value / 100m);
                if (_CessScheme(tax) == "CESS")
                {
                    line.CessRate += tax.Percent.Value;
                    line.Cess += amount;
                }
                else
                {
                    line.StateCessRate += tax.Percent.Value;
                    line.StateCess += amount;
                }
            }
        }
        return lines;
    } // !Lines()


    private void _WriteParty(Party party, string placeOfSupply, string state, Contact contact, bool foreign)
    {
        _String("LglNm", _Limit(party.Name, 100));
        _String("TrdNm", _Limit(party.SpecifiedLegalOrganization?.TradingBusinessName, 100));
        if (placeOfSupply != null)
        {
            _String("Pos", placeOfSupply);
        }
        _String("Addr1", _Limit(party.Street, 100));
        _String("Addr2", _Limit(string.Join(", ", new[] { party.Street2, party.AddressLine3 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())), 100));
        _String("Loc", _Limit(party.City, 50));
        _Number("Pin", foreign ? 999999m : _Pin(party.Postcode), 0);
        _String("Stcd", state);
        var phone = Regex.Replace(contact?.PhoneNo ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        if (phone.Length is >= 6 and <= 12)
        {
            _String("Ph", phone);
        }
        if (Regex.IsMatch(contact?.EmailAddress?.Trim() ?? string.Empty, "^[a-zA-Z0-9+_.-]+@[a-zA-Z0-9.-]+$", RegexOptions.None, TimeSpan.FromSeconds(1)) && (contact.EmailAddress.Trim().Length is >= 6 and <= 100))
        {
            _String("Em", contact.EmailAddress.Trim());
        }
    } // !_WriteParty()


    private void _WritePayment(InvoiceDescriptor d)
    {
        var account = d.GetCreditorFinancialAccounts().FirstOrDefault();
        var terms = d.GetTradePaymentTerms().FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Description) || t.DueDate.HasValue);
        if ((account == null) && (terms == null) && (d.PaymentMeans?.TypeCode == null))
        {
            return;
        }
        _StartObject("PayDtls");
        _String("Nm", _Limit(account?.Name, 100));
        _String("AccDet", _Limit((account?.IBAN ?? account?.ID)?.Replace(" ", string.Empty), 18));
        _String("Mode", d.PaymentMeans?.TypeCode switch
        {
            PaymentMeansTypeCodes.InCash => "Cash",
            PaymentMeansTypeCodes.Cheque => "Cheque",
            PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit => "DirectDebit",
            PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "Credit Transfer",
            null => null,
            _ => "Others"
        });
        _String("FinInsBr", _Limit(account?.BIC, 11));
        _String("PayTerm", _Limit(terms?.Description, 100));
        if (terms?.DueDate is { } due && due.Date >= d.InvoiceDate.Value.Date)
        {
            _Number("CrDay", (due.Date - d.InvoiceDate.Value.Date).Days, 0);
        }
        _Writer.WriteEndElement();
    } // !_WritePayment()


    private void _WriteReferences(InvoiceDescriptor d)
    {
        var note = d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => n?.Length >= 3);
        var references = d.GetInvoiceReferencedDocuments().Where(r => Regex.IsMatch(r.ID?.Trim() ?? string.Empty, "^[1-9a-zA-Z][0-9a-zA-Z/-]{1,15}$", RegexOptions.None, TimeSpan.FromSeconds(1))
            && r.IssueDateTime.HasValue).ToList();
        var period = d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue;
        var order = !string.IsNullOrWhiteSpace(d.OrderNo);
        var contract = !string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID);
        if ((note == null) && (references.Count == 0) && !period && !order && !contract)
        {
            return;
        }
        _StartObject("RefDtls");
        _String("InvRm", _Limit(note, 100));
        if (period)
        {
            _StartObject("DocPerdDtls");
            _String("InvStDt", _Date(d.BillingPeriodStart.Value));
            _String("InvEndDt", _Date(d.BillingPeriodEnd.Value));
            _Writer.WriteEndElement();
        }
        if (references.Count > 0)
        {
            _StartArray("PrecDocDtls");
            foreach (var reference in references)
            {
                _Writer.WriteStartElement("item");
                _Writer.WriteAttributeString("type", "object");
                _String("InvNo", reference.ID.Trim());
                _String("InvDt", _Date(reference.IssueDateTime.Value));
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement();
        }
        if (order || contract)
        {
            _StartArray("ContrDtls");
            _Writer.WriteStartElement("item");
            _Writer.WriteAttributeString("type", "object");
            _String("ContrRefr", _Limit(d.ContractReferencedDocument?.ID, 20));
            _String("PORefr", _Limit(d.OrderNo, 16));
            if (order && d.OrderDate.HasValue)
            {
                _String("PORefDt", _Date(d.OrderDate.Value));
            }
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteReferences()


    private void _StartObject(string name)
    {
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", "object");
    } // !_StartObject()


    private void _StartArray(string name)
    {
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", "array");
    } // !_StartArray()


    private void _String(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, value.Trim().Replace("\"", "'"));
        }
    } // !_String()


    private void _Number(string name, decimal? value, int decimals)
    {
        if (!value.HasValue)
        {
            return;
        }
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", "number");
        _Writer.WriteString(Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero).ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_Number()


    private static decimal? _Pin(string postcode) => Regex.IsMatch(postcode?.Trim() ?? string.Empty, "^[1-9][0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1))
        ? decimal.Parse(postcode.Trim(), CultureInfo.InvariantCulture) : null;
    private static string _Limit(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Date(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorIndiaGstWriter
