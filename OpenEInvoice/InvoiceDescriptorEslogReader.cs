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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Slovenian e-invoice eSLOG 2.0 (INVOIC, urn:eslog:2.00)
/// </summary>
internal class InvoiceDescriptorEslogReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "[\"']urn:eslog:2\\.00[\"']", RegexOptions.None, TimeSpan.FromSeconds(1))
            && Regex.IsMatch(data, "<(\\w+:)?M_INVOIC\\b", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("e", InvoiceDescriptorEslogWriter.Ns);
        var m = doc.SelectSingleNode("//e:M_INVOIC", ns) ?? throw new IllegalStreamException("The document is no eSLOG 2.0 invoice");

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal? amount(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string qualifier) => DateTime.TryParseExact(text(node, $"e:S_DTM[e:C_C507/e:D_2005='{qualifier}']/e:C_C507/e:D_2380"), "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        decimal? moa(XmlNode node, string path, string qualifier) => amount(node, $"{path}[e:C_C516/e:D_5025='{qualifier}']/e:C_C516/e:D_5004");
        string reference(XmlNode node, string group, string qualifier) => text(node, $"{group}/e:S_RFF/e:C_C506[e:D_1153='{qualifier}']/e:D_1154");

        var currency = text(m, "e:G_SG7/e:S_CUX/e:C_C504[e:D_6347='2']/e:D_6345").StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EUR;
        var desc = InvoiceDescriptor.CreateInvoice(text(m, "e:S_BGM/e:C_C106/e:D_1004"), date(m, "137") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = text(m, "e:S_BGM/e:C_C002/e:D_1001") switch
        {
            "381" => InvoiceType.CreditNote,
            "386" => InvoiceType.PrepaymentInvoice,
            "325" => InvoiceType.ProformaInvoice,
            _ => InvoiceType.Invoice
        };
        desc.ActualDeliveryDate = date(m, "35");
        desc.BillingPeriodStart = date(m, "167");
        desc.BillingPeriodEnd = date(m, "168");

        foreach (XmlNode note in m.SelectNodes("e:S_FTX[e:D_4451='GEN']/e:C_C108/e:D_4440", ns))
        {
            desc.AddNote(note.InnerText.Trim());
        }
        var terms = text(m, "e:S_FTX[e:D_4451='AAB']/e:C_C108/e:D_4440");
        var due = date(m.SelectSingleNode("e:G_SG8", ns), "13");
        if ((terms != null) || due.HasValue)
        {
            desc.AddTradePaymentTerms(terms ?? string.Empty, due);
        }
        if (text(m, "e:G_SG8/e:S_PAI/e:C_C534/e:D_4461").StringToNullableEnum<PaymentMeansTypeCodes>() is { } means)
        {
            desc.PaymentMeans = new PaymentMeans { TypeCode = means };
        }

        desc.OrderNo = reference(m, "e:G_SG1", "ON") ?? string.Empty;
        if (reference(m, "e:G_SG1", "CT") is { } contract)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = contract };
        }
        foreach (XmlNode preceding in m.SelectNodes("e:G_SG1[e:S_RFF/e:C_C506/e:D_1153='OI']", ns))
        {
            desc.AddInvoiceReferencedDocument(text(preceding, "e:S_RFF/e:C_C506/e:D_1154"), date(preceding, "384"));
        }
        desc.PaymentReference = reference(m, "e:G_SG1", "PQ") ?? string.Empty;

        foreach (XmlNode group in m.SelectNodes("e:G_SG2", ns))
        {
            var role = text(group, "e:S_NAD/e:D_3035");
            var party = new Party
            {
                Name = text(group, "e:S_NAD/e:C_C080/e:D_3036"),
                Street = text(group, "e:S_NAD/e:C_C059/e:D_3042"),
                Street2 = text(group, "e:S_NAD/e:C_C059/e:D_3042_2"),
                AddressLine3 = text(group, "e:S_NAD/e:C_C059/e:D_3042_3"),
                City = text(group, "e:S_NAD/e:D_3164"),
                CountrySubdivisionName = text(group, "e:S_NAD/e:C_C819/e:D_3228"),
                Postcode = text(group, "e:S_NAD/e:D_3251"),
                Country = text(group, "e:S_NAD/e:D_3207").StringToNullableEnum<CountryCodes>()
            };
            if (text(group, "e:S_NAD/e:C_C082/e:D_3039") is { } globalId)
            {
                party.GlobalID = new GlobalID(text(group, "e:S_NAD/e:C_C082/e:D_1131").StringToNullableEnum<GlobalIDSchemeIdentifiers>(), globalId);
            }
            var legal = group.SelectSingleNode("e:G_SG3/e:S_RFF/e:C_C506[e:D_1153!='VA' and e:D_1153!='AHP' and e:D_1153!='CR' and e:D_1153!='AOU' and e:D_1153!='AVS' and e:D_1153!='AII']", ns);
            if (text(legal, "e:D_1154") is { } legalId)
            {
                party.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(text(legal, "e:D_1153").StringToNullableEnum<GlobalIDSchemeIdentifiers>(), legalId) };
            }

            Contact contact = null;
            var cta = group.SelectSingleNode("e:G_SG5[e:S_CTA/e:D_3139='SU' or e:S_CTA/e:D_3139='PD']", ns);
            if (cta != null)
            {
                contact = new Contact
                {
                    Name = text(cta, "e:S_CTA/e:C_C056/e:D_3412"),
                    PhoneNo = text(cta, "e:S_COM/e:C_C076[e:D_3155='TE']/e:D_3148"),
                    EmailAddress = text(cta, "e:S_COM/e:C_C076[e:D_3155='EM']/e:D_3148")
                };
            }

            var vat = reference(group, "e:G_SG3", "VA");
            var number = reference(group, "e:G_SG3", "AHP");
            if (role == "PE")
            {
                desc.Payee = party;
            }
            else if (role == "DP")
            {
                desc.ShipTo = party;
            }
            else if (role == "LC")
            {
                desc.SellerTaxRepresentative = party;
                if (vat != null)
                {
                    desc.AddSellerTaxRepresentativeTaxRegistration(vat, TaxRegistrationSchemeID.VA);
                }
            }
            else if (role == "SE")
            {
                desc.Seller = party;
                desc.SellerContact = contact;
                if (vat != null)
                {
                    desc.AddSellerTaxRegistration(vat, TaxRegistrationSchemeID.VA);
                }
                if ((number != null) && (number != vat))
                {
                    desc.AddSellerTaxRegistration(number, TaxRegistrationSchemeID.FC);
                }
                var account = group.SelectSingleNode("e:S_FII[e:D_3035='RB']", ns);
                if (text(account, "e:C_C078/e:D_3194") is { } iban)
                {
                    desc.AddCreditorFinancialAccount(iban, text(account, "e:C_C088/e:D_3433"), name: text(account, "e:C_C078/e:D_3192"));
                }
            }
            else if (role == "BY")
            {
                desc.Buyer = party;
                desc.BuyerContact = contact;
                desc.ReferenceOrderNo = reference(group, "e:G_SG3", "CR");
                if ((reference(group, "e:G_SG3", "AVS") ?? reference(group, "e:G_SG3", "AII")) != null)
                {
                    desc.PaymentMeans ??= new PaymentMeans();
                    desc.PaymentMeans.SEPAMandateReference = reference(group, "e:G_SG3", "AVS");
                    desc.PaymentMeans.SEPACreditorIdentifier = reference(group, "e:G_SG3", "AII");
                }
                if (vat != null)
                {
                    desc.AddBuyerTaxRegistration(vat, TaxRegistrationSchemeID.VA);
                }
                if ((number != null) && (number != vat))
                {
                    desc.AddBuyerTaxRegistration(number, TaxRegistrationSchemeID.FC);
                }
            }
        }

        foreach (XmlNode group in m.SelectNodes("e:G_SG16", ns))
        {
            var charge = text(group, "e:S_ALC/e:D_5463") == "C";
            var category = text(group, "e:G_SG22/e:S_TAX/e:D_5305").StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S;
            var percent = amount(group, "e:G_SG22/e:S_TAX/e:C_C243/e:D_5278") ?? 0m;
            var actual = moa(group, "e:G_SG20/e:S_MOA", charge ? "23" : "204") ?? 0m;
            var basis = moa(group, "e:G_SG20/e:S_MOA", "25");
            var share = amount(group, "e:G_SG19/e:S_PCD/e:C_C501/e:D_5482");
            var reason = text(group, "e:S_ALC/e:C_C552/e:D_1230");
            if (charge)
            {
                desc.AddTradeCharge(basis, currency, actual, share, reason, TaxTypes.VAT, category, percent,
                    text(group, "e:S_ALC/e:C_C214/e:D_7161").StringToNullableEnum<ChargeReasonCodes>());
            }
            else
            {
                desc.AddTradeAllowance(basis, currency, actual, share, reason, TaxTypes.VAT, category, percent,
                    text(group, "e:S_ALC/e:C_C552/e:D_5189").StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        foreach (XmlNode row in m.SelectNodes("e:G_SG26", ns))
        {
            var quantity = amount(row, "e:S_QTY/e:C_C186/e:D_6060") ?? 0m;
            var line = desc.AddTradeLineItem(text(row, "e:S_LIN/e:D_1082") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, "e:S_IMD[e:D_7077='F']/e:C_C273/e:D_7008") ?? string.Empty,
                description: text(row, "e:S_IMD[e:D_7077='A']/e:C_C273/e:D_7008"),
                netUnitPrice: amount(row, "e:G_SG29/e:S_PRI/e:C_C509[e:D_5125='AAA']/e:D_5118") ?? 0m,
                grossUnitPrice: amount(row, "e:G_SG29/e:S_PRI/e:C_C509[e:D_5125='AAB']/e:D_5118"),
                unitCode: text(row, "e:S_QTY/e:C_C186/e:D_6411").StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                unitQuantity: amount(row, "e:G_SG29/e:S_PRI/e:C_C509[e:D_5125='AAA']/e:D_5284"),
                billedQuantity: quantity,
                lineTotalAmount: moa(row, "e:G_SG27/e:S_MOA", "203"),
                taxType: TaxTypes.VAT,
                categoryCode: text(row, "e:G_SG34/e:S_TAX/e:D_5305").StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S,
                taxPercent: amount(row, "e:G_SG34/e:S_TAX/e:C_C243/e:D_5278") ?? 0m,
                billingPeriodStart: date(row, "167"),
                billingPeriodEnd: date(row, "168"));
            line.SellerAssignedID = text(row, "e:S_PIA/e:C_C212[e:D_7143='SA']/e:D_7140");
            line.BuyerAssignedID = text(row, "e:S_PIA/e:C_C212[e:D_7143='IN']/e:D_7140");
            if (text(row, "e:S_LIN/e:C_C212/e:D_7140") is { } globalId)
            {
                line.GlobalID = new GlobalID(text(row, "e:S_LIN/e:C_C212/e:D_7143").StringToNullableEnum<GlobalIDSchemeIdentifiers>(), globalId);
            }
            foreach (XmlNode group in row.SelectNodes("e:G_SG39", ns))
            {
                var charge = text(group, "e:S_ALC/e:D_5463") == "C";
                var actual = moa(group, "e:G_SG42/e:S_MOA", charge ? "23" : "204");
                if (!actual.HasValue)
                {
                    continue;
                }
                var basis = moa(group, "e:G_SG42/e:S_MOA", "25");
                var share = amount(group, "e:G_SG41/e:S_PCD/e:C_C501/e:D_5482");
                var reason = text(group, "e:S_ALC/e:C_C552/e:D_1230");
                if (charge)
                {
                    line.AddSpecifiedTradeCharge(currency, basis, actual.Value, share, reason,
                        text(group, "e:S_ALC/e:C_C214/e:D_7161").StringToNullableEnum<ChargeReasonCodes>());
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, basis, actual.Value, share, reason,
                        text(group, "e:S_ALC/e:C_C552/e:D_5189").StringToNullableEnum<AllowanceReasonCodes>());
                }
            }
        }

        var exemptions = m.SelectNodes("e:S_FTX[e:D_4451='AGM']", ns).Cast<XmlNode>().ToList();
        foreach (XmlNode group in m.SelectNodes("e:G_SG52[e:S_TAX/e:C_C241/e:D_5153='VAT']", ns))
        {
            var category = text(group, "e:S_TAX/e:D_5305").StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S;
            var exemption = category is TaxCategoryCodes.S or TaxCategoryCodes.Z ? null : exemptions.FirstOrDefault();
            if (exemption != null)
            {
                exemptions.Remove(exemption);
            }
            desc.AddApplicableTradeTax(moa(group, "e:S_MOA", "125") ?? 0m, amount(group, "e:S_TAX/e:C_C243/e:D_5278") ?? 0m, moa(group, "e:S_MOA", "124") ?? 0m,
                TaxTypes.VAT, category, exemptionReasonCode: text(exemption, "e:C_C107/e:D_4441").StringToNullableEnum<TaxExemptionReasonCodes>(),
                exemptionReason: text(exemption, "e:C_C108/e:D_4440"));
        }

        var totals = "e:G_SG50/e:S_MOA";
        desc.SetTotals(lineTotalAmount: moa(m, totals, "79") ?? 0m,
            chargeTotalAmount: moa(m, totals, "259"),
            allowanceTotalAmount: moa(m, totals, "260"),
            taxBasisAmount: moa(m, totals, "389"),
            taxTotalAmount: moa(m, totals, "176"),
            grandTotalAmount: moa(m, totals, "388"),
            totalPrepaidAmount: moa(m, totals, "113"),
            roundingAmount: moa(m, totals, "366"),
            duePayableAmount: moa(m, totals, "9"));
        return desc;
    } // !Load()
} // !InvoiceDescriptorEslogReader
