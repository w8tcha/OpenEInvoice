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
/// Writes the Egyptian electronic invoice of the Egyptian Tax Authority (ETA, JSON document type version 1.0) before signing
/// </summary>
internal class InvoiceDescriptorEtaWriter : IInvoiceDescriptorWriter
{
    internal const string DocumentTypeVersion = "1.0";

    /// <summary>
    /// Unit types of the ETA code table (UN/ECE recommendation 20 codes)
    /// </summary>
    internal static readonly HashSet<string> UnitTypes =
    [
        .. (
            "2Z 4K 4O 5I A87 A93 A94 AE AMP ANN B22 B4 B49 B75 B78 B84 BAR BB BBL BD BE BG BK BL BO BOX C10 C39 C41 C45 C62 CA CH CMK CMQ CMT CR CS CT CTL "
            + "D10 D33 D41 DAA DAY DMT DRM DTN DZN EA FAR FOT FP FTK FTQ G42 GL GLL GM GPT GRM H63 HHP HLT HMT HTZ HUR IE INH INK INQ JOB KG KGM KHZ KMH KMK KMQ KMT KSM KTM KVT KWT "
            + "LB LO LTR LVL MAN MAW MGM MHZ MIN MLT MMK MMQ MMT MON MT MTK MTQ NA NAR NC NE NMP NPL NV OHM ONZ PA PAL PF PG PK PL PR PT RL RO SET SK SMI ST STK T3 TC TK TN TNE TON "
            + "TTS UC VI VLT VQ WEE WTT X03 YDK YDQ YRD Z3").Split(' ')
    ];

