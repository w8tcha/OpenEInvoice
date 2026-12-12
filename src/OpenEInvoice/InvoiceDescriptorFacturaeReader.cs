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
/// Reads the Spanish e-invoice Facturae 3.2.x. A batch with several invoices is read from its first invoice; a signature is ignored.
/// </summary>
internal class InvoiceDescriptorFacturaeReader : IInvoiceDescriptorReader
{
    private const string _NamespacePrefix = "http://www.facturae.gob.es/formato/Versiones/Facturaev3_2";
    private const string _LegacyNamespacePrefix = "http://www.facturae.es/Facturae/2009/v3.2/Facturae";


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return (data.Contains("\"" + _NamespacePrefix) || data.Contains("\"" + _LegacyNamespacePrefix)) && data.Contains("Facturae");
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
        var invoice = root.SelectSingleNode("Invoices/Invoice");
        var header = invoice.SelectSingleNode("InvoiceHeader");
        var issue = invoice.SelectSingleNode("InvoiceIssueData");
        var totals = invoice.SelectSingleNode("InvoiceTotals");

        var currency = (text(issue, "InvoiceCurrencyCode") ?? "EUR").StringToEnum<CurrencyCodes>();
        var series = text(header, "InvoiceSeriesCode");
        var desc = InvoiceDescriptor.CreateInvoice(series + text(header, "InvoiceNumber"), date(issue, "IssueDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;

        // a corrective invoice with a negative total is a credit note; its amounts are read as positive values
        var invoiceTotal = number(totals, "InvoiceTotal") ?? 0m;
        var corrective = header.SelectSingleNode("Corrective");
        var isCorrective = (text(header, "InvoiceClass") is "OR" or "CR" or "CO" or "CC") || (corrective != null);
        var sign = isCorrective && (invoiceTotal < 0m) ? -1m : 1m;
        desc.Type = !isCorrective ? InvoiceType.Invoice : (sign < 0m ? InvoiceType.CreditNote : InvoiceType.Correction);
        if (corrective != null)
        {
            desc.AddInvoiceReferencedDocument(text(corrective, "InvoiceSeriesCode") + text(corrective, "InvoiceNumber"), date(corrective, "InvoiceIssueDate"));
            desc.CreditNoteReasonCode = text(corrective, "ReasonCode");
        }

        // parties
        var parties = root.SelectSingleNode("Parties");
        var seller = parties.SelectSingleNode("SellerParty");
        var buyer = parties.SelectSingleNode("BuyerParty");
        desc.Seller = _ReadParty(seller);
        desc.SellerContact = _ReadContact(seller);
        _ReadTaxID(seller, desc.AddSellerTaxRegistration);
        desc.Buyer = _ReadParty(buyer);
        desc.BuyerContact = _ReadContact(buyer);
        _ReadTaxID(buyer, desc.AddBuyerTaxRegistration);
        foreach (XmlNode centre in buyer.SelectNodes("AdministrativeCentres/AdministrativeCentre"))
        {
            var code = text(centre, "CentreCode");
            switch (text(centre, "RoleTypeCode"))
            {
                case "01": desc.BuyerAccountingOffice = code; break;
                case "02": desc.BuyerManagingBody = code; break;
                case "03": desc.BuyerProcessingUnit = code; break;
            }
        }
        var buyerResidence = text(buyer, "TaxIdentification/ResidenceTypeCode");

        // issue data
        desc.ActualDeliveryDate = date(issue, "OperationDate");
        desc.BillingPeriodStart = date(issue, "InvoicingPeriod/StartDate");
        desc.BillingPeriodEnd = date(issue, "InvoicingPeriod/EndDate");
        var taxCurrency = text(issue, "TaxCurrencyCode")?.StringToNullableEnum<CurrencyCodes>();
        if ((taxCurrency != null) && (taxCurrency != currency))
        {
            desc.TaxCurrency = taxCurrency;
            desc.TaxExchangeRate = number(issue, "ExchangeRateDetails/ExchangeRate");
        }
        var order = text(issue, "ReceiverTransactionReference");
        if (order != null)
        {
            desc.SetBuyerOrderReferenceDocument(order);
        }
        var contract = text(issue, "ReceiverContractReference");
        if (contract != null)
        {
            desc.SetContractReferencedDocument(contract, null);
        }
        var notes = text(invoice, "AdditionalData/InvoiceAdditionalInformation");
        if (notes != null)
        {
            desc.AddNote(notes);
        }
        var legalReference = text(invoice, "LegalLiterals/LegalReference");

        // lines
        var lineRates = new List<(decimal Rate, TaxCategoryCodes Category, string Reason)>();
        foreach (XmlNode row in invoice.SelectNodes("Items/InvoiceLine"))
        {
            var percent = number(row, "TaxesOutputs/Tax/TaxRate") ?? 0m;
            var reason = text(row, "SpecialTaxableEvent/SpecialTaxableEventReason");
            var category = Category(percent, text(row, "SpecialTaxableEvent/SpecialTaxableEventCode"), reason, buyerResidence);
            lineRates.Add((percent, category, reason));
            var name = text(row, "ItemDescription") ?? string.Empty;
            var additional = text(row, "AdditionalLineItemInformation");
            var line = desc.AddTradeLineItem(name,
                netUnitPrice: number(row, "UnitPriceWithoutTax") ?? 0m,
                unitCode: Unit(text(row, "UnitOfMeasure")),
                description: additional,
                billedQuantity: sign * (number(row, "Quantity") ?? 1m),
                lineTotalAmount: sign * (number(row, "GrossAmount") ?? 0m),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent,
                sellerAssignedID: text(row, "ArticleCode") ?? string.Empty,
                billingPeriodStart: date(row, "LineItemPeriod/StartDate"),
                billingPeriodEnd: date(row, "LineItemPeriod/EndDate"));
            if (category != TaxCategoryCodes.S)
            {
                line.TaxExemptionReason = reason;
            }
            var lineOrder = text(row, "ReceiverTransactionReference");
            if (lineOrder != null)
            {
                line.SetOrderReferencedDocument(lineOrder, null, null);
            }
            foreach (XmlNode discount in row.SelectNodes("DiscountsAndRebates/Discount"))
            {
                line.AddSpecifiedTradeAllowance(currency, null, sign * (number(discount, "DiscountAmount") ?? 0m), number(discount, "DiscountRate"), text(discount, "DiscountReason"));
            }
            foreach (XmlNode charge in row.SelectNodes("Charges/Charge"))
            {
                line.AddSpecifiedTradeCharge(currency, null, sign * (number(charge, "ChargeAmount") ?? 0m), number(charge, "ChargeRate"), text(charge, "ChargeReason"));
            }
        }

        // VAT breakdown; the category of a rate comes from its lines
        foreach (XmlNode tax in invoice.SelectNodes("TaxesOutputs/Tax"))
        {
            var percent = number(tax, "TaxRate") ?? 0m;
            var fromLine = lineRates.FirstOrDefault(r => r.Rate == percent);
            var category = percent != 0m ? TaxCategoryCodes.S : (lineRates.Any(r => r.Rate == percent) ? fromLine.Category : TaxCategoryCodes.Z);
            var reason = category == TaxCategoryCodes.S ? null : (fromLine.Reason ?? legalReference);
            desc.AddApplicableTradeTax(sign * (number(tax, "TaxableBase/TotalAmount") ?? 0m), percent, sign * (number(tax, "TaxAmount/TotalAmount") ?? 0m),
                TaxTypes.VAT, category, exemptionReason: reason);
        }

        // document level allowances and charges, with the VAT of the only (or first) taxed rate
        var mainTax = desc.Taxes.FirstOrDefault(t => t.CategoryCode == TaxCategoryCodes.S) ?? desc.Taxes.FirstOrDefault();
        foreach (XmlNode discount in totals.SelectNodes("GeneralDiscounts/Discount"))
        {
            desc.AddTradeAllowance(null, currency, sign * (number(discount, "DiscountAmount") ?? 0m), number(discount, "DiscountRate"), text(discount, "DiscountReason"),
                TaxTypes.VAT, mainTax?.CategoryCode ?? TaxCategoryCodes.S, mainTax?.Percent ?? 0m);
        }
        foreach (XmlNode charge in totals.SelectNodes("GeneralSurcharges/Charge"))
        {
            desc.AddTradeCharge(null, currency, sign * (number(charge, "ChargeAmount") ?? 0m), number(charge, "ChargeRate"), text(charge, "ChargeReason"),
                TaxTypes.VAT, mainTax?.CategoryCode ?? TaxCategoryCodes.S, mainTax?.Percent ?? 0m);
        }

        // payment
        foreach (XmlNode installment in invoice.SelectNodes("PaymentDetails/Installment"))
        {
            if (desc.PaymentMeans == null)
            {
                desc.SetPaymentMeans(PaymentMeans(text(installment, "PaymentMeans")));
            }
            desc.AddTradePaymentTerms(string.Empty, date(installment, "InstallmentDueDate"));
            var iban = text(installment, "AccountToBeCredited/IBAN");
            if ((iban != null) && !desc.CreditorBankAccounts.Exists(a => a.IBAN == iban))
            {
                desc.AddCreditorFinancialAccount(iban, text(installment, "AccountToBeCredited/BIC"));
            }
            var debitIban = text(installment, "AccountToBeDebited/IBAN");
            if ((debitIban != null) && !desc.DebitorBankAccounts.Exists(a => a.IBAN == debitIban))
            {
                desc.AddDebitorFinancialAccount(debitIban, text(installment, "AccountToBeDebited/BIC"));
            }
            desc.PaymentReference = text(installment, "PaymentReconciliationReference") ?? desc.PaymentReference;
        }

        var prepaid = number(totals, "TotalPaymentsOnAccount");
        var allowanceTotal = number(totals, "TotalGeneralDiscounts");
        var chargeTotal = number(totals, "TotalGeneralSurcharges");
        desc.SetTotals(lineTotalAmount: sign * (number(totals, "TotalGrossAmount") ?? 0m),
            chargeTotalAmount: chargeTotal.HasValue ? sign * chargeTotal : null,
            allowanceTotalAmount: allowanceTotal.HasValue ? sign * allowanceTotal : null,
            taxBasisAmount: sign * (number(totals, "TotalGrossAmountBeforeTaxes") ?? 0m),
            taxTotalAmount: sign * (number(totals, "TotalTaxOutputs") ?? 0m),
            grandTotalAmount: sign * invoiceTotal,
            totalPrepaidAmount: prepaid.HasValue ? sign * prepaid : null,
            duePayableAmount: sign * (number(totals, "TotalExecutableAmount") ?? number(totals, "TotalOutstandingAmount") ?? invoiceTotal));
        return desc;
    } // !Load()


    private static string text(XmlNode node, string xpath)
    {
        var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    } // !text()


    private static decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;


    private static DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;


    /// <summary>
    /// EN 16931 VAT category of a Facturae line: S with VAT; without VAT from the special taxable event and the buyer's residence
    /// </summary>
    internal static TaxCategoryCodes Category(decimal percent, string specialTaxableEvent, string reason, string buyerResidence)
    {
        if (percent != 0m)
        {
            return TaxCategoryCodes.S;
        }
        switch (specialTaxableEvent)
        {
            case "02":
                return (reason?.IndexOf("sujeto pasivo", StringComparison.OrdinalIgnoreCase) >= 0) ? TaxCategoryCodes.AE : TaxCategoryCodes.O;
            case "01":
                return buyerResidence switch
                {
                    "U" => TaxCategoryCodes.K,
                    "E" => TaxCategoryCodes.G,
                    _ => TaxCategoryCodes.E
                };
            default:
                return TaxCategoryCodes.Z;
        }
    } // !Category()


    /// <summary>
    /// UN/ECE unit of a Facturae unit of measure
    /// </summary>
    internal static QuantityCodes Unit(string unit) => unit switch
    {
        "02" => QuantityCodes.HUR,
        "03" => QuantityCodes.KGM,
        "04" => QuantityCodes.LTR,
        "06" => QuantityCodes.XBX,
        "15" => QuantityCodes.CLT,
        "16" => QuantityCodes.CMT,
        "18" => QuantityCodes.DZN,
        "21" => QuantityCodes.GRM,
        "22" => QuantityCodes.KMT,
        "25" => QuantityCodes.MTR,
        "26" => QuantityCodes.MMT,
        "28" => QuantityCodes.XPK,
        "33" => QuantityCodes.MTQ,
        "34" => QuantityCodes.SEC,
        "35" => QuantityCodes.WTT,
        "36" => QuantityCodes.KWH,
        _ => QuantityCodes.C62
    };


    /// <summary>
    /// UNTDID 4461 payment means of a Facturae payment means
    /// </summary>
    internal static PaymentMeansTypeCodes PaymentMeans(string means) => means switch
    {
        "01" => PaymentMeansTypeCodes.InCash,
        "02" => PaymentMeansTypeCodes.DirectDebit,
        "04" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
        "11" or "16" => PaymentMeansTypeCodes.Cheque,
        "19" => PaymentMeansTypeCodes.BankCard,
        _ => PaymentMeansTypeCodes.MutuallyDefined
    };


    private static Party _ReadParty(XmlNode node)
    {
        var entity = node.SelectSingleNode("LegalEntity") ?? node.SelectSingleNode("Individual");
        var name = text(entity, "CorporateName")
                   ?? string.Join(" ", new[] { "Name", "FirstSurname", "SecondSurname" }.Select(n => text(entity, n)).Where(s => s != null));
        var party = new Party { Name = name };
        var spain = entity?.SelectSingleNode("AddressInSpain");
        if (spain != null)
        {
            party.Street = text(spain, "Address");
            party.Postcode = text(spain, "PostCode");
            party.City = text(spain, "Town");
            party.CountrySubdivisionName = text(spain, "Province");
            party.Country = CountryCodes.ES;
            return party;
        }

        var overseas = entity?.SelectSingleNode("OverseasAddress");
        if (overseas != null)
        {
            party.Street = text(overseas, "Address");
            var postcodeAndTown = text(overseas, "PostCodeAndTown") ?? string.Empty;
            var space = postcodeAndTown.IndexOf(' ');
            // the post code comes first if the first word contains a digit
            if ((space > 0) && postcodeAndTown.Substring(0, space).Any(char.IsDigit))
            {
                party.Postcode = postcodeAndTown.Substring(0, space);
                party.City = postcodeAndTown.Substring(space + 1).Trim();
            }
            else
            {
                party.City = postcodeAndTown;
            }
            var province = text(overseas, "Province");
            party.CountrySubdivisionName = province != party.City ? province : null;
            party.Country = InvoiceDescriptorFacturaeWriter.Alpha2(text(overseas, "CountryCode"));
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node)
    {
        var details = (node.SelectSingleNode("LegalEntity") ?? node.SelectSingleNode("Individual"))?.SelectSingleNode("ContactDetails");
        if (details == null)
        {
            return null;
        }
        return new Contact
        {
            Name = text(details, "ContactPersons"),
            PhoneNo = text(details, "Telephone"),
            EmailAddress = text(details, "ElectronicMail")
        };
    } // !_ReadContact()


    /// <summary>
    /// The tax identifier is read as VAT identifier, Spanish NIFs with the country prefix ES
    /// </summary>
    private static void _ReadTaxID(XmlNode node, Action<string, TaxRegistrationSchemeID> add)
    {
        var no = text(node, "TaxIdentification/TaxIdentificationNumber");
        if (no == null)
        {
            return;
        }
        if ((text(node, "TaxIdentification/ResidenceTypeCode") == "R") && !no.StartsWith("ES", StringComparison.OrdinalIgnoreCase))
        {
            no = "ES" + no;
        }
        add(no, TaxRegistrationSchemeID.VA);
    } // !_ReadTaxID()
} // !InvoiceDescriptorFacturaeReader
