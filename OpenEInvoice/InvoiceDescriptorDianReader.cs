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
/// Reads the Colombian electronic invoice of DIAN (UBL 2.1 with the DIAN extensions), invoices and credit notes
/// </summary>
internal class InvoiceDescriptorDianReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return (data.Contains(InvoiceDescriptorDianWriter.Sts) || data.Contains(">DIAN 2.1")) && (data.Contains(":Invoice-2") || data.Contains(":CreditNote-2"));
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
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", InvoiceDescriptorDianWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorDianWriter.Cbc);
        ns.AddNamespace("ext", InvoiceDescriptorDianWriter.Ext);
        ns.AddNamespace("sts", InvoiceDescriptorDianWriter.Sts);
        var isCreditNote = root.LocalName == "CreditNote";

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = text(root, "cbc:DocumentCurrencyCode")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.COP;
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "cbc:ID"), date(root, "cbc:IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = isCreditNote ? InvoiceType.CreditNote : InvoiceType.Invoice;
        var time = text(root, "cbc:IssueTime");
        if (time?.Length >= 8)
        {
            desc.InvoiceIssueTime = time.Substring(0, 8);
        }
        desc.TestEnvironment = text(root, "cbc:ProfileExecutionID") == "2";
        foreach (XmlNode note in root.SelectNodes("cbc:Note", ns))
        {
            desc.AddNote(note.InnerText.Trim());
        }
        if (date(root, "cac:InvoicePeriod/cbc:StartDate") is { } start)
        {
            desc.BillingPeriodStart = start;
            desc.BillingPeriodEnd = date(root, "cac:InvoicePeriod/cbc:EndDate");
        }
        if (text(root, "cac:OrderReference/cbc:ID") is { } order)
        {
            desc.SetBuyerOrderReferenceDocument(order, date(root, "cac:OrderReference/cbc:IssueDate"));
        }
        foreach (XmlNode reference in root.SelectNodes("cac:BillingReference/cac:InvoiceDocumentReference", ns))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "cbc:ID"), date(reference, "cbc:IssueDate"));
        }
        if (number(root, "cac:PaymentExchangeRate/cbc:CalculationRate") is { } rate && (currency != CurrencyCodes.COP))
        {
            desc.TaxCurrency = CurrencyCodes.COP;
            desc.TaxExchangeRate = rate;
        }

        // DIAN extensions
        var extension = root.SelectSingleNode("ext:UBLExtensions/ext:UBLExtension/ext:ExtensionContent/sts:DianExtensions", ns);
        var control = extension?.SelectSingleNode("sts:InvoiceControl", ns);
        if (control != null)
        {
            desc.NumberingAuthorization = new NumberingAuthorization
            {
                ID = text(control, "sts:InvoiceAuthorization"),
                StartDate = date(control, "sts:AuthorizationPeriod/cbc:StartDate"),
                EndDate = date(control, "sts:AuthorizationPeriod/cbc:EndDate"),
                Prefix = text(control, "sts:AuthorizedInvoices/sts:Prefix"),
                From = long.TryParse(text(control, "sts:AuthorizedInvoices/sts:From"), NumberStyles.None, CultureInfo.InvariantCulture, out var from) ? from : null,
                To = long.TryParse(text(control, "sts:AuthorizedInvoices/sts:To"), NumberStyles.None, CultureInfo.InvariantCulture, out var to) ? to : null
            };
        }
        if (text(extension, "sts:SoftwareProvider/sts:SoftwareID") is { } softwareID)
        {
            desc.IssuingSoftware = new IssuingSoftware { ID = softwareID, ProviderID = text(extension, "sts:SoftwareProvider/sts:ProviderID") };
        }

        // parties
        var seller = root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns);
        desc.Seller = _ReadParty(seller, ns, text, desc.AddSellerTaxRegistration);
        desc.SellerTaxRegime = text(seller, "cac:PartyTaxScheme/cbc:TaxLevelCode");
        desc.SellerContact = _ReadContact(seller, text);
        var buyer = root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns);
        desc.Buyer = _ReadParty(buyer, ns, text, desc.AddBuyerTaxRegistration);
        desc.BuyerTaxRegime = text(buyer, "cac:PartyTaxScheme/cbc:TaxLevelCode");
        desc.BuyerContact = _ReadContact(buyer, text);

        // lines
        foreach (XmlNode row in root.SelectNodes("cac:InvoiceLine | cac:CreditNoteLine", ns))
        {
            var quantityNode = row.SelectSingleNode("cbc:InvoicedQuantity | cbc:CreditedQuantity", ns) as XmlElement;
            var iva = row.SelectSingleNode("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='01']", ns);
            var percent = number(iva, "cac:TaxCategory/cbc:Percent") ?? 0m;
            var standard = row.SelectSingleNode("cac:Item/cac:StandardItemIdentification/cbc:ID", ns) as XmlElement;
            var line = desc.AddTradeLineItem(text(row, "cbc:ID") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture), text(row, "cac:Item/cbc:Description") ?? string.Empty,
                netUnitPrice: number(row, "cac:Price/cbc:PriceAmount") ?? 0m,
                unitCode: quantityNode?.GetAttribute("unitCode")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.H87,
                unitQuantity: (number(row, "cac:Price/cbc:BaseQuantity") is { } baseQuantity) && (baseQuantity != 1m) ? baseQuantity : null,
                billedQuantity: number(quantityNode, ".") ?? 1m,
                lineTotalAmount: number(row, "cbc:LineExtensionAmount") ?? 0m,
                taxType: TaxTypes.VAT,
                categoryCode: iva == null ? TaxCategoryCodes.E : (percent == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S),
                taxPercent: percent,
                id: standard?.GetAttribute("schemeID") == "010" ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, standard.InnerText.Trim()) : null,
                sellerAssignedID: text(row, "cac:Item/cac:SellersItemIdentification/cbc:ID") ?? string.Empty);
            if (text(row, "cbc:Note") is { } lineNote)
            {
                line.AssociatedDocument.Notes.Add(new Note(lineNote, null, null));
            }
            foreach (XmlNode charge in row.SelectNodes("cac:AllowanceCharge", ns))
            {
                if (text(charge, "cbc:ChargeIndicator") == "true")
                {
                    line.AddSpecifiedTradeCharge(currency, number(charge, "cbc:BaseAmount"), number(charge, "cbc:Amount") ?? 0m, text(charge, "cbc:AllowanceChargeReason"), null);
                }
                else
                {
                    line.AddSpecifiedTradeAllowance(currency, number(charge, "cbc:BaseAmount"), number(charge, "cbc:Amount") ?? 0m, text(charge, "cbc:AllowanceChargeReason"), null);
                }
            }
            foreach (XmlNode subtotal in row.SelectNodes("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID!='01'] | cac:WithholdingTaxTotal/cac:TaxSubtotal", ns))
            {
                var scheme = text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:ID");
                line.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = TaxTypes.OTH,
                    SchemeName = (scheme != null) && InvoiceDescriptorDianWriter.TaxSchemes.TryGetValue(scheme, out var name) ? name : text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:Name"),
                    CategoryCode = TaxCategoryCodes.S,
                    Percent = number(subtotal, "cac:TaxCategory/cbc:Percent"),
                    TaxAmount = number(subtotal, "cbc:TaxAmount"),
                    Withheld = subtotal.ParentNode?.LocalName == "WithholdingTaxTotal"
                });
            }
        }

        // IVA breakdown, excluded lines as category E
        foreach (XmlNode subtotal in root.SelectNodes("cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:ID='01']", ns))
        {
            var percent = number(subtotal, "cac:TaxCategory/cbc:Percent") ?? 0m;
            desc.AddApplicableTradeTax(number(subtotal, "cbc:TaxableAmount") ?? 0m, percent, number(subtotal, "cbc:TaxAmount") ?? 0m, TaxTypes.VAT, percent == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S);
        }
        var excluded = desc.GetTradeLineItems().Where(l => l.TaxCategoryCode == TaxCategoryCodes.E).Sum(l => l.LineTotalAmount ?? 0m);
        if (desc.GetTradeLineItems().Any(l => l.TaxCategoryCode == TaxCategoryCodes.E))
        {
            desc.AddApplicableTradeTax(excluded, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }

        // payment
        var means = root.SelectSingleNode("cac:PaymentMeans", ns);
        if ((text(means, "cbc:PaymentMeansCode") is { } code) && (code != "ZZZ") && (code.StringToNullableEnum<PaymentMeansTypeCodes>() is { } meansCode))
        {
            desc.SetPaymentMeans(meansCode);
        }
        desc.PaymentReference = text(means, "cbc:PaymentID");
        var due = date(means, "cbc:PaymentDueDate") ?? date(root, "cbc:DueDate");
        if (due.HasValue && ((text(means, "cbc:ID") == "2") || (due != desc.InvoiceDate)))
        {
            desc.AddTradePaymentTerms(string.Empty, due);
        }

        // totals
        var totals = root.SelectSingleNode("cac:LegalMonetaryTotal", ns);
        var lineTotal = number(totals, "cbc:LineExtensionAmount") ?? desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var taxTotal = root.SelectNodes("cac:TaxTotal/cbc:TaxAmount", ns).Cast<XmlNode>().Sum(n => decimal.TryParse(n.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0m);
        var prepaid = number(totals, "cbc:PrepaidAmount");
        var rounding = number(totals, "cbc:PayableRoundingAmount");
        var allowances = number(totals, "cbc:AllowanceTotalAmount") ?? 0m;
        var charges = number(totals, "cbc:ChargeTotalAmount") ?? 0m;
        desc.SetTotals(lineTotalAmount: lineTotal,
            allowanceTotalAmount: allowances != 0m ? allowances : null,
            chargeTotalAmount: charges != 0m ? charges : null,
            taxBasisAmount: lineTotal - allowances + charges,
            taxTotalAmount: taxTotal,
            grandTotalAmount: number(totals, "cbc:TaxInclusiveAmount") ?? (lineTotal + taxTotal),
            totalPrepaidAmount: (prepaid ?? 0m) != 0m ? prepaid : null,
            roundingAmount: (rounding ?? 0m) != 0m ? rounding : null,
            duePayableAmount: number(totals, "cbc:PayableAmount"));
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text, Action<string, TaxRegistrationSchemeID> addRegistration)
    {
        if (node == null)
        {
            return new Party();
        }
        var address = node.SelectSingleNode("cac:PhysicalLocation/cac:Address", ns) ?? node.SelectSingleNode("cac:PartyTaxScheme/cac:RegistrationAddress", ns);
        var party = new Party
        {
            Name = text(node, "cac:PartyName/cbc:Name") ?? text(node, "cac:PartyTaxScheme/cbc:RegistrationName"),
            CityCode = text(address, "cbc:ID"),
            City = text(address, "cbc:CityName"),
            Postcode = text(address, "cbc:PostalZone"),
            CountrySubdivisionName = text(address, "cbc:CountrySubentity"),
            Street = text(address, "cac:AddressLine/cbc:Line"),
            Country = text(address, "cac:Country/cbc:IdentificationCode")?.StringToNullableEnum<CountryCodes>()
        };
        var company = node.SelectSingleNode("cac:PartyTaxScheme/cbc:CompanyID", ns) as XmlElement ?? node.SelectSingleNode("cac:PartyLegalEntity/cbc:CompanyID", ns) as XmlElement;
        var id = company?.InnerText.Trim();
        switch (company?.GetAttribute("schemeName"))
        {
            case "31":
                addRegistration(id, TaxRegistrationSchemeID.FC);
                break;
            case "13" when id != InvoiceDescriptorDianWriter.FinalConsumer:
                party.SpecifiedLegalOrganization = new LegalOrganization(null, id);
                break;
            case null or "13":
                break;
            default:
                addRegistration(id, TaxRegistrationSchemeID.VA);
                break;
        }
        if ((text(node, "cac:PartyTaxScheme/cac:TaxScheme/cbc:ID") == "01") && (company?.GetAttribute("schemeName") == "31"))
        {
            addRegistration("CO" + id, TaxRegistrationSchemeID.VA);
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode party, Func<XmlNode, string, string> text)
    {
        var name = text(party, "cac:Contact/cbc:Name");
        var phone = text(party, "cac:Contact/cbc:Telephone");
        var email = text(party, "cac:Contact/cbc:ElectronicMail");
        return (name == null) && (phone == null) && (email == null) ? null : new Contact { Name = name, PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorDianReader
