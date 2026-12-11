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
/// Writes the Spanish e-invoice Facturae 3.2.2, used for invoices to public administrations through FACe and between businesses.
/// The file is written unsigned; the XAdES signature that FACe requires is not part of OpenEInvoice.
/// </summary>
internal class InvoiceDescriptorFacturaeWriter : IInvoiceDescriptorWriter
{
    internal const string Namespace = "http://www.facturae.gob.es/formato/Versiones/Facturaev3_2_2.xml";
    internal const string ReverseChargeText = "Inversión del sujeto pasivo";

    /// <summary>
    /// ISO 3166-1 alpha-2 and alpha-3 codes of the countries Facturae knows, as one string of five character groups
    /// </summary>
    private const string _CountryTable = "ADANDAEAREAFAFGAGATGAIAIAALALBAMARMAOAGOARARGASASMATAUTAUAUSAWABWAZAZEBABIHBBBRBBDBGDBEBELBFBFABGBGRBHBHRBIBDIBJBENBMBMUBNBRNBOBOLBRBRABSBHSBTBTNBWBWABYBLRBZBLZCACANCDCODCFCAFCGCOGCHCHECICIVCKCOKCLCHLCMCMRCNCHNCOCOLCRCRICUCUBCVCPVCYCYPCZCZEDEDEUDJDJIDKDNKDMDMADODOMDZDZAECECUEEESTEGEGYERERIESESPETETHFIFINFJFJIFKFLKFMFSMFOFROFRFRAGAGABGBGBRGDGRDGEGEOGFGUFGGGGYGHGHAGIGIBGLGRLGMGMBGNGINGPGLPGQGNQGRGRCGTGTMGUGUMGWGNBGYGUYHKHKGHNHNDHRHRVHTHTIHUHUNIDIDNIEIRLILISRIMIMNININDIQIRQIRIRNISISLITITAJEJEYJMJAMJOJORJPJPNKEKENKGKGZKHKHMKIKIRKMCOMKNKNAKPPRKKRKORKWKWTKYCYMKZKAZLALAOLBLBNLCLCALILIELKLKALRLBRLSLSOLTLTULULUXLVLVALYLBYMAMARMCMCOMDMDAMEMNEMGMDGMHMHLMKMKDMLMLIMMMMRMNMNGMOMACMPMNPMQMTQMRMRTMSMSRMTMLTMUMUSMVMDVMWMWIMXMEXMYMYSMZMOZNANAMNCNCLNENERNFNFKNGNGANINICNLNLDNONORNPNPLNRNRUNUNIUNZNZLOMOMNPAPANPEPERPFPYFPGPNGPHPHLPKPAKPLPOLPMSPMPNPCNPRPRIPSPSEPTPRTPWPLWPYPRYQAQATREREUROROURSSRBRURUSRWRWASASAUSBSLBSCSYCSDSDNSESWESGSGPSHSHNSISVNSJSJMSKSVKSLSLESMSMRSNSENSOSOMSRSURSTSTPSVSLVSYSYRSZSWZTCTCATDTCDTGTGOTHTHATJTJKTKTKLTLTLSTMTKMTNTUNTOTONTRTURTTTTOTVTUVTWTWNTZTZAUAUKRUGUGAUSUSAUYURYUZUZBVAVATVCVCTVEVENVGVGBVIVIRVNVNMVUVUTWFWLFWSWSMYEYEMYTMYTZAZAFZMZMBZWZWE";

    private static readonly Dictionary<string, string> _Alpha3 = Enumerable.Range(0, _CountryTable.Length / 5)
        .ToDictionary(i => _CountryTable.Substring(i * 5, 2), i => _CountryTable.Substring((i * 5) + 2, 3));

    /// <summary>
    /// Reasons for corrective invoices (ReasonCode and ReasonDescription)
    /// </summary>
    internal static readonly Dictionary<string, string> Reasons = new()
    {
        ["01"] = "Número de la factura",
        ["02"] = "Serie de la factura",
        ["03"] = "Fecha expedición",
        ["04"] = "Nombre y apellidos/Razón Social-Emisor",
        ["05"] = "Nombre y apellidos/Razón Social-Receptor",
        ["06"] = "Identificación fiscal Emisor/obligado",
        ["07"] = "Identificación fiscal Receptor",
        ["08"] = "Domicilio Emisor/Obligado",
        ["09"] = "Domicilio Receptor",
        ["10"] = "Detalle Operación",
        ["11"] = "Porcentaje impositivo a aplicar",
        ["12"] = "Cuota tributaria a aplicar",
        ["13"] = "Fecha/Periodo a aplicar",
        ["14"] = "Clase de factura",
        ["15"] = "Literales legales",
        ["16"] = "Base imponible",
        ["80"] = "Cálculo de cuotas repercutidas",
        ["81"] = "Cálculo de cuotas retenidas",
        ["82"] = "Base imponible modificada por devolución de envases / embalajes",
        ["83"] = "Base imponible modificada por descuentos y bonificaciones",
        ["84"] = "Base imponible modificada por resolución firme, judicial o administrativa",
        ["85"] = "Base imponible modificada cuotas repercutidas no satisfechas. Auto de declaración de concurso"
    };

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;
    private decimal _Sign;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Facturae)
        {
            throw new UnsupportedException($"The Facturae writer only writes format {ZUGFeRDFormats.Facturae}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        _Descriptor = descriptor;
        // a credit note is a corrective invoice with negative amounts
        _Sign = descriptor.Type == InvoiceType.CreditNote ? -1m : 1m;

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

            _Writer.WriteStartElement("fe", "Facturae", Namespace);
            _WriteFileHeader();
            _Writer.WriteStartElement("Parties");
            _WriteParty("SellerParty", descriptor.Seller, descriptor.SellerTaxRegistration, descriptor.SellerContact, false);
            _WriteParty("BuyerParty", descriptor.Buyer, descriptor.BuyerTaxRegistration, descriptor.BuyerContact, true);
            _Writer.WriteEndElement(); // !Parties
            _Writer.WriteStartElement("Invoices");
            _WriteInvoice();
            _Writer.WriteEndElement(); // !Invoices
            _Writer.WriteEndElement(); // !Facturae
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        string error = null;
        var corrected = descriptor.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));

        if (descriptor.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.Correction))
        {
            error = $"Facturae supports the invoice types {InvoiceType.Invoice}, {InvoiceType.CreditNote} and {InvoiceType.Correction}, not {descriptor.Type}.";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || (descriptor.InvoiceNo.Length > 20) || !descriptor.InvoiceDate.HasValue)
        {
            error = "The invoice number (InvoiceNumber, at most 20 characters) and the invoice date (IssueDate) are required.";
        }
        else if ((TaxID(descriptor.SellerTaxRegistration) == null) || (TaxID(descriptor.BuyerTaxRegistration) == null))
        {
            error = "Seller and buyer need a tax identifier, e.g. the Spanish NIF as VAT identifier (TaxIdentificationNumber).";
        }
        else if (!_HasAddress(descriptor.Seller) || !_HasAddress(descriptor.Buyer))
        {
            error = "Seller and buyer need a name, street, city and a country Facturae knows, and a Spanish address a five digit post code.";
        }
        else if (!descriptor.GrandTotalAmount.HasValue || !descriptor.TaxBasisAmount.HasValue)
        {
            error = "The invoice totals with and without VAT are required (InvoiceTotal, TotalGrossAmountBeforeTaxes).";
        }
        else if ((descriptor.Type != InvoiceType.Invoice) && ((corrected == null) || !corrected.IssueDateTime.HasValue || (corrected.ID.Length > 20)))
        {
            error = "A corrective invoice needs the number (at most 20 characters) and date of the invoice it corrects (Corrective), see AddInvoiceReferencedDocument().";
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
    /// Alpha-3 country code of Facturae, null for countries it does not know
    /// </summary>
    internal static string Alpha3(CountryCodes? country) => country.HasValue && _Alpha3.TryGetValue(country.Value.EnumToString(), out var code) ? code : null;


    /// <summary>
    /// Alpha-2 country code of a Facturae alpha-3 code, null if unknown
    /// </summary>
    internal static CountryCodes? Alpha2(string alpha3)
    {
        var code = _Alpha3.FirstOrDefault(p => p.Value == alpha3).Key;
        return code?.StringToNullableEnum<CountryCodes>();
    } // !Alpha2()


    /// <summary>
    /// The tax identifier of a party: VAT identifier, else fiscal number, else any other
    /// </summary>
    internal static string TaxID(IEnumerable<TaxRegistration> registrations)
    {
        var list = registrations.Where(t => !string.IsNullOrWhiteSpace(t.No)).ToList();
        var no = (list.Find(t => t.SchemeID == TaxRegistrationSchemeID.VA) ?? list.Find(t => t.SchemeID == TaxRegistrationSchemeID.FC) ?? list.FirstOrDefault())?.No;
        no = no?.Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();
        return (no?.Length is >= 3 and <= 30) ? no : null;
    } // !TaxID()


    private static bool _HasAddress(Party party)
    {
        if (string.IsNullOrWhiteSpace(party?.Name) || string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City) || (Alpha3(party.Country) == null))
        {
            return false;
        }
        return (party.Country != CountryCodes.ES) || _IsPostcode(party.Postcode);
    } // !_HasAddress()


    private static bool _IsPostcode(string postcode) => (postcode?.Trim().Length == 5) && postcode.Trim().All(c => c >= '0' && c <= '9');


    /// <summary>
    /// Residence of a party: R resident in Spain, U in another EU country, E outside the EU
    /// </summary>
    internal static string Residence(CountryCodes? country)
    {
        if (country == CountryCodes.ES)
        {
            return "R";
        }
        return country is CountryCodes.AT or CountryCodes.BE or CountryCodes.BG or CountryCodes.CY or CountryCodes.CZ or CountryCodes.DE or CountryCodes.DK
            or CountryCodes.EE or CountryCodes.FI or CountryCodes.FR or CountryCodes.GR or CountryCodes.HR or CountryCodes.HU or CountryCodes.IE or CountryCodes.IT
            or CountryCodes.LT or CountryCodes.LU or CountryCodes.LV or CountryCodes.MT or CountryCodes.NL or CountryCodes.PL or CountryCodes.PT or CountryCodes.RO
            or CountryCodes.SE or CountryCodes.SI or CountryCodes.SK ? "U" : "E";
    } // !Residence()


    private void _WriteFileHeader()
    {
        var total = _Amount(_Sign * _Descriptor.GrandTotalAmount.Value);
        var outstanding = _Amount(_Sign * _Outstanding());
        _Writer.WriteStartElement("FileHeader");
        _Writer.WriteElementString("SchemaVersion", "3.2.2");
        _Writer.WriteElementString("Modality", "I");
        _Writer.WriteElementString("InvoiceIssuerType", "EM");
        _Writer.WriteStartElement("Batch");
        _Writer.WriteElementString("BatchIdentifier", _Text(TaxID(_Descriptor.SellerTaxRegistration) + _Descriptor.InvoiceNo, 70));
        _Writer.WriteElementString("InvoicesCount", "1");
        _WriteAmount("TotalInvoicesAmount", total);
        _WriteAmount("TotalOutstandingAmount", outstanding);
        _WriteAmount("TotalExecutableAmount", outstanding);
        _Writer.WriteElementString("InvoiceCurrencyCode", _Descriptor.Currency.EnumToString());
        _Writer.WriteEndElement(); // !Batch
        _Writer.WriteEndElement(); // !FileHeader
    } // !_WriteFileHeader()


    private decimal _Outstanding() => _Descriptor.GrandTotalAmount.Value - (_Descriptor.TotalPrepaidAmount ?? 0m);


    private void _WriteAmount(string elementName, string amount)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("TotalAmount", amount);
        _Writer.WriteEndElement();
    } // !_WriteAmount()


    private void _WriteParty(string elementName, Party party, IEnumerable<TaxRegistration> registrations, Contact contact, bool isBuyer)
    {
        var residence = Residence(party.Country);
        var taxID = TaxID(registrations);
        if ((residence == "R") && taxID.StartsWith("ES", StringComparison.Ordinal) && (taxID.Length > 4))
        {
            // Spanish residents are identified by their NIF without country prefix
            taxID = taxID.Substring(2);
        }

        _Writer.WriteStartElement(elementName);
        _Writer.WriteStartElement("TaxIdentification");
        _Writer.WriteElementString("PersonTypeCode", "J");
        _Writer.WriteElementString("ResidenceTypeCode", residence);
        _Writer.WriteElementString("TaxIdentificationNumber", taxID);
        _Writer.WriteEndElement(); // !TaxIdentification

        var centres = isBuyer
            ? new[] { ("01", _Descriptor.BuyerAccountingOffice), ("02", _Descriptor.BuyerManagingBody), ("03", _Descriptor.BuyerProcessingUnit) }.Where(c => !string.IsNullOrWhiteSpace(c.Item2)).ToList()
            : [];
        if (centres.Count > 0)
        {
            // DIR3 codes of the public administration: accounting office, managing body and processing unit
            _Writer.WriteStartElement("AdministrativeCentres");
            foreach (var (role, code) in centres)
            {
                _Writer.WriteStartElement("AdministrativeCentre");
                _Writer.WriteElementString("CentreCode", _Text(code, 10));
                _Writer.WriteElementString("RoleTypeCode", role);
                _WriteAddress(party);
                _Writer.WriteEndElement(); // !AdministrativeCentre
            }
            _Writer.WriteEndElement(); // !AdministrativeCentres
        }

        _Writer.WriteStartElement("LegalEntity");
        _Writer.WriteElementString("CorporateName", _Text(party.Name, 80));
        _WriteAddress(party);
        _WriteContact(contact);
        _Writer.WriteEndElement(); // !LegalEntity
        _Writer.WriteEndElement(); // !SellerParty / BuyerParty
    } // !_WriteParty()


    private void _WriteAddress(Party party)
    {
        var province = !string.IsNullOrWhiteSpace(party.CountrySubdivisionName) ? party.CountrySubdivisionName : party.City;
        if (party.Country == CountryCodes.ES)
        {
            _Writer.WriteStartElement("AddressInSpain");
            _Writer.WriteElementString("Address", _Text(party.Street, 80));
            _Writer.WriteElementString("PostCode", party.Postcode.Trim());
            _Writer.WriteElementString("Town", _Text(party.City, 50));
            _Writer.WriteElementString("Province", _Text(province, 20));
            _Writer.WriteElementString("CountryCode", "ESP");
        }
        else
        {
            _Writer.WriteStartElement("OverseasAddress");
            _Writer.WriteElementString("Address", _Text(party.Street, 80));
            _Writer.WriteElementString("PostCodeAndTown", _Text($"{party.Postcode} {party.City}", 50));
            _Writer.WriteElementString("Province", _Text(province, 20));
            _Writer.WriteElementString("CountryCode", Alpha3(party.Country));
        }
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    private void _WriteContact(Contact contact)
    {
        var phone = _Text(contact?.PhoneNo, 15);
        var email = _Text(contact?.EmailAddress, 60);
        var name = _Text(contact?.Name, 40);
        if ((phone.Length == 0) && (email.Length == 0) && (name.Length == 0))
        {
            return;
        }
        _Writer.WriteStartElement("ContactDetails");
        _WriteOptional("Telephone", phone);
        _WriteOptional("ElectronicMail", email);
        _WriteOptional("ContactPersons", name);
        _Writer.WriteEndElement();
    } // !_WriteContact()


    private void _WriteOptional(string elementName, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(elementName, value);
        }
    } // !_WriteOptional()


    private void _WriteInvoice()
    {
        var d = _Descriptor;
        _Writer.WriteStartElement("Invoice");

        // header
        _Writer.WriteStartElement("InvoiceHeader");
        _Writer.WriteElementString("InvoiceNumber", d.InvoiceNo);
        _Writer.WriteElementString("InvoiceDocumentType", "FC");
        _Writer.WriteElementString("InvoiceClass", d.Type == InvoiceType.Invoice ? "OO" : "OR");
        if (d.Type != InvoiceType.Invoice)
        {
            _WriteCorrective(d.GetInvoiceReferencedDocuments().First(r => !string.IsNullOrWhiteSpace(r.ID)));
        }
        _Writer.WriteEndElement(); // !InvoiceHeader

        // issue data
        _Writer.WriteStartElement("InvoiceIssueData");
        _Writer.WriteElementString("IssueDate", _Date(d.InvoiceDate));
        if (d.ActualDeliveryDate.HasValue)
        {
            _Writer.WriteElementString("OperationDate", _Date(d.ActualDeliveryDate));
        }
        if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _WritePeriod("InvoicingPeriod", d.BillingPeriodStart, d.BillingPeriodEnd);
        }
        _Writer.WriteElementString("InvoiceCurrencyCode", d.Currency.EnumToString());
        var taxCurrency = d.TaxCurrency ?? d.Currency;
        if ((taxCurrency != d.Currency) && d.TaxExchangeRate.HasValue)
        {
            _Writer.WriteStartElement("ExchangeRateDetails");
            _Writer.WriteElementString("ExchangeRate", _Amount(d.TaxExchangeRate.Value));
            _Writer.WriteElementString("ExchangeRateDate", _Date(d.InvoiceDate));
            _Writer.WriteEndElement();
        }
        _Writer.WriteElementString("TaxCurrencyCode", taxCurrency.EnumToString());
        _Writer.WriteElementString("LanguageName", "es");
        _WriteOptional("ReceiverTransactionReference", _Text(d.OrderNo, 20));
        _WriteOptional("ReceiverContractReference", _Text(d.ContractReferencedDocument?.ID, 20));
        _Writer.WriteEndElement(); // !InvoiceIssueData

        // VAT
        _Writer.WriteStartElement("TaxesOutputs");
        foreach (var tax in d.Taxes)
        {
            _WriteTax(tax.Percent, _Sign * tax.BasisAmount, _Sign * tax.TaxAmount);
        }
        _Writer.WriteEndElement(); // !TaxesOutputs

        _WriteTotals();
        _WriteLines();
        _WritePayment();

        // legal texts for exemptions and other supplies without VAT
        var literals = d.Taxes.Where(t => (t.Percent == 0m) && !string.IsNullOrWhiteSpace(t.ExemptionReason)).Select(t => _Text(t.ExemptionReason, 250)).Distinct().ToList();
        if (literals.Count > 0)
        {
            _Writer.WriteStartElement("LegalLiterals");
            foreach (var literal in literals)
            {
                _Writer.WriteElementString("LegalReference", literal);
            }
            _Writer.WriteEndElement();
        }

        var notes = string.Join("\n", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
        if (notes.Length > 0)
        {
            _Writer.WriteStartElement("AdditionalData");
            _Writer.WriteElementString("InvoiceAdditionalInformation", _Text(notes, 2500, true));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !Invoice
    } // !_WriteInvoice()


    private void _WriteCorrective(InvoiceReferencedDocument corrected)
    {
        var date = corrected.IssueDateTime.Value;
        var reason = _Descriptor.CreditNoteReasonCode?.Trim();
        if ((reason == null) || !Reasons.ContainsKey(reason))
        {
            // a credit note usually changes the taxable base, a correction the details of the supply
            reason = _Descriptor.Type == InvoiceType.CreditNote ? "16" : "10";
        }
        _Writer.WriteStartElement("Corrective");
        _Writer.WriteElementString("InvoiceNumber", corrected.ID);
        _Writer.WriteElementString("ReasonCode", reason);
        _Writer.WriteElementString("ReasonDescription", Reasons[reason]);
        // the tax period of the corrected invoice: the billing period, else the month of the corrected invoice
        var start = _Descriptor.BillingPeriodStart ?? new DateTime(date.Year, date.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var end = _Descriptor.BillingPeriodEnd ?? start.AddMonths(1).AddDays(-1);
        _WritePeriod("TaxPeriod", start, end);
        // credit notes list the differences (02), corrections replace the corrected invoice completely (01)
        var method = _Descriptor.Type == InvoiceType.CreditNote ? "02" : "01";
        _Writer.WriteElementString("CorrectionMethod", method);
        _Writer.WriteElementString("CorrectionMethodDescription", method == "02" ? "Rectificación por diferencias" : "Rectificación íntegra");
        _Writer.WriteElementString("InvoiceIssueDate", _Date(date));
        _Writer.WriteEndElement(); // !Corrective
    } // !_WriteCorrective()


    private void _WritePeriod(string elementName, DateTime? start, DateTime? end)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("StartDate", _Date(start));
        _Writer.WriteElementString("EndDate", _Date(end));
        _Writer.WriteEndElement();
    } // !_WritePeriod()


    private void _WriteTax(decimal percent, decimal basis, decimal? amount)
    {
        _Writer.WriteStartElement("Tax");
        _Writer.WriteElementString("TaxTypeCode", "01"); // VAT
        _Writer.WriteElementString("TaxRate", _Amount(percent));
        _WriteAmount("TaxableBase", _Amount(basis));
        if (amount.HasValue)
        {
            _WriteAmount("TaxAmount", _Amount(amount.Value));
        }
        _Writer.WriteEndElement(); // !Tax
    } // !_WriteTax()


    private void _WriteTotals()
    {
        var d = _Descriptor;
        var allowances = d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().ToList();
        var charges = d.GetTradeCharges().Cast<AbstractTradeAllowanceCharge>().ToList();
        var lineTotal = d.LineTotalAmount ?? _Lines().Sum(_LineTotal);

        _Writer.WriteStartElement("InvoiceTotals");
        _Writer.WriteElementString("TotalGrossAmount", _Amount(_Sign * lineTotal));
        _WriteAllowanceCharges("GeneralDiscounts", "Discount", allowances);
        _WriteAllowanceCharges("GeneralSurcharges", "Charge", charges);
        if (allowances.Count > 0)
        {
            _Writer.WriteElementString("TotalGeneralDiscounts", _Amount(_Sign * allowances.Sum(a => a.ActualAmount)));
        }
        if (charges.Count > 0)
        {
            _Writer.WriteElementString("TotalGeneralSurcharges", _Amount(_Sign * charges.Sum(c => c.ActualAmount)));
        }
        _Writer.WriteElementString("TotalGrossAmountBeforeTaxes", _Amount(_Sign * d.TaxBasisAmount.Value));
        _Writer.WriteElementString("TotalTaxOutputs", _Amount(_Sign * (d.TaxTotalAmount ?? d.Taxes.Sum(t => t.TaxAmount))));
        _Writer.WriteElementString("TotalTaxesWithheld", "0.00");
        _Writer.WriteElementString("InvoiceTotal", _Amount(_Sign * d.GrandTotalAmount.Value));
        _Writer.WriteElementString("TotalOutstandingAmount", _Amount(_Sign * _Outstanding()));
        if ((d.TotalPrepaidAmount ?? 0m) != 0m)
        {
            _Writer.WriteElementString("TotalPaymentsOnAccount", _Amount(_Sign * d.TotalPrepaidAmount.Value));
        }
        _Writer.WriteElementString("TotalExecutableAmount", _Amount(_Sign * _Outstanding()));
        _Writer.WriteEndElement(); // !InvoiceTotals
    } // !_WriteTotals()


    private void _WriteAllowanceCharges(string groupName, string elementName, List<AbstractTradeAllowanceCharge> list)
    {
        if (list.Count == 0)
        {
            return;
        }
        _Writer.WriteStartElement(groupName);
        foreach (var item in list)
        {
            _Writer.WriteStartElement(elementName);
            _Writer.WriteElementString(elementName + "Reason", _Text(!string.IsNullOrWhiteSpace(item.Reason) ? item.Reason : (item.ChargeIndicator ? "Recargo" : "Descuento"), 2500));
            if (item.ChargePercentage.HasValue)
            {
                _Writer.WriteElementString(elementName + "Rate", _Amount(item.ChargePercentage.Value));
            }
            _Writer.WriteElementString(elementName + "Amount", _Amount(_Sign * item.ActualAmount));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement();
    } // !_WriteAllowanceCharges()


    private IEnumerable<TradeLineItem> _Lines() => _Descriptor.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null);


    private static decimal _LineTotal(TradeLineItem line) => line.LineTotalAmount ?? (line.BilledQuantity * line.NetUnitPrice);


    private void _WriteLines()
    {
        _Writer.WriteStartElement("Items");
        foreach (var line in _Lines())
        {
            var lineAllowances = line.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).ToList();
            var lineCharges = line.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).ToList();
            var gross = _Sign * _LineTotal(line);
            // the total cost is the line total before line allowances and charges
            var cost = gross + (_Sign * lineAllowances.Sum(a => a.ActualAmount)) - (_Sign * lineCharges.Sum(c => c.ActualAmount));

            _Writer.WriteStartElement("InvoiceLine");
            _WriteOptional("ReceiverTransactionReference", _Text(line.BuyerOrderReferencedDocument?.ID, 20));
            _Writer.WriteElementString("ItemDescription", _Text(!string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description, 2500));
            _Writer.WriteElementString("Quantity", _Amount(_Sign * line.BilledQuantity));
            var unit = UnitOfMeasure(line.UnitCode);
            if (unit != null)
            {
                _Writer.WriteElementString("UnitOfMeasure", unit);
            }
            _Writer.WriteElementString("UnitPriceWithoutTax", _Amount(line.NetUnitPrice));
            _Writer.WriteElementString("TotalCost", _Amount(cost));
            _WriteAllowanceCharges("DiscountsAndRebates", "Discount", lineAllowances);
            _WriteAllowanceCharges("Charges", "Charge", lineCharges);
            _Writer.WriteElementString("GrossAmount", _Amount(gross));
            _Writer.WriteStartElement("TaxesOutputs");
            _WriteTax(line.TaxPercent, gross, Math.Round(gross * line.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero));
            _Writer.WriteEndElement(); // !TaxesOutputs
            if (line.BillingPeriodStart.HasValue && line.BillingPeriodEnd.HasValue)
            {
                _WritePeriod("LineItemPeriod", line.BillingPeriodStart, line.BillingPeriodEnd);
            }
            if (!string.IsNullOrWhiteSpace(line.Name) && !string.IsNullOrWhiteSpace(line.Description) && (line.Description != line.Name))
            {
                _Writer.WriteElementString("AdditionalLineItemInformation", _Text(line.Description, 2500, true));
            }
            if (line.TaxPercent == 0m)
            {
                var (code, reason) = _SpecialTaxableEvent(line);
                _Writer.WriteStartElement("SpecialTaxableEvent");
                _Writer.WriteElementString("SpecialTaxableEventCode", code);
                _Writer.WriteElementString("SpecialTaxableEventReason", _Text(reason, 2500));
                _Writer.WriteEndElement();
            }
            _WriteOptional("ArticleCode", _Text(line.SellerAssignedID, 20));
            _Writer.WriteEndElement(); // !InvoiceLine
        }
        _Writer.WriteEndElement(); // !Items
    } // !_WriteLines()


    /// <summary>
    /// The special taxable event of a line without VAT: 01 exempt, 02 not subject to Spanish VAT (outside the scope, reverse charge)
    /// </summary>
    private (string Code, string Reason) _SpecialTaxableEvent(TradeLineItem line)
    {
        var category = line.TaxCategoryCode ?? TaxCategoryCodes.Z;
        var tax = _Descriptor.Taxes.FirstOrDefault(t => (t.CategoryCode == category) && (t.Percent == 0m));
        var reason = !string.IsNullOrWhiteSpace(line.TaxExemptionReason) ? line.TaxExemptionReason : tax?.ExemptionReason;
        var hasReason = !string.IsNullOrWhiteSpace(reason);
        return category switch
        {
            TaxCategoryCodes.AE => ("02", hasReason ? reason : ReverseChargeText),
            TaxCategoryCodes.O => ("02", hasReason ? reason : "No sujeto a IVA"),
            TaxCategoryCodes.K => ("01", hasReason ? reason : "Entrega intracomunitaria exenta (art. 25 Ley 37/1992)"),
            TaxCategoryCodes.G => ("01", hasReason ? reason : "Exportación exenta (art. 21 Ley 37/1992)"),
            _ => ("01", hasReason ? reason : "Exento de IVA")
        };
    } // !_SpecialTaxableEvent()


    /// <summary>
    /// Facturae unit of measure of a UN/ECE unit, null for units Facturae does not know
    /// </summary>
    internal static string UnitOfMeasure(QuantityCodes? unit) => unit switch
    {
        QuantityCodes.C62 or QuantityCodes.H87 or QuantityCodes.EA or QuantityCodes.XPP => "01",
        QuantityCodes.HUR => "02",
        QuantityCodes.KGM => "03",
        QuantityCodes.LTR => "04",
        QuantityCodes.XBX => "06",
        QuantityCodes.CLT => "15",
        QuantityCodes.CMT => "16",
        QuantityCodes.DZN => "18",
        QuantityCodes.GRM => "21",
        QuantityCodes.KMT => "22",
        QuantityCodes.MTR => "25",
        QuantityCodes.MMT => "26",
        QuantityCodes.XPK => "28",
        QuantityCodes.MTQ => "33",
        QuantityCodes.SEC => "34",
        QuantityCodes.WTT => "35",
        QuantityCodes.KWH => "36",
        _ => null
    };


    private void _WritePayment()
    {
        var d = _Descriptor;
        var terms = d.GetTradePaymentTerms().Where(t => t.DueDate.HasValue).ToList();
        if (terms.Count == 0)
        {
            return;
        }
        var means = PaymentMeans(d.PaymentMeans?.TypeCode);
        var account = d.CreditorBankAccounts.Find(a => !string.IsNullOrWhiteSpace(a.IBAN));
        var debitAccount = d.DebitorBankAccounts.Find(a => !string.IsNullOrWhiteSpace(a.IBAN));
        var due = d.DuePayableAmount ?? _Outstanding();

        _Writer.WriteStartElement("PaymentDetails");
        foreach (var term in terms)
        {
            var amount = (terms.Count > 1) ? (term.ActualAmount ?? (term.Percentage.HasValue ? due * term.Percentage.Value / 100m : due / terms.Count)) : due;
            _Writer.WriteStartElement("Installment");
            _Writer.WriteElementString("InstallmentDueDate", _Date(term.DueDate));
            _Writer.WriteElementString("InstallmentAmount", _formatDecimal(_Sign * amount, 2));
            _Writer.WriteElementString("PaymentMeans", means);
            if ((means == "04") && (account != null))
            {
                _WriteAccount("AccountToBeCredited", account);
            }
            _WriteOptional("PaymentReconciliationReference", _Text(d.PaymentReference, 60));
            if ((means == "02") && (debitAccount != null))
            {
                _WriteAccount("AccountToBeDebited", debitAccount);
            }
            _Writer.WriteEndElement(); // !Installment
        }
        _Writer.WriteEndElement(); // !PaymentDetails
    } // !_WritePayment()


    private void _WriteAccount(string elementName, BankAccount account)
    {
        _Writer.WriteStartElement(elementName);
        _Writer.WriteElementString("IBAN", account.IBAN.Replace(" ", string.Empty));
        var bic = account.BIC?.Trim().ToUpperInvariant();
        if (bic?.Length is 8 or 11)
        {
            // Facturae wants the eleven character BIC, XXX for the head office
            _Writer.WriteElementString("BIC", bic.Length == 8 ? bic + "XXX" : bic);
        }
        _Writer.WriteEndElement();
    } // !_WriteAccount()


    /// <summary>
    /// Facturae payment means of an UNTDID 4461 payment means
    /// </summary>
    internal static string PaymentMeans(PaymentMeansTypeCodes? means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "01",
        PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit => "02",
        PaymentMeansTypeCodes.Cheque => "11",
        PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => "19",
        null or PaymentMeansTypeCodes.MutuallyDefined => "13",
        _ => "04"
    };


    /// <summary>
    /// Text in one line (or several, if allowed), at most maxLength characters
    /// </summary>
    private static string _Text(string value, int maxLength, bool multiLine = false)
    {
        var text = value?.Trim() ?? string.Empty;
        if (!multiLine)
        {
            text = string.Join(" ", text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        }
        return text.Length > maxLength ? text.Substring(0, maxLength) : text;
    } // !_Text()


    private static string _Date(DateTime? date) => date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);


    /// <summary>
    /// Amount with two to eight decimals (DoubleUpToEightDecimalType)
    /// </summary>
    private static string _Amount(decimal value) => Math.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.00######", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorFacturaeWriter
