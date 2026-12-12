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
/// Writes the cXML InvoiceDetailRequest (cXML 1.2.069): invoices and line-level credit and debit memos
/// </summary>
internal class InvoiceDescriptorCxmlWriter : IInvoiceDescriptorWriter
{
    internal const string Version = "1.2.069";
#pragma warning disable S1075, S5332 // the system identifier of the DTD, as cXML prescribes it
    internal const string DtdUrl = "http://xml.cxml.org/schemas/cXML/" + Version + "/InvoiceDetail.dtd";
#pragma warning restore S1075, S5332

    /// <summary>
    /// The document types written and the purpose of the invoice
    /// </summary>
    private static readonly Dictionary<InvoiceType, string> _Purposes = new()
    {
        [InvoiceType.Invoice] = "standard",
        [InvoiceType.PartialInvoice] = "standard",
        [InvoiceType.SelfBilledInvoice] = "standard",
        [InvoiceType.CreditNote] = "lineLevelCreditMemo",
        [InvoiceType.DebitNote] = "lineLevelDebitMemo"
    };

    private XmlWriter _Writer;
    private InvoiceDescriptor _Descriptor;
    private CxmlSettings _Settings;
    private string _Currency;
    private decimal _Sign;


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Cxml)
        {
            throw new UnsupportedException($"The cXML writer only writes format {ZUGFeRDFormats.Cxml}");
        }

        var error = _Check(descriptor);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        _Descriptor = descriptor;
        _Settings = options?.Cxml ?? new CxmlSettings();
        _Currency = descriptor.Currency.EnumToString();
        _Sign = descriptor.Type == InvoiceType.CreditNote ? -1m : 1m;
        var d = descriptor;
        var timestamp = _Settings.Timestamp ?? DateTimeOffset.Now;

        var streamPosition = stream.Position;
        var xmlSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, xmlSettings))
        {
            _Writer.WriteStartDocument();
            _Writer.WriteDocType("cXML", null, DtdUrl, null);
            _Writer.WriteStartElement("cXML");
            _Writer.WriteAttributeString("payloadID", string.IsNullOrWhiteSpace(_Settings.PayloadId) ? _PayloadId(d, timestamp) : _Settings.PayloadId);
            _Writer.WriteAttributeString("timestamp", timestamp.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
            _Writer.WriteAttributeString("version", Version);
            _Writer.WriteAttributeString("xml", "lang", null, _Language);

            _WriteHeader();

            _Writer.WriteStartElement("Request");
            _Writer.WriteAttributeString("deploymentMode", _Settings.Test ? "test" : "production");
            _Writer.WriteStartElement("InvoiceDetailRequest");
            _WriteRequestHeader(timestamp.Offset);

            var number = 0;
            foreach (var order in d.GetTradeLineItems().GroupBy(_OrderId))
            {
                _Writer.WriteStartElement("InvoiceDetailOrder");
                _Writer.WriteStartElement("InvoiceDetailOrderInfo");
                _Writer.WriteStartElement("OrderIDInfo");
                _Writer.WriteAttributeString("orderID", order.Key);
                var orderDate = order.Select(l => l.BuyerOrderReferencedDocument?.IssueDateTime).FirstOrDefault(v => v.HasValue)
                    ?? (order.Key == d.OrderNo ? d.OrderDate : null);
                if (orderDate.HasValue)
                {
                    _Writer.WriteAttributeString("orderDate", _DateTime(orderDate.Value, timestamp.Offset));
                }
                _Writer.WriteEndElement(); // !OrderIDInfo
                if (!string.IsNullOrWhiteSpace(d.SellerOrderReferencedDocument?.ID))
                {
                    _Writer.WriteStartElement("SupplierOrderInfo");
                    _Writer.WriteAttributeString("orderID", d.SellerOrderReferencedDocument.ID);
                    if (d.SellerOrderReferencedDocument.IssueDateTime.HasValue)
                    {
                        _Writer.WriteAttributeString("orderDate", _DateTime(d.SellerOrderReferencedDocument.IssueDateTime.Value, timestamp.Offset));
                    }
                    _Writer.WriteEndElement(); // !SupplierOrderInfo
                }
                _Writer.WriteEndElement(); // !InvoiceDetailOrderInfo

                foreach (var line in order)
                {
                    _WriteItem(line, ++number);
                }
                _Writer.WriteEndElement(); // !InvoiceDetailOrder
            }

            _WriteSummary();
            _Writer.WriteEndElement(); // !InvoiceDetailRequest
            _Writer.WriteEndElement(); // !Request
            _Writer.WriteEndElement(); // !cXML
            _Writer.WriteEndDocument();
            _Writer.Flush();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    private string _Language => string.IsNullOrWhiteSpace(_Settings.Language) ? "en-US" : _Settings.Language;


    private void _WriteHeader()
    {
        var d = _Descriptor;
        var from = _Identity(_Settings.FromIdentity, _Settings.FromDomain, d.Seller, d.SellerTaxRegistration);
        var to = _Identity(_Settings.ToIdentity, _Settings.ToDomain, d.Buyer, d.BuyerTaxRegistration);
        (string Identity, string Domain) sender = string.IsNullOrWhiteSpace(_Settings.SenderIdentity)
            ? from
            : (_Settings.SenderIdentity, string.IsNullOrWhiteSpace(_Settings.SenderDomain) ? from.Domain : _Settings.SenderDomain);

        _Writer.WriteStartElement("Header");
        _Writer.WriteStartElement("From");
        _WriteCredential(from.Domain, from.Identity, null);
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("To");
        _WriteCredential(to.Domain, to.Identity, null);
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("Sender");
        _WriteCredential(sender.Domain, sender.Identity, _Settings.SharedSecret);
        _Writer.WriteElementString("UserAgent", string.IsNullOrWhiteSpace(_Settings.UserAgent) ? "OpenEInvoice" : _Settings.UserAgent);
        _Writer.WriteEndElement(); // !Sender
        _Writer.WriteEndElement(); // !Header
    } // !_WriteHeader()


    private void _WriteCredential(string domain, string identity, string secret)
    {
        _Writer.WriteStartElement("Credential");
        _Writer.WriteAttributeString("domain", domain);
        _Writer.WriteElementString("Identity", identity);
        if (!string.IsNullOrEmpty(secret))
        {
            _Writer.WriteElementString("SharedSecret", secret);
        }
        _Writer.WriteEndElement();
    } // !_WriteCredential()


    private void _WriteRequestHeader(TimeSpan offset)
    {
        var d = _Descriptor;
        _Writer.WriteStartElement("InvoiceDetailRequestHeader");
        _Writer.WriteAttributeString("invoiceID", d.InvoiceNo);
        _Writer.WriteAttributeString("purpose", _Purposes[d.Type]);
        _Writer.WriteAttributeString("operation", "new");
        var date = d.InvoiceDate.Value.Date;
        if (TimeSpan.TryParse(d.InvoiceIssueTime, CultureInfo.InvariantCulture, out var time) && (time < TimeSpan.FromDays(1)))
        {
            date = date.Add(time);
        }
        _Writer.WriteAttributeString("invoiceDate", _DateTime(date, offset));
        _Writer.WriteAttributeString("invoiceOrigin", d.Type == InvoiceType.SelfBilledInvoice ? "buyer" : "supplier");
        if (d.Type == InvoiceType.SelfBilledInvoice)
        {
            _Writer.WriteAttributeString("isERS", "yes");
        }

        _Writer.WriteStartElement("InvoiceDetailHeaderIndicator");
        _Writer.WriteEndElement();
        _Writer.WriteStartElement("InvoiceDetailLineIndicator");
        _Writer.WriteAttributeString("isTaxInLine", "yes");
        _Writer.WriteEndElement();

        // the partners
        _WritePartner("from", d.Seller, d.SellerContact, d.SellerTaxRegistration, d.Seller?.SpecifiedLegalOrganization?.ID?.ID);
        var accounts = d.GetCreditorFinancialAccounts().Where(a => !string.IsNullOrWhiteSpace(a.IBAN) || !string.IsNullOrWhiteSpace(a.ID)).ToList();
        if ((accounts.Count > 0) || (d.Payee != null))
        {
            _WritePartner("remitTo", d.Payee ?? d.Seller, null, [], null, accounts.FirstOrDefault());
        }
        if (d.Invoicee != null)
        {
            _WritePartner("soldTo", d.Buyer, d.BuyerContact, d.BuyerTaxRegistration, d.Buyer?.SpecifiedLegalOrganization?.ID?.ID);
            _WritePartner("billTo", d.Invoicee, null, [], null);
        }
        else
        {
            _WritePartner("billTo", d.Buyer, d.BuyerContact, d.BuyerTaxRegistration, d.Buyer?.SpecifiedLegalOrganization?.ID?.ID);
        }

        var preceding = d.GetInvoiceReferencedDocuments().FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.ID));
        if (preceding != null)
        {
            _Writer.WriteStartElement("InvoiceIDInfo");
            _Writer.WriteAttributeString("invoiceID", preceding.ID);
            if (preceding.IssueDateTime.HasValue)
            {
                _Writer.WriteAttributeString("invoiceDate", _DateTime(preceding.IssueDateTime.Value, offset));
            }
            _Writer.WriteEndElement();
        }

        if (d.ShipTo != null)
        {
            _Writer.WriteStartElement("InvoiceDetailShipping");
            if (d.ActualDeliveryDate.HasValue)
            {
                _Writer.WriteAttributeString("shippingDate", _DateTime(d.ActualDeliveryDate.Value, offset));
            }
            _WriteContact("shipFrom", d.ShipFrom ?? d.Seller, null);
            _WriteContact("shipTo", d.ShipTo, d.ShipToContact);
            _Writer.WriteEndElement(); // !InvoiceDetailShipping
        }

        foreach (var terms in d.GetTradePaymentTerms())
        {
            var days = _Days(terms, d);
            if (!days.HasValue)
            {
                continue;
            }
            _Writer.WriteStartElement("PaymentTerm");
            _Writer.WriteAttributeString("payInNumberOfDays", days.Value.ToString(CultureInfo.InvariantCulture));
            if (terms.Percentage.HasValue)
            {
                _Writer.WriteStartElement("Discount");
                _Writer.WriteStartElement("DiscountPercent");
                _Writer.WriteAttributeString("percent", _Number(terms.Percentage.Value));
                _Writer.WriteEndElement();
                _Writer.WriteEndElement();
            }
            if (!string.IsNullOrWhiteSpace(terms.Description))
            {
                _Writer.WriteStartElement("Extrinsic");
                _Writer.WriteAttributeString("name", "description");
                _Writer.WriteString(terms.Description.Trim());
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !PaymentTerm
        }

        if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue)
        {
            _Writer.WriteStartElement("Period");
            _Writer.WriteAttributeString("startDate", _DateTime(d.BillingPeriodStart.Value, offset));
            _Writer.WriteAttributeString("endDate", _DateTime(d.BillingPeriodEnd.Value, offset));
            _Writer.WriteEndElement();
        }

        var comments = d.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Content)).Select(n => n.Content.Trim())
            .Concat(d.GetTradePaymentTerms().Where(t => !string.IsNullOrWhiteSpace(t.Description) && !_Days(t, d).HasValue).Select(t => t.Description.Trim()))
            .ToList();
        if (comments.Count > 0)
        {
            _Writer.WriteStartElement("Comments");
            _Writer.WriteAttributeString("xml", "lang", null, _Language);
            _Writer.WriteString(string.Join("\n", comments));
            _Writer.WriteEndElement();
        }

        if (!string.IsNullOrWhiteSpace(d.PaymentReference))
        {
            _WriteIdReference("creditorRefID", d.PaymentReference);
        }
        if (!string.IsNullOrWhiteSpace(d.ContractReferencedDocument?.ID))
        {
            _WriteIdReference("contractID", d.ContractReferencedDocument.ID);
        }
        if (!string.IsNullOrWhiteSpace(d.ReferenceOrderNo))
        {
            _WriteIdReference("buyerReference", d.ReferenceOrderNo);
        }
        _Writer.WriteEndElement(); // !InvoiceDetailRequestHeader
    } // !_WriteRequestHeader()


    private void _WritePartner(string role, Party party, Contact contact, IEnumerable<TaxRegistration> registrations, string legalId, BankAccount account = null)
    {
        if (party == null)
        {
            return;
        }
        _Writer.WriteStartElement("InvoicePartner");
        _WriteContact(role, party, contact);
        foreach (var registration in registrations.Where(r => !string.IsNullOrWhiteSpace(r.No)))
        {
            _WriteIdReference(registration.SchemeID == TaxRegistrationSchemeID.VA ? "vatID" : "supplierTaxID", registration.No);
        }
        if (!string.IsNullOrWhiteSpace(legalId))
        {
            _WriteIdReference("companyRegistrationNumber", legalId);
        }
        if (!string.IsNullOrWhiteSpace(contact?.Name))
        {
            _WriteIdReference("contactPerson", contact.Name);
        }
        if (account != null)
        {
            if (!string.IsNullOrWhiteSpace(account.IBAN))
            {
                _WriteIdReference("ibanID", account.IBAN);
            }
            else
            {
                _WriteIdReference("bankAccountID", account.ID);
            }
            if (!string.IsNullOrWhiteSpace(account.BIC))
            {
                _WriteIdReference("swiftID", account.BIC);
            }
            if (!string.IsNullOrWhiteSpace(account.Name))
            {
                _WriteIdReference("accountName", account.Name);
            }
        }
        _Writer.WriteEndElement(); // !InvoicePartner
    } // !_WritePartner()


    private void _WriteContact(string role, Party party, Contact contact)
    {
        _Writer.WriteStartElement("Contact");
        _Writer.WriteAttributeString("role", role);
        if ((party.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            _Writer.WriteAttributeString("addressID", party.GlobalID.ID);
            _Writer.WriteAttributeString("addressIDDomain", "ILN");
        }
        else if (!string.IsNullOrWhiteSpace(party.ID?.ID))
        {
            _Writer.WriteAttributeString("addressID", party.ID.ID);
            _Writer.WriteAttributeString("addressIDDomain", role is "from" or "remitTo" or "shipFrom" ? "supplierID" : "buyerAccountID");
        }
        _Writer.WriteStartElement("Name");
        _Writer.WriteAttributeString("xml", "lang", null, _Language);
        _Writer.WriteString(party.Name ?? string.Empty);
        _Writer.WriteEndElement();

        if (party.Country.HasValue && !string.IsNullOrWhiteSpace(party.City))
        {
            _Writer.WriteStartElement("PostalAddress");
            var streets = new[] { party.Street, party.Street2, party.AddressLine3 }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (streets.Count == 0)
            {
                streets.Add(string.Empty);
            }
            foreach (var street in streets)
            {
                _Writer.WriteElementString("Street", street);
            }
            _Writer.WriteElementString("City", party.City);
            if (!string.IsNullOrWhiteSpace(party.CountrySubdivisionName))
            {
                _Writer.WriteElementString("State", party.CountrySubdivisionName);
            }
            if (!string.IsNullOrWhiteSpace(party.Postcode))
            {
                _Writer.WriteElementString("PostalCode", party.Postcode);
            }
            _Writer.WriteStartElement("Country");
            _Writer.WriteAttributeString("isoCountryCode", party.Country.Value.EnumToString());
            _Writer.WriteString(party.Country.Value.EnumToString());
            _Writer.WriteEndElement();
            _Writer.WriteEndElement(); // !PostalAddress
        }

        if (!string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            _Writer.WriteStartElement("Email");
            _Writer.WriteAttributeString("name", "default");
            _Writer.WriteString(contact.EmailAddress);
            _Writer.WriteEndElement();
        }
        _WriteTelephone("Phone", contact?.PhoneNo, party.Country);
        _WriteTelephone("Fax", contact?.FaxNo, party.Country);
        _Writer.WriteEndElement(); // !Contact
    } // !_WriteContact()


    /// <summary>
    /// A telephone number; the number is written as it is given, without splitting it into country and area code
    /// </summary>
    private void _WriteTelephone(string element, string number, CountryCodes? country)
    {
        if (string.IsNullOrWhiteSpace(number) || !country.HasValue)
        {
            return;
        }
        _Writer.WriteStartElement(element);
        _Writer.WriteAttributeString("name", "work");
        _Writer.WriteStartElement("TelephoneNumber");
        _Writer.WriteStartElement("CountryCode");
        _Writer.WriteAttributeString("isoCountryCode", country.Value.EnumToString());
        _Writer.WriteEndElement();
        _Writer.WriteElementString("AreaOrCityCode", string.Empty);
        _Writer.WriteElementString("Number", number.Trim());
        _Writer.WriteEndElement(); // !TelephoneNumber
        _Writer.WriteEndElement();
    } // !_WriteTelephone()


    private void _WriteIdReference(string domain, string identifier)
    {
        _Writer.WriteStartElement("IdReference");
        _Writer.WriteAttributeString("identifier", identifier.Trim());
        _Writer.WriteAttributeString("domain", domain);
        _Writer.WriteEndElement();
    } // !_WriteIdReference()


    private void _WriteItem(TradeLineItem line, int number)
    {
        var lineId = line.AssociatedDocument?.LineID?.Trim() ?? string.Empty;
        var invoiceLineNumber = (lineId.Length is > 0 and <= 9) && lineId.All(char.IsDigit) ? lineId : number.ToString(CultureInfo.InvariantCulture);
        var orderLine = line.BuyerOrderReferencedDocument?.LineID?.Trim() ?? string.Empty;
        var orderLineNumber = (orderLine.Length is > 0 and <= 9) && orderLine.All(char.IsDigit) ? orderLine : invoiceLineNumber;
        var unit = (line.UnitCode ?? QuantityCodes.C62).EnumToString();

        _Writer.WriteStartElement("InvoiceDetailItem");
        _Writer.WriteAttributeString("invoiceLineNumber", invoiceLineNumber);
        _Writer.WriteAttributeString("quantity", _Number(_Sign * line.BilledQuantity));

        _Writer.WriteElementString("UnitOfMeasure", unit);
        _Writer.WriteStartElement("UnitPrice");
        _WriteMoney(line.NetUnitPrice, false);
        _Writer.WriteEndElement();
        if (line.NetQuantity is > 0m and not 1m)
        {
            _Writer.WriteStartElement("PriceBasisQuantity");
            _Writer.WriteAttributeString("quantity", _Number(line.NetQuantity.Value));
            _Writer.WriteAttributeString("conversionFactor", "1");
            _Writer.WriteElementString("UnitOfMeasure", unit);
            _Writer.WriteEndElement();
        }

        _Writer.WriteStartElement("InvoiceDetailItemReference");
        _Writer.WriteAttributeString("lineNumber", orderLineNumber);
        if (!string.IsNullOrWhiteSpace(line.SellerAssignedID) || !string.IsNullOrWhiteSpace(line.BuyerAssignedID))
        {
            _Writer.WriteStartElement("ItemID");
            _Writer.WriteElementString("SupplierPartID", line.SellerAssignedID ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(line.BuyerAssignedID))
            {
                _Writer.WriteElementString("BuyerPartID", line.BuyerAssignedID);
            }
            _Writer.WriteEndElement(); // !ItemID
        }
        _Writer.WriteStartElement("Description");
        _Writer.WriteAttributeString("xml", "lang", null, _Language);
        if (string.IsNullOrWhiteSpace(line.Description))
        {
            _Writer.WriteString(line.Name ?? string.Empty);
        }
        else
        {
            _Writer.WriteString(line.Description);
            _Writer.WriteElementString("ShortName", line.Name ?? string.Empty);
        }
        _Writer.WriteEndElement(); // !Description
        if ((line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN) && !string.IsNullOrWhiteSpace(line.GlobalID.ID))
        {
            _Writer.WriteStartElement("InvoiceDetailItemReferenceIndustry");
            _Writer.WriteStartElement("InvoiceDetailItemReferenceRetail");
            _Writer.WriteElementString("EANID", line.GlobalID.ID);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !InvoiceDetailItemReference

        var subtotal = _Round(line.NetUnitPrice * line.BilledQuantity / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m));
        var total = line.LineTotalAmount ?? subtotal;
        _WriteAmount("SubtotalAmount", subtotal);
        var category = line.TaxCategoryCode ?? TaxCategoryCodes.S;
        var percent = _HasNoRate(category) ? 0m : line.TaxPercent;
        _WriteTax(_Round(total * percent / 100m), total, percent, category, line.TaxType, line.TaxExemptionReasonCode, line.TaxExemptionReason);

        var allowances = line.GetSpecifiedTradeAllowances();
        var charges = line.GetSpecifiedTradeCharges();
        if ((allowances.Count > 0) || (charges.Count > 0))
        {
            _Writer.WriteStartElement("InvoiceItemModifications");
            foreach (var allowanceCharge in allowances.Cast<AbstractTradeAllowanceCharge>().Concat(charges))
            {
                _WriteModification(allowanceCharge, false);
            }
            _Writer.WriteEndElement();
            if (charges.Count > 0)
            {
                _WriteAmount("TotalCharges", charges.Sum(c => c.ActualAmount));
            }
            if (allowances.Count > 0)
            {
                _WriteAmount("TotalAllowances", allowances.Sum(a => a.ActualAmount));
            }
        }
        if (total != subtotal)
        {
            _WriteAmount("TotalAmountWithoutTax", total);
        }

        var notes = line.AssociatedDocument?.Notes?.Where(n => !string.IsNullOrWhiteSpace(n.Content)).Select(n => n.Content.Trim()).ToList() ?? [];
        if (notes.Count > 0)
        {
            _Writer.WriteStartElement("Comments");
            _Writer.WriteAttributeString("xml", "lang", null, _Language);
            _Writer.WriteString(string.Join("\n", notes));
            _Writer.WriteEndElement();
        }
        _Writer.WriteEndElement(); // !InvoiceDetailItem
    } // !_WriteItem()


    private void _WriteModification(AbstractTradeAllowanceCharge allowanceCharge, bool document)
    {
        string code = allowanceCharge switch
        {
            TradeAllowance allowance => allowance.ReasonCode?.EnumToString(),
            TradeCharge charge => charge.ReasonCode?.EnumToString(),
            _ => null
        };

        _Writer.WriteStartElement("Modification");
        if (allowanceCharge.BasisAmount.HasValue)
        {
            _Writer.WriteStartElement("OriginalPrice");
            _WriteMoney(allowanceCharge.BasisAmount.Value, true);
            _Writer.WriteEndElement();
        }
        if (allowanceCharge.ChargeIndicator)
        {
            _Writer.WriteStartElement("AdditionalCost");
            _WriteMoney(allowanceCharge.ActualAmount, true);
            _Writer.WriteEndElement();
        }
        else
        {
            _Writer.WriteStartElement("AdditionalDeduction");
            _Writer.WriteStartElement("DeductionAmount");
            _WriteMoney(allowanceCharge.ActualAmount, true);
            _Writer.WriteEndElement();
            _Writer.WriteEndElement();
        }
        if (document && (allowanceCharge.Tax != null))
        {
            var category = allowanceCharge.Tax.CategoryCode ?? TaxCategoryCodes.S;
            var percent = _HasNoRate(category) ? 0m : allowanceCharge.Tax.Percent;
            _WriteTax(_Round(allowanceCharge.ActualAmount * percent / 100m), allowanceCharge.ActualAmount, percent, category, allowanceCharge.Tax.TypeCode, null, null);
        }
        _Writer.WriteStartElement("ModificationDetail");
        _Writer.WriteAttributeString("name", string.IsNullOrWhiteSpace(allowanceCharge.Reason) ? (allowanceCharge.ChargeIndicator ? "Charge" : "Allowance") : allowanceCharge.Reason);
        if (code != null)
        {
            _Writer.WriteAttributeString("code", code);
        }
        _Writer.WriteEndElement(); // !ModificationDetail
        _Writer.WriteEndElement(); // !Modification
    } // !_WriteModification()


    /// <summary>
    /// The tax with one tax detail; categories without a rate as zero rated or exempt, with the VATEX code of the category
    /// </summary>
    private void _WriteTax(decimal amount, decimal basis, decimal percent, TaxCategoryCodes category, TaxTypes? type, TaxExemptionReasonCodes? exemptionCode, string exemptionReason)
    {
        var typeName = (type ?? TaxTypes.VAT).EnumToString();
        _Writer.WriteStartElement("Tax");
        _WriteMoney(amount, true);
        _Writer.WriteStartElement("Description");
        _Writer.WriteAttributeString("xml", "lang", null, _Language);
        _Writer.WriteString($"{_Number(percent)}% {typeName}");
        _Writer.WriteEndElement();
        _WriteTaxDetail(amount, basis, percent, category, type, exemptionCode, exemptionReason);
        _Writer.WriteEndElement(); // !Tax
    } // !_WriteTax()


    private void _WriteTaxDetail(decimal amount, decimal basis, decimal percent, TaxCategoryCodes category, TaxTypes? type, TaxExemptionReasonCodes? exemptionCode, string exemptionReason)
    {
        _Writer.WriteStartElement("TaxDetail");
        _Writer.WriteAttributeString("purpose", "tax");
        _Writer.WriteAttributeString("category", (type ?? TaxTypes.VAT) == TaxTypes.VAT ? "vat" : (type ?? TaxTypes.VAT).EnumToString().ToLowerInvariant());
        _Writer.WriteAttributeString("percentageRate", _Number(percent));
        var code = exemptionCode?.EnumToString() ?? category switch
        {
            TaxCategoryCodes.AE => "VATEX-EU-AE",
            TaxCategoryCodes.K => "VATEX-EU-IC",
            TaxCategoryCodes.G => "VATEX-EU-G",
            TaxCategoryCodes.O => "VATEX-EU-O",
            _ => null
        };
        if (category == TaxCategoryCodes.Z)
        {
            _Writer.WriteAttributeString("exemptDetail", "zeroRated");
        }
        else if ((category == TaxCategoryCodes.E) || (code != null))
        {
            _Writer.WriteAttributeString("exemptDetail", "exempt");
        }
        _WriteAmount("TaxableAmount", basis);
        _WriteAmount("TaxAmount", amount);
        if (code != null)
        {
            _Writer.WriteStartElement("TaxExemption");
            _Writer.WriteAttributeString("exemptCode", code);
            if (!string.IsNullOrWhiteSpace(exemptionReason))
            {
                _Writer.WriteStartElement("ExemptReason");
                _Writer.WriteAttributeString("xml", "lang", null, _Language);
                _Writer.WriteString(exemptionReason);
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !TaxExemption
        }
        _Writer.WriteEndElement(); // !TaxDetail
    } // !_WriteTaxDetail()


    private void _WriteSummary()
    {
        var d = _Descriptor;
        var lines = d.GetTradeLineItems();
        _Writer.WriteStartElement("InvoiceDetailSummary");
        _WriteAmount("SubtotalAmount", lines.Sum(l => _Round(l.NetUnitPrice * l.BilledQuantity / (l.NetQuantity is > 0m ? l.NetQuantity.Value : 1m))));

        _Writer.WriteStartElement("Tax");
        _WriteMoney(d.TaxTotalAmount ?? d.Taxes.Sum(t => t.TaxAmount), true);
        _Writer.WriteStartElement("Description");
        _Writer.WriteAttributeString("xml", "lang", null, _Language);
        _Writer.WriteString("Total tax");
        _Writer.WriteEndElement();
        foreach (var tax in d.Taxes)
        {
            var category = tax.CategoryCode ?? TaxCategoryCodes.S;
            _WriteTaxDetail(tax.TaxAmount, tax.BasisAmount, _HasNoRate(category) ? 0m : tax.Percent, category, tax.TypeCode, tax.ExemptionReasonCode, tax.ExemptionReason);
        }
        _Writer.WriteEndElement(); // !Tax

        var allowances = d.GetTradeAllowances();
        var charges = d.GetTradeCharges();
        if ((allowances.Count > 0) || (charges.Count > 0))
        {
            _Writer.WriteStartElement("InvoiceHeaderModifications");
            foreach (var allowanceCharge in allowances.Cast<AbstractTradeAllowanceCharge>().Concat(charges))
            {
                _WriteModification(allowanceCharge, true);
            }
            _Writer.WriteEndElement();
        }
        if (d.ChargeTotalAmount is > 0m)
        {
            _WriteAmount("TotalCharges", d.ChargeTotalAmount.Value);
        }
        if (d.AllowanceTotalAmount is > 0m)
        {
            _WriteAmount("TotalAllowances", d.AllowanceTotalAmount.Value);
        }
        if (d.TaxBasisAmount.HasValue)
        {
            _WriteAmount("TotalAmountWithoutTax", d.TaxBasisAmount.Value);
        }
        _WriteAmount("NetAmount", d.GrandTotalAmount.Value);
        if (d.TotalPrepaidAmount is > 0m)
        {
            _WriteAmount("DepositAmount", d.TotalPrepaidAmount.Value);
        }
        _WriteAmount("DueAmount", d.DuePayableAmount.Value);
        _Writer.WriteEndElement(); // !InvoiceDetailSummary
    } // !_WriteSummary()


    /// <summary>
    /// An amount in an element with Money; credit memos carry negative amounts
    /// </summary>
    private void _WriteAmount(string element, decimal value)
    {
        _Writer.WriteStartElement(element);
        _WriteMoney(value, true);
        _Writer.WriteEndElement();
    } // !_WriteAmount()


    private void _WriteMoney(decimal value, bool amount)
    {
        _Writer.WriteStartElement("Money");
        _Writer.WriteAttributeString("currency", _Currency);
        _Writer.WriteString(amount ? _Round(_Sign * value).ToString("0.00", CultureInfo.InvariantCulture) : _Number(value));
        _Writer.WriteEndElement();
    } // !_WriteMoney()


    private string _OrderId(TradeLineItem line) =>
        string.IsNullOrWhiteSpace(line.BuyerOrderReferencedDocument?.ID) ? _Descriptor.OrderNo : line.BuyerOrderReferencedDocument.ID;


    /// <summary>
    /// The days to pay: as given, else from the due date
    /// </summary>
    private static int? _Days(PaymentTerms terms, InvoiceDescriptor d) =>
        terms.DueDays ?? (terms.DueDate.HasValue ? Math.Max(0, (terms.DueDate.Value.Date - d.InvoiceDate.Value.Date).Days) : null);


    private static bool _HasNoRate(TaxCategoryCodes category) => category is TaxCategoryCodes.E or TaxCategoryCodes.Z or TaxCategoryCodes.AE
        or TaxCategoryCodes.K or TaxCategoryCodes.G or TaxCategoryCodes.O;


    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Number(decimal value) => value.ToString("0.############", CultureInfo.InvariantCulture);
    private static string _DateTime(DateTime value, TimeSpan offset) => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), offset)
        .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);


    private static string _PayloadId(InvoiceDescriptor d, DateTimeOffset timestamp)
    {
        var number = new string(d.InvoiceNo.Where(char.IsLetterOrDigit).ToArray());
        return $"{timestamp:yyyyMMddHHmmss}.{number}.{Guid.NewGuid():N}@openeinvoice";
    } // !_PayloadId()


    /// <summary>
    /// The identity of a party in the header: as set, else the GLN, else the VAT identifier, else the name
    /// </summary>
    private static (string Identity, string Domain) _Identity(string identity, string domain, Party party, IEnumerable<TaxRegistration> registrations)
    {
        if (!string.IsNullOrWhiteSpace(identity))
        {
            return (identity.Trim(), string.IsNullOrWhiteSpace(domain) ? "NetworkId" : domain.Trim());
        }
        if ((party?.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.GLN) && !string.IsNullOrWhiteSpace(party.GlobalID.ID))
        {
            return (party.GlobalID.ID.Trim(), "GLN");
        }
        var vat = registrations?.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.No))?.No;
        return vat != null ? (vat.Trim(), "VATID") : ((party?.Name ?? "unknown").Trim(), "Name");
    } // !_Identity()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor);
        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new MissingDataException(error);
        }
        return false;
    } // !Validate()


    private static string _Check(InvoiceDescriptor d)
    {
        if (!_Purposes.ContainsKey(d.Type))
        {
            return $"The cXML writer supports invoices, partial and self-billed invoices, credit and debit notes, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "The invoice needs its number and its date.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "Seller and buyer need their names.";
        }
        var lines = d.GetTradeLineItems();
        if (lines.Count == 0)
        {
            return "The invoice needs at least one line.";
        }
        if (lines.Any(l => string.IsNullOrWhiteSpace(l.BuyerOrderReferencedDocument?.ID)) && string.IsNullOrWhiteSpace(d.OrderNo))
        {
            return "A cXML invoice refers to the purchase order of the buyer: set OrderNo or the order reference of every line.";
        }
        if (!d.GrandTotalAmount.HasValue || !d.DuePayableAmount.HasValue)
        {
            return "The invoice needs its totals (GrandTotalAmount, DuePayableAmount).";
        }
        return null;
    } // !_Check()
} // !InvoiceDescriptorCxmlWriter
