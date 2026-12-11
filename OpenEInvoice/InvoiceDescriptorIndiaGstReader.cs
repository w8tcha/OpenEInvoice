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
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the Indian GST e-invoice (JSON according to schema INV-01 of the Invoice Registration Portal)
/// </summary>
internal class InvoiceDescriptorIndiaGstReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
        var data = reader.ReadToEnd();
        stream.Position = oldStreamPosition;
        return data.TrimStart().StartsWith("{", StringComparison.Ordinal) && data.Contains("\"TranDtls\"") && data.Contains("\"DocDtls\"") && data.Contains("\"ItemList\"");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        var doc = new XmlDocument();
        using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
        {
            doc.Load(reader);
        }
        var root = doc.DocumentElement;

        static string text(XmlNode node, string xpath)
        {
            var value = node?.SelectSingleNode(xpath)?.InnerText?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        static decimal number(XmlNode node, string xpath) => decimal.TryParse(text(node, xpath), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        static DateTime? date(XmlNode node, string xpath) => DateTime.TryParseExact(text(node, xpath), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

        var supplyType = text(root, "TranDtls/SupTyp") ?? "B2B";
        var export = supplyType.StartsWith("EXP", StringComparison.Ordinal);
        var desc = InvoiceDescriptor.CreateInvoice(text(root, "DocDtls/No"), date(root, "DocDtls/Dt") ?? DateTime.MinValue, CurrencyCodes.INR);
        desc.Profile = Profile.Comfort;
        desc.Type = text(root, "DocDtls/Typ") switch
        {
            "CRN" => InvoiceType.CreditNote,
            "DBN" => InvoiceType.DebitNote,
            _ => InvoiceType.Invoice
        };

        desc.Seller = _ReadParty(root.SelectSingleNode("SellerDtls"), text);
        if (text(root, "SellerDtls/Gstin") is { } sellerGstin && (sellerGstin != InvoiceDescriptorIndiaGstWriter.UnregisteredPerson))
        {
            desc.AddSellerTaxRegistration(sellerGstin, TaxRegistrationSchemeID.VA);
        }
        desc.SellerContact = _ReadContact(root.SelectSingleNode("SellerDtls"), text);
        desc.Buyer = _ReadParty(root.SelectSingleNode("BuyerDtls"), text);
        if (text(root, "BuyerDtls/Gstin") is { } buyerGstin && (buyerGstin != InvoiceDescriptorIndiaGstWriter.UnregisteredPerson))
        {
            desc.AddBuyerTaxRegistration(buyerGstin, TaxRegistrationSchemeID.VA);
        }
        desc.BuyerContact = _ReadContact(root.SelectSingleNode("BuyerDtls"), text);
        if (export)
        {
            desc.Buyer.Country = text(root, "ExpDtls/CntCode")?.StringToNullableEnum<CountryCodes>();
            desc.Buyer.Postcode = null;
            desc.Buyer.CountrySubdivisionName = null;
        }
        if (root.SelectSingleNode("ShipDtls") is { } ship)
        {
            desc.ShipTo = _ReadParty(ship, text);
            desc.ShipTo.Name = text(ship, "LglNm");
        }

        foreach (XmlNode row in root.SelectNodes("ItemList/item"))
        {
            var rate = number(row, "GstRt");
            var unit = text(row, "Unit");
            var line = desc.AddTradeLineItem(text(row, "SlNo") ?? (desc.GetTradeLineItems().Count + 1).ToString(CultureInfo.InvariantCulture), text(row, "PrdDesc") ?? string.Empty,
                netUnitPrice: number(row, "UnitPrice"),
                unitCode: InvoiceDescriptorIndiaGstWriter.Units.FirstOrDefault(u => u.Value == unit).Value != null ? InvoiceDescriptorIndiaGstWriter.Units.First(u => u.Value == unit).Key : QuantityCodes.C62,
                billedQuantity: number(row, "Qty") is var quantity && quantity > 0m ? quantity : 1m,
                lineTotalAmount: number(row, "AssAmt"),
                taxType: TaxTypes.VAT,
                categoryCode: rate != 0m ? TaxCategoryCodes.S : (export ? TaxCategoryCodes.G : TaxCategoryCodes.E),
                taxPercent: rate,
                id: text(row, "Barcde") is { } barcode ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, barcode) : null);
            if (text(row, "HsnCd") is { } hsn)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, hsn);
            }
            if (number(row, "Discount") is var discount && discount != 0m)
            {
                line.AddSpecifiedTradeAllowance(CurrencyCodes.INR, number(row, "TotAmt"), discount, "Discount");
            }
            if (number(row, "CesRt") is var cess && cess != 0m)
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "CESS", CategoryCode = TaxCategoryCodes.S, Percent = cess, TaxAmount = number(row, "CesAmt") });
            }
            if (number(row, "StateCesRt") is var stateCess && stateCess != 0m)
            {
                line.AdditionalTaxes.Add(new TradeLineItemTax { TypeCode = TaxTypes.OTH, SchemeName = "STATECESS", CategoryCode = TaxCategoryCodes.S, Percent = stateCess, TaxAmount = number(row, "StateCesAmt") });
            }
            if (text(row, "OrgCntry")?.StringToNullableEnum<CountryCodes>() is { } origin)
            {
                line.OriginTradeCountry = origin;
            }
        }

        // GST breakdown by category and rate
        foreach (var group in root.SelectNodes("ItemList/item").Cast<XmlNode>().GroupBy(r => number(r, "GstRt")))
        {
            var basis = group.Sum(r => number(r, "AssAmt"));
            var gst = group.Sum(r => number(r, "IgstAmt") + number(r, "CgstAmt") + number(r, "SgstAmt"));
            desc.AddApplicableTradeTax(basis, group.Key, gst, TaxTypes.VAT, group.Key != 0m ? TaxCategoryCodes.S : (export ? TaxCategoryCodes.G : TaxCategoryCodes.E));
        }

        var otherCharges = number(root, "ValDtls/OthChrg");
        if (otherCharges != 0m)
        {
            desc.AddTradeCharge(null, CurrencyCodes.INR, otherCharges, "Other charges", TaxTypes.VAT, TaxCategoryCodes.O, 0m);
            desc.AddApplicableTradeTax(otherCharges, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.O);
        }

        // payment and references
        var mode = text(root, "PayDtls/Mode")?.Replace(" ", string.Empty).ToUpperInvariant() switch
        {
            "CASH" => PaymentMeansTypeCodes.InCash,
            "CHEQUE" => PaymentMeansTypeCodes.Cheque,
            "DIRECTDEBIT" => PaymentMeansTypeCodes.DirectDebit,
            "CREDITTRANSFER" => PaymentMeansTypeCodes.CreditTransferNonSEPA,
            null => (PaymentMeansTypeCodes?)null,
            _ => PaymentMeansTypeCodes.InstrumentNotDefined
        };
        if (mode.HasValue)
        {
            desc.SetPaymentMeans(mode.Value);
        }
        if (text(root, "PayDtls/AccDet") is { } account)
        {
            desc.AddCreditorFinancialAccount(account, text(root, "PayDtls/FinInsBr"), name: text(root, "PayDtls/Nm"));
        }
        var creditDays = text(root, "PayDtls/CrDay");
        var payTerm = text(root, "PayDtls/PayTerm");
        if ((payTerm != null) || (creditDays != null))
        {
            desc.AddTradePaymentTerms(payTerm ?? string.Empty, creditDays != null ? desc.InvoiceDate?.AddDays((double)number(root, "PayDtls/CrDay")) : null);
        }
        if (text(root, "RefDtls/InvRm") is { } remark)
        {
            desc.AddNote(remark);
        }
        if (date(root, "RefDtls/DocPerdDtls/InvStDt") is { } start)
        {
            desc.BillingPeriodStart = start;
            desc.BillingPeriodEnd = date(root, "RefDtls/DocPerdDtls/InvEndDt");
        }
        foreach (XmlNode reference in root.SelectNodes("RefDtls/PrecDocDtls/item"))
        {
            desc.AddInvoiceReferencedDocument(text(reference, "InvNo"), date(reference, "InvDt"));
        }
        if (text(root, "RefDtls/ContrDtls/item/PORefr") is { } order)
        {
            desc.SetBuyerOrderReferenceDocument(order, date(root, "RefDtls/ContrDtls/item/PORefDt"));
        }
        if (text(root, "RefDtls/ContrDtls/item/ContrRefr") is { } contract)
        {
            desc.ContractReferencedDocument = new ContractReferencedDocument { ID = contract };
        }

        // totals
        var lineTotal = root.SelectNodes("ItemList/item").Cast<XmlNode>().Sum(r => number(r, "AssAmt"));
        var taxTotal = number(root, "ValDtls/CgstVal") + number(root, "ValDtls/SgstVal") + number(root, "ValDtls/IgstVal") + number(root, "ValDtls/CesVal") + number(root, "ValDtls/StCesVal");
        var rounding = number(root, "ValDtls/RndOffAmt");
        var total = number(root, "ValDtls/TotInvVal");
        desc.SetTotals(lineTotalAmount: lineTotal,
            chargeTotalAmount: otherCharges != 0m ? otherCharges : null,
            taxBasisAmount: lineTotal + otherCharges,
            taxTotalAmount: taxTotal,
            grandTotalAmount: total - rounding,
            roundingAmount: rounding != 0m ? rounding : null,
            duePayableAmount: total);
        return desc;
    } // !Load()


    private static Party _ReadParty(XmlNode node, Func<XmlNode, string, string> text)
    {
        var state = text(node, "Stcd")?.PadLeft(2, '0');
        var pin = text(node, "Pin");
        return new Party
        {
            Name = text(node, "LglNm"),
            SpecifiedLegalOrganization = text(node, "TrdNm") is { } tradeName ? new LegalOrganization { TradingBusinessName = tradeName } : null,
            Street = text(node, "Addr1"),
            Street2 = text(node, "Addr2"),
            City = text(node, "Loc"),
            Postcode = pin,
            CountrySubdivisionName = (state != null) && InvoiceDescriptorIndiaGstWriter.States.TryGetValue(state, out var name) ? name : null,
            Country = CountryCodes.IN
        };
    } // !_ReadParty()


    private static Contact _ReadContact(XmlNode node, Func<XmlNode, string, string> text)
    {
        var phone = text(node, "Ph");
        var email = text(node, "Em");
        return (phone == null) && (email == null) ? null : new Contact { PhoneNo = phone, EmailAddress = email };
    } // !_ReadContact()
} // !InvoiceDescriptorIndiaGstReader
