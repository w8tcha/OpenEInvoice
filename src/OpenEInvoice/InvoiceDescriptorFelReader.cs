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
/// Reads the Guatemalan electronic tax document (DTE, FEL) of the SAT, also a certified one
/// </summary>
internal class InvoiceDescriptorFelReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorFelWriter.Ns, StringComparison.Ordinal) >= 0
            && data.IndexOf("GTDocumento", StringComparison.Ordinal) >= 0;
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
        ns.AddNamespace("dte", InvoiceDescriptorFelWriter.Ns);
        ns.AddNamespace("cno", InvoiceDescriptorFelWriter.NsNote);
        var dte = doc.SelectSingleNode("//dte:SAT/dte:DTE", ns);
        var data = dte?.SelectSingleNode("dte:DatosEmision", ns);
        if (data == null)
        {
            throw new IllegalStreamException("The document contains no DTE");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.Value ?? node?.SelectSingleNode(xpath, ns)?.InnerText;
            value = value?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => (value?.Length >= 10) && DateTime.TryParseExact(value.Substring(0, Math.Min(19, value.Length)), value.Length >= 19 ? "yyyy-MM-dd'T'HH:mm:ss" : "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var general = data.SelectSingleNode("dte:DatosGenerales", ns);
        var type = text(general, "@Tipo") ?? "FACT";
        var currency = text(general, "@CodigoMoneda")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.GTQ;
        var certification = dte.SelectSingleNode("dte:Certificacion", ns);
        var series = text(certification, "dte:NumeroAutorizacion/@Serie");
        var no = text(certification, "dte:NumeroAutorizacion/@Numero");
        var desc = InvoiceDescriptor.CreateInvoice(series != null && no != null ? $"{series}-{no}" : string.Empty,
            date(text(general, "@FechaHoraEmision")) ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = type switch
        {
            "NCRE" => InvoiceType.CreditNote,
            "NDEB" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.UniversallyUniqueIdentifier = text(certification, "dte:NumeroAutorizacion");

        var issuer = data.SelectSingleNode("dte:Emisor", ns);
        desc.Seller = _Party(issuer?.SelectSingleNode("dte:DireccionEmisor", ns), text);
        desc.Seller.Name = text(issuer, "@NombreEmisor");
        desc.Seller.BranchID = text(issuer, "@CodigoEstablecimiento");
        if ((text(issuer, "@NombreComercial") is { } trading) && (trading != desc.Seller.Name))
        {
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
        }
        if (text(issuer, "@NITEmisor") is { } nit)
        {
            desc.AddSellerTaxRegistration(nit, TaxRegistrationSchemeID.FC);
        }
        if (text(issuer, "@CorreoEmisor") is { } sellerMail)
        {
            desc.SellerContact = new Contact { EmailAddress = sellerMail };
        }

        var receiver = data.SelectSingleNode("dte:Receptor", ns);
        if (receiver != null)
        {
            desc.Buyer = _Party(receiver.SelectSingleNode("dte:DireccionReceptor", ns), text);
            desc.Buyer.Name = text(receiver, "@NombreReceptor");
            var id = text(receiver, "@IDReceptor");
            switch (text(receiver, "@TipoEspecial"))
            {
                case "CUI":
                    desc.Buyer.ID = new GlobalID(null, id);
                    break;
                case "EXT":
                    desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.VA);
                    break;
                default:
                    if ((id != null) && (id != "CF"))
                    {
                        desc.AddBuyerTaxRegistration(id, TaxRegistrationSchemeID.FC);
                    }
                    break;
            }
            if (text(receiver, "@CorreoReceptor") is { } buyerMail)
            {
                desc.BuyerContact = new Contact { EmailAddress = buyerMail };
            }
        }

        var phrases = data.SelectNodes("dte:Frases/dte:Frase", ns).Cast<XmlNode>().Select(f => $"{text(f, "@TipoFrase")}-{text(f, "@CodigoEscenario")}").ToList();
        if (phrases.Count > 0)
        {
            desc.BusinessProcess = string.Join(" ", phrases);
        }

        var small = (type == "FPEQ") || (text(issuer, "@AfiliacionIVA") == "PEQ");
        var factor = 1m + (InvoiceDescriptorFelWriter.VatRate / 100m);
        decimal exemptBasis = 0m, taxableBasis = 0m, vatTotal = 0m;
        foreach (XmlNode row in data.SelectNodes("dte:Items/dte:Item", ns))
        {
            var vat = row.SelectSingleNode("dte:Impuestos/dte:Impuesto[dte:NombreCorto='IVA']", ns);
            var exempt = (vat == null) || (text(vat, "dte:CodigoUnidadGravable") != "1");
            var divisor = exempt ? 1m : factor;
            var total = number(row, "dte:Total");
            var net = vat != null && text(vat, "dte:MontoGravable") != null ? number(vat, "dte:MontoGravable") : total / divisor;
            var unit = text(row, "dte:UnidadMedida")?.ToUpperInvariant() switch
            {
                "UNI" or "UN" or "UND" => QuantityCodes.C62,
                "KG" => QuantityCodes.KGM,
                "LT" => QuantityCodes.LTR,
                "M" => QuantityCodes.MTR,
                "HR" => QuantityCodes.HUR,
                { } code => code.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                _ => QuantityCodes.C62
            };
            var line = desc.AddTradeLineItem(text(row, "@NumeroLinea"), text(row, "dte:Descripcion") ?? string.Empty,
                netUnitPrice: Math.Round(number(row, "dte:PrecioUnitario") / divisor, 10, MidpointRounding.AwayFromZero),
                unitCode: unit,
                billedQuantity: number(row, "dte:Cantidad"),
                lineTotalAmount: Math.Round(net, 2, MidpointRounding.AwayFromZero),
                taxType: TaxTypes.VAT,
                categoryCode: exempt ? (vat == null && small ? TaxCategoryCodes.O : TaxCategoryCodes.E) : TaxCategoryCodes.S,
                taxPercent: exempt ? 0m : InvoiceDescriptorFelWriter.VatRate);
            var discount = number(row, "dte:Descuento") + number(row, "dte:OtrosDescuento");
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, null, Math.Round(discount / divisor, 2, MidpointRounding.AwayFromZero), null, null);
            }
            if (exempt)
            {
                exemptBasis += net;
            }
            else
            {
                taxableBasis += net;
                vatTotal += number(vat, "dte:MontoImpuesto");
            }
        }

        var note = data.SelectSingleNode("dte:Complementos/dte:Complemento/cno:ReferenciasNota", ns);
        if (note != null)
        {
            desc.AddInvoiceReferencedDocument($"{text(note, "@SerieDocumentoOrigen")}-{text(note, "@NumeroDocumentoOrigen")}", date(text(note, "@FechaEmisionDocumentoOrigen")));
            var added = desc.GetInvoiceReferencedDocuments();
            added[added.Count - 1].UniversallyUniqueIdentifier = text(note, "@NumeroAutorizacionDocumentoOrigen");
            if (text(note, "@MotivoAjuste") is { } reason)
            {
                desc.AddNote(reason);
            }
        }

        exemptBasis = Math.Round(exemptBasis, 2, MidpointRounding.AwayFromZero);
        taxableBasis = Math.Round(taxableBasis, 2, MidpointRounding.AwayFromZero);
        vatTotal = Math.Round(vatTotal, 2, MidpointRounding.AwayFromZero);
        if (exemptBasis != 0m)
        {
            desc.AddApplicableTradeTax(exemptBasis, 0m, 0m, TaxTypes.VAT, small ? TaxCategoryCodes.O : TaxCategoryCodes.E);
        }
        if ((taxableBasis != 0m) || (vatTotal != 0m))
        {
            desc.AddApplicableTradeTax(taxableBasis, InvoiceDescriptorFelWriter.VatRate, vatTotal, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        var grandTotal = number(data, "dte:Totales/dte:GranTotal");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: exemptBasis + taxableBasis,
            taxTotalAmount: vatTotal,
            grandTotalAmount: grandTotal,
            duePayableAmount: grandTotal);
        return desc;
    } // !Load()


    private static Party _Party(XmlNode address, Func<XmlNode, string, string> text)
    {
        var postcode = text(address, "dte:CodigoPostal");
        return new Party
        {
            Street = text(address, "dte:Direccion"),
            Postcode = postcode == "0" ? null : postcode,
            City = text(address, "dte:Municipio"),
            CountrySubdivisionName = text(address, "dte:Departamento"),
            Country = text(address, "dte:Pais")?.StringToNullableEnum<CountryCodes>() ?? CountryCodes.GT
        };
    } // !_Party()
} // !InvoiceDescriptorFelReader
