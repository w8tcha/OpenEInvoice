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
/// Reads the Brazilian electronic invoice NF-e 4.00 (model 55), also inside the authorised nfeProc envelope
/// </summary>
internal class InvoiceDescriptorNfeReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("\"" + InvoiceDescriptorNfeWriter.Namespace + "\"") && (data.Contains("<infNFe") || data.Contains(":infNFe"));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", InvoiceDescriptorNfeWriter.Namespace);
        var inf = doc.SelectSingleNode("//n:NFe/n:infNFe", ns) ?? throw new UnsupportedException("The document contains no NF-e (infNFe).");

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

        var ide = inf.SelectSingleNode("n:ide", ns);
        var series = text(ide, "n:serie") ?? "0";
        var issued = text(ide, "n:dhEmi") ?? text(ide, "n:dEmi") ?? string.Empty;
        DateTime? date = DateTime.TryParseExact(issued.Length >= 10 ? issued.Substring(0, 10) : issued, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        var desc = InvoiceDescriptor.CreateInvoice((series == "0" ? string.Empty : series + "-") + text(ide, "n:nNF"), date ?? DateTime.MinValue, CurrencyCodes.BRL);
        desc.Profile = Profile.Comfort;
        desc.Type = text(ide, "n:finNFe") switch { "4" => InvoiceType.CreditNote, "2" => InvoiceType.DebitNote, _ => InvoiceType.Invoice };
        if (issued.Length >= 19)
        {
            desc.InvoiceIssueTime = issued.Substring(11, 8);
        }
        desc.TestEnvironment = text(ide, "n:tpAmb") == "2";
        foreach (XmlNode reference in ide.SelectNodes("n:NFref/n:refNFe", ns))
        {
            desc.AddInvoiceReferencedDocument(reference.InnerText.Trim());
        }

        var emit = inf.SelectSingleNode("n:emit", ns);
        desc.Seller = _ReadParty(emit, "n:enderEmit", text);
        desc.Seller.Country = CountryCodes.BR;
        var sellerID = text(emit, "n:CNPJ") ?? text(emit, "n:CPF");
        if (sellerID != null)
        {
            desc.AddSellerTaxRegistration(sellerID, TaxRegistrationSchemeID.FC);
        }
        if (text(emit, "n:IE") is { } sellerIE && (sellerIE != "ISENTO"))
        {
            desc.AddSellerTaxRegistration(sellerIE, TaxRegistrationSchemeID.VA);
        }
        desc.SellerTaxRegime = text(emit, "n:CRT");

        var dest = inf.SelectSingleNode("n:dest", ns);
        desc.Buyer = _ReadParty(dest, "n:enderDest", text);
        var buyerID = text(dest, "n:CNPJ") ?? text(dest, "n:CPF");
        if (buyerID != null)
        {
            desc.AddBuyerTaxRegistration(buyerID, TaxRegistrationSchemeID.FC);
        }
        else if (text(dest, "n:idEstrangeiro") is { } foreignID)
        {
            desc.AddBuyerTaxRegistration(foreignID, TaxRegistrationSchemeID.VA);
        }
        if (text(dest, "n:IE") is { } buyerIE)
        {
            desc.AddBuyerTaxRegistration(buyerIE, TaxRegistrationSchemeID.VA);
        }
        else if (text(dest, "n:indIEDest") == "2")
        {
            desc.AddBuyerTaxRegistration("ISENTO", TaxRegistrationSchemeID.VA);
        }
        if (text(dest, "n:email") is { } email)
        {
            desc.BuyerContact = new Contact { EmailAddress = email };
        }

        // items
        decimal lineTotal = 0m;
        foreach (XmlNode det in inf.SelectNodes("n:det", ns))
        {
            var prod = det.SelectSingleNode("n:prod", ns);
            var gross = number(prod, "n:vProd") ?? 0m;
            var discount = number(prod, "n:vDesc") ?? 0m;
            var other = (number(prod, "n:vOutro") ?? 0m) + (number(prod, "n:vFrete") ?? 0m) + (number(prod, "n:vSeg") ?? 0m);
            var icms = det.SelectSingleNode("n:imposto/n:ICMS/*", ns);
            var situation = text(icms, "n:CST") ?? text(icms, "n:CSOSN");
            var category = _Category(icms?.LocalName, situation);
            var gtin = text(prod, "n:cEAN");
            var unit = text(prod, "n:uCom") ?? "UN";
            var line = desc.AddTradeLineItem(det.Attributes?["nItem"]?.Value ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture), text(prod, "n:xProd") ?? string.Empty,
                netUnitPrice: number(prod, "n:vUnCom") ?? 0m,
                unitCode: InvoiceDescriptorNfeWriter.Units.FirstOrDefault(u => u.Value == unit.ToUpperInvariant()).Value != null ? InvoiceDescriptorNfeWriter.Units.First(u => u.Value == unit.ToUpperInvariant()).Key
                    : (unit.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.H87),
                billedQuantity: number(prod, "n:qCom") ?? 1m,
                lineTotalAmount: gross - discount + other,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: number(icms, "n:pICMS") ?? 0m,
                id: (gtin != null) && (gtin != "SEM GTIN") ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin) : null,
                sellerAssignedID: text(prod, "n:cProd") ?? string.Empty);
            line.FiscalOperationCode = text(prod, "n:CFOP");
            if ((text(prod, "n:NCM") is { } ncm) && (ncm != "00"))
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, ncm);
            }
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.BRL, gross, discount, null, null);
            }
            if (other != 0m)
            {
                line.AddSpecifiedTradeCharge(CurrencyCodes.BRL, gross, other, null, null);
            }
            foreach (var (name, xpath, percent, amount) in new[] { ("PIS", "n:imposto/n:PIS/*", "n:pPIS", "n:vPIS"), ("COFINS", "n:imposto/n:COFINS/*", "n:pCOFINS", "n:vCOFINS"), ("IPI", "n:imposto/n:IPI/n:IPITrib", "n:pIPI", "n:vIPI") })
            {
                var node = det.SelectSingleNode(xpath, ns);
                if ((number(node, percent) is { } rate) && ((rate != 0m) || ((number(node, amount) ?? 0m) != 0m)))
                {
                    line.AdditionalTaxes.Add(new TradeLineItemTax
                    {
                        TypeCode = name == "IPI" ? TaxTypes.EXC : TaxTypes.OTH,
                        SchemeName = name,
                        CategoryCode = TaxCategoryCodes.S,
                        Percent = rate,
                        TaxAmount = number(node, amount)
                    });
                }
            }
            lineTotal += gross - discount + other;
        }

        // ICMS breakdown
        foreach (var group in inf.SelectNodes("n:det", ns).Cast<XmlNode>()
            .Select(det => (Icms: det.SelectSingleNode("n:imposto/n:ICMS/*", ns), Prod: det.SelectSingleNode("n:prod", ns)))
            .GroupBy(x => (Category: _Category(x.Icms?.LocalName, text(x.Icms, "n:CST") ?? text(x.Icms, "n:CSOSN")), Percent: number(x.Icms, "n:pICMS") ?? 0m)))
        {
            var basis = group.Sum(x => (number(x.Prod, "n:vProd") ?? 0m) - (number(x.Prod, "n:vDesc") ?? 0m) + (number(x.Prod, "n:vOutro") ?? 0m) + (number(x.Prod, "n:vFrete") ?? 0m) + (number(x.Prod, "n:vSeg") ?? 0m));
            desc.AddApplicableTradeTax(basis, group.Key.Percent, group.Sum(x => number(x.Icms, "n:vICMS") ?? 0m), TaxTypes.VAT, group.Key.Category);
        }

        // payment
        var payment = text(inf, "n:pag/n:detPag/n:tPag");
        PaymentMeansTypeCodes? means = payment switch
        {
            "01" => PaymentMeansTypeCodes.InCash,
            "02" => PaymentMeansTypeCodes.Cheque,
            "03" => PaymentMeansTypeCodes.CreditCard,
            "04" => PaymentMeansTypeCodes.DebitCard,
            "18" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
            _ => null
        };
        if (means.HasValue)
        {
            desc.SetPaymentMeans(means.Value);
        }
        foreach (XmlNode dup in inf.SelectNodes("n:cobr/n:dup", ns))
        {
            if (DateTime.TryParseExact(text(dup, "n:dVenc"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var due))
            {
                desc.AddTradePaymentTerms(string.Empty, due, actualAmount: number(dup, "n:vDup"));
            }
        }
        if (text(inf, "n:infAdic/n:infCpl") is { } note)
        {
            desc.AddNote(note);
        }

        // totals: ICMS, PIS and COFINS are included in the prices; IPI is added
        var totals = inf.SelectSingleNode("n:total/n:ICMSTot", ns);
        var vNF = number(totals, "n:vNF") ?? lineTotal;
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: lineTotal,
            taxTotalAmount: number(totals, "n:vICMS") ?? 0m,
            grandTotalAmount: vNF,
            duePayableAmount: vNF);
        return desc;
    } // !Load()


    /// <summary>
    /// VAT category of the ICMS group: taxed S, exempt (CST 40) E, not taxed or suspended (CST 41, 50, CSOSN 300, 400) O
    /// </summary>
    private static TaxCategoryCodes _Category(string group, string situation)
    {
        if (group == null)
        {
            return TaxCategoryCodes.O;
        }
        return situation switch
        {
            "40" => TaxCategoryCodes.E,
            "41" or "50" or "300" or "400" => TaxCategoryCodes.O,
            _ => TaxCategoryCodes.S
        };
    } // !_Category()


    private static Party _ReadParty(XmlNode node, string addressPath, Func<XmlNode, string, string> text)
    {
        var address = node?.SelectSingleNode(addressPath, _NfeNamespaces(node.OwnerDocument));
        var number = text(address, "n:nro");
        var street = text(address, "n:xLgr");
        var foreign = text(address, "n:UF") == "EX";
        return new Party
        {
            Name = text(node, "n:xNome"),
            Street = (number == null) || (number == "S/N") ? street : $"{street}, {number}",
            AddressLine3 = text(address, "n:xBairro"),
            CityCode = foreign ? null : text(address, "n:cMun"),
            City = foreign ? null : text(address, "n:xMun"),
            CountrySubdivisionName = foreign ? null : text(address, "n:UF"),
            Postcode = text(address, "n:CEP"),
            Country = foreign ? null : CountryCodes.BR
        };
    } // !_ReadParty()


    private static XmlNamespaceManager _NfeNamespaces(XmlDocument doc)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", InvoiceDescriptorNfeWriter.Namespace);
        return ns;
    } // !_NfeNamespaces()
} // !InvoiceDescriptorNfeReader
