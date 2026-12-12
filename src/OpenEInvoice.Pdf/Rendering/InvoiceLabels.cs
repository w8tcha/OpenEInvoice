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
using System.Collections.Generic;
using System.Globalization;

namespace OpenEInvoice.Pdf.Rendering;

/// <summary>
/// Texts of the rendered invoice in one language. German for cultures with the language de, English for all others.
/// </summary>
internal sealed class InvoiceLabels
{
    internal static readonly InvoiceLabels German = new()
    {
        InvoiceNo = "Rechnungsnummer",
        InvoiceDate = "Rechnungsdatum",
        DeliveryDate = "Liefer-/Leistungsdatum",
        BillingPeriod = "Leistungszeitraum",
        DueDate = "Fällig am",
        CustomerNo = "Kundennummer",
        BuyerReference = "Käuferreferenz",
        LeitwegId = "Leitweg-ID",
        OrderNo = "Bestellnummer",
        SellerOrderNo = "Auftragsnummer",
        ContractNo = "Vertragsnummer",
        Project = "Projekt",
        DeliveryNote = "Lieferschein",
        PrecedingInvoice = "Bezug auf Rechnung",
        Contact = "Ansprechpartner",
        BuyerVatId = "USt-IdNr. Kunde",
        DeliveryAddress = "Lieferanschrift",
        Payee = "Zahlungsempfänger",
        Position = "Pos.",
        Description = "Bezeichnung",
        Quantity = "Menge",
        UnitPrice = "Einzelpreis",
        TaxRate = "USt.",
        Amount = "Gesamt",
        ArticleNo = "Art.-Nr.",
        BuyerArticleNo = "Ihre Art.-Nr.",
        Gtin = "GTIN",
        LineTotal = "Summe Positionen",
        Allowance = "abzüglich",
        Charge = "zuzüglich",
        Of = "von",
        NetTotal = "Summe netto",
        Vat = "USt.",
        On = "auf",
        GrandTotal = "Gesamtbetrag",
        Prepaid = "Bereits gezahlt",
        Rounding = "Rundung",
        DuePayable = "Zu zahlender Betrag",
        TaxNote = "Hinweis zur Umsatzsteuer",
        PaymentInformation = "Zahlungsinformationen",
        PaymentTerms = "Zahlungsbedingungen",
        PaymentMeans = "Zahlungsart",
        BankAccount = "Bankverbindung",
        AccountHolder = "Kontoinhaber",
        PaymentReference = "Verwendungszweck",
        DirectDebitText = "Der Betrag wird per Lastschrift von folgendem Konto eingezogen",
        MandateReference = "Mandatsreferenz",
        CreditorId = "Gläubiger-ID",
        Card = "Karte",
        CashDiscountText = "{0} % Skonto ({1}) bei Zahlung innerhalb von {2} Tagen",
        CashDiscountUntilText = "{0} % Skonto ({1}) bei Zahlung bis {2}",
        PayableUntil = "Zahlbar bis {0}",
        Phone = "Tel.",
        Email = "E-Mail",
        VatId = "USt-IdNr.",
        TaxNo = "Steuernummer",
        Register = "Register",
        Page = "Seite {0} von {1}",
        Carried = "Übertrag",
        Titles = new Dictionary<InvoiceType, string>
        {
            [InvoiceType.Invoice] = "Rechnung",
            [InvoiceType.CreditNote] = "Rechnungskorrektur",
            [InvoiceType.Correction] = "Rechnungskorrektur",
            [InvoiceType.SelfBilledInvoice] = "Gutschrift",
            [InvoiceType.SelfBilledCreditNote] = "Gutschrift (Korrektur)",
            [InvoiceType.PrepaymentInvoice] = "Anzahlungsrechnung",
            [InvoiceType.PartialInvoice] = "Teilrechnung",
            [InvoiceType.PartialConstructionInvoice] = "Abschlagsrechnung",
            [InvoiceType.PartialFinalConstructionInvoice] = "Teilschlussrechnung",
            [InvoiceType.FinalConstructionInvoice] = "Schlussrechnung",
            [InvoiceType.ProformaInvoice] = "Proformarechnung",
            [InvoiceType.DebitNote] = "Belastungsanzeige",
            [InvoiceType.CommercialInvoiceWithPackingList] = "Handelsrechnung"
        },
        DefaultTitle = "Rechnung",
        PaymentMeansNames = new Dictionary<PaymentMeansTypeCodes, string>
        {
            [PaymentMeansTypeCodes.InCash] = "Barzahlung",
            [PaymentMeansTypeCodes.Cheque] = "Scheck",
            [PaymentMeansTypeCodes.CreditTransferNonSEPA] = "Überweisung",
            [PaymentMeansTypeCodes.DebitTransferNonSEPA] = "Lastschrift",
            [PaymentMeansTypeCodes.PaymentToBankAccount] = "Überweisung",
            [PaymentMeansTypeCodes.BankCard] = "Kartenzahlung",
            [PaymentMeansTypeCodes.DirectDebit] = "Lastschrift",
            [PaymentMeansTypeCodes.CreditCard] = "Kreditkarte",
            [PaymentMeansTypeCodes.DebitCard] = "Debitkarte",
            [PaymentMeansTypeCodes.StandingAgreement] = "Dauerauftrag",
            [PaymentMeansTypeCodes.SEPACreditTransfer] = "SEPA-Überweisung",
            [PaymentMeansTypeCodes.SEPADirectDebit] = "SEPA-Lastschrift",
            [PaymentMeansTypeCodes.OnlinePaymentService] = "Online-Zahlungsdienst",
            [PaymentMeansTypeCodes.ClearingBetweenPartners] = "Verrechnung"
        },
        ExemptionReasons = new Dictionary<TaxCategoryCodes, string>
        {
            [TaxCategoryCodes.AE] = "Steuerschuldnerschaft des Leistungsempfängers",
            [TaxCategoryCodes.K] = "Steuerfreie innergemeinschaftliche Lieferung",
            [TaxCategoryCodes.G] = "Steuerfreie Ausfuhrlieferung",
            [TaxCategoryCodes.E] = "Von der Umsatzsteuer befreit",
            [TaxCategoryCodes.O] = "Nicht im Anwendungsbereich der Umsatzsteuer"
        },
        Units = new Dictionary<string, string>
        {
            ["C62"] = "Stk.", ["H87"] = "Stk.", ["XPP"] = "Stk.", ["NAR"] = "Stk.", ["EA"] = "Stk.",
            ["HUR"] = "Std.", ["MIN"] = "Min.", ["SEC"] = "Sek.", ["DAY"] = "Tag", ["WEE"] = "Woche", ["MON"] = "Monat", ["ANN"] = "Jahr",
            ["LS"] = "pauschal", ["E48"] = "Einh.", ["SET"] = "Satz", ["NPR"] = "Paar", ["P1"] = "%",
            ["XPK"] = "Pck.", ["XPA"] = "Päckchen", ["XBX"] = "Karton", ["XCT"] = "Karton", ["XRO"] = "Rolle", ["XBO"] = "Flasche", ["XSA"] = "Sack",
            ["XPX"] = "Palette", ["XCR"] = "Kiste", ["XTU"] = "Tube", ["XCA"] = "Dose", ["XBG"] = "Beutel", ["XBC"] = "Kasten"
        }
    };

