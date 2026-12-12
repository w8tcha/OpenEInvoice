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
/// Reads the Mexican e-invoice CFDI 4.0 and 3.3 (invoices and credit notes, signed and stamped or not)
/// </summary>
internal class InvoiceDescriptorCfdiReader : IInvoiceDescriptorReader
{
#pragma warning disable S5332 // namespace identifiers, not URLs
    private const string _Cfdi33 = "http://www.sat.gob.mx/cfd/3";
    private const string _Stamp = "http://www.sat.gob.mx/TimbreFiscalDigital";
#pragma warning restore S5332


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.Contains("Comprobante") && (data.Contains("\"" + InvoiceDescriptorCfdiWriter.Namespace + "\"") || data.Contains("\"" + _Cfdi33 + "\""));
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
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("cfdi", root.NamespaceURI);
        ns.AddNamespace("tfd", _Stamp);

        static string attribute(XmlNode node, string name)
        {
            var value = (node as XmlElement)?.GetAttribute(name)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        static decimal? number(XmlNode node, string name) => decimal.TryParse(attribute(node, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

        var type = attribute(root, "TipoDeComprobante");
        if (type is not ("I" or "E" or "P"))
        {
            throw new UnsupportedException($"Only CFDI of type I (ingreso), E (egreso) and P (pago) are read, not {type}.");
        }
        var relations = root.SelectNodes("cfdi:CfdiRelacionados", ns).Cast<XmlNode>().ToList();
        var relation = relations.Select(r => attribute(r, "TipoRelacion")).FirstOrDefault(r => r != null);
        var currency = attribute(root, "Moneda")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.MXN;
        var issued = attribute(root, "Fecha") ?? string.Empty;
        DateTime? date = DateTime.TryParseExact(issued.Length >= 10 ? issued.Substring(0, 10) : issued, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        var desc = InvoiceDescriptor.CreateInvoice((attribute(root, "Serie") ?? string.Empty) + (attribute(root, "Folio") ?? string.Empty), date ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = type == "E" ? InvoiceType.CreditNote : relation switch { "02" => InvoiceType.DebitNote, "04" => InvoiceType.Correction, _ => InvoiceType.Invoice };
        if (issued.Length == 19)
        {
            desc.InvoiceIssueTime = issued.Substring(11);
        }
        if (string.IsNullOrEmpty(desc.InvoiceNo))
        {
            desc.InvoiceNo = root.SelectSingleNode("cfdi:Complemento/tfd:TimbreFiscalDigital/@UUID", ns)?.Value ?? string.Empty;
        }
        desc.SellerCertificateNumber = attribute(root, "NoCertificado");
        desc.SellerCertificate = attribute(root, "Certificado");
        if (currency != CurrencyCodes.MXN && number(root, "TipoCambio") is { } exchangeRate)
        {
            desc.TaxCurrency = CurrencyCodes.MXN;
            desc.TaxExchangeRate = exchangeRate;
        }
        foreach (XmlNode related in root.SelectNodes("cfdi:CfdiRelacionados/cfdi:CfdiRelacionado", ns))
        {
            desc.AddInvoiceReferencedDocument(attribute(related, "UUID"));
        }

        // parties
        var issuer = root.SelectSingleNode("cfdi:Emisor", ns);
        desc.Seller = new Party { Name = attribute(issuer, "Nombre"), Postcode = attribute(root, "LugarExpedicion"), Country = CountryCodes.MX };
        if (attribute(issuer, "Rfc") != null)
        {
            desc.AddSellerTaxRegistration(attribute(issuer, "Rfc"), TaxRegistrationSchemeID.VA);
        }
        desc.SellerTaxRegime = attribute(issuer, "RegimenFiscal");
        var receiver = root.SelectSingleNode("cfdi:Receptor", ns);
        var buyerRfc = attribute(receiver, "Rfc");
        var foreign = buyerRfc is InvoiceDescriptorCfdiWriter.ForeignRfc;
        desc.Buyer = new Party
        {
            Name = attribute(receiver, "Nombre"),
            Postcode = foreign || (buyerRfc == "XAXX010101000") ? null : attribute(receiver, "DomicilioFiscalReceptor"),
            Country = foreign ? InvoiceDescriptorFacturaeWriter.Alpha2(attribute(receiver, "ResidenciaFiscal")) : CountryCodes.MX
        };
        if (foreign)
        {
            if (attribute(receiver, "NumRegIdTrib") != null)
            {
                desc.AddBuyerTaxRegistration(attribute(receiver, "NumRegIdTrib"), TaxRegistrationSchemeID.VA);
            }
        }
        else if (buyerRfc != null)
        {
            desc.AddBuyerTaxRegistration(buyerRfc, TaxRegistrationSchemeID.VA);
        }
        desc.BuyerTaxRegime = attribute(receiver, "RegimenFiscalReceptor");
        desc.BuyerInvoiceUse = attribute(receiver, "UsoCFDI");

        if (type == "P")
        {
            // payment receipt: the payments of the supplement Pagos 2.0, no lines
            ns.AddNamespace("pago20", InvoiceDescriptorCfdiWriter.PaymentNamespace);
            foreach (XmlNode node in root.SelectNodes("cfdi:Complemento/pago20:Pagos/pago20:Pago", ns))
            {
                var currencyP = attribute(node, "MonedaP")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.MXN;
                var payment = new ReceivedPayment
                {
                    Date = DateTime.TryParseExact(attribute(node, "FechaPago"), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var paid) ? paid : DateTime.MinValue,
                    TypeCode = _Means(attribute(node, "FormaDePagoP")) ?? PaymentMeansTypeCodes.InstrumentNotDefined,
                    Currency = currencyP,
                    ExchangeRate = currencyP == CurrencyCodes.MXN ? null : number(node, "TipoCambioP"),
                    Amount = number(node, "Monto"),
                    OperationNo = attribute(node, "NumOperacion"),
                    PayerBankTaxId = attribute(node, "RfcEmisorCtaOrd"),
                    PayerBankName = attribute(node, "NomBancoOrdExt"),
                    PayerAccount = attribute(node, "CtaOrdenante"),
                    PayeeBankTaxId = attribute(node, "RfcEmisorCtaBen"),
                    PayeeAccount = attribute(node, "CtaBeneficiario")
                };
                foreach (XmlNode related in node.SelectNodes("pago20:DoctoRelacionado", ns))
                {
                    var document = new PaidDocument
                    {
                        ID = attribute(related, "IdDocumento"),
                        Series = attribute(related, "Serie"),
                        InvoiceNo = attribute(related, "Folio"),
                        Currency = attribute(related, "MonedaDR")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.MXN,
                        Equivalence = number(related, "EquivalenciaDR"),
                        Instalment = int.TryParse(attribute(related, "NumParcialidad"), NumberStyles.None, CultureInfo.InvariantCulture, out var instalment) ? instalment : 1,
                        PreviousBalance = number(related, "ImpSaldoAnt") ?? 0m,
                        PaidAmount = number(related, "ImpPagado") ?? 0m
                    };
                    foreach (XmlNode tax in related.SelectNodes("pago20:ImpuestosDR/pago20:RetencionesDR/pago20:RetencionDR | pago20:ImpuestosDR/pago20:TrasladosDR/pago20:TrasladoDR", ns))
                    {
                        var factor = attribute(tax, "TipoFactorDR");
                        var rate = number(tax, "TasaOCuotaDR");
                        document.Taxes.Add(new PaidDocumentTax
                        {
                            TypeCode = attribute(tax, "ImpuestoDR") switch { "001" => TaxTypes.IND, "003" => TaxTypes.EXC, _ => TaxTypes.VAT },
                            CategoryCode = factor == "Exento" ? TaxCategoryCodes.E : ((rate ?? 0m) == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S),
                            Percent = factor == "Tasa" ? rate * 100m : null,
                            PerUnitAmount = factor == "Cuota" ? rate : null,
                            BasisAmount = number(tax, "BaseDR") ?? 0m,
                            TaxAmount = number(tax, "ImporteDR"),
                            Withheld = tax.LocalName == "RetencionDR"
                        });
                    }
                    payment.Documents.Add(document);
                }
                desc.ReceivedPayments.Add(payment);
            }
            return desc;
        }

        // lines
        var rowNumber = 0;
        decimal lineTotal = 0m;
        foreach (XmlNode concept in root.SelectNodes("cfdi:Conceptos/cfdi:Concepto", ns))
        {
            rowNumber++;
            var amount = number(concept, "Importe") ?? 0m;
            var discount = number(concept, "Descuento") ?? 0m;
            var vat = concept.SelectSingleNode("cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado[@Impuesto='002']", ns);
            var category = _Category(attribute(vat, "TipoFactor"), number(vat, "TasaOCuota"));
            var name = attribute(concept, "Descripcion") ?? string.Empty;
            var line = desc.AddTradeLineItem(rowNumber.ToString(CultureInfo.InvariantCulture), name,
                netUnitPrice: number(concept, "ValorUnitario") ?? 0m,
                unitCode: attribute(concept, "ClaveUnidad")?.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                billedQuantity: number(concept, "Cantidad") ?? 1m,
                lineTotalAmount: amount - discount,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: (number(vat, "TasaOCuota") ?? 0m) * 100m,
                sellerAssignedID: attribute(concept, "NoIdentificacion") ?? string.Empty);
            if (attribute(concept, "ClaveProdServ") is { } productCode)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.TST, null, productCode);
            }
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, amount, discount, null, null);
            }
            foreach (XmlNode tax in concept.SelectNodes("cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado[@Impuesto!='002'] | cfdi:Impuestos/cfdi:Retenciones/cfdi:Retencion", ns))
            {
                var cuota = attribute(tax, "TipoFactor") == "Cuota";
                line.AdditionalTaxes.Add(new TradeLineItemTax
                {
                    TypeCode = attribute(tax, "Impuesto") switch { "001" => TaxTypes.IND, "002" => TaxTypes.VAT, _ => TaxTypes.EXC },
                    CategoryCode = TaxCategoryCodes.S,
                    Percent = cuota ? null : number(tax, "TasaOCuota") * 100m,
                    PerUnitAmount = cuota ? number(tax, "TasaOCuota") : null,
                    TaxAmount = number(tax, "Importe"),
                    Withheld = tax.LocalName == "Retencion"
                });
            }
            lineTotal += amount - discount;
        }

        // VAT breakdown and other transferred taxes
        foreach (XmlNode tax in root.SelectNodes("cfdi:Impuestos/cfdi:Traslados/cfdi:Traslado", ns))
        {
            var isVat = attribute(tax, "Impuesto") == "002";
            var rate = number(tax, "TasaOCuota");
            desc.AddApplicableTradeTax(number(tax, "Base") ?? 0m, attribute(tax, "TipoFactor") == "Cuota" ? 0m : (rate ?? 0m) * 100m, number(tax, "Importe") ?? 0m,
                isVat ? TaxTypes.VAT : TaxTypes.EXC, isVat ? _Category(attribute(tax, "TipoFactor"), rate) : TaxCategoryCodes.S);
        }
        if (!desc.Taxes.Any() && desc.GetTradeLineItems().All(l => l.TaxCategoryCode == TaxCategoryCodes.O))
        {
            desc.AddApplicableTradeTax(lineTotal, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.O);
        }

        // payment
        var means = _Means(attribute(root, "FormaPago"));
        if (means.HasValue)
        {
            desc.SetPaymentMeans(means.Value);
        }
        if (attribute(root, "CondicionesDePago") is { } conditions)
        {
            desc.AddTradePaymentTerms(conditions);
        }

        // totals; withholdings reduce the amount payable (Total) below the invoice total
        var subTotal = number(root, "SubTotal") ?? 0m;
        var totalDiscount = number(root, "Descuento") ?? 0m;
        var transferred = number(root.SelectSingleNode("cfdi:Impuestos", ns), "TotalImpuestosTrasladados") ?? 0m;
        var grandTotal = subTotal - totalDiscount + transferred;
        desc.SetTotals(lineTotalAmount: lineTotal,
            taxBasisAmount: subTotal - totalDiscount,
            taxTotalAmount: transferred,
            grandTotalAmount: grandTotal,
            duePayableAmount: number(root, "Total") ?? grandTotal);
        return desc;
    } // !Load()


    /// <summary>
    /// Means of payment of a SAT payment form (c_FormaPago), null for unknown forms and 99 (to be defined)
    /// </summary>
    private static PaymentMeansTypeCodes? _Means(string form) => form switch
    {
        "01" => PaymentMeansTypeCodes.InCash,
        "02" => PaymentMeansTypeCodes.Cheque,
        "03" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
        "04" => PaymentMeansTypeCodes.CreditCard,
        "28" => PaymentMeansTypeCodes.DebitCard,
        "17" => PaymentMeansTypeCodes.ClearingBetweenPartners,
        _ => null
    };


    /// <summary>
    /// VAT category of an IVA transfer: Exento is E, a rate of 0 is Z, a missing transfer is O (not subject to tax)
    /// </summary>
    private static TaxCategoryCodes _Category(string factor, decimal? rate) => factor switch
    {
        null => TaxCategoryCodes.O,
        "Exento" => TaxCategoryCodes.E,
        _ => (rate ?? 0m) == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S
    };
} // !InvoiceDescriptorCfdiReader
