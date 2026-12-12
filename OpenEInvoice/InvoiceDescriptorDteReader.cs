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
/// Reads the Chilean electronic tax document (DTE) of the Servicio de Impuestos Internos (SII): a DTE, or the first DTE of an EnvioDTE
/// </summary>
internal class InvoiceDescriptorDteReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.IndexOf(InvoiceDescriptorDteWriter.Ns, StringComparison.Ordinal) >= 0
            && Regex.IsMatch(data, @"<(\w+:)?Documento[\s>]", RegexOptions.None, TimeSpan.FromSeconds(1));
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument { XmlResolver = null };
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            var bytes = buffer.ToArray();
            var head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 200));
            if (Regex.IsMatch(head, @"encoding=.(ISO-8859-1|ISO8859-1|LATIN1|WINDOWS-1252)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
            {
                // SII documents are ISO-8859-1; Windows-1252 is not available on .NET without the code pages provider, read it as Latin-1
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                using var latin = new StringReader(Encoding.GetEncoding(28591).GetString(bytes));
                using var xml = XmlReader.Create(latin, settings);
                doc.Load(xml);
            }
            else
            {
                buffer.Position = 0;
                doc.Load(buffer);
            }
        }
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("sii", InvoiceDescriptorDteWriter.Ns);
        var document = doc.SelectSingleNode("//sii:DTE/sii:Documento", ns);
        if (document == null)
        {
            throw new IllegalStreamException("The DTE contains no document");
        }

        string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath, ns)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var header = document.SelectSingleNode("sii:Encabezado", ns);
        var idDoc = header?.SelectSingleNode("sii:IdDoc", ns);
        var type = text(idDoc, "sii:TipoDTE") ?? "33";
        var desc = InvoiceDescriptor.CreateInvoice(text(idDoc, "sii:Folio"), date(idDoc, "sii:FchEmis") ?? DateTime.MinValue, CurrencyCodes.CLP);
        desc.Profile = Profile.Comfort;
        desc.BusinessProcess = type;
        desc.Type = type switch
        {
            "61" => InvoiceType.CreditNote,
            "56" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };
        desc.BillingPeriodStart = date(idDoc, "sii:PeriodoDesde");
        desc.BillingPeriodEnd = date(idDoc, "sii:PeriodoHasta");
        var method = text(idDoc, "sii:MedioPago");
        if (method != null)
        {
            desc.PaymentMeans = new PaymentMeans
            {
                TypeCode = method switch
                {
                    "EF" => PaymentMeansTypeCodes.InCash,
                    "CH" => PaymentMeansTypeCodes.Cheque,
                    "TC" => PaymentMeansTypeCodes.BankCard,
                    "PE" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                    _ => PaymentMeansTypeCodes.ClearingBetweenPartners
                }
            };
        }
        else if (text(idDoc, "sii:FmaPago") == "1")
        {
            desc.PaymentMeans = new PaymentMeans { TypeCode = PaymentMeansTypeCodes.InCash };
        }
        var due = date(idDoc, "sii:FchVenc");
        var terms = text(idDoc, "sii:TermPagoGlosa");
        if (due.HasValue || (terms != null))
        {
            desc.AddTradePaymentTerms(terms ?? string.Empty, due);
        }

        var issuer = header?.SelectSingleNode("sii:Emisor", ns);
        desc.Seller = new Party
        {
            Name = text(issuer, "sii:RznSoc") ?? text(issuer, "sii:RznSocEmisor"),
            Description = text(issuer, "sii:GiroEmis") ?? text(issuer, "sii:GiroEmisor"),
            Street = text(issuer, "sii:DirOrigen"),
            AddressLine3 = text(issuer, "sii:CmnaOrigen"),
            City = text(issuer, "sii:CiudadOrigen") ?? text(issuer, "sii:CmnaOrigen"),
            Country = CountryCodes.CL,
            BranchID = text(issuer, "sii:CdgSIISucur")
        };
        if (text(issuer, "sii:RUTEmisor") is { } sellerRut)
        {
            desc.AddSellerTaxRegistration(sellerRut, TaxRegistrationSchemeID.FC);
        }
        var activities = issuer?.SelectNodes("sii:Acteco", ns)?.Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(a => a.Length > 0).ToList();
        desc.SellerActivityCode = activities?.Count > 0 ? string.Join(",", activities) : null;
        if ((text(issuer, "sii:Telefono") ?? text(issuer, "sii:CorreoEmisor")) != null)
        {
            desc.SellerContact = new Contact { PhoneNo = text(issuer, "sii:Telefono"), EmailAddress = text(issuer, "sii:CorreoEmisor") };
        }

        var receiver = header?.SelectSingleNode("sii:Receptor", ns);
        desc.Buyer = new Party
        {
            Name = text(receiver, "sii:RznSocRecep"),
            Description = text(receiver, "sii:GiroRecep"),
            Street = text(receiver, "sii:DirRecep"),
            AddressLine3 = text(receiver, "sii:CmnaRecep"),
            City = text(receiver, "sii:CiudadRecep") ?? text(receiver, "sii:CmnaRecep"),
            Country = CountryCodes.CL
        };
        if (text(receiver, "sii:RUTRecep") is { } buyerRut && (buyerRut != InvoiceDescriptorDteWriter.ConsumerRut))
        {
            desc.AddBuyerTaxRegistration(buyerRut, TaxRegistrationSchemeID.FC);
        }
        if ((text(receiver, "sii:Contacto") ?? text(receiver, "sii:CorreoRecep")) != null)
        {
            desc.BuyerContact = new Contact { Name = text(receiver, "sii:Contacto"), EmailAddress = text(receiver, "sii:CorreoRecep") };
        }

        // boletas show gross amounts unless IndMntNeto is 2
        var gross = (type == "39") && (text(idDoc, "sii:IndMntNeto") != "2");
        foreach (XmlNode row in document.SelectNodes("sii:Detalle", ns))
        {
            var exempt = InvoiceDescriptorDteWriter.IsExemptType(type) || text(row, "sii:IndExe") is "1" or "2";
            var factor = gross && !exempt ? 1m + (InvoiceDescriptorDteWriter.VatRate / 100m) : 1m;
            var quantity = text(row, "sii:QtyItem") != null ? number(row, "sii:QtyItem") : 1m;
            var amount = Math.Round(number(row, "sii:MontoItem") / factor, 2, MidpointRounding.AwayFromZero);
            var discount = Math.Round(number(row, "sii:DescuentoMonto") / factor, 2, MidpointRounding.AwayFromZero);
            var surcharge = Math.Round(number(row, "sii:RecargoMonto") / factor, 2, MidpointRounding.AwayFromZero);
            var price = text(row, "sii:PrcItem") != null ? Math.Round(number(row, "sii:PrcItem") / factor, 6, MidpointRounding.AwayFromZero) : (quantity != 0m ? (amount + discount - surcharge) / quantity : amount);
            var unit = text(row, "sii:UnmdItem")?.ToUpperInvariant() switch
            {
                "KG" => QuantityCodes.KGM,
                "LT" => QuantityCodes.LTR,
                "MT" => QuantityCodes.MTR,
                "HR" => QuantityCodes.HUR,
                { } code => code.StringToNullableEnum<QuantityCodes>() ?? QuantityCodes.C62,
                _ => QuantityCodes.C62
            };
            var line = desc.AddTradeLineItem(text(row, "sii:NroLinDet"), text(row, "sii:NmbItem") ?? string.Empty,
                description: text(row, "sii:DscItem"),
                netUnitPrice: price,
                unitCode: unit,
                billedQuantity: quantity,
                lineTotalAmount: amount,
                taxType: TaxTypes.VAT,
                categoryCode: exempt ? TaxCategoryCodes.E : TaxCategoryCodes.S,
                taxPercent: exempt ? 0m : InvoiceDescriptorDteWriter.VatRate);
            line.SellerAssignedID = text(row, "sii:CdgItem[sii:TpoCodigo='INT1']/sii:VlrCodigo") ?? text(row, "sii:CdgItem/sii:VlrCodigo");
            if (discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.CLP, null, discount, null, null);
            }
            if (surcharge != 0m)
            {
                line.AddSpecifiedTradeCharge(CurrencyCodes.CLP, null, surcharge, null, null);
            }
        }

        foreach (XmlNode global in document.SelectNodes("sii:DscRcgGlobal", ns))
        {
            var exempt = InvoiceDescriptorDteWriter.IsExemptType(type) || (text(global, "sii:IndExeDR") == "1");
            var category = exempt ? TaxCategoryCodes.E : TaxCategoryCodes.S;
            var percent = exempt ? 0m : InvoiceDescriptorDteWriter.VatRate;
            var value = number(global, "sii:ValorDR");
            if (gross && !exempt && (text(global, "sii:TpoValor") != "%"))
            {
                value = Math.Round(value / (1m + (InvoiceDescriptorDteWriter.VatRate / 100m)), 2, MidpointRounding.AwayFromZero);
            }
            var basis = desc.GetTradeLineItems().Where(l => (l.TaxCategoryCode == category)).Sum(l => l.LineTotalAmount ?? 0m);
            var actual = text(global, "sii:TpoValor") == "%" ? Math.Round(basis * value / 100m, 0, MidpointRounding.AwayFromZero) : value;
            var reason = text(global, "sii:GlosaDR");
            if (text(global, "sii:TpoMov") == "R")
            {
                desc.AddTradeCharge(basis, CurrencyCodes.CLP, actual, reason, TaxTypes.VAT, category, percent);
            }
            else
            {
                desc.AddTradeAllowance(basis, CurrencyCodes.CLP, actual, reason, TaxTypes.VAT, category, percent);
            }
        }

        foreach (XmlNode reference in document.SelectNodes("sii:Referencia", ns))
        {
            var referenceType = text(reference, "sii:TpoDocRef");
            if (referenceType == "801")
            {
                desc.OrderNo = text(reference, "sii:FolioRef") ?? string.Empty;
                desc.OrderDate = date(reference, "sii:FchRef");
                continue;
            }
            if (referenceType is not ("33" or "34" or "56" or "61" or "30" or "32" or "60" or "55"))
            {
                continue;
            }
            desc.AddInvoiceReferencedDocument(text(reference, "sii:FolioRef"), date(reference, "sii:FchRef"));
            var added = desc.GetInvoiceReferencedDocuments();
            added[added.Count - 1].TypeCode = referenceType switch
            {
                "61" or "60" => InvoiceType.CreditNote,
                "56" or "55" => InvoiceType.DebitNote,
                _ => InvoiceType.Invoice
            };
            if (text(reference, "sii:CodRef") is { } code)
            {
                desc.CreditNoteReasonCode = code;
            }
            if ((text(reference, "sii:RazonRef") is { } razon) && !desc.Notes.Any(n => n.Content == razon))
            {
                desc.AddNote(razon);
            }
        }

        var totals = header?.SelectSingleNode("sii:Totales", ns);
        var net = number(totals, "sii:MntNeto");
        var exemptTotal = number(totals, "sii:MntExe");
        var vat = number(totals, "sii:IVA");
        if (net != 0m || vat != 0m)
        {
            desc.AddApplicableTradeTax(net, InvoiceDescriptorDteWriter.VatRate, vat, TaxTypes.VAT, TaxCategoryCodes.S);
        }
        if (exemptTotal != 0m)
        {
            desc.AddApplicableTradeTax(exemptTotal, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.E);
        }
        var lineTotal = desc.GetTradeLineItems().Sum(l => l.LineTotalAmount ?? 0m);
        var total = number(totals, "sii:MntTotal");
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: desc.GetTradeCharges().Sum(c => c.ActualAmount),
            allowanceTotalAmount: desc.GetTradeAllowances().Sum(a => a.ActualAmount),
            taxBasisAmount: net + exemptTotal,
            taxTotalAmount: vat,
            grandTotalAmount: total,
            duePayableAmount: text(totals, "sii:VlrPagar") != null ? number(totals, "sii:VlrPagar") : total);
        return desc;
    } // !Load()
} // !InvoiceDescriptorDteReader
