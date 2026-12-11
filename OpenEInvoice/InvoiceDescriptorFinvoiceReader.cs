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
/// Reads the Finnish e-invoice Finvoice (versions 1.3 to 3.0)
/// </summary>
internal class InvoiceDescriptorFinvoiceReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("<Finvoice ") && data.Contains("Version=") && data.Contains("<InvoiceDetails>");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        byte[] data;
        using (var ms = new MemoryStream())
        {
            stream.CopyTo(ms);
            data = ms.ToArray();
        }
        var doc = new XmlDocument { XmlResolver = null };
        doc.LoadXml(Iso885915.DecodeXml(data));
        var root = doc.DocumentElement;
        var details = root.SelectSingleNode("InvoiceDetails");

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        static decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath)?.Replace(" ", string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        static DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;
        static string texts(XmlNode node, string xpath) => string.Join(" ", node.SelectNodes(xpath).Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(t => t.Length > 0));

        var currencyCode = details?.SelectSingleNode("InvoiceTotalVatIncludedAmount/@AmountCurrencyIdentifier")?.Value;
        var currency = currencyCode?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EUR;
        var desc = InvoiceDescriptor.CreateInvoice(text(details, "InvoiceNumber"), date(details, "InvoiceDate") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        var typeCode = text(details, "InvoiceTypeCode");
        var unType = text(details, "InvoiceTypeCodeUN")?.StringToNullableEnum<InvoiceType>();
        desc.Type = unType is { } t && (t != InvoiceType.Unknown) ? t : (typeCode == "INV02" ? InvoiceType.CreditNote : InvoiceType.Invoice);
        var sign = InvoiceDescriptorFinvoiceWriter.IsCreditNote(desc.Type) && ((number(details, "InvoiceTotalVatIncludedAmount") ?? 0m) < 0m) ? -1m : 1m;
        decimal? amount(XmlNode node, string xpath) => number(node, xpath) is { } value ? sign * value : null;

        foreach (XmlNode reference in details.SelectNodes("OriginalInvoiceReference"))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "InvoiceNumber"), date(reference, "InvoiceDate"));
        }
        if ((desc.GetInvoiceReferencedDocuments().Count == 0) && (text(details, "OriginalInvoiceNumber") != null))
        {
            desc.AddInvoiceReferencedDocument(text(details, "OriginalInvoiceNumber"), date(details, "OriginalInvoiceDate"));
        }
        desc.BillingPeriodStart = date(details, "InvoicingPeriodStartDate");
        desc.BillingPeriodEnd = date(details, "InvoicingPeriodEndDate");
        desc.ActualDeliveryDate = date(root, "DeliveryDetails/DeliveryDate");
        var sellerOrder = text(details, "SellerReferenceIdentifier");
        if (sellerOrder != null)
        {
            desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = sellerOrder };
        }
        var order = text(details, "OrderIdentifier");
        if (order != null)
        {
            desc.SetBuyerOrderReferenceDocument(order, date(details, "OrderDate"));
        }
        var contract = text(details, "AgreementIdentifier");
        if (contract != null)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = contract, IssueDateTime = date(details, "AgreementDate") };
        }
        desc.ReferenceOrderNo = text(details, "BuyerReferenceIdentifier");
        var project = text(details, "ProjectReferenceIdentifier");
        if (project != null)
        {
            desc.SpecifiedProcuringProject = new SpecifiedProcuringProject { ID = project, Name = project };
        }
        if (details.SelectSingleNode("ExchangeRate") != null)
        {
            desc.TaxExchangeRate = number(details, "ExchangeRate");
            desc.TaxCurrency = details.SelectSingleNode("InvoiceTotalVatAccountingAmount/@AmountCurrencyIdentifier")?.Value?.StringToNullableEnum<CurrencyCodes>();
        }

        // parties
        var seller = root.SelectSingleNode("SellerPartyDetails");
        desc.Seller = _ReadParty(seller, "Seller", text);
        foreach (var code in seller?.SelectNodes("SellerCode").Cast<XmlElement>() ?? [])
        {
            _AssignPartyCode(desc.Seller, code);
        }
        desc.SellerContact = _ReadContact(root, "Seller", text);
        var sellerVat = text(seller, "SellerOrganisationTaxCode");
        if (sellerVat != null)
        {
            desc.AddSellerTaxRegistration(sellerVat, TaxRegistrationSchemeID.VA);
        }
        var sellerTaxNo = text(root, "SellerInformationDetails/SellerTaxRegistrationText");
        if (sellerTaxNo != null)
        {
            desc.AddSellerTaxRegistration(sellerTaxNo, TaxRegistrationSchemeID.FC);
        }

        var buyer = root.SelectSingleNode("BuyerPartyDetails");
        desc.Buyer = _ReadParty(buyer, "Buyer", text);
        if (buyer?.SelectSingleNode("BuyerCode") is XmlElement buyerCode)
        {
            _AssignPartyCode(desc.Buyer, buyerCode);
        }
        desc.BuyerContact = _ReadContact(root, "Buyer", text);
        var buyerVat = text(buyer, "BuyerOrganisationTaxCode");
        if (buyerVat != null)
        {
            desc.AddBuyerTaxRegistration(buyerVat, TaxRegistrationSchemeID.VA);
        }

        var delivery = root.SelectSingleNode("DeliveryPartyDetails");
        if (delivery != null)
        {
            desc.ShipTo = _ReadParty(delivery, "Delivery", text);
        }

        // lines
        decimal lineTotal = 0m;
        var rowNumber = 0;
        foreach (XmlNode row in root.SelectNodes("InvoiceRow[not(SubInvoiceRow)]"))
        {
            rowNumber++;
            var quantityNode = row.SelectSingleNode("InvoicedQuantity") ?? row.SelectSingleNode("DeliveredQuantity");
            var quantity = (number(quantityNode, ".") ?? 1m) * sign;
            var unit = (quantityNode as XmlElement)?.GetAttribute("QuantityUnitCodeUN")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62;
            var vatAmount = amount(row, "RowVatAmount");
            var net = amount(row, "RowVatExcludedAmount")
                ?? ((amount(row, "RowAmount") is { } gross) ? gross - (vatAmount ?? 0m) : (decimal?)null);
            var price = number(row, "UnitPriceNetAmount") ?? number(row, "UnitPriceAmount");
            if (!price.HasValue)
            {
                price = (net.HasValue && (quantity != 0m)) ? Math.Round(net.Value / quantity, 4) : 0m;
            }
            net ??= quantity * price.Value;
            var rate = number(row, "RowVatRatePercent") ?? 0m;
            var name = text(row, "ArticleName") ?? text(row, "ArticleDescription") ?? texts(row, "RowFreeText");
            var ean = text(row, "EanCode");
            var line = desc.AddTradeLineItem(text(row, "RowPositionIdentifier") ?? rowNumber.ToString(CultureInfo.InvariantCulture), name ?? string.Empty,
                netUnitPrice: price.Value,
                unitCode: unit,
                description: text(row, "ArticleName") != null ? text(row, "ArticleDescription") : null,
                unitQuantity: number(row, "UnitPriceBaseQuantity"),
                grossUnitPrice: row.SelectSingleNode("UnitPriceNetAmount") != null ? number(row, "UnitPriceAmount") : null,
                billedQuantity: quantity,
                lineTotalAmount: net,
                taxType: TaxTypes.VAT,
                categoryCode: _Category(text(row, "RowVatCode"), rate),
                taxPercent: rate,
                id: ean == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, ean),
                sellerAssignedID: text(row, "ArticleIdentifier") ?? string.Empty,
                buyerAssignedID: text(row, "BuyerArticleIdentifier") ?? string.Empty,
                buyerOrderLineID: text(row, "RowOrderPositionIdentifier") ?? string.Empty,
                buyerOrderID: text(row, "RowIdentifier") ?? string.Empty,
                buyerOrderDate: date(row, "RowIdentifierDate"),
                billingPeriodStart: date(row, "StartDate"),
                billingPeriodEnd: date(row, "EndDate"));
            if (text(row, "ArticleName") != null)
            {
                var rowText = texts(row, "RowFreeText");
                if (rowText.Length > 0)
                {
                    line.AssociatedDocument.Notes.Add(new Note(rowText, null, null));
                }
            }
            foreach (XmlNode discount in new[] { row }.Concat(row.SelectNodes("RowProgressiveDiscountDetails").Cast<XmlNode>()))
            {
                var discountAmount = amount(discount, "RowDiscountAmount");
                if (discountAmount.HasValue || number(discount, "RowDiscountPercent").HasValue)
                {
                    line.AddSpecifiedTradeAllowance(currency, amount(discount, "RowDiscountBaseAmount"), discountAmount ?? 0m, number(discount, "RowDiscountPercent"), text(discount, "RowDiscountTypeText"));
                }
            }
            foreach (XmlNode charge in row.SelectNodes("RowChargeDetails"))
            {
                line.AddSpecifiedTradeCharge(currency, amount(charge, "BaseAmount"), amount(charge, "Amount") ?? 0m, number(charge, "Percent"), text(charge, "ReasonText"));
            }
            lineTotal += net.Value;
        }

        // document level discounts and charges
        decimal allowanceTotal = 0m;
        decimal chargeTotal = 0m;
        foreach (XmlNode discount in details.SelectNodes("DiscountDetails"))
        {
            var value = amount(discount, "Amount") ?? 0m;
            var rate = number(discount, "VatRatePercent") ?? 0m;
            desc.AddTradeAllowance(amount(discount, "BaseAmount"), currency, value, number(discount, "Percent"), text(discount, "FreeText"), TaxTypes.VAT, _Category(text(discount, "VatCategoryCode"), rate), rate,
                text(discount, "ReasonCode")?.StringToNullableEnum<AllowanceReasonCodes>());
            allowanceTotal += value;
        }
        foreach (XmlNode charge in details.SelectNodes("ChargeDetails"))
        {
            var value = amount(charge, "Amount") ?? 0m;
            var rate = number(charge, "VatRatePercent") ?? 0m;
            desc.AddTradeCharge(amount(charge, "BaseAmount"), currency, value, number(charge, "Percent"), text(charge, "ReasonText"), TaxTypes.VAT, _Category(text(charge, "VatCategoryCode"), rate), rate,
                text(charge, "ReasonCode")?.StringToNullableEnum<ChargeReasonCodes>());
            chargeTotal += value;
        }

        // VAT breakdown
        decimal basisTotal = 0m;
        decimal taxTotal = 0m;
        foreach (XmlNode vat in details.SelectNodes("VatSpecificationDetails"))
        {
            var basis = amount(vat, "VatBaseAmount") ?? 0m;
            var tax = amount(vat, "VatRateAmount") ?? 0m;
            var rate = number(vat, "VatRatePercent") ?? 0m;
            var category = _Category(text(vat, "VatCode"), rate);
            var reason = texts(vat, "VatFreeText");
            desc.AddApplicableTradeTax(basis, rate, tax, TaxTypes.VAT, category,
                exemptionReasonCode: text(vat, "VatExemptionReasonCode")?.StringToNullableEnum<TaxExemptionReasonCodes>(),
                exemptionReason: reason.Length > 0 ? reason : null);
            basisTotal += basis;
            taxTotal += tax;
        }

        // notes and payment terms
        foreach (XmlNode note in details.SelectNodes("InvoiceFreeText"))
        {
            if (note.InnerText.Trim().Length > 0)
            {
                desc.AddNote(note.InnerText.Trim());
            }
        }
        foreach (XmlNode terms in details.SelectNodes("PaymentTermsDetails"))
        {
            var termsText = texts(terms, "PaymentTermsFreeText");
            var dueDate = date(terms, "InvoiceDueDate");
            if ((termsText.Length > 0) || dueDate.HasValue)
            {
                desc.AddTradePaymentTerms(termsText, dueDate);
            }
            if ((terms.SelectSingleNode("CashDiscountPercent") != null) || (terms.SelectSingleNode("CashDiscountAmount") != null))
            {
                desc.AddTradePaymentTerms(string.Empty, null, PaymentTermsType.Skonto, null, number(terms, "CashDiscountPercent"), amount(terms, "CashDiscountBaseAmount"), amount(terms, "CashDiscountAmount"), date(terms, "CashDiscountDate"));
            }
        }

        // payment
        var epi = root.SelectSingleNode("EpiDetails");
        var instruction = epi?.SelectSingleNode("EpiPaymentInstructionDetails");
        var meansCode = text(instruction, "EpiPaymentMeansCode")?.StringToNullableEnum<PaymentMeansTypeCodes>();
        var card = root.SelectSingleNode("PaymentCardInfo");
        var directDebit = root.SelectSingleNode("DirectDebitInfo");
        if (directDebit != null)
        {
            desc.SetPaymentMeans(meansCode ?? PaymentMeansTypeCodes.SEPADirectDebit, text(instruction, "EpiPaymentMeansText"), text(directDebit, "CreditorIdentifier"), text(directDebit, "MandateReference"));
            var debited = text(directDebit, "DebitedAccountID");
            if (debited != null)
            {
                if (directDebit.SelectSingleNode("DebitedAccountID/@IdentificationSchemeName")?.Value == "BBAN")
                {
                    desc.AddDebitorFinancialAccount(null, null, id: debited);
                }
                else
                {
                    desc.AddDebitorFinancialAccount(debited, null);
                }
            }
        }
        else
        {
            desc.SetPaymentMeans(meansCode ?? (card != null ? PaymentMeansTypeCodes.BankCard : PaymentMeansTypeCodes.SEPACreditTransfer), text(instruction, "EpiPaymentMeansText"));
        }
        if (card != null)
        {
            desc.PaymentMeans.FinancialCard = new FinancialCard { Id = text(card, "PrimaryAccountNumber"), CardholderName = text(card, "CardHolderName") };
        }
        var accounts = root.SelectNodes("SellerInformationDetails/SellerAccountDetails");
        if (accounts.Count > 0)
        {
            foreach (XmlNode account in accounts)
            {
                _AddCreditorAccount(desc, account.SelectSingleNode("SellerAccountID") as XmlElement, text(account, "SellerBic"), null, text(account, "SellerAccountName"));
            }
        }
        else if (epi?.SelectSingleNode("EpiPartyDetails/EpiBeneficiaryPartyDetails/EpiAccountID") is XmlElement epiAccount)
        {
            _AddCreditorAccount(desc, epiAccount, text(epi, "EpiPartyDetails/EpiBfiPartyDetails/EpiBfiIdentifier"), text(epi, "EpiPartyDetails/EpiBfiPartyDetails/EpiBfiName"), null);
        }
        desc.PaymentReference = text(instruction, "EpiRemittanceInfoIdentifier") ?? text(epi, "EpiIdentificationDetails/EpiReference") ?? string.Empty;
        if (!desc.GetTradePaymentTerms().Any(t => t.DueDate.HasValue) && (date(instruction, "EpiDateOptionDate") is { } epiDue))
        {
            desc.AddTradePaymentTerms(string.Empty, epiDue);
        }

        var grandTotal = amount(details, "InvoiceTotalVatIncludedAmount") ?? (basisTotal + taxTotal);
        var prepaid = amount(details, "InvoicePaidAmount");
        var rounding = amount(details, "InvoiceTotalRoundoffAmount");
        desc.SetTotals(lineTotalAmount: amount(details, "RowsTotalVatExcludedAmount") ?? lineTotal,
            chargeTotalAmount: amount(details, "ChargesTotalVatExcludedAmount") ?? (chargeTotal != 0m ? chargeTotal : null),
            allowanceTotalAmount: amount(details, "DiscountsTotalVatExcludedAmount") ?? (allowanceTotal != 0m ? allowanceTotal : null),
            taxBasisAmount: amount(details, "InvoiceTotalVatExcludedAmount") ?? basisTotal,
            taxTotalAmount: amount(details, "InvoiceTotalVatAmount") ?? taxTotal,
            grandTotalAmount: grandTotal,
            totalPrepaidAmount: (prepaid ?? 0m) != 0m ? prepaid : null,
            roundingAmount: (rounding ?? 0m) != 0m ? rounding : null,
            duePayableAmount: amount(instruction, "EpiInstructedAmount") ?? (grandTotal + (rounding ?? 0m) - (prepaid ?? 0m)));
        return desc;
    } // !Load()


    /// <summary>
    /// VAT category of a Finvoice VAT code; without code standard rate for a positive rate, exempt otherwise
    /// </summary>
    private static TaxCategoryCodes _Category(string code, decimal rate)
    {
        return code?.StringToNullableEnum<TaxCategoryCodes>() ?? (rate > 0m ? TaxCategoryCodes.S : TaxCategoryCodes.E);
    } // !_Category()


    private static void _AddCreditorAccount(InvoiceDescriptor desc, XmlElement account, string bic, string bankName, string name)
    {
        var id = account?.InnerText?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return;
        }
        if (account.GetAttribute("IdentificationSchemeName") == "BBAN")
        {
            desc.AddCreditorFinancialAccount(null, bic, id: id, bankName: bankName, name: name);
        }
        else
        {
            desc.AddCreditorFinancialAccount(id, bic, bankName: bankName, name: name);
        }
    } // !_AddCreditorAccount()


    private static void _AssignPartyCode(Party party, XmlElement code)
    {
        var value = code.InnerText.Trim();
        if (value.Length == 0)
        {
            return;
        }
        var scheme = code.GetAttribute("SchemeID");
        if (scheme.Length > 0)
        {
            party.GlobalID = new GlobalID(scheme.StringToNullableEnum<GlobalIDSchemeIdentifiers>(), value);
        }
        else
        {
            party.ID = new GlobalID(null, value);
        }
    } // !_AssignPartyCode()


    private static Party _ReadParty(XmlNode node, string prefix, Func<XmlNode, string, string> text)
    {
        if (node == null)
        {
            return new Party();
        }
        var address = node.SelectSingleNode(prefix + "PostalAddressDetails");
        var party = new Party
        {
            Name = text(node, prefix + "OrganisationName"),
            Street = string.Join(", ", address?.SelectNodes(prefix + "StreetName").Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(s => s.Length > 0) ?? []),
            City = text(address, prefix + "TownName"),
            Postcode = text(address, prefix + "PostCodeIdentifier"),
            CountrySubdivisionName = text(address, prefix + "CountrySubdivision"),
            Country = (text(address, "CountryCode") ?? "FI").StringToNullableEnum<CountryCodes>()
        };
        var identifier = text(node, prefix + "PartyIdentifier");
        if (identifier != null)
        {
            var scheme = (node.SelectSingleNode(prefix + "PartyIdentifier") as XmlElement)?.GetAttribute("SchemeID");
            party.SpecifiedLegalOrganization = new LegalOrganization(string.IsNullOrEmpty(scheme) ? null : scheme.StringToNullableEnum<GlobalIDSchemeIdentifiers>(), identifier,
                text(node, prefix + "OrganisationTradingName") ?? string.Empty);
        }
        return party;
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode root, string prefix, Func<XmlNode, string, string> text)
    {
        var name = text(root, prefix + "ContactPersonName");
        var phone = text(root, prefix + "CommunicationDetails/" + prefix + "PhoneNumberIdentifier");
        var email = text(root, prefix + "CommunicationDetails/" + prefix + "EmailaddressIdentifier");
        if ((name == null) && (phone == null) && (email == null))
        {
            return null;
        }
        return new Contact { Name = name, PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorFinvoiceReader
