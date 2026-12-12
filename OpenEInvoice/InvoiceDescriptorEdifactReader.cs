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

namespace OpenEInvoice;

/// <summary>
/// Reads a UN/EDIFACT INVOIC message (D.96A and the directories around it, such as EANCOM): the first message of the interchange
/// </summary>
internal class InvoiceDescriptorEdifactReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        var buffer = new byte[4096];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = oldStreamPosition;
        var text = Encoding.GetEncoding(28591).GetString(buffer, 0, read).TrimStart('﻿', 'ï', '»', '¿', ' ', '\r', '\n', '\t');
        if (!text.StartsWith("UNA", StringComparison.Ordinal) && !text.StartsWith("UNB", StringComparison.Ordinal))
        {
            return false;
        }
        return Regex.IsMatch(text, "UNH.{1,20}INVOIC.D.", RegexOptions.Singleline, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        var latin1 = Encoding.GetEncoding(28591).GetString(bytes);
        // UNOW, the UTF-8 syntax of version 4, else ISO 8859-1 (UNOC) and its subsets
        var text = latin1.Contains("UNOW") ? new UTF8Encoding(false).GetString(bytes) : latin1;
        var segments = Parse(text.TrimStart('﻿'));

        var message = segments.SkipWhile(s => s.Tag != "UNH").TakeWhile(s => s.Tag != "UNT").ToList();
        if (message.Count == 0)
        {
            throw new IllegalStreamException("The interchange holds no INVOIC message");
        }
        return new _Interpreter().Run(message);
    } // !Load()


    internal sealed class Segment(string tag, List<List<string>> elements)
    {
        public string Tag { get; } = tag;

        /// <summary>
        /// The component of an element, counted from 1 as in the message directory
        /// </summary>
        public string this[int element, int component = 1]
        {
            get
            {
                if ((element < 1) || (element > elements.Count) || (component < 1) || (component > elements[element - 1].Count))
                {
                    return null;
                }
                var value = elements[element - 1][component - 1];
                return string.IsNullOrEmpty(value) ? null : value;
            }
        }

        public IEnumerable<string> Components(int element) => (element >= 1) && (element <= elements.Count)
            ? elements[element - 1].Where(c => !string.IsNullOrEmpty(c))
            : [];
    } // !Segment


    /// <summary>
    /// Splits the interchange into segments, elements and components; the service string advice UNA gives the separators
    /// </summary>
    internal static List<Segment> Parse(string text)
    {
        char component = ':', element = '+', release = '?', terminator = '\'';
        var position = 0;
        text = text.TrimStart();
        if (text.StartsWith("UNA", StringComparison.Ordinal) && (text.Length >= 9))
        {
            component = text[3];
            element = text[4];
            release = text[6];
            terminator = text[8];
            position = 9;
        }

        var segments = new List<Segment>();
        var elements = new List<List<string>>();
        var components = new List<string>();
        var current = new StringBuilder();
        string tag = null;

        void endComponent()
        {
            components.Add(current.ToString());
            current.Clear();
        }

        void endElement()
        {
            endComponent();
            if (tag == null)
            {
                tag = components[0].Trim();
            }
            else
            {
                elements.Add(components);
            }
            components = [];
        }

        var i = position;
        while (i < text.Length)
        {
            var c = text[i];
            i++;
            if ((c == release) && (i < text.Length))
            {
                current.Append(text[i]);
                i++;
            }
            else if (c == component)
            {
                endComponent();
            }
            else if (c == element)
            {
                endElement();
            }
            else if (c == terminator)
            {
                endElement();
                if (tag.Length > 0)
                {
                    segments.Add(new Segment(tag, elements));
                }
                tag = null;
                elements = [];
            }
            else if (!((c is '\r' or '\n') && (tag == null) && (current.Length == 0)))
            {
                // line breaks between segments are tolerated
                current.Append(c);
            }
        }
        return segments;
    } // !Parse()


    /// <summary>
    /// Walks through the segments of the message and its segment groups
    /// </summary>
    private sealed class _Interpreter
    {
        private InvoiceDescriptor _Desc;
        private string _Area = "header";
        private Party _Party;
        private List<TaxRegistration> _Registrations;
        private Contact _Contact;
        private string _LastReference;
        private PaymentTerms _Terms;
        private readonly List<PaymentTerms> _AllTerms = [];
        private readonly List<string> _TermTexts = [];
        private _AllowanceCharge _PendingAllowanceCharge;
        private _Line _PendingLine;
        private Tax _SummaryTax;


        private sealed class _AllowanceCharge
        {
            public bool Summary;
            public bool Charge;
            public string AllowanceCode;
            public string ChargeCode;
            public string Reason;
            public decimal? Percentage;
            public decimal Amount;
            public decimal? Basis;
            public TaxTypes? TaxType;
            public TaxCategoryCodes? Category;
            public decimal? Percent;
        }


        private sealed class _Line
        {
            public string Id;
            public string Gtin;
            public string SellerId;
            public string BuyerId;
            public readonly List<string> Name = [];
            public string NameCharacteristic;
            public string Description;
            public readonly List<string> Notes = [];
            public decimal Quantity;
            public QuantityCodes? Unit;
            public DateTime? PeriodStart;
            public DateTime? PeriodEnd;
            public decimal? Total;
            public decimal? NetPrice;
            public decimal? GrossPrice;
            public decimal? BasisQuantity;
            public string OrderId;
            public string OrderLineId;
            public TaxTypes? TaxType;
            public TaxCategoryCodes? Category;
            public decimal Percent;
            public readonly List<_AllowanceCharge> AllowanceCharges = [];
        }


        public InvoiceDescriptor Run(List<Segment> message)
        {
            var bgm = message.FirstOrDefault(s => s.Tag == "BGM");
            var currency = message.FirstOrDefault(s => s.Tag == "CUX")?[1, 2].StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EUR;
            _Desc = InvoiceDescriptor.CreateInvoice(bgm?[2], DateTime.MinValue, currency);
            _Desc.InvoiceDate = null; // from DTM 137
            _Desc.Type = bgm?[1].StringToNullableEnum<InvoiceType>() ?? InvoiceType.Invoice;
            _Desc.Profile = Profile.Comfort;

            foreach (var segment in message)
            {
                _Read(segment);
            }
            _FlushAllowanceCharge();
            _FlushLine();

            // the descriptions of the payment terms (FTX AAB) belong to the terms in their order
            for (var i = 0; i < _TermTexts.Count; i++)
            {
                if (i < _AllTerms.Count)
                {
                    _AllTerms[i].Description = _TermTexts[i];
                }
                else
                {
                    _Desc.AddTradePaymentTerms(_TermTexts[i]);
                }
            }
            return _Desc;
        } // !Run()


        private void _Read(Segment s)
        {
            switch (s.Tag)
            {
                case "DTM": _ReadDate(s); break;
                case "FTX": _ReadText(s); break;
                case "RFF": _ReadReference(s); break;
                case "NAD": _ReadParty(s); break;
                case "FII":
                    if ((_Area == "party") && (s[1] == "RB"))
                    {
                        _Desc.AddCreditorFinancialAccount(s[2], s[3], name: s[2, 2]);
                    }
                    break;
                case "CTA":
                    if (_Party != null)
                    {
                        _Contact = new Contact { Name = s[2, 2] };
                        _AssignContact();
                    }
                    break;
                case "COM":
                    if (_Contact != null)
                    {
                        switch (s[1, 2])
                        {
                            case "TE": _Contact.PhoneNo = s[1]; break;
                            case "EM": _Contact.EmailAddress = s[1]; break;
                            case "FX": _Contact.FaxNo = s[1]; break;
                        }
                    }
                    break;
                case "PAT":
                    _FlushAllowanceCharge();
                    _Area = "terms";
                    _Terms = new PaymentTerms();
                    _AllTerms.Add(_Terms);
                    _Desc.GetTradePaymentTerms().Add(_Terms);
                    break;
                case "PCD": _ReadPercentage(s); break;
                case "ALC":
                    _FlushAllowanceCharge();
                    _PendingAllowanceCharge = new _AllowanceCharge
                    {
                        Summary = _Area == "summary",
                        Charge = s[1] == "C",
                        AllowanceCode = s[2, 2],
                        ChargeCode = s[5],
                        Reason = s[5, 4]
                    };
                    if (_PendingLine != null)
                    {
                        _PendingLine.AllowanceCharges.Add(_PendingAllowanceCharge);
                    }
                    break;
                case "MOA": _ReadAmount(s); break;
                case "TAX": _ReadTax(s); break;
                case "LIN":
                    _FlushAllowanceCharge();
                    _FlushLine();
                    _Area = "line";
                    _PendingLine = new _Line
                    {
                        Id = s[1],
                        Gtin = s[3, 2] is "EN" or "SRV" ? s[3] : null,
                        SellerId = s[3, 2] == "SA" ? s[3] : null,
                        BuyerId = s[3, 2] == "IN" ? s[3] : null
                    };
                    break;
                case "PIA":
                    if (_PendingLine != null)
                    {
                        for (var element = 2; element <= 6; element++)
                        {
                            switch (s[element, 2])
                            {
                                case "SA": _PendingLine.SellerId ??= s[element]; break;
                                case "IN": _PendingLine.BuyerId ??= s[element]; break;
                                case "EN" or "SRV": _PendingLine.Gtin ??= s[element]; break;
                            }
                        }
                    }
                    break;
                case "IMD":
                    if (_PendingLine != null)
                    {
                        var pieces = new[] { s[3, 4], s[3, 5] }.Where(v => v != null).ToList();
                        if (_PendingLine.Name.Count == 0)
                        {
                            _PendingLine.NameCharacteristic = s[2] ?? string.Empty;
                        }
                        if (_PendingLine.NameCharacteristic == (s[2] ?? string.Empty))
                        {
                            _PendingLine.Name.AddRange(pieces);
                        }
                        else if (pieces.Count > 0)
                        {
                            // another characteristic of the item describes it
                            var text = string.Join(" ", pieces);
                            _PendingLine.Description = _PendingLine.Description == null ? text : _PendingLine.Description + " " + text;
                        }
                    }
                    break;
                case "QTY":
                    if ((_PendingLine != null) && (s[1] == "47"))
                    {
                        _PendingLine.Quantity = _Number(s[1, 2]) ?? 0m;
                        _PendingLine.Unit = s[1, 3].StringToNullableEnum<QuantityCodes>();
                    }
                    break;
                case "PRI":
                    if (_PendingLine != null)
                    {
                        var price = _Number(s[1, 2]);
                        if (s[1] == "AAA")
                        {
                            _PendingLine.NetPrice = price;
                        }
                        else if (s[1] == "AAB")
                        {
                            _PendingLine.GrossPrice = price;
                        }
                        _PendingLine.BasisQuantity ??= _Number(s[1, 5]);
                    }
                    break;
                case "UNS":
                    _FlushAllowanceCharge();
                    _FlushLine();
                    _Area = "summary";
                    break;
            }
        } // !_Read()


        private void _ReadDate(Segment s)
        {
            var value = _Date(s[1, 2], s[1, 3]);
            var (start, end) = _Period(s[1, 2], s[1, 3]);
            switch (s[1])
            {
                case "137" or "3" when _Area == "header":
                    _Desc.InvoiceDate ??= value;
                    break;
                case "35" when _Area == "header":
                    _Desc.ActualDeliveryDate = value;
                    break;
                case "263" when (_Area == "line") && (_PendingLine != null):
                    _PendingLine.PeriodStart = start;
                    _PendingLine.PeriodEnd = end;
                    break;
                case "263":
                    _Desc.BillingPeriodStart = start;
                    _Desc.BillingPeriodEnd = end;
                    break;
                case "13" when _Terms != null:
                    _Terms.DueDate = value;
                    break;
                case "171":
                    _SetReferenceDate(value);
                    break;
            }
        } // !_ReadDate()


        private void _ReadText(Segment s)
        {
            var text = string.Join(" ", s.Components(4)).Trim();
            if (text.Length == 0)
            {
                return;
            }
            if (_PendingLine != null)
            {
                if (s[1] == "AAA")
                {
                    _PendingLine.Description = _PendingLine.Description == null ? text : _PendingLine.Description + " " + text;
                }
                else
                {
                    _PendingLine.Notes.Add(text);
                }
            }
            else if (s[1] == "AAB")
            {
                _TermTexts.Add(text);
            }
            else
            {
                _Desc.AddNote(text, s[1].StringToNullableEnum<SubjectCodes>());
            }
        } // !_ReadText()


        private void _ReadReference(Segment s)
        {
            var value = s[1, 2];
            _LastReference = null;
            if (value == null)
            {
                return;
            }
            if (_PendingLine != null)
            {
                if (s[1] == "ON")
                {
                    _PendingLine.OrderId = value;
                    _PendingLine.OrderLineId = s[1, 3];
                }
                return;
            }
            if (_Area == "party")
            {
                switch (s[1])
                {
                    case "VA": _Registrations?.Add(new TaxRegistration { No = value, SchemeID = TaxRegistrationSchemeID.VA }); break;
                    case "FC" or "AHP": _Registrations?.Add(new TaxRegistration { No = value, SchemeID = TaxRegistrationSchemeID.FC }); break;
                    case "XA" or "GN": _Party.SpecifiedLegalOrganization ??= new LegalOrganization(null, value); break;
                }
                return;
            }

            _LastReference = s[1];
            switch (s[1])
            {
                case "ON": _Desc.OrderNo = value; break;
                case "VN": _Desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = value }; break;
                case "CR": _Desc.ReferenceOrderNo = value; break;
                case "CT": _Desc.ContractReferencedDocument = new ContractReferencedDocument { ID = value }; break;
                case "AAK" or "DQ": _Desc.SetDespatchAdviceReferencedDocument(value); break;
                case "IV": _Desc.AddInvoiceReferencedDocument(value); break;
                case "PQ": _Desc.PaymentReference = value; break;
            }
        } // !_ReadReference()


        private void _SetReferenceDate(DateTime? date)
        {
            switch (_LastReference)
            {
                case "ON": _Desc.OrderDate = date; break;
                case "VN": _Desc.SellerOrderReferencedDocument.IssueDateTime = date; break;
                case "CT": _Desc.ContractReferencedDocument.IssueDateTime = date; break;
                case "AAK" or "DQ": _Desc.DespatchAdviceReferencedDocument.IssueDateTime = date; break;
                case "IV":
                    var references = _Desc.GetInvoiceReferencedDocuments();
                    references[references.Count - 1].IssueDateTime = date;
                    break;
            }
        } // !_SetReferenceDate()


        private void _ReadParty(Segment s)
        {
            _FlushAllowanceCharge();
            _Area = "party";
            _Contact = null;
            _Party = new Party
            {
                Name = string.Join(" ", s.Components(4)),
                Street = s[5],
                Street2 = s[5, 2],
                AddressLine3 = s[5, 3] == null ? null : string.Join(" ", s.Components(5).Skip(2)),
                City = s[6],
                CountrySubdivisionName = s[7],
                Postcode = s[8],
                Country = s[9].StringToNullableEnum<CountryCodes>()
            };
            if (s[2] != null)
            {
                if (s[2, 3] == "9")
                {
                    _Party.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, s[2]);
                }
                else
                {
                    _Party.ID = new GlobalID(null, s[2]);
                }
            }

            _Registrations = null;
            switch (s[1])
            {
                case "SU" or "SE" or "II" or "SR":
                    // the supplier or seller; the issuer or the seller's agent only when there is no other
                    var fallback = s[1] is "II" or "SR";
                    if ((_Desc.Seller == null) || (!fallback && (_SellerQualifier is "II" or "SR")))
                    {
                        _Desc.Seller = _Party;
                        _SellerQualifier = s[1];
                        _Desc.SellerTaxRegistration.Clear();
                        _Desc.SellerContact = null;
                        _Registrations = _Desc.SellerTaxRegistration;
                    }
                    break;
                case "BY":
                    _Desc.Buyer ??= _Party;
                    _Registrations = _Desc.BuyerTaxRegistration;
                    break;
                case "DP" or "ST":
                    _Desc.ShipTo ??= _Party;
                    break;
                case "IV":
                    _Desc.Invoicee ??= _Party;
                    break;
                case "PE":
                    _Desc.Payee ??= _Party;
                    break;
            }
            if (_Registrations == null)
            {
                // a party that is not seller or buyer keeps no registrations
                _Registrations = [];
            }
            _PartyQualifier = s[1];
        } // !_ReadParty()


        private string _PartyQualifier;
        private string _SellerQualifier;


        private void _AssignContact()
        {
            switch (_PartyQualifier)
            {
                case "SU" or "SE" or "II" or "SR" when ReferenceEquals(_Party, _Desc.Seller): _Desc.SellerContact ??= _Contact; break;
                case "BY": _Desc.BuyerContact ??= _Contact; break;
                case "DP" or "ST": _Desc.ShipToContact ??= _Contact; break;
            }
        } // !_AssignContact()


        private void _ReadPercentage(Segment s)
        {
            var value = _Number(s[1, 2]);
            if ((_PendingAllowanceCharge != null) && (s[1] is "1" or "2" or "3"))
            {
                _PendingAllowanceCharge.Percentage = value;
            }
            else if ((_Terms != null) && (_Area == "terms") && (s[1] == "12"))
            {
                _Terms.Percentage = value;
            }
        } // !_ReadPercentage()


        private void _ReadAmount(Segment s)
        {
            var value = _Number(s[1, 2]);
            if (!value.HasValue)
            {
                return;
            }
            if (_PendingAllowanceCharge != null)
            {
                switch (s[1])
                {
                    case "8" or "204" or "23" or "131": _PendingAllowanceCharge.Amount = value.Value; break;
                    case "25": _PendingAllowanceCharge.Basis = value; break;
                }
                return;
            }
            if (_PendingLine != null)
            {
                if (s[1] is "203" or "66")
                {
                    _PendingLine.Total ??= value;
                }
                return;
            }
            if (_Area != "summary")
            {
                return;
            }
            if (_SummaryTax != null)
            {
                switch (s[1])
                {
                    case "125": _SummaryTax.BasisAmount = value.Value; break;
                    case "124" or "176": _SummaryTax.TaxAmount = value.Value; break;
                }
                return;
            }
            switch (s[1])
            {
                case "79": _Desc.LineTotalAmount = value; break;
                case "260" or "204": _Desc.AllowanceTotalAmount = value; break;
                case "259" or "23": _Desc.ChargeTotalAmount = value; break;
                case "125": _Desc.TaxBasisAmount = value; break;
                case "176" or "124": _Desc.TaxTotalAmount = value; break;
                case "77" or "39" or "86" or "128": _Desc.GrandTotalAmount ??= value; break;
                case "113": _Desc.TotalPrepaidAmount = value; break;
                case "165": _Desc.RoundingAmount = value; break;
                case "9": _Desc.DuePayableAmount = value; break;
            }
        } // !_ReadAmount()


        private void _ReadTax(Segment s)
        {
            if (s[1] != "7")
            {
                return;
            }
            var type = s[2].StringToNullableEnum<TaxTypes>() ?? TaxTypes.VAT;
            var category = _Category(s[6]);
            var percent = _Number(s[5, 4]);
            if (_PendingAllowanceCharge != null)
            {
                _PendingAllowanceCharge.TaxType = type;
                _PendingAllowanceCharge.Category = category;
                _PendingAllowanceCharge.Percent = percent;
            }
            else if (_PendingLine != null)
            {
                _PendingLine.TaxType = type;
                _PendingLine.Category = category;
                _PendingLine.Percent = percent ?? 0m;
            }
            else if (_Area == "summary")
            {
                _SummaryTax = _Desc.AddApplicableTradeTax(0m, percent ?? 0m, 0m, type, category ?? TaxCategoryCodes.S);
            }
        } // !_ReadTax()


        private void _FlushAllowanceCharge()
        {
            var ac = _PendingAllowanceCharge;
            _PendingAllowanceCharge = null;
            if ((ac == null) || ac.Summary || (_PendingLine != null))
            {
                // allowances and charges of a line are added with the line, those of the summary only total the others
                return;
            }
            if (ac.Charge)
            {
                _Desc.AddTradeCharge(ac.Basis, _Desc.Currency, ac.Amount, ac.Percentage, ac.Reason, ac.TaxType ?? TaxTypes.VAT, ac.Category ?? TaxCategoryCodes.S,
                    ac.Percent ?? 0m, ac.ChargeCode.StringToNullableEnum<ChargeReasonCodes>());
            }
            else
            {
                _Desc.AddTradeAllowance(ac.Basis, _Desc.Currency, ac.Amount, ac.Percentage, ac.Reason, ac.TaxType ?? TaxTypes.VAT, ac.Category ?? TaxCategoryCodes.S,
                    ac.Percent ?? 0m, ac.AllowanceCode.StringToNullableEnum<AllowanceReasonCodes>());
            }
        } // !_FlushAllowanceCharge()


        private void _FlushLine()
        {
            var l = _PendingLine;
            _PendingLine = null;
            if (l == null)
            {
                return;
            }
            var basis = l.BasisQuantity is > 0m ? l.BasisQuantity : null;
            var net = l.NetPrice ?? (l.Total.HasValue && (l.Quantity != 0m) ? l.Total.Value / l.Quantity * (basis ?? 1m) : 0m);
            var line = _Desc.AddTradeLineItem(l.Id ?? (_Desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                string.Join(" ", l.Name),
                net,
                l.Unit ?? QuantityCodes.C62,
                description: l.Description,
                unitQuantity: basis,
                grossUnitPrice: l.GrossPrice,
                billedQuantity: l.Quantity,
                lineTotalAmount: l.Total,
                taxType: l.TaxType ?? TaxTypes.VAT,
                categoryCode: l.Category ?? TaxCategoryCodes.S,
                taxPercent: l.Percent,
                id: string.IsNullOrEmpty(l.Gtin) ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, l.Gtin),
                sellerAssignedID: l.SellerId ?? string.Empty,
                buyerAssignedID: l.BuyerId ?? string.Empty,
                billingPeriodStart: l.PeriodStart,
                billingPeriodEnd: l.PeriodEnd);
            if (l.OrderId != null)
            {
                line.SetOrderReferencedDocument(l.OrderId, null, l.OrderLineId);
            }
            foreach (var note in l.Notes)
            {
                line.AssociatedDocument.Notes.Add(new Note(note, null, null));
            }
            foreach (var ac in l.AllowanceCharges)
            {
                if (ac.Charge)
                {
                    line.AddSpecifiedTradeCharge(_Desc.Currency, ac.Basis, ac.Amount, ac.Percentage, ac.Reason, ac.ChargeCode.StringToNullableEnum<ChargeReasonCodes>());
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(_Desc.Currency, ac.Basis, ac.Amount, ac.Percentage, ac.Reason, ac.AllowanceCode.StringToNullableEnum<AllowanceReasonCodes>());
                }
            }
        } // !_FlushLine()


        /// <summary>
        /// The tax category: D.96A transfers the tax of a reverse charge (B)
        /// </summary>
        private static TaxCategoryCodes? _Category(string code) => code == "B" ? TaxCategoryCodes.AE : code.StringToNullableEnum<TaxCategoryCodes>();


        private static decimal? _Number(string value) => decimal.TryParse(value?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;


        private static DateTime? _Date(string value, string format)
        {
            var pattern = format switch
            {
                "203" => "yyyyMMddHHmm",
                "204" => "yyyyMMddHHmmss",
                "101" => "yyMMdd",
                _ => "yyyyMMdd"
            };
            return DateTime.TryParseExact(value?.Length > pattern.Length ? value.Substring(0, pattern.Length) : value, pattern, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) ? date : null;
        } // !_Date()


        private static (DateTime? Start, DateTime? End) _Period(string value, string format)
        {
            if ((format == "718") && (value?.Length == 17))
            {
                return (_Date(value.Substring(0, 8), "102"), _Date(value.Substring(9, 8), "102"));
            }
            if ((format == "718") && (value?.Length == 16))
            {
                return (_Date(value.Substring(0, 8), "102"), _Date(value.Substring(8, 8), "102"));
            }
            return (null, null);
        } // !_Period()
    } // !_Interpreter
} // !InvoiceDescriptorEdifactReader
