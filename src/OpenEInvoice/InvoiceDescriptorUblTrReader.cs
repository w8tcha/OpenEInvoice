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

using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Turkish electronic invoice of the GIB (UBL-TR 1.2): the UBL content through the UBL reader, plus the UBL-TR fields
/// </summary>
internal class InvoiceDescriptorUblTrReader : IInvoiceDescriptorReader
{
    private static readonly Regex _Customization = new(@"CustomizationID>\s*TR1\.2(\.1)?\s*<", RegexOptions.None, System.TimeSpan.FromSeconds(1));


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains(":Invoice-2") && _Customization.IsMatch(data);
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        var desc = new InvoiceDescriptor22UBLReader().Load(copy);
        copy.Position = 0;
        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(copy);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cac", InvoiceDescriptorUblTrWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorUblTrWriter.Cbc);
        var root = doc.DocumentElement;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        desc.Profile = Profile.Comfort;
        desc.BusinessProcess = text(root, "cbc:ProfileID");
        desc.Type = text(root, "cbc:InvoiceTypeCode") is "IADE" or "TEVKIFATIADE" or "YTBIADE" or "YTBTEVKIFATIADE" ? InvoiceType.CreditNote : InvoiceType.Invoice;
        if ((desc.Currency != CurrencyCodes.TRY) && decimal.TryParse(text(root, "cac:PricingExchangeRate/cbc:CalculationRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate))
        {
            desc.TaxCurrency = CurrencyCodes.TRY;
            desc.TaxExchangeRate = rate;
        }

        _ReadParty(root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns), desc.Seller, desc.SellerTaxRegistration, ns, text);
        _ReadParty(root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns), desc.Buyer, desc.BuyerTaxRegistration, ns, text);

        // the VAT of the lines (lines without their own VAT have the only VAT rate of the invoice) and the withholdings
        var vatXPath = $"cac:TaxTotal/cac:TaxSubtotal[cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode='{InvoiceDescriptorUblTrWriter.VatTypeCode}']";
        var documentVat = root.SelectNodes(vatXPath, ns);
        var items = desc.GetTradeLineItems();
        var lineNodes = root.SelectNodes("cac:InvoiceLine", ns);
        for (var i = 0; (i < lineNodes.Count) && (i < items.Count); i++)
        {
            var node = lineNodes[i];
            var item = items[i];
            var vat = node.SelectSingleNode(vatXPath, ns) ?? (documentVat.Count == 1 ? documentVat[0] : null);
            var exempt = _IsExempt(vat, number, text);
            item.TaxType = TaxTypes.VAT;
            item.TaxPercent = exempt ? 0m : number(vat, "cbc:Percent");
            item.TaxCategoryCode = exempt ? TaxCategoryCodes.E : TaxCategoryCodes.S;
            item.TaxExemptionReason = _Reason(vat, text);
            item.AdditionalTaxes.Clear();
            // UBL-TR gives the rate of an allowance or charge as a factor (0.05 for 5 %)
            var allowanceCharges = item.SpecifiedTradeAllowanceCharges.ToList();
            var allowanceChargeNodes = node.SelectNodes("cac:AllowanceCharge", ns);
            for (var j = 0; (j < allowanceChargeNodes.Count) && (j < allowanceCharges.Count); j++)
            {
                if (text(allowanceChargeNodes[j], "cbc:MultiplierFactorNumeric") != null)
                {
                    allowanceCharges[j].ChargePercentage = number(allowanceChargeNodes[j], "cbc:MultiplierFactorNumeric") * 100m;
                }
            }
            foreach (XmlNode subtotal in node.SelectNodes("cac:WithholdingTaxTotal/cac:TaxSubtotal", ns))
            {
                item.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = TaxTypes.VAT,
                    CategoryCode = TaxCategoryCodes.S,
                    Percent = number(subtotal, "cbc:Percent"),
                    TaxAmount = number(subtotal, "cbc:TaxAmount"),
                    SchemeName = text(subtotal, "cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode"),
                    Withheld = true
                });
            }
        }

        // a withholding given only for the invoice: on the standard rated lines if it is a single withholding that matches their VAT
        var documentWithholdings = root.SelectNodes("cac:WithholdingTaxTotal/cac:TaxSubtotal", ns);
        var standard = items.Where(l => l.TaxCategoryCode == TaxCategoryCodes.S).ToList();
        if ((documentWithholdings.Count == 1) && (standard.Count > 0) && items.All(l => l.AdditionalTaxes.Count == 0))
        {
            var withholding = documentWithholdings[0];
            var percent = number(withholding, "cbc:Percent");
            var shares = standard.Select(l => System.Math.Round(System.Math.Round(l.BilledQuantity * l.NetUnitPrice, 2) * l.TaxPercent / 100m, 2) * percent / 100m).ToList();
            if (System.Math.Abs(shares.Sum() - number(withholding, "cbc:TaxAmount")) <= 0.01m * standard.Count)
            {
                for (var i = 0; i < standard.Count; i++)
                {
                    standard[i].AdditionalTaxes.Add(new TradeLineItemTax
                    {
                        TypeCode = TaxTypes.VAT,
                        CategoryCode = TaxCategoryCodes.S,
                        Percent = percent,
                        TaxAmount = System.Math.Round(shares[i], 2),
                        SchemeName = text(withholding, "cac:TaxCategory/cac:TaxScheme/cbc:TaxTypeCode"),
                        Withheld = true
                    });
                }
            }
        }

        // the VAT breakdown
        desc.GetApplicableTradeTaxes().Clear();
        foreach (XmlNode subtotal in documentVat)
        {
            var exempt = _IsExempt(subtotal, number, text);
            desc.AddApplicableTradeTax(number(subtotal, "cbc:TaxableAmount"), exempt ? 0m : number(subtotal, "cbc:Percent"), exempt ? 0m : number(subtotal, "cbc:TaxAmount"), TaxTypes.VAT,
                exempt ? TaxCategoryCodes.E : TaxCategoryCodes.S, exemptionReason: _Reason(subtotal, text));
        }
        desc.TaxTotalAmount = number(root, "cac:TaxTotal/cbc:TaxAmount");
        return desc;
    } // !Load()


    /// <summary>
    /// A VAT subtotal without VAT: no rate or an exemption reason code
    /// </summary>
    private static bool _IsExempt(XmlNode subtotal, System.Func<XmlNode, string, decimal> number, System.Func<XmlNode, string, string> text)
        => (number(subtotal, "cbc:Percent") <= 0m) || (text(subtotal, "cac:TaxCategory/cbc:TaxExemptionReasonCode") != null);


    /// <summary>
    /// The exemption reason code and text as one exemption reason, as the writer takes it
    /// </summary>
    private static string _Reason(XmlNode subtotal, System.Func<XmlNode, string, string> text)
    {
        var code = text(subtotal, "cac:TaxCategory/cbc:TaxExemptionReasonCode");
        var reason = text(subtotal, "cac:TaxCategory/cbc:TaxExemptionReason");
        if (code == null)
        {
            return reason;
        }
        return (reason == null) || (reason == code) ? code : code + " " + reason;
    } // !_Reason()


    private static void _ReadParty(XmlNode node, Party party, System.Collections.Generic.List<TaxRegistration> registrations, XmlNamespaceManager ns, System.Func<XmlNode, string, string> text)
    {
        if ((node == null) || (party == null))
        {
            return;
        }
        var id = text(node, "cac:PartyIdentification/cbc:ID[@schemeID='VKN' or @schemeID='TCKN']");
        registrations.Clear();
        if (id != null)
        {
            registrations.Add(new TaxRegistration { No = id, SchemeID = TaxRegistrationSchemeID.FC });
            if (party.ID?.ID == id)
            {
                party.ID = new GlobalID();
            }
        }
        var name = text(node, "cac:PartyName/cbc:Name");
        var person = string.Join(" ", new[] { text(node, "cac:Person/cbc:FirstName"), text(node, "cac:Person/cbc:FamilyName") }.Where(n => n != null));
        party.Name = name ?? (person.Length > 0 ? person : party.Name);
        party.TaxOffice = text(node, "cac:PartyTaxScheme/cac:TaxScheme/cbc:Name");
        var address = node.SelectSingleNode("cac:PostalAddress", ns);
        party.BuildingNumber = text(address, "cbc:BuildingNumber");
        party.AddressLine3 = text(address, "cbc:CitySubdivisionName") ?? party.AddressLine3;
        if (party.Country == null && (text(address, "cac:Country/cbc:Name") is { } country) && Regex.IsMatch(country, "^(T[üu]rkiye|Turkey)$", RegexOptions.IgnoreCase, System.TimeSpan.FromSeconds(1)))
        {
            party.Country = CountryCodes.TR;
        }
    } // !_ReadParty()
} // !InvoiceDescriptorUblTrReader
