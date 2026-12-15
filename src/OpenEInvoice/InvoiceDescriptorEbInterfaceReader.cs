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
/// Reads the Austrian e-invoice ebInterface 6.x (6.0 and 6.1)
/// </summary>
internal class InvoiceDescriptorEbInterfaceReader : IInvoiceDescriptorReader
{
#pragma warning disable S5332 // XML namespace names, not addresses that are accessed
    private static readonly string[] _EbInterfaceNamespaces = [InvoiceDescriptorEbInterfaceWriter.Namespace, "http://www.ebinterface.at/schema/6p0/"];
#pragma warning restore S5332


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var data = _ReadProbeText(stream);
        return _EbInterfaceNamespaces.Any(ns => data.Contains("\"" + ns + "\"")) && data.Contains("Invoice");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        doc.Load(stream);
        var root = doc.DocumentElement;
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("e", root.NamespaceURI);

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingle(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = (root.GetAttribute("InvoiceCurrency") is { Length: 3 } c ? c : "EUR").StringToEnum<CurrencyCodes>();
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "e:InvoiceNumber"), date(root, "e:InvoiceDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = root.GetAttribute("DocumentType") switch
        {
            "CreditMemo" or "SubsequentCredit" => InvoiceType.CreditNote,
            "SubsequentDebit" => InvoiceType.DebitNote,
            "InvoiceForPartialDelivery" => InvoiceType.PartialInvoice,
            "InvoiceForAdvancePayment" => InvoiceType.PrepaymentInvoice,
            "SelfBilling" => InvoiceType.SelfBilledInvoice,
            _ => InvoiceType.Invoice
        };

        foreach (XmlNode related in root.SelectAll("e:RelatedDocument | e:CancelledOriginalDocument", ns))
        {
            desc.AddInvoiceReferencedDocument(text(related, "e:InvoiceNumber"), date(related, "e:InvoiceDate"));
        }
        var exchange = root.SelectSingle("e:CurrencyExchangeInformation", ns);
        if (exchange != null)
        {
            desc.TaxCurrency = text(exchange, "e:Currency")?.StringToNullableEnum<CurrencyCodes>();
            desc.TaxExchangeRate = number(exchange, "e:ExchangeRate");
        }
        var delivery = root.SelectSingle("e:Delivery", ns);
        desc.ActualDeliveryDate = date(delivery, "e:Date");
        desc.BillingPeriodStart = date(delivery, "e:Period/e:FromDate");
        desc.BillingPeriodEnd = date(delivery, "e:Period/e:ToDate");

        // parties
        var biller = root.SelectSingle("e:Biller", ns);
        desc.Seller = _ReadParty(biller, ns, text);
        desc.SellerContact = _ReadContact(biller, text);
        _ReadTaxIDs(biller, ns, text, desc.AddSellerTaxRegistration);
        var billerID = text(biller, "e:InvoiceRecipientsBillerID");
        if (billerID != null)
        {
            desc.Seller.ID = new GlobalID(null, billerID);
        }
        var sellerOrder = text(biller, "e:OrderReference/e:OrderID");
        if (sellerOrder != null)
        {
            desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = sellerOrder, IssueDateTime = date(biller, "e:OrderReference/e:ReferenceDate") };
        }

        var recipient = root.SelectSingle("e:InvoiceRecipient", ns);
        desc.Buyer = _ReadParty(recipient, ns, text);
        desc.BuyerContact = _ReadContact(recipient, text);
        _ReadTaxIDs(recipient, ns, text, desc.AddBuyerTaxRegistration);
        var recipientID = text(recipient, "e:BillersInvoiceRecipientID");
        if (recipientID != null)
        {
            desc.Buyer.ID = new GlobalID(null, recipientID);
        }
        var order = text(recipient, "e:OrderReference/e:OrderID");
        if (order != null)
        {
            desc.SetBuyerOrderReferenceDocument(order, date(recipient, "e:OrderReference/e:ReferenceDate"));
        }

