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
/// Reads the JSON document of Pakistani FBR Digital Invoicing (sale invoice or debit note)
/// </summary>
internal class InvoiceDescriptorFbrDiReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.TrimStart().StartsWith("{", StringComparison.Ordinal) && data.Contains("\"sellerNTNCNIC\"") && data.Contains("\"items\"");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var root = JsonOutput.Read(stream).DocumentElement;

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        var desc = InvoiceDescriptor.CreateInvoice(string.Empty, DateTime.MinValue, CurrencyCodes.PKR);
        desc.InvoiceDate = DateTime.TryParseExact(text(root, "invoiceDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
        desc.Profile = Profile.Comfort;
        desc.Type = string.Equals(text(root, "invoiceType"), "Debit Note", StringComparison.OrdinalIgnoreCase) ? InvoiceType.DebitNote : InvoiceType.Invoice;
        if (text(root, "invoiceRefNo") is { } reference)
        {
            desc.AddInvoiceReferencedDocument(reference);
        }
        desc.Seller = new Party { Name = text(root, "sellerBusinessName"), CountrySubdivisionName = text(root, "sellerProvince"), Street = text(root, "sellerAddress"), Country = CountryCodes.PK };
        if (text(root, "sellerNTNCNIC") is { } seller)
        {
            desc.AddSellerTaxRegistration(seller, TaxRegistrationSchemeID.FC);
        }
        desc.Buyer = new Party { Name = text(root, "buyerBusinessName"), CountrySubdivisionName = text(root, "buyerProvince"), Street = text(root, "buyerAddress"), Country = CountryCodes.PK };
        if ((text(root, "buyerNTNCNIC") is { } buyer) && !string.Equals(text(root, "buyerRegistrationType"), "Unregistered", StringComparison.OrdinalIgnoreCase))
        {
            desc.AddBuyerTaxRegistration(buyer, TaxRegistrationSchemeID.FC);
        }

        var no = 0;
        decimal lineTotal = 0m, taxTotal = 0m, withheldTotal = 0m;
        foreach (XmlNode row in root.SelectNodes("items/item"))
        {
            no++;
            var quantity = number(row, "quantity");
            var value = number(row, "valueSalesExcludingST");
            var discount = number(row, "discount");
            var rate = text(row, "rate") ?? "0%";
            var saleType = text(row, "saleType");
            var match = Regex.Match(rate, @"^\s*([0-9]+(\.[0-9]+)?)\s*%", RegexOptions.None, TimeSpan.FromSeconds(1));
            var percent = match.Success ? decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0m;
            TaxCategoryCodes category;
            if (string.Equals(saleType, InvoiceDescriptorFbrDiWriter.ExemptGoods, StringComparison.OrdinalIgnoreCase) || rate.StartsWith("Exempt", StringComparison.OrdinalIgnoreCase))
            {
                category = TaxCategoryCodes.E;
            }
            else
            {
                category = percent == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S;
            }
            var unitName = text(row, "uoM");
            var unit = InvoiceDescriptorFbrDiWriter.Units.Where(u => string.Equals(u.Name, unitName, StringComparison.OrdinalIgnoreCase)).Select(u => (QuantityCodes?)u.Code).FirstOrDefault();
            var line = desc.AddTradeLineItem(no.ToString(CultureInfo.InvariantCulture), text(row, "productDescription") ?? string.Empty,
                netUnitPrice: quantity == 0m ? 0m : (value + discount) / quantity,
                unitCode: unit ?? QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: value,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            if (text(row, "hsCode") is { } hs)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, hs);
            }
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.PKR, null, discount, null, null);
            }

            // the DI fields without equivalent are kept as product characteristics, the defaults are not
            if (unit == null)
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorFbrDiWriter.UnitName, unitName);
            }
            if (!string.Equals(rate, InvoiceDescriptorFbrDiWriter.DefaultRate(category, percent), StringComparison.Ordinal))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorFbrDiWriter.Rate, rate);
            }
            if ((saleType != null) && !string.Equals(saleType, InvoiceDescriptorFbrDiWriter.DefaultSaleType(category, percent), StringComparison.Ordinal))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorFbrDiWriter.SaleType, saleType);
            }
            foreach (var name in new[] { InvoiceDescriptorFbrDiWriter.SroScheduleNo, InvoiceDescriptorFbrDiWriter.SroItemSerialNo })
            {
                if (text(row, name) is { } sro)
                {
                    line.AddApplicableProductCharacteristic(name, sro);
                }
            }
            var fixedValue = number(row, InvoiceDescriptorFbrDiWriter.FixedNotifiedValue);
            if (fixedValue != 0m)
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorFbrDiWriter.FixedNotifiedValue, fixedValue.ToString(CultureInfo.InvariantCulture));
            }

            var others = new[] { ("furtherTax", InvoiceDescriptorFbrDiWriter.FurtherTax), ("extraTax", InvoiceDescriptorFbrDiWriter.ExtraTax), ("fedPayable", InvoiceDescriptorFbrDiWriter.Fed) };
            foreach (var (field, scheme) in others)
            {
                var amount = number(row, field);
                if (amount != 0m)
                {
                    line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = scheme, TaxAmount = amount });
                    taxTotal += amount;
                }
            }
            var withheld = number(row, "salesTaxWithheldAtSource");
            if (withheld != 0m)
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, SchemeName = InvoiceDescriptorFbrDiWriter.Withheld, TaxAmount = withheld, Withheld = true });
                withheldTotal += withheld;
            }
            lineTotal += value;
            taxTotal += number(row, "salesTaxApplicable");
        }

        var rows = root.SelectNodes("items/item").Cast<XmlNode>().Zip(desc.GetTradeLineItems(), (row, line) => (row, line)).ToList();
        foreach (var group in rows.GroupBy(p => (p.line.TaxCategoryCode ?? TaxCategoryCodes.S, p.line.TaxPercent)))
        {
            desc.AddApplicableTradeTax(group.Sum(p => p.line.LineTotalAmount ?? 0m), group.Key.TaxPercent, group.Sum(p => number(p.row, "salesTaxApplicable")), TaxTypes.VAT, group.Key.Item1);
        }
        desc.SetTotals(lineTotalAmount: lineTotal, taxBasisAmount: lineTotal, taxTotalAmount: taxTotal, grandTotalAmount: lineTotal + taxTotal,
            duePayableAmount: lineTotal + taxTotal - withheldTotal);
        return desc;
    } // !Load()
} // !InvoiceDescriptorFbrDiReader