    internal static readonly InvoiceLabels English = new()
    {
        InvoiceNo = "Invoice number",
        InvoiceDate = "Invoice date",
        DeliveryDate = "Delivery date",
        BillingPeriod = "Billing period",
        DueDate = "Due date",
        CustomerNo = "Customer number",
        BuyerReference = "Buyer reference",
        LeitwegId = "Leitweg-ID",
        OrderNo = "Purchase order",
        SellerOrderNo = "Sales order",
        ContractNo = "Contract",
        Project = "Project",
        DeliveryNote = "Delivery note",
        PrecedingInvoice = "Preceding invoice",
        Contact = "Contact",
        BuyerVatId = "Buyer VAT ID",
        DeliveryAddress = "Delivery address",
        Payee = "Payee",
        Position = "No.",
        Description = "Description",
        Quantity = "Quantity",
        UnitPrice = "Unit price",
        TaxRate = "VAT",
        Amount = "Amount",
        ArticleNo = "Item no.",
        BuyerArticleNo = "Your item no.",
        Gtin = "GTIN",
        LineTotal = "Sum of lines",
        Allowance = "less",
        Charge = "plus",
        Of = "of",
        NetTotal = "Total net",
        Vat = "VAT",
        On = "on",
        GrandTotal = "Total",
        Prepaid = "Paid in advance",
        Rounding = "Rounding",
        DuePayable = "Amount due",
        TaxNote = "VAT note",
        PaymentInformation = "Payment information",
        PaymentTerms = "Payment terms",
        PaymentMeans = "Payment method",
        BankAccount = "Bank account",
        AccountHolder = "Account holder",
        PaymentReference = "Payment reference",
        DirectDebitText = "The amount will be collected by direct debit from the following account",
        MandateReference = "Mandate reference",
        CreditorId = "Creditor ID",
        Card = "Card",
        CashDiscountText = "{0} % cash discount ({1}) for payment within {2} days",
        CashDiscountUntilText = "{0} % cash discount ({1}) for payment by {2}",
        PayableUntil = "Payable by {0}",
        Phone = "Phone",
        Email = "Email",
        VatId = "VAT ID",
        TaxNo = "Tax number",
        Register = "Register",
        Page = "Page {0} of {1}",
        Carried = "Carried forward",
        Titles = new Dictionary<InvoiceType, string>
        {
            [InvoiceType.Invoice] = "Invoice",
            [InvoiceType.CreditNote] = "Credit note",
            [InvoiceType.Correction] = "Corrected invoice",
            [InvoiceType.SelfBilledInvoice] = "Self-billed invoice",
            [InvoiceType.SelfBilledCreditNote] = "Self-billed credit note",
            [InvoiceType.PrepaymentInvoice] = "Prepayment invoice",
            [InvoiceType.PartialInvoice] = "Partial invoice",
            [InvoiceType.PartialConstructionInvoice] = "Partial construction invoice",
            [InvoiceType.PartialFinalConstructionInvoice] = "Partial final construction invoice",
            [InvoiceType.FinalConstructionInvoice] = "Final construction invoice",
            [InvoiceType.ProformaInvoice] = "Pro forma invoice",
            [InvoiceType.DebitNote] = "Debit note",
            [InvoiceType.CommercialInvoiceWithPackingList] = "Commercial invoice"
        },
        DefaultTitle = "Invoice",
        PaymentMeansNames = new Dictionary<PaymentMeansTypeCodes, string>
        {
            [PaymentMeansTypeCodes.InCash] = "Cash",
            [PaymentMeansTypeCodes.Cheque] = "Cheque",
            [PaymentMeansTypeCodes.CreditTransferNonSEPA] = "Credit transfer",
            [PaymentMeansTypeCodes.DebitTransferNonSEPA] = "Debit transfer",
            [PaymentMeansTypeCodes.PaymentToBankAccount] = "Bank transfer",
            [PaymentMeansTypeCodes.BankCard] = "Card payment",
            [PaymentMeansTypeCodes.DirectDebit] = "Direct debit",
            [PaymentMeansTypeCodes.CreditCard] = "Credit card",
            [PaymentMeansTypeCodes.DebitCard] = "Debit card",
            [PaymentMeansTypeCodes.StandingAgreement] = "Standing order",
            [PaymentMeansTypeCodes.SEPACreditTransfer] = "SEPA credit transfer",
            [PaymentMeansTypeCodes.SEPADirectDebit] = "SEPA direct debit",
            [PaymentMeansTypeCodes.OnlinePaymentService] = "Online payment service",
            [PaymentMeansTypeCodes.ClearingBetweenPartners] = "Clearing between partners"
        },
        ExemptionReasons = new Dictionary<TaxCategoryCodes, string>
        {
            [TaxCategoryCodes.AE] = "Reverse charge",
            [TaxCategoryCodes.K] = "Intra-Community supply, exempt from VAT",
            [TaxCategoryCodes.G] = "Export outside the EU, exempt from VAT",
            [TaxCategoryCodes.E] = "Exempt from VAT",
            [TaxCategoryCodes.O] = "Not subject to VAT"
        },
        Units = new Dictionary<string, string>
        {
            ["C62"] = "pcs", ["H87"] = "pcs", ["XPP"] = "pcs", ["NAR"] = "pcs", ["EA"] = "pcs",
            ["HUR"] = "h", ["MIN"] = "min", ["SEC"] = "s", ["DAY"] = "days", ["WEE"] = "weeks", ["MON"] = "months", ["ANN"] = "years",
            ["LS"] = "lump sum", ["E48"] = "units", ["SET"] = "sets", ["NPR"] = "pairs", ["P1"] = "%",
            ["XPK"] = "packs", ["XPA"] = "packets", ["XBX"] = "boxes", ["XCT"] = "cartons", ["XRO"] = "rolls", ["XBO"] = "bottles", ["XSA"] = "bags",
            ["XPX"] = "pallets", ["XCR"] = "crates", ["XTU"] = "tubes", ["XCA"] = "cans", ["XBG"] = "bags", ["XBC"] = "crates"
        }
    };

