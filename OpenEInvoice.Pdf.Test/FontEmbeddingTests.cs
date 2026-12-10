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

using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// Saves hand-built PDFs that reference fonts without font programs and checks which fonts get embedded.
/// </summary>
[TestClass]
public sealed class FontEmbeddingTests
{
    private static InstalledFont _PickInstalledFont()
    {
        // a font whose full name can be written as a PDF name without escaping
        var font = FontInfoProvider.GetInstalledFonts()
            .Where(f => f.FilePath.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
            .Where(f => f.FamilyName.Length > 0 && f.FamilyName.All(char.IsAsciiLetterOrDigit))
            .OrderBy(f => f.FamilyName, StringComparer.Ordinal)
            .FirstOrDefault();
        if (font == null)
        {
            Assert.Inconclusive("No installed TrueType font with a plain name found");
        }
        return font;
    } // !_PickInstalledFont()


    private static PdfDictionary _AddFont(PdfDocument document, PdfDictionary fonts, string key, string baseFont, bool withDescriptor = true, PdfDictionary? sharedDescriptor = null, bool embedded = false)
    {
        var font = new PdfDictionary(document);
        font.Elements.Add("/Type", new PdfName("/Font"));
        font.Elements.Add("/Subtype", new PdfName("/TrueType"));
        font.Elements.Add("/BaseFont", new PdfName("/" + baseFont));

        if (withDescriptor)
        {
            var descriptor = sharedDescriptor;
            if (descriptor == null)
            {
                descriptor = new PdfDictionary(document);
                descriptor.Elements.Add("/Type", new PdfName("/FontDescriptor"));
                descriptor.Elements.Add("/FontName", new PdfName("/" + baseFont));
                descriptor.Elements.Add("/Flags", new PdfInteger(32));
                if (embedded)
                {
                    var fontFile = new PdfDictionary(document);
                    fontFile.CreateStream([0, 1, 2, 3]);
                    document.Internals.AddObject(fontFile);
                    descriptor.Elements.Add("/FontFile2", fontFile.Reference);
                }
                document.Internals.AddObject(descriptor);
            }
            font.Elements.Add("/FontDescriptor", descriptor.Reference);
        }

        document.Internals.AddObject(font);
        fonts.Elements.Add(key, font.Reference);
        return font;
    } // !_AddFont()


    private static PdfDictionary _FontsOf(PdfPage page)
    {
        var fonts = new PdfDictionary(page.Owner);
        page.Resources.Elements["/Font"] = fonts;
        return fonts;
    } // !_FontsOf()


    private static async Task<PdfDocument> _SaveAndOpenAsync(PdfDocument source)
    {
        using var sourceStream = new MemoryStream();
        await source.SaveAsync(sourceStream, false);
        sourceStream.Seek(0, SeekOrigin.Begin);

        using var output = new MemoryStream();
        await InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, InvoiceProvider.CreateInvoice());
        output.Seek(0, SeekOrigin.Begin);
        return PdfReader.Open(output, PdfDocumentOpenMode.Import);
    } // !_SaveAndOpenAsync()


    private static PdfDictionary _GetDescriptor(PdfDocument document, int pageIndex, string fontKey)
    {
        var font = document.Pages[pageIndex].Resources.Elements.GetDictionary("/Font")!.Elements.GetDictionary(fontKey);
        Assert.IsNotNull(font, $"Font {fontKey} missing on page {pageIndex}");
        var descriptor = font.Elements.GetDictionary("/FontDescriptor");
        Assert.IsNotNull(descriptor);
        return descriptor;
    } // !_GetDescriptor()


    [TestMethod]
    public async Task EmbedsInstalledFontProgramIntoDescriptor()
    {
        var installedFont = _PickInstalledFont();

        var source = new PdfDocument();
        var page = source.AddPage();
        // subset prefix must be ignored when looking up the font
        _AddFont(source, _FontsOf(page), "/F1", "ABCDEF+" + installedFont.FamilyName);

        using var result = await _SaveAndOpenAsync(source);

        var fontFile = _GetDescriptor(result, 0, "/F1").Elements.GetDictionary("/FontFile2");
        Assert.IsNotNull(fontFile, "font program was not embedded");
        var expected = await File.ReadAllBytesAsync(installedFont.FilePath);
        Assert.AreEqual(expected.Length, fontFile.Elements.GetInteger("/Length1"));
        CollectionAssert.AreEqual(expected, fontFile.Stream.UnfilteredValue);
    } // !EmbedsInstalledFontProgramIntoDescriptor()


    [TestMethod]
    public async Task EmbedsSharedDescriptorOnlyOnce()
    {
        var installedFont = _PickInstalledFont();

        var source = new PdfDocument();
        var page1 = source.AddPage();
        var page2 = source.AddPage();
        var font = _AddFont(source, _FontsOf(page1), "/F1", installedFont.FamilyName);
        _AddFont(source, _FontsOf(page2), "/F1", installedFont.FamilyName, sharedDescriptor: font.Elements.GetDictionary("/FontDescriptor"));

        using var result = await _SaveAndOpenAsync(source);

        var descriptor1 = _GetDescriptor(result, 0, "/F1");
        var descriptor2 = _GetDescriptor(result, 1, "/F1");
        Assert.AreSame(descriptor1, descriptor2);
        Assert.IsTrue(descriptor1.Elements.ContainsKey("/FontFile2"));

        // only one font program stream for the shared descriptor
        var fontPrograms = result.Internals.GetAllObjects()
            .OfType<PdfDictionary>()
            .Count(d => d.Elements.ContainsKey("/Length1"));
        Assert.AreEqual(1, fontPrograms);
    } // !EmbedsSharedDescriptorOnlyOnce()


    [TestMethod]
    public async Task KeepsAlreadyEmbeddedFontsAndSkipsUnknownOnes()
    {
        var source = new PdfDocument();
        var page = source.AddPage();
        var fonts = _FontsOf(page);
        _AddFont(source, fonts, "/Embedded", "SomeEmbeddedFont", embedded: true);
        _AddFont(source, fonts, "/Unknown", "NoSuchFontInstalledAnywhere");
        _AddFont(source, fonts, "/NoDescriptor", "Helvetica", withDescriptor: false);

        using var result = await _SaveAndOpenAsync(source);

        var embedded = _GetDescriptor(result, 0, "/Embedded").Elements.GetDictionary("/FontFile2");
        Assert.IsNotNull(embedded);
        CollectionAssert.AreEqual(new byte[] { 0, 1, 2, 3 }, embedded.Stream.Value);

        Assert.IsFalse(_GetDescriptor(result, 0, "/Unknown").Elements.ContainsKey("/FontFile2"));

        var standardFont = result.Pages[0].Resources.Elements.GetDictionary("/Font")!.Elements.GetDictionary("/NoDescriptor");
        Assert.IsNotNull(standardFont);
        Assert.IsFalse(standardFont.Elements.ContainsKey("/FontDescriptor"));
    } // !KeepsAlreadyEmbeddedFontsAndSkipsUnknownOnes()
}
