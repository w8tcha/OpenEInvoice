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
/// Writes the Mexican e-invoice CFDI 4.0 (Comprobante Fiscal Digital por Internet) before signing and stamping
/// </summary>
internal class InvoiceDescriptorCfdiWriter : IInvoiceDescriptorWriter
{
#pragma warning disable S5332 // namespace identifiers, not URLs
    internal const string Namespace = "http://www.sat.gob.mx/cfd/4";
    private const string _SchemaLocation = "http://www.sat.gob.mx/cfd/4 http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd";
#pragma warning restore S5332
    internal const string ForeignRfc = "XEXX010101000";
    internal const string GenericProductCode = "01010101";
    private static readonly Regex _Rfc = new("^[A-Z&Ñ]{3,4}[0-9]{2}(0[1-9]|1[012])(0[1-9]|[12][0-9]|3[01])[A-Z0-9]{2}[0-9A]$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _PostalCode = new("^[0-9]{5}$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex _Uuid = new("^[a-fA-F0-9]{8}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{4}-[a-fA-F0-9]{12}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private XmlWriter _Writer;


    /// <summary>
    /// A tax of one CFDI concept (Traslado or Retencion)
    /// </summary>
    internal sealed class ConceptTax
    {
        public string Tax;      // c_Impuesto: 001 ISR, 002 IVA, 003 IEPS
        public string Factor;   // Tasa, Cuota, Exento
        public decimal? Rate;   // TasaOCuota
        public decimal Base;
        public decimal? Amount;
        public bool Withheld;
    }


    /// <summary>
    /// One CFDI concept (Concepto): an invoice line or a document level charge
    /// </summary>
    internal sealed class Concept
    {
        public string ProductCode;
        public string ID;
        public decimal Quantity;
        public string Unit;
        public string Description;
        public decimal UnitValue;
        public decimal Amount;
        public decimal Discount;
        public string TaxObject;
        public List<ConceptTax> Taxes = [];
        public TaxCategoryCodes Category;
        public decimal Percent;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.Cfdi)
        {
            throw new UnsupportedException($"The CFDI writer only writes format {ZUGFeRDFormats.Cfdi}");
        }

        Validate(descriptor, true);

        var streamPosition = stream.Position;
        var d = descriptor;
        var concepts = Concepts(d);
        var transferred = concepts.SelectMany(c => c.Taxes).Where(t => !t.Withheld).ToList();
        var withheld = concepts.SelectMany(c => c.Taxes).Where(t => t.Withheld).ToList();
        var subTotal = concepts.Sum(c => c.Amount);
        var discount = concepts.Sum(c => c.Discount);
        var totalTransferred = transferred.Sum(t => t.Amount ?? 0m);
        var totalWithheld = withheld.Sum(t => t.Amount ?? 0m);
        var currency = d.Currency.EnumToString();
        var payment = Payment(d);

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, CloseOutput = false };
        using (_Writer = XmlWriter.Create(stream, settings))
        {
            _Writer.WriteStartDocument();
            if ((options?.IncludeXmlComments ?? false) && (options.XmlHeaderComments != null))
            {
                foreach (var comment in options.XmlHeaderComments.Where(c => !string.IsNullOrEmpty(c)))
                {
                    _Writer.WriteComment(comment);
                }
            }

            _Writer.WriteStartElement("cfdi", "Comprobante", Namespace);
            _Writer.WriteAttributeString("xmlns", "xsi", null, "http://www.w3.org/2001/XMLSchema-instance");
            _Writer.WriteAttributeString("xsi", "schemaLocation", null, _SchemaLocation);
            _Writer.WriteAttributeString("Version", "4.0");
            _Writer.WriteAttributeString("Folio", d.InvoiceNo.Trim());
            _Writer.WriteAttributeString("Fecha", _DateTime(d));
            _Writer.WriteAttributeString("Sello", string.Empty);
            if (payment.Form != null)
            {
                _Writer.WriteAttributeString("FormaPago", payment.Form);
            }
            _Attribute("NoCertificado", d.SellerCertificateNumber);
            _Attribute("Certificado", d.SellerCertificate);
            var conditions = string.Join("; ", d.GetTradePaymentTerms().Select(t => t.Description?.Trim()).Where(t => !string.IsNullOrEmpty(t)));
            _Attribute("CondicionesDePago", conditions.Length > 1000 ? conditions.Substring(0, 1000) : conditions);
            _Writer.WriteAttributeString("SubTotal", _Amount(subTotal));
            if (discount > 0m)
            {
                _Writer.WriteAttributeString("Descuento", _Amount(discount));
            }
            _Writer.WriteAttributeString("Moneda", currency);
            if (d.Currency != CurrencyCodes.MXN)
            {
                _Writer.WriteAttributeString("TipoCambio", _Number(d.TaxExchangeRate.Value, 6, 0));
            }
            _Writer.WriteAttributeString("Total", _Amount(subTotal - discount + totalTransferred - totalWithheld));
            _Writer.WriteAttributeString("TipoDeComprobante", d.Type == InvoiceType.CreditNote ? "E" : "I");
            _Writer.WriteAttributeString("Exportacion", "01");
            _Writer.WriteAttributeString("MetodoPago", payment.Method);
            _Writer.WriteAttributeString("LugarExpedicion", d.Seller.Postcode.Trim());

            var relation = RelationType(d.Type);
            var related = d.GetInvoiceReferencedDocuments().Where(r => _Uuid.IsMatch(r.ID?.Trim() ?? string.Empty)).ToList();
            if ((relation != null) && (related.Count > 0))
            {
                _Writer.WriteStartElement("cfdi", "CfdiRelacionados", Namespace);
                _Writer.WriteAttributeString("TipoRelacion", relation);
                foreach (var reference in related)
                {
                    _Writer.WriteStartElement("cfdi", "CfdiRelacionado", Namespace);
                    _Writer.WriteAttributeString("UUID", reference.ID.Trim().ToUpperInvariant());
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cfdi", "Emisor", Namespace);
            _Writer.WriteAttributeString("Rfc", Rfc(d.SellerTaxRegistration));
            _Writer.WriteAttributeString("Nombre", d.Seller.Name.Trim());
            _Writer.WriteAttributeString("RegimenFiscal", d.SellerTaxRegime.Trim());
            _Writer.WriteEndElement();

            var buyerRfc = Rfc(d.BuyerTaxRegistration);
            _Writer.WriteStartElement("cfdi", "Receptor", Namespace);
            if (buyerRfc != null)
            {
                _Writer.WriteAttributeString("Rfc", buyerRfc);
                _Writer.WriteAttributeString("Nombre", d.Buyer.Name.Trim());
                _Writer.WriteAttributeString("DomicilioFiscalReceptor", d.Buyer.Postcode.Trim());
                _Writer.WriteAttributeString("RegimenFiscalReceptor", d.BuyerTaxRegime.Trim());
                _Writer.WriteAttributeString("UsoCFDI", string.IsNullOrWhiteSpace(d.BuyerInvoiceUse) ? "G03" : d.BuyerInvoiceUse.Trim());
            }
            else
            {
                var foreignID = d.BuyerTaxRegistration?.Select(t => t.No?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n));
                _Writer.WriteAttributeString("Rfc", ForeignRfc);
                _Writer.WriteAttributeString("Nombre", d.Buyer.Name.Trim());
                _Writer.WriteAttributeString("DomicilioFiscalReceptor", d.Seller.Postcode.Trim());
                _Writer.WriteAttributeString("ResidenciaFiscal", InvoiceDescriptorFacturaeWriter.Alpha3(d.Buyer.Country));
                _Attribute("NumRegIdTrib", foreignID?.Length > 40 ? foreignID.Substring(0, 40) : foreignID);
                _Writer.WriteAttributeString("RegimenFiscalReceptor", "616");
                _Writer.WriteAttributeString("UsoCFDI", string.IsNullOrWhiteSpace(d.BuyerInvoiceUse) ? "S01" : d.BuyerInvoiceUse.Trim());
            }
            _Writer.WriteEndElement(); // !Receptor

            _Writer.WriteStartElement("cfdi", "Conceptos", Namespace);
            foreach (var concept in concepts)
            {
                _WriteConcept(concept);
            }
            _Writer.WriteEndElement(); // !Conceptos

            if (concepts.Any(c => c.Taxes.Count > 0))
            {
                _Writer.WriteStartElement("cfdi", "Impuestos", Namespace);
                if (withheld.Count > 0)
                {
                    _Writer.WriteAttributeString("TotalImpuestosRetenidos", _Amount(totalWithheld));
                }
                if (transferred.Any(t => t.Factor != "Exento"))
                {
                    _Writer.WriteAttributeString("TotalImpuestosTrasladados", _Amount(totalTransferred));
                }
                if (withheld.Count > 0)
                {
                    _Writer.WriteStartElement("cfdi", "Retenciones", Namespace);
                    foreach (var group in withheld.GroupBy(t => t.Tax).OrderBy(g => g.Key, StringComparer.Ordinal))
                    {
                        _Writer.WriteStartElement("cfdi", "Retencion", Namespace);
                        _Writer.WriteAttributeString("Impuesto", group.Key);
                        _Writer.WriteAttributeString("Importe", _Amount(group.Sum(t => t.Amount ?? 0m)));
                        _Writer.WriteEndElement();
                    }
                    _Writer.WriteEndElement();
                }
                if (transferred.Count > 0)
                {
                    _Writer.WriteStartElement("cfdi", "Traslados", Namespace);
                    foreach (var group in transferred.GroupBy(t => (t.Tax, t.Factor, t.Rate)))
                    {
                        _Writer.WriteStartElement("cfdi", "Traslado", Namespace);
                        _Writer.WriteAttributeString("Base", _Amount(group.Sum(t => t.Base)));
                        _Writer.WriteAttributeString("Impuesto", group.Key.Tax);
                        _Writer.WriteAttributeString("TipoFactor", group.Key.Factor);
                        if (group.Key.Factor != "Exento")
                        {
                            _Writer.WriteAttributeString("TasaOCuota", _Number(group.Key.Rate.Value, 6, 6));
                            _Writer.WriteAttributeString("Importe", _Amount(group.Sum(t => t.Amount ?? 0m)));
                        }
                        _Writer.WriteEndElement();
                    }
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement(); // !Impuestos
            }

            _Writer.WriteEndElement(); // !Comprobante
            _Writer.WriteEndDocument();
        }

        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor);
        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new MissingDataException(error);
        }
        return false;
    } // !Validate()


