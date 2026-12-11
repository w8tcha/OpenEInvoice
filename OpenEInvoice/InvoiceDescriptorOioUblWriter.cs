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
/// Writes the Danish e-invoice OIOUBL 2.1 (UBL 2.1 syntax with the Danish rules of NemHandel)
/// </summary>
internal class InvoiceDescriptorOioUblWriter : IInvoiceDescriptorWriter
{
    internal const string CustomizationID = "OIOUBL-2.1";
    internal const string ProfileID = "Procurement-BilSim-1.0";
    internal const string AgencyID = "320";
#pragma warning disable S5332 // namespace and code list identifiers, not URLs
    private const string _InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string _CreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    private const string _Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private const string _Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
#pragma warning restore S5332

    /// <summary>
    /// OIOUBL endpoint and party identifier schemes of the EAS codes (ElectronicAddressSchemeIdentifiers)
    /// </summary>
    internal static readonly Dictionary<string, string> Schemes = new()
    {
        ["0088"] = "GLN", ["0060"] = "DUNS", ["0096"] = "DK:P", ["0184"] = "DK:CVR", ["0198"] = "DK:SE", ["0009"] = "FR:SIRET",
        ["0007"] = "SE:ORGNR", ["0192"] = "NO:ORGNR", ["0216"] = "FI:OVT", ["0037"] = "FI:ORGNR", ["9906"] = "IT:VAT", ["9910"] = "HU:VAT",
        ["9914"] = "AT:VAT", ["9915"] = "AT:GOV", ["9920"] = "ES:VAT", ["9922"] = "AD:VAT", ["9923"] = "AL:VAT", ["9924"] = "BA:VAT",
        ["9925"] = "BE:VAT", ["9926"] = "BG:VAT", ["9927"] = "CH:VAT", ["9928"] = "CY:VAT", ["9929"] = "CZ:VAT", ["9930"] = "DE:VAT",
        ["9931"] = "EE:VAT", ["9932"] = "GB:VAT", ["9933"] = "GR:VAT", ["9934"] = "HR:VAT", ["9935"] = "IE:VAT", ["9936"] = "LI:VAT",
        ["9937"] = "LT:VAT", ["9938"] = "LU:VAT", ["9939"] = "LV:VAT", ["9940"] = "MC:VAT", ["9941"] = "ME:VAT", ["9942"] = "MK:VAT",
        ["9943"] = "MT:VAT", ["9944"] = "NL:VAT", ["9945"] = "PL:VAT", ["9946"] = "PT:VAT", ["9947"] = "RO:VAT", ["9948"] = "RS:VAT",
        ["9949"] = "SI:VAT", ["9950"] = "SK:VAT", ["9951"] = "SM:VAT", ["9952"] = "TR:VAT", ["9953"] = "VA:VAT", ["9957"] = "FR:VAT"
    };

    /// <summary>
    /// Countries whose VAT numbers OIOUBL accepts as endpoint (scheme XX:VAT)
    /// </summary>
    private static readonly string[] _VatSchemeCountries = ["SE", "FI", "IT", "NO", "HU", "EU", "AT", "ES", "AD", "AL", "BA", "BE", "BG", "CH", "CY", "CZ", "DE", "EE", "GB", "GR", "HR", "IE", "LI", "LT", "LU", "LV", "MC", "ME", "MK", "MT", "NL", "PL", "PT", "RO", "RS", "SI", "SK", "SM", "TR", "VA"];

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;
    private bool _IsCreditNote;
    private string _Currency;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.OioUbl)
        {
            throw new UnsupportedException($"The OIOUBL writer only writes format {ZUGFeRDFormats.OioUbl}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;
        _IsCreditNote = descriptor.Type == InvoiceType.CreditNote;
        _Currency = descriptor.Currency.EnumToString();
        var d = descriptor;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            if ((options?.IncludeXmlComments ?? false) && (options.XmlHeaderComments != null))
            {
                foreach (var comment in options.XmlHeaderComments.Where(c => !string.IsNullOrEmpty(c)))
                {
                    _Writer.WriteComment(comment);
                }
            }

            _Writer.WriteStartElement(_IsCreditNote ? "CreditNote" : "Invoice", _IsCreditNote ? _CreditNoteNamespace : _InvoiceNamespace);
            _Writer.WriteAttributeString("xmlns", "cac", null, _Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, _Cbc);
            _Element("UBLVersionID", "2.1");
            _Element("CustomizationID", CustomizationID);
            _WriteCode("ProfileID", ProfileID, "schemeAgencyID", AgencyID, "schemeID", "urn:oioubl:id:profileid-1.6");
            _Element("ID", d.InvoiceNo);
            _Element("CopyIndicator", "false");
            _Element("UUID", DocumentUuid(d));
            _Element("IssueDate", _Date(d.InvoiceDate));
            if (!_IsCreditNote)
            {
                var listID = d.Type == InvoiceType.DelcredereInvoice ? "urn:oioubl:codelist:invoicetypecode-1.2" : "urn:oioubl:codelist:invoicetypecode-1.1";
                _WriteCode("InvoiceTypeCode", d.Type.EnumToString(), "listAgencyID", AgencyID, "listID", listID);
            }
            var note = string.Join("\n", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
            if (note.Length > 0)
            {
                _Element("Note", note);
            }
            _Element("DocumentCurrencyCode", _Currency);
            if (_HasTaxCurrency(d))
            {
                _Element("TaxCurrencyCode", d.TaxCurrency.Value.EnumToString());
            }
            if (d.BillingPeriodStart.HasValue || d.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", _Cac);
                _OptionalDate("StartDate", d.BillingPeriodStart);
                _OptionalDate("EndDate", d.BillingPeriodEnd);
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderReference", _Cac);
                _Element("ID", d.OrderNo);
                _Element("SalesOrderID", d.SellerOrderReferencedDocument?.ID);
                _OptionalDate("IssueDate", d.OrderDate);
                _Writer.WriteEndElement();
            }
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Writer.WriteStartElement("cac", "BillingReference", _Cac);
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", _Cac);
                _Element("ID", reference.ID);
                _OptionalDate("IssueDate", reference.IssueDateTime);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("cac", "ContractDocumentReference", _Cac);
                _Element("ID", d.ContractReferencedDocument.ID);
                _Writer.WriteEndElement();
            }

            _WriteParty("AccountingSupplierParty", d.Seller, d.SellerElectronicAddress, d.SellerTaxRegistration, d.SellerContact, null);
            _WriteParty("AccountingCustomerParty", d.Buyer, d.BuyerElectronicAddress, d.BuyerTaxRegistration, d.BuyerContact, BuyerReference(d));

            if (d.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteStartElement("cac", "Delivery", _Cac);
                _Element("ActualDeliveryDate", _Date(d.ActualDeliveryDate));
                _Writer.WriteEndElement();
            }

            var totals = _Totals();
            _WritePaymentMeans();
            _WritePaymentTerms(totals.Payable);
            if (_IsCreditNote)
            {
                _WriteTaxExchangeRate();
                _WriteAllowanceCharges();
            }
            else
            {
                _WriteAllowanceCharges();
                _WriteTaxExchangeRate();
            }
            _WriteTaxTotal(totals.Subtotals);

            _Writer.WriteStartElement("cac", "LegalMonetaryTotal", _Cac);
            _Amount("LineExtensionAmount", totals.Lines);
            _Amount("TaxExclusiveAmount", totals.Tax);
            _Amount("TaxInclusiveAmount", totals.Inclusive);
            if (d.GetTradeAllowances().Any())
            {
                _Amount("AllowanceTotalAmount", totals.Allowances);
            }
            if (d.GetTradeCharges().Any())
            {
                _Amount("ChargeTotalAmount", totals.Charges);
            }
            if ((d.TotalPrepaidAmount ?? 0m) != 0m)
            {
                _Amount("PrepaidAmount", d.TotalPrepaidAmount.Value);
            }
            if ((d.RoundingAmount ?? 0m) != 0m)
            {
                _Amount("PayableRoundingAmount", d.RoundingAmount.Value);
            }
            _Amount("PayableAmount", totals.Payable);
            _Writer.WriteEndElement(); // !LegalMonetaryTotal

            _WriteLines();
            _Writer.WriteEndElement(); // !Invoice / CreditNote
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;
        var d = descriptor;

        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.ProformaInvoice or InvoiceType.FactoredInvoice or InvoiceType.DelcredereInvoice))
        {
            error = $"OIOUBL supports the invoice types {InvoiceType.Invoice}, {InvoiceType.CreditNote}, {InvoiceType.ProformaInvoice}, {InvoiceType.FactoredInvoice} and {InvoiceType.DelcredereInvoice}, not {d.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            error = "The invoice number and the invoice date are required.";
        }
        else if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            error = "Seller and buyer need a name.";
        }
        else if (Endpoint(d.Seller, d.SellerElectronicAddress, d.SellerTaxRegistration) == null || Endpoint(d.Buyer, d.BuyerElectronicAddress, d.BuyerTaxRegistration) == null)
        {
            error = "Seller and buyer need an OIOUBL endpoint (EndpointID): an electronic address with a scheme known to OIOUBL (for example GLN 0088 or CVR 0184), a GLN as global id or a VAT ID.";
        }
        else if (_LegalID(d.Seller, d.SellerTaxRegistration) == null)
        {
            error = "The seller needs a CVR number, legal organization id or VAT ID (PartyLegalEntity/CompanyID).";
        }
        else if (BuyerReference(d) == null)
        {
            error = "OIOUBL requires the buyer's reference (ReferenceOrderNo) or the buyer contact's name (AccountingCustomerParty/Contact/ID).";
        }
        else if (!d.GrandTotalAmount.HasValue)
        {
            error = "The invoice total amount with VAT is required.";
        }
        else if (d.GetTradeLineItems().Count == 0 || d.GetTradeLineItems().Any(l => l.BilledQuantity == 0m))
        {
            error = "OIOUBL requires at least one invoice line, and every line needs a quantity other than zero.";
        }
        else if (d.Taxes.Any(t => !t.CategoryCode.HasValue))
        {
            error = "Every VAT breakdown needs a VAT category.";
        }
        else if (d.Taxes.Where(t => TaxCategory(t.CategoryCode.Value) != "ZeroRated").GroupBy(t => TaxCategory(t.CategoryCode.Value)).Any(g => g.Select(t => t.Percent).Distinct().Count() > 1))
        {
            error = "OIOUBL allows one VAT rate per VAT category (StandardRated, ReverseCharge).";
        }
        else if (_TransferAccount(d) is { } account && string.IsNullOrWhiteSpace(account.BIC) && (_DanishAccount(account) == null))
        {
            error = "OIOUBL needs the BIC for a payment to an IBAN outside Denmark (FinancialInstitution/ID).";
        }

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


    /// <summary>
    /// Unit code for OIOUBL, which uses the UN/ECE Recommendation 20 list of 2001: piece (H87) and package (XPP) become each (EA)
    /// </summary>
    internal static string UnitCode(QuantityCodes unit) => unit is QuantityCodes.H87 or QuantityCodes.XPP ? "EA" : unit.EnumToString();


    /// <summary>
    /// OIOUBL VAT category of a UNCL 5305 category
    /// </summary>
    internal static string TaxCategory(TaxCategoryCodes category) => category switch
    {
        TaxCategoryCodes.S => "StandardRated",
        TaxCategoryCodes.AE => "ReverseCharge",
        _ => "ZeroRated"
    };


    /// <summary>
    /// Value of AccountingCustomerParty/Contact/ID: the buyer reference, else the buyer contact's name
    /// </summary>
    internal static string BuyerReference(InvoiceDescriptor d) => !string.IsNullOrWhiteSpace(d.ReferenceOrderNo) ? d.ReferenceOrderNo.Trim()
        : (!string.IsNullOrWhiteSpace(d.BuyerContact?.Name) ? d.BuyerContact.Name.Trim() : null);


    /// <summary>
    /// Deterministic document UUID of seller, invoice number and date
    /// </summary>
    internal static string DocumentUuid(InvoiceDescriptor d)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes($"OIOUBL|{d.Seller?.Name}|{d.InvoiceNo}|{d.InvoiceDate:yyyy-MM-dd}|{d.Type}"));
        var bytes = hash.Take(16).ToArray();
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes).ToString().ToUpperInvariant();
    } // !DocumentUuid()


    /// <summary>
    /// OIOUBL endpoint (scheme, value) of a party: its electronic address, its GLN or its VAT ID
    /// </summary>
    internal static (string Scheme, string Value)? Endpoint(Party party, ElectronicAddress address, IEnumerable<TaxRegistration> registrations)
    {
        if (!string.IsNullOrWhiteSpace(address?.Address) && Schemes.TryGetValue(address.ElectronicAddressSchemeID.EnumToString(), out var scheme))
        {
            return (scheme, _SchemeValue(scheme, address.Address));
        }
        if ((party?.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            return ("GLN", party.GlobalID.ID.Trim());
        }
        var vatID = registrations?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No?.Replace(" ", string.Empty).ToUpperInvariant();
        if ((vatID?.Length > 2) && char.IsLetter(vatID[0]) && char.IsLetter(vatID[1]))
        {
            var prefix = vatID.Substring(0, 2);
            if (prefix == "DK")
            {
                return ("DK:CVR", vatID);
            }
            var country = prefix == "EL" ? "GR" : prefix;
            if (_VatSchemeCountries.Contains(country))
            {
                return (country + ":VAT", vatID);
            }
        }
        return null;
    } // !Endpoint()


    /// <summary>
    /// CVR and SE numbers are written with country prefix (DK12345678)
    /// </summary>
    private static string _SchemeValue(string scheme, string value)
    {
        var compact = value.Trim();
        return ((scheme == "DK:CVR") || (scheme == "DK:SE")) && Regex.IsMatch(compact, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? "DK" + compact : compact;
    } // !_SchemeValue()


    /// <summary>
    /// PartyLegalEntity/CompanyID (scheme, value): a Danish CVR number, else the legal organization id or VAT ID with scheme ZZZ
    /// </summary>
    private static (string Scheme, string Value)? _LegalID(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var legal = party?.SpecifiedLegalOrganization?.ID;
        var vatID = registrations?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No?.Replace(" ", string.Empty).ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(legal?.ID))
        {
            var id = legal.ID.Trim();
            if ((legal.SchemeID?.EnumToString() == "0184") || ((party.Country == CountryCodes.DK) && Regex.IsMatch(id, "^(DK)?[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1))))
            {
                return ("DK:CVR", _SchemeValue("DK:CVR", id));
            }
            return ("ZZZ", id);
        }
        if (vatID?.StartsWith("DK") == true && (vatID.Length == 10))
        {
            return ("DK:CVR", vatID);
        }
        return string.IsNullOrEmpty(vatID) ? null : ("ZZZ", vatID);
    } // !_LegalID()


    private void _WriteParty(string elementName, Party party, ElectronicAddress address, IList<TaxRegistration> registrations, Contact contact, string contactID)
    {
        var endpoint = Endpoint(party, address, registrations).Value;
        _Writer.WriteStartElement("cac", elementName, _Cac);
        _Writer.WriteStartElement("cac", "Party", _Cac);
        _WriteCode("EndpointID", endpoint.Value, "schemeID", endpoint.Scheme);
        _Writer.WriteStartElement("cac", "PartyIdentification", _Cac);
        _WriteCode("ID", endpoint.Value, "schemeID", endpoint.Scheme);
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("cac", "PartyName", _Cac);
        _Element("Name", party.Name);
        _Writer.WriteEndElement();

        _Writer.WriteStartElement("cac", "PostalAddress", _Cac);
        _WriteCode("AddressFormatCode", "StructuredLax", "listAgencyID", AgencyID, "listID", "urn:oioubl:codelist:addressformatcode-1.1");
        _Element("StreetName", party.Street);
        _Element("CityName", party.City);
        _Element("PostalZone", party.Postcode);
        _Element("CountrySubentity", party.CountrySubdivisionName);
        if (party.Country.HasValue)
        {
            _Writer.WriteStartElement("cac", "Country", _Cac);
            _Element("IdentificationCode", party.Country.Value.EnumToString());
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !PostalAddress

        var vatID = registrations?.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No?.Replace(" ", string.Empty).ToUpperInvariant();
        if (!string.IsNullOrEmpty(vatID))
        {
            _Writer.WriteStartElement("cac", "PartyTaxScheme", _Cac);
            _WriteCode("CompanyID", vatID, "schemeID", vatID.StartsWith("DK") ? "DK:SE" : "ZZZ");
            _WriteTaxScheme();
            _Writer.WriteEndElement();
        }

        var legalID = _LegalID(party, registrations);
        if (legalID.HasValue)
        {
            _Writer.WriteStartElement("cac", "PartyLegalEntity", _Cac);
            _Element("RegistrationName", party.Name);
            _WriteCode("CompanyID", legalID.Value.Value, "schemeID", legalID.Value.Scheme);
            _Writer.WriteEndElement();
        }

        if ((contact != null) || (contactID != null))
        {
            _Writer.WriteStartElement("cac", "Contact", _Cac);
            _Element("ID", contactID);
            _Element("Name", contact?.Name);
            _Element("Telephone", contact?.PhoneNo);
            _Element("ElectronicMail", contact?.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteParty()


    private static BankAccount _TransferAccount(InvoiceDescriptor d)
    {
        var means = d.PaymentMeans?.TypeCode;
        if (means is PaymentMeansTypeCodes.SEPADirectDebit or PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.InCash or PaymentMeansTypeCodes.Cheque)
        {
            return null;
        }
        return d.CreditorBankAccounts.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID));
    } // !_TransferAccount()


    /// <summary>
    /// Danish registration number and account number of an account: given explicitly or from a Danish IBAN
    /// </summary>
    private static (string RegNo, string Account)? _DanishAccount(BankAccount account)
    {
        if (!string.IsNullOrWhiteSpace(account.ID) && Regex.IsMatch(account.Bankleitzahl ?? string.Empty, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return (account.Bankleitzahl, account.ID.Replace(" ", string.Empty).PadLeft(10, '0'));
        }
        var iban = account.IBAN?.Replace(" ", string.Empty).ToUpperInvariant();
        if ((iban?.Length == 18) && iban.StartsWith("DK"))
        {
            return (iban.Substring(4, 4), iban.Substring(8, 10));
        }
        return null;
    } // !_DanishAccount()


    /// <summary>
    /// Danish payment slip (FIK) of a payment reference like +71&lt;000000000000000+12345678&lt;
    /// </summary>
    internal static (string Type, string InstructionID, string Creditor)? Fik(string reference)
    {
        var match = Regex.Match(reference?.Replace(" ", string.Empty) ?? string.Empty, "^\\+?(71|73|75)<?([0-9]*)\\+([0-9]{8})<?$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value) : null;
    } // !Fik()


    private void _WritePaymentMeans()
    {
        var d = _Descriptor;
        var means = d.PaymentMeans;
        var dueDate = d.GetTradePaymentTerms().FirstOrDefault(t => t.DueDate.HasValue)?.DueDate;
        var fik = Fik(d.PaymentReference);
        var account = _TransferAccount(d);
        string code;
        if (fik.HasValue)
        {
            code = "93";
        }
        else if (means?.TypeCode is PaymentMeansTypeCodes.SEPADirectDebit or PaymentMeansTypeCodes.DirectDebit)
        {
            code = "49";
        }
        else if (means?.TypeCode == PaymentMeansTypeCodes.BankCard)
        {
            code = "48";
        }
        else if (means?.TypeCode == PaymentMeansTypeCodes.InCash)
        {
            code = "10";
        }
        else if (means?.TypeCode == PaymentMeansTypeCodes.Cheque)
        {
            code = "20";
        }
        else if (account != null)
        {
            code = (_DanishAccount(account) != null) && (string.IsNullOrWhiteSpace(account.IBAN) || string.IsNullOrWhiteSpace(account.BIC) || account.IBAN.StartsWith("DK")) ? "42" : "31";
        }
        else if (means?.TypeCode == PaymentMeansTypeCodes.ClearingBetweenPartners)
        {
            code = "97";
        }
        else if (means?.TypeCode != null)
        {
            code = "1";
        }
        else
        {
            return;
        }

        _Writer.WriteStartElement("cac", "PaymentMeans", _Cac);
        _Element("ID", "1");
        _Element("PaymentMeansCode", code);
        _OptionalDate("PaymentDueDate", dueDate);
        var note = (d.PaymentReference?.Trim().Length is > 0 and <= 20) ? d.PaymentReference.Trim() : ((d.InvoiceNo.Length <= 20) ? d.InvoiceNo : null);
        switch (code)
        {
            case "93":
                _WriteCode("PaymentChannelCode", "DK:FIK", "listAgencyID", AgencyID, "listID", "urn:oioubl:codelist:paymentchannelcode-1.1");
                if (fik.Value.Type != "73")
                {
                    _Element("InstructionID", fik.Value.InstructionID);
                }
                _Element("PaymentID", fik.Value.Type);
                _Writer.WriteStartElement("cac", "CreditAccount", _Cac);
                _Element("AccountID", fik.Value.Creditor);
                _Writer.WriteEndElement();
                break;
            case "49":
                var mandate = means.SEPAMandateReference?.Trim();
                if (!string.IsNullOrEmpty(mandate))
                {
                    _Element("InstructionID", mandate.Length > 60 ? mandate.Substring(0, 60) : mandate);
                }
                break;
            case "42":
                var danish = _DanishAccount(account).Value;
                _WriteCode("PaymentChannelCode", "DK:BANK", "listAgencyID", AgencyID, "listID", "urn:oioubl:codelist:paymentchannelcode-1.1");
                _Writer.WriteStartElement("cac", "PayeeFinancialAccount", _Cac);
                _Element("ID", danish.Account);
                _Element("Name", account.Name);
                _Element("PaymentNote", note);
                _Writer.WriteStartElement("cac", "FinancialInstitutionBranch", _Cac);
                _Element("ID", danish.RegNo);
                _Element("Name", account.BankName);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
                break;
            case "31":
                _WriteCode("PaymentChannelCode", "IBAN", "listAgencyID", AgencyID, "listID", "urn:oioubl:codelist:paymentchannelcode-1.1");
                _Writer.WriteStartElement("cac", "PayeeFinancialAccount", _Cac);
                _Element("ID", (account.IBAN ?? account.ID).Replace(" ", string.Empty));
                _Element("Name", account.Name);
                _Element("PaymentNote", note);
                _Writer.WriteStartElement("cac", "FinancialInstitutionBranch", _Cac);
                _Writer.WriteStartElement("cac", "FinancialInstitution", _Cac);
                _Element("ID", account.BIC.Trim());
                _Element("Name", account.BankName);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
                break;
            case "97":
                _WriteCode("PaymentChannelCode", "DK:NEMKONTO", "listAgencyID", AgencyID, "listID", "urn:oioubl:codelist:paymentchannelcode-1.1");
                break;
        }
        _Writer.WriteEndElement(); // !PaymentMeans
    } // !_WritePaymentMeans()


    private void _WritePaymentTerms(decimal payable)
    {
        var terms = _Descriptor.GetTradePaymentTerms();
        var text = string.Join("\n", terms.Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
        var discount = terms.FirstOrDefault(t => t.PaymentTermsType == PaymentTermsType.Skonto && t.Percentage.HasValue);
        if ((text.Length == 0) && (discount == null))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "PaymentTerms", _Cac);
        _Element("ID", "1");
        _Element("PaymentMeansID", "1");
        _Element("Note", text.Length > 0 ? text : null);
        if (discount != null)
        {
            _Element("SettlementDiscountPercent", _Number(discount.Percentage.Value, 2));
        }
        _Amount("Amount", payable);
        var discountDate = discount?.MaturityDate ?? (discount?.DueDays is { } days ? _Descriptor.InvoiceDate?.AddDays(days) : null);
        if (discountDate.HasValue)
        {
            _Writer.WriteStartElement("cac", "SettlementPeriod", _Cac);
            _Element("StartDate", _Date(_Descriptor.InvoiceDate));
            _Element("EndDate", _Date(discountDate));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WritePaymentTerms()


    private void _WriteAllowanceCharges()
    {
        var items = _Descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_Descriptor.GetTradeCharges()).ToList();
        var no = 0;
        foreach (var item in items)
        {
            no++;
            _Writer.WriteStartElement("cac", "AllowanceCharge", _Cac);
            _Element("ID", no.ToString(CultureInfo.InvariantCulture));
            _Element("ChargeIndicator", item.ChargeIndicator ? "true" : "false");
            _Element("AllowanceChargeReason", item.Reason);
            if (item.ChargePercentage.HasValue && item.BasisAmount.HasValue)
            {
                _Element("MultiplierFactorNumeric", _Number(item.ChargePercentage.Value / 100m, 4));
            }
            _Element("SequenceNumeric", no.ToString(CultureInfo.InvariantCulture));
            _Amount("Amount", item.ActualAmount);
            if (item.BasisAmount.HasValue)
            {
                _Amount("BaseAmount", item.BasisAmount.Value);
            }
            _WriteTaxCategory(item.Tax?.CategoryCode ?? TaxCategoryCodes.S, item.Tax?.Percent ?? 0m, null);
            _Writer.WriteEndElement();
        }
    } // !_WriteAllowanceCharges()


    private static bool _HasTaxCurrency(InvoiceDescriptor d) => d.TaxCurrency is CurrencyCodes.DKK or CurrencyCodes.EUR && (d.TaxCurrency != d.Currency) && d.TaxExchangeRate.HasValue;


    private void _WriteTaxExchangeRate()
    {
        var d = _Descriptor;
        if (!_HasTaxCurrency(d))
        {
            return;
        }
        _Writer.WriteStartElement("cac", "TaxExchangeRate", _Cac);
        _Element("SourceCurrencyCode", _Currency);
        _Element("TargetCurrencyCode", d.TaxCurrency.Value.EnumToString());
        _Element("CalculationRate", Math.Round(d.TaxExchangeRate.Value, 4, MidpointRounding.AwayFromZero).ToString("0.0000", CultureInfo.InvariantCulture));
        _Element("MathematicOperatorCode", "multiply");
        _Writer.WriteEndElement();
    } // !_WriteTaxExchangeRate()


    private sealed class TaxSubtotal
    {
        public string Category;
        public TaxCategoryCodes Code;
        public decimal Percent;
        public decimal Basis;
        public decimal Amount;
        public string Reason;
    }


    private sealed class Totals
    {
        public List<TaxSubtotal> Subtotals;
        public decimal Lines;
        public decimal Tax;
        public decimal Allowances;
        public decimal Charges;
        public decimal Inclusive;
        public decimal Payable;
    }


    private Totals _Totals()
    {
        var d = _Descriptor;
        var subtotals = d.Taxes
            .GroupBy(t => (Category: TaxCategory(t.CategoryCode.Value), Percent: TaxCategory(t.CategoryCode.Value) == "ZeroRated" ? 0m : t.Percent))
            .Select(g => new TaxSubtotal
            {
                Category = g.Key.Category,
                Code = g.First().CategoryCode.Value,
                Percent = g.Key.Percent,
                Basis = g.Sum(t => t.BasisAmount),
                Amount = g.Sum(t => t.TaxAmount),
                Reason = string.Join("; ", g.Select(t => t.ExemptionReason?.Trim()).Where(r => !string.IsNullOrEmpty(r)).Distinct())
            }).ToList();
        var totals = new Totals
        {
            Subtotals = subtotals,
            Lines = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).Sum(l => Math.Round(_LineNet(l), 2, MidpointRounding.AwayFromZero)),
            Tax = subtotals.Sum(s => Math.Round(s.Amount, 2, MidpointRounding.AwayFromZero)),
            Allowances = d.GetTradeAllowances().Sum(a => Math.Round(a.ActualAmount, 2, MidpointRounding.AwayFromZero)),
            Charges = d.GetTradeCharges().Sum(c => Math.Round(c.ActualAmount, 2, MidpointRounding.AwayFromZero))
        };
        var rounding = Math.Round(d.RoundingAmount ?? 0m, 2, MidpointRounding.AwayFromZero);
        totals.Inclusive = totals.Lines + totals.Tax + totals.Charges - totals.Allowances + rounding;
        totals.Payable = totals.Inclusive - Math.Round(d.TotalPrepaidAmount ?? 0m, 2, MidpointRounding.AwayFromZero);
        return totals;
    } // !_Totals()


    private static decimal _LineNet(TradeLineItem line) => line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m));


    private void _WriteTaxTotal(List<TaxSubtotal> subtotals)
    {
        var d = _Descriptor;
        _Writer.WriteStartElement("cac", "TaxTotal", _Cac);
        _Amount("TaxAmount", subtotals.Sum(s => Math.Round(s.Amount, 2, MidpointRounding.AwayFromZero)));
        foreach (var subtotal in subtotals)
        {
            _Writer.WriteStartElement("cac", "TaxSubtotal", _Cac);
            _Amount("TaxableAmount", subtotal.Basis);
            _Amount("TaxAmount", subtotal.Amount);
            if (_HasTaxCurrency(d) && (subtotal.Category == "StandardRated"))
            {
                _Writer.WriteStartElement("cbc", "TransactionCurrencyTaxAmount", _Cbc);
                _Writer.WriteAttributeString("currencyID", d.TaxCurrency.Value.EnumToString());
                _Writer.WriteString(_Number(Math.Round(subtotal.Amount * d.TaxExchangeRate.Value, 2, MidpointRounding.AwayFromZero), 2));
                _Writer.WriteEndElement();
            }
            _WriteTaxCategory(subtotal.Code, subtotal.Percent, subtotal.Reason);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !TaxTotal
    } // !_WriteTaxTotal()


    private void _WriteTaxCategory(TaxCategoryCodes code, decimal percent, string exemptionReason)
    {
        var category = TaxCategory(code);
        _Writer.WriteStartElement("cac", "TaxCategory", _Cac);
        _WriteCode("ID", category, "schemeAgencyID", AgencyID, "schemeID", "urn:oioubl:id:taxcategoryid-1.1");
        _Element("Percent", _Number(category == "ZeroRated" ? 0m : percent, 2));
        if ((category != "StandardRated") && !string.IsNullOrEmpty(exemptionReason))
        {
            _Element("TaxExemptionReason", exemptionReason);
        }
        _WriteTaxScheme();
        _Writer.WriteEndElement();
    } // !_WriteTaxCategory()


    private void _WriteTaxScheme()
    {
        _Writer.WriteStartElement("cac", "TaxScheme", _Cac);
        _WriteCode("ID", "63", "schemeAgencyID", AgencyID, "schemeID", "urn:oioubl:id:taxschemeid-1.1");
        _Element("Name", "Moms");
        _Writer.WriteEndElement();
    } // !_WriteTaxScheme()


    private void _WriteLines()
    {
        var no = 0;
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var net = Math.Round(_LineNet(line), 2, MidpointRounding.AwayFromZero);
            var unit = UnitCode(line.UnitCode ?? QuantityCodes.C62);
            var hasLineCharges = line.SpecifiedTradeAllowanceCharges.Count > 0;
            var price = hasLineCharges ? Math.Round(net / line.BilledQuantity, 4, MidpointRounding.AwayFromZero) : line.NetUnitPrice;
            var baseQuantity = !hasLineCharges && (line.NetQuantity is > 0m) ? line.NetQuantity.Value : 1m;
            var category = line.TaxCategoryCode ?? TaxCategoryCodes.S;
            var percent = TaxCategory(category) == "ZeroRated" ? 0m : line.TaxPercent;

            _Writer.WriteStartElement("cac", _IsCreditNote ? "CreditNoteLine" : "InvoiceLine", _Cac);
            _Element("ID", !string.IsNullOrWhiteSpace(line.AssociatedDocument?.LineID) ? line.AssociatedDocument.LineID : no.ToString(CultureInfo.InvariantCulture));
            var lineNote = string.Join("\n", (line.AssociatedDocument?.Notes ?? []).Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
            _Element("Note", lineNote.Length > 0 ? lineNote : null);
            _Writer.WriteStartElement("cbc", _IsCreditNote ? "CreditedQuantity" : "InvoicedQuantity", _Cbc);
            _Writer.WriteAttributeString("unitCode", unit);
            _Writer.WriteString(_Number(line.BilledQuantity, 4));
            _Writer.WriteEndElement();
            _Amount("LineExtensionAmount", net);
            if (line.BillingPeriodStart.HasValue || line.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod", _Cac);
                _OptionalDate("StartDate", line.BillingPeriodStart);
                _OptionalDate("EndDate", line.BillingPeriodEnd);
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(line.BuyerOrderReferencedDocument?.LineID) && !string.IsNullOrWhiteSpace(_Descriptor.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderLineReference", _Cac);
                _Element("LineID", line.BuyerOrderReferencedDocument.LineID);
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "TaxTotal", _Cac);
            var tax = Math.Round(net * percent / 100m, 2, MidpointRounding.AwayFromZero);
            _Amount("TaxAmount", tax);
            _Writer.WriteStartElement("cac", "TaxSubtotal", _Cac);
            _Amount("TaxableAmount", net);
            _Amount("TaxAmount", tax);
            _WriteTaxCategory(category, percent, line.TaxExemptionReason);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !TaxTotal

            _Writer.WriteStartElement("cac", "Item", _Cac);
            var name = !string.IsNullOrWhiteSpace(line.Name) ? line.Name.Trim() : line.Description?.Trim();
            _Element("Description", !string.IsNullOrWhiteSpace(line.Description) ? line.Description.Trim() : name);
            _Element("Name", name);
            if (!string.IsNullOrWhiteSpace(line.BuyerAssignedID))
            {
                _Writer.WriteStartElement("cac", "BuyersItemIdentification", _Cac);
                _Element("ID", line.BuyerAssignedID.Trim());
                _Writer.WriteEndElement();
            }
            var gtin = (line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && !string.IsNullOrWhiteSpace(line.GlobalID.ID) ? line.GlobalID.ID.Trim() : null;
            if (!string.IsNullOrWhiteSpace(line.SellerAssignedID) || (gtin != null))
            {
                _Writer.WriteStartElement("cac", "SellersItemIdentification", _Cac);
                if (!string.IsNullOrWhiteSpace(line.SellerAssignedID))
                {
                    _Element("ID", line.SellerAssignedID.Trim());
                }
                else
                {
                    _WriteCode("ID", gtin, "schemeAgencyID", "9", "schemeID", "GTIN");
                }
                _Writer.WriteEndElement();
            }
            if (gtin != null && !string.IsNullOrWhiteSpace(line.SellerAssignedID))
            {
                _Writer.WriteStartElement("cac", "StandardItemIdentification", _Cac);
                _WriteCode("ID", gtin, "schemeAgencyID", "9", "schemeID", "GTIN");
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !Item

            _Writer.WriteStartElement("cac", "Price", _Cac);
            _Writer.WriteStartElement("cbc", "PriceAmount", _Cbc);
            _Writer.WriteAttributeString("currencyID", _Currency);
            _Writer.WriteString(_Number(price, 4));
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("cbc", "BaseQuantity", _Cbc);
            _Writer.WriteAttributeString("unitCode", unit);
            _Writer.WriteString(_Number(baseQuantity, 4));
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !Price
            _Writer.WriteEndElement(); // !InvoiceLine
        }
    } // !_WriteLines()


    private void _Element(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Writer.WriteElementString("cbc", name, _Cbc, value.Trim());
    } // !_Element()


    private void _WriteCode(string name, string value, params string[] attributes)
    {
        _Writer.WriteStartElement("cbc", name, _Cbc);
        for (int i = 0; i + 1 < attributes.Length; i += 2)
        {
            _Writer.WriteAttributeString(attributes[i], attributes[i + 1]);
        }
        _Writer.WriteString(value);
        _Writer.WriteEndElement();
    } // !_WriteCode()


    private void _Amount(string name, decimal value)
    {
        _Writer.WriteStartElement("cbc", name, _Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(_Number(value, 2));
        _Writer.WriteEndElement();
    } // !_Amount()


    private void _OptionalDate(string name, DateTime? date)
    {
        if (date.HasValue)
        {
            _Element(name, _Date(date));
        }
    } // !_OptionalDate()


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Number(decimal value, int maxDecimals) => Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero).ToString("0.00" + new string('#', Math.Max(0, maxDecimals - 2)), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorOioUblWriter
