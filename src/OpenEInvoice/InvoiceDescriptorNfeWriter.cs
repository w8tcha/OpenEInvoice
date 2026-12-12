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
/// Writes the Brazilian electronic invoice NF-e 4.00 (Nota Fiscal Eletrônica, model 55) and the consumer invoice NFC-e (model 65) before signing and authorisation
/// </summary>
internal class InvoiceDescriptorNfeWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifier, not a URL
    internal const string Namespace = "http://www.portalfiscal.inf.br/nfe";
#pragma warning restore S5332

    /// <summary>
    /// IBGE codes of the Brazilian states
    /// </summary>
    internal static readonly Dictionary<string, string> States = new()
    {
        ["RO"] = "11", ["AC"] = "12", ["AM"] = "13", ["RR"] = "14", ["PA"] = "15", ["AP"] = "16", ["TO"] = "17", ["MA"] = "21", ["PI"] = "22",
        ["CE"] = "23", ["RN"] = "24", ["PB"] = "25", ["PE"] = "26", ["AL"] = "27", ["SE"] = "28", ["BA"] = "29", ["MG"] = "31", ["ES"] = "32",
        ["RJ"] = "33", ["SP"] = "35", ["PR"] = "41", ["SC"] = "42", ["RS"] = "43", ["MS"] = "50", ["MT"] = "51", ["GO"] = "52", ["DF"] = "53"
    };

    /// <summary>
    /// Commercial units of NF-e (uCom) of UN/ECE Recommendation 20 codes
    /// </summary>
    internal static readonly Dictionary<QuantityCodes, string> Units = new()
    {
        [QuantityCodes.H87] = "UN", [QuantityCodes.C62] = "UN", [QuantityCodes.EA] = "UN", [QuantityCodes.XPP] = "UN", [QuantityCodes.KGM] = "KG",
        [QuantityCodes.GRM] = "G", [QuantityCodes.LTR] = "L", [QuantityCodes.MTR] = "M", [QuantityCodes.MTK] = "M2", [QuantityCodes.MTQ] = "M3",
        [QuantityCodes.HUR] = "H", [QuantityCodes.DAY] = "DIA", [QuantityCodes.MON] = "MES", [QuantityCodes.TNE] = "TON", [QuantityCodes.SET] = "JG",
        [QuantityCodes.PR] = "PAR", [QuantityCodes.E48] = "SERV"
    };

    private static readonly Regex _Digits = new("[^0-9]", RegexOptions.None, TimeSpan.FromSeconds(1));
    private XmlWriter _Writer;
    private readonly bool _Consumer;


    /// <param name="consumer">true for the consumer invoice NFC-e (model 65), false for NF-e (model 55)</param>
    public InvoiceDescriptorNfeWriter(bool consumer = false)
    {
        _Consumer = consumer;
    } // !InvoiceDescriptorNfeWriter()


    /// <summary>
    /// One NF-e item (det) with its amounts
    /// </summary>
    internal sealed class Item
    {
        public TradeLineItem Line;
        public string Code;
        public string Name;
        public decimal Quantity;
        public decimal UnitPrice;
        public decimal Gross;       // vProd
        public decimal Discount;    // vDesc
        public decimal Other;       // vOutro: document level charges
        public decimal Base => Gross - Discount + Other;
        public TaxCategoryCodes Category;
        public decimal Percent;
        public decimal Icms;
        public decimal Ipi;
        public decimal Pis;
        public decimal Cofins;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != (_Consumer ? ZUGFeRDFormats.Nfce : ZUGFeRDFormats.Nfe))
        {
            throw new UnsupportedException($"This writer only writes format {(_Consumer ? ZUGFeRDFormats.Nfce : ZUGFeRDFormats.Nfe)}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var items = Items(d);
        var number = Number(d.InvoiceNo).Value;
        var sellerID = PartyID(d.Seller, d.SellerTaxRegistration);
        var buyerID = PartyID(d.Buyer, d.BuyerTaxRegistration);
        var foreign = (d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.BR);
        var model = _Consumer ? "65" : "55";
        var sellerState = d.Seller.CountrySubdivisionName.Trim().ToUpperInvariant();
        var destination = _Consumer ? "1" : foreign ? "3" : (string.Equals(d.Buyer.CountrySubdivisionName?.Trim(), sellerState, StringComparison.OrdinalIgnoreCase) ? "1" : "2");
        var isReturn = d.Type == InvoiceType.CreditNote;
        var finalConsumer = _Consumer || foreign || string.IsNullOrEmpty(StateRegistration(d.BuyerTaxRegistration));
        var simples = SimplesNacional(d);
        var key = AccessKey(d, sellerID, number.Series, number.No, model);
        var vProd = items.Sum(i => i.Gross);
        var vDesc = items.Sum(i => i.Discount);
        var vOutro = items.Sum(i => i.Other);
        var vIpi = items.Sum(i => i.Ipi);
        var vNF = vProd - vDesc + vOutro + vIpi;
        var dueDates = d.GetTradePaymentTerms().Where(t => t.DueDate?.Date > d.InvoiceDate?.Date).Select(t => t.DueDate.Value.Date).Distinct().OrderBy(t => t).ToList();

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

            _Writer.WriteStartElement("NFe", Namespace);
            _Writer.WriteStartElement("infNFe", Namespace);
            _Writer.WriteAttributeString("versao", "4.00");
            _Writer.WriteAttributeString("Id", "NFe" + key);

            _Writer.WriteStartElement("ide", Namespace);
            _Element("cUF", States[sellerState]);
            _Element("cNF", key.Substring(35, 8));
            _Element("natOp", isReturn ? "Devolucao de venda" : (d.Type == InvoiceType.DebitNote ? "Complemento de valor" : "Venda"));
            _Element("mod", model);
            _Element("serie", number.Series);
            _Element("nNF", number.No);
            _Element("dhEmi", _DateTime(d));
            _Element("tpNF", isReturn ? "0" : "1");
            _Element("idDest", destination);
            _Element("cMunFG", d.Seller.CityCode.Trim());
            _Element("tpImp", _Consumer ? "4" : "1");
            _Element("tpEmis", "1");
            _Element("cDV", key.Substring(43, 1));
            _Element("tpAmb", d.TestEnvironment ? "2" : "1");
            _Element("finNFe", isReturn ? "4" : (d.Type == InvoiceType.DebitNote ? "2" : "1"));
            _Element("indFinal", finalConsumer ? "1" : "0");
            _Element("indPres", _Consumer ? "1" : "9");
            _Element("indIntermed", "0");
            _Element("procEmi", "0");
            _Element("verProc", "OpenEInvoice");
            foreach (var reference in d.GetInvoiceReferencedDocuments().Select(r => _Digits.Replace(r.ID ?? string.Empty, string.Empty)).Where(r => r.Length == 44))
            {
                _Writer.WriteStartElement("NFref", Namespace);
                _Element("refNFe", reference);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !ide

            _Writer.WriteStartElement("emit", Namespace);
            _Element(sellerID.Length == 14 ? "CNPJ" : "CPF", sellerID);
            _Element("xNome", _Text(d.Seller.Name, 60));
            _WriteAddress("enderEmit", d.Seller, false);
            _Element("IE", StateRegistration(d.SellerTaxRegistration) ?? "ISENTO");
            _Element("CRT", simples ? (d.SellerTaxRegime.Trim() == "4" ? "4" : "1") : "3");
            _Writer.WriteEndElement(); // !emit

            // NFC-e: the consumer is optional and identified only by CPF, CNPJ or a foreign id
            if (!_Consumer || ((d.Buyer != null) && (foreign ? ForeignID(d) != null : buyerID != null)))
            {
                _WriteBuyer(d, foreign, buyerID);
            }

            var no = 0;
            foreach (var item in items)
            {
                no++;
                _WriteItem(no, item, destination, isReturn, simples, d.TestEnvironment);
            }

            _Writer.WriteStartElement("total", Namespace);
            _Writer.WriteStartElement("ICMSTot", Namespace);
            _Amount("vBC", items.Where(i => i.Icms != 0m).Sum(i => i.Base));
            _Amount("vICMS", items.Sum(i => i.Icms));
            foreach (var zero in new[] { "vICMSDeson", "vFCP", "vBCST", "vST", "vFCPST", "vFCPSTRet" })
            {
                _Amount(zero, 0m);
            }
            _Amount("vProd", vProd);
            _Amount("vFrete", 0m);
            _Amount("vSeg", 0m);
            _Amount("vDesc", vDesc);
            _Amount("vII", 0m);
            _Amount("vIPI", vIpi);
            _Amount("vIPIDevol", 0m);
            _Amount("vPIS", items.Sum(i => i.Pis));
            _Amount("vCOFINS", items.Sum(i => i.Cofins));
            _Amount("vOutro", vOutro);
            _Amount("vNF", vNF);
            _Writer.WriteEndElement(); // !ICMSTot
            _Writer.WriteEndElement(); // !total

            _Writer.WriteStartElement("transp", Namespace);
            _Element("modFrete", "9");
            _Writer.WriteEndElement();

            if ((dueDates.Count > 0) && !isReturn && !_Consumer)
            {
                _Writer.WriteStartElement("cobr", Namespace);
                _Writer.WriteStartElement("fat", Namespace);
                _Element("nFat", _Text(d.InvoiceNo, 60));
                _Amount("vOrig", vNF);
                _Amount("vDesc", 0m);
                _Amount("vLiq", vNF);
                _Writer.WriteEndElement();
                var share = Math.Round(vNF / dueDates.Count, 2, MidpointRounding.AwayFromZero);
                for (int i = 0; i < dueDates.Count; i++)
                {
                    _Writer.WriteStartElement("dup", Namespace);
                    _Element("nDup", (i + 1).ToString("000", CultureInfo.InvariantCulture));
                    _Element("dVenc", dueDates[i].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    _Amount("vDup", i == dueDates.Count - 1 ? vNF - (share * (dueDates.Count - 1)) : share);
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !cobr
            }

            _Writer.WriteStartElement("pag", Namespace);
            _Writer.WriteStartElement("detPag", Namespace);
            var paymentType = isReturn ? "90" : PaymentType(d.PaymentMeans?.TypeCode);
            if (!isReturn)
            {
                _Element("indPag", dueDates.Count > 0 ? "1" : "0");
            }
            _Element("tPag", paymentType);
            if (paymentType == "99")
            {
                _Element("xPag", "Outros");
            }
            _Amount("vPag", isReturn ? 0m : vNF);
            if (paymentType is "03" or "04")
            {
                _Writer.WriteStartElement("card", Namespace);
                _Element("tpIntegra", "2");
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !detPag
            _Writer.WriteEndElement(); // !pag

            var notes = string.Join("; ", d.Notes.Select(n => n.Content?.Trim()).Concat(d.GetTradePaymentTerms().Select(t => t.Description?.Trim())).Where(n => !string.IsNullOrEmpty(n)));
            if (notes.Length > 0)
            {
                _Writer.WriteStartElement("infAdic", Namespace);
                _Element("infCpl", _Text(notes, 5000));
                _Writer.WriteEndElement();
            }

            _Writer.WriteEndElement(); // !infNFe
            _Writer.WriteEndElement(); // !NFe
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteBuyer(InvoiceDescriptor d, bool foreign, string buyerID)
    {
        _Writer.WriteStartElement("dest", Namespace);
        if (foreign)
        {
            _Writer.WriteElementString("idEstrangeiro", Namespace, ForeignID(d) ?? string.Empty);
        }
        else
        {
            _Element(buyerID.Length == 14 ? "CNPJ" : "CPF", buyerID);
        }
        if (!string.IsNullOrWhiteSpace(d.Buyer.Name) || d.TestEnvironment)
        {
            _Element("xNome", d.TestEnvironment ? "NF-E EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL" : _Text(d.Buyer.Name, 60));
        }
        if (!_Consumer || (_AddressError(d.Buyer, "buyer", foreign) == null))
        {
            _WriteAddress("enderDest", d.Buyer, foreign);
        }
        var buyerIE = foreign || _Consumer ? null : StateRegistration(d.BuyerTaxRegistration);
        _Element("indIEDest", buyerIE == null ? "9" : (buyerIE == "ISENTO" ? "2" : "1"));
        if ((buyerIE != null) && (buyerIE != "ISENTO"))
        {
            _Element("IE", buyerIE);
        }
        _Writer.WriteEndElement(); // !dest
    } // !_WriteBuyer()


    /// <summary>
    /// Identification of a foreign buyer (idEstrangeiro): its first tax registration, null if there is none
    /// </summary>
    internal static string ForeignID(InvoiceDescriptor d)
    {
        var value = d.BuyerTaxRegistration?.Select(t => t.No?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        return value == null ? null : Regex.Replace(value, "[^0-9A-Za-z.:/-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !ForeignID()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor, _Consumer);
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


    private static string _Check(InvoiceDescriptor d, bool consumer)
    {
        if (consumer && (d.Type != InvoiceType.Invoice))
        {
            return $"NFC-e supports only sales to consumers ({InvoiceType.Invoice}), not {d.Type}; returns and complements are NF-e.";
        }
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote))
        {
            return $"NF-e supports the invoice types {InvoiceType.Invoice}, {InvoiceType.CreditNote} (written as return, finNFe 4) and {InvoiceType.DebitNote} (complementary NF-e), not {d.Type}.";
        }
        if ((Number(d.InvoiceNo) is not { } number) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number must be the NF-e number (up to nine digits), optionally preceded by the series (\"1-123\"), and the invoice date is required.";
        }
        if (number.No == "0")
        {
            return "The NF-e number must not be zero.";
        }
        if ((d.Currency != CurrencyCodes.BRL))
        {
            return "NF-e amounts are in Brazilian reais (BRL).";
        }
        if (PartyID(d.Seller, d.SellerTaxRegistration) == null)
        {
            return "The seller needs a CNPJ (14 digits) or CPF (11 digits) as legal organization id or tax registration (FC).";
        }
        var addressError = _AddressError(d.Seller, "seller", false) ?? ((d.Seller.Country != null) && (d.Seller.Country != CountryCodes.BR) ? "The seller must be in Brazil." : null);
        if (addressError != null)
        {
            return addressError;
        }
        var foreign = (d.Buyer?.Country != null) && (d.Buyer.Country != CountryCodes.BR);
        if (consumer)
        {
            // the consumer is optional; without CPF, CNPJ or foreign id it is not written
            return _CheckLines(d);
        }
        if (string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The buyer needs a name.";
        }
        if (!foreign && (PartyID(d.Buyer, d.BuyerTaxRegistration) == null))
        {
            return "A Brazilian buyer needs a CNPJ or CPF as legal organization id or tax registration (FC).";
        }
        addressError = _AddressError(d.Buyer, "buyer", foreign);
        if (addressError != null)
        {
            return addressError;
        }
        return _CheckLines(d);
    } // !_Check()


    private static string _CheckLines(InvoiceDescriptor d)
    {
        var lines = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if ((lines.Count == 0) || (lines.Count > 990))
        {
            return "NF-e requires 1 to 990 items.";
        }
        if (lines.Any(l => l.BilledQuantity <= 0m))
        {
            return "Every line needs a positive quantity; returns are written with positive amounts.";
        }
        var categories = lines.Select(l => l.TaxCategoryCode ?? TaxCategoryCodes.S)
            .Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Select(a => a.Tax?.CategoryCode ?? TaxCategoryCodes.S));
        if (categories.Any(c => c is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O or TaxCategoryCodes.G or TaxCategoryCodes.K)))
        {
            return "NF-e knows ICMS taxed (S), exempt (E), not taxed (Z, O) and exports (G, K), not reverse charge or other categories.";
        }
        if (lines.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => !t.Percent.HasValue || (_Scheme(t) == null)))
        {
            return "Further line taxes must be PIS, COFINS or IPI (TradeLineItemTax.SchemeName) with a rate.";
        }
        return null;
    } // !_CheckLines()


    private static string _AddressError(Party party, string role, bool foreign)
    {
        if (string.IsNullOrWhiteSpace(party.Street) || string.IsNullOrWhiteSpace(party.City))
        {
            return $"The {role} needs street and city.";
        }
        if (foreign)
        {
            return null;
        }
        if (string.IsNullOrWhiteSpace(party.AddressLine3 ?? party.Street2))
        {
            return $"The {role} needs the district (bairro) as AddressLine3.";
        }
        if (!Regex.IsMatch(party.CityCode?.Trim() ?? string.Empty, "^[0-9]{7}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            return $"The {role} needs the IBGE municipality code (seven digits) as CityCode.";
        }
        if (!States.ContainsKey(party.CountrySubdivisionName?.Trim().ToUpperInvariant() ?? string.Empty))
        {
            return $"The {role} needs the state (UF, e.g. SP) as CountrySubdivisionName.";
        }
        if (_Digits.Replace(party.Postcode ?? string.Empty, string.Empty).Length != 8)
        {
            return $"The {role} needs the postal code (CEP, eight digits).";
        }
        return null;
    } // !_AddressError()


    /// <summary>
    /// Series and number of an invoice number "123" or "1-123"
    /// </summary>
    internal static (string Series, string No)? Number(string invoiceNo)
    {
        var match = Regex.Match(invoiceNo?.Trim() ?? string.Empty, "^(?:([0-9]{1,3})[-/ ])?([0-9]{1,9})$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            return null;
        }
        return (match.Groups[1].Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) : "0",
            long.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
    } // !Number()


    /// <summary>
    /// CNPJ (14 digits) or CPF (11 digits) of a party: its legal organization id or a fiscal number
    /// </summary>
    internal static string PartyID(Party party, IEnumerable<TaxRegistration> registrations)
    {
        var candidates = new[] { party?.SpecifiedLegalOrganization?.ID?.ID }
            .Concat((registrations ?? []).Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => r.No))
            .Concat((registrations ?? []).Where(r => r.SchemeID != TaxRegistrationSchemeID.FC).Select(r => r.No));
        return candidates.Select(c => _Digits.Replace((c ?? string.Empty).Replace("BR", string.Empty), string.Empty))
            .FirstOrDefault(c => (c.Length == 14) || (c.Length == 11));
    } // !PartyID()


    /// <summary>
    /// State registration (inscrição estadual) of a party: its VAT registration (digits or ISENTO), null if there is none
    /// </summary>
    internal static string StateRegistration(IEnumerable<TaxRegistration> registrations)
    {
        var value = (registrations ?? []).FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA)?.No?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }
        if (value == "ISENTO")
        {
            return value;
        }
        var digits = _Digits.Replace(value, string.Empty);
        return (digits.Length >= 2) && (digits.Length <= 14) ? digits : null;
    } // !StateRegistration()


    /// <summary>
    /// Simples Nacional (CRT 1 or 4 in SellerTaxRegime) uses CSOSN instead of the ICMS tax situation
    /// </summary>
    internal static bool SimplesNacional(InvoiceDescriptor d) => d.SellerTaxRegime?.Trim() is "1" or "2" or "4";


    /// <summary>
    /// The 44 digit access key: state, year and month, CNPJ, model, series, number, emission type, code and check digit
    /// </summary>
    internal static string AccessKey(InvoiceDescriptor d, string sellerID, string series, string no, string model = "55")
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes($"NFe|{sellerID}|{series}|{no}|{d.InvoiceDate:yyyy-MM-dd}"));
        var code = (BitConverter.ToUInt32(hash, 0) % 100000000u).ToString("00000000", CultureInfo.InvariantCulture);
        if (code == no.PadLeft(8, '0'))
        {
            code = ((BitConverter.ToUInt32(hash, 4) % 99999999u) + 1u).ToString("00000000", CultureInfo.InvariantCulture);
        }
        var key = States[d.Seller.CountrySubdivisionName.Trim().ToUpperInvariant()] + d.InvoiceDate.Value.ToString("yyMM", CultureInfo.InvariantCulture)
            + sellerID.PadLeft(14, '0') + model + series.PadLeft(3, '0') + no.PadLeft(9, '0') + "1" + code;
        return key + CheckDigit(key);
    } // !AccessKey()


    /// <summary>
    /// Check digit (modulo 11, weights 2 to 9 from the right) of the access key
    /// </summary>
    internal static string CheckDigit(string key)
    {
        var sum = 0;
        var weight = 2;
        for (int i = key.Length - 1; i >= 0; i--)
        {
            sum += (key[i] - '0') * weight;
            weight = weight == 9 ? 2 : weight + 1;
        }
        var digit = 11 - (sum % 11);
        return (digit >= 10 ? 0 : digit).ToString(CultureInfo.InvariantCulture);
    } // !CheckDigit()


    /// <summary>
    /// tPag of a payment means: cash 01, cheque 02, credit card 03, debit card 04, bank transfer 18, other 99
    /// </summary>
    internal static string PaymentType(PaymentMeansTypeCodes? means) => means switch
    {
        PaymentMeansTypeCodes.InCash => "01",
        PaymentMeansTypeCodes.Cheque => "02",
        PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.BankCard => "03",
        PaymentMeansTypeCodes.DebitCard => "04",
        PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.PaymentToBankAccount => "18",
        _ => "99"
    };


    private static string _Scheme(TradeLineItemTax tax) => tax.SchemeName?.Trim().ToUpperInvariant() is "PIS" or "COFINS" or "IPI" ? tax.SchemeName.Trim().ToUpperInvariant() : null;


    /// <summary>
    /// The NF-e items with discounts (line allowances and shares of the document allowances) and other costs (shares of the document charges)
    /// </summary>
    internal static List<Item> Items(InvoiceDescriptor d)
    {
        var items = new List<Item>();
        var no = 0;
        foreach (var line in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            no++;
            var allowances = line.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount);
            var charges = line.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount);
            var net = line.LineTotalAmount ?? ((line.BilledQuantity * line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m)) - allowances + charges);
            var gross = _Round(net + allowances - charges);
            items.Add(new Item
            {
                Line = line,
                Code = !string.IsNullOrWhiteSpace(line.SellerAssignedID) ? line.SellerAssignedID.Trim() : (line.AssociatedDocument?.LineID ?? no.ToString(CultureInfo.InvariantCulture)),
                Name = !string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.Description,
                Quantity = line.BilledQuantity,
                UnitPrice = Math.Round(gross / line.BilledQuantity, 10, MidpointRounding.AwayFromZero),
                Gross = gross,
                Discount = _Round(allowances),
                Other = _Round(charges),
                Category = line.TaxCategoryCode ?? TaxCategoryCodes.S,
                Percent = line.TaxPercent
            });
        }

        void spread(decimal amount, Func<Item, decimal> weight, Action<Item, decimal> add)
        {
            var total = items.Sum(weight);
            var remaining = _Round(amount);
            for (int i = 0; i < items.Count; i++)
            {
                var share = i == items.Count - 1 ? remaining : _Round(amount * (total == 0m ? 1m / items.Count : weight(items[i]) / total));
                add(items[i], share);
                remaining -= share;
            }
        }
        foreach (var allowance in d.GetTradeAllowances())
        {
            spread(allowance.ActualAmount, i => i.Gross - i.Discount, (i, share) => i.Discount += share);
        }
        foreach (var charge in d.GetTradeCharges())
        {
            spread(charge.ActualAmount, i => i.Gross - i.Discount, (i, share) => i.Other += share);
        }

        var simples = SimplesNacional(d);
        foreach (var item in items)
        {
            item.Icms = !simples && (item.Category == TaxCategoryCodes.S) ? _Round(item.Base * item.Percent / 100m) : 0m;
            foreach (var tax in item.Line.AdditionalTaxes ?? [])
            {
                var amount = tax.TaxAmount ?? _Round(item.Base * tax.Percent.Value / 100m);
                switch (_Scheme(tax))
                {
                    case "PIS": item.Pis += amount; break;
                    case "COFINS": item.Cofins += amount; break;
                    case "IPI": item.Ipi += amount; break;
                }
            }
        }
        return items;
    } // !Items()


    private void _WriteItem(int no, Item item, string destination, bool isReturn, bool simples, bool test)
    {
        var line = item.Line;
        _Writer.WriteStartElement("det", Namespace);
        _Writer.WriteAttributeString("nItem", no.ToString(CultureInfo.InvariantCulture));
        _Writer.WriteStartElement("prod", Namespace);
        _Element("cProd", _Text(item.Code, 60));
        var gtin = (line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && Regex.IsMatch(line.GlobalID.ID ?? string.Empty, "^([0-9]{8}|[0-9]{12,14})$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? line.GlobalID.ID : "SEM GTIN";
        _Element("cEAN", gtin);
        // NFC-e: in the test environment the first item has a fixed description
        _Element("xProd", _Consumer && test && (no == 1) ? "NOTA FISCAL EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL" : _Text(item.Name, 120));
        var ncm = line.DesignatedProductClassifications?.FirstOrDefault(c => (c.ListID == DesignatedProductClassificationClassCodes.HS) && Regex.IsMatch(c.ClassCode ?? string.Empty, "^([0-9]{2}|[0-9]{8})$", RegexOptions.None, TimeSpan.FromSeconds(1)))?.ClassCode;
        _Element("NCM", ncm ?? "00");
        var cfop = Regex.IsMatch(line.FiscalOperationCode?.Trim() ?? string.Empty, "^[123567][0-9]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? line.FiscalOperationCode.Trim()
            : (isReturn ? destination switch { "1" => "1202", "2" => "2202", _ => "3202" } : destination switch { "1" => "5102", "2" => "6102", _ => "7102" });
        _Element("CFOP", cfop);
        var unit = line.UnitCode.HasValue && Units.TryGetValue(line.UnitCode.Value, out var u) ? u : (line.UnitCode?.EnumToString() ?? "UN");
        _Element("uCom", unit);
        _Element("qCom", _Number(item.Quantity, 4, 0));
        _Element("vUnCom", _Number(item.UnitPrice, 10, 2));
        _Amount("vProd", item.Gross);
        _Element("cEANTrib", gtin);
        _Element("uTrib", unit);
        _Element("qTrib", _Number(item.Quantity, 4, 0));
        _Element("vUnTrib", _Number(item.UnitPrice, 10, 2));
        if (item.Discount > 0m)
        {
            _Amount("vDesc", item.Discount);
        }
        if (item.Other > 0m)
        {
            _Amount("vOutro", item.Other);
        }
        _Element("indTot", "1");
        _Writer.WriteEndElement(); // !prod

        _Writer.WriteStartElement("imposto", Namespace);
        _Writer.WriteStartElement("ICMS", Namespace);
        if (simples)
        {
            _Writer.WriteStartElement("ICMSSN102", Namespace);
            _Element("orig", "0");
            _Element("CSOSN", item.Category == TaxCategoryCodes.S ? "102" : "400");
        }
        else if (item.Category == TaxCategoryCodes.S)
        {
            _Writer.WriteStartElement("ICMS00", Namespace);
            _Element("orig", "0");
            _Element("CST", "00");
            _Element("modBC", "3");
            _Amount("vBC", item.Base);
            _Element("pICMS", _Number(item.Percent, 4, 2));
            _Amount("vICMS", item.Icms);
        }
        else
        {
            _Writer.WriteStartElement("ICMS40", Namespace);
            _Element("orig", "0");
            _Element("CST", item.Category == TaxCategoryCodes.E ? "40" : "41");
        }
        _Writer.WriteEndElement();
        _Writer.WriteEndElement(); // !ICMS

        var ipi = (line.AdditionalTaxes ?? []).FirstOrDefault(t => _Scheme(t) == "IPI");
        if (ipi != null)
        {
            _Writer.WriteStartElement("IPI", Namespace);
            _Element("cEnq", "999");
            _Writer.WriteStartElement("IPITrib", Namespace);
            _Element("CST", "50");
            _Amount("vBC", item.Base);
            _Element("pIPI", _Number(ipi.Percent.Value, 4, 2));
            _Amount("vIPI", item.Ipi);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _WriteContribution("PIS", (line.AdditionalTaxes ?? []).FirstOrDefault(t => _Scheme(t) == "PIS"), item.Base, item.Pis);
        _WriteContribution("COFINS", (line.AdditionalTaxes ?? []).FirstOrDefault(t => _Scheme(t) == "COFINS"), item.Base, item.Cofins);
        _Writer.WriteEndElement(); // !imposto
        _Writer.WriteEndElement(); // !det
    } // !_WriteItem()


    /// <summary>
    /// PIS or COFINS: taxed at a rate (CST 01) or, without the tax on the line, other operations without amount (CST 99)
    /// </summary>
    private void _WriteContribution(string name, TradeLineItemTax tax, decimal basis, decimal amount)
    {
        _Writer.WriteStartElement(name, Namespace);
        _Writer.WriteStartElement(name + (tax != null ? "Aliq" : "Outr"), Namespace);
        _Element("CST", tax != null ? "01" : "99");
        _Amount("vBC", tax != null ? basis : 0m);
        _Element("p" + name, _Number(tax?.Percent ?? 0m, 4, 2));
        _Amount("v" + name, amount);
        _Writer.WriteEndElement();
        _Writer.WriteEndElement();
    } // !_WriteContribution()


    private void _WriteAddress(string elementName, Party party, bool foreign)
    {
        var (street, number) = SplitStreet(party.Street);
        _Writer.WriteStartElement(elementName, Namespace);
        _Element("xLgr", _Text(street, 60));
        _Element("nro", _Text(number, 60));
        _Element("xBairro", _Text(foreign ? (party.AddressLine3 ?? party.Street2 ?? "EXTERIOR") : (party.AddressLine3 ?? party.Street2), 60));
        _Element("cMun", foreign ? "9999999" : party.CityCode.Trim());
        _Element("xMun", foreign ? "EXTERIOR" : _Text(party.City, 60));
        _Element("UF", foreign ? "EX" : party.CountrySubdivisionName.Trim().ToUpperInvariant());
        if (!foreign)
        {
            _Element("CEP", _Digits.Replace(party.Postcode, string.Empty));
            _Element("cPais", "1058");
            _Element("xPais", "BRASIL");
        }
        _Writer.WriteEndElement();
    } // !_WriteAddress()


    /// <summary>
    /// Street and house number of an address line "Rua X, 123" (S/N if there is no number)
    /// </summary>
    internal static (string Street, string Number) SplitStreet(string value)
    {
        var match = Regex.Match(value?.Trim() ?? string.Empty, "^(.+?)[, ]+(?:n[º°o.]*\\s*)?([0-9][0-9A-Za-z/-]*)$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? (match.Groups[1].Value.Trim().TrimEnd(','), match.Groups[2].Value) : (value?.Trim(), "S/N");
    } // !SplitStreet()


    /// <summary>
    /// NF-e text: Latin-1 characters only, no line breaks or double spaces, trimmed and shortened
    /// </summary>
    internal static string _Text(string value, int maxLength)
    {
        var builder = new StringBuilder();
        foreach (var c in value ?? string.Empty)
        {
            builder.Append(c < ' ' ? ' ' : (c > 'ÿ' ? '?' : c));
        }
        var text = Regex.Replace(builder.ToString(), " {2,}", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
        return text.Length > maxLength ? text.Substring(0, maxLength).TrimEnd() : text;
    } // !_Text()


    private static string _DateTime(InvoiceDescriptor d)
    {
        var time = Regex.IsMatch(d.InvoiceIssueTime ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? d.InvoiceIssueTime : "00:00:00";
        return d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + time + "-03:00";
    } // !_DateTime()


    private void _Element(string name, string value) => _Writer.WriteElementString(name, Namespace, value);
    private void _Amount(string name, decimal value) => _Element(name, _Number(value, 2, 2));
    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value, int maxDecimals, int minDecimals) => Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero)
        .ToString((minDecimals == 0 ? "0" : "0." + new string('0', minDecimals)) + (maxDecimals > minDecimals ? (minDecimals == 0 ? "." : string.Empty) + new string('#', maxDecimals - minDecimals) : string.Empty), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorNfeWriter
