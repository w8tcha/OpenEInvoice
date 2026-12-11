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
/// Reads the TicketBAI invoice of the Basque provinces, version 1.2
/// </summary>
internal class InvoiceDescriptorTicketBaiReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "<(\\w+:)?TicketBai\\b[^>]*urn:ticketbai:emision", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    private sealed class Group
    {
        public TaxCategoryCodes Category;
        public decimal Percent;
        public string Reason;
        public decimal Basis;
        public decimal Tax;
    }


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var root = doc.DocumentElement;
        if ((root == null) || (root.LocalName != "TicketBai") || (root.NamespaceURI != InvoiceDescriptorTicketBaiWriter.Ns))
        {
            throw new IllegalStreamException("The document is no TicketBAI invoice");
        }

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string day, string time = null) => DateTime.TryParseExact(day + " " + (time ?? "00:00:00"), "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        static string join(string series, string number) => series == null ? number : $"{series}/{number}";

        var header = root.SelectSingleNode("Factura/CabeceraFactura");
        var data = root.SelectSingleNode("Factura/DatosFactura");
        var total = number(data, "ImporteTotalFactura");
        var corrective = header?.SelectSingleNode("FacturaRectificativa") != null;
        var sign = corrective && (total < 0m) ? -1m : 1m;

        var desc = InvoiceDescriptor.CreateInvoice(join(text(header, "SerieFactura"), text(header, "NumFactura")),
            date(text(header, "FechaExpedicionFactura"), text(header, "HoraExpedicionFactura")) ?? DateTime.MinValue, CurrencyCodes.EUR);
        desc.Profile = Profile.Comfort;
        desc.Type = !corrective ? InvoiceType.Invoice : sign < 0m ? InvoiceType.CreditNote : InvoiceType.DebitNote;
        desc.ActualDeliveryDate = date(text(data, "FechaOperacion"));
        var description = text(data, "DescripcionFactura");
        if (description != null)
        {
            desc.AddNote(description);
        }
        foreach (XmlNode corrected in header.SelectNodes("FacturasRectificadasSustituidas/IDFacturaRectificadaSustituida"))
        {
            desc.AddInvoiceReferencedDocument(join(text(corrected, "SerieFactura"), text(corrected, "NumFactura")), date(text(corrected, "FechaExpedicionFactura")));
        }

        desc.Seller = new Party { Name = text(root, "Sujetos/Emisor/ApellidosNombreRazonSocial"), Country = CountryCodes.ES };
        if (text(root, "Sujetos/Emisor/NIF") is { } sellerNif)
        {
            desc.AddSellerTaxRegistration(sellerNif, TaxRegistrationSchemeID.FC);
        }
        var recipient = root.SelectSingleNode("Sujetos/Destinatarios/IDDestinatario");
        if (recipient != null)
        {
            desc.Buyer = new Party { Name = text(recipient, "ApellidosNombreRazonSocial"), Postcode = text(recipient, "CodigoPostal"), Street = text(recipient, "Direccion") };
            if (text(recipient, "NIF") is { } buyerNif)
            {
                desc.Buyer.Country = CountryCodes.ES;
                desc.AddBuyerTaxRegistration(buyerNif, TaxRegistrationSchemeID.FC);
            }
            else
            {
                desc.Buyer.Country = text(recipient, "IDOtro/CodigoPais").StringToNullableEnum<CountryCodes>();
                var id = text(recipient, "IDOtro/ID");
                if (text(recipient, "IDOtro/IDType") == "02")
                {
                    desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.VA);
                }
                else if (id != null)
                {
                    desc.Buyer.SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, id) };
                }
            }
        }

        // the breakdown, by invoice or by kind of operation
        var groups = new List<Group>();
        void add(TaxCategoryCodes category, decimal percent, string reason, decimal basis, decimal tax)
        {
            var group = groups.FirstOrDefault(g => (g.Category == category) && (g.Percent == percent) && (g.Reason == reason));
            if (group == null)
            {
                group = new Group { Category = category, Percent = percent, Reason = reason };
                groups.Add(group);
            }
            group.Basis += sign * basis;
            group.Tax += sign * tax;
        }
        foreach (XmlNode block in root.SelectNodes("Factura/TipoDesglose/DesgloseFactura | Factura/TipoDesglose/DesgloseTipoOperacion/*"))
        {
            foreach (XmlNode exempt in block.SelectNodes("Sujeta/Exenta/DetalleExenta"))
            {
                var cause = text(exempt, "CausaExencion");
                add(cause == "E2" ? TaxCategoryCodes.G : cause == "E5" ? TaxCategoryCodes.K : TaxCategoryCodes.E, 0m, cause, number(exempt, "BaseImponible"), 0m);
            }
            foreach (XmlNode taxed in block.SelectNodes("Sujeta/NoExenta/DetalleNoExenta"))
            {
                var reverse = text(taxed, "TipoNoExenta") == "S2";
                foreach (XmlNode vat in taxed.SelectNodes("DesgloseIVA/DetalleIVA"))
                {
                    add(reverse ? TaxCategoryCodes.AE : TaxCategoryCodes.S, reverse ? 0m : number(vat, "TipoImpositivo"), null, number(vat, "BaseImponible"), reverse ? 0m : number(vat, "CuotaImpuesto"));
                }
            }
            foreach (XmlNode notSubject in block.SelectNodes("NoSujeta/DetalleNoSujeta"))
            {
                add(TaxCategoryCodes.O, 0m, null, number(notSubject, "Importe"), 0m);
            }
        }

        var remaining = groups.ToDictionary(g => g, g => g.Basis);
        var details = data?.SelectNodes("DetallesFactura/IDDetalleFactura").Cast<XmlNode>().ToList() ?? [];
        foreach (var detail in details)
        {
            var quantity = Math.Abs(number(detail, "Cantidad"));
            var price = number(detail, "ImporteUnitario");
            var discount = sign * number(detail, "Descuento");
            var net = (quantity * price) - discount;
            var gross = sign * number(detail, "ImporteTotal");
            var rate = net != 0m ? ((gross / net) - 1m) * 100m : 0m;
            // the line takes the rate of the taxed group closest to its own, an untaxed line the group without tax whose remaining base it matches, else the first one
            var group = rate > 0.5m
                ? groups.Where(g => g.Category == TaxCategoryCodes.S).OrderBy(g => Math.Abs(g.Percent - rate)).FirstOrDefault()
                : groups.FirstOrDefault(g => (g.Category != TaxCategoryCodes.S) && (remaining[g] == Math.Round(net, 2, MidpointRounding.AwayFromZero)))
                    ?? groups.FirstOrDefault(g => (g.Category != TaxCategoryCodes.S) && (Math.Abs(remaining[g]) >= Math.Abs(Math.Round(net, 2, MidpointRounding.AwayFromZero))) && (remaining[g] != 0m))
                    ?? groups.FirstOrDefault(g => g.Category != TaxCategoryCodes.S);
            group ??= groups.FirstOrDefault() ?? new Group { Category = TaxCategoryCodes.S, Percent = 0m };
            if (remaining.ContainsKey(group))
            {
                remaining[group] -= Math.Round(net, 2, MidpointRounding.AwayFromZero);
            }
            var line = desc.AddTradeLineItem((desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(detail, "DescripcionDetalle") ?? string.Empty,
                netUnitPrice: price,
                unitCode: QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: Math.Round(net, 2, MidpointRounding.AwayFromZero),
                taxType: TaxTypes.VAT,
                categoryCode: group.Category,
                taxPercent: group.Percent);
            if (discount > 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, quantity * price, discount, "Descuento");
            }
            else if (discount < 0m)
            {
                line.AddSpecifiedTradeCharge(CurrencyCodes.EUR, quantity * price, -discount, "Recargo");
            }
            if (group.Reason != null)
            {
                line.TaxExemptionReason = group.Reason;
            }
        }
        if (details.Count == 0)
        {
            foreach (var group in groups)
            {
                var line = desc.AddTradeLineItem((desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture), description ?? string.Empty,
                    netUnitPrice: group.Basis, unitCode: QuantityCodes.C62, billedQuantity: 1m, lineTotalAmount: group.Basis,
                    taxType: TaxTypes.VAT, categoryCode: group.Category, taxPercent: group.Percent);
                line.TaxExemptionReason = group.Reason;
            }
        }

        foreach (var group in groups)
        {
            desc.AddApplicableTradeTax(group.Basis, group.Percent, group.Tax, TaxTypes.VAT, group.Category, exemptionReason: group.Reason);
        }
        var basisTotal = groups.Sum(g => g.Basis);
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: basisTotal,
            taxTotalAmount: groups.Sum(g => g.Tax),
            grandTotalAmount: sign * total,
            duePayableAmount: sign * total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorTicketBaiReader
