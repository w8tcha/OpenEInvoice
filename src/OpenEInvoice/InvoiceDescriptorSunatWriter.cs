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
/// Writes the Peruvian electronic invoice of SUNAT (UBL 2.1, customization 2.0): factura, boleta de venta, credit and debit note, before signing
/// </summary>
internal class InvoiceDescriptorSunatWriter : IInvoiceDescriptorWriter
{
    internal const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal const string Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    internal const string Customization = "2.0";

    /// <summary>
    /// The SUNAT taxes (catalogue 05): code, name, international code
    /// </summary>
    internal static readonly Dictionary<string, (string Name, string TypeCode)> Taxes = new()
    {
        ["1000"] = ("IGV", "VAT"),
        ["9995"] = ("EXP", "FRE"),
        ["9997"] = ("EXO", "VAT"),
        ["9998"] = ("INA", "FRE")
    };

    private static readonly string[] _Operations = ["0101", "0112", "0113", "0200", "0201", "0202", "0203", "0204", "0205", "0206", "0207", "0208", "0401"];
    private static readonly string[] _IdentityTypes = ["0", "1", "4", "6", "7", "A", "B", "C", "D", "E", "F", "G", "H", "-"];
    private static readonly string[] _CreditNoteCodes = ["01", "02", "03", "04", "05", "06", "07", "08", "09", "10", "11"];
    private static readonly string[] _DebitNoteCodes = ["01", "02", "03", "11"];
    private XmlWriter _Writer;
    private string _Currency;


