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
/// Reads the Tunisian e-invoice TEIF 1.8.x (Tunisie TradeNet, El Fatoora), signed or not
/// </summary>
internal class InvoiceDescriptorTeifReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "<TEIF\\b[^>]*\\bcontrolingAgency=", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var body = doc.SelectSingleNode("/TEIF/InvoiceBody") ?? throw new IllegalStreamException("The document is no TEIF invoice");

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        static decimal? moa(XmlNode node, string path, string code) => number(node, $"{path}/Moa[@amountTypeCode='{code}']/Amount");
        static DateTime? parse(string value) => DateTime.TryParseExact(value, ["ddMMyy", "ddMMyyyy", "ddMMyyHHmm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        static DateTime? date(XmlNode node, string function) => parse(text(node, $"DateText[@functionCode='{function}']"));

        var dtm = body.SelectSingleNode("Dtm");
        var desc = InvoiceDescriptor.CreateInvoice(text(body, "Bgm/DocumentIdentifier"), date(dtm, "I-31") ?? DateTime.MinValue, CurrencyCodes.TND);
        desc.Profile = Profile.Comfort;
        desc.Type = text(body, "Bgm/DocumentType/@code") == "I-12" ? InvoiceType.CreditNote : InvoiceType.Invoice;
        var period = text(dtm, "DateText[@functionCode='I-36']")?.Split('-');
        if (period?.Length == 2)
        {
            desc.BillingPeriodStart = parse(period[0]);
            desc.BillingPeriodEnd = parse(period[1]);
        }

        foreach (XmlNode reference in body.SelectNodes("Bgm/DocumentReferences/DocumentReference"))
        {
            var value = text(reference, "Reference");
            var referenceDate = parse(text(reference, "ReferenceDate/DateText"));
            switch (text(reference, "Reference/@refID"))
            {
                case "I-89":
                    desc.AddInvoiceReferencedDocument(value, referenceDate);
                    break;
                case "I-83":
                    desc.SetBuyerOrderReferenceDocument(value, referenceDate);
                    break;
                case "I-84":
                    desc.SetDespatchAdviceReferencedDocument(value, referenceDate);
                    break;
            }
        }

        foreach (XmlNode partner in body.SelectNodes("PartnerSection/PartnerDetails"))
        {
            var function = partner.Attributes?["functionCode"]?.Value;
            var party = new Party
            {
                Name = text(partner, "Nad/PartnerName"),
                Street = text(partner, "Nad/PartnerAdresses/Street"),
                City = text(partner, "Nad/PartnerAdresses/CityName"),
                Postcode = text(partner, "Nad/PartnerAdresses/PostalCode"),
                Country = text(partner, "Nad/PartnerAdresses/Country").StringToNullableEnum<CountryCodes>()
            };
            if ((party.Street == null) && (party.City == null))
            {
                party.Street = text(partner, "Nad/PartnerAdresses/AdressDescription");
            }
            if (text(partner, "RffSection/Reference[@refID='I-815']") is { } register)
            {
                party.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, register) };
            }
            Contact contact = null;
            foreach (XmlNode cta in partner.SelectNodes("CtaSection"))
            {
                contact ??= new Contact { Name = text(cta, "Contact/ContactName") };
                var address = text(cta, "Communication/ComAdress");
                switch (text(cta, "Communication/ComMeansType"))
                {
                    case "I-101":
                        contact.PhoneNo ??= address;
                        break;
                    case "I-102":
                        contact.FaxNo ??= address;
                        break;
                    case "I-103":
                        contact.EmailAddress ??= address;
                        break;
                }
            }
            var id = text(partner, "Nad/PartnerIdentifier");
            if (function is "I-62" or "I-63" or "I-66")
            {
                if (desc.Seller != null)
                {
                    continue;
                }
                desc.Seller = party;
                desc.SellerContact = contact;
                if (id != null)
                {
                    desc.AddSellerTaxRegistration(id, TaxRegistrationSchemeID.FC);
                }
            }
            else if (function is "I-64" or "I-61" or "I-65")
            {
                if (desc.Buyer != null)
                {
                    continue;
                }
                desc.Buyer = party;
                desc.BuyerContact = contact;
                if (id != null)
                {
                    desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.FC);
                }
            }
        }

        var payment = body.SelectSingleNode("PytSection");
        var terms = string.Join(" ", payment?.SelectNodes("PytSectionDetails/Pyt/PaymentTearmsDescription").Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(t => t.Length > 0) ?? []);
        var due = date(dtm, "I-32");
        if ((terms.Length > 0) || due.HasValue)
        {
            desc.AddTradePaymentTerms(terms, due);
        }
        if (text(payment, "PytSectionDetails/PytPai/PaiMeansCode") is { } means)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = means switch
                {
                    "I-131" => PaymentMeansTypeCodes.InCash,
                    "I-132" => PaymentMeansTypeCodes.Cheque,
                    "I-133" => PaymentMeansTypeCodes.CertifiedCheque,
                    "I-134" => PaymentMeansTypeCodes.DirectDebit,
                    "I-135" or "I-136" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    _ => PaymentMeansTypeCodes.InstrumentNotDefined
                }
            };
        }
        foreach (XmlNode fii in payment?.SelectNodes("PytSectionDetails/PytFii[@functionCode='I-142']")?.Cast<XmlNode>() ?? [])
        {
            if (text(fii, "AccountHolder/AccountNumber") is { } account)
            {
                desc.AddCreditorFinancialAccount(account, text(fii, "InstitutionIdentification/@nameCode"), bankName: text(fii, "InstitutionIdentification/InstitutionName"),
                    name: text(fii, "AccountHolder/OwnerIdentifier"));
            }
        }

        foreach (XmlNode note in body.SelectNodes("Ftx/FreeTextDetail/FreeTexts"))
        {
            desc.AddNote(note.InnerText.Trim());
        }

        foreach (XmlNode row in body.SelectNodes("LinSection/Lin"))
        {
            var quantity = number(row, "LinQty/Quantity") ?? 0m;
            var total = moa(row, "LinMoa/MoaDetails", "I-171") ?? moa(row, "LinMoa/MoaDetails", "I-188");
            var price = moa(row, "LinMoa/MoaDetails", "I-183") ?? ((quantity != 0m) && total.HasValue ? total.Value / quantity : 0m);
            var rate = number(row, "LinTax/TaxDetails/TaxRate") ?? 0m;
            // some writers give the amount before the line discount
            var percentage = number(row, "LinAlc/Pcd/Percentage") ?? 0m;
            if ((percentage > 0m) && total.HasValue && (Math.Round(price * quantity, 3, MidpointRounding.AwayFromZero) == total.Value))
            {
                total = Math.Round(total.Value * (100m - percentage) / 100m, 3, MidpointRounding.AwayFromZero);
            }
            var line = desc.AddTradeLineItem(text(row, "ItemIdentifier") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, "LinImd/ItemDescription") ?? string.Empty,
                description: text(row, "LinFtx/FreeTextDetail/FreeTexts"),
                netUnitPrice: price,
                unitCode: text(row, "LinQty/Quantity/@measurementUnit").StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: total,
                taxType: TaxTypes.VAT,
                categoryCode: rate == 0m ? TaxCategoryCodes.E : TaxCategoryCodes.S,
                taxPercent: rate);
            line.SellerAssignedID = text(row, "LinImd/ItemCode");
            var allowance = Math.Round((price * quantity) - (total ?? (price * quantity)), 3, MidpointRounding.AwayFromZero);
            if (allowance > 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.TND, Math.Round(price * quantity, 3, MidpointRounding.AwayFromZero), allowance,
                    number(row, "LinAlc/Pcd/Percentage"), text(row, "LinAlc/Alc/SpecialServices"));
            }
        }

        var taxBasis = 0m;
        foreach (XmlNode details in body.SelectNodes("InvoiceTax/InvoiceTaxDetails"))
        {
            var code = text(details, "Tax/TaxTypeName/@code");
            var amount = moa(details, "AmountDetails", "I-178") ?? 0m;
            if (code == "I-1601")
            {
                desc.AddTradeCharge(null, CurrencyCodes.TND, amount, text(details, "Tax/TaxTypeName") ?? "Droit de timbre", TaxTypes.BOL, TaxCategoryCodes.O, 0m);
            }
            else if (code == "I-1602")
            {
                var rate = number(details, "Tax/TaxDetails/TaxRate") ?? 0m;
                var basis = moa(details, "AmountDetails", "I-177") ?? 0m;
                // some invoices swap basis (I-177) and amount (I-178)
                if ((rate > 0m) && (Math.Abs((basis * rate / 100m) - amount) > 0.01m) && (Math.Abs((amount * rate / 100m) - basis) <= 0.01m))
                {
                    (basis, amount) = (amount, basis);
                }
                taxBasis += basis;
                desc.AddApplicableTradeTax(basis, rate, amount, TaxTypes.VAT, rate == 0m ? TaxCategoryCodes.E : TaxCategoryCodes.S);
            }
        }

        var totals = "InvoiceMoa/AmountDetails";
        var lineTotal = moa(body, totals, "I-176") ?? desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var stamps = desc.GetTradeCharges().Sum(c => c.ActualAmount);
        var grand = moa(body, totals, "I-180");
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: stamps != 0m ? stamps : null,
            taxBasisAmount: moa(body, totals, "I-182") ?? taxBasis,
            taxTotalAmount: moa(body, totals, "I-181") ?? desc.Taxes.Sum(t => t.TaxAmount),
            grandTotalAmount: grand,
            duePayableAmount: grand);
        return desc;
    } // !Load()
} // !InvoiceDescriptorTeifReader
