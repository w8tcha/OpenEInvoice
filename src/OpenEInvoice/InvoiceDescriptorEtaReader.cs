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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Egyptian electronic invoice of the ETA (JSON document type version 1.0), also the first document of a submission
/// </summary>
internal class InvoiceDescriptorEtaReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.TrimStart().StartsWith("{", StringComparison.Ordinal) && data.Contains("\"documentTypeVersion\"") && data.Contains("\"taxpayerActivityCode\"");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        XmlNode root = JsonOutput.Read(stream).DocumentElement;
        root = root.SelectSingleNode("documents/item") ?? root;

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        var issued = DateTime.TryParse(text(root, "dateTimeIssued"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dateTime) ? dateTime : DateTime.MinValue;
        var firstLine = root.SelectSingleNode("invoiceLines/item");
        var currency = text(firstLine, "unitValue/currencySold")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EGP;
        var rate = currency == CurrencyCodes.EGP ? 1m : number(firstLine, "unitValue/currencyExchangeRate");
        // amounts are converted into the currency sold when it is not EGP
        decimal convert(decimal amount) => (rate is 0m or 1m) ? amount : Math.Round(amount / rate, 5, MidpointRounding.AwayFromZero);

        var desc = InvoiceDescriptor.CreateInvoice(text(root, "internalID") ?? text(root, "internalId"), issued.Date, currency);
        desc.Profile = Profile.Comfort;
        desc.InvoiceIssueTime = issued.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        desc.Type = text(root, "documentType")?.ToLowerInvariant() switch
        {
            "c" => InvoiceType.CreditNote,
            "d" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        if (currency != CurrencyCodes.EGP)
        {
            desc.TaxCurrency = CurrencyCodes.EGP;
            desc.TaxExchangeRate = rate;
        }
        desc.SellerActivityCode = text(root, "taxpayerActivityCode");
        if (text(root, "purchaseOrderReference") is { } order)
        {
            desc.OrderNo = order;
        }
        foreach (XmlNode reference in root.SelectNodes("references/item"))
        {
            desc.AddInvoiceReferencedDocument(reference.InnerText.Trim());
        }
        if (DateTime.TryParseExact(text(root, "serviceDeliveryDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var delivery))
        {
            desc.ActualDeliveryDate = delivery;
        }

        var issuer = root.SelectSingleNode("issuer");
        desc.Seller = _ReadParty(issuer, text);
        desc.Seller.BranchID = text(issuer, "address/branchID") ?? text(issuer, "address/branchId");
        if (text(issuer, "id") is { } issuerID)
        {
            desc.AddSellerTaxRegistration(issuerID, TaxRegistrationSchemeID.VA);
        }
        var receiver = root.SelectSingleNode("receiver");
        desc.Buyer = _ReadParty(receiver, text);
        switch (text(receiver, "type"))
        {
            case "B" when text(receiver, "id") is { } receiverID:
                desc.AddBuyerTaxRegistration(receiverID, TaxRegistrationSchemeID.VA);
                break;
            case "F" when text(receiver, "id") is { } foreignID:
                desc.AddBuyerTaxRegistration(foreignID, TaxRegistrationSchemeID.VA);
                break;
            case "P" when text(receiver, "id") is { } nationalID:
                desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, nationalID);
                break;
        }

        if (root.SelectSingleNode("payment") is { } payment)
        {
            if ((text(payment, "bankAccountIBAN") ?? text(payment, "bankAccountNo")) != null)
            {
                desc.AddCreditorFinancialAccount(text(payment, "bankAccountIBAN") ?? string.Empty, text(payment, "swiftCode"), id: text(payment, "bankAccountNo"), bankName: text(payment, "bankName"));
            }
            if (text(payment, "terms") is { } terms)
            {
                desc.AddTradePaymentTerms(terms);
            }
        }

        var no = 0;
        foreach (XmlNode row in root.SelectNodes("invoiceLines/item"))
        {
            no++;
            var vat = row.SelectSingleNode("taxableItems/item[taxType='T1']");
            var vatRate = number(vat, "rate");
            var subtype = text(vat, "subType");
            var itemType = text(row, "itemType");
            var code = text(row, "itemCode");
            var unitPrice = currency == CurrencyCodes.EGP ? number(row, "unitValue/amountEGP") : number(row, "unitValue/amountSold");
            var line = desc.AddTradeLineItem(no.ToString(CultureInfo.InvariantCulture), text(row, "description") ?? string.Empty,
                netUnitPrice: unitPrice,
                unitCode: text(row, "unitType") is "EA" ? QuantityCodes.H87 : text(row, "unitType")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.H87,
                billedQuantity: number(row, "quantity"),
                lineTotalAmount: convert(number(row, "netTotal")),
                taxType: TaxTypes.VAT,
                categoryCode: subtype switch
                {
                    "V001" => TaxCategoryCodes.G,
                    "V002" => TaxCategoryCodes.Z,
                    "V003" or "V005" or "V006" or "V007" or "V008" => TaxCategoryCodes.E,
                    "V004" => TaxCategoryCodes.O,
                    _ => vatRate == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S
                },
                taxPercent: vatRate,
                id: itemType == "GS1" && code != null ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, code) : null,
                sellerAssignedID: itemType == "EGS" ? code : text(row, "internalCode") ?? string.Empty);
            if (number(row, "discount/amount") is var discount && discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, convert(number(row, "salesTotal")), convert(discount), "Discount");
            }
            foreach (XmlNode withholding in row.SelectNodes("taxableItems/item[taxType='T4']"))
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = TaxTypes.IND,
                    SchemeName = text(withholding, "subType"),
                    CategoryCode = TaxCategoryCodes.S,
                    Percent = number(withholding, "rate"),
                    TaxAmount = convert(number(withholding, "amount")),
                    Withheld = true
                });
            }
        }

        // VAT breakdown by category and rate
        foreach (var group in desc.GetTradeLineItems().GroupBy(l => (l.TaxCategoryCode ?? TaxCategoryCodes.S, l.TaxPercent)))
        {
            var basis = group.Sum(l => l.LineTotalAmount ?? 0m);
            var amount = root.SelectNodes("invoiceLines/item").Cast<XmlNode>().Zip(desc.GetTradeLineItems(), (row, line) => (row, line))
                .Where(p => group.Contains(p.line)).Sum(p => convert(number(p.row.SelectSingleNode("taxableItems/item[taxType='T1']"), "amount")));
            desc.AddApplicableTradeTax(basis, group.Key.TaxPercent, amount, TaxTypes.VAT, group.Key.Item1);
        }

        var lineTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var vatTotal = convert(root.SelectNodes("taxTotals/item[taxType='T1']/amount").Cast<XmlNode>().Sum(n => decimal.TryParse(n.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0m));
        var total = convert(number(root, "totalAmount"));
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: lineTotal,
            taxTotalAmount: vatTotal,
            grandTotalAmount: lineTotal + vatTotal,
            duePayableAmount: total);
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, Func<XmlNode, string, string> text)
    {
        var address = node?.SelectSingleNode("address");
        return new Party
        {
            Name = text(node, "name"),
            Country = text(address, "country")?.StringToNullableEnum<CountryCodes>(),
            CountrySubdivisionName = text(address, "governate"),
            City = text(address, "regionCity"),
            Street = text(address, "street"),
            BuildingNumber = text(address, "buildingNumber"),
            Postcode = text(address, "postalCode"),
            Street2 = text(address, "additionalInformation")
        };
    } // !_ReadParty()
} // !InvoiceDescriptorEtaReader