        // lines
        decimal lineTotal = 0m;
        foreach (XmlNode row in root.SelectAll("e:Details/e:ItemList/e:ListLineItem", ns))
        {
            var descriptions = row.SelectAll("e:Description", ns).Select(n => n.InnerText.Trim()).ToList();
            var net = number(row, "e:LineItemAmount") ?? 0m;
            string article(string type) => row.SelectAll("e:ArticleNumber", ns).Cast<XmlElement>().Where(a => a.GetAttribute("ArticleNumberType") == type).Select(a => a.InnerText.Trim()).FirstOrDefault();
            var gtin = article("GTIN");
            var categoryCode = row.SelectSingle("e:TaxItem/e:TaxPercent/@TaxCategoryCode", ns)?.Value;
            var line = desc.AddTradeLineItem(descriptions.FirstOrDefault() ?? string.Empty,
                netUnitPrice: number(row, "e:UnitPrice") ?? 0m,
                unitCode: row.SelectSingle("e:Quantity/@Unit", ns)?.Value?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                description: descriptions.Count > 1 ? string.Join("\n", descriptions.Skip(1)) : null,
                billedQuantity: number(row, "e:Quantity") ?? 1m,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: categoryCode?.StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S,
                taxPercent: number(row, "e:TaxItem/e:TaxPercent") ?? 0m,
                id: gtin == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
                sellerAssignedID: article("BillersArticleNumber") ?? string.Empty,
                buyerAssignedID: article("InvoiceRecipientsArticleNumber") ?? string.Empty,
                billingPeriodStart: date(row, "e:Delivery/e:Period/e:FromDate"),
                billingPeriodEnd: date(row, "e:Delivery/e:Period/e:ToDate"));
            line.AssociatedDocument.LineID = text(row, "e:PositionNumber");
            line.TaxExemptionReason = text(row, "e:TaxItem/e:Comment");
            var lineOrder = text(row, "e:InvoiceRecipientsOrderReference/e:OrderID");
            if (lineOrder != null)
            {
                line.SetOrderReferencedDocument(lineOrder, date(row, "e:InvoiceRecipientsOrderReference/e:ReferenceDate"), text(row, "e:InvoiceRecipientsOrderReference/e:OrderPositionNumber"));
            }
            foreach (XmlNode charge in row.SelectAll("e:ReductionAndSurchargeListLineItemDetails/*", ns))
            {
                var amount = number(charge, "e:Amount") ?? 0m;
                if (charge.LocalName == "ReductionListLineItem")
                {
                    line.AddSpecifiedTradeAllowance(currency, number(charge, "e:BaseAmount"), amount, number(charge, "e:Percentage"), text(charge, "e:Comment"));
                }
                else if (charge.LocalName == "SurchargeListLineItem")
                {
                    line.AddSpecifiedTradeCharge(currency, number(charge, "e:BaseAmount"), amount, number(charge, "e:Percentage"), text(charge, "e:Comment"));
                }
            }
            lineTotal += net;
        }

        // document level reductions and surcharges
        decimal allowanceTotal = 0m;
        decimal chargeTotal = 0m;
        foreach (XmlNode charge in root.SelectAll("e:ReductionAndSurchargeDetails/e:Reduction | e:ReductionAndSurchargeDetails/e:Surcharge", ns))
        {
            var amount = number(charge, "e:Amount") ?? 0m;
            var category = charge.SelectSingle("e:TaxItem/e:TaxPercent/@TaxCategoryCode", ns)?.Value?.StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S;
            var percent = number(charge, "e:TaxItem/e:TaxPercent") ?? 0m;
            if (charge.LocalName == "Reduction")
            {
                desc.AddTradeAllowance(number(charge, "e:BaseAmount"), currency, amount, number(charge, "e:Percentage"), text(charge, "e:Comment"), TaxTypes.VAT, category, percent);
                allowanceTotal += amount;
            }
            else
            {
                desc.AddTradeCharge(number(charge, "e:BaseAmount"), currency, amount, number(charge, "e:Percentage"), text(charge, "e:Comment"), TaxTypes.VAT, category, percent);
                chargeTotal += amount;
            }
        }

        // VAT breakdown
        decimal basisTotal = 0m;
        decimal taxTotal = 0m;
        foreach (XmlNode item in root.SelectAll("e:Tax/e:TaxItem", ns))
        {
            var basis = number(item, "e:TaxableAmount") ?? 0m;
            var amount = number(item, "e:TaxAmount") ?? 0m;
            var category = item.SelectSingle("e:TaxPercent/@TaxCategoryCode", ns)?.Value?.StringToNullableEnum<TaxCategoryCodes>() ?? TaxCategoryCodes.S;
            desc.AddApplicableTradeTax(basis, number(item, "e:TaxPercent") ?? 0m, amount, TaxTypes.VAT, category,
                exemptionReason: category == TaxCategoryCodes.S ? null : text(item, "e:Comment"));
            basisTotal += basis;
            taxTotal += amount;
        }

