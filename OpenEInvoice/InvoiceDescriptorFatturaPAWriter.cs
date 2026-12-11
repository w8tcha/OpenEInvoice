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
/// Writes the Italian e-invoice FatturaPA (FatturaElettronica 1.2.x) for the exchange system SdI, to public administrations (FPA12) and to
/// private businesses (FPR12).
/// </summary>
internal class InvoiceDescriptorFatturaPAWriter : IInvoiceDescriptorWriter
{
    internal const string Namespace = "http://ivaservizi.agenziaentrate.gov.it/docs/xsd/fatture/v1.2";
    internal const string SellerItemCodeType = "Codice Art. fornitore";
    internal const string BuyerItemCodeType = "Codice Art. cliente";
    internal const string GtinCodeType = "EAN";
    internal const string AllowanceLineType = "SC";
    internal const string ChargeLineType = "AC";

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.FatturaPA)
        {
            throw new UnsupportedException($"The FatturaPA writer only writes format {ZUGFeRDFormats.FatturaPA}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;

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

            var (recipientCode, pec, isPublicAdministration) = _Recipient();
            _Writer.WriteStartElement("p", "FatturaElettronica", Namespace);
            _Writer.WriteAttributeString("versione", isPublicAdministration ? "FPA12" : "FPR12");
            _WriteHeader(recipientCode, pec, isPublicAdministration);
            _WriteBody();
            _Writer.WriteEndElement(); // !FatturaElettronica
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;
        var sellerVat = _VatID(descriptor.SellerTaxRegistration, descriptor.Seller?.Country);
        var lines = descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();

        if (DocumentType(descriptor.Type) == null)
        {
            error = $"FatturaPA supports the invoice types {InvoiceType.Invoice}, {InvoiceType.PrepaymentInvoice}, {InvoiceType.CreditNote} and {InvoiceType.DebitNote}, not {descriptor.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || (descriptor.InvoiceNo.Length > 20) || descriptor.InvoiceNo.Any(c => c > 127) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (Numero, at most 20 ASCII characters) and the invoice date (Data) are required.";
        }
        else if (sellerVat == null)
        {
            error = "The seller needs a VAT identifier with country prefix, e.g. IT01234567890 (CedentePrestatore/IdFiscaleIVA).";
        }
        else if (!_HasAddress(descriptor.Seller) || !_HasAddress(descriptor.Buyer))
        {
            error = "Seller and buyer need a name, street, city and country, and an Italian address a five digit post code (Sede).";
        }
        else if ((descriptor.Buyer.Country == CountryCodes.IT) && (_VatID(descriptor.BuyerTaxRegistration, descriptor.Buyer.Country) == null) && (_FiscalCode(descriptor.BuyerTaxRegistration) == null))
        {
            error = "An Italian buyer needs a VAT identifier or a fiscal code (TaxRegistrationSchemeID.FC, codice fiscale) (CessionarioCommittente).";
        }
        else if (!descriptor.GrandTotalAmount.HasValue)
        {
            error = "The invoice total amount with VAT is required (ImportoTotaleDocumento).";
        }
        else if (lines.Count + descriptor.GetTradeAllowances().Count + descriptor.GetTradeCharges().Count > 9999)
        {
            error = "FatturaPA allows at most 9999 lines (DettaglioLinee).";
        }
        else if (descriptor.Taxes.Any(t => (t.Percent == 0m) && (Nature(t.CategoryCode, t.ExemptionReasonCode) == null)))
        {
            error = "Every VAT breakdown with rate 0% needs a nature (Natura): category Z, E, AE, K, G or O, or an Italian nature code such as TaxExemptionReasonCodes.N3_5_IT.";
        }
        else if (descriptor.Taxes.Any(t => (t.Percent != 0m) && (t.CategoryCode is not (null or TaxCategoryCodes.S))))
        {
            error = "Only category S may have a VAT rate above 0% in FatturaPA.";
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
    /// FatturaPA document type (TipoDocumento) of an invoice type, null if not supported
    /// </summary>
    internal static string DocumentType(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "TD01",
        InvoiceType.PrepaymentInvoice => "TD02",
        InvoiceType.CreditNote => "TD04",
        InvoiceType.DebitNote => "TD05",
        _ => null
    };


    /// <summary>
    /// FatturaPA nature (Natura) of a VAT category without VAT, null for taxed supplies.
    /// An Italian nature code given as exemption reason code wins, e.g. N3.5 for declarations of intent.
    /// </summary>
    internal static string Nature(TaxCategoryCodes? category, TaxExemptionReasonCodes? exemptionReasonCode)
    {
        var code = exemptionReasonCode.HasValue ? exemptionReasonCode.EnumToString() : null;
        if ((code != null) && exemptionReasonCode.Value.ToString().EndsWith("_IT", StringComparison.Ordinal))
        {
            return code;
        }

        return category switch
        {
            TaxCategoryCodes.Z => "N3.6",
            TaxCategoryCodes.E => "N4",
            TaxCategoryCodes.AE => "N6.9",
            TaxCategoryCodes.K => "N3.2",
            TaxCategoryCodes.G => "N3.1",
            TaxCategoryCodes.O => "N2.2",
            _ => null
        };
    } // !Nature()


    private static bool _HasAddress(Party party)
    {
        if (string.IsNullOrWhiteSpace(party?.Name) || string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City) || !party.Country.HasValue)
        {
            return false;
        }
        return (party.Country != CountryCodes.IT) || _IsPostcode(party.Postcode);
    } // !_HasAddress()


    private static bool _IsPostcode(string postcode) => (postcode?.Trim().Length == 5) && postcode.Trim().All(c => c >= '0' && c <= '9');


    /// <summary>
    /// VAT identifier as (country, code), null if there is none
    /// </summary>
    private static (string Country, string Code)? _VatID(IEnumerable<TaxRegistration> registrations, CountryCodes? partyCountry)
    {
        var no = registrations.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No))?.No?.Replace(" ", string.Empty);
        if (no == null)
        {
            return null;
        }
        if ((no.Length > 2) && char.IsLetter(no[0]) && char.IsLetter(no[1]))
        {
            var country = no.Substring(0, 2).ToUpperInvariant();
            // Greece uses EL as VAT prefix, FatturaPA the country code GR
            return (country == "EL" ? "GR" : country, no.Substring(2));
        }
        return partyCountry.HasValue ? (partyCountry.Value.EnumToString(), no) : null;
    } // !_VatID()


    private static string _FiscalCode(IEnumerable<TaxRegistration> registrations)
    {
        var no = registrations.FirstOrDefault(t => (t.SchemeID == TaxRegistrationSchemeID.FC) && !string.IsNullOrWhiteSpace(t.No))?.No?.Replace(" ", string.Empty).ToUpperInvariant();
        return (no != null) && (no.Length is >= 11 and <= 16) && no.All(char.IsLetterOrDigit) ? no : null;
    } // !_FiscalCode()


    /// <summary>
    /// SdI recipient: code of the public administration office (6 characters) or of the recipient channel (7 characters), or PEC address
    /// </summary>
    private (string Code, string Pec, bool IsPublicAdministration) _Recipient()
    {
        var address = _Descriptor.BuyerElectronicAddress;
        var value = address?.Address?.Trim();
        if (!string.IsNullOrWhiteSpace(value))
        {
            switch (address.ElectronicAddressSchemeID)
            {
                case ElectronicAddressSchemeIdentifiers.CodiceUnivocoIpa when value.Length == 6:
                    return (value.ToUpperInvariant(), null, true);
                case ElectronicAddressSchemeIdentifiers.Coddest when value.Length == 7:
                    return (value.ToUpperInvariant(), null, false);
                case ElectronicAddressSchemeIdentifiers.PostaElettronicaCertificata:
                case ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp:
                    return ("0000000", value, false);
            }
        }
        return (_Descriptor.Buyer.Country == CountryCodes.IT ? "0000000" : "XXXXXXX", null, false);
    } // !_Recipient()


    private void _WriteHeader(string recipientCode, string pec, bool isPublicAdministration)
    {
        var sellerVat = _VatID(_Descriptor.SellerTaxRegistration, _Descriptor.Seller.Country).Value;

        _Writer.WriteStartElement("FatturaElettronicaHeader");
        _Writer.WriteStartElement("DatiTrasmissione");
        _WriteFiscalID("IdTrasmittente", sellerVat);
        _Writer.WriteElementString("ProgressivoInvio", _TransmissionNo());
        _Writer.WriteElementString("FormatoTrasmissione", isPublicAdministration ? "FPA12" : "FPR12");
        _Writer.WriteElementString("CodiceDestinatario", recipientCode);
        if (pec != null)
        {
            _Writer.WriteElementString("PECDestinatario", pec);
        }
        _Writer.WriteEndElement(); // !DatiTrasmissione

        // seller
        _Writer.WriteStartElement("CedentePrestatore");
        _Writer.WriteStartElement("DatiAnagrafici");
        _WriteFiscalID("IdFiscaleIVA", sellerVat);
        _WriteOptional("CodiceFiscale", _FiscalCode(_Descriptor.SellerTaxRegistration));
        _WriteName(_Descriptor.Seller.Name);
        _Writer.WriteElementString("RegimeFiscale", string.IsNullOrWhiteSpace(_Descriptor.SellerTaxRegime) ? "RF01" : _Descriptor.SellerTaxRegime);
        _Writer.WriteEndElement(); // !DatiAnagrafici
        _WriteAddress(_Descriptor.Seller);
        _WriteContacts(_Descriptor.SellerContact);
        _Writer.WriteEndElement(); // !CedentePrestatore

        // buyer
        _Writer.WriteStartElement("CessionarioCommittente");
        _Writer.WriteStartElement("DatiAnagrafici");
        var buyerVat = _VatID(_Descriptor.BuyerTaxRegistration, _Descriptor.Buyer.Country);
        if (buyerVat.HasValue)
        {
            _WriteFiscalID("IdFiscaleIVA", buyerVat.Value);
        }
        _WriteOptional("CodiceFiscale", _FiscalCode(_Descriptor.BuyerTaxRegistration));
        _WriteName(_Descriptor.Buyer.Name);
        _Writer.WriteEndElement(); // !DatiAnagrafici
        _WriteAddress(_Descriptor.Buyer);
        _Writer.WriteEndElement(); // !CessionarioCommittente
        _Writer.WriteEndElement(); // !FatturaElettronicaHeader
    } // !_WriteHeader()


    /// <summary>
    /// Progressive number of the transmission (ProgressivoInvio): the letters and digits of the invoice number, at most 10
    /// </summary>
    private string _TransmissionNo()
    {
        var chars = new string(_Descriptor.InvoiceNo.Where(c => (c < 128) && char.IsLetterOrDigit(c)).ToArray());
        if (chars.Length == 0)
        {
            return "1";
        }
        return chars.Length > 10 ? chars.Substring(chars.Length - 10) : chars;
    } // !_TransmissionNo()


    private void _WriteFiscalID(string elementName, (string Country, string Code) id)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("IdPaese", id.Country);
        _Writer.WriteElementString("IdCodice", id.Code.Length > 28 ? id.Code.Substring(0, 28) : id.Code);
        _Writer.WriteEndElement();
    } // !_WriteFiscalID()


    private void _WriteName(string name)
    {
        _Writer.WriteStartElement("Anagrafica");
        _Writer.WriteElementString("Denominazione", Latin(name, 80));
        _Writer.WriteEndElement();
    } // !_WriteName()


    private void _WriteAddress(Party party)
    {
        _Writer.WriteStartElement("Sede");
        _Writer.WriteElementString("Indirizzo", Latin(party.Street, 60));
        // foreign addresses without an Italian post code use 00000
        _Writer.WriteElementString("CAP", _IsPostcode(party.Postcode) ? party.Postcode.Trim() : "00000");
        _Writer.WriteElementString("Comune", Latin(party.City, 60));
        var province = party.CountrySubdivisionName?.Trim().ToUpperInvariant();
        if ((party.Country == CountryCodes.IT) && (province?.Length == 2) && province.All(c => c >= 'A' && c <= 'Z'))
        {
            _Writer.WriteElementString("Provincia", province);
        }
        _Writer.WriteElementString("Nazione", party.Country.Value.EnumToString());
        _Writer.WriteEndElement(); // !Sede
    } // !_WriteAddress()


    private void _WriteContacts(Contact contact)
    {
        var phone = contact?.PhoneNo?.Trim();
        var email = contact?.EmailAddress?.Trim();
        var writePhone = (phone?.Length is >= 5 and <= 12) && phone.All(c => c < 128);
        var writeEmail = (email?.Length is >= 7 and <= 256) && email.Contains('@');
        if (!writePhone && !writeEmail)
        {
            return;
        }
        _Writer.WriteStartElement("Contatti");
        if (writePhone)
        {
            _Writer.WriteElementString("Telefono", phone);
        }
        if (writeEmail)
        {
            _Writer.WriteElementString("Email", email);
        }
        _Writer.WriteEndElement();
    } // !_WriteContacts()


    private void _WriteOptional(string elementName, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(elementName, value);
        }
    } // !_WriteOptional()


    private void _WriteBody()
    {
        var d = _Descriptor;
        _Writer.WriteStartElement("FatturaElettronicaBody");
        _Writer.WriteStartElement("DatiGenerali");
        _Writer.WriteStartElement("DatiGeneraliDocumento");
        _Writer.WriteElementString("TipoDocumento", DocumentType(d.Type));
        _Writer.WriteElementString("Divisa", d.Currency.EnumToString());
        _Writer.WriteElementString("Data", _Date(d.InvoiceDate));
        _Writer.WriteElementString("Numero", d.InvoiceNo);
        _Writer.WriteElementString("ImportoTotaleDocumento", _Amount2(d.GrandTotalAmount));
        if (d.RoundingAmount.HasValue && (d.RoundingAmount != 0m))
        {
            _Writer.WriteElementString("Arrotondamento", _Amount2(d.RoundingAmount));
        }
        foreach (var note in d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)))
        {
            // Causale takes at most 200 characters, longer notes are split
            var text = Latin(note.Content, int.MaxValue);
            for (var i = 0; i < text.Length; i += 200)
            {
                _Writer.WriteElementString("Causale", text.Substring(i, Math.Min(200, text.Length - i)));
            }
        }
        _Writer.WriteEndElement(); // !DatiGeneraliDocumento

        if (!string.IsNullOrWhiteSpace(d.OrderNo))
        {
            _WriteRelatedDocument("DatiOrdineAcquisto", d.OrderNo, d.OrderDate);
        }
        if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID))
        {
            _WriteRelatedDocument("DatiContratto", d.ContractReferencedDocument.ID, d.ContractReferencedDocument.IssueDateTime);
        }
        foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
        {
            _WriteRelatedDocument("DatiFattureCollegate", reference.ID, reference.IssueDateTime);
        }
        foreach (var note in new BaseReferencedDocument[] { d.DespatchAdviceReferencedDocument, d.DeliveryNoteReferencedDocument }
                     .Where(r => !string.IsNullOrWhiteSpace(r?.ID) && r.IssueDateTime.HasValue))
        {
            _Writer.WriteStartElement("DatiDDT");
            _Writer.WriteElementString("NumeroDDT", _Ascii(note.ID, 20));
            _Writer.WriteElementString("DataDDT", _Date(note.IssueDateTime));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !DatiGenerali

        _Writer.WriteStartElement("DatiBeniServizi");
        _WriteLines();
        _WriteSummary();
        _Writer.WriteEndElement(); // !DatiBeniServizi

        _WritePayment();
        _Writer.WriteEndElement(); // !FatturaElettronicaBody
    } // !_WriteBody()


    private void _WriteRelatedDocument(string elementName, string id, DateTime? date)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("IdDocumento", _Ascii(id, 20));
        if (date.HasValue)
        {
            _Writer.WriteElementString("Data", _Date(date));
        }
        _Writer.WriteEndElement();
    } // !_WriteRelatedDocument()


    /// <summary>
    /// The nature of a line: its own Italian code, else the one of the VAT breakdown of its category, else the default for the category
    /// </summary>
    private string _LineNature(TaxCategoryCodes? category, decimal percent, TaxExemptionReasonCodes? code)
    {
        if (percent != 0m)
        {
            return null;
        }
        var own = Nature(null, code);
        if (own != null)
        {
            return own;
        }
        var tax = _Descriptor.Taxes.FirstOrDefault(t => (t.CategoryCode == category) && (t.Percent == 0m));
        return Nature(category, tax?.ExemptionReasonCode);
    } // !_LineNature()


    private void _WriteLines()
    {
        var no = 0;
        foreach (var line in _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            _Writer.WriteStartElement("DettaglioLinee");
            _Writer.WriteElementString("NumeroLinea", (++no).ToString(CultureInfo.InvariantCulture));
            _WriteItemCode(SellerItemCodeType, line.SellerAssignedID);
            _WriteItemCode(BuyerItemCodeType, line.BuyerAssignedID);
            if (!string.IsNullOrWhiteSpace(line.GlobalID?.ID))
            {
                _WriteItemCode(line.GlobalID.SchemeID == GlobalIDSchemeIdentifiers.EAN ? GtinCodeType : line.GlobalID.SchemeID.EnumToString(), line.GlobalID.ID);
            }
            _Writer.WriteElementString("Descrizione", Latin(!string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description, 1000));
            _Writer.WriteElementString("Quantita", _Amount8(Math.Abs(line.BilledQuantity)));
            if (line.UnitCode.HasValue)
            {
                _Writer.WriteElementString("UnitaMisura", _Ascii(line.UnitCode.EnumToString(), 10));
            }
            if (line.BillingPeriodStart.HasValue && line.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteElementString("DataInizioPeriodo", _Date(line.BillingPeriodStart));
                _Writer.WriteElementString("DataFinePeriodo", _Date(line.BillingPeriodEnd));
            }
            var total = line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice);
            _Writer.WriteElementString("PrezzoUnitario", _Amount8(line.BilledQuantity < 0m ? -line.NetUnitPrice : line.NetUnitPrice));
            _Writer.WriteElementString("PrezzoTotale", _Amount8(total));
            _Writer.WriteElementString("AliquotaIVA", _Rate(line.TaxPercent));
            var nature = _LineNature(line.TaxCategoryCode, line.TaxPercent, line.TaxExemptionReasonCode);
            if (nature != null)
            {
                _Writer.WriteElementString("Natura", nature);
            }
            _Writer.WriteEndElement(); // !DettaglioLinee
        }

        // document level allowances and charges become discount (SC) and accessory charge (AC) lines, so each VAT summary adds up
        foreach (var charge in _Descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_Descriptor.GetTradeCharges()))
        {
            var amount = charge.ChargeIndicator ? charge.ActualAmount : -charge.ActualAmount;
            var percent = charge.Tax?.Percent ?? 0m;
            _Writer.WriteStartElement("DettaglioLinee");
            _Writer.WriteElementString("NumeroLinea", (++no).ToString(CultureInfo.InvariantCulture));
            _Writer.WriteElementString("TipoCessionePrestazione", charge.ChargeIndicator ? ChargeLineType : AllowanceLineType);
            _Writer.WriteElementString("Descrizione", Latin(!string.IsNullOrWhiteSpace(charge.Reason) ? charge.Reason : (charge.ChargeIndicator ? "Maggiorazione" : "Sconto"), 1000));
            _Writer.WriteElementString("PrezzoUnitario", _Amount8(amount));
            _Writer.WriteElementString("PrezzoTotale", _Amount8(amount));
            _Writer.WriteElementString("AliquotaIVA", _Rate(percent));
            var nature = _LineNature(charge.Tax?.CategoryCode, percent, charge.Tax?.ExemptionReasonCode);
            if (nature != null)
            {
                _Writer.WriteElementString("Natura", nature);
            }
            _Writer.WriteEndElement(); // !DettaglioLinee
        }
    } // !_WriteLines()


    private void _WriteItemCode(string type, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Writer.WriteStartElement("CodiceArticolo");
        _Writer.WriteElementString("CodiceTipo", _Ascii(type, 35));
        _Writer.WriteElementString("CodiceValore", Latin(value, 35));
        _Writer.WriteEndElement();
    } // !_WriteItemCode()


    private void _WriteSummary()
    {
        foreach (var tax in _Descriptor.Taxes)
        {
            _Writer.WriteStartElement("DatiRiepilogo");
            _Writer.WriteElementString("AliquotaIVA", _Rate(tax.Percent));
            var nature = tax.Percent == 0m ? Nature(tax.CategoryCode, tax.ExemptionReasonCode) : null;
            if (nature != null)
            {
                _Writer.WriteElementString("Natura", nature);
            }
            _Writer.WriteElementString("ImponibileImporto", _Amount2(tax.BasisAmount));
            _Writer.WriteElementString("Imposta", _Amount2(tax.TaxAmount));
            if ((nature != null) && !string.IsNullOrWhiteSpace(tax.ExemptionReason))
            {
                _Writer.WriteElementString("RiferimentoNormativo", Latin(tax.ExemptionReason, 100));
            }
            _Writer.WriteEndElement(); // !DatiRiepilogo
        }
    } // !_WriteSummary()


    private void _WritePayment()
    {
        var means = _Descriptor.PaymentMeans?.TypeCode;
        var terms = _Descriptor.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).ToList();
        var account = _Descriptor.CreditorBankAccounts.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN));
        if (!means.HasValue && (terms.Count == 0) && (account == null))
        {
            return;
        }

        var due = _Descriptor.DuePayableAmount ?? _Descriptor.GrandTotalAmount ?? 0m;
        _Writer.WriteStartElement("DatiPagamento");
        _Writer.WriteElementString("CondizioniPagamento", terms.Count > 1 ? "TP01" : "TP02");
        foreach (var term in terms.Count > 0 ? terms : [null])
        {
            _Writer.WriteStartElement("DettaglioPagamento");
            if (!string.IsNullOrWhiteSpace(account?.Name))
            {
                _Writer.WriteElementString("Beneficiario", Latin(account.Name, 200));
            }
            _Writer.WriteElementString("ModalitaPagamento", PaymentMode(means ?? PaymentMeansTypeCodes.CreditTransferNonSEPA));
            if (term?.DueDate != null)
            {
                _Writer.WriteElementString("DataScadenzaPagamento", _Date(term.DueDate));
            }
            var amount = (terms.Count > 1) ? (term.ActualAmount ?? (term.Percentage.HasValue ? due * term.Percentage.Value / 100m : due / terms.Count)) : due;
            _Writer.WriteElementString("ImportoPagamento", _Amount2(amount));
            if (account != null)
            {
                if (!string.IsNullOrWhiteSpace(account.BankName))
                {
                    _Writer.WriteElementString("IstitutoFinanziario", Latin(account.BankName, 80));
                }
                _Writer.WriteElementString("IBAN", account.IBAN.Replace(" ", string.Empty));
                if (!string.IsNullOrWhiteSpace(account.BIC))
                {
                    _Writer.WriteElementString("BIC", account.BIC.Trim().ToUpperInvariant());
                }
            }
            _Writer.WriteEndElement(); // !DettaglioPagamento
        }
        _Writer.WriteEndElement(); // !DatiPagamento
    } // !_WritePayment()


    /// <summary>
    /// FatturaPA payment mode (ModalitaPagamento) of an UNTDID 4461 payment means
    /// </summary>
    internal static string PaymentMode(PaymentMeansTypeCodes means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "MP01",
        PaymentMeansTypeCodes.Cheque => "MP02",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "MP08",
        PaymentMeansTypeCodes.DirectDebit => "MP16",
        PaymentMeansTypeCodes.SEPADirectDebit => "MP19",
        _ => "MP05"
    };


    /// <summary>
    /// Text restricted to the Latin-1 characters FatturaPA allows; other letters lose their accents, the rest becomes '?'
    /// </summary>
    internal static string Latin(string value, int maxLength)
    {
        var text = string.Join(" ", (value ?? string.Empty).Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim())).Trim();
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c <= 0xFF)
            {
                sb.Append(c);
                continue;
            }
            var basic = c.ToString().Normalize(NormalizationForm.FormD).FirstOrDefault(x => x <= 0xFF && char.IsLetterOrDigit(x));
            sb.Append(basic != default(char) ? basic : _Replacement(c));
        }
        var result = sb.ToString();
        return result.Length > maxLength ? result.Substring(0, maxLength) : result;
    } // !Latin()


    private static char _Replacement(char c) => c switch
    {
        'ł' => 'l',
        'Ł' => 'L',
        'đ' => 'd',
        'Đ' => 'D',
        '€' => 'E',
        '–' or '—' => '-',
        '‘' or '’' => '\'',
        '“' or '”' or '„' => '"',
        _ => '?'
    };


    private static string _Ascii(string value, int maxLength)
    {
        var text = new string(Latin(value, int.MaxValue).Select(c => c < 128 ? c : '?').ToArray());
        return text.Length > maxLength ? text.Substring(0, maxLength) : text;
    } // !_Ascii()


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string _Amount2(decimal? value) => _formatDecimal(value ?? 0m, 2);
    private static string _Amount8(decimal value) => Math.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.00######", CultureInfo.InvariantCulture);
    private static string _Rate(decimal value) => _formatDecimal(value, 2);
} // !InvoiceDescriptorFatturaPAWriter