    /// <summary>
    /// An invoice line with its calculated amounts
    /// </summary>
    internal sealed class Line
    {
        public TradeLineItem Item;
        public string ID;
        public decimal Net;
        public decimal Igv;
        public string Tax;
        public string AffectationCode;
        public decimal Percent;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Sunat)
        {
            throw new UnsupportedException($"The SUNAT writer only writes format {ZUGFeRDFormats.Sunat}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        _Currency = d.Currency.EnumToString();
        var root = RootName(d.Type);
        var lines = Lines(d);
        var documentCharges = DocumentCharges(d);
        var (breakdown, lineTotal, taxTotal, taxInclusive, rounding, payable) = Totals(d, lines);
        var seller = Ruc(d.SellerTaxRegistration);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement(root, $"urn:oasis:names:specification:ubl:schema:xsd:{root}-2");
            _Writer.WriteAttributeString("xmlns", "cac", null, Cac);
            _Writer.WriteAttributeString("xmlns", "cbc", null, Cbc);
            _Writer.WriteAttributeString("xmlns", "ext", null, Ext);

            // the place of the signature
            _Writer.WriteStartElement("ext", "UBLExtensions", Ext);
            _Writer.WriteStartElement("ext", "UBLExtension", Ext);
            _Writer.WriteStartElement("ext", "ExtensionContent", Ext);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();

            _Element("UBLVersionID", "2.1");
            _Code("CustomizationID", Customization, "schemeAgencyName", "PE:SUNAT");
            _Element("ID", d.InvoiceNo);
            _Element("IssueDate", _Date(d.InvoiceDate.Value));
            _Element("IssueTime", Time(d));
            var dueDate = d.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(t => t.HasValue);
            if ((root == "Invoice") && dueDate.HasValue)
            {
                _Element("DueDate", _Date(dueDate.Value));
            }
            if (root == "Invoice")
            {
                _Writer.WriteStartElement("cbc", "InvoiceTypeCode", Cbc);
                _Writer.WriteAttributeString("listID", Operation(d));
                _Writer.WriteAttributeString("listAgencyName", "PE:SUNAT");
                _Writer.WriteAttributeString("listName", "Tipo de Documento");
                _Writer.WriteAttributeString("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo01");
                _Writer.WriteString(DocumentType(d.InvoiceNo));
                _Writer.WriteEndElement();
            }
            foreach (var note in d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Skip(root == "Invoice" ? 0 : 1))
            {
                _Element("Note", Regex.Replace(note, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)));
            }
            _Element("DocumentCurrencyCode", _Currency);
            if (root != "Invoice")
            {
                var reference = d.GetInvoiceReferencedDocuments().First(r => !string.IsNullOrWhiteSpace(r.ID));
                _Writer.WriteStartElement("cac", "DiscrepancyResponse", Cac);
                _Element("ReferenceID", reference.ID);
                _Element("ResponseCode", d.CreditNoteReasonCode);
                _Element("Description", Reason(d));
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(d.OrderNo))
            {
                _Writer.WriteStartElement("cac", "OrderReference", Cac);
                _Element("ID", d.OrderNo);
                _Writer.WriteEndElement();
            }
            if (root != "Invoice")
            {
                foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
                {
                    _Writer.WriteStartElement("cac", "BillingReference", Cac);
                    _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Cac);
                    _Element("ID", reference.ID);
                    _Element("DocumentTypeCode", DocumentType(reference.ID));
                    _Writer.WriteEndElement();
                    _Writer.WriteEndElement();
                }
            }
            if (!string.IsNullOrWhiteSpace(d.DespatchAdviceReferencedDocument?.ID))
            {
                _Writer.WriteStartElement("cac", "DespatchDocumentReference", Cac);
                _Element("ID", d.DespatchAdviceReferencedDocument.ID);
                _Element("DocumentTypeCode", "09");
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cac", "Signature", Cac);
            _Element("ID", d.InvoiceNo);
            _Writer.WriteStartElement("cac", "SignatoryParty", Cac);
            _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
            _Element("ID", seller);
            _Writer.WriteEndElement();
            _Writer.WriteStartElement("cac", "PartyName", Cac);
            _Element("Name", d.Seller.Name);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !SignatoryParty
            _Writer.WriteStartElement("cac", "DigitalSignatureAttachment", Cac);
            _Writer.WriteStartElement("cac", "ExternalReference", Cac);
            _Element("URI", "#SignatureSP");
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !Signature

            _WriteParty("AccountingSupplierParty", d.Seller, seller, "6", d.SellerContact, true);
            var (buyerType, buyerID) = BuyerIdentity(d);
            _WriteParty("AccountingCustomerParty", d.Buyer, buyerID, buyerType, d.BuyerContact, false);

            if (root == "Invoice")
            {
                // form of payment: cash, or credit with its instalments
                var instalments = d.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).ToList();
                _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
                _Element("ID", "FormaPago");
                _Element("PaymentMeansID", instalments.Count == 0 ? "Contado" : "Credito");
                if (instalments.Count > 0)
                {
                    // the net amount pending payment, the sum of the instalments
                    _Amount("Amount", instalments.Count == 1 ? payable : instalments.Sum(t => _Round(t.ActualAmount.Value)));
                }
                _Writer.WriteEndElement();
                for (var i = 0; i < instalments.Count; i++)
                {
                    _Writer.WriteStartElement("cac", "PaymentTerms", Cac);
                    _Element("ID", "FormaPago");
                    _Element("PaymentMeansID", "Cuota" + (i + 1).ToString("000", CultureInfo.InvariantCulture));
                    _Amount("Amount", instalments.Count == 1 ? payable : _Round(instalments[i].ActualAmount.Value));
                    _Element("PaymentDueDate", _Date(instalments[i].DueDate.Value));
                    _Writer.WriteEndElement();
                }
            }

            foreach (var charge in documentCharges)
            {
                _WriteAllowanceCharge(charge, charge.ChargeIndicator ? "49" : "02", lines.Sum(l => l.Net));
            }