        // payment
        var method = root.SelectSingle("e:PaymentMethod", ns);
        if (method != null)
        {
            var kind = method.SelectSingle("e:NoPayment | e:SEPADirectDebit | e:UniversalBankTransaction | e:PaymentCard | e:OtherPayment", ns);
            switch (kind?.LocalName)
            {
                case "UniversalBankTransaction":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, text(method, "e:Comment"));
                    foreach (XmlNode account in kind.SelectAll("e:BeneficiaryAccount", ns))
                    {
                        desc.AddCreditorFinancialAccount(text(account, "e:IBAN"), text(account, "e:BIC"), id: text(account, "e:BankAccountNr"), bankName: text(account, "e:BankName"), name: text(account, "e:BankAccountOwner"));
                    }
                    desc.PaymentReference = text(kind, "e:PaymentReference") ?? desc.PaymentReference;
                    break;
                case "SEPADirectDebit":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPADirectDebit, text(method, "e:Comment"), text(kind, "e:CreditorID"), text(kind, "e:MandateReference"));
                    if (text(kind, "e:IBAN") != null)
                    {
                        desc.AddDebitorFinancialAccount(text(kind, "e:IBAN"), text(kind, "e:BIC"), name: text(kind, "e:BankAccountOwner"));
                    }
                    break;
                case "PaymentCard":
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.BankCard, text(method, "e:Comment"));
                    desc.PaymentMeans.FinancialCard = new FinancialCard { Id = text(kind, "e:PrimaryAccountNumber"), CardholderName = text(kind, "e:CardHolderName") };
                    break;
                case "NoPayment":
                    if (text(method, "e:Comment") != null)
                    {
                        desc.PaymentMeans = new PaymentMeans { Information = text(method, "e:Comment") }; // nothing to pay, but keep the remark
                    }
                    break;
                default:
                    desc.SetPaymentMeans(PaymentMeansTypeCodes.MutuallyDefined, text(method, "e:Comment"));
                    break;
            }
        }
        var conditions = root.SelectSingle("e:PaymentConditions", ns);
        if (conditions != null)
        {
            desc.AddTradePaymentTerms(text(conditions, "e:Comment") ?? string.Empty, date(conditions, "e:DueDate"));
            foreach (XmlNode discount in conditions.SelectAll("e:Discount", ns))
            {
                desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, null, number(discount, "e:Percentage"), number(discount, "e:BaseAmount"), number(discount, "e:Amount"), date(discount, "e:PaymentDate"));
            }
        }
        var note = text(root, "e:Comment");
        if (note != null)
        {
            desc.AddNote(note);
        }

        var grandTotal = number(root, "e:TotalGrossAmount") ?? (basisTotal + taxTotal);
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: chargeTotal != 0m ? chargeTotal : null,
            allowanceTotalAmount: allowanceTotal != 0m ? allowanceTotal : null,
            taxBasisAmount: basisTotal,
            taxTotalAmount: taxTotal,
            grandTotalAmount: grandTotal,
            totalPrepaidAmount: number(root, "e:PrepaidAmount") is { } prepaid && (prepaid != 0m) ? prepaid : null,
            roundingAmount: number(root, "e:RoundingAmount") is { } rounding && (rounding != 0m) ? rounding : null,
            duePayableAmount: number(root, "e:PayableAmount") ?? grandTotal);
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text)
    {
        var party = new Party
        {
            Name = text(node, "e:Address/e:Name"),
            Street = text(node, "e:Address/e:Street"),
            City = text(node, "e:Address/e:Town"),
            Postcode = text(node, "e:Address/e:ZIP"),
            Country = ((node?.SelectSingle("e:Address/e:Country", ns) as XmlElement)?.GetAttribute("CountryCode") is { Length: 2 } code ? code : text(node, "e:Address/e:Country"))?.StringToNullableEnum<CountryCodes>()
        };
        foreach (var further in node.SelectAll("e:FurtherIdentification", ns).OfType<XmlElement>())
        {
            if (further.GetAttribute("IdentificationType") == "FN")
            {
                party.SpecifiedLegalOrganization = new LegalOrganization(null, further.InnerText.Trim());
            }
        }
        var addressID = text(node, "e:Address/e:AddressIdentifier");
        if (addressID != null)
        {
            party.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, addressID);
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, Func<XmlNode, string, string> text)
    {
        var name = text(node, "e:Contact/e:Name");
        var phone = text(node, "e:Contact/e:Phone") ?? text(node, "e:Address/e:Phone");
        var email = text(node, "e:Contact/e:Email") ?? text(node, "e:Address/e:Email");
        if ((name == null) && (phone == null) && (email == null))
        {
            return null;
        }
        return new Contact { Name = name, PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()


    private static void _ReadTaxIDs(XmlNode node, XmlNamespaceManager ns, Func<XmlNode, string, string> text, Action<string, TaxRegistrationSchemeID> add)
    {
        var vat = text(node, "e:VATIdentificationNumber");
        if ((vat != null) && (vat != InvoiceDescriptorEbInterfaceWriter.NoVatID))
        {
            add(vat, TaxRegistrationSchemeID.VA);
        }
        foreach (var further in node.SelectAll("e:FurtherIdentification", ns).OfType<XmlElement>())
        {
            if (further.GetAttribute("IdentificationType") == "FS")
            {
                add(further.InnerText.Trim(), TaxRegistrationSchemeID.FC);
            }
        }
    } // !_ReadTaxIDs()
} // !InvoiceDescriptorEbInterfaceReader
