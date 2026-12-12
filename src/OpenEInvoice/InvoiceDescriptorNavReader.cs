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
/// Reads the invoice data report of the Hungarian Online Számla system (NAV, InvoiceData 3.0); of a batch the first invoice is read
/// </summary>
internal class InvoiceDescriptorNavReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf("InvoiceData", StringComparison.Ordinal) >= 0 && data.IndexOf(InvoiceDescriptorNavWriter.Data, StringComparison.Ordinal) >= 0;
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
        ns.AddNamespace("d", InvoiceDescriptorNavWriter.Data);
        ns.AddNamespace("base", InvoiceDescriptorNavWriter.Base);
        var root = doc.DocumentElement;
        var invoice = root?.SelectSingleNode("d:invoiceMain//d:invoice[d:invoiceHead]", ns);
        if (invoice == null)
        {
            throw new IllegalStreamException("The NAV invoice data contains no invoice");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var head = invoice.SelectSingleNode("d:invoiceHead", ns);
        var detail = head?.SelectSingleNode("d:invoiceDetail", ns);
        var summary = invoice.SelectSingleNode("d:invoiceSummary", ns);
        var currency = text(detail, "d:currencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.HUF;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "d:invoiceNumber"), date(root, "d:invoiceIssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;

        var reference = invoice.SelectSingleNode("d:invoiceReference", ns);
        var net = number(summary, "d:summaryNormal/d:invoiceNetAmount");
        var gross = number(summary, "d:summaryGrossData/d:invoiceGrossAmount");
        var credit = (reference != null) && ((net < 0m) || (gross < 0m));
        var sign = credit ? -1m : 1m;
        if (reference != null)
        {
            desc.Type = credit ? InvoiceType.CreditNote : InvoiceType.DebitNote;
            desc.AddInvoiceReferencedDocument(text(reference, "d:originalInvoiceNumber"));
            if (long.TryParse(text(reference, "d:modificationIndex"), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                desc.InvoiceCounter = index;
            }
        }
        if (currency != CurrencyCodes.HUF)
        {
            desc.TaxExchangeRate = number(detail, "d:exchangeRate");
        }

        string taxNumber(XmlNode node)
        {
            var id = text(node, "base:taxpayerId");
            if (id == null)
            {
                return null;
            }
            var vatCode = text(node, "base:vatCode");
            var county = text(node, "base:countyCode");
            return (vatCode != null) && (county != null) ? id + "-" + vatCode + "-" + county : id;
        }

        Party party(XmlNode name, XmlNode address)
        {
            var simple = address?.SelectSingleNode("base:simpleAddress", ns);
            var detailed = address?.SelectSingleNode("base:detailedAddress", ns);
            var any = simple ?? detailed;
            var street = simple != null ? text(simple, "base:additionalAddressDetail")
                : string.Join(" ", new[] { "base:streetName", "base:publicPlaceCategory", "base:number" }.Select(x => text(detailed, x)).Where(x => x != null));
            return new Party
            {
                Name = name?.InnerText?.Trim(),
                Street = string.IsNullOrEmpty(street) ? null : street,
                Postcode = text(any, "base:postalCode"),
                City = text(any, "base:city"),
                CountrySubdivisionName = text(any, "base:region"),
                Country = text(any, "base:countryCode")?.StringToNullableEnum<CountryCodes>()
            };
        }

        var supplier = head?.SelectSingleNode("d:supplierInfo", ns);
        desc.Seller = party(supplier?.SelectSingleNode("d:supplierName", ns), supplier?.SelectSingleNode("d:supplierAddress", ns));
        if (taxNumber(supplier?.SelectSingleNode("d:supplierTaxNumber", ns)) is { } sellerTaxNumber)
        {
            desc.AddSellerTaxRegistration(sellerTaxNumber, TaxRegistrationSchemeID.FC);
        }
        if (text(supplier, "d:communityVatNumber") is { } sellerVat)
        {
            desc.AddSellerTaxRegistration(sellerVat, TaxRegistrationSchemeID.VA);
        }
        if (text(supplier, "d:supplierBankAccountNumber") is { } account)
        {
            if (char.IsLetter(account[0]))
            {
                desc.AddCreditorFinancialAccount(account, null);
            }
            else
            {
                desc.AddCreditorFinancialAccount(null, null, account);
            }
        }

        var customer = head?.SelectSingleNode("d:customerInfo", ns);
        var status = text(customer, "d:customerVatStatus") ?? "PRIVATE_PERSON";
        if (status != "PRIVATE_PERSON")
        {
            desc.Buyer = party(customer?.SelectSingleNode("d:customerName", ns), customer?.SelectSingleNode("d:customerAddress", ns));
            if (taxNumber(customer?.SelectSingleNode("d:customerVatData/d:customerTaxNumber", ns)) is { } buyerTaxNumber)
            {
                desc.AddBuyerTaxRegistration(buyerTaxNumber, TaxRegistrationSchemeID.FC);
            }
            if ((text(customer, "d:customerVatData/d:communityVatNumber") ?? text(customer, "d:customerVatData/d:thirdStateTaxId")) is { } buyerVat)
            {
                desc.AddBuyerTaxRegistration(buyerVat, TaxRegistrationSchemeID.VA);
            }
            else if ((status == "OTHER") && (desc.Buyer.Country ?? CountryCodes.HU) == CountryCodes.HU)
            {
                desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization();
            }
        }

        desc.ActualDeliveryDate = date(detail, "d:invoiceDeliveryDate");
        desc.BillingPeriodStart = date(detail, "d:invoiceDeliveryPeriodStart");
        desc.BillingPeriodEnd = date(detail, "d:invoiceDeliveryPeriodEnd");
        var method = text(detail, "d:paymentMethod");
        if (method != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = method switch
                {
                    "CASH" => PaymentMeansTypeCodes.InCash,
                    "TRANSFER" => PaymentMeansTypeCodes.SEPACreditTransfer,
                    "CARD" => PaymentMeansTypeCodes.BankCard,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }
        if (date(detail, "d:paymentDate") is { } due)
        {
            desc.AddTradePaymentTerms(string.Empty, due);
        }
        desc.OrderNo = text(detail, "d:conventionalInvoiceInfo/d:orderNumbers/d:orderNumber") ?? string.Empty;
        if (text(detail, "d:conventionalInvoiceInfo/d:contractNumbers/d:contractNumber") is { } contract)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = contract };
        }
        if (text(detail, "d:conventionalInvoiceInfo/d:deliveryNotes/d:deliveryNote") is { } deliveryNote)
        {
            desc.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument { ID = deliveryNote };
        }

        var taxes = new List<(TaxCategoryCodes Category, decimal Percent, decimal Basis, decimal Tax)>();
        foreach (XmlNode row in invoice.SelectNodes("d:invoiceLines/d:line", ns))
        {
            var normal = row.SelectSingleNode("d:lineAmountsNormal", ns);
            var simplified = row.SelectSingleNode("d:lineAmountsSimplified", ns);
            var vatRate = (normal ?? simplified)?.SelectSingleNode("d:lineVatRate", ns);
            TaxCategoryCodes category;
            decimal percent;
            string exemption = null;
            if (text(vatRate, "d:vatPercentage") is { } percentage)
            {
                (category, percent) = (TaxCategoryCodes.S, Math.Round(decimal.Parse(percentage, NumberStyles.Float, CultureInfo.InvariantCulture) * 100m, 2));
            }
            else if (text(vatRate, "d:vatContent") is { } content)
            {
                var share = decimal.Parse(content, NumberStyles.Float, CultureInfo.InvariantCulture);
                (category, percent) = (TaxCategoryCodes.S, share >= 1m ? 0m : Math.Round(share / (1m - share) * 100m, 0));
            }
            else if (text(vatRate, "d:vatDomesticReverseCharge") == "true")
            {
                (category, percent) = (TaxCategoryCodes.AE, 0m);
            }
            else
            {
                var exempt = vatRate?.SelectSingleNode("d:vatExemption", ns);
                var outOfScope = vatRate?.SelectSingleNode("d:vatOutOfScope", ns);
                var code = text(exempt ?? outOfScope, "d:case");
                category = code switch
                {
                    "KBAET" or "KBAUK" => TaxCategoryCodes.K,
                    "EAM" => TaxCategoryCodes.G,
                    "EUFAD37" or "EUFADE" or "HO" => TaxCategoryCodes.AE,
                    _ when outOfScope != null => TaxCategoryCodes.O,
                    _ => TaxCategoryCodes.E
                };
                percent = 0m;
                exemption = code == null ? text(exempt ?? outOfScope, "d:reason") : code + ": " + text(exempt ?? outOfScope, "d:reason");
            }

            var lineNet = normal != null ? number(normal, "d:lineNetAmountData/d:lineNetAmount")
                : Math.Round(number(simplified, "d:lineGrossAmountSimplified") / (1m + percent / 100m), 2, MidpointRounding.AwayFromZero);
            var lineVat = normal != null ? number(normal, "d:lineVatData/d:lineVatAmount") : number(simplified, "d:lineGrossAmountSimplified") - lineNet;
            var quantity = text(row, "d:quantity") != null ? number(row, "d:quantity") : 1m;
            var discount = normal != null ? number(row, "d:lineDiscountData/d:discountValue") : 0m;
            // the unit price of a simplified invoice includes VAT
            var price = (normal != null) && (text(row, "d:unitPrice") != null) ? number(row, "d:unitPrice") : (quantity != 0m ? (lineNet + discount) / quantity : lineNet + discount);
            var unit = text(row, "d:unitOfMeasure") switch
            {
                "PIECE" => QuantityCodes.C62,
                "KILOGRAM" => QuantityCodes.KGM,
                "TON" => QuantityCodes.TNE,
                "KWH" => QuantityCodes.KWH,
                "DAY" => QuantityCodes.DAY,
                "HOUR" => QuantityCodes.HUR,
                "MINUTE" => QuantityCodes.MIN,
                "MONTH" => QuantityCodes.MON,
                "LITER" => QuantityCodes.LTR,
                "KILOMETER" => QuantityCodes.KMT,
                "CUBIC_METER" => QuantityCodes.MTQ,
                "METER" => QuantityCodes.MTR,
                "LINEAR_METER" => QuantityCodes.LM,
                "CARTON" => QuantityCodes.XCT,
                "PACK" => QuantityCodes.XPK,
                "OWN" => text(row, "d:unitOfMeasureOwn")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                _ => QuantityCodes.C62
            };
            var lineID = text(row, "d:lineModificationReference/d:lineNumberReference") ?? text(row, "d:lineNumber");
            var line = desc.AddTradeLineItem(lineID, text(row, "d:lineDescription") ?? string.Empty,
                netUnitPrice: price,
                unitCode: unit,
                billedQuantity: sign * quantity,
                lineTotalAmount: sign * lineNet,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            if (exemption != null)
            {
                line.TaxExemptionReason = exemption;
            }
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, null, sign * discount, null, text(row, "d:lineDiscountData/d:discountDescription"));
            }
            foreach (XmlNode code in row.SelectNodes("d:productCodes/d:productCode", ns))
            {
                var codeCategory = text(code, "d:productCodeCategory");
                if (codeCategory == "OWN")
                {
                    line.SellerAssignedID = text(code, "d:productCodeOwnValue");
                }
                else if (codeCategory is "VTSZ" or "KN" && text(code, "d:productCodeValue") is { } value)
                {
                    line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, value);
                }
            }
            taxes.Add((category, percent, sign * lineNet, sign * lineVat));
        }

        foreach (var group in taxes.GroupBy(t => (t.Category, t.Percent)))
        {
            desc.AddApplicableTradeTax(group.Sum(t => t.Basis), group.Key.Percent, group.Sum(t => t.Tax), TaxTypes.VAT, group.Key.Category);
        }

        var lineTotal = taxes.Sum(t => t.Basis);
        var taxTotal = taxes.Sum(t => t.Tax);
        var grandTotal = summary?.SelectSingleNode("d:summaryGrossData/d:invoiceGrossAmount", ns) != null ? sign * gross : lineTotal + taxTotal;
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: lineTotal,
            taxTotalAmount: taxTotal,
            grandTotalAmount: grandTotal,
            duePayableAmount: grandTotal);
        return desc;
    } // !Load()
} // !InvoiceDescriptorNavReader
