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
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Saudi electronic invoice of ZATCA (UBL 2.1 with profile reporting:1.0): the UBL content through the UBL reader, plus the ZATCA fields
/// </summary>
internal class InvoiceDescriptorZatcaReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains(":Invoice-2") && data.Contains(">" + InvoiceDescriptorZatcaWriter.ProfileID + "<")
            && !System.Text.RegularExpressions.Regex.IsMatch(data, """
                                                                   InvoiceTypeCode\s+name="0[12][123]"
                                                                   """, System.Text.RegularExpressions.RegexOptions.None, System.TimeSpan.FromSeconds(1)); // JoFotara (Jordan) uses the same profile with three digit names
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
        ns.AddNamespace("cac", InvoiceDescriptorZatcaWriter.Cac);
        ns.AddNamespace("cbc", InvoiceDescriptorZatcaWriter.Cbc);
        var root = doc.DocumentElement;

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        desc.Profile = Profile.Comfort;
        var type = text(root, "cbc:InvoiceTypeCode");
        var transaction = (root.SelectSingleNode("cbc:InvoiceTypeCode", ns) as XmlElement)?.GetAttribute("name") ?? string.Empty;
        desc.Type = type switch
        {
            "381" => InvoiceType.CreditNote,
            "383" => InvoiceType.DebitNote,
            "386" => InvoiceType.PrepaymentInvoice,
            _ when (transaction.Length >= 7) && (transaction[6] == '1') => InvoiceType.SelfBilledInvoice,
            _ => InvoiceType.Invoice
        };
        if (long.TryParse(text(root, "cac:AdditionalDocumentReference[cbc:ID='ICV']/cbc:UUID"), NumberStyles.None, CultureInfo.InvariantCulture, out var counter))
        {
            desc.InvoiceCounter = counter;
        }
        if ((desc.Type is InvoiceType.CreditNote or InvoiceType.DebitNote) && (text(root, "cac:PaymentMeans/cbc:InstructionNote") is { } reason) && (InvoiceDescriptorZatcaWriter.Reason(desc) != reason))
        {
            desc.Notes.Insert(0, new Note(reason, null, null));
        }
        if (desc.Currency != CurrencyCodes.SAR)
        {
            desc.TaxCurrency = CurrencyCodes.SAR;
            var sar = root.SelectSingleNode("cac:TaxTotal/cbc:TaxAmount[@currencyID='SAR']", ns)?.InnerText;
            var own = root.SelectSingleNode("cac:TaxTotal[cac:TaxSubtotal]/cbc:TaxAmount", ns)?.InnerText;
            if (decimal.TryParse(text(root, "cac:TaxExchangeRate/cbc:CalculationRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate))
            {
                desc.TaxExchangeRate = rate;
            }
            else if (decimal.TryParse(sar, NumberStyles.Float, CultureInfo.InvariantCulture, out var sarAmount) && decimal.TryParse(own, NumberStyles.Float, CultureInfo.InvariantCulture, out var ownAmount) && (ownAmount != 0m))
            {
                desc.TaxExchangeRate = System.Math.Round(sarAmount / ownAmount, 6);
            }
        }
        desc.PreviousInvoiceHash = text(root, "cac:AdditionalDocumentReference[cbc:ID='PIH']/cac:Attachment/cbc:EmbeddedDocumentBinaryObject");
        // the ZATCA attachments are no documents of the invoice
        foreach (var reference in desc.AdditionalReferencedDocuments.Where(r => r.ID is "ICV" or "PIH" or "QR").ToList())
        {
            desc.AdditionalReferencedDocuments.Remove(reference);
        }

        _ReadParty(root.SelectSingleNode("cac:AccountingSupplierParty/cac:Party", ns), desc.Seller, ns, text);
        _ReadParty(root.SelectSingleNode("cac:AccountingCustomerParty/cac:Party", ns), desc.Buyer, ns, text);
        return desc;
    } // !Load()


    private static void _ReadParty(XmlNode node, Party party, XmlNamespaceManager ns, System.Func<XmlNode, string, string> text)
    {
        if ((node == null) || (party == null))
        {
            return;
        }
        var address = node.SelectSingleNode("cac:PostalAddress", ns);
        party.BuildingNumber = text(address, "cbc:BuildingNumber");
        party.AddressLine3 = text(address, "cbc:CitySubdivisionName") ?? party.AddressLine3;
        if (node.SelectSingleNode("cac:PartyIdentification/cbc:ID[@schemeID]", ns) is XmlElement id)
        {
            party.SpecifiedLegalOrganization ??= new LegalOrganization();
            party.SpecifiedLegalOrganization.ID = new GlobalID(null, id.InnerText.Trim());
            party.SpecifiedLegalOrganization.RegistrationTypeCode = id.GetAttribute("schemeID");
        }
    } // !_ReadParty()
} // !InvoiceDescriptorZatcaReader
