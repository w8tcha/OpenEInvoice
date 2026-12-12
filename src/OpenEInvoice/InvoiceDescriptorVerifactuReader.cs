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
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the first billing record of issue (RegistroAlta) of the Spanish VERI*FACTU system
/// </summary>
internal class InvoiceDescriptorVerifactuReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return (data.IndexOf(InvoiceDescriptorVerifactuWriter.InfoNs, StringComparison.Ordinal) >= 0)
            && Regex.IsMatch(data, "<(\\w+:)?RegistroAlta\\b", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("sf", InvoiceDescriptorVerifactuWriter.InfoNs);
        var record = doc.SelectSingleNode("//sf:RegistroAlta", ns) ?? throw new IllegalStreamException("The document holds no VERI*FACTU billing record of issue");

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => DateTime.TryParseExact(value, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var type = text(record, "sf:TipoFactura") ?? "F1";
        var total = number(record, "sf:ImporteTotal");
        var corrective = type.StartsWith("R", StringComparison.Ordinal);
        var sign = corrective && (total < 0m) ? -1m : 1m;

        var desc = InvoiceDescriptor.CreateInvoice(text(record, "sf:IDFactura/sf:NumSerieFactura"), date(text(record, "sf:IDFactura/sf:FechaExpedicionFactura")) ?? DateTime.MinValue, CurrencyCodes.EUR);
        desc.Profile = Profile.Comfort;
        desc.Type = !corrective ? InvoiceType.Invoice : sign < 0m ? InvoiceType.CreditNote : InvoiceType.DebitNote;
        desc.ActualDeliveryDate = date(text(record, "sf:FechaOperacion"));
        var description = text(record, "sf:DescripcionOperacion");
        if (description != null)
        {
            desc.AddNote(description);
        }
        foreach (XmlNode corrected in record.SelectNodes("sf:FacturasRectificadas/sf:IDFacturaRectificada", ns))
        {
            desc.AddInvoiceReferencedDocument(text(corrected, "sf:NumSerieFactura"), date(text(corrected, "sf:FechaExpedicionFactura")));
        }

        desc.Seller = new Party { Name = text(record, "sf:NombreRazonEmisor"), Country = CountryCodes.ES };
        if (text(record, "sf:IDFactura/sf:IDEmisorFactura") is { } sellerNif)
        {
            desc.AddSellerTaxRegistration(sellerNif, TaxRegistrationSchemeID.FC);
        }

        var recipient = record.SelectSingleNode("sf:Destinatarios/sf:IDDestinatario", ns);
        if (recipient != null)
        {
            desc.Buyer = new Party { Name = text(recipient, "sf:NombreRazon") };
            if (text(recipient, "sf:NIF") is { } buyerNif)
            {
                desc.Buyer.Country = CountryCodes.ES;
                desc.AddBuyerTaxRegistration(buyerNif, TaxRegistrationSchemeID.FC);
            }
            else
            {
                desc.Buyer.Country = text(recipient, "sf:IDOtro/sf:CodigoPais").StringToNullableEnum<CountryCodes>();
                var id = text(recipient, "sf:IDOtro/sf:ID");
                if (text(recipient, "sf:IDOtro/sf:IDType") == "02")
                {
                    desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.VA);
                }
                else if (id != null)
                {
                    desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, id) };
                }
            }
        }

        foreach (XmlNode detail in record.SelectNodes("sf:Desglose/sf:DetalleDesglose", ns))
        {
            var qualification = text(detail, "sf:CalificacionOperacion");
            var exemption = text(detail, "sf:OperacionExenta");
            var rate = number(detail, "sf:TipoImpositivo");
            var (category, percent) = (qualification, exemption) switch
            {
                ("S1", _) => (TaxCategoryCodes.S, rate),
                ("S2", _) => (TaxCategoryCodes.AE, 0m),
                ("N1" or "N2", _) => (TaxCategoryCodes.O, 0m),
                (_, "E2") => (TaxCategoryCodes.G, 0m),
                (_, "E5") => (TaxCategoryCodes.K, 0m),
                _ => (TaxCategoryCodes.E, 0m)
            };
            var basis = sign * number(detail, "sf:BaseImponibleOimporteNoSujeto");
            var tax = sign * number(detail, "sf:CuotaRepercutida");
            var line = desc.AddTradeLineItem((desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                description ?? string.Empty,
                netUnitPrice: basis,
                unitCode: QuantityCodes.C62,
                billedQuantity: 1m,
                lineTotalAmount: basis,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            if (exemption != null)
            {
                line.TaxExemptionReason = exemption;
            }
            desc.AddApplicableTradeTax(basis, percent, tax, TaxTypes.VAT, category, exemptionReason: exemption);
        }

        var lines = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        desc.SetTotals(lineTotalAmount: lines,
            taxBasisAmount: lines,
            taxTotalAmount: sign * number(record, "sf:CuotaTotal"),
            grandTotalAmount: sign * total,
            duePayableAmount: sign * total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorVerifactuReader
