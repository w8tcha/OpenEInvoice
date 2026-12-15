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

namespace OpenEInvoice.Benchmarks;

/// <summary>
/// Input of the benchmarks: demo files of the repository (copied to data/ next to the binary) and generated
/// invoices with a given number of line items, all as bytes so that disk access is not measured.
/// </summary>
internal static class TestData
{
    /// <summary>Name of a generated invoice: "generated-&lt;lines&gt;" (CII 2.3, profile EN 16931).</summary>
    internal const string GeneratedPrefix = "generated-";

    private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>The bytes of a demo file in data/, or of a generated invoice when the name starts with "generated-".</summary>
    internal static byte[] Get(string name)
    {
        if (name.StartsWith(GeneratedPrefix, StringComparison.Ordinal))
        {
            int lines = int.Parse(name.Substring(GeneratedPrefix.Length), System.Globalization.CultureInfo.InvariantCulture);
            using var ms = new MemoryStream();
            CreateInvoice(lines).Save(ms, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII);
            return ms.ToArray();
        }

        return File.ReadAllBytes(Path.Combine(DataDirectory, name));
    }

    /// <summary>A complete EN 16931 invoice with <paramref name="lineCount"/> line items and consistent totals.</summary>
    internal static InvoiceDescriptor CreateInvoice(int lineCount)
    {
        var desc = InvoiceDescriptor.CreateInvoice("RE-2026-0001", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        desc.ReferenceOrderNo = "04011000-12345-34";
        desc.AddNote("Rechnung gemäß Bestellung vom 25.11.2026.");
        desc.AddNote("Lieferant GmbH\r\nLieferantenstraße 20\r\n80333 München\r\nGeschäftsführer: Hans Muster\r\nHandelsregisternummer: H A 123", SubjectCodes.REG);

        desc.SetSeller(name: "Lieferant GmbH", postcode: "80333", city: "München", street: "Lieferantenstraße 20", country: CountryCodes.DE,
            id: string.Empty, globalID: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452"),
            legalOrganization: new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Lieferant GmbH"));
        desc.SetSellerElectronicAddress("DE123456789", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
        desc.SetSellerContact(name: "Max Mustermann", orgunit: "Muster-Einkauf", emailAddress: "Max@Mustermann.de", phoneno: "+49891234567");
        desc.AddSellerTaxRegistration("201/113/40209", TaxRegistrationSchemeID.FC);
        desc.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);

        desc.SetBuyer(name: "Kunden AG Mitte", postcode: "69876", city: "Frankfurt", street: "Kundenstraße 15", country: CountryCodes.DE, id: "GE2020211");
        desc.SetBuyerElectronicAddress("DE2020211", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);

        desc.ActualDeliveryDate = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified);
        desc.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, "Zahlung per SEPA Überweisung.");
        desc.AddCreditorFinancialAccount(iban: "DE02120300000000202051", bic: "BYLADEM1001", name: "Lieferant GmbH");

        decimal lineTotal = 0m;
        for (int i = 1; i <= lineCount; i++)
        {
            decimal price = 1m + (i % 97) * 0.25m;
            decimal quantity = 1 + (i % 7);
            lineTotal += price * quantity;
            desc.AddTradeLineItem(name: $"Artikel {i}",
                description: $"Beschreibung von Artikel {i}",
                unitCode: QuantityCodes.H87,
                sellerAssignedID: $"ART-{i:D6}",
                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"),
                grossUnitPrice: price,
                netUnitPrice: price,
                billedQuantity: quantity,
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 19m);
        }

        decimal taxTotal = Math.Round(lineTotal * 0.19m, 2, MidpointRounding.AwayFromZero);
        desc.AddApplicableTradeTax(basisAmount: lineTotal, percent: 19m, taxAmount: taxTotal, typeCode: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S);
        desc.AddTradePaymentTerms("Zahlbar innerhalb 30 Tagen netto", dueDate: new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        desc.SetTotals(lineTotalAmount: lineTotal, taxBasisAmount: lineTotal, taxTotalAmount: taxTotal,
            grandTotalAmount: lineTotal + taxTotal, duePayableAmount: lineTotal + taxTotal);
        return desc;
    }
}
