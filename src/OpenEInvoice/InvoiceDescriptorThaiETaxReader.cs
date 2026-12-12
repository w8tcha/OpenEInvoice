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
/// Reads the Thai e-Tax Invoice of ETDA (version 2.0): tax invoices (388, T02 to T04) and debit and credit notes (80, 81), signed or not
/// </summary>
internal class InvoiceDescriptorThaiETaxReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "urn:etda:uncefact:data:standard:(TaxInvoice|DebitCreditNote)_CrossIndustryInvoice:2", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        var match = Regex.Match(root?.NamespaceURI ?? string.Empty, "^urn:etda:uncefact:data:standard:(TaxInvoice|DebitCreditNote)_CrossIndustryInvoice:2$", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            throw new IllegalStreamException("The document is no Thai e-Tax tax invoice or debit/credit note");
        }
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("rsm", root.NamespaceURI);
        ns.AddNamespace("ram", $"{InvoiceDescriptorThaiETaxWriter.NsPrefix}{match.Groups[1].Value}_ReusableAggregateBusinessInformationEntity:2");

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath)
        {
            var value = text(node, xpath);
            return (value != null) && DateTime.TryParse(value.Length >= 10 ? value : value + "T00:00:00", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        }

        var document = root.SelectSingleNode("rsm:ExchangedDocument", ns);
        var transaction = root.SelectSingleNode("rsm:SupplyChainTradeTransaction", ns);
        var agreement = transaction?.SelectSingleNode("ram:ApplicableHeaderTradeAgreement", ns);
        var settlement = transaction?.SelectSingleNode("ram:ApplicableHeaderTradeSettlement", ns);
        var currency = text(settlement, "ram:InvoiceCurrencyCode").StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.THB;

        var date0 = date(document, "ram:IssueDateTime");
        var desc = InvoiceDescriptor.CreateInvoice(text(document, "ram:ID"), date0?.Date ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = text(document, "ram:TypeCode") switch
        {
            "81" => InvoiceType.CreditNote,
            "80" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        if (desc.Type != InvoiceType.Invoice)
        {
            desc.CreditNoteReasonCode = text(document, "ram:PurposeCode");
            if (text(document, "ram:Purpose") is { } purpose)
            {
                desc.AddNote(purpose);
            }
        }
        foreach (XmlNode note in document?.SelectNodes("ram:IncludedNote", ns)?.Cast<XmlNode>() ?? [])
        {
            var content = string.Join(" ", note.SelectNodes("ram:Content", ns).Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(t => t.Length > 0));
            if (content.Length > 0)
            {
                desc.AddNote(content);
            }
        }

        Party party(XmlNode node, out Contact contact, out string taxId)
        {
            contact = null;
            taxId = null;
            if (node == null)
            {
                return null;
            }
            var address = node.SelectSingleNode("ram:PostalTradeAddress", ns);
            var result = new Party
            {
                Name = text(node, "ram:Name"),
                Postcode = text(address, "ram:PostcodeCode"),
                Street = text(address, "ram:LineOne") ?? text(address, "ram:StreetName"),
                City = text(address, "ram:LineTwo"),
                AddressLine3 = text(address, "ram:CitySubDivisionName"),
                Country = text(address, "ram:CountryID").StringToNullableEnum<CountryCodes>()
            };
            if ((text(address, "ram:BuildingNumber") is { } building) && !(result.Street ?? string.Empty).StartsWith(building, StringComparison.Ordinal))
            {
                result.Street = (building + " " + result.Street).Trim();
            }
            var id = text(node, "ram:SpecifiedTaxRegistration/ram:ID");
            var scheme = node.SelectSingleNode("ram:SpecifiedTaxRegistration/ram:ID/@schemeID", ns)?.Value;
            if ((id != null) && (scheme is null or "" or "TXID") && Regex.IsMatch(id, "^[0-9]{18}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                taxId = id.Substring(0, 13);
                if (id.Substring(13) != "00000")
                {
                    result.BranchID = id.Substring(13);
                }
            }
            else if ((id != null) && (scheme is "NIDN" or "TXID" or "" or null))
            {
                taxId = id;
            }
            var cta = node.SelectSingleNode("ram:DefinedTradeContact", ns);
            if (cta != null)
            {
                contact = new Contact
                {
                    Name = text(cta, "ram:PersonName"),
                    OrgUnit = text(cta, "ram:DepartmentName"),
                    EmailAddress = text(cta, "ram:EmailURIUniversalCommunication/ram:URIID"),
                    PhoneNo = text(cta, "ram:TelephoneUniversalCommunication/ram:CompleteNumber")
                };
            }
            return result;
        }

        desc.Seller = party(agreement?.SelectSingleNode("ram:SellerTradeParty", ns), out var sellerContact, out var sellerId);
        desc.SellerContact = sellerContact;
        if (sellerId != null)
        {
            desc.AddSellerTaxRegistration(sellerId, TaxRegistrationSchemeID.VA);
        }
        desc.Buyer = party(agreement?.SelectSingleNode("ram:BuyerTradeParty", ns), out var buyerContact, out var buyerId);
        desc.BuyerContact = buyerContact;
        if (buyerId != null)
        {
            desc.AddBuyerTaxRegistration(buyerId, TaxRegistrationSchemeID.VA);
        }
        if (text(agreement, "ram:BuyerOrderReferencedDocument/ram:IssuerAssignedID") is { } order)
        {
            desc.SetBuyerOrderReferenceDocument(order, date(agreement, "ram:BuyerOrderReferencedDocument/ram:IssueDateTime"));
        }
        var original = number(settlement, "ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:OriginalInformationAmount");
        foreach (XmlNode reference in agreement?.SelectNodes("ram:AdditionalReferencedDocument", ns)?.Cast<XmlNode>() ?? [])
        {
            if (text(reference, "ram:IssuerAssignedID") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id, date(reference, "ram:IssueDateTime"));
                if (desc.GetInvoiceReferencedDocuments().Count == 1)
                {
                    desc.GetInvoiceReferencedDocuments()[0].TotalAmount = original;
                }
            }
        }

        var delivery = transaction?.SelectSingleNode("ram:ApplicableHeaderTradeDelivery", ns);
        desc.ShipTo = party(delivery?.SelectSingleNode("ram:ShipToTradeParty", ns), out _, out _);
        desc.ActualDeliveryDate = date(delivery, "ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime");

        foreach (XmlNode terms in settlement?.SelectNodes("ram:SpecifiedTradePaymentTerms", ns)?.Cast<XmlNode>() ?? [])
        {
            desc.AddTradePaymentTerms(text(terms, "ram:Description") ?? string.Empty, date(terms, "ram:DueDateDateTime"));
        }

        var headerTaxes = settlement?.SelectNodes("ram:ApplicableTradeTax", ns)?.Cast<XmlNode>().ToList() ?? [];
        var headerRates = headerTaxes.Select(t => number(t, "ram:CalculatedRate") ?? 0m).Distinct().ToList();
        foreach (XmlNode row in transaction?.SelectNodes("ram:IncludedSupplyChainTradeLineItem", ns)?.Cast<XmlNode>() ?? [])
        {
            var lineSettlement = row.SelectSingleNode("ram:SpecifiedLineTradeSettlement", ns);
            var quantity = number(row, "ram:SpecifiedLineTradeDelivery/ram:BilledQuantity") ?? 1m;
            var total = number(lineSettlement, "ram:SpecifiedTradeSettlementLineMonetarySummation/ram:NetLineTotalAmount");
            // lines without their own tax have the rate of the document
            var rate = number(lineSettlement, "ram:ApplicableTradeTax/ram:CalculatedRate") ?? (headerRates.Count == 1 ? headerRates[0] : 0m);
            var price = number(row, "ram:SpecifiedLineTradeAgreement/ram:GrossPriceProductTradePrice/ram:ChargeAmount")
                ?? (total.HasValue && (quantity != 0m) ? total.Value / quantity : 0m);
            var line = desc.AddTradeLineItem(text(row, "ram:AssociatedDocumentLineDocument/ram:LineID") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, "ram:SpecifiedTradeProduct/ram:Name") ?? string.Empty,
                description: text(row, "ram:SpecifiedTradeProduct/ram:Description"),
                netUnitPrice: price,
                unitCode: row.SelectSingleNode("ram:SpecifiedLineTradeDelivery/ram:BilledQuantity/@unitCode", ns)?.Value.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: total,
                taxType: TaxTypes.VAT,
                categoryCode: rate == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S,
                taxPercent: rate);
            line.SellerAssignedID = text(row, "ram:SpecifiedTradeProduct/ram:ID");
            foreach (XmlNode charge in lineSettlement?.SelectNodes("ram:SpecifiedTradeAllowanceCharge", ns)?.Cast<XmlNode>() ?? [])
            {
                var actual = number(charge, "ram:ActualAmount") ?? 0m;
                if (actual == 0m)
                {
                    continue;
                }
                if (text(charge, "ram:ChargeIndicator") == "true")
                {
                    line.AddSpecifiedTradeCharge(currency, null, actual, text(charge, "ram:Reason"));
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, null, actual, text(charge, "ram:Reason"));
                }
            }
        }

        // the allowances and charges of the document carry no rate: the rate whose basis differs from its lines, else the highest
        var allowanceRate = headerTaxes.Select(t => (Rate: number(t, "ram:CalculatedRate") ?? 0m, Basis: number(t, "ram:BasisAmount") ?? 0m))
            .Where(t => t.Basis != desc.GetTradeLineItems().Where(l => l.TaxPercent == t.Rate).Sum(l => l.LineTotalAmount ?? 0m))
            .Select(t => (decimal?)t.Rate).FirstOrDefault() ?? headerRates.DefaultIfEmpty(0m).Max();
        foreach (XmlNode charge in settlement?.SelectNodes("ram:SpecifiedTradeAllowanceCharge", ns)?.Cast<XmlNode>() ?? [])
        {
            var actual = number(charge, "ram:ActualAmount") ?? 0m;
            if (actual == 0m)
            {
                continue;
            }
            var rate = allowanceRate;
            if (text(charge, "ram:ChargeIndicator") == "true")
            {
                desc.AddTradeCharge(null, currency, actual, text(charge, "ram:Reason"), TaxTypes.VAT, rate == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S, rate);
            }
            else
            {
                desc.AddTradeAllowance(null, currency, actual, text(charge, "ram:Reason"), TaxTypes.VAT, rate == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S, rate);
            }
        }

        foreach (XmlNode tax in settlement?.SelectNodes("ram:ApplicableTradeTax", ns)?.Cast<XmlNode>() ?? [])
        {
            var rate = number(tax, "ram:CalculatedRate") ?? 0m;
            desc.AddApplicableTradeTax(number(tax, "ram:BasisAmount") ?? 0m, rate, number(tax, "ram:CalculatedAmount") ?? 0m, TaxTypes.VAT,
                rate == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S);
        }

        var summation = settlement?.SelectSingleNode("ram:SpecifiedTradeSettlementHeaderMonetarySummation", ns);
        var lineTotal = desc.Type == InvoiceType.Invoice
            ? number(summation, "ram:LineTotalAmount") ?? desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m)
            : desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var grand = number(summation, "ram:GrandTotalAmount");
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: number(summation, "ram:ChargeTotalAmount"),
            allowanceTotalAmount: number(summation, "ram:AllowanceTotalAmount"),
            taxBasisAmount: number(summation, "ram:TaxBasisTotalAmount"),
            taxTotalAmount: number(summation, "ram:TaxTotalAmount"),
            grandTotalAmount: grand,
            duePayableAmount: grand);
        return desc;
    } // !Load()
} // !InvoiceDescriptorThaiETaxReader