            _Writer.WriteStartElement("cac", "TaxTotal", Cac);
            _Amount("TaxAmount", taxTotal);
            foreach (var (tax, basis, amount) in breakdown)
            {
                _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
                _Amount("TaxableAmount", basis);
                _Amount("TaxAmount", amount);
                _Writer.WriteStartElement("cac", "TaxCategory", Cac);
                _WriteTaxScheme(tax);
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !TaxTotal

            _Writer.WriteStartElement("cac", root == "DebitNote" ? "RequestedMonetaryTotal" : "LegalMonetaryTotal", Cac);
            _Amount("LineExtensionAmount", lineTotal);
            _Amount("TaxInclusiveAmount", taxInclusive);
            if (rounding != 0m)
            {
                _Amount("PayableRoundingAmount", rounding);
            }
            _Amount("PayableAmount", payable);
            _Writer.WriteEndElement();

            foreach (var line in lines)
            {
                _WriteLine(line, root);
            }

            _Writer.WriteEndElement(); // !root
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
        var root = RootName(d.Type);
        if (root == null)
        {
            return $"SUNAT supports invoices (factura, boleta de venta), credit notes and debit notes, not {d.Type}.";
        }
        if (!Regex.IsMatch(d.InvoiceNo?.Trim() ?? string.Empty, "^[FB][A-Z0-9]{3}-[0-9]{1,8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) || !d.InvoiceDate.HasValue)
        {
            return "SUNAT requires the invoice date and the number as series and correlative, e.g. F001-123 for a factura or B001-123 for a boleta de venta.";
        }
        if (Ruc(d.SellerTaxRegistration) == null || string.IsNullOrWhiteSpace(d.Seller?.Name))
        {
            return "The seller needs its name and its RUC (tax registration FC or VA, eleven digits).";
        }
        var (buyerType, _) = BuyerIdentity(d);
        if ((buyerType == null) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The buyer needs a name and its RUC (tax registration, eleven digits) or identity document (legal organization id with the SUNAT document type in RegistrationTypeCode, e.g. 1 for DNI).";
        }
        var operation = Operation(d);
        var export = operation.StartsWith("02", StringComparison.Ordinal);
        if (!_Operations.Contains(operation))
        {
            return "The operation type (BusinessProcess, SUNAT catalogue 51) must be a sale (0101, 0112, 0113), an export (0200 to 0208) or a sale to a non-resident (0401); detraction and perception are not supported.";
        }
        if ((DocumentType(d.InvoiceNo) == "01") && (buyerType != "6") && !export && (operation != "0401"))
        {
            return "A factura (series F) needs the RUC of the buyer; sales to consumers are written as boleta de venta (series B).";
        }
        if (root != "Invoice")
        {
            var reference = d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));
            if ((reference == null) || (DocumentType(reference.ID) == null) || (DocumentType(reference.ID) != DocumentType(d.InvoiceNo)))
            {
                return "Credit and debit notes need the corrected factura or boleta (AddInvoiceReferencedDocument) with a number of the same series type (F or B).";
            }
            if (!(root == "CreditNote" ? _CreditNoteCodes : _DebitNoteCodes).Contains(d.CreditNoteReasonCode?.Trim() ?? string.Empty))
            {
                return root == "CreditNote"
                    ? "A credit note needs its SUNAT type (CreditNoteReasonCode, catalogue 09, e.g. 01 for cancellation or 07 for the return of items)."
                    : "A debit note needs its SUNAT type (CreditNoteReasonCode, catalogue 10, e.g. 01 for interest on late payment or 02 for an increase in value).";
            }
            if (Reason(d) == null)
            {
                return "Credit and debit notes need the reason for issuing them as the first note.";
            }
        }

        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((items.Count == 0) || (items.Count > 999) || items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice <= 0m))
        {
            return "SUNAT requires 1 to 999 lines, every line with a positive quantity and price; credit notes are written with positive amounts.";
        }
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Description) && string.IsNullOrWhiteSpace(item.Name))
            {
                return "Every line needs a description.";
            }
            var tax = TaxCode(item);
            if (tax == null)
            {
                return "The IGV of a line is the standard rate (category S, 18 % or 10 %), exonerated (E), unaffected (O) or export (G); free transfers, ISC, IVAP and the bag tax are not supported.";
            }
            if (export != (tax == "9995"))
            {
                return "Export operations (0200 to 0208) have export lines (category G) only, other operations none.";
            }
        }
        if (items.Where(l => TaxCode(l) == "1000").Select(l => l.TaxPercent).Distinct().Count() > 1)
        {
            return "All lines with IGV must have the same rate.";
        }
        var documentCharges = DocumentCharges(d);
        if ((documentCharges.Count > 0) && ((root != "Invoice") || items.Any(l => TaxCode(l) != "1000")))
        {
            return "Document level allowances and charges are supported on invoices whose lines all bear IGV; put them on the lines otherwise.";
        }
        var instalments = d.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).ToList();
        if ((instalments.Count > 1) && instalments.Any(t => t.ActualAmount is not > 0m))
        {
            return "Several instalments (payment terms with due date) need their amounts (ActualAmount).";
        }
        if ((instalments.Count > 1) && (instalments.Sum(t => _Round(t.ActualAmount.Value)) > Totals(d, Lines(d)).Payable))
        {
            return "The instalments must not exceed the amount payable.";
        }
        if (instalments.Any(t => t.DueDate.Value.Date <= d.InvoiceDate.Value.Date))
        {
            return "The due date of an instalment must be after the invoice date.";
        }
        return null;
    } // !_Check()


    internal static List<AbstractTradeAllowanceCharge> DocumentCharges(InvoiceDescriptor d) =>
    [
        .. d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges())
            .Where(c => c.ActualAmount != 0m)
    ];


    /// <summary>
    /// The tax breakdown and the totals: the document allowances and charges change the base of the IGV
    /// </summary>
    internal static (List<(string Tax, decimal Basis, decimal Amount)> Breakdown, decimal LineTotal, decimal TaxTotal, decimal TaxInclusive, decimal Rounding, decimal Payable) Totals(InvoiceDescriptor d, List<Line> lines)
    {
        var documentCharges = DocumentCharges(d);
        var allowances = _Round(documentCharges.Where(c => !c.ChargeIndicator).Sum(c => c.ActualAmount));
        var charges = _Round(documentCharges.Where(c => c.ChargeIndicator).Sum(c => c.ActualAmount));
        var breakdown = lines.GroupBy(l => l.Tax).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            var basis = g.Sum(l => l.Net) + (g.Key == "1000" ? charges - allowances : 0m);
            return (Tax: g.Key, Basis: basis, Amount: g.Key == "1000" ? _Round(basis * g.First().Percent / 100m) : 0m);
        }).ToList();
        var lineTotal = lines.Sum(l => l.Net) - allowances + charges;
        var taxTotal = breakdown.Sum(b => b.Amount);
        var rounding = _Round(d.RoundingAmount ?? 0m);
        return (breakdown, lineTotal, taxTotal, lineTotal + taxTotal, rounding, lineTotal + taxTotal + rounding);
    } // !Totals()


    internal static string RootName(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "Invoice",
        InvoiceType.CreditNote => "CreditNote",
        InvoiceType.DebitNote => "DebitNote",
        _ => null
    };


    /// <summary>
    /// The document type of a number (SUNAT catalogue 01): factura for series F, boleta de venta for series B
    /// </summary>
    internal static string DocumentType(string number) => (number?.Trim() ?? string.Empty) switch
    {
        var n when n.StartsWith("F", StringComparison.Ordinal) => "01",
        var n when n.StartsWith("B", StringComparison.Ordinal) => "03",
        _ => null
    };


    /// <summary>
    /// The operation type (SUNAT catalogue 51): the business process, else export of goods if all lines are exports, else internal sale
    /// </summary>
    internal static string Operation(InvoiceDescriptor d)
    {
        if (Regex.IsMatch(d.BusinessProcess?.Trim() ?? string.Empty, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return d.BusinessProcess.Trim();
        }
        var items = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        return (items.Count > 0) && items.All(l => l.TaxCategoryCode == TaxCategoryCodes.G) ? "0200" : "0101";
    } // !Operation()


    internal static string Time(InvoiceDescriptor d)
    {
        var time = d.InvoiceIssueTime?.Trim() ?? string.Empty;
        return Regex.IsMatch(time, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? time : "00:00:00";
    } // !Time()


    /// <summary>
    /// The reason of a credit or debit note: the first note
    /// </summary>
    internal static string Reason(InvoiceDescriptor d) => d.Notes.Select(n => n.Content?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));


    /// <summary>
    /// The RUC of a party: an eleven digit tax registration
    /// </summary>
    internal static string Ruc(IEnumerable<TaxRegistration> registrations)
    {
        var no = (registrations ?? []).Where(r => r.SchemeID is TaxRegistrationSchemeID.FC or TaxRegistrationSchemeID.VA)
            .Select(r => Regex.Replace(r.No ?? string.Empty, "^PE|[^0-9]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1))).FirstOrDefault(n => n.Length > 0);
        return (no != null) && Regex.IsMatch(no, "^[12][0-9]{10}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? no : null;
    } // !Ruc()


    /// <summary>
    /// The identity document of the buyer (SUNAT catalogue 06): the RUC, else the legal organization id with its type
    /// </summary>
    internal static (string Type, string ID) BuyerIdentity(InvoiceDescriptor d)
    {
        var ruc = Ruc(d.BuyerTaxRegistration);
        if (ruc != null)
        {
            return ("6", ruc);
        }
        var organization = d.Buyer?.SpecifiedLegalOrganization;
        var id = organization?.ID?.ID?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return (null, null);
        }
        var type = organization.RegistrationTypeCode?.Trim();
        if (string.IsNullOrEmpty(type))
        {
            type = Regex.IsMatch(id, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? "1" : null;
        }
        return _IdentityTypes.Contains(type) ? (type, id) : (null, null);
    } // !BuyerIdentity()


    /// <summary>
    /// The SUNAT tax of a line (catalogue 05): IGV, exonerated, unaffected or export
    /// </summary>
    internal static string TaxCode(TradeLineItem item) => (item.TaxCategoryCode ?? TaxCategoryCodes.S) switch
    {
        TaxCategoryCodes.S when item.TaxPercent is 18m or 10m => "1000",
        TaxCategoryCodes.E => "9997",
        TaxCategoryCodes.O => "9998",
        TaxCategoryCodes.G => "9995",
        _ => null
    };


    /// <summary>
    /// The type of IGV affectation of a tax (catalogue 07) for onerous operations
    /// </summary>
    internal static string Affectation(string tax) => tax switch
    {
        "1000" => "10",
        "9997" => "20",
        "9998" => "30",
        _ => "40"
    };


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        var no = 0;
        foreach (var item in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var tax = TaxCode(item);
            var percent = tax == "1000" ? item.TaxPercent : 0m;
            var net = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m))
                - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount))
                + _Round(item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount));
            var id = item.AssociatedDocument?.LineID?.Trim();
            lines.Add(new Line
            {
                Item = item,
                ID = Regex.IsMatch(id ?? string.Empty, "^[1-9][0-9]{0,2}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? id : no.ToString(CultureInfo.InvariantCulture),
                Net = net,
                Igv = _Round(net * percent / 100m),
                Tax = tax,
                AffectationCode = Affectation(tax),
                Percent = percent
            });
        }
        return lines;
    } // !Lines()


    private void _WriteParty(string elementName, Party party, string id, string idType, Contact contact, bool seller)
    {
        _Writer.WriteStartElement("cac", elementName, Cac);
        _Writer.WriteStartElement("cac", "Party", Cac);
        _Writer.WriteStartElement("cac", "PartyIdentification", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeID", idType);
        _Writer.WriteAttributeString("schemeName", "Documento de Identidad");
        _Writer.WriteAttributeString("schemeAgencyName", "PE:SUNAT");
        _Writer.WriteAttributeString("schemeURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo06");
        _Writer.WriteString(id);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !PartyIdentification
        var tradingName = party.SpecifiedLegalOrganization?.TradingBusinessName;
        if (!string.IsNullOrWhiteSpace(tradingName))
        {
            _Writer.WriteStartElement("cac", "PartyName", Cac);
            _Element("Name", tradingName);
            _Writer.WriteEndElement();
        }
        _Writer.WriteStartElement("cac", "PartyLegalEntity", Cac);
        _Element("RegistrationName", party.Name);
        if (seller || !string.IsNullOrWhiteSpace(party.Street))
        {
            _Writer.WriteStartElement("cac", "RegistrationAddress", Cac);
            _Element("ID", party.CityCode);
            if (seller)
            {
                // the establishment (anexo) that issues the invoice, 0000 for the fiscal address
                _Element("AddressTypeCode", Regex.IsMatch(party.BranchID?.Trim() ?? string.Empty, "^[0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? party.BranchID.Trim() : "0000");
            }
            _Element("CitySubdivisionName", party.Street2);
            _Element("CityName", party.City);
            _Element("CountrySubentity", party.CountrySubdivisionName);
            _Element("District", party.AddressLine3);
            if (!string.IsNullOrWhiteSpace(party.Street))
            {
                _Writer.WriteStartElement("cac", "AddressLine", Cac);
                _Element("Line", party.Street);
                _Writer.WriteEndElement();
            }
            _Writer.WriteStartElement("cac", "Country", Cac);
            _Element("IdentificationCode", (party.Country ?? CountryCodes.PE).EnumToString());
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !RegistrationAddress
        }
        _Writer.WriteEndElement(); // !PartyLegalEntity
        if (!string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            _Writer.WriteStartElement("cac", "Contact", Cac);
            _Element("Telephone", contact.PhoneNo);
            _Element("ElectronicMail", contact.EmailAddress);
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Party
        _Writer.WriteEndElement();
    } // !_WriteParty()


    private void _WriteAllowanceCharge(AbstractTradeAllowanceCharge item, string code, decimal basis)
    {
        _Writer.WriteStartElement("cac", "AllowanceCharge", Cac);
        _Element("ChargeIndicator", item.ChargeIndicator ? "true" : "false");
        _Writer.WriteStartElement("cbc", "AllowanceChargeReasonCode", Cbc);
        _Writer.WriteAttributeString("listAgencyName", "PE:SUNAT");
        _Writer.WriteAttributeString("listName", "Cargo/descuento");
        _Writer.WriteAttributeString("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo53");
        _Writer.WriteString(code);
        _Writer.WriteEndElement();
        var amount = _Round(item.ActualAmount);
        var basisAmount = item.BasisAmount is > 0m ? _Round(item.BasisAmount.Value) : basis;
        if (item.ChargePercentage is > 0m && (basisAmount > 0m))
        {
            // SUNAT gives the rate as a factor (0.05 for 5 %), the amount is factor times base
            var factor = Math.Round(item.ChargePercentage.Value / 100m, 5, MidpointRounding.AwayFromZero);
            if (_Round(factor * basisAmount) == amount)
            {
                _Element("MultiplierFactorNumeric", factor.ToString("0.#####", CultureInfo.InvariantCulture));
            }
        }
        _Amount("Amount", amount);
        _Amount("BaseAmount", basisAmount);
        _Writer.WriteEndElement();
    } // !_WriteAllowanceCharge()


    private void _WriteTaxScheme(string tax)
    {
        _Writer.WriteStartElement("cac", "TaxScheme", Cac);
        _Writer.WriteStartElement("cbc", "ID", Cbc);
        _Writer.WriteAttributeString("schemeName", "Codigo de tributos");
        _Writer.WriteAttributeString("schemeAgencyName", "PE:SUNAT");
        _Writer.WriteAttributeString("schemeURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo05");
        _Writer.WriteString(tax);
        _Writer.WriteEndElement();
        _Element("Name", Taxes[tax].Name);
        _Element("TaxTypeCode", Taxes[tax].TypeCode);
        _Writer.WriteEndElement();
    } // !_WriteTaxScheme()


    private void _WriteLine(Line line, string root)
    {
        var item = line.Item;
        var invoice = root == "Invoice";
        _Writer.WriteStartElement("cac", root + "Line", Cac);
        _Element("ID", line.ID);
        _Writer.WriteStartElement("cbc", root switch { "CreditNote" => "CreditedQuantity", "DebitNote" => "DebitedQuantity", _ => "InvoicedQuantity" }, Cbc);
        _Writer.WriteAttributeString("unitCode", (item.UnitCode ?? QuantityCodes.NIU).EnumToString());
        _Writer.WriteAttributeString("unitCodeListID", "UN/ECE rec 20");
        _Writer.WriteAttributeString("unitCodeListAgencyName", "United Nations Economic Commission for Europe");
        _Writer.WriteString(item.BilledQuantity.ToString("0.##########", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
        _Amount("LineExtensionAmount", line.Net);

        // the unit price including the taxes
        _Writer.WriteStartElement("cac", "PricingReference", Cac);
        _Writer.WriteStartElement("cac", "AlternativeConditionPrice", Cac);
        _Amount("PriceAmount", (line.Net + line.Igv) / item.BilledQuantity, 10);
        _Writer.WriteStartElement("cbc", "PriceTypeCode", Cbc);
        _Writer.WriteAttributeString("listName", "Tipo de Precio");
        _Writer.WriteAttributeString("listAgencyName", "PE:SUNAT");
        _Writer.WriteAttributeString("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo16");
        _Writer.WriteString("01");
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !PricingReference

        if (invoice)
        {
            _WriteLineAllowanceCharges(item);
        }
        _Writer.WriteStartElement("cac", "TaxTotal", Cac);
        _Amount("TaxAmount", line.Igv);
        _Writer.WriteStartElement("cac", "TaxSubtotal", Cac);
        _Amount("TaxableAmount", line.Net);
        _Amount("TaxAmount", line.Igv);
        _Writer.WriteStartElement("cac", "TaxCategory", Cac);
        _Element("Percent", line.Percent.ToString("0.#####", CultureInfo.InvariantCulture));
        _Writer.WriteStartElement("cbc", "TaxExemptionReasonCode", Cbc);
        _Writer.WriteAttributeString("listAgencyName", "PE:SUNAT");
        _Writer.WriteAttributeString("listName", "Afectacion del IGV");
        _Writer.WriteAttributeString("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo07");
        _Writer.WriteString(line.AffectationCode);
        _Writer.WriteEndElement();
        _WriteTaxScheme(line.Tax);
        _Writer.WriteEndElement(); // !TaxCategory
        _Writer.WriteEndElement(); // !TaxSubtotal
        _Writer.WriteEndElement(); // !TaxTotal
        if (!invoice)
        {
            _WriteLineAllowanceCharges(item);
        }

        _Writer.WriteStartElement("cac", "Item", Cac);
        _Element("Description", string.IsNullOrWhiteSpace(item.Description) ? item.Name : item.Description);
        if (!string.IsNullOrWhiteSpace(item.SellerAssignedID))
        {
            _Writer.WriteStartElement("cac", "SellersItemIdentification", Cac);
            _Element("ID", item.SellerAssignedID);
            _Writer.WriteEndElement();
        }
        if (!string.IsNullOrWhiteSpace(item.GlobalID?.ID))
        {
            _Writer.WriteStartElement("cac", "StandardItemIdentification", Cac);
            _Element("ID", item.GlobalID.ID);
            _Writer.WriteEndElement();
        }
        var unspsc = item.GetDesignatedProductClassifications().Where(c => c.ListID == DesignatedProductClassificationClassCodes.TST)
            .Select(c => c.ClassCode?.Trim()).FirstOrDefault(c => Regex.IsMatch(c ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
        if (unspsc != null)
        {
            _Writer.WriteStartElement("cac", "CommodityClassification", Cac);
            _Writer.WriteStartElement("cbc", "ItemClassificationCode", Cbc);
            _Writer.WriteAttributeString("listID", "UNSPSC");
            _Writer.WriteAttributeString("listAgencyName", "GS1 US");
            _Writer.WriteAttributeString("listName", "Item Classification");
            _Writer.WriteString(unspsc);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Item

        _Writer.WriteStartElement("cac", "Price", Cac);
        _Amount("PriceAmount", item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m), 10);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !Line
    } // !_WriteLine()


    private void _WriteLineAllowanceCharges(TradeLineItem item)
    {
        var gross = _Round(item.BilledQuantity * item.NetUnitPrice / (item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m));
        foreach (var allowanceCharge in item.SpecifiedTradeAllowanceCharges.Where(a => a.ActualAmount != 0m))
        {
            // allowances and charges that affect the base of the IGV
            _WriteAllowanceCharge(allowanceCharge, allowanceCharge.ChargeIndicator ? "47" : "00", gross);
        }
    } // !_WriteLineAllowanceCharges()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString("cbc", name, Cbc, value.Trim());
        }
    } // !_Element()


    private void _Code(string name, string value, string attribute, string attributeValue)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString(attribute, attributeValue);
        _Writer.WriteString(value);
        _Writer.WriteEndElement();
    } // !_Code()


    private void _Amount(string name, decimal value, int maxDecimals = 2)
    {
        _Writer.WriteStartElement("cbc", name, Cbc);
        _Writer.WriteAttributeString("currencyID", _Currency);
        _Writer.WriteString(maxDecimals == 2 ? _Number(value) : Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero).ToString("0.00########", CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !_Amount()


    private static string _Date(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorSunatWriter
