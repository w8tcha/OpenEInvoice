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
/// Writes the declaration of a service (DPS, version 1.02 of NT 009) of the national standard of the Brazilian electronic service invoice (NFS-e Nacional),
/// from which the Sefin Nacional generates the NFS-e; without the signature
/// </summary>
internal class InvoiceDescriptorNfseWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Ns = "http://www.sped.fazenda.gov.br/nfse";
#pragma warning restore S5332

    private static readonly Regex _Digits = new("[^0-9]", RegexOptions.None, TimeSpan.FromSeconds(1));
    private XmlWriter _Writer;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Nfse)
        {
            throw new UnsupportedException($"The NFS-e writer only writes format {ZUGFeRDFormats.Nfse}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var items = _Items(d);
        var (series, no) = Number(d.InvoiceNo).Value;
        var sellerID = InvoiceDescriptorNfeWriter.PartyID(d.Seller, d.SellerTaxRegistration);
        var regime = Regime(d.SellerTaxRegime);
        var gross = items.Sum(l => _Round(l.NetUnitPrice / (l.NetQuantity is > 0m ? l.NetQuantity.Value : 1m) * l.BilledQuantity));
        var discount = items.Sum(l => l.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount)) + d.GetTradeAllowances().Sum(a => a.ActualAmount);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineHandling = NewLineHandling.None, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("DPS", Ns);
            _Writer.WriteAttributeString("versao", "1.02");
            _Writer.WriteStartElement("infDPS", Ns);
            _Writer.WriteAttributeString("Id", Id(d.Seller.CityCode.Trim(), sellerID, series, no));
            _Element("tpAmb", d.TestEnvironment ? "2" : "1");
            _Element("dhEmi", _DateTime(d.InvoiceDate.Value));
            _Element("verAplic", "OpenEInvoice");
            _Element("serie", series);
            _Element("nDPS", no);
            _Element("dCompet", _Competence(d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            _Element("tpEmit", "1");
            _Element("finNFSe", "0");
            _Element("cLocEmi", d.Seller.CityCode.Trim());

            // the name and address of the provider come from the national register when the provider issues the DPS
            _Writer.WriteStartElement("prest", Ns);
            _Element(sellerID.Length == 14 ? "CNPJ" : "CPF", sellerID);
            _Element("IM", MunicipalRegistration(d.SellerTaxRegistration));
            _Element("fone", _Phone(d.SellerContact?.PhoneNo));
            _Element("email", _Cut(d.SellerContact?.EmailAddress, 80));
            _Writer.WriteStartElement("regTrib", Ns);
            _Element("opSimpNac", regime.Option);
            _Element("regApTribSN", regime.Assessment);
            _Element("regEspTrib", "0");
            _Writer.WriteEndElement(); // !regTrib
            _Writer.WriteEndElement(); // !prest

            var buyerID = InvoiceDescriptorNfeWriter.PartyID(d.Buyer, d.BuyerTaxRegistration);
            if (buyerID != null)
            {
                _Writer.WriteStartElement("toma", Ns);
                _Element(buyerID.Length == 14 ? "CNPJ" : "CPF", buyerID);
                _Element("IM", MunicipalRegistration(d.BuyerTaxRegistration));
                _Element("xNome", _Cut(d.Buyer.Name, 300));
                if (_HasAddress(d.Buyer))
                {
                    var (street, number) = InvoiceDescriptorNfeWriter.SplitStreet(d.Buyer.Street);
                    _Writer.WriteStartElement("end", Ns);
                    _Writer.WriteStartElement("endNac", Ns);
                    _Element("cMun", d.Buyer.CityCode.Trim());
                    _Element("CEP", _Digits.Replace(d.Buyer.Postcode, string.Empty));
                    _Writer.WriteEndElement(); // !endNac
                    _Element("xLgr", _Cut(street, 255));
                    _Element("nro", _Cut(number, 60));
                    _Element("xBairro", _Cut(d.Buyer.AddressLine3 ?? d.Buyer.Street2, 60));
                    _Writer.WriteEndElement(); // !end
                }
                _Element("fone", _Phone(d.BuyerContact?.PhoneNo));
                _Element("email", _Cut(d.BuyerContact?.EmailAddress, 80));
                _Writer.WriteEndElement(); // !toma
            }
            _Element("indDest", "0");

            _Writer.WriteStartElement("serv", Ns);
            _Writer.WriteStartElement("locPrest", Ns);
            _Element("cLocPrestacao", _ServicePlace(d));
            _Writer.WriteEndElement(); // !locPrest
            _Writer.WriteStartElement("cServ", Ns);
            _Element("cTribNac", ServiceCode(items, 6));
            _Element("cNBS", ServiceCode(items, 9));
            _Element("xDescServ", _Cut(Description(items), 2000));
            _Writer.WriteEndElement(); // !cServ
            var notes = string.Join(" ", d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
            if (!string.IsNullOrWhiteSpace(d.OrderNo) || !string.IsNullOrEmpty(notes))
            {
                _Writer.WriteStartElement("infoCompl", Ns);
                _Element("xPed", _Cut(d.OrderNo, 60));
                _Element("xInfComp", _Cut(notes, 2000));
                _Writer.WriteEndElement(); // !infoCompl
            }
            _Writer.WriteEndElement(); // !serv

            _Writer.WriteStartElement("valores", Ns);
            _Writer.WriteStartElement("vServPrest", Ns);
            _Element("vServ", _Amount(gross));
            _Writer.WriteEndElement(); // !vServPrest
            if (discount != 0m)
            {
                _Writer.WriteStartElement("vDescCondIncond", Ns);
                _Element("vDescIncond", _Amount(discount));
                _Writer.WriteEndElement(); // !vDescCondIncond
            }
            _Writer.WriteStartElement("trib", Ns);
            _Writer.WriteStartElement("tribMun", Ns);
            _Element("tribISSQN", items.All(l => l.TaxCategoryCode == TaxCategoryCodes.O) ? "4" : "1");
            _Element("tpRetISSQN", "1");
            _Writer.WriteEndElement(); // !tribMun
            _Writer.WriteStartElement("totTrib", Ns);
            if (regime.Option == "3")
            {
                _Element("pTotTribSN", _Amount(items.Max(l => l.TaxPercent)));
            }
            else
            {
                _Element("indTotTrib", "0");
            }
            _Writer.WriteEndElement(); // !totTrib
            _Writer.WriteEndElement(); // !trib
            _Writer.WriteEndElement(); // !valores

            _Writer.WriteEndElement(); // !infDPS
            _Writer.WriteEndElement(); // !DPS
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
        if (d.Type != InvoiceType.Invoice)
        {
            return $"The NFS-e writer writes invoices only, not {d.Type}: an NFS-e is cancelled or replaced by events of the Sefin Nacional.";
        }
        if (!d.InvoiceDate.HasValue)
        {
            return "A DPS needs its date.";
        }
        if (Number(d.InvoiceNo) == null)
        {
            return "The invoice number is the number of the DPS (up to 15 digits), optionally preceded by its series: 900-31.";
        }
        if (InvoiceDescriptorNfeWriter.PartyID(d.Seller, d.SellerTaxRegistration) == null)
        {
            return "The provider needs a CNPJ (14 digits) or CPF (11 digits) as legal organization id or tax registration (FC).";
        }
        if (!Regex.IsMatch(d.Seller.CityCode?.Trim() ?? string.Empty, "^[0-9]{7}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return "The provider needs the IBGE code of its municipality (Seller.CityCode, seven digits), which issues the NFS-e.";
        }
        if (_Competence(d) > d.InvoiceDate.Value.Date)
        {
            return "The date of the service (ActualDeliveryDate) must not be after the invoice date.";
        }
        if ((d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.BR))
        {
            return "Exports of services (foreign takers) are not supported.";
        }

        var items = _Items(d);
        if (items.Count == 0)
        {
            return "An NFS-e needs at least one line.";
        }
        if (items.Any(l => l.BilledQuantity <= 0m || l.NetUnitPrice < 0m || string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs a name, a positive quantity and a price.";
        }
        if (ServiceCode(items, 6) == null)
        {
            return "The service needs its national tax code (código de tributação nacional, six digits, e.g. 010101) as product classification of the lines.";
        }
        if (items.Select(l => _Code(l, 6)).Where(c => c != null).Distinct().Count() > 1)
        {
            return "An NFS-e describes one service: all lines need the same national tax code.";
        }
        if (!(items.All(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S) == TaxCategoryCodes.S) || items.All(l => l.TaxCategoryCode == TaxCategoryCodes.O)))
        {
            return "The ISSQN of all lines is category S (taxable, with the rate of the municipality) or all lines are O (not subject to ISSQN).";
        }
        if (items.Any(l => l.SpecifiedTradeAllowanceCharges.Any(c => c.ChargeIndicator)) || d.GetTradeCharges().Any())
        {
            return "Charges are not supported: add them as lines.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// Series (default 1) and number of the DPS: 900-31
    /// </summary>
    internal static (string Series, string No)? Number(string invoiceNo)
    {
        var match = Regex.Match(invoiceNo?.Trim() ?? string.Empty, "^(?:([0-9]{1,5})[-/ ])?([0-9]{1,15})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            return null;
        }
        var series = match.Groups[1].Success ? match.Groups[1].Value : "1";
        var no = match.Groups[2].Value.TrimStart('0');
        if ((no.Length == 0) || (series.Length == 0) || !Regex.IsMatch(series, "^([0-9]{1,4}|[0-8][0-9]{4})$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return null;
        }
        return (series, no);
    } // !Number()


    /// <summary>
    /// The identifier of the DPS: DPS, municipality, type of registration (1 CPF, 2 CNPJ), CNPJ or CPF (14 positions), series (5) and number (15)
    /// </summary>
    internal static string Id(string municipality, string partyID, string series, string no) => "DPS" + municipality + (partyID.Length == 14 ? "2" : "1")
        + partyID.PadLeft(14, '0') + series.PadLeft(5, '0') + no.PadLeft(15, '0');


    /// <summary>
    /// The situation in the Simples Nacional from the tax regime (CRT of the NF-e): 4 MEI, 1 ME/EPP with ISSQN in the Simples Nacional,
    /// 2 ME/EPP with ISSQN outside, else not opting
    /// </summary>
    internal static (string Option, string Assessment) Regime(string regime) => regime?.Trim() switch
    {
        "4" => ("2", null),
        "1" => ("3", "1"),
        "2" => ("3", "2"),
        _ => ("1", null)
    };


    /// <summary>
    /// The municipal registration (inscrição municipal): the tax registration VA of a party
    /// </summary>
    internal static string MunicipalRegistration(IEnumerable<TaxRegistration> registrations) => _Cut((registrations ?? [])
        .FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA && !string.IsNullOrWhiteSpace(r.No))?.No, 15);


    /// <summary>
    /// The national tax code (6 digits) or NBS code (9 digits) of the service from the product classifications of the lines
    /// </summary>
    internal static string ServiceCode(IEnumerable<TradeLineItem> items, int length) => items.Select(l => _Code(l, length)).FirstOrDefault(c => c != null);


    private static string _Code(TradeLineItem item, int length) => item.GetDesignatedProductClassifications()
        .Select(c => _Digits.Replace(c.ClassCode ?? string.Empty, string.Empty)).FirstOrDefault(c => c.Length == length);


    /// <summary>
    /// The description of the service: the line, or one line per invoice line with its quantity
    /// </summary>
    internal static string Description(List<TradeLineItem> items)
    {
        if ((items.Count == 1) && (items[0].BilledQuantity == 1m))
        {
            var item = items[0];
            return string.IsNullOrWhiteSpace(item.Description) ? item.Name.Trim() : item.Name.Trim() + " - " + item.Description.Trim();
        }
        return string.Join("\n", items.Select(l => l.BilledQuantity.ToString("0.####", CultureInfo.InvariantCulture) + " x " + l.Name.Trim()));
    } // !Description()


    private static List<TradeLineItem> _Items(InvoiceDescriptor d) =>
    [
        .. d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null)
    ];


    private static DateTime _Competence(InvoiceDescriptor d) => (d.ActualDeliveryDate ?? d.InvoiceDate.Value).Date;


    private static string _ServicePlace(InvoiceDescriptor d) => Regex.IsMatch(d.ShipTo?.CityCode?.Trim() ?? string.Empty, "^[0-9]{7}$", RegexOptions.None, TimeSpan.FromSeconds(1))
        ? d.ShipTo.CityCode.Trim() : d.Seller.CityCode.Trim();


    private static bool _HasAddress(Party party) => Regex.IsMatch(party.CityCode?.Trim() ?? string.Empty, "^[0-9]{7}$", RegexOptions.None, TimeSpan.FromSeconds(1))
        && (_Digits.Replace(party.Postcode ?? string.Empty, string.Empty).Length == 8) && !string.IsNullOrWhiteSpace(party.Street)
        && !string.IsNullOrWhiteSpace(party.AddressLine3 ?? party.Street2);


    private static string _Phone(string phone)
    {
        var digits = _Digits.Replace(phone ?? string.Empty, string.Empty);
        return (digits.Length >= 6) && (digits.Length <= 20) ? digits : null;
    } // !_Phone()


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string _DateTime(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "-03:00";
} // !InvoiceDescriptorNfseWriter