    /// <summary>Unit symbols that are the same in all languages</summary>
    private static readonly Dictionary<string, string> _Symbols = new()
    {
        ["KGM"] = "kg", ["GRM"] = "g", ["MGM"] = "mg", ["TNE"] = "t", ["MTR"] = "m", ["KMT"] = "km", ["CMT"] = "cm", ["MMT"] = "mm",
        ["MTK"] = "m²", ["MTQ"] = "m³", ["LTR"] = "l", ["MLT"] = "ml", ["KWH"] = "kWh", ["KWT"] = "kW", ["MWH"] = "MWh", ["DMT"] = "dm"
    };

    internal string InvoiceNo { get; private set; }
    internal string InvoiceDate { get; private set; }
    internal string DeliveryDate { get; private set; }
    internal string BillingPeriod { get; private set; }
    internal string DueDate { get; private set; }
    internal string CustomerNo { get; private set; }
    internal string BuyerReference { get; private set; }
    internal string LeitwegId { get; private set; }
    internal string OrderNo { get; private set; }
    internal string SellerOrderNo { get; private set; }
    internal string ContractNo { get; private set; }
    internal string Project { get; private set; }
    internal string DeliveryNote { get; private set; }
    internal string PrecedingInvoice { get; private set; }
    internal string Contact { get; private set; }
    internal string BuyerVatId { get; private set; }
    internal string DeliveryAddress { get; private set; }
    internal string Payee { get; private set; }
    internal string Position { get; private set; }
    internal string Description { get; private set; }
    internal string Quantity { get; private set; }
    internal string UnitPrice { get; private set; }
    internal string TaxRate { get; private set; }
    internal string Amount { get; private set; }
    internal string ArticleNo { get; private set; }
    internal string BuyerArticleNo { get; private set; }
    internal string Gtin { get; private set; }
    internal string LineTotal { get; private set; }
    internal string Allowance { get; private set; }
    internal string Charge { get; private set; }
    internal string Of { get; private set; }
    internal string NetTotal { get; private set; }
    internal string Vat { get; private set; }
    internal string On { get; private set; }
    internal string GrandTotal { get; private set; }
    internal string Prepaid { get; private set; }
    internal string Rounding { get; private set; }
    internal string DuePayable { get; private set; }
    internal string TaxNote { get; private set; }
    internal string PaymentInformation { get; private set; }
    internal string PaymentTerms { get; private set; }
    internal string PaymentMeans { get; private set; }
    internal string BankAccount { get; private set; }
    internal string AccountHolder { get; private set; }
    internal string PaymentReference { get; private set; }
    internal string DirectDebitText { get; private set; }
    internal string MandateReference { get; private set; }
    internal string CreditorId { get; private set; }
    internal string Card { get; private set; }

    /// <summary>Format: percentage, discount amount, days</summary>
    internal string CashDiscountText { get; private set; }

    /// <summary>Format: percentage, discount amount, date</summary>
    internal string CashDiscountUntilText { get; private set; }

    internal string PayableUntil { get; private set; }
    internal string Phone { get; private set; }
    internal string Email { get; private set; }
    internal string VatId { get; private set; }
    internal string TaxNo { get; private set; }
    internal string Register { get; private set; }
    internal string Page { get; private set; }
    internal string Carried { get; private set; }
    internal string DefaultTitle { get; private set; }
    internal Dictionary<InvoiceType, string> Titles { get; private set; }
    internal Dictionary<PaymentMeansTypeCodes, string> PaymentMeansNames { get; private set; }
    internal Dictionary<TaxCategoryCodes, string> ExemptionReasons { get; private set; }
    internal Dictionary<string, string> Units { get; private set; }

    internal static InvoiceLabels For(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "de" ? German : English;

    internal string Title(InvoiceType type) => Titles.TryGetValue(type, out var title) ? title : DefaultTitle;

    /// <summary>The name of a UN/ECE Rec. 20/21 unit code; the code itself if it has no name</summary>
    internal string Unit(QuantityCodes? unit)
    {
        if (unit == null)
        {
            return string.Empty;
        }

        var code = unit.Value.ToString();
        return Units.TryGetValue(code, out var name) || _Symbols.TryGetValue(code, out name) ? name : code;
    }
}
