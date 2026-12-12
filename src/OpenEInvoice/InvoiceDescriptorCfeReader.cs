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
/// Reads the Uruguayan electronic tax receipt (CFE) of the DGI: e-Factura and e-Ticket with their notes, also the first of an EnvioCFE
/// </summary>
internal class InvoiceDescriptorCfeReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorCfeWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?(eFact|eTck)[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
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
        ns.AddNamespace("c", InvoiceDescriptorCfeWriter.Ns);
        var cfe = doc.SelectSingleNode("//c:CFE/c:eFact | //c:CFE/c:eTck", ns);
        if (cfe == null)
        {
            throw new IllegalStreamException("The document contains no e-Factura or e-Ticket");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var header = cfe.SelectSingleNode("c:Encabezado", ns);
        var idDoc = header?.SelectSingleNode("c:IdDoc", ns);
        var type = text(idDoc, "c:TipoCFE") ?? "111";
        var totals = header?.SelectSingleNode("c:Totales", ns);
        var currency = text(totals, "c:TpoMoneda")?.StringToNullableEnum<CurrencyCodes>() ?? CurrencyCodes.UYU;
        var issued = date(idDoc, "c:FchEmis") ?? DateTime.MinValue;
        var stamp = text(cfe, "c:TmstFirma");
        if ((stamp?.Length >= 19) && DateTime.TryParseExact(stamp.Substring(0, 19), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var signed)
            && (signed.Date == issued.Date))
        {
            issued = signed;
        }
        var desc = InvoiceDescriptor.CreateInvoice($"{text(idDoc, "c:Serie")}-{text(idDoc, "c:Nro")}", issued, currency);
        desc.Profile = Profile.Comfort;
        desc.BusinessProcess = type;
        desc.Type = type.EndsWith("2", StringComparison.Ordinal) ? InvoiceType.CreditNote : (type.EndsWith("3", StringComparison.Ordinal) ? InvoiceType.DebitNote : InvoiceType.Invoice);
        desc.BillingPeriodStart = date(idDoc, "c:PeriodoDesde");
        desc.BillingPeriodEnd = date(idDoc, "c:PeriodoHasta");
        if (date(idDoc, "c:FchVenc") is { } due)
        {
            desc.AddTradePaymentTerms(string.Empty, due);
        }
        if (currency != CurrencyCodes.UYU)
        {
            desc.TaxExchangeRate = number(totals, "c:TpoCambio");
        }

        var issuer = header?.SelectSingleNode("c:Emisor", ns);
        desc.Seller = new Party
        {
            Name = text(issuer, "c:RznSoc"),
            Description = text(issuer, "c:GiroEmis"),
            Street = text(issuer, "c:DomFiscal"),
            City = text(issuer, "c:Ciudad"),
            CountrySubdivisionName = text(issuer, "c:Departamento"),
            Country = CountryCodes.UY,
            BranchID = text(issuer, "c:CdgDGISucur")
        };
        if (text(issuer, "c:NomComercial") is { } trading)
        {
            desc.Seller.SpecifiedLegalOrganization = new LegalOrganization(null, null, trading);
        }
        if (text(issuer, "c:RUCEmisor") is { } rut)
        {
            desc.AddSellerTaxRegistration(rut, TaxRegistrationSchemeID.FC);
        }
        if (text(issuer, "c:CorreoEmisor") is { } mail)
        {
            desc.SellerContact = new Contact { EmailAddress = mail };
        }

        var receiver = header?.SelectSingleNode("c:Receptor", ns);
        if (receiver != null)
        {
            var country = text(receiver, "c:CodPaisRecep")?.StringToNullableEnum<CountryCodes>();
            desc.Buyer = new Party
            {
                Name = text(receiver, "c:RznSocRecep"),
                Street = text(receiver, "c:DirRecep"),
                City = text(receiver, "c:CiudadRecep"),
                CountrySubdivisionName = text(receiver, "c:DeptoRecep"),
                Postcode = text(receiver, "c:CP"),
                Country = country ?? CountryCodes.UY
            };
            var document = text(receiver, "c:DocRecep") ?? text(receiver, "c:DocRecepExt");
            if (document != null)
            {
                desc.AddBuyerTaxRegistration(document, text(receiver, "c:TipoDocRecep") == "2" ? TaxRegistrationSchemeID.FC : TaxRegistrationSchemeID.VA);
            }
            if (text(receiver, "c:CompraID") is { } order)
            {
                desc.OrderNo = order;
            }
        }

        static (TaxCategoryCodes Category, decimal Percent) vat(string indicator) => indicator switch
        {
            "2" => (TaxCategoryCodes.S, InvoiceDescriptorCfeWriter.MinimumRate),
            "3" => (TaxCategoryCodes.S, InvoiceDescriptorCfeWriter.BasicRate),
            "6" => (TaxCategoryCodes.O, 0m),
            _ => (TaxCategoryCodes.E, 0m)
        };

        foreach (XmlNode row in cfe.SelectNodes("c:Detalle/c:Item", ns))
        {
            var (category, percent) = vat(text(row, "c:IndFact"));
            var unit = text(row, "c:UniMed")?.ToUpperInvariant() switch
            {
                "KG" => QuantityCodes.KGM,
                "LT" => QuantityCodes.LTR,
                "MT" => QuantityCodes.MTR,
                "H" => QuantityCodes.HUR,
                { } code => code.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                _ => QuantityCodes.C62
            };
            var line = desc.AddTradeLineItem(text(row, "c:NroLinDet"), text(row, "c:NomItem") ?? string.Empty,
                description: text(row, "c:DscItem"),
                netUnitPrice: number(row, "c:PrecioUnitario"),
                unitCode: unit,
                billedQuantity: number(row, "c:Cantidad"),
                lineTotalAmount: number(row, "c:MontoItem"),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent);
            line.SellerAssignedID = text(row, "c:CodItem/c:Cod");
            if (number(row, "c:DescuentoMonto") is var discount && (discount != 0m))
            {
                line.AddSpecifiedTradeAllowance(currency, null, discount, null, null);
            }
            if (number(row, "c:RecargoMnt") is var surcharge && (surcharge != 0m))
            {
                line.AddSpecifiedTradeCharge(currency, null, surcharge, null, null);
            }
        }

        foreach (XmlNode global in cfe.SelectNodes("c:DscRcgGlobal/c:DRG_Item", ns))
        {
            var (category, percent) = vat(text(global, "c:IndFactDR"));
            var value = number(global, "c:ValorDR");
            var basis = desc.GetTradeLineItems().Where(l => l.TaxCategoryCode == category && l.TaxPercent == percent).Sum(l => l.LineTotalAmount ?? 0m);
            var actual = text(global, "c:TpoDR") == "2" ? Math.Round(basis * value / 100m, 2, MidpointRounding.AwayFromZero) : value;
            if (text(global, "c:TpoMovDR") == "R")
            {
                desc.AddTradeCharge(basis, currency, actual, text(global, "c:GlosaDR"), TaxTypes.VAT, category, percent);
            }
            else
            {
                desc.AddTradeAllowance(basis, currency, actual, text(global, "c:GlosaDR"), TaxTypes.VAT, category, percent);
            }
        }

        var payment = text(cfe, "c:MediosPago/c:MedioPago/c:GlosaMP")?.ToLowerInvariant();
        if (payment != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = payment switch
                {
                    _ when payment.StartsWith("efectivo", StringComparison.Ordinal) => PaymentMeansTypeCodes.InCash,
                    _ when payment.StartsWith("cheque", StringComparison.Ordinal) => PaymentMeansTypeCodes.Cheque,
                    _ when payment.IndexOf("débito", StringComparison.Ordinal) >= 0 => PaymentMeansTypeCodes.DebitCard,
                    _ when payment.StartsWith("tarjeta", StringComparison.Ordinal) => PaymentMeansTypeCodes.CreditCard,
                    _ when payment.StartsWith("transferencia", StringComparison.Ordinal) => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }

        foreach (XmlNode reference in cfe.SelectNodes("c:Referencia/c:Referencia", ns))
        {
            if ((text(reference, "c:Serie") is not { } series) || (text(reference, "c:NroCFERef") is not { } referenced))
            {
                continue;
            }
            desc.AddInvoiceReferencedDocument($"{series}-{referenced}", date(reference, "c:FechaCFEref"));
            var added = desc.GetInvoiceReferencedDocuments();
            var referenceType = text(reference, "c:TpoDocRef") ?? string.Empty;
            added[added.Count - 1].TypeCode = referenceType.EndsWith("2", StringComparison.Ordinal) ? InvoiceType.CreditNote
                : (referenceType.EndsWith("3", StringComparison.Ordinal) ? InvoiceType.DebitNote : InvoiceType.Invoice);
            if ((text(reference, "c:RazonRef") is { } reason) && !desc.Notes.Any(n => n.Content == reason))
            {
                desc.AddNote(reason);
            }
        }

        var cae = cfe.SelectSingleNode("c:CAEData", ns);
        if (cae != null)
        {
            desc.NumberingAuthorization = new NumberingAuthorization
            {
                ID = text(cae, "c:CAE_ID"),
                From = long.TryParse(text(cae, "c:DNro"), NumberStyles.None, CultureInfo.InvariantCulture, out var from) ? from : null,
                To = long.TryParse(text(cae, "c:HNro"), NumberStyles.None, CultureInfo.InvariantCulture, out var to) ? to : null,
                EndDate = date(cae, "c:FecVenc")
            };
        }

        var exempt = number(totals, "c:MntNoGrv");
        var netMinimum = number(totals, "c:MntNetoIvaTasaMin");
        var netBasic = number(totals, "c:MntNetoIVATasaBasica");
        var vatMinimum = number(totals, "c:MntIVATasaMin");
        var vatBasic = number(totals, "c:MntIVATasaBasica");
        if (exempt != 0m)
        {
            desc.AddApplicableTradeTax(exempt, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        if ((netMinimum != 0m) || (vatMinimum != 0m))
        {
            desc.AddApplicableTradeTax(netMinimum, InvoiceDescriptorCfeWriter.MinimumRate, vatMinimum, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if ((netBasic != 0m) || (vatBasic != 0m))
        {
            desc.AddApplicableTradeTax(netBasic, InvoiceDescriptorCfeWriter.BasicRate, vatBasic, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        var total = number(totals, "c:MntTotal");
        desc.SetTotals(lineTotalAmount: desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m),
            chargeTotalAmount: desc.GetTradeCharges().Sum(c => c.ActualAmount),
            allowanceTotalAmount: desc.GetTradeAllowances().Sum(a => a.ActualAmount),
            taxBasisAmount: exempt + netMinimum + netBasic,
            taxTotalAmount: vatMinimum + vatBasic,
            grandTotalAmount: total,
            duePayableAmount: text(totals, "c:MntPagar") != null ? number(totals, "c:MntPagar") : total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorCfeReader
