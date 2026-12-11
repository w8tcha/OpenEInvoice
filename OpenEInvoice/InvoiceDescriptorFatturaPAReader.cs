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
/// Reads the Italian e-invoice FatturaPA (FatturaElettronica 1.2.x). A file with several invoices (lotto) is read from its first body.
/// </summary>
internal class InvoiceDescriptorFatturaPAReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("\"" + InvoiceDescriptorFatturaPAWriter.Namespace + "\"") && data.Contains("FatturaElettronica");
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
        var header = root.SelectSingleNode("FatturaElettronicaHeader");
        var body = root.SelectSingleNode("FatturaElettronicaBody");
        var general = body.SelectSingleNode("DatiGenerali/DatiGeneraliDocumento");

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        static decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
        static DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var currency = (text(general, "Divisa") ?? "EUR").StringToEnum<CurrencyCodes>();
        var desc = InvoiceDescriptor.CreateInvoice(text(general, "Numero"), date(general, "Data") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = text(general, "TipoDocumento") switch
        {
            "TD02" or "TD03" => InvoiceType.PrepaymentInvoice,
            "TD04" => InvoiceType.CreditNote,
            "TD05" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };

        // seller
        var seller = header.SelectSingleNode("CedentePrestatore");
        desc.Seller = _ReadParty(seller);
        _ReadTaxIDs(seller, desc.AddSellerTaxRegistration);
        desc.SellerTaxRegime = text(seller, "DatiAnagrafici/RegimeFiscale");
        var phone = text(seller, "Contatti/Telefono");
        var email = text(seller, "Contatti/Email");
        if ((phone != null) || (email != null))
        {
            desc.SellerContact = new Contact { PhoneNo = phone, EmailAddress = email };
        }

        // buyer
        var buyer = header.SelectSingleNode("CessionarioCommittente");
        desc.Buyer = _ReadParty(buyer);
        _ReadTaxIDs(buyer, desc.AddBuyerTaxRegistration);

        var recipient = text(header, "DatiTrasmissione/CodiceDestinatario");
        var pec = text(header, "DatiTrasmissione/PECDestinatario");
        if (pec != null)
        {
            desc.SetBuyerElectronicAddress(pec, ElectronicAddressSchemeIdentifiers.PostaElettronicaCertificata);
        }
        else if ((recipient != null) && (recipient != "0000000") && (recipient != "XXXXXXX"))
        {
            desc.SetBuyerElectronicAddress(recipient, recipient.Length == 6 ? ElectronicAddressSchemeIdentifiers.CodiceUnivocoIpa : ElectronicAddressSchemeIdentifiers.Coddest);
        }

        // notes
        foreach (XmlNode note in general.SelectNodes("Causale"))
        {
            desc.AddNote(note.InnerText.Trim());
        }

        // references
        var order = body.SelectSingleNode("DatiGenerali/DatiOrdineAcquisto");
        if (order != null)
        {
            desc.SetBuyerOrderReferenceDocument(text(order, "IdDocumento"), date(order, "Data"));
        }
        var contract = body.SelectSingleNode("DatiGenerali/DatiContratto");
        if (contract != null)
        {
            desc.SetContractReferencedDocument(text(contract, "IdDocumento"), date(contract, "Data"));
        }
        foreach (XmlNode reference in body.SelectNodes("DatiGenerali/DatiFattureCollegate"))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "IdDocumento"), date(reference, "Data"));
        }
        var ddt = body.SelectSingleNode("DatiGenerali/DatiDDT");
        if (ddt != null)
        {
            desc.SetDespatchAdviceReferencedDocument(text(ddt, "NumeroDDT"), date(ddt, "DataDDT"));
        }

        // VAT summary first, the lines take their category from it
        decimal basisTotal = 0m;
        decimal taxTotal = 0m;
        foreach (XmlNode summary in body.SelectNodes("DatiBeniServizi/DatiRiepilogo"))
        {
            var percent = number(summary, "AliquotaIVA") ?? 0m;
            var nature = text(summary, "Natura");
            var basis = number(summary, "ImponibileImporto") ?? 0m;
            var tax = number(summary, "Imposta") ?? 0m;
            var category = Category(nature);
            desc.AddApplicableTradeTax(basis, percent, tax, TaxTypes.VAT, category,
                exemptionReasonCode: _NatureCode(nature),
                exemptionReason: text(summary, "RiferimentoNormativo"));
            basisTotal += basis;
            taxTotal += tax;
        }

        // lines; discount and accessory charge lines become document level allowances and charges
        decimal lineTotal = 0m;
        decimal allowanceTotal = 0m;
        decimal chargeTotal = 0m;
        foreach (XmlNode row in body.SelectNodes("DatiBeniServizi/DettaglioLinee"))
        {
            var kind = text(row, "TipoCessionePrestazione");
            var percent = number(row, "AliquotaIVA") ?? 0m;
            var nature = text(row, "Natura");
            var category = Category(nature);
            var total = number(row, "PrezzoTotale") ?? 0m;
            var name = text(row, "Descrizione") ?? string.Empty;

            if ((kind is "SC" or "AC") && (row.SelectSingleNode("Quantita") == null))
            {
                if (total < 0m)
                {
                    desc.AddTradeAllowance(null, currency, -total, name, TaxTypes.VAT, category, percent);
                    allowanceTotal += -total;
                }
                else
                {
                    desc.AddTradeCharge(null, currency, total, name, TaxTypes.VAT, category, percent);
                    chargeTotal += total;
                }
                continue;
            }

            string code(string type) => row.SelectNodes("CodiceArticolo").Cast<XmlNode>().Where(c => text(c, "CodiceTipo") == type).Select(c => text(c, "CodiceValore")).FirstOrDefault();
            var gtin = code(InvoiceDescriptorFatturaPAWriter.GtinCodeType);
            var line = desc.AddTradeLineItem(name,
                netUnitPrice: number(row, "PrezzoUnitario") ?? 0m,
                unitCode: text(row, "UnitaMisura")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                billedQuantity: number(row, "Quantita") ?? 1m,
                lineTotalAmount: total,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent,
                id: gtin == null ? null : new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin),
                sellerAssignedID: code(InvoiceDescriptorFatturaPAWriter.SellerItemCodeType) ?? string.Empty,
                buyerAssignedID: code(InvoiceDescriptorFatturaPAWriter.BuyerItemCodeType) ?? string.Empty,
                billingPeriodStart: date(row, "DataInizioPeriodo"),
                billingPeriodEnd: date(row, "DataFinePeriodo"));
            line.TaxExemptionReasonCode = _NatureCode(nature);
            lineTotal += total;
        }

        // payment
        foreach (XmlNode detail in body.SelectNodes("DatiPagamento/DettaglioPagamento"))
        {
            if (desc.PaymentMeans == null)
            {
                desc.SetPaymentMeans(_PaymentMeans(text(detail, "ModalitaPagamento")));
            }
            desc.AddTradePaymentTerms(string.Empty, date(detail, "DataScadenzaPagamento"));
            var iban = text(detail, "IBAN");
            if ((iban != null) && !desc.CreditorBankAccounts.Any(a => a.IBAN == iban))
            {
                desc.AddCreditorFinancialAccount(iban, text(detail, "BIC"), bankName: text(detail, "IstitutoFinanziario"), name: text(detail, "Beneficiario"));
            }
        }

        var grandTotal = number(general, "ImportoTotaleDocumento") ?? (basisTotal + taxTotal);
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: chargeTotal != 0m ? chargeTotal : null,
            allowanceTotalAmount: allowanceTotal != 0m ? allowanceTotal : null,
            taxBasisAmount: basisTotal,
            taxTotalAmount: taxTotal,
            grandTotalAmount: grandTotal,
            duePayableAmount: grandTotal,
            roundingAmount: number(general, "Arrotondamento"));
        return desc;
    } // !Load()


    /// <summary>
    /// EN 16931 VAT category of a FatturaPA nature (Natura); S without nature
    /// </summary>
    internal static TaxCategoryCodes Category(string nature)
    {
        if (string.IsNullOrEmpty(nature))
        {
            return TaxCategoryCodes.S;
        }
        return nature switch
        {
            "N3.1" => TaxCategoryCodes.G,
            "N3.2" => TaxCategoryCodes.K,
            "N4" or "N5" => TaxCategoryCodes.E,
            _ when nature.StartsWith("N3", StringComparison.Ordinal) => TaxCategoryCodes.Z,
            _ when nature.StartsWith("N6", StringComparison.Ordinal) => TaxCategoryCodes.AE,
            _ => TaxCategoryCodes.O
        };
    } // !Category()


    private static TaxExemptionReasonCodes? _NatureCode(string nature)
    {
        if (string.IsNullOrEmpty(nature))
        {
            return null;
        }
        var code = nature.StringToNullableEnum<TaxExemptionReasonCodes>();
        return (code != null) && code.Value.ToString().EndsWith("_IT", StringComparison.Ordinal) ? code : null;
    } // !_NatureCode()


    private static Party _ReadParty(XmlNode node)
    {
        var name = node.SelectSingleNode("DatiAnagrafici/Anagrafica/Denominazione")?.InnerText;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = string.Join(" ", new[] { "Nome", "Cognome" }.Select(n => node.SelectSingleNode("DatiAnagrafici/Anagrafica/" + n)?.InnerText).Where(s => !string.IsNullOrWhiteSpace(s)));
        }
        var street = node.SelectSingleNode("Sede/Indirizzo")?.InnerText;
        var houseNo = node.SelectSingleNode("Sede/NumeroCivico")?.InnerText;
        var postcode = node.SelectSingleNode("Sede/CAP")?.InnerText;
        return new Party
        {
            Name = name?.Trim(),
            Street = string.IsNullOrWhiteSpace(houseNo) ? street?.Trim() : $"{street?.Trim()} {houseNo.Trim()}",
            Postcode = postcode == "00000" ? null : postcode,
            City = node.SelectSingleNode("Sede/Comune")?.InnerText?.Trim(),
            CountrySubdivisionName = node.SelectSingleNode("Sede/Provincia")?.InnerText,
            Country = node.SelectSingleNode("Sede/Nazione")?.InnerText?.StringToNullableEnum<CountryCodes>()
        };
    } // !_ReadParty()


    private static void _ReadTaxIDs(XmlNode node, Action<string, TaxRegistrationSchemeID> add)
    {
        var country = node.SelectSingleNode("DatiAnagrafici/IdFiscaleIVA/IdPaese")?.InnerText;
        var code = node.SelectSingleNode("DatiAnagrafici/IdFiscaleIVA/IdCodice")?.InnerText;
        if (!string.IsNullOrWhiteSpace(code))
        {
            add((country == "GR" ? "EL" : country) + code, TaxRegistrationSchemeID.VA);
        }
        var fiscalCode = node.SelectSingleNode("DatiAnagrafici/CodiceFiscale")?.InnerText;
        if (!string.IsNullOrWhiteSpace(fiscalCode))
        {
            add(fiscalCode, TaxRegistrationSchemeID.FC);
        }
    } // !_ReadTaxIDs()


    private static PaymentMeansTypeCodes _PaymentMeans(string mode) => mode switch
    {
        "MP01" => PaymentMeansTypeCodes.InCash,
        "MP02" or "MP03" => PaymentMeansTypeCodes.Cheque,
        "MP08" => PaymentMeansTypeCodes.BankCard,
        "MP16" => PaymentMeansTypeCodes.DirectDebit,
        "MP19" or "MP20" or "MP21" => PaymentMeansTypeCodes.SEPADirectDebit,
        "MP05" or "MP09" or "MP10" or "MP11" or "MP13" or "MP14" or "MP15" or "MP17" or "MP18" or "MP23" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
        _ => PaymentMeansTypeCodes.MutuallyDefined
    };
} // !InvoiceDescriptorFatturaPAReader
