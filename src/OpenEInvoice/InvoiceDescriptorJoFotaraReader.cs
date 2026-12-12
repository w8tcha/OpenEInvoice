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
/// Reads the Jordanian JoFotara e-invoice of the Income and Sales Tax Department (UBL 2.1, profile reporting:1.0)
/// </summary>
internal class InvoiceDescriptorJoFotaraReader : IInvoiceDescriptorReader
{
    private static readonly Regex _TypeName = new("""
                                                  InvoiceTypeCode\s+name="0[12][123]"
                                                  """, RegexOptions.None, TimeSpan.FromSeconds(1));


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(":Invoice-2\"", StringComparison.Ordinal) >= 0 && _TypeName.IsMatch(data)
            && Regex.IsMatch(data, @"ProfileID>\s*reporting:1\.0\s*<", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("cac", InvoiceDescriptorJoFotaraWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorJoFotaraWriter.Cbc);
        var root = doc.DocumentElement;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        var issueDate = DateTime.TryParseExact(text(root, "cbc:IssueDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : DateTime.MinValue;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), issueDate, CurrencyCodes.JOD);
        desc.Profile = Profile.Comfort;
        desc.Type = text(root, "cbc:InvoiceTypeCode") == "381" ? InvoiceType.CreditNote : InvoiceType.Invoice;
        desc.UniversallyUniqueIdentifier = text(root, "cbc:UUID");
        var name = root.SelectSingleNode("cbc:InvoiceTypeCode/@name", ns)?.Value?.Trim() ?? "011";
        var track = name.Length == 3 ? name[2] : '1';
        if (long.TryParse(text(root, "cac:AdditionalDocumentReference[cbc:ID='ICV']/cbc:UUID"), NumberStyles.None, CultureInfo.InvariantCulture, out var counter))
        {
            desc.InvoiceCounter = counter;
        }

        var reason = text(root, "cac:PaymentMeans/cbc:InstructionNote");
        var note = text(root, "cbc:Note");
        if (reason != null)
        {
            desc.AddNote(reason);
            if ((note != null) && note.StartsWith(reason, StringComparison.Ordinal))
            {
                note = note.Substring(reason.Length).Trim();
            }
        }
        if (!string.IsNullOrEmpty(note))
        {
            desc.AddNote(note);
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            if (text(reference, "cbc:ID") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id);
                var added = desc.GetInvoiceReferencedDocuments();
                added[added.Count - 1].UniversallyUniqueIdentifier = text(reference, "cbc:UUID");
                added[added.Count - 1].TotalAmount = decimal.TryParse(text(reference, "cbc:DocumentDescription"), NumberStyles.Float, CultureInfo.InvariantCulture, out var total) ? total : null;
            }
        }
        if (name.Length == 3 && name[1] == '2')
        {
            desc.AddTradePaymentTerms("Receivable");
        }

        var supplier = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = new Party
        {
            Name = text(supplier, "cac:PartyLegalEntity/cbc:RegistrationName"),
            Country = text(supplier, "cac:PostalAddress/cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>(),
            BranchID = text(root, "cac:SellerSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID")
        };
        if (text(supplier, "cac:PartyTaxScheme/cbc:CompanyID") is { } sellerTin)
        {
            desc.AddSellerTaxRegistration(sellerTin, track == '1' ? TaxRegistrationSchemeID.FC : TaxRegistrationSchemeID.VA);
        }

        var customer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = new Party
        {
            Name = text(customer, "cac:PartyLegalEntity/cbc:RegistrationName"),
            Postcode = text(customer, "cac:PostalAddress/cbc:PostalZone"),
            CountrySubdivisionName = text(customer, "cac:PostalAddress/cbc:CountrySubentityCode"),
            Country = text(customer, "cac:PostalAddress/cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
        };
        var buyerID = customer?.SelectSingleNode("cac:PartyIdentification/cbc:ID", ns);
        var scheme = buyerID?.Attributes?["schemeID"]?.Value?.Trim();
        var buyerNo = buyerID?.InnerText?.Trim();
        if ((scheme == "TN") && !string.IsNullOrEmpty(buyerNo) && (buyerNo != "0"))
        {
            desc.AddBuyerTaxRegistration(buyerNo, TaxRegistrationSchemeID.VA);
        }
        else if ((scheme is "NIN" or "PN") && !string.IsNullOrEmpty(buyerNo))
        {
            desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization(null, buyerNo) { RegistrationTypeCode = scheme };
        }
        if (text(root, "cac:AccountingCustomerParty/cac:AccountingContact/cbc:Telephone") is { } phone)
        {
            desc.BuyerContact = new Contact { PhoneNo = phone };
        }

        foreach (XmlNode row in root.SelectNodes("cac:InvoiceLine", ns))
        {
            var vat = row.SelectSingleNode("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']", ns);
            var (category, percent) = track == '1' ? (TaxCategoryCodes.O, 0m) : text(vat, "cac:TaxCategory/cbc:ID") switch
            {
                "Z" => (TaxCategoryCodes.E, 0m),
                "O" => (TaxCategoryCodes.Z, 0m),
                _ => (TaxCategoryCodes.S, number(vat, "cac:TaxCategory/cbc:Percent"))
            };
            var line = desc.AddTradeLineItem(text(row, "cbc:ID"), text(row, "cac:Item/cbc:Name") ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount"),
                unitCode: QuantityCodes.C62,
                billedQuantity: number(row, "cbc:InvoicedQuantity"),
                lineTotalAmount: number(row, "cbc:LineExtensionAmount"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            var discount = number(row, "cac:Price/cac:AllowanceCharge[cbc:ChargeIndicator='false']/cbc:Amount");
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.JOD, null, discount, null, null);
            }
            var special = row.SelectSingleNode("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='OTH']", ns);
            if (special != null)
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = null, CategoryCode = TaxCategoryCodes.S, TaxAmount = number(special, "cbc:TaxAmount"), SchemeName = "OTH" });
            }
        }

        if (track != '1')
        {
            foreach (var group in desc.GetTradeLineItems().GroupBy(l => (l.TaxCategoryCode, l.TaxPercent)))
            {
                var basis = group.Sum(l => l.LineTotalAmount ?? 0m);
                var tax = root.SelectNodes("cac:InvoiceLine", ns).Cast<XmlNode>()
                    .Where(r => group.Any(l => l.AssociatedDocument?.LineID == text(r, "cbc:ID")))
                    .Sum(r => number(r, "cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='VAT']/cbc:TaxAmount"));
                desc.AddApplicableTradeTax(basis, group.Key.TaxPercent, tax, TaxTypes.VAT, group.Key.TaxCategoryCode ?? TaxCategoryCodes.S);
            }
        }

        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal", ns);
        var lineTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: lineTotal,
            taxTotalAmount: number(root, "cac:TaxTotal/cbc:TaxAmount"),
            grandTotalAmount: number(totals, "cbc:TaxInclusiveAmount"),
            duePayableAmount: number(totals, "cbc:PayableAmount"));
        return desc;
    } // !Load()
} // !InvoiceDescriptorJoFotaraReader
