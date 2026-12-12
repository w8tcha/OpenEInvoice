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

using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenEInvoice.Render.Test;

[TestClass]
public class InvoiceDescriptorHtmlRendererTests
{
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;


    [TestInitialize]
    public void TestInitialize()
    {
        _originalCulture = CultureInfo.CurrentCulture;
    } // !TestInitialize()


    [TestCleanup]
    public void TestCleanup()
    {
        CultureInfo.CurrentCulture = _originalCulture;
    } // !TestCleanup()


    internal static InvoiceDescriptor _CreateInvoice()
    {
        var desc = InvoiceDescriptor.CreateInvoice("RE-2024-001", new DateTime(2024, 3, 5, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetBuyer("Kunden AG", "69876", "Frankfurt", "Kundenstrasse 15", CountryCodes.DE);
        desc.SetSeller("Lieferant GmbH", "80333", "Muenchen", "Lieferantenstrasse 20", CountryCodes.DE);
        desc.AddTradeLineItem(name: "Trennblaetter A4", netUnitPrice: 9.9m, grossUnitPrice: 11m, unitCode: QuantityCodes.H87, billedQuantity: 20m, lineTotalAmount: 198m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, sellerAssignedID: "TB100A4", buyerAssignedID: "B-7");
        desc.AddTradeLineItem(name: "Joghurt Banane", netUnitPrice: 5.5m, unitCode: QuantityCodes.H87, billedQuantity: 50m, lineTotalAmount: 275m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        desc.AddApplicableTradeTax(198m, 19m, 37.62m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.AddApplicableTradeTax(275m, 7m, 19.25m, TaxTypes.VAT, TaxCategoryCodes.S);
        desc.SetTotals(473m, 0m, 0m, 473m, 56.87m, 1529.87m, null, 1529.87m);
        desc.AddNote("Rechnung gemaess Bestellung");
        return desc;
    } // !_CreateInvoice()


    private static int _Count(string html, string value)
    {
        return Regex.Matches(html, Regex.Escape(value)).Count;
    } // !_Count()


    [TestMethod]
    public async Task RendersHeaderPartiesItemsTaxesTotalsAndNotes()
    {
        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(_CreateInvoice());

        StringAssert.StartsWith(html.TrimStart('﻿'), "<!doctype html>");
        StringAssert.Contains(html, "<title>Invoice RE-2024-001</title>");
        StringAssert.Contains(html, "<h1>Invoice RE-2024-001, 2024-03-05</h1>");

        StringAssert.Contains(html, "Kunden AG");
        StringAssert.Contains(html, "69876 Frankfurt");
        StringAssert.Contains(html, "Lieferant GmbH");
        StringAssert.Contains(html, "80333 Muenchen");

        // one table row per line item in the item table, one per tax in the tax table
        Assert.AreEqual(2 + 1 + 2 + 1, _Count(html, "<tr>"));
        StringAssert.Contains(html, "Trennblaetter A4");
        StringAssert.Contains(html, "TB100A4");
        StringAssert.Contains(html, "Buyer assigned id: B-7");
        StringAssert.Contains(html, "11.00");
        StringAssert.Contains(html, "9.90");
        StringAssert.Contains(html, "198.00");
        StringAssert.Contains(html, "Joghurt Banane");

        StringAssert.Contains(html, "<b>37.62</b>");
        StringAssert.Contains(html, "<b>19.25</b>");

        StringAssert.Contains(html, "<dd>473.00</dd>");
        StringAssert.Contains(html, "<dd>56.87</dd>");
        StringAssert.Contains(html, "<dd>1,529.87</dd>");
        StringAssert.Contains(html, "Due Payable");
        Assert.DoesNotContain("Prepaid Amount", html);

        StringAssert.Contains(html, "<p>Rechnung gemaess Bestellung</p>");
    } // !RendersHeaderPartiesItemsTaxesTotalsAndNotes()


    [TestMethod]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    public async Task AmountsDoNotDependOnCurrentCulture(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(_CreateInvoice());

        StringAssert.Contains(html, "<dd>1,529.87</dd>");
        StringAssert.Contains(html, "<h1>Invoice RE-2024-001, 2024-03-05</h1>");
    } // !AmountsDoNotDependOnCurrentCulture()


    [TestMethod]
    public async Task DeliveryNoteIsOnlyRenderedIfPresent()
    {
        var desc = _CreateInvoice();
        var without = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        desc.SetDeliveryNoteReferenceDocument("LS-4711", new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var with = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        Assert.DoesNotContain("Delivery Note", without);
        StringAssert.Contains(with, "Delivery Note");
        StringAssert.Contains(with, "No: LS-4711");
        StringAssert.Contains(with, "Date: 2024-03-01");
    } // !DeliveryNoteIsOnlyRenderedIfPresent()


    [TestMethod]
    public async Task PrepaidAmountIsRenderedIfPresent()
    {
        var desc = _CreateInvoice();
        desc.TotalPrepaidAmount = 500m;

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        StringAssert.Contains(html, "<dt>Prepaid Amount</dt>");
        StringAssert.Contains(html, "<dd>500.00</dd>");
    } // !PrepaidAmountIsRenderedIfPresent()


    [TestMethod]
    public async Task MinimalInvoiceRendersWithoutPartiesItemsAndTotals()
    {
        var desc = InvoiceDescriptor.CreateInvoice("MIN-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        StringAssert.Contains(html, "<h1>Invoice MIN-1, 2024-01-01</h1>");
        Assert.AreEqual(0, _Count(html, "<tr>") - 2, "only the two table header rows are expected");
        StringAssert.EndsWith(html.TrimEnd(), "</html>");
    } // !MinimalInvoiceRendersWithoutPartiesItemsAndTotals()


    [TestMethod]
    public async Task InvoiceTextIsHtmlEscaped()
    {
        const string payload = "<script>alert(1)</script>";
        var desc = InvoiceDescriptor.CreateInvoice("No " + payload, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.SetBuyer("Buyer " + payload, "PC " + payload, "City " + payload, "Street " + payload, CountryCodes.DE);
        desc.SetSeller("Seller & Sons " + payload, "1", "2", "3", CountryCodes.DE);
        desc.ShipTo = new Party { Name = "ShipTo " + payload };
        desc.ShipFrom = new Party { Name = "ShipFrom " + payload };
        desc.SetDeliveryNoteReferenceDocument("DN " + payload);
        desc.AddTradeLineItem(name: "Item " + payload, description: "Desc " + payload, netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, sellerAssignedID: "SID " + payload, buyerAssignedID: "BID " + payload,
            id: new GlobalID(GlobalIDSchemeIdentifiers.GLN, "GID " + payload));
        desc.AddNote("Note " + payload);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        Assert.DoesNotContain("<script>", html);
        StringAssert.Contains(html, "Seller &amp; Sons");
        foreach (var prefix in new[] { "No", "Buyer", "PC", "City", "Street", "ShipTo", "ShipFrom", "DN", "Item", "Desc", "SID", "BID", "GID", "Note" })
        {
            StringAssert.Contains(html, $"{prefix} &lt;script&gt;alert(1)&lt;/script&gt;");
        }
    } // !InvoiceTextIsHtmlEscaped()


    [TestMethod]
    public async Task ProductClassificationsShowCodeAndName()
    {
        var desc = _CreateInvoice();
        var item = desc.GetTradeLineItems()[0];
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, "2022", "8471", "Computers");
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.ZZZ, "1", "X-1", "Custom");

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        StringAssert.Contains(html, "HS 8471: Computers");
        StringAssert.Contains(html, "ZZZ X-1: Custom");
        Assert.DoesNotContain("DesignatedProductClassification", html);
    } // !ProductClassificationsShowCodeAndName()


    [TestMethod]
    public async Task MissingOptionalItemValuesLeaveNoEmptyPlaceholders()
    {
        var desc = InvoiceDescriptor.CreateInvoice("RE-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        desc.AddTradeLineItem(name: "No id", description: "", netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        desc.AddTradeLineItem(name: "With id", netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m,
            id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"));

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        StringAssert.Contains(html, "<small>EAN: 4012345001235</small>");
        Assert.DoesNotContain("<small>: </small>", html);
        Assert.DoesNotContain("<small></small>", html);
        Assert.DoesNotContain("Buyer assigned id", html);
    } // !MissingOptionalItemValuesLeaveNoEmptyPlaceholders()


    [TestMethod]
    public async Task RendersDemoInvoiceFile()
    {
        var path = Path.Combine("..", "..", "..", "..", "..", "demodata", "zugferd22", "zugferd_2p2_EXTENDED_Fremdwaehrung-factur-x.xml");
        var desc = InvoiceDescriptor.Load(path);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        StringAssert.Contains(html, $"Invoice {desc.InvoiceNo}");
        StringAssert.Contains(html, desc.GetTradeLineItems()[0].SellerAssignedID);
        StringAssert.Contains(html, "1,021.91");
    } // !RendersDemoInvoiceFile()
}