    private static readonly Regex _Withholding = new("^W0(0[1-9]|1[0-6])$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private JsonOutput _Json;
    private decimal _Rate;


    /// <summary>
    /// An invoice line with its amounts in EGP
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public decimal UnitPrice;
        public decimal SalesTotal;
        public decimal Discount;
        public decimal NetTotal => SalesTotal - Discount;
        public string VatSubtype;
        public decimal VatRate;
        public decimal Vat;
        public List<(string Subtype, decimal Rate, decimal Amount)> Withholdings = [];
        public decimal Total => NetTotal + Vat - Withholdings.Sum(w => w.Amount);
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Eta)
        {
            throw new UnsupportedException($"The ETA writer only writes format {ZUGFeRDFormats.Eta}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Rate = d.Currency == CurrencyCodes.EGP ? 1m : d.TaxExchangeRate.Value;
        var lines = Lines(d);

        using (_Json = new JsonOutput(stream))
        {
            _Json.StartObject("issuer");
            _Json.String("type", "B");
            _Json.String("id", RegistrationNumber(d.SellerTaxRegistration));
            _Json.String("name", d.Seller.Name);
            _WriteAddress(d.Seller, true);
            _Json.End();

            var receiverType = ReceiverType(d);
            _Json.StartObject("receiver");
            _Json.String("type", receiverType);
            _Json.String("id", receiverType switch
            {
                "B" => RegistrationNumber(d.BuyerTaxRegistration),
                "F" => d.BuyerTaxRegistration.Select(r => r.No).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? d.Buyer.SpecifiedLegalOrganization?.ID?.ID,
                _ => d.Buyer?.SpecifiedLegalOrganization?.ID?.ID
            });
            _Json.String("name", d.Buyer?.Name);
            if (!string.IsNullOrWhiteSpace(d.Buyer?.Street))
            {
                _WriteAddress(d.Buyer, false);
            }
            _Json.End();

            _Json.String("documentType", d.Type switch { InvoiceType.CreditNote => "c", InvoiceType.DebitNote => "d", _ => "i" });
            _Json.String("documentTypeVersion", DocumentTypeVersion);
            _Json.String("dateTimeIssued", d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + Time(d) + "Z");
            _Json.String("taxpayerActivityCode", d.SellerActivityCode.Trim());
            _Json.String("internalID", d.InvoiceNo.Trim());
            _Json.String("purchaseOrderReference", d.OrderNo);
            if (d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote)
            {
                _Json.StartArray("references");
                foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
                {
                    _Json.StringItem(reference.ID.Trim());
                }
                _Json.End();
            }

            _WritePayment(d);
            if (d.ActualDeliveryDate.HasValue)
            {
                _Json.String("serviceDeliveryDate", d.ActualDeliveryDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }

            _Json.StartArray("invoiceLines");
            foreach (var line in lines)
            {
                _WriteLine(d, line);
            }
            _Json.End();

            _Json.Number("totalDiscountAmount", lines.Sum(l => l.Discount), 5);
            _Json.Number("totalSalesAmount", lines.Sum(l => l.SalesTotal), 5);
            _Json.Number("netAmount", lines.Sum(l => l.NetTotal), 5);
            _Json.StartArray("taxTotals");
            _Json.StartItem();
            _Json.String("taxType", "T1");
            _Json.Number("amount", lines.Sum(l => l.Vat), 5);
            _Json.End();
            if (lines.Any(l => l.Withholdings.Count > 0))
            {
                _Json.StartItem();
                _Json.String("taxType", "T4");
                _Json.Number("amount", lines.Sum(l => l.Withholdings.Sum(w => w.Amount)), 5);
                _Json.End();
            }
            _Json.End(); // !taxTotals
            _Json.Number("totalAmount", lines.Sum(l => l.Total), 5);
            _Json.Number("extraDiscountAmount", 0m, 5);
            _Json.Number("totalItemsDiscountAmount", 0m, 5);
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
            return $"ETA knows invoices, credit notes and debit notes, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number and the invoice date are required.";
        }
        if (!Regex.IsMatch(d.SellerActivityCode?.Trim() ?? string.Empty, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "ETA requires the taxpayer activity code of the seller (SellerActivityCode, four digits).";
        }
        if ((d.Type is InvoiceType.CreditNote or InvoiceType.DebitNote) && !d.GetInvoiceReferencedDocuments().Any(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            return "Credit and debit notes need the ETA document UUIDs of the referenced invoices (AddInvoiceReferencedDocument).";
        }
        if ((d.Currency != CurrencyCodes.EGP) && !d.TaxExchangeRate.HasValue)
        {
            return "For a currency other than EGP the exchange rate to EGP (TaxExchangeRate) is required.";
        }
        if (RegistrationNumber(d.SellerTaxRegistration) == null)
        {
            return "The seller needs its tax registration number (tax registration VA or FC, nine digits).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller.Name) || ((d.Seller.Country ?? CountryCodes.EG) != CountryCodes.EG))
        {
            return "The seller needs a name and an Egyptian address.";
        }
        var addressError = _CheckAddress(d.Seller, "seller");
        if (addressError != null)
        {
            return addressError;
        }
        switch (ReceiverType(d))
        {
            case "B":
                if (string.IsNullOrWhiteSpace(d.Buyer.Name) || (_CheckAddress(d.Buyer, "buyer") != null))
                {
                    return "An Egyptian business buyer needs a name and an address with governorate, city, street and building number.";
                }
                break;
            case "F":
                if (string.IsNullOrWhiteSpace(d.Buyer.Name) || string.IsNullOrWhiteSpace(d.Buyer.Street) || string.IsNullOrWhiteSpace(d.Buyer.City))
                {
                    return "A foreign buyer needs a name, street and city.";
                }
                break;
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m))
        {
            return "ETA requires at least one line, every line with a positive quantity and price; credit notes are written with positive amounts.";
        }
        foreach (var item in items)
        {
            if (ItemCode(item) == null)
            {
                return "Every line needs its GS1 code (global id with scheme EAN) or its EGS code (seller assigned id starting with EG-).";
            }
            if (!UnitTypes.Contains(UnitType(item)))
            {
                return $"The unit {item.UnitCode} is not in the ETA code table.";
            }
            if (item.SpecifiedTradeAllowanceCharges.Any(a => a.ChargeIndicator))
            {
                return "Line charges cannot be expressed in the ETA document; include them in the price.";
            }
            if ((item.TaxCategoryCode ?? TaxCategoryCodes.S) is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O or TaxCategoryCodes.G or TaxCategoryCodes.K))
            {
                return "ETA knows VAT (S), zero rated exports (Z, G, K), exempt (E) and not subject (O) supplies.";
            }
            if ((item.AdditionalTaxes ?? []).Any(t => !t.Withheld || !t.Percent.HasValue || !_Withholding.IsMatch(t.SchemeName?.Trim() ?? string.Empty)))
            {
                return "Further line taxes must be withholding taxes (Withheld) with a rate and the ETA subtype W001 to W016 as SchemeName.";
            }
        }
        if (d.GetTradeCharges().Any())
        {
            return "Document level charges cannot be expressed in the ETA document; add them as a line.";
        }
        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            if (!items.Any(l => ((l.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && ((category != TaxCategoryCodes.S) || (l.TaxPercent == (allowance.Tax?.Percent ?? 0m)))))
            {
                return "Document level allowances are written as line discounts of the lines with the same category and rate, and there is no such line.";
            }
        }
        return null;
    } // !_Check()


    private static string _CheckAddress(Party party, string role)
    {
        if (string.IsNullOrWhiteSpace(party.CountrySubdivisionName) || string.IsNullOrWhiteSpace(party.City) || string.IsNullOrWhiteSpace(party.Street) || (BuildingNumber(party) == null))
        {
            return $"The {role} needs an address with governorate (CountrySubdivisionName), city, street and building number.";
        }
        return null;
    } // !_CheckAddress()


    /// <summary>
    /// Receiver type: business in Egypt (B, tax registration number), foreign (F) or person (P)
    /// </summary>
    internal static string ReceiverType(InvoiceDescriptor d)
    {
        if ((d.Buyer?.Country is { } country) && (country != CountryCodes.EG))
        {
            return "F";
        }
        return RegistrationNumber(d.BuyerTaxRegistration) != null ? "B" : "P";
    } // !ReceiverType()


    /// <summary>
    /// Egyptian tax registration number: nine digits
    /// </summary>
    internal static string RegistrationNumber(IEnumerable<TaxRegistration> registrations)
    {
        return (registrations ?? []).Select(r => Regex.Replace(r.No ?? string.Empty, "[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)))
            .FirstOrDefault(n => n.Length == 9);
    } // !RegistrationNumber()


    /// <summary>
    /// Building number of the party, or the number at the end of the street
    /// </summary>
    internal static string BuildingNumber(Party party)
    {
        if (!string.IsNullOrWhiteSpace(party.BuildingNumber))
        {
            return party.BuildingNumber.Trim();
        }
        var match = Regex.Match(party.Street ?? string.Empty, @"^\s*([0-9]+[A-Za-z]?)\s|\s([0-9]+[A-Za-z]?)\s*$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value) : null;
    } // !BuildingNumber()


    /// <summary>
    /// Item coding: GS1 for a GTIN, EGS for an EGS code (EG-...) as seller assigned id
    /// </summary>
    internal static (string Type, string Code)? ItemCode(TradeLineItem item)
    {
        if ((item.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && !string.IsNullOrWhiteSpace(item.GlobalID.ID))
        {
            return ("GS1", item.GlobalID.ID.Trim());
        }
        if (item.SellerAssignedID?.Trim().StartsWith("EG-", StringComparison.OrdinalIgnoreCase) == true)
        {
            return ("EGS", item.SellerAssignedID.Trim());
        }
        return null;
    } // !ItemCode()


    internal static string UnitType(TradeLineItem item) => (item.UnitCode ?? QuantityCodes.EA) is QuantityCodes.H87 or QuantityCodes.XPP ? "EA" : (item.UnitCode ?? QuantityCodes.EA).EnumToString();


    internal static string Time(InvoiceDescriptor d) => Regex.IsMatch(d.InvoiceIssueTime ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1))
        ? d.InvoiceIssueTime : "00:00:00";


    /// <summary>
    /// The lines in EGP with VAT and withholding tax; document level allowances are spread as line discounts
    /// </summary>
    internal List<Line> Lines(InvoiceDescriptor d)
    {
        var export = ReceiverType(d) == "F";
        var lines = new List<Line>();
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            var category = item.TaxCategoryCode ?? TaxCategoryCodes.S;
            var unitPrice = _Round(item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m) * _Rate);
            lines.Add(new Line
            {
                Item = item,
                UnitPrice = unitPrice,
                SalesTotal = _Round(item.BilledQuantity * unitPrice),
                Discount = _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount) * _Rate),
                VatRate = category == TaxCategoryCodes.S ? item.TaxPercent : 0m,
                VatSubtype = category switch
                {
                    TaxCategoryCodes.S => item.TaxPercent == 14m ? "V009" : "V010",
                    TaxCategoryCodes.E => "V003",
                    TaxCategoryCodes.O => "V004",
                    TaxCategoryCodes.K => "V002",
                    _ => export ? "V001" : "V002"
                }
            });
        }

        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            var targets = lines.Where(l => ((l.Item.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && ((category != TaxCategoryCodes.S) || (l.VatRate == (allowance.Tax?.Percent ?? 0m)))).ToList();
            var amount = _Round(allowance.ActualAmount * _Rate);
            var basis = targets.Sum(l => l.NetTotal);
            var remaining = amount;
            for (int i = 0; i < targets.Count; i++)
            {
                var share = i == targets.Count - 1 ? remaining : _Round(amount * (basis == 0m ? 1m / targets.Count : targets[i].NetTotal / basis));
                targets[i].Discount += share;
                remaining -= share;
            }
        }

        foreach (var line in lines)
        {
            line.Vat = _Round(line.NetTotal * line.VatRate / 100m);
            foreach (var tax in line.Item.AdditionalTaxes ?? [])
            {
                line.Withholdings.Add((tax.SchemeName.Trim().ToUpperInvariant(), tax.Percent.Value, _Round(line.NetTotal * tax.Percent.Value / 100m)));
            }
        }
        return lines;
    } // !Lines()


    private void _WriteAddress(Party party, bool issuer)
    {
        _Json.StartObject("address");
        if (issuer)
        {
            _Json.String("branchID", string.IsNullOrWhiteSpace(party.BranchID) ? "0" : party.BranchID);
        }
        _Json.String("country", (party.Country ?? CountryCodes.EG).EnumToString());
        _Json.String("governate", party.CountrySubdivisionName ?? party.City);
        _Json.String("regionCity", party.City);
        _Json.String("street", party.Street);
        _Json.String("buildingNumber", BuildingNumber(party) ?? "0");
        _Json.String("postalCode", party.Postcode);
        _Json.String("additionalInformation", string.Join(", ", new[] { party.Street2, party.AddressLine3 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())));
        _Json.End();
    } // !_WriteAddress()


    private void _WritePayment(InvoiceDescriptor d)
    {
        var account = d.GetCreditorFinancialAccounts().FirstOrDefault();
        var terms = string.Join("; ", d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        if ((account == null) && (terms.Length == 0))
        {
            return;
        }
        _Json.StartObject("payment");
        _Json.String("bankName", account?.BankName);
        _Json.String("bankAccountNo", account?.ID);
        _Json.String("bankAccountIBAN", account?.IBAN?.Replace(" ", string.Empty));
        _Json.String("swiftCode", account?.BIC);
        _Json.String("terms", terms);
        _Json.End();
    } // !_WritePayment()


    private void _WriteLine(InvoiceDescriptor d, Line line)
    {
        var item = line.Item;
        var code = ItemCode(item).Value;
        _Json.StartItem();
        _Json.String("description", !string.IsNullOrWhiteSpace(item.Name) ? item.Name : item.Description);
        _Json.String("itemType", code.Type);
        _Json.String("itemCode", code.Code);
        _Json.String("unitType", UnitType(item));
        _Json.Number("quantity", item.BilledQuantity, 5);
        _Json.String("internalCode", item.SellerAssignedID);
        _Json.Number("salesTotal", line.SalesTotal, 5);
        _Json.Number("total", line.Total, 5);
        _Json.Number("valueDifference", 0m, 5);
        _Json.Number("totalTaxableFees", 0m, 5);
        _Json.Number("netTotal", line.NetTotal, 5);
        _Json.Number("itemsDiscount", 0m, 5);
        _Json.StartObject("unitValue");
        _Json.String("currencySold", d.Currency.EnumToString());
        _Json.Number("amountEGP", line.UnitPrice, 5);
        if (d.Currency != CurrencyCodes.EGP)
        {
            _Json.Number("amountSold", item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m), 5);
            _Json.Number("currencyExchangeRate", _Rate, 5);
        }
        _Json.End();
        _Json.StartObject("discount");
        _Json.Number("rate", 0m, 2);
        _Json.Number("amount", line.Discount, 5);
        _Json.End();
        _Json.StartArray("taxableItems");
        _Json.StartItem();
        _Json.String("taxType", "T1");
        _Json.Number("amount", line.Vat, 5);
        _Json.String("subType", line.VatSubtype);
        _Json.Number("rate", line.VatRate, 2);
        _Json.End();
        foreach (var (subtype, rate, amount) in line.Withholdings)
        {
            _Json.StartItem();
            _Json.String("taxType", "T4");
            _Json.Number("amount", amount, 5);
            _Json.String("subType", subtype);
            _Json.Number("rate", rate, 2);
            _Json.End();
        }
        _Json.End(); // !taxableItems
        _Json.End(); // !line
    } // !_WriteLine()


    private static decimal _Round(decimal value) => Math.Round(value, 5, MidpointRounding.AwayFromZero);
} // !InvoiceDescriptorEtaWriter
