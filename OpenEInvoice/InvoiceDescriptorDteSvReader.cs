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
/// Reads the Documento Tributario Electrónico (DTE) of El Salvador: factura, comprobante de crédito fiscal, nota de crédito and nota de débito
/// </summary>
internal class InvoiceDescriptorDteSvReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.TrimStart().StartsWith("{", StringComparison.Ordinal) && data.Contains("\"identificacion\"") && data.Contains("\"cuerpoDocumento\"")
            && data.Contains("\"numeroControl\"") && data.Contains("\"DTE-");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var root = JsonOutput.Read(stream).DocumentElement;

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

        var identification = root.SelectSingleNode("identificacion");
        var type = text(identification, "tipoDte");
        var factura = type == "01";
        var desc = InvoiceDescriptor.CreateInvoice(text(identification, "numeroControl"), DateTime.MinValue, CurrencyCodes.USD);
        desc.Profile = Profile.Comfort;
        desc.Type = type switch
        {
            "05" => InvoiceType.CreditNote,
            "06" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.UniversallyUniqueIdentifier = text(identification, "codigoGeneracion");
        desc.InvoiceDate = DateTime.TryParseExact(text(identification, "fecEmi") + " " + (text(identification, "horEmi") ?? "00:00:00"), "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var issued) ? issued : null;
        foreach (XmlNode document in root.SelectNodes("documentoRelacionado/item"))
        {
            if (text(document, "numeroDocumento") is { } id)
            {
                desc.AddInvoiceReferencedDocument(id, DateTime.TryParseExact(text(document, "fechaEmision"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null);
            }
        }

        var issuer = root.SelectSingleNode("emisor");
        desc.Seller = _ReadParty(issuer, text);
        desc.SellerContact = new Contact { PhoneNo = text(issuer, "telefono"), EmailAddress = text(issuer, "correo") };
        desc.SellerActivityCode = text(issuer, "codActividad");
        desc.SellerActivityDescription = text(issuer, "descActividad");
        if (text(issuer, "nit") is { } sellerNit)
        {
            desc.AddSellerTaxRegistration(sellerNit, TaxRegistrationSchemeID.FC);
        }
        if (text(issuer, "nrc") is { } sellerNrc)
        {
            desc.AddSellerTaxRegistration(sellerNrc, TaxRegistrationSchemeID.VA);
        }

        var receiver = root.SelectSingleNode("receptor");
        if (receiver != null)
        {
            desc.Buyer = _ReadParty(receiver, text);
            var phone = text(receiver, "telefono");
            var email = text(receiver, "correo");
            desc.BuyerContact = (phone == null) && (email == null) ? null : new Contact { PhoneNo = phone, EmailAddress = email };
            desc.BuyerActivityCode = text(receiver, "codActividad");
            desc.BuyerActivityDescription = text(receiver, "descActividad");
            var nit = text(receiver, "nit");
            var documentType = text(receiver, "tipoDocumento");
            var documentNo = text(receiver, "numDocumento");
            if ((nit == null) && (documentType == "36"))
            {
                nit = documentNo;
            }
            else if (documentNo != null)
            {
                desc.Buyer.SpecifiedLegalOrganization ??= new LegalOrganization();
                desc.Buyer.SpecifiedLegalOrganization.ID = new GlobalID(null, documentNo);
                desc.Buyer.SpecifiedLegalOrganization.RegistrationTypeCode = documentType;
            }
            if (nit != null)
            {
                desc.AddBuyerTaxRegistration(nit, TaxRegistrationSchemeID.FC);
            }
            if (text(receiver, "nrc") is { } nrc)
            {
                desc.AddBuyerTaxRegistration(nrc, TaxRegistrationSchemeID.VA);
            }
        }

        var no = 0;
        foreach (XmlNode row in root.SelectNodes("cuerpoDocumento/item"))
        {
            no++;
            var taxed = number(row, "ventaGravada");
            var exempt = number(row, "ventaExenta");
            var category = taxed != 0m ? TaxCategoryCodes.S : (exempt != 0m ? TaxCategoryCodes.E : (number(row, "ventaNoSuj") != 0m ? TaxCategoryCodes.O : TaxCategoryCodes.S));
            var factor = factura && (category == TaxCategoryCodes.S) ? 1m + (InvoiceDescriptorDteSvWriter.IvaPercent / 100m) : 1m;
            var quantity = number(row, "cantidad");
            var unit = (int)number(row, "uniMedida");
            var line = desc.AddTradeLineItem(text(row, "numItem") ?? no.ToString(CultureInfo.InvariantCulture), text(row, "descripcion") ?? string.Empty,
                netUnitPrice: number(row, "precioUni") / factor,
                unitCode: unit == InvoiceDescriptorDteSvWriter.UnitPiece ? QuantityCodes.H87 : QuantityCodes.C62,
                billedQuantity: quantity,
                lineTotalAmount: (taxed + exempt + number(row, "ventaNoSuj")) / factor,
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: category == TaxCategoryCodes.S ? InvoiceDescriptorDteSvWriter.IvaPercent : 0m,
                sellerAssignedID: text(row, "codigo") ?? string.Empty);
            if (unit != InvoiceDescriptorDteSvWriter.UnitPiece)
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorDteSvWriter.UnitCode, unit.ToString(CultureInfo.InvariantCulture));
            }
            if (text(row, "tipoItem") is { } itemType && (itemType != "1"))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorDteSvWriter.ItemType, itemType);
            }
            var discount = number(row, "montoDescu");
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.USD, null, discount / factor, null, null);
            }
            var withheld = number(row, "ivaRete");
            if (withheld != 0m)
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, SchemeName = "IVA retenido", TaxAmount = withheld, Withheld = true });
            }
        }

        var summary = root.SelectSingleNode("resumen");
        var retained = number(summary, "ivaRete");
        var lineRetained = desc.GetTradeLineItems().SelectMany(l => l.AdditionalTaxes).Where(t => t.Withheld).Sum(t => t.TaxAmount ?? 0m);
        if ((retained != lineRetained) && (desc.GetTradeLineItems().Count > 0))
        {
            // facturas and comprobantes de crédito fiscal carry the IVA withheld in the summary only
            desc.GetTradeLineItems()[0].AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.VAT, SchemeName = "IVA retenido", TaxAmount = retained - lineRetained, Withheld = true });
        }
        if (text(summary, "observaciones") is { } observations)
        {
            desc.AddNote(observations);
        }
        if (number(summary, "condicionOperacion") == 2m)
        {
            desc.AddTradePaymentTerms("Crédito");
        }

        var iva = factura ? number(summary, "totalIva") : root.SelectNodes("resumen/tributos/item").Cast<XmlNode>().Where(t => text(t, "codigo") == InvoiceDescriptorDteSvWriter.IvaCode).Sum(t => number(t, "valor"));
        var taxedTotal = number(summary, "totalGravada") - (factura ? iva : 0m);
        if (taxedTotal != 0m)
        {
            desc.AddApplicableTradeTax(taxedTotal, InvoiceDescriptorDteSvWriter.IvaPercent, iva, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if (number(summary, "totalExenta") is var exemptTotal && (exemptTotal != 0m))
        {
            desc.AddApplicableTradeTax(exemptTotal, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        if (number(summary, "totalNoSuj") is var notSubjectTotal && (notSubjectTotal != 0m))
        {
            desc.AddApplicableTradeTax(notSubjectTotal, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.O);
        }
        var lineTotal = number(summary, "subTotalVentas") - (factura ? iva : 0m);
        desc.SetTotals(lineTotalAmount: lineTotal, taxBasisAmount: lineTotal, taxTotalAmount: iva, grandTotalAmount: number(summary, "montoTotalOperacion"),
            duePayableAmount: number(summary, "totalPagar"));
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, Func<XmlNode, string, string> text)
    {
        var party = new Party
        {
            Name = text(node, "nombre"),
            Country = CountryCodes.SV,
            CountrySubdivisionName = text(node, "direccion/departamento"),
            CityCode = text(node, "direccion/municipio"),
            DistrictCode = text(node, "direccion/distrito"),
            Street = text(node, "direccion/complemento")
        };
        if (text(node, "nombreComercial") is { } tradingName)
        {
            party.SpecifiedLegalOrganization = new LegalOrganization { TradingBusinessName = tradingName };
        }
        return party;
    } // !_ReadParty()
} // !InvoiceDescriptorDteSvReader
