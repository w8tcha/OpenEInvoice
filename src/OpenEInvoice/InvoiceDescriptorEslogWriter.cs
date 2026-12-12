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
/// Writes the Slovenian e-invoice eSLOG 2.0 (INVOIC, urn:eslog:2.00), the national EN 16931 syntax of GZS, without the signature
/// </summary>
internal class InvoiceDescriptorEslogWriter : IInvoiceDescriptorWriter
{
    internal const string Ns = "urn:eslog:2.00";

    private XmlWriter _Writer;
    private PaymentMeans _Mandate;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Eslog)
        {
            throw new UnsupportedException($"The eSLOG writer only writes format {ZUGFeRDFormats.Eslog}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var currency = d.Currency.EnumToString();
        _Mandate = d.PaymentMeans;

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteStartElement("Invoice", Ns);
            _Writer.WriteStartElement("M_INVOIC", Ns);
            _Writer.WriteAttributeString("Id", "data");

            _Start("S_UNH");
            _Element("D_0062", _Cut(d.InvoiceNo, 14));
            _Start("C_S009");
            _Element("D_0065", "INVOIC");
            _Element("D_0052", "D");
            _Element("D_0054", "01B");
            _Element("D_0051", "UN");
            _End(); // !C_S009
            _End(); // !S_UNH

            _Start("S_BGM");
            _Start("C_C002");
            _Element("D_1001", TypeCode(d.Type));
            _End();
            _Start("C_C106");
            _Element("D_1004", d.InvoiceNo.Trim());
            _End();
            _End(); // !S_BGM

            _Date("137", d.InvoiceDate);
            _Date("35", d.ActualDeliveryDate);
            _Date("167", d.BillingPeriodStart);
            _Date("168", d.BillingPeriodEnd);

            if (_PaymentMethod(d) is { } method)
            {
                _Text("PAI", method);
            }
            var terms = string.Join(" ", d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
            if (terms.Length > 0)
            {
                _Text("AAB", _Cut(terms, 512));
            }
            foreach (var note in d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)))
            {
                _Text("GEN", _Cut(note.Content, 512));
            }
            _Start("S_FTX");
            _Element("D_4451", "DOC");
            _Start("C_C107");
            _Element("D_4441", "P1");
            _End();
            _Start("C_C108");
            _Element("D_4440", "urn:cen.eu:en16931:2017");
            _End();
            _End(); // !S_FTX
            foreach (var tax in d.Taxes.Where(t => !string.IsNullOrWhiteSpace(t.ExemptionReason) || t.ExemptionReasonCode.HasValue))
            {
                _Start("S_FTX");
                _Element("D_4451", "AGM");
                if (tax.ExemptionReasonCode.HasValue)
                {
                    _Start("C_C107");
                    _Element("D_4441", tax.ExemptionReasonCode.Value.EnumToString());
                    _End();
                }
                _Start("C_C108");
                _Element("D_4440", _Cut(tax.ExemptionReason ?? tax.ExemptionReasonCode.Value.EnumToString(), 512));
                _End();
                _End(); // !S_FTX
            }

            _Reference("ON", d.OrderNo);
            _Reference("CT", d.ContractReferencedDocument?.ID);
            foreach (var reference in d.GetInvoiceReferencedDocuments().Where(r => !string.IsNullOrWhiteSpace(r.ID)))
            {
                _Start("G_SG1");
                _Start("S_RFF");
                _Start("C_C506");
                _Element("D_1153", "OI");
                _Element("D_1154", reference.ID);
                _End();
                _End(); // !S_RFF
                if (reference.IssueDateTime.HasValue)
                {
                    _Date("384", reference.IssueDateTime);
                }
                _End(); // !G_SG1
            }
            _Reference("PQ", d.PaymentReference);

            _WriteParty("BY", d.Buyer, d.BuyerTaxRegistration, d.BuyerContact, null, d.ReferenceOrderNo);
            _WriteParty("SE", d.Seller, d.SellerTaxRegistration, d.SellerContact, d.CreditorBankAccounts.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID)), null);
            if (!string.IsNullOrWhiteSpace(d.Payee?.Name))
            {
                _WriteParty("PE", d.Payee, [], null, null, null);
            }
            if (!string.IsNullOrWhiteSpace(d.ShipTo?.Name))
            {
                _WriteParty("DP", d.ShipTo, [], null, null, null);
            }
            if (!string.IsNullOrWhiteSpace(d.SellerTaxRepresentative?.Name))
            {
                _WriteParty("LC", d.SellerTaxRepresentative, d.SellerTaxRepresentativeTaxRegistration, null, null, null);
            }

            _Start("G_SG7");
            _Start("S_CUX");
            _Start("C_C504");
            _Element("D_6347", "2");
            _Element("D_6345", currency);
            _End();
            _End();
            _End(); // !G_SG7

            var due = d.GetTradePaymentTerms().FirstOrDefault(t => t.DueDate.HasValue)?.DueDate;
            if (due.HasValue || d.PaymentMeans?.TypeCode != null)
            {
                _Start("G_SG8");
                _Start("S_PAT");
                _Element("D_4279", "1");
                _End();
                _Date("13", due);
                if (d.PaymentMeans?.TypeCode is { } code)
                {
                    _Start("S_PAI");
                    _Start("C_C534");
                    _Element("D_4461", code.EnumToString());
                    _End();
                    _End();
                }
                _End(); // !G_SG8
            }

            foreach (var charge in d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()))
            {
                _Start("G_SG16");
                _WriteAllowance(charge, true);
                _Start("G_SG22");
                _WriteTax(charge.Tax?.CategoryCode ?? TaxCategoryCodes.S, charge.Tax?.Percent ?? 0m);
                _End();
                _End(); // !G_SG16
            }

            foreach (var line in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
            {
                _WriteLine(line);
            }

            _Start("S_UNS");
            _Element("D_0081", "D");
            _End();

            _Total("79", d.LineTotalAmount ?? 0m);
            _Total("260", d.AllowanceTotalAmount);
            _Total("259", d.ChargeTotalAmount);
            _Total("389", d.TaxBasisAmount ?? 0m);
            _Total("176", d.TaxTotalAmount ?? d.Taxes.Sum(t => t.TaxAmount));
            _Total("388", d.GrandTotalAmount ?? 0m);
            _Total("113", (d.TotalPrepaidAmount ?? 0m) != 0m ? d.TotalPrepaidAmount : null);
            _Total("366", (d.RoundingAmount ?? 0m) != 0m ? d.RoundingAmount : null);
            _Total("9", d.DuePayableAmount ?? d.GrandTotalAmount ?? 0m);

            foreach (var tax in d.Taxes)
            {
                _Start("G_SG52");
                _WriteTax(tax.CategoryCode ?? TaxCategoryCodes.S, tax.Percent);
                _Moa("125", tax.BasisAmount);
                _Moa("124", tax.TaxAmount);
                _End(); // !G_SG52
            }

            _End(); // !M_INVOIC
            _End(); // !Invoice
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private void _WriteParty(string role, Party party, IList<TaxRegistration> registrations, Contact contact, BankAccount account, string buyerReference)
    {
        _Start("G_SG2");
        _Start("S_NAD");
        _Element("D_3035", role);
        if (party.GlobalID is { } global && !string.IsNullOrWhiteSpace(global.ID) && global.SchemeID.HasValue)
        {
            _Start("C_C082");
            _Element("D_3039", global.ID);
            _Element("D_1131", global.SchemeID.Value.EnumToString());
            _End();
        }
        _Start("C_C080");
        _Element("D_3036", _Cut(party.Name, 70));
        _End();
        if (!string.IsNullOrWhiteSpace(party.Street))
        {
            _Start("C_C059");
            _Element("D_3042", _Cut(party.Street, 35));
            _Element("D_3042_2", _Cut(party.Street2, 35));
            _Element("D_3042_3", _Cut(party.AddressLine3, 35));
            _End();
        }
        _Element("D_3164", _Cut(party.City, 35));
        if (!string.IsNullOrWhiteSpace(party.CountrySubdivisionName))
        {
            _Start("C_C819");
            _Element("D_3228", _Cut(party.CountrySubdivisionName, 70));
            _End();
        }
        _Element("D_3251", _Cut(party.Postcode, 17));
        _Element("D_3207", party.Country?.EnumToString());
        _End(); // !S_NAD

        if (account != null)
        {
            _Start("S_FII");
            _Element("D_3035", "RB");
            _Start("C_C078");
            _Element("D_3194", (account.IBAN ?? account.ID)?.Replace(" ", string.Empty));
            _Element("D_3192", _Cut(account.Name, 35));
            _End();
            if (!string.IsNullOrWhiteSpace(account.BIC))
            {
                _Start("C_C088");
                _Element("D_3433", account.BIC);
                _End();
            }
            _End(); // !S_FII
        }

        _PartyReference("CR", buyerReference);
        if (party.SpecifiedLegalOrganization?.ID is { } legal && !string.IsNullOrWhiteSpace(legal.ID))
        {
            _PartyReference(legal.SchemeID?.EnumToString() ?? "0199", legal.ID);
        }
        var vat = registrations.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA && !string.IsNullOrWhiteSpace(r.No))?.No.Trim();
        var number = registrations.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.FC && !string.IsNullOrWhiteSpace(r.No))?.No.Trim();
        _PartyReference("VA", vat);
        if (role is "BY" or "SE")
        {
            // the tax number (davčna številka) addresses the invoice; a VAT number serves as tax number as well
            _PartyReference("AHP", number ?? vat);
        }
        if (role == "BY")
        {
            _PartyReference("AVS", _Mandate?.SEPAMandateReference);
            _PartyReference("AII", _Mandate?.SEPACreditorIdentifier);
        }

        if (contact != null && ((contact.Name ?? contact.PhoneNo ?? contact.EmailAddress) != null))
        {
            _Start("G_SG5");
            _Start("S_CTA");
            _Element("D_3139", role == "SE" ? "SU" : "PD");
            if (!string.IsNullOrWhiteSpace(contact.Name))
            {
                _Start("C_C056");
                _Element("D_3412", _Cut(contact.Name, 35));
                _End();
            }
            _End(); // !S_CTA
            _Communication(contact.PhoneNo, "TE");
            _Communication(contact.EmailAddress, "EM");
            _End(); // !G_SG5
        }
        _End(); // !G_SG2
    } // !_WriteParty()


    private void _WriteLine(TradeLineItem line)
    {
        var net = line.LineTotalAmount ?? Math.Round((line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m) * line.BilledQuantity)
            - line.SpecifiedTradeAllowanceCharges.Sum(a => a.ChargeIndicator ? -a.ActualAmount : a.ActualAmount), 2, MidpointRounding.AwayFromZero);
        var category = line.TaxCategoryCode ?? TaxCategoryCodes.S;
        var tax = Math.Round(net * line.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero);

        _Start("G_SG26");
        _Start("S_LIN");
        _Element("D_1082", _Cut(line.AssociatedDocument?.LineID, 6));
        if (line.GlobalID is { } global && !string.IsNullOrWhiteSpace(global.ID) && global.SchemeID.HasValue)
        {
            _Start("C_C212");
            _Element("D_7140", global.ID);
            _Element("D_7143", global.SchemeID.Value.EnumToString());
            _End();
        }
        _End(); // !S_LIN
        _ProductId("SA", line.SellerAssignedID);
        _ProductId("IN", line.BuyerAssignedID);
        _Start("S_IMD");
        _Element("D_7077", "F");
        _Start("C_C273");
        _Element("D_7008", _Cut(line.Name, 512));
        _End();
        _End(); // !S_IMD
        if (!string.IsNullOrWhiteSpace(line.Description))
        {
            _Start("S_IMD");
            _Element("D_7077", "A");
            _Start("C_C273");
            _Element("D_7008", _Cut(line.Description, 512));
            _End();
            _End(); // !S_IMD
        }
        _Start("S_QTY");
        _Start("C_C186");
        _Element("D_6063", "47");
        _Element("D_6060", _Number(line.BilledQuantity, 4));
        _Element("D_6411", line.UnitCode?.EnumToString());
        _End();
        _End(); // !S_QTY
        _Date("167", line.BillingPeriodStart);
        _Date("168", line.BillingPeriodEnd);

        _Start("G_SG27");
        _Moa("203", net);
        _End();
        _Start("G_SG27");
        _Moa("38", net + (category == TaxCategoryCodes.S ? tax : 0m));
        _End();

        _Start("G_SG29");
        _Start("S_PRI");
        _Start("C_C509");
        _Element("D_5125", "AAA");
        _Element("D_5118", _Number(line.NetUnitPrice, 4));
        if (line.NetQuantity is > 0m)
        {
            _Element("D_5284", _Number(line.NetQuantity.Value, 4));
            _Element("D_6411", line.UnitCode?.EnumToString());
        }
        _End();
        _End();
        _End(); // !G_SG29
        if (line.GrossUnitPrice.HasValue)
        {
            _Start("G_SG29");
            _Start("S_PRI");
            _Start("C_C509");
            _Element("D_5125", "AAB");
            _Element("D_5118", _Number(line.GrossUnitPrice.Value, 4));
            _End();
            _End();
            _End(); // !G_SG29
        }

        _Start("G_SG34");
        _WriteTax(category, line.TaxPercent);
        _Moa("125", net);
        _Moa("124", category == TaxCategoryCodes.S ? tax : 0m);
        _End(); // !G_SG34

        foreach (var charge in line.SpecifiedTradeAllowanceCharges)
        {
            _Start("G_SG39");
            _WriteAllowance(charge, false);
            _End();
        }
        _End(); // !G_SG26
    } // !_WriteLine()


    private void _WriteAllowance(AbstractTradeAllowanceCharge charge, bool document)
    {
        _Start("S_ALC");
        _Element("D_5463", charge.ChargeIndicator ? "C" : "A");
        var code = charge is TradeAllowance allowance ? allowance.ReasonCode?.EnumToString() : (charge as TradeCharge)?.ReasonCode?.EnumToString();
        if (!string.IsNullOrWhiteSpace(charge.Reason) || (!charge.ChargeIndicator && code != null))
        {
            _Start("C_C552");
            _Element("D_1230", _Cut(charge.Reason, 70));
            _Element("D_5189", charge.ChargeIndicator ? null : code);
            _End();
        }
        if (charge.ChargeIndicator && code != null)
        {
            _Start("C_C214");
            _Element("D_7161", code);
            _End();
        }
        _End(); // !S_ALC
        if (charge.ChargePercentage.HasValue)
        {
            _Start(document ? "G_SG19" : "G_SG41");
            _Start("S_PCD");
            _Start("C_C501");
            _Element("D_5245", charge.ChargeIndicator ? "2" : "1");
            _Element("D_5482", _Number(charge.ChargePercentage.Value, 2));
            _End();
            _End();
            _End();
        }
        _Start(document ? "G_SG20" : "G_SG42");
        _Moa(charge.ChargeIndicator ? "23" : "204", charge.ActualAmount);
        _End();
        if (charge.BasisAmount.HasValue)
        {
            _Start(document ? "G_SG20" : "G_SG42");
            _Moa("25", charge.BasisAmount.Value);
            _End();
        }
    } // !_WriteAllowance()


    private void _WriteTax(TaxCategoryCodes category, decimal percent)
    {
        _Start("S_TAX");
        _Element("D_5283", "7");
        _Start("C_C241");
        _Element("D_5153", "VAT");
        _End();
        _Start("C_C243");
        _Element("D_5278", _Number(percent, 2));
        _End();
        _Element("D_5305", category.EnumToString());
        _End(); // !S_TAX
    } // !_WriteTax()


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
        if (TypeCode(d.Type) == null)
        {
            return $"eSLOG 2.0 supports invoices (380), credit notes (381), prepayment invoices (386) and proforma invoices (325), not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 35) || !d.InvoiceDate.HasValue)
        {
            return "The invoice needs its number (up to 35 characters) and date.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "Seller and buyer need their names.";
        }
        if ((d.Buyer.Country is null or CountryCodes.SI) && !d.BuyerTaxRegistration.Any(r => r.SchemeID is TaxRegistrationSchemeID.VA or TaxRegistrationSchemeID.FC && !string.IsNullOrWhiteSpace(r.No)))
        {
            return "A Slovenian buyer needs its tax number (NBT-013), as VAT number or tax registration FC.";
        }
        if (!d.GrandTotalAmount.HasValue || (d.Taxes.Count == 0))
        {
            return "The invoice needs its totals and its VAT breakdown.";
        }
        if (d.Taxes.Any(t => !t.CategoryCode.HasValue))
        {
            return "Every VAT breakdown needs its category.";
        }
        if (!d.GetTradeLineItems().Any(l => l.AssociatedDocument?.ParentLineID == null))
        {
            return "The invoice needs at least one line.";
        }
        if (d.GetTradeLineItems().Any(l => string.IsNullOrWhiteSpace(l.Name)))
        {
            return "Every line needs its name.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The UNTDID 1001 code of the supported document types
    /// </summary>
    internal static string TypeCode(InvoiceType type) => type switch
    {
        InvoiceType.Invoice => "380",
        InvoiceType.CreditNote => "381",
        InvoiceType.PrepaymentInvoice => "386",
        InvoiceType.ProformaInvoice => "325",
        _ => null
    };


    /// <summary>
    /// The national payment method (NBT-041): 0 to be paid, 1 direct debit, 2 already paid
    /// </summary>
    private static string _PaymentMethod(InvoiceDescriptor d)
    {
        if ((d.DuePayableAmount == 0m) && (d.TotalPrepaidAmount ?? 0m) != 0m)
        {
            return "2";
        }
        return d.PaymentMeans?.TypeCode is PaymentMeansTypeCodes.SEPADirectDebit or PaymentMeansTypeCodes.DirectDebit ? "1" : "0";
    } // !_PaymentMethod()


    private void _Reference(string qualifier, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Start("G_SG1");
        _Start("S_RFF");
        _Start("C_C506");
        _Element("D_1153", qualifier);
        _Element("D_1154", _Cut(value, 70));
        _End();
        _End();
        _End(); // !G_SG1
    } // !_Reference()


    private void _PartyReference(string qualifier, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Start("G_SG3");
        _Start("S_RFF");
        _Start("C_C506");
        _Element("D_1153", qualifier);
        _Element("D_1154", _Cut(value, 70));
        _End();
        _End();
        _End(); // !G_SG3
    } // !_PartyReference()


    private void _ProductId(string qualifier, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Start("S_PIA");
        _Element("D_4347", "5");
        _Start("C_C212");
        _Element("D_7140", _Cut(value, 35));
        _Element("D_7143", qualifier);
        _End();
        _End(); // !S_PIA
    } // !_ProductId()


    private void _Communication(string value, string kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        _Start("S_COM");
        _Start("C_C076");
        _Element("D_3148", _Cut(value, 512));
        _Element("D_3155", kind);
        _End();
        _End(); // !S_COM
    } // !_Communication()


    private void _Text(string qualifier, string value)
    {
        _Start("S_FTX");
        _Element("D_4451", qualifier);
        _Start("C_C108");
        _Element("D_4440", value);
        _End();
        _End(); // !S_FTX
    } // !_Text()


    private void _Date(string qualifier, DateTime? value)
    {
        if (!value.HasValue)
        {
            return;
        }
        _Start("S_DTM");
        _Start("C_C507");
        _Element("D_2005", qualifier);
        _Element("D_2380", value.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        _End();
        _End(); // !S_DTM
    } // !_Date()


    private void _Total(string qualifier, decimal? value)
    {
        if (!value.HasValue)
        {
            return;
        }
        _Start("G_SG50");
        _Moa(qualifier, value.Value);
        _End();
    } // !_Total()


    private void _Moa(string qualifier, decimal value)
    {
        _Start("S_MOA");
        _Start("C_C516");
        _Element("D_5025", qualifier);
        _Element("D_5004", _Number(value, 2));
        _End();
        _End(); // !S_MOA
    } // !_Moa()


    private void _Start(string name) => _Writer.WriteStartElement(name, Ns);
    private void _End() => _Writer.WriteEndElement();


    private void _Element(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, Ns, value.Trim());
        }
    } // !_Element()


    private static string _Cut(string value, int length) => string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > length ? value.Trim().Substring(0, length) : value.Trim());
    private static string _Number(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0.00" + new string('#', Math.Max(0, decimals - 2)), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorEslogWriter
