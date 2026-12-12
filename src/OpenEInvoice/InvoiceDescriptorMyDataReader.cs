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
/// Reads the Greek myDATA invoice of the Independent Authority for Public Revenue (AADE): an InvoicesDoc as transmitted, or a RequestedDoc as returned by RequestDocs and RequestTransmittedDocs; the first invoice of the document is read
/// </summary>
internal class InvoiceDescriptorMyDataReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorMyDataWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?(InvoicesDoc|RequestedDoc)[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1))
            && Regex.IsMatch(data, @"<(\w+:)?invoice[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("inv", InvoiceDescriptorMyDataWriter.Ns);
        ns.AddNamespace("icls", InvoiceDescriptorMyDataWriter.Icls);
        var invoice = doc.SelectSingleNode("//inv:invoice", ns);
        if (invoice == null)
        {
            throw new IllegalStreamException("The myDATA document contains no invoice");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        var header = invoice.SelectSingleNode("inv:invoiceHeader", ns);
        var series = text(header, "inv:series");
        var aa = text(header, "inv:aa");
        var invoiceNo = (series == null) || (series == "0") ? aa : series + "-" + aa;
        var issueDate = DateTime.TryParseExact(text(header, "inv:issueDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : DateTime.MinValue;
        var currency = text(header, "inv:currency")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EUR;
        var desc = InvoiceDescriptor.CreateInvoice(invoiceNo, issueDate, currency);
        desc.Profile = Profile.Comfort;
        var type = text(header, "inv:invoiceType") ?? "1.1";
        desc.BusinessProcess = type;
        desc.Type = type is "5.1" or "5.2" or "11.4" ? InvoiceType.CreditNote : InvoiceType.Invoice;
        if (text(header, "inv:exchangeRate") != null)
        {
            desc.TaxExchangeRate = number(header, "inv:exchangeRate");
        }
        foreach (XmlNode mark in header.SelectNodes("inv:correlatedInvoices", ns))
        {
            desc.AddInvoiceReferencedDocument(mark.InnerText.Trim());
        }

        Party party(XmlNode node, Action<string> addTaxRegistration)
        {
            if (node == null)
            {
                return null;
            }
            var country = text(node, "inv:country")?.StringToNullableEnum<CountryCodes>();
            var branch = text(node, "inv:branch");
            if (text(node, "inv:vatNumber") is { } vatNumber)
            {
                addTaxRegistration(country == CountryCodes.GR ? "EL" + vatNumber : vatNumber);
            }
            return new Party
            {
                Name = text(node, "inv:name"),
                Street = text(node, "inv:address/inv:street"),
                Postcode = text(node, "inv:address/inv:postalCode"),
                City = text(node, "inv:address/inv:city"),
                Country = country,
                BranchID = (branch == null) || (branch == "0") ? null : branch
            };
        }

        desc.Seller = party(invoice.SelectSingleNode("inv:issuer", ns), no => desc.AddSellerTaxRegistration(no, TaxRegistrationSchemeID.VA));
        desc.Buyer = party(invoice.SelectSingleNode("inv:counterpart", ns), no => desc.AddBuyerTaxRegistration(no, TaxRegistrationSchemeID.VA));

        var payment = invoice.SelectSingleNode("inv:paymentMethods/inv:paymentMethodDetails", ns);
        if (payment != null)
        {
            var info = text(payment, "inv:paymentMethodInfo");
            var code = text(payment, "inv:type") switch
            {
                "1" or "2" => PaymentMeansTypeCodes.SEPACreditTransfer,
                "3" => PaymentMeansTypeCodes.InCash,
                "4" => PaymentMeansTypeCodes.Cheque,
                "6" => PaymentMeansTypeCodes.OnlinePaymentService,
                "7" => PaymentMeansTypeCodes.BankCard,
                _ => PaymentMeansTypeCodes.InstrumentNotDefined
            };
            desc.PaymentMeans = new PaymentMeans { TypeCode = code, Information = code == PaymentMeansTypeCodes.SEPACreditTransfer ? null : info };
            if ((code == PaymentMeansTypeCodes.SEPACreditTransfer) && (info != null))
            {
                desc.AddCreditorFinancialAccount(info, null);
            }
        }

        foreach (XmlNode row in invoice.SelectNodes("inv:invoiceDetails", ns))
        {
            var net = number(row, "inv:netValue");
            var quantity = text(row, "inv:quantity") != null ? number(row, "inv:quantity") : 1m;
            var vatCategory = text(row, "inv:vatCategory");
            var exemption = text(row, "inv:vatExemptionCategory");
            var percent = int.TryParse(vatCategory, NumberStyles.None, CultureInfo.InvariantCulture, out var category)
                ? InvoiceDescriptorMyDataWriter.VatCategories.FirstOrDefault(c => c.Value == category).Key : 0m;
            var categoryCode = percent != 0m ? TaxCategoryCodes.S : exemption switch
            {
                "14" => TaxCategoryCodes.K,
                "8" => TaxCategoryCodes.G,
                "16" => TaxCategoryCodes.AE,
                "1" => TaxCategoryCodes.O,
                _ => TaxCategoryCodes.E
            };
            var unit = text(row, "inv:measurementUnit") switch
            {
                "2" => QuantityCodes.KGM,
                "3" => QuantityCodes.LTR,
                "4" => QuantityCodes.MTR,
                "5" => QuantityCodes.MTK,
                "6" => QuantityCodes.MTQ,
                _ => QuantityCodes.C62
            };
            var name = text(row, "inv:itemDescr");
            var comments = text(row, "inv:lineComments");
            var line = desc.AddTradeLineItem(text(row, "inv:lineNumber"), name ?? comments ?? string.Empty,
                description: name != null ? comments : null,
                netUnitPrice: quantity != 0m ? net / quantity : net,
                unitCode: unit,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: categoryCode,
                taxPercent: percent);
            line.SellerAssignedID = text(row, "inv:itemCode");
            if (exemption != null)
            {
                line.TaxExemptionReason = exemption;
            }
            if (text(row, "inv:TaricNo") is { } taric)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, taric);
            }
            var classification = row.SelectSingleNode("inv:incomeClassification", ns);
            if (text(classification, "icls:classificationCategory") is { } classificationCategory)
            {
                var classificationType = text(classification, "icls:classificationType");
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null,
                    classificationType == null ? classificationCategory : classificationType + " " + classificationCategory);
            }
        }

        var rows = invoice.SelectNodes("inv:invoiceDetails", ns).Cast<XmlNode>().ToList();
        foreach (var group in desc.GetTradeLineItems().GroupBy(l => (l.TaxCategoryCode, l.TaxPercent)))
        {
            var basis = group.Sum(l => l.LineTotalAmount ?? 0m);
            var tax = rows.Where(r => group.Any(l => l.AssociatedDocument?.LineID == text(r, "inv:lineNumber"))).Sum(r => number(r, "inv:vatAmount"));
            desc.AddApplicableTradeTax(basis, group.Key.TaxPercent, tax, TaxTypes.VAT, group.Key.TaxCategoryCode ?? TaxCategoryCodes.S);
        }

        var summary = invoice.SelectSingleNode("inv:invoiceSummary", ns);
        var lineTotal = number(summary, "inv:totalNetValue");
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: lineTotal,
            taxTotalAmount: number(summary, "inv:totalVatAmount"),
            grandTotalAmount: number(summary, "inv:totalGrossValue"),
            duePayableAmount: number(summary, "inv:totalGrossValue"));
        return desc;
    } // !Load()
} // !InvoiceDescriptorMyDataReader
