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
/// Reads the electronic vouchers of the Costa Rican Ministerio de Hacienda (version 4.4): factura, tiquete, nota de crédito and nota de débito
/// </summary>
internal class InvoiceDescriptorHaciendaCRReader : IInvoiceDescriptorReader
{
    private static readonly string[] _Roots = ["FacturaElectronica", "TiqueteElectronico", "NotaCreditoElectronica", "NotaDebitoElectronica"];


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorHaciendaCRWriter.NsBase, StringComparison.Ordinal) >= 0
            && _Roots.Any(r => data.IndexOf("<" + r, StringComparison.Ordinal) >= 0 || data.IndexOf(":" + r + " ", StringComparison.Ordinal) >= 0);
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var root = doc.DocumentElement;
        if ((root == null) || (Array.IndexOf(_Roots, root.LocalName) < 0))
        {
            throw new IllegalStreamException("The document is no Hacienda voucher");
        }
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("h", root.NamespaceURI);

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        DateTime? date(XmlNode node, string xpath)
        {
            var value = text(node, xpath);
            if (value == null)
            {
                return null;
            }
            // the local date and time of the voucher, without its offset
            return DateTime.TryParseExact(value.Length >= 19 ? value.Substring(0, 19) : value, ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var result) ? result : null;
        }

        var consecutive = text(root, "h:NumeroConsecutivo");
        var type = consecutive?.Length == 20 ? consecutive.Substring(8, 2) : root.LocalName switch
        {
            "NotaDebitoElectronica" => "02",
            "NotaCreditoElectronica" => "03",
            "TiqueteElectronico" => "04",
            _ => "01"
        };
        var summary = root.SelectSingleNode("h:ResumenFactura", ns);
        var currency = text(summary, "h:CodigoTipoMoneda/h:CodigoMoneda")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.CRC;
        var desc = InvoiceDescriptor.CreateInvoice(consecutive, date(root, "h:FechaEmision") ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = root.LocalName switch
        {
            "NotaCreditoElectronica" => InvoiceType.CreditNote,
            "NotaDebitoElectronica" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.BusinessProcess = type == "04" ? "04" : null;
        desc.UniversallyUniqueIdentifier = text(root, "h:Clave");
        desc.SellerActivityCode = text(root, "h:CodigoActividadEmisor");
        if (currency != CurrencyCodes.CRC)
        {
            desc.TaxExchangeRate = number(summary, "h:CodigoTipoMoneda/h:TipoCambio");
        }
        if (text(root, "h:ProveedorSistemas") is { } provider)
        {
            desc.IssuingSoftware = new IssuingSoftware { ProviderID = provider };
        }

        Party party(XmlNode node)
        {
            var location = node?.SelectSingleNode("h:Ubicacion", ns);
            var result = new Party
            {
                Name = text(node, "h:Nombre"),
                Street = text(location, "h:OtrasSenas") ?? text(node, "h:OtrasSenasExtranjero"),
                Postcode = location == null ? null : text(location, "h:Provincia") + text(location, "h:Canton") + text(location, "h:Distrito"),
                Country = text(node, "h:Identificacion/h:Tipo") == "05" ? null : CountryCodes.CR
            };
            if (text(node, "h:NombreComercial") is { } trading)
            {
                result.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
            }
            return result;
        }

        var issuer = root.SelectSingleNode("h:Emisor", ns);
        desc.Seller = party(issuer);
        if (text(issuer, "h:Identificacion/h:Numero") is { } sellerId)
        {
            desc.AddSellerTaxRegistration(sellerId, TaxRegistrationSchemeID.FC);
        }
        if (text(issuer, "h:CorreoElectronico") is { } sellerMail)
        {
            desc.SellerContact = new Contact { EmailAddress = sellerMail };
        }

        var receiver = root.SelectSingleNode("h:Receptor", ns);
        if (receiver != null)
        {
            desc.Buyer = party(receiver);
            if (text(receiver, "h:Identificacion/h:Numero") is { } buyerId)
            {
                desc.AddBuyerTaxRegistration(buyerId, text(receiver, "h:Identificacion/h:Tipo") == "05" ? TaxRegistrationSchemeID.VA : TaxRegistrationSchemeID.FC);
            }
            if (text(receiver, "h:CorreoElectronico") is { } buyerMail)
            {
                desc.BuyerContact = new Contact { EmailAddress = buyerMail };
            }
        }

        if ((text(root, "h:CondicionVenta") == "02") && int.TryParse(text(root, "h:PlazoCredito"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) && desc.InvoiceDate.HasValue)
        {
            desc.AddTradePaymentTerms(string.Empty, desc.InvoiceDate.Value.Date.AddDays(days));
        }
        var method = text(summary, "h:MedioPago/h:TipoMedioPago");
        if (method != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = method switch
                {
                    "01" => PaymentMeansTypeCodes.InCash,
                    "02" => PaymentMeansTypeCodes.BankCard,
                    "03" => PaymentMeansTypeCodes.Cheque,
                    "04" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }

        var rateCodes = new System.Collections.Generic.Dictionary<TradeLineItem, string>();
        foreach (XmlNode row in root.SelectNodes("h:DetalleServicio/h:LineaDetalle", ns))
        {
            var rate = number(row, "h:Impuesto[h:Codigo='01']/h:Tarifa");
            var rateCode = text(row, "h:Impuesto[h:Codigo='01']/h:CodigoTarifaIVA");
            var category = rateCode switch
            {
                "10" => TaxCategoryCodes.E,
                _ when rate == 0m => TaxCategoryCodes.Z,
                _ => TaxCategoryCodes.S
            };
            var unit = text(row, "h:UnidadMedida") switch
            {
                "Sp" or "Spe" => QuantityCodes.E48,
                "h" => QuantityCodes.HUR,
                "Min" => QuantityCodes.MIN,
                "Kg" => QuantityCodes.KGM,
                "L" => QuantityCodes.LTR,
                "Otros" => text(row, "h:UnidadMedidaComercial")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                _ => QuantityCodes.C62
            };
            var line = desc.AddTradeLineItem(text(row, "h:NumeroLinea"), text(row, "h:Detalle") ?? string.Empty,
                netUnitPrice: number(row, "h:PrecioUnitario"),
                unitCode: unit,
                billedQuantity: number(row, "h:Cantidad"),
                lineTotalAmount: number(row, "h:SubTotal"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: category == TaxCategoryCodes.S ? rate : 0m);
            if (text(row, "h:CodigoCABYS") is { } cabys)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, cabys, "CABYS");
            }
            line.SellerAssignedID = text(row, "h:CodigoComercial[h:Tipo='01']/h:Codigo");
            rateCodes[line] = rateCode;
            foreach (XmlNode discount in row.SelectNodes("h:Descuento", ns))
            {
                line.AddSpecifiedTradeAllowance(currency, null, number(discount, "h:MontoDescuento"), null, text(discount, "h:NaturalezaDescuento"));
            }
        }

        foreach (XmlNode charge in root.SelectNodes("h:OtrosCargos", ns))
        {
            var percentage = text(charge, "h:PorcentajeOC") != null ? number(charge, "h:PorcentajeOC") : (decimal?)null;
            desc.AddTradeCharge(null, currency, number(charge, "h:MontoCargo"), percentage, text(charge, "h:Detalle"), TaxTypes.VAT, TaxCategoryCodes.O, 0m);
        }

        foreach (XmlNode reference in root.SelectNodes("h:InformacionReferencia", ns))
        {
            var referenced = text(reference, "h:TipoDocIR");
            if (referenced is not ("01" or "02" or "03" or "04") || (text(reference, "h:Numero") == null))
            {
                continue;
            }
            desc.AddInvoiceReferencedDocument(text(reference, "h:Numero"), date(reference, "h:FechaEmisionIR"));
            var added = desc.GetInvoiceReferencedDocuments();
            added[added.Count - 1].TypeCode = referenced switch
            {
                "03" => InvoiceType.CreditNote,
                "02" => InvoiceType.DebitNote,
                _ => InvoiceType.Invoice
            };
            if (desc.Type != InvoiceType.Invoice)
            {
                desc.CreditNoteReasonCode = text(reference, "h:Codigo");
                if ((text(reference, "h:Razon") is { } reason) && (desc.Notes.Count == 0))
                {
                    desc.AddNote(reason);
                }
            }
        }
        foreach (XmlNode other in root.SelectNodes("h:Otros/h:OtroTexto", ns))
        {
            if (other.InnerText.Trim().Length > 0)
            {
                desc.AddNote(other.InnerText.Trim());
            }
        }

        foreach (XmlNode breakdown in summary?.SelectNodes("h:TotalDesgloseImpuesto[h:Codigo='01']", ns)?.Cast<XmlNode>() ?? [])
        {
            var code = text(breakdown, "h:CodigoTarifaIVA");
            var lines = rateCodes.Where(r => r.Value == code).Select(r => r.Key).ToList();
            var first = lines.FirstOrDefault();
            desc.AddApplicableTradeTax(lines.Sum(l => l.LineTotalAmount ?? 0m), first?.TaxPercent ?? 0m, number(breakdown, "h:TotalMontoImpuesto"), TaxTypes.VAT,
                first?.TaxCategoryCode ?? (code == "10" ? TaxCategoryCodes.E : TaxCategoryCodes.S));
        }

        var total = number(summary, "h:TotalComprobante");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            chargeTotalAmount: number(summary, "h:TotalOtrosCargos"),
            taxBasisAmount: number(summary, "h:TotalVentaNeta"),
            taxTotalAmount: number(summary, "h:TotalImpuesto"),
            grandTotalAmount: total,
            duePayableAmount: total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorHaciendaCRReader
