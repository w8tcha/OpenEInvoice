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
using System.Text;
using System.Text.RegularExpressions;
using OpenEInvoice.Pdf.Engine;
using OpenEInvoice.Pdf.Rendering;

namespace OpenEInvoice.Pdf.Test;

[TestClass]
public sealed class InvoicePdfRendererTests
{
    [TestMethod]
    public void RendersGermanInvoiceWithSearchableText()
    {
        var invoice = InvoiceProvider.CreateInvoice();

        var pdf = InvoicePdfRenderer.Render(invoice);

        InvoicePdfProcessor.SaveToPdf("tes.pdf", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, invoice);

        var file = PdfFile.Open(pdf);
        Assert.HasCount(1, file.GetPages());
        var text = string.Join("\n", _ExtractText(file, 0));
        foreach (var expected in new[] { "Rechnung", "471102", "Lieferant GmbH", "Kunden AG Mitte", "Trennblätter A4", "Joghurt Banane", "20 Stk.", "198,00", "Gesamtbetrag", "Leitweg-ID", "04011000-12345-34", "IBAN DE02 1203 0000 0000 2020 51", "Seite 1 von 1" })
        {
            Assert.Contains(expected, text);
        }

        Assert.AreEqual("Rechnung 471102", file.Info.GetText("Title"));
    } // !RendersGermanInvoiceWithSearchableText()


    [TestMethod]
    public void RendersEnglishTextsAndCultureFormats()
    {
        var pdf = InvoicePdfRenderer.Render(InvoiceProvider.CreateInvoice(), new InvoiceRenderOptions { Culture = CultureInfo.GetCultureInfo("en-GB") });

        var text = string.Join("\n", _ExtractText(PdfFile.Open(pdf), 0));
        foreach (var expected in new[] { "Invoice", "Invoice number", "20 pcs", "198.00", "Total", "Page 1 of 1", "05/03/2018" })
        {
            Assert.Contains(expected, text);
        }

        Assert.DoesNotContain("Rechnungsnummer", text);
    } // !RendersEnglishTextsAndCultureFormats()


    [TestMethod]
    public void EmbedsSubsetFontsWithToUnicode()
    {
        var pdf = InvoicePdfRenderer.Render(InvoiceProvider.CreateInvoice());

        var file = PdfFile.Open(pdf);
        var fonts = file.GetPages()[0].GetDictionary("Resources").GetDictionary("Font");
        Assert.HasCount(2, fonts.Keys);
        foreach (var key in fonts.Keys)
        {
            var font = fonts.GetDictionary(key);
            Assert.AreEqual("Type0", font.GetName("Subtype"));
            Assert.AreEqual("Identity-H", font.GetName("Encoding"));
            Assert.IsTrue(font.GetDictionary("ToUnicode").IsStream);
            Assert.MatchesRegex("^[A-Z]{6}\\+Lato-(Regular|Bold)$", font.GetName("BaseFont"));

            var descriptor = font.GetArray("DescendantFonts").Get(0) is PdfDictionary cidFont ? cidFont.GetDictionary("FontDescriptor") : null;
            var fontFile = descriptor!.GetDictionary("FontFile2");
            var program = fontFile.DecodeStream();
            Assert.AreEqual(fontFile.GetInteger("Length1"), program.Length);
            Assert.IsLessThan(200_000, program.Length, "only the used glyphs are embedded");
        }

        // the whole invoice is far smaller than the two font files
        Assert.IsLessThan(100_000, pdf.Length);
    } // !EmbedsSubsetFontsWithToUnicode()


    [TestMethod]
    public void BreaksLongInvoicesIntoPagesWithRepeatedHeader()
    {
        var invoice = InvoiceProvider.CreateInvoice();
        for (var i = 0; i < 60; i++)
        {
            invoice.AddTradeLineItem(name: $"Artikel {i}", netUnitPrice: 1m, unitCode: QuantityCodes.H87, billedQuantity: 1, description: "Eine Beschreibung, die über mehrere Zeilen läuft, damit die Positionen mehr Platz brauchen als eine Zeile.", taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        }

        var file = PdfFile.Open(InvoicePdfRenderer.Render(invoice));

        var pages = file.GetPages().Count;
        Assert.IsGreaterThan(2, pages);
        for (var page = 0; page < pages; page++)
        {
            var text = _ExtractText(file, page);
            Assert.Contains($"Seite {page + 1} von {pages}", text);
            if (page > 0)
            {
                Assert.Contains("Rechnung 471102", text, "continuation pages name the invoice");
            }
        }

        Assert.Contains("Bezeichnung", _ExtractText(file, 1), "the table header is repeated");
        Assert.Contains("Artikel 59", string.Join("\n", Enumerable.Range(0, pages).SelectMany(p => _ExtractText(file, p))));
    } // !BreaksLongInvoicesIntoPagesWithRepeatedHeader()


    [TestMethod]
    public void SpellsOutXRechnungCashDiscountAndReverseCharge()
    {
        var invoice = InvoiceDescriptor.CreateInvoice("RE-1", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        invoice.SetSeller("Bau GmbH", "10115", "Berlin", "Weg 1", CountryCodes.DE);
        invoice.SetBuyer("Kunde GmbH", "20095", "Hamburg", "Straße 2", CountryCodes.DE);
        invoice.AddTradeLineItem(name: "Reinigung", netUnitPrice: 100m, unitCode: QuantityCodes.HUR, billedQuantity: 2, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.AE, taxPercent: 0m);
        invoice.AddApplicableTradeTax(200m, 0m, 0m, TaxTypes.VAT, TaxCategoryCodes.AE);
        invoice.SetTotals(lineTotalAmount: 200m, taxBasisAmount: 200m, taxTotalAmount: 0m, grandTotalAmount: 200m, duePayableAmount: 200m);
        invoice.AddTradePaymentTerms("#SKONTO#TAGE=14#PROZENT=2.00#\n", new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

        var text = string.Join("\n", _ExtractText(PdfFile.Open(InvoicePdfRenderer.Render(invoice)), 0));

        Assert.Contains("2 % Skonto (4,00 €) bei Zahlung innerhalb von 14 Tagen", text);
        Assert.DoesNotContain("#SKONTO#", text);
        Assert.Contains("Hinweis zur Umsatzsteuer: Steuerschuldnerschaft des Leistungsempfängers", text);
        Assert.Contains("2 Std.", text);
    } // !SpellsOutXRechnungCashDiscountAndReverseCharge()


    [TestMethod]
    public void ShowsPngLogoWithTransparencyAndJpegLogo()
    {
        var png = _Png(2, 1, colorType: 6, [255, 0, 0, 255, 0, 0, 255, 0]);
        var file = PdfFile.Open(InvoicePdfRenderer.Render(InvoiceProvider.CreateInvoice(), new InvoiceRenderOptions { Logo = png }));
        var logo = file.GetPages()[0].GetDictionary("Resources").GetDictionary("XObject").GetDictionary("Im1");
        Assert.AreEqual(2, logo.GetInteger("Width"));
        Assert.AreEqual("DeviceRGB", logo.GetName("ColorSpace"));
        Assert.AreSequenceEqual(new byte[] { 255, 0 }, logo.GetDictionary("SMask").DecodeStream(), "alpha of both pixels");
        Assert.AreSequenceEqual(new byte[] { 255, 0, 0, 0, 0, 255 }, logo.DecodeStream());

        // a JPEG is embedded unchanged
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0, 11, 8, 0, 3, 0, 4, 3, 1, 0x22, 0, 0xFF, 0xD9 };
        var image = PdfImageResource.FromBytes(jpeg);
        Assert.AreEqual((4, 3), (image.Width, image.Height));
        Assert.AreEqual("DCTDecode", image.XObject.GetName("Filter"));
        Assert.AreSame(jpeg, image.XObject.StreamData);

        Assert.ThrowsExactly<ArgumentException>(() => InvoicePdfRenderer.Render(InvoiceProvider.CreateInvoice(), new InvoiceRenderOptions { Logo =
            [.. "GIF89a...."u8]
        }));
    } // !ShowsPngLogoWithTransparencyAndJpegLogo()


    [TestMethod]
    public async Task SavesHybridInvoiceWithoutSourcePdf()
    {
        var invoice = InvoiceProvider.CreateInvoice();
        using var output = new MemoryStream();

        await InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, invoice, new InvoiceRenderOptions { Culture = CultureInfo.GetCultureInfo("en-US") });

        var file = PdfFile.Open(output.ToArray());
        Assert.IsNotNull(file.Catalog.GetArray("OutputIntents"), "PDF/A output intent");
        Assert.IsNotNull(file.Catalog.GetArray("AF"), "embedded invoice");
        Assert.Contains("Invoice number", _ExtractText(file, 0));
        output.Position = 0;
        Assert.AreEqual("471102", (await InvoicePdfProcessor.LoadFromPdfAsync(output)).InvoiceNo);
    } // !SavesHybridInvoiceWithoutSourcePdf()


    [TestMethod]
    public void WrapsAtWordsAndBreaksOverlongWords()
    {
        var font = new PdfFontResource(new TrueTypeFont(File.ReadAllBytes(_FontPath("Lato-Regular.ttf"))), "F1");

        var lines = PdfDocumentBuilder.Wrap(font, 10, "eins  zwei drei\nvier " + new string('x', 60), 60);

        Assert.IsTrue(lines.All(l => font.Measure(l, 10) <= 60), string.Join("|", lines));
        var vier = lines.IndexOf("vier");
        Assert.IsGreaterThan(0, vier, "line breaks of the text are kept");
        Assert.AreEqual("eins zwei drei", string.Join(" ", lines.Take(vier)), "runs of spaces are collapsed");
        Assert.AreEqual(new string('x', 60), string.Concat(lines.Skip(vier + 1)));
        Assert.IsGreaterThan(vier + 2, lines.Count, "the overlong word is broken");
    } // !WrapsAtWordsAndBreaksOverlongWords()


    [TestMethod]
    public void SubsetKeepsGlyphIdsMetricsAndChecksum()
    {
        var original = new TrueTypeFont(File.ReadAllBytes(_FontPath("Lato-Regular.ttf")));
        var glyphA = original.GetGlyphId('A');
        var glyphUmlaut = original.GetGlyphId('ä');

        var subsetBytes = original.Subset([glyphA, glyphUmlaut]);
        var subset = new TrueTypeFont(subsetBytes);

        Assert.AreEqual(original.GlyphCount, subset.GlyphCount);
        Assert.AreEqual(original.GetAdvance(glyphA), subset.GetAdvance(glyphA));
        Assert.AreEqual(original.GetAdvance(glyphUmlaut), subset.GetAdvance(glyphUmlaut));
        Assert.IsLessThan(original.GlyphCount * 12, subsetBytes.Length - (original.GlyphCount * 8), "outlines of unused glyphs are removed");

        // the checksum of a font with correct checkSumAdjustment is 0xB1B0AFBA
        uint sum = 0;
        for (var i = 0; i < subsetBytes.Length; i += 4)
        {
            sum = unchecked(sum + (uint)((subsetBytes[i] << 24) | (subsetBytes[i + 1] << 16) | (subsetBytes[i + 2] << 8) | subsetBytes[i + 3]));
        }

        Assert.AreEqual(0xB1B0AFBAu, sum);
    } // !SubsetKeepsGlyphIdsMetricsAndChecksum()


    /// <summary>The texts of a page, decoded through the ToUnicode CMaps of its fonts</summary>
    private static List<string> _ExtractText(PdfFile file, int pageIndex)
    {
        var page = file.GetPages()[pageIndex];
        var fonts = page.GetDictionary("Resources").GetDictionary("Font");
        var maps = new Dictionary<string, Dictionary<string, string>>();
        foreach (var key in fonts.Keys)
        {
            var cmap = Encoding.ASCII.GetString(fonts.GetDictionary(key).GetDictionary("ToUnicode").DecodeStream());
            maps[key] = Regex.Matches(cmap, "<([0-9A-F]{4})> <([0-9A-F]+)>")
                .ToDictionary(m => m.Groups[1].Value, m => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(m.Groups[2].Value)));
        }

        var content = Encoding.ASCII.GetString(page.GetDictionary("Contents").DecodeStream());
        return
        [
            .. Regex.Matches(content, @"/(F\d+) [\d.]+ Tf [-\d.]+ [-\d.]+ Td <([0-9A-F]*)> Tj")
                .Select(m => string.Concat(Enumerable.Range(0, m.Groups[2].Value.Length / 4)
                    .Select(i => maps[m.Groups[1].Value][m.Groups[2].Value.Substring(i * 4, 4)])))
        ];
    } // !_ExtractText()


    /// <summary>An 8 bit PNG without filtering, enough for the image reader</summary>
    private static byte[] _Png(int width, int height, byte colorType, byte[] pixels)
    {
        var channels = colorType switch { 6 => 4, 2 => 3, 4 => 2, _ => 1 };
        var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0); // filter type None
            raw.Write(pixels, y * width * channels, width * channels);
        }

        var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        void Chunk(string type, byte[] data)
        {
            png.Write([(byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length]);
            png.Write(Encoding.ASCII.GetBytes(type));
            png.Write(data);
            png.Write([0, 0, 0, 0]); // CRC, not checked
        }

        Chunk("IHDR", [0, 0, 0, (byte)width, 0, 0, 0, (byte)height, 8, colorType, 0, 0, 0]);
        Chunk("IDAT", PdfFilters.Deflate(raw.ToArray()));
        Chunk("IEND", []);
        return png.ToArray();
    } // !_Png()


    private static string _FontPath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "OpenEInvoice.Pdf", "Resources", "Fonts", name);
}
