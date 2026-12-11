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
/// Reads the Taiwanese e-invoice (F0401) and allowance (G0401) of MIG 4.0 and 4.1
/// </summary>
internal class InvoiceDescriptorMigTaiwanReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "urn:GEINV:eInvoiceMessage:[FG]0401:4", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var root = doc.DocumentElement;
        if ((root == null) || !root.NamespaceURI.StartsWith("urn:GEINV:eInvoiceMessage:", StringComparison.Ordinal))
        {
            throw new IllegalStreamException("The document is no Taiwanese e-invoice");
        }
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("t", root.NamespaceURI);

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string day, string time) => DateTime.TryParseExact(day + (time ?? "00:00:00"), "yyyyMMddHH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed) ? parsed : null;

        var allowance = root.LocalName == "Allowance";
        var main = root.SelectSingleNode("t:Main", ns);
        var desc = InvoiceDescriptor.CreateInvoice(text(main, allowance ? "t:AllowanceNumber" : "t:InvoiceNumber"),
            date(text(main, allowance ? "t:AllowanceDate" : "t:InvoiceDate"), text(main, "t:InvoiceTime")) ?? DateTime.MinValue, CurrencyCodes.TWD);
        desc.Profile = Profile.Comfort;
        desc.Type = allowance ? InvoiceType.CreditNote : InvoiceType.Invoice;
        desc.UniversallyUniqueIdentifier = text(main, "t:RandomNumber");
        if (text(main, "t:MainRemark") is { } note)
        {
            desc.AddNote(note);
        }
        if (text(main, "t:RelateNumber") is { } order)
        {
            desc.OrderNo = order;
        }

        (desc.Seller, desc.SellerContact) = _Role(main?.SelectSingleNode("t:Seller", ns), text);
        if (text(main, "t:Seller/t:Identifier") is { } sellerBan)
        {
            desc.AddSellerTaxRegistration(sellerBan, TaxRegistrationSchemeID.VA);
        }
        (desc.Buyer, desc.BuyerContact) = _Role(main?.SelectSingleNode("t:Buyer", ns), text);
        var buyerBan = text(main, "t:Buyer/t:Identifier");
        var consumer = (buyerBan == null) || (buyerBan.Trim('0').Length == 0);
        if (!consumer)
        {
            desc.AddBuyerTaxRegistration(buyerBan, TaxRegistrationSchemeID.VA);
        }

        var amounts = root.SelectSingleNode("t:Amount", ns);
        var rate = text(amounts, "t:TaxRate") != null ? number(amounts, "t:TaxRate") * 100m : 5m;
        var reason = text(main, "t:ZeroTaxRateReason");
        foreach (XmlNode row in root.SelectNodes("t:Details/t:ProductItem", ns))
        {
            var type = text(row, "t:TaxType") ?? "1";
            var (category, percent) = type switch
            {
                "2" => (TaxCategoryCodes.Z, 0m),
                "3" => (TaxCategoryCodes.E, 0m),
                _ => (TaxCategoryCodes.S, allowance ? 5m : rate)
            };
            var factor = consumer && !allowance && (category == TaxCategoryCodes.S) ? 1m + (percent / 100m) : 1m;
            var quantity = number(row, "t:Quantity");
            // the amount of an allowance line is net, while its unit price may include the tax
            var price = allowance && (quantity != 0m) && (number(row, "t:UnitPrice") * quantity != number(row, "t:Amount"))
                ? number(row, "t:Amount") / quantity : number(row, "t:UnitPrice");
            var line = desc.AddTradeLineItem(text(row, allowance ? "t:AllowanceSequenceNumber" : "t:SequenceNumber") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, allowance ? "t:OriginalDescription" : "t:Description") ?? string.Empty,
                description: text(row, "t:Remark"),
                netUnitPrice: Math.Round(price / factor, 7, MidpointRounding.AwayFromZero),
                unitCode: QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: Math.Round(number(row, "t:Amount") / factor, 2, MidpointRounding.AwayFromZero),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            line.SellerAssignedID = text(row, "t:RelateNumber");
            if (category == TaxCategoryCodes.Z)
            {
                line.TaxExemptionReason = reason;
            }
            if (allowance && (text(row, "t:OriginalInvoiceNumber") is { } original)
                && !desc.GetInvoiceReferencedDocuments().Any(r => r.ID == original))
            {
                desc.AddInvoiceReferencedDocument(original, date(text(row, "t:OriginalInvoiceDate"), null));
            }
        }

        if (allowance)
        {
            var net = number(amounts, "t:TotalAmount");
            var tax = number(amounts, "t:TaxAmount");
            foreach (var group in desc.GetTradeLineItems().GroupBy(l => l.TaxCategoryCode ?? TaxCategoryCodes.S))
            {
                var basis = group.Sum(l => l.LineTotalAmount ?? 0m);
                desc.AddApplicableTradeTax(basis, group.Key == TaxCategoryCodes.S ? 5m : 0m, group.Key == TaxCategoryCodes.S ? tax : 0m, TaxTypes.VAT, group.Key);
            }
            desc.SetTotals(lineTotalAmount: net, taxBasisAmount: net, taxTotalAmount: tax, grandTotalAmount: net + tax, duePayableAmount: net + tax);
            return desc;
        }

        var sales = number(amounts, "t:SalesAmount");
        var taxAmount = number(amounts, "t:TaxAmount");
        var salesBasis = consumer ? Math.Round(sales / (1m + (rate / 100m)), 0, MidpointRounding.AwayFromZero) : sales;
        var salesTax = consumer ? sales - salesBasis : taxAmount;
        var free = number(amounts, "t:FreeTaxSalesAmount");
        var zero = number(amounts, "t:ZeroTaxSalesAmount");
        if ((sales != 0m) || (salesTax != 0m))
        {
            desc.AddApplicableTradeTax(salesBasis, rate, salesTax, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if (zero != 0m)
        {
            desc.AddApplicableTradeTax(zero, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        }
        if (free != 0m)
        {
            desc.AddApplicableTradeTax(free, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        var total = number(amounts, "t:TotalAmount");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: salesBasis + free + zero,
            taxTotalAmount: salesTax,
            grandTotalAmount: total,
            duePayableAmount: total);
        return desc;
    } // !Load()


    private static (Party, Contact) _Role(XmlNode node, Func<XmlNode, string, string> text)
    {
        if (node == null)
        {
            return (null, null);
        }
        var party = new Party { Name = text(node, "t:Name"), Street = text(node, "t:Address"), Country = CountryCodes.TW };
        var contact = new Contact { Name = text(node, "t:PersonInCharge"), PhoneNo = text(node, "t:TelephoneNumber"), EmailAddress = text(node, "t:EmailAddress") };
        return (party, (contact.Name ?? contact.PhoneNo ?? contact.EmailAddress) != null ? contact : null);
    } // !_Role()
} // !InvoiceDescriptorMigTaiwanReader
