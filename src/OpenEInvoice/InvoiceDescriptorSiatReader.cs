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
/// Reads the Bolivian SIAT factura compra-venta, electronic (signed or not) or computerised
/// </summary>
internal class InvoiceDescriptorSiatReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, "<factura(Electronica|Computarizada)CompraVenta\\b", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var header = doc.SelectSingleNode("/*[local-name()='facturaElectronicaCompraVenta' or local-name()='facturaComputarizadaCompraVenta']/cabecera")
            ?? throw new IllegalStreamException("The document is no SIAT factura compra-venta");

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal? number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

        var factor = 1m + (InvoiceDescriptorSiatWriter.VatRate / 100m);
        var issued = DateTime.TryParse(text(header, "fechaEmision"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : DateTime.MinValue;
        var desc = InvoiceDescriptor.CreateInvoice(text(header, "numeroFactura"), issued.Date, CurrencyCodes.BOB);
        desc.Profile = Profile.Comfort;
        desc.InvoiceIssueTime = issued.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        desc.Seller = new Party
        {
            Name = text(header, "razonSocialEmisor"),
            City = text(header, "municipio"),
            Street = text(header, "direccion"),
            Country = CountryCodes.BO
        };
        if (text(header, "nitEmisor") is { } nit)
        {
            desc.AddSellerTaxRegistration(nit, TaxRegistrationSchemeID.FC);
        }
        if (text(header, "telefono") is { } phone)
        {
            desc.SellerContact = new Contact { PhoneNo = phone };
        }

        desc.Buyer = new Party { Name = text(header, "nombreRazonSocial"), Country = CountryCodes.BO };
        var document = text(header, "numeroDocumento");
        if (text(header, "codigoTipoDocumentoIdentidad") == "5")
        {
            desc.AddBuyerTaxRegistration(document, TaxRegistrationSchemeID.FC);
        }
        else if (document != null)
        {
            desc.Buyer.ID = new GlobalID(null, document + (text(header, "complemento") is { } complement ? "-" + complement : string.Empty));
        }
        if ((text(header, "codigoCliente") is { } client) && (client != document))
        {
            desc.Buyer.ID ??= new GlobalID(null, client);
        }

        desc.PaymentMeans = new PaymentMeans
        {
            TypeCode = text(header, "codigoMetodoPago") switch
            {
                "1" => PaymentMeansTypeCodes.InCash,
                "2" => PaymentMeansTypeCodes.BankCard,
                "3" => PaymentMeansTypeCodes.Cheque,
                "7" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                _ => PaymentMeansTypeCodes.InstrumentNotDefined
            }
        };
        if (text(header, "numeroTarjeta") is { } card)
        {
            desc.PaymentMeans.FinancialCard = new FinancialCard { Id = card };
        }

        var activities = doc.SelectNodes("/*/detalle/actividadEconomica").Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(a => a.Length > 0).Distinct().ToList();
        desc.SellerActivityCode = activities.Count > 0 ? string.Join(", ", activities) : null;

        foreach (XmlNode row in doc.SelectNodes("/*/detalle"))
        {
            var quantity = number(row, "cantidad") ?? 0m;
            var price = number(row, "precioUnitario") ?? 0m;
            var subtotal = number(row, "subTotal") ?? Math.Round(price * quantity, 2, MidpointRounding.AwayFromZero);
            var unit = text(row, "unidadMedida");
            var code = InvoiceDescriptorSiatWriter.Units.Where(u => u.Value.ToString(CultureInfo.InvariantCulture) == unit).Select(u => (QuantityCodes?)u.Key).FirstOrDefault();
            var line = desc.AddTradeLineItem((desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture),
                text(row, "descripcion") ?? string.Empty,
                netUnitPrice: Math.Round(price / factor, 6, MidpointRounding.AwayFromZero),
                unitCode: code ?? QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: Math.Round(subtotal / factor, 2, MidpointRounding.AwayFromZero),
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: InvoiceDescriptorSiatWriter.VatRate);
            line.NetUnitPriceIncludingVAT = price;
            line.LineTotalAmountIncludingTax = subtotal;
            line.SellerAssignedID = text(row, "codigoProducto");
            if (text(row, "codigoProductoSin") is { } product)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, null, product);
            }
            if (number(row, "montoDescuento") is > 0m and var discount)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.BOB, Math.Round(price * quantity / factor, 2, MidpointRounding.AwayFromZero),
                    Math.Round(discount / factor, 2, MidpointRounding.AwayFromZero), "Descuento");
                var lineAllowances = line.GetSpecifiedTradeAllowances();
                lineAllowances[lineAllowances.Count - 1].AmountIncludingVAT = discount;
            }
        }

        var lineTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var allowances = 0m;
        if (number(header, "descuentoAdicional") is > 0m and var additional)
        {
            allowances = Math.Round(additional / factor, 2, MidpointRounding.AwayFromZero);
            var allowance = desc.AddTradeAllowance(lineTotal, CurrencyCodes.BOB, allowances, "Descuento adicional", TaxTypes.VAT, TaxCategoryCodes.S, InvoiceDescriptorSiatWriter.VatRate);
            allowance.AmountIncludingVAT = additional;
        }

        // the IVA is included in the total subject to IVA
        var total = number(header, "montoTotal") ?? 0m;
        var taxable = number(header, "montoTotalSujetoIva") ?? total;
        var vat = Math.Round(taxable * InvoiceDescriptorSiatWriter.VatRate / (100m + InvoiceDescriptorSiatWriter.VatRate), 2, MidpointRounding.AwayFromZero);
        desc.AddApplicableTradeTax(total - vat, InvoiceDescriptorSiatWriter.VatRate, vat, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetTotals(lineTotalAmount: lineTotal,
            allowanceTotalAmount: allowances != 0m ? allowances : null,
            taxBasisAmount: total - vat,
            taxTotalAmount: vat,
            grandTotalAmount: total,
            duePayableAmount: total - (number(header, "montoGiftCard") ?? 0m));
        return desc;
    } // !Load()
} // !InvoiceDescriptorSiatReader
