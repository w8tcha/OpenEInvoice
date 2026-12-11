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
/// Reads the electronic vouchers of the Ecuadorian SRI: factura, nota de crédito and nota de débito, also inside an autorizacion
/// </summary>
internal class InvoiceDescriptorSriReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, @"(<|&lt;)(factura|notaCredito|notaDebito)[\s>&]", RegexOptions.None, TimeSpan.FromSeconds(1))
            && Regex.IsMatch(data, @"(<|&lt;)infoTributaria[\s>&]", RegexOptions.None, TimeSpan.FromSeconds(1))
            && Regex.IsMatch(data, @"(<|&lt;)claveAcceso[\s>&]", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var root = doc.SelectSingleNode("//*[local-name()='factura' or local-name()='notaCredito' or local-name()='notaDebito'][*[local-name()='infoTributaria']]");
        if (root == null)
        {
            // an autorizacion carries the voucher as text in comprobante
            var embedded = doc.SelectSingleNode("//*[local-name()='comprobante']")?.InnerText;
            if (string.IsNullOrWhiteSpace(embedded))
            {
                throw new IllegalStreamException("The document contains no SRI voucher");
            }
            doc = new XmlDocument { XmlResolver = null };
            using (var source = new StringReader(embedded.Trim()))
            using (var xml = XmlReader.Create(source, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                doc.Load(xml);
            }
            root = doc.DocumentElement;
        }

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var tax = root.SelectSingleNode("infoTributaria");
        var kind = root.LocalName;
        var info = root.SelectSingleNode(kind switch
        {
            "notaCredito" => "infoNotaCredito",
            "notaDebito" => "infoNotaDebito",
            _ => "infoFactura"
        });
        var no = $"{text(tax, "estab")}-{text(tax, "ptoEmi")}-{text(tax, "secuencial")}";
        var desc = InvoiceDescriptor.CreateInvoice(no, date(info, "fechaEmision") ?? DateTime.MinValue, CurrencyCodes.USD);
        desc.Profile = Profile.Comfort;
        desc.Type = kind switch
        {
            "notaCredito" => InvoiceType.CreditNote,
            "notaDebito" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.UniversallyUniqueIdentifier = text(tax, "claveAcceso");
        desc.TestEnvironment = text(tax, "ambiente") == "1";

        desc.Seller = new Party
        {
            Name = text(tax, "razonSocial"),
            Street = text(info, "dirEstablecimiento") ?? text(tax, "dirMatriz"),
            Country = CountryCodes.EC
        };
        if (text(tax, "nombreComercial") is { } trading)
        {
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
        }
        if (text(tax, "ruc") is { } ruc)
        {
            desc.AddSellerTaxRegistration(ruc, TaxRegistrationSchemeID.FC);
        }

        var buyerType = text(info, "tipoIdentificacionComprador");
        var buyerId = text(info, "identificacionComprador");
        desc.Buyer = new Party
        {
            Name = text(info, "razonSocialComprador"),
            Street = text(info, "direccionComprador"),
            Country = buyerType == "08" ? null : CountryCodes.EC
        };
        switch (buyerType)
        {
            case "04":
            case "05":
                desc.AddBuyerTaxRegistration(buyerId, TaxRegistrationSchemeID.FC);
                break;
            case "06":
                desc.Buyer.ID = new GlobalID(null, buyerId);
                break;
            case "08":
                desc.AddBuyerTaxRegistration(buyerId, TaxRegistrationSchemeID.VA);
                break;
        }

        foreach (XmlNode field in root.SelectNodes("infoAdicional/campoAdicional"))
        {
            var name = field.Attributes?["nombre"]?.Value?.Trim() ?? string.Empty;
            var value = field.InnerText.Trim();
            if (value.Length == 0)
            {
                continue;
            }
            if (name.Equals("email", StringComparison.OrdinalIgnoreCase) || name.Equals("correo", StringComparison.OrdinalIgnoreCase))
            {
                desc.BuyerContact ??= new Contact();
                desc.BuyerContact.EmailAddress = value;
            }
            else if (name.StartsWith("tel", StringComparison.OrdinalIgnoreCase))
            {
                desc.BuyerContact ??= new Contact();
                desc.BuyerContact.PhoneNo = value;
            }
            else
            {
                desc.AddNote(name.Equals("nota", StringComparison.OrdinalIgnoreCase) ? value : name + ": " + value);
            }
        }

        if (kind != "factura")
        {
            if (kind == "notaCredito" && text(info, "motivo") is { } motivo)
            {
                desc.Notes.Insert(0, new Note(motivo, null, null));
            }
            desc.AddInvoiceReferencedDocument(text(info, "numDocModificado"), date(info, "fechaEmisionDocSustento"));
        }

        var payment = info?.SelectSingleNode("pagos/pago") ?? root.SelectSingleNode("infoNotaDebito/pagos/pago");
        if (payment != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = text(payment, "formaPago") switch
                {
                    "01" => PaymentMeansTypeCodes.InCash,
                    "16" => PaymentMeansTypeCodes.DebitCard,
                    "19" => PaymentMeansTypeCodes.CreditCard,
                    "15" => PaymentMeansTypeCodes.ClearingBetweenPartners,
                    _ => PaymentMeansTypeCodes.CreditTransferNonSEPA
                }
            };
            if ((int.TryParse(text(payment, "plazo"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var days)) && (days > 0) && desc.InvoiceDate.HasValue
                && (text(payment, "unidadTiempo")?.StartsWith("d", StringComparison.OrdinalIgnoreCase) ?? true))
            {
                desc.AddTradePaymentTerms(string.Empty, desc.InvoiceDate.Value.AddDays(days));
            }
        }

        static (TaxCategoryCodes Category, decimal Percent) vat(string code, decimal rate) => code switch
        {
            "0" => (TaxCategoryCodes.Z, 0m),
            "6" => (TaxCategoryCodes.O, 0m),
            "7" => (TaxCategoryCodes.E, 0m),
            _ => (TaxCategoryCodes.S, rate > 0m ? rate : InvoiceDescriptorSriWriter.VatRates.Where(r => r.Code == code).Select(r => r.Rate).FirstOrDefault())
        };

        if (kind == "notaDebito")
        {
            var taxes = info?.SelectSingleNode("impuestos/impuesto[codigo='2']");
            var (category, percent) = vat(text(taxes, "codigoPorcentaje"), number(taxes, "tarifa"));
            var i = 0;
            foreach (XmlNode reason in root.SelectNodes("motivos/motivo"))
            {
                i++;
                var value = number(reason, "valor");
                desc.AddTradeLineItem(i.ToString(CultureInfo.InvariantCulture), text(reason, "razon") ?? string.Empty, netUnitPrice: value, unitCode: QuantityCodes.C62,
                    billedQuantity: 1m, lineTotalAmount: value, taxType: TaxTypes.VAT, categoryCode: category, taxPercent: percent);
            }
        }
        else
        {
            var i = 0;
            foreach (XmlNode row in root.SelectNodes("detalles/detalle"))
            {
                i++;
                var rowTax = row.SelectSingleNode("impuestos/impuesto[codigo='2']");
                var (category, percent) = vat(text(rowTax, "codigoPorcentaje"), number(rowTax, "tarifa"));
                var discount = number(row, "descuento");
                var unit = text(row, "unidadMedida")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62;
                var line = desc.AddTradeLineItem(i.ToString(CultureInfo.InvariantCulture), text(row, "descripcion") ?? string.Empty,
                    description: row.SelectSingleNode("detallesAdicionales/detAdicional")?.Attributes?["valor"]?.Value,
                    netUnitPrice: number(row, "precioUnitario"),
                    unitCode: unit,
                    billedQuantity: number(row, "cantidad"),
                    lineTotalAmount: number(row, "precioTotalSinImpuesto"),
                    taxType: TaxTypes.VAT,
                    categoryCode: category,
                    taxPercent: percent);
                line.SellerAssignedID = text(row, "codigoPrincipal") ?? text(row, "codigoInterno");
                if ((text(row, "codigoAuxiliar") ?? text(row, "codigoAdicional")) is { } auxiliary)
                {
                    line.BuyerAssignedID = auxiliary;
                }
                if (discount != 0m)
                {
                    line.AddSpecifiedTradeAllowance(CurrencyCodes.USD, null, discount, null, null);
                }
            }
        }

        var totals = kind == "notaDebito" ? info?.SelectNodes("impuestos/impuesto") : info?.SelectNodes("totalConImpuestos/totalImpuesto");
        var taxTotal = 0m;
        foreach (XmlNode total in totals?.Cast<XmlNode>() ?? [])
        {
            var value = number(total, "valor");
            if (text(total, "codigo") != "2")
            {
                taxTotal += value;
                continue;
            }
            var (category, percent) = vat(text(total, "codigoPorcentaje"), number(total, "tarifa"));
            desc.AddApplicableTradeTax(number(total, "baseImponible"), percent, value, TaxTypes.VAT, category);
            taxTotal += value;
        }

        var grand = number(info, kind switch
        {
            "notaCredito" => "valorModificacion",
            "notaDebito" => "valorTotal",
            _ => "importeTotal"
        });
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            taxBasisAmount: number(info, "totalSinImpuestos"),
            taxTotalAmount: taxTotal,
            grandTotalAmount: grand,
            duePayableAmount: grand);
        return desc;
    } // !Load()
} // !InvoiceDescriptorSriReader
