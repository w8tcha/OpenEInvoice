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
/// Reads the electronic tax voucher (e-CF) of the DGII of the Dominican Republic
/// </summary>
internal class InvoiceDescriptorEcfReader : IInvoiceDescriptorReader
{
    private static readonly QuantityCodes[] _Units =
    [
        QuantityCodes.KGM, QuantityCodes.LTR, QuantityCodes.MTR, QuantityCodes.MTK, QuantityCodes.MTQ, QuantityCodes.HUR, QuantityCodes.DAY,
        QuantityCodes.MIN, QuantityCodes.SEC, QuantityCodes.GRM, QuantityCodes.MGM, QuantityCodes.LBR, QuantityCodes.ONZ, QuantityCodes.TNE,
        QuantityCodes.CMT, QuantityCodes.MLT, QuantityCodes.GLL, QuantityCodes.KWH, QuantityCodes.DZN, QuantityCodes.PR, QuantityCodes.XBX,
        QuantityCodes.XPK, QuantityCodes.XBG, QuantityCodes.XBO
    ];


    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return Regex.IsMatch(data, @"<ECF[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1))
            && data.IndexOf("<TipoeCF>", StringComparison.Ordinal) >= 0;
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(stream);
        var ecf = doc.SelectSingleNode("//*[local-name()='ECF'][*[local-name()='Encabezado']]");
        if (ecf == null)
        {
            throw new IllegalStreamException("The document contains no e-CF");
        }

        static string text(XmlNode node, string path)
        {
            var current = node;
            foreach (var name in path.Split('/'))
            {
                current = current?.ChildNodes.Cast<XmlNode>().FirstOrDefault(c => c.LocalName == name);
            }
            var value = current?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static XmlNode[] nodes(XmlNode node, string name) => node?.ChildNodes.Cast<XmlNode>().Where(c => c.LocalName == name).ToArray() ?? [];
        static XmlNode child(XmlNode node, string name) => nodes(node, name).FirstOrDefault();
        static decimal number(XmlNode node, string path) => decimal.TryParse(text(node, path), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(string value) => DateTime.TryParseExact(value, ["dd-MM-yyyy", "d-M-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

        var header = child(ecf, "Encabezado");
        var idDoc = child(header, "IdDoc");
        var type = text(idDoc, "TipoeCF") ?? "31";
        var other = child(header, "OtraMoneda");
        var currency = text(other, "TipoMoneda")?.StringToNullableEnum<CurrencyCodes>();
        var foreign = currency.HasValue;
        var issuer = child(header, "Emisor");
        var issued = date(text(issuer, "FechaEmision")) ?? DateTime.MinValue;
        if (DateTime.TryParseExact(text(ecf, "FechaHoraFirma"), "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var signed) && (signed.Date == issued.Date))
        {
            issued = signed;
        }

        var desc = InvoiceDescriptor.CreateInvoice(text(idDoc, "eNCF") ?? string.Empty, issued, currency ?? CurrencyCodes.DOP);
        desc.Profile = Profile.Comfort;
        desc.Type = type switch
        {
            "34" => InvoiceType.CreditNote,
            "33" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        if (foreign)
        {
            desc.TaxExchangeRate = number(other, "TipoCambio");
        }
        if (date(text(idDoc, "FechaVencimientoSecuencia")) is { } expiry)
        {
            desc.NumberingAuthorization = new NumberingAuthorization { EndDate = expiry };
        }
        if (date(text(idDoc, "FechaLimitePago")) is { } due)
        {
            desc.AddTradePaymentTerms(string.Empty, due);
        }
        var form = text(idDoc, "TablaFormasPago/FormaDePago/FormaPago");
        if (form != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = form switch
                {
                    "1" => PaymentMeansTypeCodes.InCash,
                    "2" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    "3" => PaymentMeansTypeCodes.BankCard,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }

        desc.Seller = new Party
        {
            Name = text(issuer, "RazonSocialEmisor"),
            Street = text(issuer, "DireccionEmisor"),
            City = text(issuer, "Municipio"),
            CountrySubdivisionName = text(issuer, "Provincia"),
            Country = CountryCodes.DO,
            BranchID = text(issuer, "Sucursal")
        };
        if (text(issuer, "NombreComercial") is { } trading)
        {
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
        }
        if (text(issuer, "RNCEmisor") is { } rnc)
        {
            desc.AddSellerTaxRegistration(rnc, TaxRegistrationSchemeID.FC);
        }
        if (text(issuer, "CorreoEmisor") is { } sellerMail)
        {
            desc.SellerContact = new Contact { EmailAddress = sellerMail };
        }

        var buyer = child(header, "Comprador");
        if (buyer != null)
        {
            desc.Buyer = new Party
            {
                Name = text(buyer, "RazonSocialComprador"),
                Street = text(buyer, "DireccionComprador"),
                City = text(buyer, "MunicipioComprador"),
                CountrySubdivisionName = text(buyer, "ProvinciaComprador")
            };
            if (text(buyer, "RNCComprador") is { } buyerRnc)
            {
                desc.Buyer.Country = CountryCodes.DO;
                desc.AddBuyerTaxRegistration(buyerRnc, TaxRegistrationSchemeID.FC);
            }
            else if (text(buyer, "IdentificadorExtranjero") is { } foreignId)
            {
                desc.Buyer.ID = new GlobalID(null, foreignId);
            }
            if (text(buyer, "CorreoComprador") is { } buyerMail)
            {
                desc.BuyerContact = new Contact { EmailAddress = buyerMail };
            }
            if (text(buyer, "NumeroOrdenCompra") is { } order)
            {
                desc.OrderNo = order;
                desc.OrderDate = date(text(buyer, "FechaOrdenCompra"));
            }
        }

        static (TaxCategoryCodes Category, decimal Percent) vat(string indicator) => indicator switch
        {
            "1" => (TaxCategoryCodes.S, InvoiceDescriptorEcfWriter.Rate1),
            "2" => (TaxCategoryCodes.S, InvoiceDescriptorEcfWriter.Rate2),
            "3" => (TaxCategoryCodes.Z, 0m),
            "0" => (TaxCategoryCodes.O, 0m),
            _ => (TaxCategoryCodes.E, 0m)
        };

        var actualCurrency = desc.Currency;
        foreach (var row in nodes(child(ecf, "DetallesItems"), "Item"))
        {
            var (category, percent) = vat(text(row, "IndicadorFacturacion"));
            var detail = foreign ? child(row, "OtraMonedaDetalle") : null;
            var unitCode = text(row, "UnidadMedida");
            var line = desc.AddTradeLineItem(text(row, "NumeroLinea"), text(row, "NombreItem") ?? string.Empty,
                description: text(row, "DescripcionItem"),
                netUnitPrice: detail != null ? number(detail, "PrecioOtraMoneda") : number(row, "PrecioUnitarioItem"),
                unitCode: _Units.Cast<QuantityCodes?>().FirstOrDefault(u => InvoiceDescriptorEcfWriter.Unit(u) == unitCode) ?? QuantityCodes.C62,
                billedQuantity: number(row, "CantidadItem"),
                lineTotalAmount: detail != null ? number(detail, "MontoItemOtraMoneda") : number(row, "MontoItem"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            line.SellerAssignedID = text(row, "TablaCodigosItem/CodigosItem/CodigoItem");
            var discount = detail != null ? number(detail, "DescuentoOtraMoneda") : number(row, "DescuentoMonto");
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(actualCurrency, null, discount, null, null);
            }
            var surcharge = detail != null ? number(detail, "RecargoOtraMoneda") : number(row, "RecargoMonto");
            if (surcharge != 0m)
            {
                line.AddSpecifiedTradeCharge(actualCurrency, null, surcharge, null, null);
            }
        }

        foreach (var adjustment in nodes(child(ecf, "DescuentosORecargos"), "DescuentoORecargo"))
        {
            var (category, percent) = vat(text(adjustment, "IndicadorFacturacionDescuentooRecargo"));
            var amount = foreign && (text(adjustment, "MontoDescuentooRecargoOtraMoneda") != null)
                ? number(adjustment, "MontoDescuentooRecargoOtraMoneda") : number(adjustment, "MontoDescuentooRecargo");
            var basis = desc.GetTradeLineItems().Where(l => l.TaxCategoryCode == category && l.TaxPercent == percent).Sum(l => l.LineTotalAmount ?? 0m);
            if (text(adjustment, "TipoAjuste") == "R")
            {
                desc.AddTradeCharge(basis, actualCurrency, amount, text(adjustment, "DescripcionDescuentooRecargo"), TaxTypes.VAT, category, percent);
            }
            else
            {
                desc.AddTradeAllowance(basis, actualCurrency, amount, text(adjustment, "DescripcionDescuentooRecargo"), TaxTypes.VAT, category, percent);
            }
        }

        var reference = child(ecf, "InformacionReferencia");
        if (text(reference, "NCFModificado") is { } modified)
        {
            desc.AddInvoiceReferencedDocument(modified, date(text(reference, "FechaNCFModificado")));
            desc.CreditNoteReasonCode = text(reference, "CodigoModificacion");
            if (text(reference, "RazonModificacion") is { } reason)
            {
                desc.AddNote(reason);
            }
        }

        var totals = foreign ? other : child(header, "Totales");
        string name(string main, string otherName) => foreign ? otherName : main;
        var taxable1 = number(totals, name("MontoGravadoI1", "MontoGravado1OtraMoneda"));
        var taxable2 = number(totals, name("MontoGravadoI2", "MontoGravado2OtraMoneda"));
        var taxable3 = number(totals, name("MontoGravadoI3", "MontoGravado3OtraMoneda"));
        var exempt = number(totals, name("MontoExento", "MontoExentoOtraMoneda"));
        var vat1 = number(totals, name("TotalITBIS1", "TotalITBIS1OtraMoneda"));
        var vat2 = number(totals, name("TotalITBIS2", "TotalITBIS2OtraMoneda"));
        if ((taxable1 != 0m) || (vat1 != 0m))
        {
            desc.AddApplicableTradeTax(taxable1, InvoiceDescriptorEcfWriter.Rate1, vat1, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if ((taxable2 != 0m) || (vat2 != 0m))
        {
            desc.AddApplicableTradeTax(taxable2, InvoiceDescriptorEcfWriter.Rate2, vat2, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if (taxable3 != 0m)
        {
            desc.AddApplicableTradeTax(taxable3, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.Z);
        }
        if (exempt != 0m)
        {
            desc.AddApplicableTradeTax(exempt, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        var total = number(totals, name("MontoTotal", "MontoTotalOtraMoneda"));
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            chargeTotalAmount: desc.GetTradeCharges().Sum(c => c.ActualAmount),
            allowanceTotalAmount: desc.GetTradeAllowances().Sum(a => a.ActualAmount),
            taxBasisAmount: taxable1 + taxable2 + taxable3 + exempt,
            taxTotalAmount: vat1 + vat2,
            grandTotalAmount: total,
            duePayableAmount: total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorEcfReader
