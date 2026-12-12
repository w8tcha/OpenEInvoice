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
        return Regex.Count(html, Regex.Escape(value));
    } // !_Count()


    [TestMethod]
    public async Task RendersHeaderPartiesItemsTaxesTotalsAndNotes()
    {
        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(_CreateInvoice());

        Assert.StartsWith("<!doctype html>", html.TrimStart('﻿'));
        Assert.Contains("<title>Invoice RE-2024-001</title>", html);
        Assert.Contains("<h1>Invoice RE-2024-001, 2024-03-05</h1>", html);

        Assert.Contains("Kunden AG", html);
        Assert.Contains("69876 Frankfurt", html);
        Assert.Contains("Lieferant GmbH", html);
        Assert.Contains("80333 Muenchen", html);

        // one table row per line item in the item table, one per tax in the tax table
        Assert.AreEqual(2 + 1 + 2 + 1, _Count(html, "<tr>"));
        Assert.Contains("Trennblaetter A4", html);
        Assert.Contains("TB100A4", html);
        Assert.Contains("Buyer assigned id: B-7", html);
        Assert.Contains("11.00", html);
        Assert.Contains("9.90", html);
        Assert.Contains("198.00", html);
        Assert.Contains("Joghurt Banane", html);

        Assert.Contains("<b>37.62</b>", html);
        Assert.Contains("<b>19.25</b>", html);

        Assert.Contains("<dd>473.00</dd>", html);
        Assert.Contains("<dd>56.87</dd>", html);
        Assert.Contains("<dd>1,529.87</dd>", html);
        Assert.Contains("Due Payable", html);
        Assert.DoesNotContain("Prepaid Amount", html);

        Assert.Contains("<p>Rechnung gemaess Bestellung</p>", html);
    } // !RendersHeaderPartiesItemsTaxesTotalsAndNotes()


    [TestMethod]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    public async Task AmountsDoNotDependOnCurrentCulture(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(_CreateInvoice());

        Assert.Contains("<dd>1,529.87</dd>", html);
        Assert.Contains("<h1>Invoice RE-2024-001, 2024-03-05</h1>", html);
    } // !AmountsDoNotDependOnCurrentCulture()


    [TestMethod]
    public async Task DeliveryNoteIsOnlyRenderedIfPresent()
    {
        var desc = _CreateInvoice();
        var without = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        desc.SetDeliveryNoteReferenceDocument("LS-4711", new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var with = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        Assert.DoesNotContain("Delivery Note", without);
        Assert.Contains("Delivery Note", with);
        Assert.Contains("No: LS-4711", with);
        Assert.Contains("Date: 2024-03-01", with);
    } // !DeliveryNoteIsOnlyRenderedIfPresent()


    [TestMethod]
    public async Task PrepaidAmountIsRenderedIfPresent()
    {
        var desc = _CreateInvoice();
        desc.TotalPrepaidAmount = 500m;

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        Assert.Contains("<dt>Prepaid Amount</dt>", html);
        Assert.Contains("<dd>500.00</dd>", html);
    } // !PrepaidAmountIsRenderedIfPresent()


    [TestMethod]
    public async Task MinimalInvoiceRendersWithoutPartiesItemsAndTotals()
    {
        var desc = InvoiceDescriptor.CreateInvoice("MIN-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);

        var html = await InvoiceDescriptorHtmlRenderer.RenderAsync(desc);

        Assert.Contains("<h1>Invoice MIN-1, 2024-01-01</h1>", html);
        Assert.AreEqual(0, _Count(html, "<tr>") - 2, "only the two table header rows are expected");
        Assert.EndsWith("</html>", html.TrimEnd());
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
        Assert.Contains("Seller &amp; Sons", html);
        foreach (var prefix in new[] { "No", "Buyer", "PC", "City", "Street", "ShipTo", "ShipFrom", "DN", "Item", "Desc", "SID", "BID", "GID", "Note" })
        {
            Assert.Contains($"{prefix} &lt;script&gt;alert(1)&lt;/script&gt;", html);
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

        Assert.Contains("HS 8471: Computers", html);
        Assert.Contains("ZZZ X-1: Custom", html);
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

        Assert.Contains("<small>EAN: 4012345001235</small>", html);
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

        Assert.Contains($"Invoice {desc.InvoiceNo}", html);
        Assert.Contains(desc.GetTradeLineItems()[0].SellerAssignedID, html);
        Assert.Contains("1,021.91", html);
    } // !RendersDemoInvoiceFile()
}
