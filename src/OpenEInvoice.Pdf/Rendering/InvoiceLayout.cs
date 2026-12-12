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
using System.Text.RegularExpressions;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf.Rendering;

/// <summary>
/// Lays out an invoice on A4 pages: letterhead, address window (DIN 5008), invoice details, lines, totals, tax
/// notes and payment information, with a footer on every page.
/// </summary>
internal sealed class InvoiceLayout
{
    private static readonly Lazy<TrueTypeFont> _RegularFont = new(() => new TrueTypeFont(_LoadFont("Lato-Regular.ttf")));
    private static readonly Lazy<TrueTypeFont> _BoldFont = new(() => new TrueTypeFont(_LoadFont("Lato-Bold.ttf")));

    /// <summary>Leitweg-ID of German public buyers: coarse address, optional fine address, check digits</summary>
    private static readonly Regex _LeitwegId = new(@"^\d{2,12}(-[A-Za-z0-9]{1,30})?-\d{2}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>XRechnung cash discount line, e.g. #SKONTO#TAGE=14#PROZENT=2.00#</summary>
    private static readonly Regex _CashDiscount = new(@"^#SKONTO#TAGE=(\d+)#PROZENT=(\d+(?:\.\d+)?)#(?:BASISBETRAG=(-?\d+(?:\.\d+)?)#)?$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private static readonly PdfColor _Text = PdfColor.Gray(0.1);
    private static readonly PdfColor _Muted = PdfColor.Gray(0.42);
    private static readonly PdfColor _Rule = PdfColor.Gray(0.78);
    private static readonly PdfColor _HeaderFill = PdfColor.Gray(0.93);

    private static readonly double _Left = _Mm(20);
    private static readonly double _Right = _Mm(195);
    private static readonly double _InfoLabel = _Mm(122);
    private static readonly double _InfoValue = _Mm(158);
    private static readonly double _FooterTop = _Mm(274);

    // table columns, from the left edge of the description to the right edges of the number columns
    private static readonly double _ColDescription = _Left + _Mm(10);
    private static readonly double _ColAmountRight = _Right;
    private static readonly double _ColTaxRight = _ColAmountRight - _Mm(25);
    private static readonly double _ColPriceRight = _ColTaxRight - _Mm(13);
    private static readonly double _ColQuantityRight = _ColPriceRight - _Mm(24);
    private static readonly double _ColDescriptionWidth = _ColQuantityRight - _Mm(26) - _ColDescription;

    private readonly InvoiceDescriptor _invoice;
    private readonly CultureInfo _culture;
    private readonly InvoiceLabels _labels;
    private readonly PdfDocumentBuilder _doc;
    private readonly PdfImageResource _logo;
    private readonly string _currency;

    private InvoiceLayout(InvoiceDescriptor invoice, InvoiceRenderOptions options)
    {
        _invoice = invoice;
        _culture = options.Culture ?? CultureInfo.GetCultureInfo("de-DE");
        _labels = InvoiceLabels.For(_culture);
        _logo = options.Logo is { Length: > 0 } ? PdfImageResource.FromBytes(options.Logo) : null;
        _currency = invoice.Currency == CurrencyCodes.EUR ? "€" : invoice.Currency.ToString();
        _doc = new PdfDocumentBuilder(
            new PdfFontResource(_RegularFont.Value, "F1"),
            new PdfFontResource(_BoldFont.Value, "F2"),
            _Mm(22),
            _Mm(268));
    }


    internal static byte[] Render(InvoiceDescriptor invoice, InvoiceRenderOptions options)
    {
        var layout = new InvoiceLayout(invoice, options ?? new InvoiceRenderOptions());
        layout._DrawLetterhead();
        layout._DrawAddressAndDetails();
        layout._DrawTitleAndNotes();
        layout._DrawLines();
        layout._DrawTotals();
        layout._DrawTaxNotes();
        layout._DrawPaymentInformation();
        layout._DrawFooters();
        return layout._Write();
    } // !Render()


    private string _Title => _labels.Title(_invoice.Type);

    private PdfFontResource Regular => _doc.Regular;

    private PdfFontResource Bold => _doc.Bold;


    private void _DrawLetterhead()
    {
        var page = _doc.Page;
        if (_logo != null)
        {
            // fit into 60 x 22 mm, right aligned
            var scale = Math.Min(_Mm(60) / _logo.Width, _Mm(22) / _logo.Height);
            var width = _logo.Width * scale;
            var height = _logo.Height * scale;
            page.Image(_logo, "Im1", _Right - width, _Mm(12), width, height);
        }

        var seller = _invoice.Seller;
        if (seller == null)
        {
            return;
        }

        var nameWidth = _logo != null ? _Mm(110) : _Right - _Left;
        var baseline = _Mm(19);
        foreach (var line in PdfDocumentBuilder.Wrap(Bold, 13, seller.Name, nameWidth).Take(2))
        {
            page.Text(Bold, 13, _Left, baseline, line, _Text);
            baseline += 15;
        }

        var address = _Join(" · ", seller.Street, seller.AddressLine3, _Join(" ", seller.Postcode, seller.City), _ForeignCountry(seller));
        page.Text(Regular, 8, _Left, baseline - 3, address, _Muted);
    } // !_DrawLetterhead()


    private void _DrawAddressAndDetails()
    {
        var page = _doc.Page;

        // return address line of the window envelope
        var seller = _invoice.Seller;
        var returnAddress = seller == null ? string.Empty : _Join(" · ", seller.Name, seller.Street, _Join(" ", seller.Postcode, seller.City));
        var returnLine = PdfDocumentBuilder.Wrap(Regular, 6.5, returnAddress, _Mm(85)).FirstOrDefault();
        if (!string.IsNullOrEmpty(returnLine))
        {
            page.Text(Regular, 6.5, _Left, _Mm(49), returnLine, _Muted);
            page.Line(_Left, _Mm(50), _Left + Regular.Measure(returnLine, 6.5), _Mm(50), 0.3, _Muted);
        }

        var buyer = _invoice.Buyer;
        var addressBottom = _Mm(56);
        if (buyer != null)
        {
            var contact = _invoice.BuyerContact;
            var lines = new[]
            {
                buyer.Name,
                buyer.ContactName ?? contact?.Name,
                contact?.OrgUnit,
                buyer.Street,
                buyer.AddressLine3,
                _Join(" ", buyer.Postcode, buyer.City),
                _ForeignCountry(buyer)
            };

            foreach (var line in lines.Where(l => !string.IsNullOrWhiteSpace(l)).SelectMany(l => PdfDocumentBuilder.Wrap(Regular, 10, l, _Mm(85))))
            {
                page.Text(Regular, 10, _Left, addressBottom, line, _Text);
                addressBottom += 12.5;
            }
        }

        // invoice details on the right
        var baseline = _Mm(49);
        foreach (var (label, value) in _Details())
        {
            var valueLines = PdfDocumentBuilder.Wrap(Regular, 8.5, value, _Right - _InfoValue);
            if (valueLines.Count == 0)
            {
                continue;
            }

            page.Text(Regular, 8, _InfoLabel, baseline, label, _Muted);
            foreach (var line in valueLines)
            {
                page.Text(Regular, 8.5, _InfoValue, baseline, line, _Text);
                baseline += 11;
            }
        }

        _doc.Y = Math.Max(_Mm(100), Math.Max(addressBottom, baseline) + _Mm(8));
    } // !_DrawAddressAndDetails()


    private IEnumerable<(string Label, string Value)> _Details()
    {
        yield return (_labels.InvoiceNo, _invoice.InvoiceNo);
        yield return (_labels.InvoiceDate, _Date(_invoice.InvoiceDate));

        if (_invoice.ActualDeliveryDate.HasValue)
        {
            yield return (_labels.DeliveryDate, _Date(_invoice.ActualDeliveryDate));
        }

        if (_invoice.BillingPeriodStart.HasValue || _invoice.BillingPeriodEnd.HasValue)
        {
            yield return (_labels.BillingPeriod, _Period(_invoice.BillingPeriodStart, _invoice.BillingPeriodEnd));
        }

        var dueDate = _invoice.GetTradePaymentTerms().Select(t => t.DueDate).FirstOrDefault(d => d.HasValue);
        yield return (_labels.DueDate, _Date(dueDate));

        yield return (_labels.CustomerNo, _invoice.Buyer?.ID?.ID);
        yield return (_labels.BuyerVatId, _invoice.GetBuyerTaxRegistration().FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No);

        var buyerReference = _invoice.ReferenceOrderNo;
        if (!string.IsNullOrWhiteSpace(buyerReference))
        {
            // Leitweg-ID of German public buyers: coarse address, optional fine address, check digits
            var isLeitwegId = _LeitwegId.IsMatch(buyerReference.Trim());
            yield return (isLeitwegId ? _labels.LeitwegId : _labels.BuyerReference, buyerReference);
        }

        yield return (_labels.OrderNo, _WithDate(_invoice.OrderNo, _invoice.OrderDate));
        yield return (_labels.SellerOrderNo, _invoice.SellerOrderReferencedDocument?.ID);
        yield return (_labels.ContractNo, _WithDate(_invoice.ContractReferencedDocument?.ID, _invoice.ContractReferencedDocument?.IssueDateTime));
        yield return (_labels.Project, _Join(" ", _invoice.SpecifiedProcuringProject?.ID, _invoice.SpecifiedProcuringProject?.Name));
        yield return (_labels.DeliveryNote, _WithDate(_invoice.DeliveryNoteReferencedDocument?.ID, _invoice.DeliveryNoteReferencedDocument?.IssueDateTime));

        foreach (var preceding in _invoice.GetInvoiceReferencedDocuments())
        {
            yield return (_labels.PrecedingInvoice, _WithDate(preceding.ID, preceding.IssueDateTime));
        }

        var contact = _invoice.SellerContact;
        if (contact != null)
        {
            yield return (_labels.Contact, contact.Name ?? contact.OrgUnit);
            yield return (_labels.Phone, contact.PhoneNo);
            yield return (_labels.Email, contact.EmailAddress);
        }
    } // !_Details()


    private void _DrawTitleAndNotes()
    {
        _doc.Page.Text(Bold, 15, _Left, _doc.Y, _Title, _Text);
        _doc.Y += _Mm(8);

        var shipTo = _invoice.ShipTo;
        if (shipTo != null && !string.IsNullOrWhiteSpace(shipTo.Name + shipTo.Street + shipTo.City))
        {
            _Paragraph(_labels.DeliveryAddress + ": " + _Join(", ", shipTo.Name, shipTo.ContactName, shipTo.Street, shipTo.AddressLine3, _Join(" ", shipTo.Postcode, shipTo.City), _ForeignCountry(shipTo)), 8.5, _Text);
            _doc.Y += _Mm(2);
        }

        foreach (var note in _invoice.GetNotes().Where(n => !string.IsNullOrWhiteSpace(n.Content)))
        {
            _Paragraph(note.Content, 9, _Text);
            _doc.Y += _Mm(2);
        }

        _doc.Y += _Mm(2);
    } // !_DrawTitleAndNotes()


    private void _DrawLines()
    {
        var lines = _invoice.GetTradeLineItems();
        if (lines.Count == 0)
        {
            return;
        }

        _doc.EnsureSpace(_Mm(20));
        _DrawTableHeader();
        _doc.OnNewPage = () =>
        {
            _DrawContinuationHeader();
            _DrawTableHeader();
        };

        var position = 0;
        foreach (var line in lines)
        {
            position++;
            // the line id of the invoice if it fits the column, else the running number
            var lineId = line.AssociatedDocument?.LineID;
            _DrawLine(line, !string.IsNullOrWhiteSpace(lineId) && Regular.Measure(lineId, 8.5) <= _Mm(8) ? lineId : position.ToString(_culture));
        }

        _doc.OnNewPage = _DrawContinuationHeader;
        _doc.Y += _Mm(3);
    } // !_DrawLines()


    private void _DrawTableHeader()
    {
        var page = _doc.Page;
        var top = _doc.Y;
        page.FillRectangle(_Left, top, _Right - _Left, _Mm(7), _HeaderFill);
        var baseline = top + _Mm(4.7);
        page.Text(Bold, 8, _Left + _Mm(1.5), baseline, _labels.Position, _Text);
        page.Text(Bold, 8, _ColDescription, baseline, _labels.Description, _Text);
        page.Text(Bold, 8, _ColQuantityRight, baseline, _labels.Quantity, _Text, PdfTextAlign.Right);
        page.Text(Bold, 8, _ColPriceRight, baseline, _labels.UnitPrice, _Text, PdfTextAlign.Right);
        page.Text(Bold, 8, _ColTaxRight, baseline, _labels.TaxRate, _Text, PdfTextAlign.Right);
        page.Text(Bold, 8, _ColAmountRight - _Mm(1.5), baseline, _labels.Amount, _Text, PdfTextAlign.Right);
        _doc.Y = top + _Mm(7);
    } // !_DrawTableHeader()


    private void _DrawContinuationHeader()
    {
        _doc.Page.Text(Regular, 8, _Left, _Mm(15), _Join(" ", _Title, _invoice.InvoiceNo), _Muted);
    }


    private void _DrawLine(TradeLineItem line, string position)
    {
        // the description column: name, description, details, line allowances and charges, line notes
        var text = new List<(PdfFontResource Font, double Size, PdfColor Color, string Text)>();
        foreach (var name in PdfDocumentBuilder.Wrap(Bold, 8.5, line.Name, _ColDescriptionWidth))
        {
            text.Add((Bold, 8.5, _Text, name));
        }

        foreach (var description in PdfDocumentBuilder.Wrap(Regular, 8, line.Description, _ColDescriptionWidth))
        {
            text.Add((Regular, 8, _Muted, description));
        }

        var details = _Join(" · ",
            _Labeled(_labels.ArticleNo, line.SellerAssignedID),
            _Labeled(_labels.BuyerArticleNo, line.BuyerAssignedID),
            _Labeled(line.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN ? _labels.Gtin : line.GlobalID?.SchemeID?.ToString(), line.GlobalID?.ID),
            line.BillingPeriodStart.HasValue || line.BillingPeriodEnd.HasValue ? _Labeled(_labels.BillingPeriod, _Period(line.BillingPeriodStart, line.BillingPeriodEnd)) : null,
            _Labeled(_labels.DeliveryDate, _Date(line.ActualDeliveryDate)),
            _Labeled(_labels.OrderNo, line.BuyerOrderReferencedDocument?.ID));
        foreach (var detail in PdfDocumentBuilder.Wrap(Regular, 7.5, details, _ColDescriptionWidth))
        {
            text.Add((Regular, 7.5, _Muted, detail));
        }

        foreach (var allowanceCharge in line.GetTradeAllowanceCharges())
        {
            var label = _AllowanceChargeLabel(allowanceCharge) + ": " + _Money(allowanceCharge.ChargeIndicator ? allowanceCharge.ActualAmount : -allowanceCharge.ActualAmount);
            foreach (var wrapped in PdfDocumentBuilder.Wrap(Regular, 7.5, label, _ColDescriptionWidth))
            {
                text.Add((Regular, 7.5, _Muted, wrapped));
            }
        }

        foreach (var note in line.AssociatedDocument?.Notes ?? [])
        {
            foreach (var wrapped in PdfDocumentBuilder.Wrap(Regular, 7.5, note.Content, _ColDescriptionWidth))
            {
                text.Add((Regular, 7.5, _Muted, wrapped));
            }
        }

        if (text.Count == 0)
        {
            text.Add((Regular, 8.5, _Text, string.Empty));
        }

        var isComment = line.BilledQuantity == 0 && line.NetUnitPrice == 0 && (line.LineTotalAmount ?? 0) == 0;
        var lineHeight = text.Sum(t => t.Size * 1.3) + _Mm(3);

        // keep a line together unless it is longer than a page
        _doc.EnsureSpace(Math.Min(lineHeight, _doc.Bottom - _Mm(40)));

        var baseline = _doc.Y + _Mm(4.3);
        var page = _doc.Page;
        page.Text(Regular, 8.5, _Left + _Mm(1.5), baseline, position, _Text);
        if (!isComment)
        {
            var quantity = _Join(" ", line.BilledQuantity.ToString("#,##0.####", _culture), _labels.Unit(line.UnitCode));
            var price = line.NetUnitPrice.ToString("#,##0.00##", _culture);
            if (line.NetQuantity.HasValue && line.NetQuantity.Value != 1 && line.NetQuantity.Value != 0)
            {
                price += " / " + line.NetQuantity.Value.ToString("#,##0.####", _culture);
            }

            var amount = line.LineTotalAmount ?? Math.Round(line.BilledQuantity * line.NetUnitPrice / (line.NetQuantity is > 0 ? line.NetQuantity.Value : 1), 2);
            page.Text(Regular, 8.5, _ColQuantityRight, baseline, quantity, _Text, PdfTextAlign.Right);
            page.Text(Regular, 8.5, _ColPriceRight, baseline, price, _Text, PdfTextAlign.Right);
            page.Text(Regular, 8.5, _ColTaxRight, baseline, _Percent(line.TaxPercent), _Text, PdfTextAlign.Right);
            page.Text(Regular, 8.5, _ColAmountRight - _Mm(1.5), baseline, amount.ToString("N2", _culture), _Text, PdfTextAlign.Right);
        }

        foreach (var (font, size, color, value) in text)
        {
            if (baseline > _doc.Bottom)
            {
                _doc.NewPage();
                page = _doc.Page;
                baseline = _doc.Y + _Mm(4.3);
            }

            page.Text(font, size, _ColDescription, baseline, value, color);
            baseline += size * 1.3;
        }

        _doc.Y = baseline - _Mm(4.3) + _Mm(3.5);
        page.Line(_Left, _doc.Y, _Right, _doc.Y, 0.4, _Rule);
    } // !_DrawLine()


    private void _DrawTotals()
    {
        var rows = new List<(string Label, decimal Amount, bool Strong)>();
        var lineTotal = _invoice.LineTotalAmount ?? _invoice.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0);
        rows.Add((_labels.LineTotal, lineTotal, false));

        foreach (var allowanceCharge in _invoice.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(_invoice.GetTradeCharges()))
        {
            var amount = allowanceCharge.ChargeIndicator ? allowanceCharge.ActualAmount : -allowanceCharge.ActualAmount;
            rows.Add((_AllowanceChargeLabel(allowanceCharge) + _TaxSuffix(allowanceCharge.Tax), amount, false));
        }

        foreach (var serviceCharge in _invoice.GetLogisticsServiceCharges())
        {
            rows.Add((_labels.Charge + " " + serviceCharge.Description + _TaxSuffix(serviceCharge.Tax), serviceCharge.Amount, false));
        }

        var taxes = _invoice.GetApplicableTradeTaxes();
        var netTotal = _invoice.TaxBasisAmount ?? taxes.Sum(t => t.BasisAmount);
        if (rows.Count > 1 || netTotal != lineTotal)
        {
            rows.Add((_labels.NetTotal, netTotal, true));
        }

        foreach (var tax in taxes)
        {
            var taxName = tax.TypeCode == null || tax.TypeCode == TaxTypes.VAT ? _labels.Vat : tax.TypeCode.ToString();
            rows.Add(($"{taxName} {_Percent(tax.Percent)} {_labels.On} {_Money(tax.BasisAmount)}", tax.TaxAmount, false));
        }

        var grandTotal = _invoice.GrandTotalAmount ?? (netTotal + (_invoice.TaxTotalAmount ?? taxes.Sum(t => t.TaxAmount)));
        rows.Add((_labels.GrandTotal, grandTotal, true));

        var prepaid = _invoice.TotalPrepaidAmount ?? 0;
        var rounding = _invoice.RoundingAmount ?? 0;
        if (prepaid != 0)
        {
            rows.Add((_labels.Prepaid, -prepaid, false));
        }

        if (rounding != 0)
        {
            rows.Add((_labels.Rounding, rounding, false));
        }

        var duePayable = _invoice.DuePayableAmount ?? (grandTotal - prepaid + rounding);
        var showDue = prepaid != 0 || rounding != 0 || duePayable != grandTotal;

        _doc.EnsureSpace((rows.Count * _Mm(5)) + (showDue ? _Mm(10) : 0) + _Mm(4));
        var page = _doc.Page;
        var labelX = _Mm(105);
        var labelWidth = _Right - _Mm(32) - labelX;
        var baseline = _doc.Y + _Mm(4);
        foreach (var (label, amount, strong) in rows)
        {
            var font = strong ? Bold : Regular;
            if (strong)
            {
                page.Line(labelX, baseline - _Mm(3.6), _Right, baseline - _Mm(3.6), 0.5, _Rule);
            }

            var lines = PdfDocumentBuilder.Wrap(font, 8.5, label, labelWidth);
            page.Text(font, 8.5, _Right, baseline, _Money(amount), _Text, PdfTextAlign.Right);
            foreach (var line in lines)
            {
                page.Text(font, 8.5, labelX, baseline, line, strong ? _Text : _Muted);
                baseline += _Mm(4);
            }

            baseline += _Mm(1);
        }

        if (showDue)
        {
            baseline += _Mm(1.5);
            page.FillRectangle(labelX, baseline - _Mm(5), _Right - labelX, _Mm(7.5), _HeaderFill);
            page.Text(Bold, 10, labelX + _Mm(1.5), baseline, _labels.DuePayable, _Text);
            page.Text(Bold, 10, _Right - _Mm(1.5), baseline, _Money(duePayable), _Text, PdfTextAlign.Right);
            baseline += _Mm(5);
        }

        _doc.Y = baseline;
    } // !_DrawTotals()


    private void _DrawTaxNotes()
    {
        var reasons = new List<string>();
        foreach (var tax in _invoice.GetApplicableTradeTaxes())
        {
            var reason = tax.ExemptionReason;
            if (string.IsNullOrWhiteSpace(reason) && tax.CategoryCode.HasValue)
            {
                _labels.ExemptionReasons.TryGetValue(tax.CategoryCode.Value, out reason);
            }

            if (string.IsNullOrWhiteSpace(reason) && tax.ExemptionReasonCode.HasValue)
            {
                reason = tax.ExemptionReasonCode.Value.ToString().Replace('_', '-');
            }

            if (!string.IsNullOrWhiteSpace(reason) && !reasons.Contains(reason))
            {
                reasons.Add(reason);
            }
        }

        if (reasons.Count == 0)
        {
            return;
        }

        _doc.Y += _Mm(3);
        foreach (var reason in reasons)
        {
            _Paragraph(_labels.TaxNote + ": " + reason, 8.5, _Text);
            _doc.Y += _Mm(1);
        }
    } // !_DrawTaxNotes()


    private void _DrawPaymentInformation()
    {
        var rows = new List<(string Label, string Value)>();

        foreach (var terms in _invoice.GetTradePaymentTerms())
        {
            foreach (var text in _PaymentTermsTexts(terms))
            {
                rows.Add((_labels.PaymentTerms, text));
            }
        }

        var means = _invoice.PaymentMeans;
        if (means?.TypeCode != null)
        {
            _labels.PaymentMeansNames.TryGetValue(means.TypeCode.Value, out var meansName);
            meansName ??= means.TypeCode.Value.ToString();
            var information = string.Equals(means.Information?.Trim(), meansName, StringComparison.OrdinalIgnoreCase) ? null : means.Information;
            rows.Add((_labels.PaymentMeans, _Join(" – ", meansName, information)));
        }
        else if (!string.IsNullOrWhiteSpace(means?.Information))
        {
            rows.Add((_labels.PaymentMeans, means.Information));
        }

        if (_invoice.Payee != null && !string.IsNullOrWhiteSpace(_invoice.Payee.Name))
        {
            rows.Add((_labels.Payee, _invoice.Payee.Name));
        }

        var isDirectDebit = means?.TypeCode is PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit
            || !string.IsNullOrWhiteSpace(means?.SEPAMandateReference);
        if (!isDirectDebit)
        {
            foreach (var account in _invoice.GetCreditorFinancialAccounts())
            {
                rows.Add((_labels.BankAccount, _BankAccount(account)));
            }

            rows.Add((_labels.PaymentReference, _invoice.PaymentReference));
        }
        else
        {
            var debitor = _invoice.GetDebitorFinancialAccounts().FirstOrDefault();
            rows.Add((_labels.PaymentMeans, _Join(": ", _labels.DirectDebitText, debitor == null ? null : _Iban(debitor.IBAN))));
            rows.Add((_labels.MandateReference, means?.SEPAMandateReference));
            rows.Add((_labels.CreditorId, means?.SEPACreditorIdentifier));
        }

        var card = means?.FinancialCard;
        if (card != null && !string.IsNullOrWhiteSpace(card.Id))
        {
            rows.Add((_labels.Card, _Join(", ", card.Id, card.CardholderName)));
        }

        rows = rows.Where(r => !string.IsNullOrWhiteSpace(r.Value)).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        _doc.Y += _Mm(5);
        _doc.EnsureSpace(_Mm(20));
        _doc.Page.Text(Bold, 10, _Left, _doc.Y + _Mm(3), _labels.PaymentInformation, _Text);
        _doc.Y += _Mm(7);

        var valueX = _Left + _Mm(38);
        foreach (var (label, value) in rows)
        {
            var lines = PdfDocumentBuilder.Wrap(Regular, 8.5, value, _Right - valueX);
            _doc.EnsureSpace(lines.Count * _Mm(4));
            var baseline = _doc.Y + _Mm(3);
            _doc.Page.Text(Regular, 8, _Left, baseline, label, _Muted);
            foreach (var line in lines)
            {
                _doc.Page.Text(Regular, 8.5, valueX, baseline, line, _Text);
                baseline += _Mm(4);
            }

            _doc.Y = baseline - _Mm(3) + _Mm(1);
        }
    } // !_DrawPaymentInformation()


    /// <summary>Payment terms as sentences; XRechnung cash discount lines (#SKONTO#TAGE=14#PROZENT=2.00#) are spelled out</summary>
    private IEnumerable<string> _PaymentTermsTexts(PaymentTerms terms)
    {
        var hasText = false;
        foreach (var line in (terms.Description ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            var match = _CashDiscount.Match(line.Trim());
            if (match.Success)
            {
                var percent = decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                var basis = match.Groups[3].Success ? decimal.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : (_invoice.DuePayableAmount ?? _invoice.GrandTotalAmount ?? 0);
                hasText = true;
                yield return string.Format(_culture, _labels.CashDiscountText, _Percent(percent).TrimEnd(' ', '%'), _Money(Math.Round(basis * percent / 100, 2)), match.Groups[1].Value);
            }
            else if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("#", StringComparison.Ordinal))
            {
                hasText = true;
                yield return line.Trim();
            }
        }

        // a description usually states the cash discount already
        if (!hasText && terms.PaymentTermsType == PaymentTermsType.Skonto && terms.Percentage.HasValue)
        {
            var discount = terms.ActualAmount ?? Math.Round((terms.BaseAmount ?? _invoice.DuePayableAmount ?? 0) * terms.Percentage.Value / 100, 2);
            var percent = _Percent(terms.Percentage.Value).TrimEnd(' ', '%');
            if (terms.DueDays.HasValue)
            {
                yield return string.Format(_culture, _labels.CashDiscountText, percent, _Money(discount), terms.DueDays.Value);
            }
            else if (terms.MaturityDate.HasValue)
            {
                yield return string.Format(_culture, _labels.CashDiscountUntilText, percent, _Money(discount), _Date(terms.MaturityDate));
            }
        }
        else if (!hasText && terms.DueDate.HasValue)
        {
            yield return string.Format(_culture, _labels.PayableUntil, _Date(terms.DueDate));
        }
    } // !_PaymentTermsTexts()


    private void _DrawFooters()
    {
        var seller = _invoice.Seller;
        var contact = _invoice.SellerContact;
        var registrations = _invoice.GetSellerTaxRegistration();
        var legal = seller?.SpecifiedLegalOrganization;
        var account = _invoice.GetCreditorFinancialAccounts().FirstOrDefault();

        var columns = new List<string[]>
        {
            new[] { seller?.Name, seller?.Street, seller?.AddressLine3, _Join(" ", seller?.Postcode, seller?.City), _ForeignCountry(seller) },
            new[]
            {
                contact?.Name,
                _Labeled(_labels.Phone, contact?.PhoneNo),
                _Labeled(_labels.Email, contact?.EmailAddress)
            },
            new[]
            {
                _Labeled(_labels.VatId, registrations.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.VA)?.No),
                _Labeled(_labels.TaxNo, registrations.FirstOrDefault(r => r.SchemeID == TaxRegistrationSchemeID.FC)?.No),
                _Labeled(_labels.Register, _Join(" ", legal?.ID?.ID, legal?.RegistrationAuthority)),
                legal?.TradingBusinessName
            },
            new[] { account?.BankName, _Labeled("IBAN", _Iban(account?.IBAN)), _Labeled("BIC", account?.BIC) }
        }
        .Select(c => c.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray())
        .Where(c => c.Length > 0)
        .ToList();

        var columnWidth = (_Right - _Left) / 4;
        for (var number = 1; number <= _doc.Pages.Count; number++)
        {
            var page = _doc.Pages[number - 1];
            page.Line(_Left, _FooterTop, _Right, _FooterTop, 0.4, _Rule);
            for (var c = 0; c < columns.Count; c++)
            {
                var baseline = _FooterTop + _Mm(4);
                foreach (var line in columns[c].SelectMany(l => PdfDocumentBuilder.Wrap(Regular, 6.5, l, columnWidth - _Mm(3))).Take(5))
                {
                    page.Text(Regular, 6.5, _Left + (c * columnWidth), baseline, line, _Muted);
                    baseline += 8.5;
                }
            }

            page.Text(Regular, 7, _Right, _Mm(290), string.Format(_culture, _labels.Page, number, _doc.Pages.Count), _Muted, PdfTextAlign.Right);
        }
    } // !_DrawFooters()


    private byte[] _Write()
    {
        var now = DateTimeOffset.Now;
        var version = typeof(InvoiceLayout).Assembly.GetName().Version;
        var info = new PdfDictionary
        {
            ["Title"] = PdfString.FromText(_Join(" ", _Title, _invoice.InvoiceNo)),
            ["Author"] = PdfString.FromText(_invoice.Seller?.Name ?? string.Empty),
            ["Creator"] = PdfString.FromText(InvoiceDescriptorPdfSaver.CreatorTool),
            ["Producer"] = PdfString.FromText(version == null ? InvoiceDescriptorPdfSaver.CreatorTool : $"{InvoiceDescriptorPdfSaver.CreatorTool} {version.ToString(3)}"),
            ["CreationDate"] = PdfString.FromAscii(InvoiceDescriptorPdfSaver._FormatPdfDateTime(now)),
            ["ModDate"] = PdfString.FromAscii(InvoiceDescriptorPdfSaver._FormatPdfDateTime(now))
        };

        if (string.IsNullOrEmpty(_invoice.Seller?.Name))
        {
            info["Author"] = null;
        }

        return _doc.Write(info, Guid.NewGuid().ToByteArray());
    } // !_Write()


    /// <summary>A wrapped paragraph at the left margin over the full width</summary>
    private void _Paragraph(string text, double size, PdfColor color)
    {
        foreach (var line in PdfDocumentBuilder.Wrap(Regular, size, text, _Right - _Left))
        {
            _doc.EnsureSpace(size * 1.35);
            _doc.Page.Text(Regular, size, _Left, _doc.Y + size, line, color);
            _doc.Y += size * 1.35;
        }
    }


    private string _AllowanceChargeLabel(AbstractTradeAllowanceCharge allowanceCharge)
    {
        var reason = allowanceCharge.Reason;
        if (string.IsNullOrWhiteSpace(reason))
        {
            reason = allowanceCharge is TradeAllowance allowance ? allowance.ReasonCode?.ToString() : (allowanceCharge as TradeCharge)?.ReasonCode?.ToString();
        }

        var label = _Join(" ", allowanceCharge.ChargeIndicator ? _labels.Charge : _labels.Allowance, reason);
        if (allowanceCharge.ChargePercentage.HasValue && allowanceCharge.BasisAmount.HasValue)
        {
            label += $" ({_Percent(allowanceCharge.ChargePercentage.Value)} {_labels.Of} {_Money(allowanceCharge.BasisAmount.Value)})";
        }

        return label;
    }

    private string _TaxSuffix(Tax tax) => tax == null ? string.Empty : $" ({_labels.Vat} {_Percent(tax.Percent)})";

    private string _BankAccount(BankAccount account) => _Join(", ",
        _Labeled("IBAN", _Iban(account.IBAN)),
        _Labeled("BIC", account.BIC),
        string.IsNullOrWhiteSpace(account.IBAN) ? _Join(" ", account.ID, account.Bankleitzahl) : null,
        account.BankName,
        _Labeled(_labels.AccountHolder, account.Name));

    /// <summary>The country code of a party when it differs from the other party's country</summary>
    private string _ForeignCountry(Party party)
    {
        if (party?.Country == null)
        {
            return null;
        }

        var other = ReferenceEquals(party, _invoice.Seller) ? _invoice.Buyer : _invoice.Seller;
        return other?.Country == null || other.Country == party.Country ? null : party.Country.Value.ToString();
    }

    private string _Money(decimal amount) => amount.ToString("N2", _culture) + " " + _currency;

    private string _Percent(decimal percent) => percent.ToString("0.##", _culture) + " %";

    private string _Date(DateTime? date) => date?.ToString("d", _culture);

    private string _Period(DateTime? start, DateTime? end) => _Join(" – ", _Date(start), _Date(end));

    private string _WithDate(string id, DateTime? date) =>
        string.IsNullOrWhiteSpace(id) ? null : date.HasValue ? $"{id} ({_Date(date)})" : id;

    private static string _Labeled(string label, string value) =>
        string.IsNullOrWhiteSpace(value) ? null : string.IsNullOrWhiteSpace(label) ? value : label + " " + value;

    /// <summary>IBAN in groups of four characters</summary>
    private static string _Iban(string iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
        {
            return null;
        }

        var compact = iban.Replace(" ", string.Empty);
        return string.Join(" ", Enumerable.Range(0, (compact.Length + 3) / 4).Select(i => compact.Substring(i * 4, Math.Min(4, compact.Length - (i * 4)))));
    }

    private static string _Join(string separator, params string[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));

    private static double _Mm(double millimeters) => millimeters * 72 / 25.4;

    private static byte[] _LoadFont(string name)
    {
        using var stream = typeof(InvoiceLayout).Assembly.GetManifestResourceStream("OpenEInvoice.Pdf.Resources.Fonts." + name)
            ?? throw new InvalidOperationException($"Embedded font {name} is missing");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
