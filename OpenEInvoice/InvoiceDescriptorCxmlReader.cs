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
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the cXML InvoiceDetailRequest: invoices, credit and debit memos, with lines or at header level
/// </summary>
internal class InvoiceDescriptorCxmlReader : IInvoiceDescriptorReader
{
    private decimal _Sign = 1m;
    private CurrencyCodes _Currency = CurrencyCodes.EUR;
    private bool _HasTaxDetail;


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        var buffer = new byte[8192];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = oldStreamPosition;
        var text = Encoding.UTF8.GetString(buffer, 0, read);
        return Regex.IsMatch(text, @"<cXML[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1))
            && text.Contains("<InvoiceDetailRequest");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        // the DTD is neither loaded nor processed
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        var doc = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(stream, settings))
        {
            doc.Load(reader);
        }

        var request = doc.SelectSingleNode("/cXML/Request/InvoiceDetailRequest")
            ?? throw new IllegalStreamException("The document holds no cXML InvoiceDetailRequest");
        var header = request.SelectSingleNode("InvoiceDetailRequestHeader");
        var summary = request.SelectSingleNode("InvoiceDetailSummary")
            ?? throw new IllegalStreamException("The cXML InvoiceDetailRequest has no InvoiceDetailSummary");

        _Currency = _Attribute(request.SelectSingleNode(".//Money"), "currency").StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.EUR;
        var purpose = _Attribute(header, "purpose") ?? "standard";
        var type = purpose switch
        {
            "creditMemo" or "lineLevelCreditMemo" => InvoiceType.CreditNote,
            "debitMemo" or "lineLevelDebitMemo" => InvoiceType.DebitNote,
            _ => _Attribute(header, "isERS") == "yes" ? InvoiceType.SelfBilledInvoice : InvoiceType.Invoice
        };
        // credit memos carry negative amounts
        _Sign = (type == InvoiceType.CreditNote) && (_Amount(summary, "DueAmount") ?? _Amount(summary, "NetAmount") ?? 0m) < 0m ? -1m : 1m;

        var issued = _DateTime(_Attribute(header, "invoiceDate"));
        var desc = InvoiceDescriptor.CreateInvoice(_Attribute(header, "invoiceID"), issued?.Date ?? DateTime.MinValue, _Currency);
        if (!issued.HasValue)
        {
            desc.InvoiceDate = null;
        }
        else if (issued.Value.TimeOfDay != TimeSpan.Zero)
        {
            desc.InvoiceIssueTime = issued.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }
        desc.Type = type;
        desc.Profile = Profile.Comfort;

        _ReadHeader(desc, header);

        var lineNumber = 0;
        foreach (XmlNode order in request.SelectNodes("InvoiceDetailOrder|InvoiceDetailHeaderOrder"))
        {
            var info = order.SelectSingleNode("InvoiceDetailOrderInfo");
            var orderReference = info?.SelectSingleNode("OrderReference|OrderIDInfo|MasterAgreementReference|MasterAgreementIDInfo");
            // an order known only by its document is identified by the payload ID of the order
            var orderId = _Attribute(orderReference, "orderID") ?? _Attribute(orderReference, "agreementID")
                ?? _Attribute(orderReference?.SelectSingleNode("DocumentReference"), "payloadID");
            var orderDate = _DateTime(_Attribute(orderReference, "orderDate") ?? _Attribute(orderReference, "agreementDate"))?.Date;
            if (string.IsNullOrEmpty(desc.OrderNo) && !string.IsNullOrEmpty(orderId))
            {
                desc.OrderNo = orderId;
                desc.OrderDate = orderDate;
            }
            var supplierOrder = info?.SelectSingleNode("SupplierOrderInfo");
            if ((supplierOrder != null) && (desc.SellerOrderReferencedDocument == null))
            {
                desc.SellerOrderReferencedDocument = new SellerOrderReferencedDocument
                {
                    ID = _Attribute(supplierOrder, "orderID"),
                    IssueDateTime = _DateTime(_Attribute(supplierOrder, "orderDate"))?.Date
                };
            }

            if (order.Name == "InvoiceDetailHeaderOrder")
            {
                _ReadOrderSummary(desc, order.SelectSingleNode("InvoiceDetailOrderSummary"), orderId, orderDate, ++lineNumber);
                continue;
            }
            foreach (XmlNode item in order.SelectNodes("InvoiceDetailItem|InvoiceDetailServiceItem"))
            {
                _ReadItem(desc, item, orderId, orderDate, ++lineNumber);
            }
        }

        _ReadSummary(desc, summary);
        return desc;
    } // !Load()


    private void _ReadHeader(InvoiceDescriptor desc, XmlNode header)
    {
        Party seller = null;
        Party buyer = null;
        Party billTo = null;
        Party remitTo = null;
        List<TaxRegistration> remitToRegistrations = null;
        foreach (XmlNode partner in header.SelectNodes("InvoicePartner"))
        {
            var contactNode = partner.SelectSingleNode("Contact");
            var role = _Attribute(contactNode, "role");
            var (party, contact) = _ReadContact(contactNode);
            var registrations = new List<TaxRegistration>();
            foreach (XmlNode reference in partner.SelectNodes("IdReference|Contact/IdReference"))
            {
                var identifier = _Attribute(reference, "identifier");
                switch (_Attribute(reference, "domain"))
                {
                    case "vatID": registrations.Add(new TaxRegistration { No = identifier, SchemeID = TaxRegistrationSchemeID.VA }); break;
                    case "supplierTaxID" or "federalTaxID" or "gstID" or "stateTaxID" or "provincialTaxID":
                        registrations.Add(new TaxRegistration { No = identifier, SchemeID = TaxRegistrationSchemeID.FC });
                        break;
                    case "companyRegistrationNumber" or "courtRegisterID": party.SpecifiedLegalOrganization ??= new LegalOrganization(null, identifier); break;
                    case "contactPerson":
                        contact ??= new Contact();
                        contact.Name = identifier;
                        break;
                    case "ibanID": _Account(desc).IBAN = identifier; break;
                    case "bankAccountID" or "accountID": _Account(desc).ID = identifier; break;
                    case "swiftID" or "isoBicID": _Account(desc).BIC = identifier; break;
                    case "accountName": _Account(desc).Name = identifier; break;
                }
            }

            switch (role)
            {
                case "from" or "issuerOfInvoice" or "billFrom" when seller == null:
                    seller = party;
                    desc.Seller = party;
                    desc.SellerContact = contact;
                    desc.SellerTaxRegistration.AddRange(registrations);
                    break;
                case "soldTo" when buyer == null:
                    buyer = party;
                    _SetBuyer(desc, party, contact, registrations);
                    break;
                case "billTo" when billTo == null:
                    billTo = party;
                    if (buyer == null)
                    {
                        _SetBuyer(desc, party, contact, registrations);
                    }
                    break;
                case "remitTo":
                    remitTo ??= party;
                    remitToRegistrations ??= registrations;
                    desc.Payee = party;
                    break;
            }
        }
        // the bill-to party next to the buyer (sold-to) is the invoicee
        if ((billTo != null) && (buyer != null))
        {
            desc.Invoicee = billTo;
        }
        // without the issuer, the remit-to party is the seller
        if ((seller == null) && (remitTo != null))
        {
            seller = remitTo;
            desc.Seller = remitTo;
            desc.SellerTaxRegistration.AddRange(remitToRegistrations);
        }
        // the remit-to party that is the seller is no separate payee
        if ((desc.Payee != null) && (seller != null) && (desc.Payee.Name == seller.Name))
        {
            desc.Payee = null;
        }

        var preceding = header.SelectSingleNode("InvoiceIDInfo");
        if (preceding != null)
        {
            desc.AddInvoiceReferencedDocument(_Attribute(preceding, "invoiceID"), _DateTime(_Attribute(preceding, "invoiceDate"))?.Date);
        }

        var shipping = header.SelectSingleNode("InvoiceDetailShipping");
        if (shipping != null)
        {
            desc.ActualDeliveryDate = _DateTime(_Attribute(shipping, "shippingDate"))?.Date;
            foreach (XmlNode contactNode in shipping.SelectNodes("Contact"))
            {
                var (party, contact) = _ReadContact(contactNode);
                switch (_Attribute(contactNode, "role"))
                {
                    case "shipTo":
                        desc.ShipTo = party;
                        desc.ShipToContact = contact;
                        break;
                    case "shipFrom" when desc.Seller == null:
                        desc.Seller = party;
                        break;
                    case "shipFrom" when party.Name != desc.Seller.Name:
                        desc.ShipFrom = party;
                        break;
                }
            }
        }

        var dueDate = header.SelectSingleNode("PaymentInformation") is { } information ? _DateTime(_Attribute(information, "paymentNetDueDate"))?.Date : null;
        foreach (XmlNode term in header.SelectNodes("PaymentTerm|InvoiceDetailPaymentTerm"))
        {
            var days = int.TryParse(_Attribute(term, "payInNumberOfDays"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : (int?)null;
            var percent = _Number(_Attribute(term.SelectSingleNode("Discount/DiscountPercent"), "percent") ?? _Attribute(term.SelectSingleNode("Discount/DiscountPercent"), "percentageRate")
                ?? _Attribute(term, "percentageRate"));
            desc.AddTradePaymentTerms(_Text(term, "Extrinsic[@name='description']") ?? string.Empty,
                days.HasValue && desc.InvoiceDate.HasValue ? desc.InvoiceDate.Value.AddDays(days.Value) : dueDate,
                dueDays: days, percentage: percent is 0m ? null : percent);
        }
        if ((dueDate != null) && !desc.GetTradePaymentTerms().Any())
        {
            desc.AddTradePaymentTerms(string.Empty, dueDate);
        }

        var period = header.SelectSingleNode("Period");
        if (period != null)
        {
            desc.BillingPeriodStart = _DateTime(_Attribute(period, "startDate"))?.Date;
            desc.BillingPeriodEnd = _DateTime(_Attribute(period, "endDate"))?.Date;
        }

        foreach (var comment in (_Text(header, "Comments") ?? string.Empty).Split('\n').Select(c => c.Trim()).Where(c => c.Length > 0))
        {
            desc.AddNote(comment);
        }

        foreach (XmlNode reference in header.SelectNodes("IdReference"))
        {
            var identifier = _Attribute(reference, "identifier");
            switch (_Attribute(reference, "domain"))
            {
                case "creditorRefID" or "reference" when string.IsNullOrEmpty(desc.PaymentReference): desc.PaymentReference = identifier; break;
                case "contractID": desc.ContractReferencedDocument = new ContractReferencedDocument { ID = identifier }; break;
                case "buyerReference": desc.ReferenceOrderNo = identifier; break;
            }
        }
    } // !_ReadHeader()


    private static void _SetBuyer(InvoiceDescriptor desc, Party party, Contact contact, List<TaxRegistration> registrations)
    {
        desc.Buyer = party;
        desc.BuyerContact = contact;
        desc.BuyerTaxRegistration.AddRange(registrations);
    } // !_SetBuyer()


    private static BankAccount _Account(InvoiceDescriptor desc)
    {
        var accounts = desc.GetCreditorFinancialAccounts();
        if (accounts.Count == 0)
        {
            desc.AddCreditorFinancialAccount(null, null);
        }
        return desc.GetCreditorFinancialAccounts()[0];
    } // !_Account()


    private static (Party Party, Contact Contact) _ReadContact(XmlNode node)
    {
        var party = new Party { Name = _Text(node, "Name") };
        var address = node?.SelectSingleNode("PostalAddress");
        if (address != null)
        {
            var streets = address.SelectNodes("Street").Cast<XmlNode>().Select(s => s.InnerText.Trim()).Where(s => s.Length > 0).ToList();
            party.Street = streets.ElementAtOrDefault(0);
            party.Street2 = streets.ElementAtOrDefault(1);
            party.AddressLine3 = streets.Count > 2 ? string.Join(" ", streets.Skip(2)) : null;
            party.City = _Text(address, "City");
            party.CountrySubdivisionName = _Text(address, "State");
            party.Postcode = _Text(address, "PostalCode");
            party.Country = (_Attribute(address.SelectSingleNode("Country"), "isoCountryCode") ?? _Text(address, "Country")).StringToNullableEnum<CountryCodes>();
        }

        var id = _Attribute(node, "addressID");
        if (!string.IsNullOrEmpty(id))
        {
            if (_Attribute(node, "addressIDDomain") is "ILN" or "GLN" or "EAN")
            {
                party.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, id);
            }
            else
            {
                party.ID = new GlobalID(null, id);
            }
        }

        var email = _Text(node, "Email");
        var phone = _Telephone(node?.SelectSingleNode("Phone/TelephoneNumber"));
        var fax = _Telephone(node?.SelectSingleNode("Fax/TelephoneNumber"));
        Contact contact = null;
        if ((email != null) || (phone != null) || (fax != null))
        {
            contact = new Contact { EmailAddress = email, PhoneNo = phone, FaxNo = fax };
        }
        return (party, contact);
    } // !_ReadContact()


    private static string _Telephone(XmlNode number)
    {
        if (number == null)
        {
            return null;
        }
        var country = _Text(number, "CountryCode");
        var parts = new[] { country == null ? null : "+" + country.TrimStart('+'), _Text(number, "AreaOrCityCode"), _Text(number, "Number"), _Text(number, "Extension") }
            .Where(p => !string.IsNullOrEmpty(p)).ToList();
        return parts.Count == 0 ? null : string.Join(" ", parts);
    } // !_Telephone()


    private void _ReadItem(InvoiceDescriptor desc, XmlNode item, string orderId, DateTime? orderDate, int number)
    {
        var reference = item.SelectSingleNode("InvoiceDetailItemReference|InvoiceDetailServiceItemReference");
        var description = reference?.SelectSingleNode("Description");
        var shortName = _Text(description, "ShortName");
        var text = description == null ? null : string.Concat(description.ChildNodes.Cast<XmlNode>().Where(n => n.NodeType is XmlNodeType.Text or XmlNodeType.CDATA).Select(n => n.Value)).Trim();
        var quantity = _Sign * (_Number(_Attribute(item, "quantity")) ?? 1m);
        var basis = _Number(_Attribute(item.SelectSingleNode("PriceBasisQuantity"), "quantity"));
        var subtotal = _Amount(item, "SubtotalAmount");
        var price = _Number(_Text(item, "UnitPrice/Money")) ?? (subtotal.HasValue && (quantity != 0m) ? subtotal.Value / quantity : 0m);
        var period = item.SelectSingleNode("Period");
        var total = _Amount(item, "TotalAmountWithoutTax") ?? subtotal;
        var (category, percent, taxType, exemptionCode, exemptionReason) = _ReadTaxDetail(item.SelectSingleNode("Tax/TaxDetail"));
        var invoiceLineNumber = _Attribute(item, "invoiceLineNumber") ?? number.ToString(CultureInfo.InvariantCulture);
        var gtin = _Text(reference, "InvoiceDetailItemReferenceIndustry/InvoiceDetailItemReferenceRetail/EANID");

        var line = desc.AddTradeLineItem(invoiceLineNumber,
            shortName ?? (string.IsNullOrEmpty(text) ? string.Empty : text),
            price,
            (_Text(item, "UnitOfMeasure") ?? "C62").StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
            description: shortName != null ? text : null,
            unitQuantity: basis is > 0m ? basis : null,
            billedQuantity: quantity,
            lineTotalAmount: total,
            taxType: taxType,
            categoryCode: category,
            taxPercent: percent,
            id: string.IsNullOrEmpty(gtin) ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
            sellerAssignedID: _Text(reference, "ItemID/SupplierPartID") ?? string.Empty,
            buyerAssignedID: _Text(reference, "ItemID/BuyerPartID") ?? string.Empty,
            billingPeriodStart: _DateTime(_Attribute(period, "startDate"))?.Date,
            billingPeriodEnd: _DateTime(_Attribute(period, "endDate"))?.Date);
        line.TaxExemptionReasonCode = exemptionCode;
        line.TaxExemptionReason = exemptionReason;

        // the order line, unless it is the order of the invoice and the line number of the invoice
        var orderLine = _Attribute(reference, "lineNumber");
        if (!string.IsNullOrEmpty(orderId) && ((orderId != desc.OrderNo) || ((orderLine != null) && (orderLine != invoiceLineNumber))))
        {
            line.SetOrderReferencedDocument(orderId, orderId == desc.OrderNo ? null : orderDate, orderLine);
        }

        foreach (XmlNode modification in item.SelectNodes("InvoiceItemModifications/Modification"))
        {
            var m = _ReadModification(modification);
            if (m.Charge)
            {
                line.AddSpecifiedTradeCharge(_Currency, m.Basis, m.Amount, m.Percent, m.Reason, m.Code.StringToNullableEnum<ChargeReasonCodes>());
            }
            else
            {
                line.AddSpecifiedTradeAllowance(_Currency, m.Basis, m.Amount, m.Percent, m.Reason, m.Code.StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        foreach (var comment in (_Text(item, "Comments") ?? string.Empty).Split('\n').Select(c => c.Trim()).Where(c => c.Length > 0))
        {
            line.AssociatedDocument.Notes.Add(new Note(comment, null, null));
        }
    } // !_ReadItem()


    /// <summary>
    /// An invoice at header level, with one summary per order, becomes one line per order
    /// </summary>
    private void _ReadOrderSummary(InvoiceDescriptor desc, XmlNode summary, string orderId, DateTime? orderDate, int number)
    {
        if (summary == null)
        {
            return;
        }
        var subtotal = _Amount(summary, "SubtotalAmount") ?? 0m;
        var (category, percent, taxType, exemptionCode, exemptionReason) = _ReadTaxDetail(summary.SelectSingleNode("Tax/TaxDetail"));
        var line = desc.AddTradeLineItem(_Attribute(summary, "invoiceLineNumber") ?? number.ToString(CultureInfo.InvariantCulture),
            string.IsNullOrEmpty(orderId) ? "Order" : $"Order {orderId}",
            _Sign * subtotal,
            QuantityCodes.C62,
            billedQuantity: _Sign,
            lineTotalAmount: subtotal,
            taxType: taxType,
            categoryCode: category,
            taxPercent: percent);
        line.TaxExemptionReasonCode = exemptionCode;
        line.TaxExemptionReason = exemptionReason;
        if (!string.IsNullOrEmpty(orderId) && (orderId != desc.OrderNo))
        {
            line.SetOrderReferencedDocument(orderId, orderDate, null);
        }
    } // !_ReadOrderSummary()


    private void _ReadSummary(InvoiceDescriptor desc, XmlNode summary)
    {
        var lines = desc.GetTradeLineItems();
        desc.LineTotalAmount = lines.Sum(l => l.LineTotalAmount ?? 0m);
        desc.TaxTotalAmount = _Amount(summary, "Tax");
        desc.GrandTotalAmount = _Amount(summary, "NetAmount");
        desc.TotalPrepaidAmount = _Amount(summary, "DepositAmount");
        desc.DuePayableAmount = _Amount(summary, "DueAmount") ?? (desc.GrandTotalAmount - (desc.TotalPrepaidAmount ?? 0m));

        foreach (XmlNode detail in summary.SelectNodes("Tax/TaxDetail"))
        {
            var (category, percent, taxType, exemptionCode, exemptionReason) = _ReadTaxDetail(detail);
            var tax = desc.AddApplicableTradeTax(_Amount(detail, "TaxableAmount") ?? 0m, percent, _Amount(detail, "TaxAmount") ?? 0m, taxType, category);
            tax.ExemptionReasonCode = exemptionCode;
            tax.ExemptionReason = exemptionReason;
        }

        foreach (XmlNode modification in summary.SelectNodes("InvoiceHeaderModifications/Modification"))
        {
            var m = _ReadModification(modification);
            var (category, percent, taxType, _, _) = _ReadTaxDetail(modification.SelectSingleNode("Tax/TaxDetail"));
            if (m.Charge)
            {
                desc.AddTradeCharge(m.Basis, _Currency, m.Amount, m.Percent, m.Reason, taxType, category, percent, m.Code.StringToNullableEnum<ChargeReasonCodes>());
            }
            else
            {
                desc.AddTradeAllowance(m.Basis, _Currency, m.Amount, m.Percent, m.Reason, taxType, category, percent, m.Code.StringToNullableEnum<AllowanceReasonCodes>());
            }
        }

        // discount, shipping and special handling of the summary; shipping and special handling only if the net amount contains them
        var discount = Math.Abs(_Amount(summary, "InvoiceDetailDiscount") ?? 0m);
        var shipping = _Amount(summary, "ShippingAmount") ?? 0m;
        var handling = _Amount(summary, "SpecialHandlingAmount") ?? 0m;
        var withoutExtras = desc.LineTotalAmount.Value + desc.GetTradeCharges().Sum(c => c.ActualAmount) - desc.GetTradeAllowances().Sum(a => a.ActualAmount)
            - discount + (desc.TaxTotalAmount ?? 0m);
        var extrasIncluded = !desc.GrandTotalAmount.HasValue || (Math.Abs(withoutExtras + shipping + handling - desc.GrandTotalAmount.Value) <= 0.01m);
        if (discount > 0m)
        {
            desc.AddTradeAllowance(null, _Currency, discount, _Number(_Attribute(summary.SelectSingleNode("InvoiceDetailDiscount"), "percentageRate")), "Discount",
                TaxTypes.VAT, TaxCategoryCodes.S, 0m);
        }
        if (extrasIncluded && (shipping != 0m))
        {
            desc.AddTradeCharge(null, _Currency, shipping, null, "Shipping", TaxTypes.VAT, TaxCategoryCodes.S, 0m, ChargeReasonCodes.FreightService);
        }
        if (extrasIncluded && (handling != 0m))
        {
            desc.AddTradeCharge(null, _Currency, handling, null, _Text(summary, "SpecialHandlingAmount/Description") ?? "Special handling", TaxTypes.VAT, TaxCategoryCodes.S, 0m);
        }

        // what the amount due differs from the total and the deposit is rounding
        if (desc.GrandTotalAmount.HasValue && desc.DuePayableAmount.HasValue)
        {
            var rounding = desc.DuePayableAmount.Value - desc.GrandTotalAmount.Value + (desc.TotalPrepaidAmount ?? 0m);
            desc.RoundingAmount = rounding == 0m ? null : rounding;
        }

        var charges = desc.GetTradeCharges();
        var allowances = desc.GetTradeAllowances();
        desc.ChargeTotalAmount = _Amount(summary, "TotalCharges") ?? (charges.Count > 0 ? charges.Sum(c => c.ActualAmount) : null);
        desc.AllowanceTotalAmount = _Amount(summary, "TotalAllowances") ?? (allowances.Count > 0 ? allowances.Sum(a => a.ActualAmount) : null);
        desc.TaxBasisAmount = _Amount(summary, "TotalAmountWithoutTax") ?? (desc.GrandTotalAmount - (desc.TaxTotalAmount ?? 0m));

        // without any breakdown, one rate follows from the total tax
        if ((desc.Taxes.Count == 0) && (lines.Count > 0) && !_HasTaxDetail && (desc.TaxTotalAmount is > 0m) && (desc.TaxBasisAmount is > 0m))
        {
            var rate = Math.Round(desc.TaxTotalAmount.Value / desc.TaxBasisAmount.Value * 100m, 2, MidpointRounding.AwayFromZero);
            foreach (var line in lines)
            {
                line.TaxPercent = rate;
            }
            desc.AddApplicableTradeTax(desc.TaxBasisAmount.Value, rate, desc.TaxTotalAmount.Value, TaxTypes.VAT, TaxCategoryCodes.S);
        }

        // without a breakdown in the summary, the taxes of the lines are added up
        if ((desc.Taxes.Count == 0) && (lines.Count > 0))
        {
            foreach (var group in lines.GroupBy(l => (l.TaxType, l.TaxCategoryCode, l.TaxPercent)))
            {
                var basis = group.Sum(l => l.LineTotalAmount ?? 0m);
                desc.AddApplicableTradeTax(basis, group.Key.TaxPercent, Math.Round(basis * group.Key.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero),
                    group.Key.TaxType ?? TaxTypes.VAT, group.Key.TaxCategoryCode ?? TaxCategoryCodes.S);
            }
        }
    } // !_ReadSummary()


    private sealed class _Modification
    {
        public bool Charge;
        public decimal Amount;
        public decimal? Basis;
        public decimal? Percent;
        public string Reason;
        public string Code;
    }


    private _Modification _ReadModification(XmlNode modification)
    {
        var cost = modification.SelectSingleNode("AdditionalCost");
        var detail = modification.SelectSingleNode("ModificationDetail");
        return new _Modification
        {
            Charge = cost != null,
            Amount = cost != null
                ? _Sign * (_Number(_Text(cost, "Money")) ?? 0m)
                : _Sign * (_Number(_Text(modification, "AdditionalDeduction/DeductionAmount/Money")) ?? 0m),
            Percent = _Number(_Attribute(modification.SelectSingleNode("AdditionalDeduction/DeductionPercent|AdditionalCost/Percentage"), "percent")),
            Basis = _Number(_Text(modification, "OriginalPrice/Money")) is { } basis ? _Sign * basis : null,
            Reason = _Text(detail, "Description") ?? _Attribute(detail, "name"),
            Code = _Attribute(detail, "code")
        };
    } // !_ReadModification()


    /// <summary>
    /// The tax category of a tax detail: zero rated, exempt with the VATEX code of the category, else standard
    /// </summary>
    private (TaxCategoryCodes Category, decimal Percent, TaxTypes Type, TaxExemptionReasonCodes? ExemptionCode, string ExemptionReason) _ReadTaxDetail(XmlNode detail)
    {
        if (detail == null)
        {
            return (TaxCategoryCodes.S, 0m, TaxTypes.VAT, null, null);
        }
        _HasTaxDetail = true;
        var percent = _Number(_Attribute(detail, "percentageRate")) ?? 0m;
        var typeName = _Attribute(detail, "category") ?? "vat";
        var type = typeName.Equals("vat", StringComparison.OrdinalIgnoreCase) ? TaxTypes.VAT : typeName.ToUpperInvariant().StringToNullableEnum<TaxTypes>() ?? TaxTypes.VAT;
        var code = _Attribute(detail.SelectSingleNode("TaxExemption"), "exemptCode");
        var category = _Attribute(detail, "exemptDetail") switch
        {
            "zeroRated" => TaxCategoryCodes.Z,
            "exempt" => code switch
            {
                "VATEX-EU-AE" => TaxCategoryCodes.AE,
                "VATEX-EU-IC" => TaxCategoryCodes.K,
                "VATEX-EU-G" => TaxCategoryCodes.G,
                "VATEX-EU-O" => TaxCategoryCodes.O,
                _ => TaxCategoryCodes.E
            },
            _ => TaxCategoryCodes.S
        };
        return (category, percent, type, code.StringToNullableEnum<TaxExemptionReasonCodes>(), _Text(detail, "TaxExemption/ExemptReason"));
    } // !_ReadTaxDetail()


    private decimal? _Amount(XmlNode node, string element)
    {
        var value = _Number(_Text(node, element + "/Money"));
        return value.HasValue ? _Sign * value.Value : null;
    } // !_Amount()


    private static string _Text(XmlNode node, string xpath)
    {
        var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    } // !_Text()


    private static string _Attribute(XmlNode node, string name)
    {
        var value = node?.Attributes?[name]?.Value?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    } // !_Attribute()


    private static decimal? _Number(string value) => decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;


    /// <summary>
    /// A date and time with time zone; the date and time are kept as they are written
    /// </summary>
    private static DateTime? _DateTime(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var withZone))
        {
            return withZone.DateTime;
        }
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    } // !_DateTime()
} // !InvoiceDescriptorCxmlReader
