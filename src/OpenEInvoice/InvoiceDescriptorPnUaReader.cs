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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the tax invoice (podatkova nakladna) of Ukraine, form J1201016, and its correction, form J1201216
/// </summary>
internal class InvoiceDescriptorPnUaReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        var buffer = new byte[4096];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = oldStreamPosition;
        var data = Windows1251.Decode(buffer.Take(read).ToArray());
        return data.Contains("<DECLAR") && data.Contains("<C_DOC>J12</C_DOC>") && (data.Contains("<C_DOC_SUB>010</C_DOC_SUB>") || data.Contains("<C_DOC_SUB>012</C_DOC_SUB>"));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var text = Windows1251.Decode(memory.ToArray());
        var start = text.IndexOf("<DECLAR", StringComparison.Ordinal);
        var doc = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(text.Substring(start < 0 ? 0 : start)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            doc.Load(reader);
        }
        var body = doc.DocumentElement.SelectSingleNode("DECLARBODY");

        string value(string name)
        {
            var node = body.SelectSingleNode(name);
            var content = node?.InnerText?.Trim();
            return string.IsNullOrEmpty(content) ? null : content;
        }

        // a correction (J1201216) carries signed differences, which the descriptor holds as positive amounts of a credit or debit note
        var correction = doc.DocumentElement.SelectSingleNode("DECLARHEAD/C_DOC_SUB")?.InnerText.Trim() == "012";

        decimal number(string text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? (correction ? Math.Abs(result) : result) : 0m;

        static DateTime? date(string text) => DateTime.TryParseExact(text, "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result) ? result : null;

        var no = value("HNUM") + (value("HNUM1") is { } special ? "/" + special : string.Empty);
        var desc = InvoiceDescriptor.CreateInvoice(no, date(value("HFILL")) ?? DateTime.MinValue, CurrencyCodes.UAH);
        desc.Profile = Profile.Comfort;
        desc.Type = InvoiceType.Invoice;
        var sign = 1m;
        if (correction)
        {
            var differences = body.ChildNodes.Cast<XmlNode>().Where(n => n.Name is "RXXXXG010" or "R001G03")
                .Sum(n => decimal.TryParse(n.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) ? amount : 0m);
            sign = differences < 0m ? -1m : 1m;
            desc.Type = sign < 0m ? InvoiceType.CreditNote : InvoiceType.DebitNote;
            var corrected = value("HPODNUM") + (value("HPODNUM1") is { } correctedSpecial ? "/" + correctedSpecial : string.Empty);
            desc.AddInvoiceReferencedDocument(corrected, date(value("HPODFILL")));
        }

        desc.Seller = _Party(value("HNAMESEL"), value("HTINSEL"));
        if (value("HKSEL") is { } sellerVat)
        {
            desc.AddSellerTaxRegistration(sellerVat, TaxRegistrationSchemeID.VA);
        }
        desc.SellerContact = value("HBOS") is { } signer ? new Contact { Name = signer } : null;

        var buyerVat = value("HKBUY");
        var payer = (buyerVat != null) && (buyerVat != InvoiceDescriptorPnUaWriter.NonPayerNumber) && (buyerVat != InvoiceDescriptorPnUaWriter.ExportNumber);
        desc.Buyer = _Party(value("HNAMEBUY"), value("HTINBUY"));
        if (payer)
        {
            desc.AddBuyerTaxRegistration(buyerVat, TaxRegistrationSchemeID.VA);
        }
        if ((value("R001G2S") is { } contract) && (date(value("R001G1D")) is { } contractDate))
        {
            desc.SetContractReferencedDocument(contract, contractDate);
        }

        // the table is stored by columns; collect the cells of each row
        var rows = new SortedDictionary<int, Dictionary<string, string>>();
        foreach (XmlNode cell in body.ChildNodes)
        {
            if ((cell is XmlElement element) && element.Name.StartsWith("RXXXX", StringComparison.Ordinal)
                && int.TryParse(element.GetAttribute("ROWNUM"), NumberStyles.None, CultureInfo.InvariantCulture, out var row))
            {
                if (!rows.TryGetValue(row, out var cells))
                {
                    rows[row] = cells = [];
                }
                cells[element.Name.Substring(5)] = element.InnerText.Trim();
            }
        }

        var exemption = value("R003G10S");
        foreach (var row in rows)
        {
            string cell(string name) => row.Value.TryGetValue(name, out var content) && !string.IsNullOrEmpty(content) ? content : null;
            var rate = cell("G008") ?? "20";
            var (category, percent) = rate switch
            {
                "20" or "14" or "7" => (TaxCategoryCodes.S, number(rate)),
                "901" => (TaxCategoryCodes.G, 0m),
                "902" => (TaxCategoryCodes.Z, 0m),
                _ => (TaxCategoryCodes.E, 0m)
            };
            var unitCode = cell("G105_2S");
            var unitName = cell("G4S");
            var known = InvoiceDescriptorPnUaWriter.Units.Where(u => u.Code == unitCode).Select(u => (QuantityCodes?)u.Unit).FirstOrDefault();
            // a price change gives the change of the price (graph 9) and its quantity (graph 10)
            var priceChange = cell("G7") != null;
            var line = desc.AddTradeLineItem(row.Key.ToString(CultureInfo.InvariantCulture), cell("G3S") ?? string.Empty,
                netUnitPrice: number(cell(priceChange ? "G7" : "G6")),
                unitCode: known ?? QuantityCodes.C62,
                billedQuantity: number(cell(priceChange ? "G8" : "G5")),
                lineTotalAmount: number(cell("G010")),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            if ((unitCode != null) && ((known == null) || (InvoiceDescriptorPnUaWriter.Units.First(u => u.Unit == known).Name != unitName)))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorPnUaWriter.UnitCode, unitCode);
                if (unitName != null)
                {
                    line.AddApplicableProductCharacteristic(InvoiceDescriptorPnUaWriter.UnitName, unitName);
                }
            }
            if (correction)
            {
                if ((cell("G21") is { } reason) && (reason != InvoiceDescriptorPnUaWriter.ReasonCodeOf(line, sign)))
                {
                    line.AddApplicableProductCharacteristic(InvoiceDescriptorPnUaWriter.ReasonCode, reason);
                }
                if ((cell("G001") is { } correctedRow) && (correctedRow != row.Key.ToString(CultureInfo.InvariantCulture)))
                {
                    line.AddInvoiceReferencedDocument(desc.GetInvoiceReferencedDocuments()[0].ID, desc.GetInvoiceReferencedDocuments()[0].IssueDateTime, null, correctedRow);
                }
            }
            if (cell("G4") is { } uktzed)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, uktzed);
            }
            if (cell("G33") is { } dkpp)
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorPnUaWriter.DkppCode, dkpp);
            }
            if ((cell("G009") is { } benefit) && (benefit != InvoiceDescriptorPnUaWriter.NoBenefitCode))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorPnUaWriter.BenefitCode, benefit);
            }
            if ((category == TaxCategoryCodes.E) && (exemption != null))
            {
                line.TaxExemptionReason = exemption;
            }
            // a line amount below quantity times price is a discount
            var discount = Math.Round((line.BilledQuantity * line.NetUnitPrice) - (line.LineTotalAmount ?? 0m), 2, MidpointRounding.AwayFromZero);
            if (discount > 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.UAH, null, discount, null, null);
            }
        }

        if (correction)
        {
            var taxes = new Dictionary<string, string> { ["20"] = "R02G9", ["7"] = "R02G111", ["14"] = "R03G14" };
            foreach (var (code, basisName) in InvoiceDescriptorPnUaWriter.CorrectionBases)
            {
                if (value(basisName) is { } basis)
                {
                    var (category, percent) = code switch
                    {
                        "901" => (TaxCategoryCodes.G, 0m),
                        "902" => (TaxCategoryCodes.Z, 0m),
                        "903" => (TaxCategoryCodes.E, 0m),
                        _ => (TaxCategoryCodes.S, number(code))
                    };
                    desc.AddApplicableTradeTax(number(basis), percent, taxes.TryGetValue(code, out var taxName) ? number(value(taxName)) : 0m, TaxTypes.VAT, category);
                }
            }
            var correctedTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
            var correctedTax = number(value("R001G03"));
            desc.SetTotals(lineTotalAmount: correctedTotal, taxBasisAmount: correctedTotal, taxTotalAmount: correctedTax, grandTotalAmount: correctedTotal + correctedTax,
                duePayableAmount: correctedTotal + correctedTax);
            return desc;
        }

        foreach (var (code, basisName, taxName) in InvoiceDescriptorPnUaWriter.Rates)
        {
            if (value(basisName) is { } basis)
            {
                var (category, percent) = code switch
                {
                    "901" => (TaxCategoryCodes.G, 0m),
                    "902" => (TaxCategoryCodes.Z, 0m),
                    "903" => (TaxCategoryCodes.E, 0m),
                    _ => (TaxCategoryCodes.S, number(code))
                };
                desc.AddApplicableTradeTax(number(basis), percent, taxName == null ? 0m : number(value(taxName)), TaxTypes.VAT, category);
            }
        }
        var lineTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var total = number(value("R04G11"));
        desc.SetTotals(lineTotalAmount: lineTotal, taxBasisAmount: lineTotal, taxTotalAmount: number(value("R03G11")), grandTotalAmount: total, duePayableAmount: total);
        return desc;
    } // !Load()


    private static Party _Party(string name, string id)
    {
        var party = new Party { Name = name };
        if (id != null)
        {
            party.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, id) };
        }
        return party;
    } // !_Party()
} // !InvoiceDescriptorPnUaReader
