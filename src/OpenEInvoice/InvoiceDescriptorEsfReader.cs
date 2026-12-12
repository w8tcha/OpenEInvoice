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
/// Reads the first InvoiceV2 of an import container of the Kazakh electronic invoice (ESF)
/// </summary>
internal class InvoiceDescriptorEsfReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "<(\\w+:)?invoiceContainer\\b", RegexOptions.None, TimeSpan.FromSeconds(1))
            && Regex.IsMatch(data, "[\"']v2\\.esf[\"']", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("v2", InvoiceDescriptorEsfWriter.InvoiceNs);
        var invoice = doc.SelectSingleNode("//v2:invoice", ns) ?? throw new IllegalStreamException("The document holds no ESF of version 2");

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => DateTime.TryParseExact(value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var set = invoice.SelectSingleNode("productSet", ns);
        var products = invoice.SelectNodes("productSet/products/product", ns).Cast<XmlNode>().ToList();
        var total = number(set, "totalPriceWithoutTax");
        var kind = text(invoice, "invoiceType");
        // an additional ESF lowers the turnover with negative amounts
        var negative = (total < 0m) || ((total == 0m) && products.Any(p => number(p, "priceWithoutTax") < 0m));
        var sign = negative ? -1m : 1m;

        var currency = text(set, "currencyCode").StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.KZT;
        var desc = InvoiceDescriptor.CreateInvoice(text(invoice, "num"), date(text(invoice, "date")) ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = kind switch
        {
            "ADDITIONAL_INVOICE" => negative ? InvoiceType.CreditNote : InvoiceType.DebitNote,
            "FIXED_INVOICE" => InvoiceType.Correction,
            _ => InvoiceType.Invoice
        };
        desc.ActualDeliveryDate = date(text(invoice, "turnoverDate"));
        if (text(set, "currencyRate") != null)
        {
            desc.TaxExchangeRate = number(set, "currencyRate");
        }
        if (text(invoice, "addInf") is { } note)
        {
            desc.AddNote(note);
        }
        if (text(invoice, "relatedInvoice/num") is { } related)
        {
            desc.AddInvoiceReferencedDocument(related, date(text(invoice, "relatedInvoice/date")));
        }
        if (text(invoice, "deliveryTerm/contractNum") is { } contract)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = contract, IssueDateTime = date(text(invoice, "deliveryTerm/contractDate")) };
        }

        var seller = invoice.SelectSingleNode("sellers/seller", ns);
        desc.Seller = new Party
        {
            Name = text(seller, "name"),
            Street = text(seller, "address"),
            Country = text(seller, "countryCode").StringToNullableEnum<CountryCodes>() ?? CountryCodes.KZ
        };
        if (text(seller, "tin") is { } sellerTin)
        {
            desc.AddSellerTaxRegistration(sellerTin, TaxRegistrationSchemeID.VA);
        }
        if (text(invoice, "operatorFullname") is { } operatorName)
        {
            desc.SellerContact = new Contact { Name = operatorName };
        }
        if (text(seller, "iik") is { } iik)
        {
            desc.AddCreditorFinancialAccount(iik, text(seller, "bik"), bankName: text(seller, "bank"));
        }

        var customer = invoice.SelectSingleNode("customers/customer", ns);
        desc.Buyer = new Party
        {
            Name = text(customer, "name"),
            Street = text(customer, "address"),
            Country = text(customer, "countryCode").StringToNullableEnum<CountryCodes>() ?? CountryCodes.KZ
        };
        if (text(customer, "tin") is { } buyerTin)
        {
            desc.AddBuyerTaxRegistration(buyerTin, TaxRegistrationSchemeID.VA);
        }

        foreach (var product in products)
        {
            var net = sign * number(product, "priceWithoutTax");
            var quantity = text(product, "quantity") != null ? Math.Abs(number(product, "quantity")) : 1m;
            var price = text(product, "unitPrice") != null ? Math.Abs(number(product, "unitPrice")) : (quantity != 0m ? net / quantity : net);
            var rate = text(product, "ndsRate");
            var (category, percent) = rate == null ? (TaxCategoryCodes.E, 0m)
                : number(product, "ndsRate") == 0m ? (TaxCategoryCodes.Z, 0m) : (TaxCategoryCodes.S, number(product, "ndsRate"));
            var unit = text(product, "unitNomenclature");
            var line = desc.AddTradeLineItem((desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(product, "description") ?? text(product, "tnvedName") ?? string.Empty,
                netUnitPrice: price,
                unitCode: InvoiceDescriptorEsfWriter.Units.FirstOrDefault(u => u.Unit == unit).Unit != null
                    ? InvoiceDescriptorEsfWriter.Units.First(u => u.Unit == unit).Code : QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            if (text(product, "unitCode") is { } hs)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, hs, text(product, "tnvedName"));
            }
        }

        foreach (var group in products.GroupBy(p => text(p, "ndsRate")))
        {
            var basis = group.Sum(p => sign * number(p, "priceWithoutTax"));
            var tax = group.Sum(p => sign * number(p, "ndsAmount"));
            var percent = group.Key == null ? 0m : decimal.Parse(group.Key, NumberStyles.Float, CultureInfo.InvariantCulture);
            var category = group.Key == null ? TaxCategoryCodes.E : percent == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S;
            desc.AddApplicableTradeTax(basis, percent, tax, TaxTypes.VAT, category);
        }

        var vat = sign * number(set, "totalNdsAmount");
        var gross = sign * number(set, "totalPriceWithTax");
        desc.SetTotals(lineTotalAmount: sign * total,
            taxBasisAmount: sign * total,
            taxTotalAmount: vat,
            grandTotalAmount: gross,
            duePayableAmount: gross);
        return desc;
    } // !Load()
} // !InvoiceDescriptorEsfReader