    private static string _Check(InvoiceDescriptor d)
    {
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote or InvoiceType.Correction or InvoiceType.PrepaymentInvoice or InvoiceType.PartialInvoice))
        {
            return $"CFDI supports the invoice types {InvoiceType.Invoice}, {InvoiceType.CreditNote}, {InvoiceType.DebitNote}, {InvoiceType.Correction}, {InvoiceType.PrepaymentInvoice} and {InvoiceType.PartialInvoice}, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || (d.InvoiceNo.Trim().Length > 40) || !d.InvoiceDate.HasValue)
        {
            return "The invoice number (Folio, at most 40 characters) and the invoice date are required.";
        }
        if (Rfc(d.SellerTaxRegistration) == null)
        {
            return "The seller needs a Mexican tax ID (RFC) as tax registration (VA or FC).";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "Seller and buyer need a name.";
        }
        if (!_PostalCode.IsMatch(d.Seller.Postcode?.Trim() ?? string.Empty))
        {
            return "The seller's postal code (LugarExpedicion, five digits) is required.";
        }
        if (string.IsNullOrWhiteSpace(d.SellerTaxRegime))
        {
            return "The seller's tax regime (SellerTaxRegime, RegimenFiscal of c_RegimenFiscal, e.g. 601) is required.";
        }
        if (Rfc(d.BuyerTaxRegistration) != null)
        {
            if (!_PostalCode.IsMatch(d.Buyer.Postcode?.Trim() ?? string.Empty) || string.IsNullOrWhiteSpace(d.BuyerTaxRegime))
            {
                return "A Mexican buyer needs the postal code of the tax address (DomicilioFiscalReceptor) and the tax regime (BuyerTaxRegime, RegimenFiscalReceptor).";
            }
        }
        else if ((d.Buyer.Country == null) || (d.Buyer.Country == CountryCodes.MX) || (InvoiceDescriptorFacturaeWriter.Alpha3(d.Buyer.Country) == null))
        {
            return "The buyer needs a Mexican tax ID (RFC) as tax registration, or a country outside Mexico (written with the generic RFC XEXX010101000).";
        }
        if ((d.Currency != CurrencyCodes.MXN) && ((d.TaxCurrency != CurrencyCodes.MXN) || !d.TaxExchangeRate.HasValue))
        {
            return "For a currency other than MXN the exchange rate to MXN (TaxCurrency MXN and TaxExchangeRate, TipoCambio) is required.";
        }
        var lines = d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null).ToList();
        if (lines.Count == 0)
        {
            return "CFDI requires at least one line (Concepto).";
        }
        if (lines.Any(l => l.BilledQuantity <= 0m))
        {
            return "Every line needs a positive quantity; credit notes are written with positive amounts.";
        }
        if (lines.Any(l => string.IsNullOrWhiteSpace(l.Name) && string.IsNullOrWhiteSpace(l.Description)))
        {
            return "Every line needs a name (Descripcion).";
        }
        var categories = lines.Select(l => l.TaxCategoryCode ?? TaxCategoryCodes.S)
            .Concat(d.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(d.GetTradeCharges()).Select(a => a.Tax?.CategoryCode ?? TaxCategoryCodes.S));
        if (categories.Any(c => c is not (TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.O or TaxCategoryCodes.G or TaxCategoryCodes.K)))
        {
            return "CFDI knows the VAT categories S, Z, E, O and exports (G, K, written with rate 0), not reverse charge or other categories.";
        }
        if (lines.SelectMany(l => l.AdditionalTaxes ?? []).Any(t => (t.TypeCode is not (TaxTypes.VAT or TaxTypes.EXC or TaxTypes.IND)) || (!t.Percent.HasValue && !t.PerUnitAmount.HasValue)
            || ((t.TypeCode == TaxTypes.IND) && !t.Withheld)))
        {
            return "Further line taxes must be IEPS (TaxTypes.EXC), withheld VAT (TaxTypes.VAT) or withheld income tax (TaxTypes.IND), with a rate or an amount per unit.";
        }
        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            if (!lines.Any(l => ((l.TaxCategoryCode ?? TaxCategoryCodes.S) == category) && (l.TaxPercent == (allowance.Tax?.Percent ?? 0m) || (category != TaxCategoryCodes.S))))
            {
                return "CFDI has no document level allowances; they are spread over the lines with the same VAT category and rate, and there is no such line for an allowance.";
            }
        }
        return null;
    } // !_Check()


    /// <summary>
    /// Mexican RFC of a party's tax registrations (VAT or fiscal number, an MX prefix is removed), null if there is none
    /// </summary>
    internal static string Rfc(IEnumerable<TaxRegistration> registrations)
    {
        foreach (var registration in registrations ?? [])
        {
            var value = registration?.No?.Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant() ?? string.Empty;
            if (value.StartsWith("MX", StringComparison.Ordinal) && _Rfc.IsMatch(value.Substring(2)))
            {
                value = value.Substring(2);
            }
            if (_Rfc.IsMatch(value) && (value != ForeignRfc) && (value != "XAXX010101000"))
            {
                return value;
            }
        }
        return null;
    } // !Rfc()


    /// <summary>
    /// TipoRelacion of the related CFDIs of an invoice type: credit note 01, debit note 02, substitution 04
    /// </summary>
    internal static string RelationType(InvoiceType type) => type switch
    {
        InvoiceType.CreditNote => "01",
        InvoiceType.DebitNote => "02",
        InvoiceType.Correction => "04",
        _ => null
    };


    /// <summary>
    /// FormaPago and MetodoPago: a payment due later than the invoice date is PPD (paid in instalments or later) with FormaPago 99
    /// </summary>
    internal static (string Form, string Method) Payment(InvoiceDescriptor d)
    {
        var form = d.PaymentMeans?.TypeCode switch
        {
            PaymentMeansTypeCodes.InCash => "01",
            PaymentMeansTypeCodes.Cheque => "02",
            PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.BankCard => "04",
            PaymentMeansTypeCodes.DebitCard => "28",
            PaymentMeansTypeCodes.ClearingBetweenPartners => "17",
            null or PaymentMeansTypeCodes.InstrumentNotDefined => null,
            _ => "03"
        };
        var later = d.GetTradePaymentTerms().Any(t => (t.DueDate?.Date > d.InvoiceDate?.Date) || (t.DueDays > 0));
        return (form == null) || later ? ("99", "PPD") : (form, "PUE");
    } // !Payment()


    /// <summary>
    /// The CFDI concepts of the invoice: its lines with document level allowances spread over them, and its document level charges
    /// </summary>
    internal static List<Concept> Concepts(InvoiceDescriptor d)
    {
        var concepts = new List<Concept>();
        foreach (var line in d.GetTradeLineItems().Where(l => l.AssociatedDocument?.ParentLineID == null))
        {
            var allowances = line.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount);
            var charges = line.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount);
            var net = line.LineTotalAmount ?? ((line.BilledQuantity * line.NetUnitPrice / (line.NetQuantity is > 0m ? line.NetQuantity.Value : 1m)) - allowances + charges);
            var amount = _Round(net + allowances);
            var classification = line.DesignatedProductClassifications?.FirstOrDefault(c => (c.ListID == DesignatedProductClassificationClassCodes.TST) && Regex.IsMatch(c.ClassCode ?? string.Empty, "^[0-9]{8}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
            var name = !string.IsNullOrWhiteSpace(line.Name) ? line.Name.Trim() : line.Description.Trim();
            concepts.Add(new Concept
            {
                ProductCode = classification?.ClassCode ?? GenericProductCode,
                ID = string.IsNullOrWhiteSpace(line.SellerAssignedID) ? null : line.SellerAssignedID.Trim(),
                Quantity = line.BilledQuantity,
                Unit = (line.UnitCode ?? QuantityCodes.H87) == QuantityCodes.XPP ? "H87" : (line.UnitCode ?? QuantityCodes.H87).EnumToString(),
                Description = name.Length > 1000 ? name.Substring(0, 1000) : name,
                Amount = amount,
                Discount = _Round(allowances),
                Category = line.TaxCategoryCode ?? TaxCategoryCodes.S,
                Percent = line.TaxPercent
            });
            concepts[concepts.Count - 1].Taxes.AddRange((line.AdditionalTaxes ?? []).Where(t => t?.TypeCode != null).Select(t => new ConceptTax
            {
                Tax = t.TypeCode switch { TaxTypes.IND => "001", TaxTypes.VAT => "002", _ => "003" },
                Factor = t.Percent.HasValue ? "Tasa" : "Cuota",
                Rate = t.Percent.HasValue ? t.Percent.Value / 100m : t.PerUnitAmount,
                Amount = t.TaxAmount,
                Withheld = t.Withheld
            }));
        }

        foreach (var allowance in d.GetTradeAllowances())
        {
            var category = allowance.Tax?.CategoryCode ?? TaxCategoryCodes.S;
            var targets = concepts.Where(c => (c.Category == category) && ((category != TaxCategoryCodes.S) || (c.Percent == (allowance.Tax?.Percent ?? 0m)))).ToList();
            var total = targets.Sum(c => c.Amount - c.Discount);
            var remaining = _Round(allowance.ActualAmount);
            for (int i = 0; i < targets.Count; i++)
            {
                var share = i == targets.Count - 1 ? remaining : _Round(allowance.ActualAmount * (total == 0m ? 1m / targets.Count : (targets[i].Amount - targets[i].Discount) / total));
                targets[i].Discount += share;
                remaining -= share;
            }
        }

        foreach (var charge in d.GetTradeCharges())
        {
            var reason = string.IsNullOrWhiteSpace(charge.Reason) ? "Cargo" : charge.Reason.Trim();
            concepts.Add(new Concept
            {
                ProductCode = GenericProductCode,
                Quantity = 1m,
                Unit = "E48",
                Description = reason,
                Amount = _Round(charge.ActualAmount),
                Category = charge.Tax?.CategoryCode ?? TaxCategoryCodes.S,
                Percent = charge.Tax?.Percent ?? 0m
            });
        }

        foreach (var concept in concepts)
        {
            concept.UnitValue = Math.Round(concept.Amount / concept.Quantity, 6, MidpointRounding.AwayFromZero);
            var basis = concept.Amount - concept.Discount;
            var further = concept.Taxes.ToList();
            concept.Taxes.Clear();
            if (concept.Category == TaxCategoryCodes.O)
            {
                concept.TaxObject = further.Count > 0 ? "02" : "01";
            }
            else
            {
                concept.TaxObject = "02";
                var exempt = concept.Category == TaxCategoryCodes.E;
                var rate = concept.Category == TaxCategoryCodes.S ? concept.Percent / 100m : 0m;
                concept.Taxes.Add(new ConceptTax { Tax = "002", Factor = exempt ? "Exento" : "Tasa", Rate = exempt ? null : rate, Base = basis, Amount = exempt ? null : _Round(basis * rate) });
            }
            foreach (var tax in further)
            {
                tax.Base = tax.Factor == "Cuota" ? concept.Quantity : basis;
                tax.Amount = _Round(tax.Amount ?? (tax.Base * tax.Rate.Value));
                concept.Taxes.Add(tax);
            }
        }
        return concepts;
    } // !Concepts()


    private void _WriteConcept(Concept concept)
    {
        _Writer.WriteStartElement("cfdi", "Concepto", Namespace);
        _Writer.WriteAttributeString("ClaveProdServ", concept.ProductCode);
        _Attribute("NoIdentificacion", concept.ID);
        _Writer.WriteAttributeString("Cantidad", _Number(concept.Quantity, 6, 0));
        _Writer.WriteAttributeString("ClaveUnidad", concept.Unit);
        _Writer.WriteAttributeString("Descripcion", concept.Description);
        _Writer.WriteAttributeString("ValorUnitario", _Number(concept.UnitValue, 6, 2));
        _Writer.WriteAttributeString("Importe", _Amount(concept.Amount));
        if (concept.Discount > 0m)
        {
            _Writer.WriteAttributeString("Descuento", _Amount(concept.Discount));
        }
        _Writer.WriteAttributeString("ObjetoImp", concept.TaxObject);

        if (concept.Taxes.Count > 0)
        {
            _Writer.WriteStartElement("cfdi", "Impuestos", Namespace);
            foreach (var group in new[] { concept.Taxes.Where(t => !t.Withheld).ToList(), concept.Taxes.Where(t => t.Withheld).ToList() }.Where(g => g.Count > 0))
            {
                var withheld = group[0].Withheld;
                _Writer.WriteStartElement("cfdi", withheld ? "Retenciones" : "Traslados", Namespace);
                foreach (var tax in group)
                {
                    _Writer.WriteStartElement("cfdi", withheld ? "Retencion" : "Traslado", Namespace);
                    _Writer.WriteAttributeString("Base", _Number(tax.Base, 6, 2));
                    _Writer.WriteAttributeString("Impuesto", tax.Tax);
                    _Writer.WriteAttributeString("TipoFactor", tax.Factor);
                    if (tax.Factor != "Exento")
                    {
                        _Writer.WriteAttributeString("TasaOCuota", _Number(tax.Rate.Value, 6, 6));
                        _Writer.WriteAttributeString("Importe", _Amount(tax.Amount.Value));
                    }
                    _Writer.WriteEndElement();
                }
                _Writer.WriteEndElement();
            }
            _Writer.WriteEndElement(); // !Impuestos
        }
        _Writer.WriteEndElement(); // !Concepto
    } // !_WriteConcept()


    private void _Attribute(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteAttributeString(name, value.Trim());
        }
    } // !_Attribute()


    private static string _DateTime(InvoiceDescriptor d)
    {
        var time = Regex.IsMatch(d.InvoiceIssueTime ?? string.Empty, "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? d.InvoiceIssueTime : "00:00:00";
        return d.InvoiceDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + time;
    } // !_DateTime()


    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string _Amount(decimal value) => _Number(value, 2, 2);
    private static string _Number(decimal value, int maxDecimals, int minDecimals) => Math.Round(value, maxDecimals, MidpointRounding.AwayFromZero)
        .ToString((minDecimals == 0 ? "0" : "0." + new string('0', minDecimals)) + (maxDecimals > minDecimals ? (minDecimals == 0 ? "." : string.Empty) + new string('#', maxDecimals - minDecimals) : string.Empty), CultureInfo.InvariantCulture);
} // !InvoiceDescriptorCfdiWriter
