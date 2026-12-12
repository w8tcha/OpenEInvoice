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
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

[TestClass]
public sealed class SaveTests : TestBase
{
    [TestMethod]
    public async Task BasicSaveExampleFile()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);

        var targetPath = "output.pdf";
        targetPath = _makeSurePathIsCrossPlatformCompatible(targetPath);

        var descriptor = InvoiceProvider.CreateInvoice();
        await InvoicePdfProcessor.SaveToPdfAsync(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourcePath, descriptor);

        await _AssertEmbeddedInvoiceAsync(targetPath, descriptor);
    } // !BasicSaveExampleFile()


    /// <summary>
    /// not-embedded.pdf uses Arial; without an installed Arial (e.g. on Linux without the Microsoft core fonts) there is nothing to embed
    /// </summary>
    private static void _RequireInstalledArial()
    {
        if (!FontInfoProvider.GetInstalledFonts().Any(f => f.FamilyName.Equals("Arial", StringComparison.OrdinalIgnoreCase)))
        {
            Assert.Inconclusive("Arial is not installed, the fonts of not-embedded.pdf cannot be embedded");
        }
    } // !_RequireInstalledArial()


    [TestMethod]
    public async Task BasicSaveFileAndEmbedFonts()
    {
        _RequireInstalledArial();
        var sourcePath = @"..\..\..\not-embedded.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);

        var targetPath = "output-embedded.pdf";
        targetPath = _makeSurePathIsCrossPlatformCompatible(targetPath);

        var descriptor = InvoiceProvider.CreateInvoice();
        await InvoicePdfProcessor.SaveToPdfAsync(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourcePath, descriptor);

        // load fonts using PDFsharp
        // every font should have its font file embedded
        var fontAppeareanceCount = new Dictionary<string, int>();
        var fontFileOccurs = new Dictionary<string, bool>();
        var document = PdfReader.Open(targetPath);
        Assert.IsGreaterThan(0, document.Pages.Count);

        var resources = document.Pages[0].Elements.GetDictionary("/Resources");
        Assert.IsNotNull(resources);

        var fonts = resources.Elements.GetDictionary("/Font");
        Assert.IsNotNull(fonts);

        foreach (var value in fonts.Elements.Values)
        {
            var reference = value as PdfReference;
            Assert.IsNotNull(reference);
            var font = document.Internals.GetObject(new PdfObjectID(reference.ObjectNumber)) as PdfDictionary;
            Assert.IsNotNull(font);

            var fontDescriptor = font.Elements.GetDictionary("/FontDescriptor");
            Assert.IsNotNull(fontDescriptor);

            var fontName = fontDescriptor.Elements.GetString("/FontName");
            fontName = fontName[1..];
            if (fontName.Contains('+'))
            {
                fontName = fontName[(fontName.IndexOf('+') + 1)..];
            }

            if (!fontAppeareanceCount.TryGetValue(fontName, out int value1))
            {
                fontAppeareanceCount.Add(fontName, 1);
                fontFileOccurs.Add(fontName, false);
            }
            else
            {
                fontAppeareanceCount[fontName] = ++value1;
            }

            if (fontDescriptor.Elements.TryGetValue("/FontFile2", out var element))
            {
                var fontFileRef = element as PdfReference;
                Assert.IsNotNull(fontFileRef);

                var fontObjectNumber = fontFileRef.ObjectNumber;
                var fontFileObj = document.Internals.GetObject(new PdfObjectID(fontObjectNumber));

                Assert.IsInstanceOfType<PdfDictionary>(fontFileObj);
                fontFileOccurs[fontName] = true;                        
            }
        }

        Assert.HasCount(fontFileOccurs.Count, fontAppeareanceCount);
        Assert.IsTrue(fontFileOccurs.Values.All(x => x));
        Assert.IsTrue(fontAppeareanceCount.Values.All(x => x >= 1));
    } // !BasicSaveFileAndEmbedFonts()


    [TestMethod]
    public async Task VeraPdfLikeFontEmbeddingTest()
    {
        _RequireInstalledArial();
        // --- Arrange ---
        var sourcePath = @"..\..\..\not-embedded.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);

        var targetPath = "output-embedded.pdf";
        targetPath = _makeSurePathIsCrossPlatformCompatible(targetPath);

        var descriptor = InvoiceProvider.CreateInvoice();

        // --- Act ---
        await InvoicePdfProcessor.SaveToPdfAsync(
            targetPath,
            ZUGFeRDVersion.Version23,
            Profile.Comfort,
            ZUGFeRDFormats.CII,
            sourcePath,
            descriptor
        );

        Assert.IsTrue(File.Exists(targetPath), "Output PDF was not created.");

        // --- Assert: open pdf and analyse ---
        var document = PdfReader.Open(targetPath);
        Assert.IsGreaterThan(0, document.Pages.Count);

        var usedFonts = new HashSet<string>();
        var embeddedStatus = new Dictionary<string, bool>();

        foreach (var page in document.Pages.Cast<PdfPage>())
        {
            var resources = page.Elements.GetDictionary("/Resources");
            if (resources == null) continue;

            var fonts = resources.Elements.GetDictionary("/Font");
            if (fonts == null) continue;

            foreach (var entry in fonts.Elements)
            {
                if (entry.Value is not PdfReference reference) continue;

                if (document.Internals.GetObject(reference.ObjectID) is not PdfDictionary fontDict) continue;

                var fontDescriptor = fontDict.Elements.GetDictionary("/FontDescriptor");
                Assert.IsNotNull(fontDescriptor, $"FontDescriptor missing for {entry.Key}.");

                var fontName = fontDescriptor.Elements.GetString("/FontName")?.TrimStart('/');
                Assert.IsNotNull(fontName, $"FontName missing for {entry.Key}.");
                usedFonts.Add(fontName);

                var embedded =
                    fontDescriptor.Elements.ContainsKey("/FontFile") ||
                    fontDescriptor.Elements.ContainsKey("/FontFile2") ||
                    fontDescriptor.Elements.ContainsKey("/FontFile3");

                embeddedStatus[fontName] = embedded;
            }
        }

        // not embedded fonts
        var notEmbedded = embeddedStatus.Where(x => !x.Value).Select(x => x.Key).ToList();

        Assert.IsEmpty(
            notEmbedded,
            $"These fonts that are not embedded in PDF: {string.Join(", ", notEmbedded)}");
    } // !VeraPdfLikeFontEmbeddingTest()


    [TestMethod]
    public async Task BasicSaveExampleAsStream()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);                        

        var descriptor = InvoiceProvider.CreateInvoice();

        var targetStream = new MemoryStream();
        await using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read);
        await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, descriptor);

        await _AssertEmbeddedInvoiceAsync(targetStream, descriptor);
    } // !BasicSaveExampleAsStream()


    [TestMethod]
    public async Task BasicSaveFromNonExistingPdfFile()
    {
        var sourcePath = "doesnotexist.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);

        var targetPath = "output.pdf";            
        targetPath = _makeSurePathIsCrossPlatformCompatible(targetPath);

        var descriptor = InvoiceProvider.CreateInvoice();
        await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => InvoicePdfProcessor.SaveToPdfAsync(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourcePath, descriptor));
    } // !BasicSaveFromNonExistingPdfFile()


    [TestMethod]
    public async Task TestFileWithPassword()
    {
        var sourcePath = @"..\..\..\PDFWithPassword.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);

        var targetPath = "output.pdf";
        targetPath = _makeSurePathIsCrossPlatformCompatible(targetPath);

        var descriptor = InvoiceProvider.CreateInvoice();
        const string password = "SecretPassw.rd";
        await InvoicePdfProcessor.SaveToPdfAsync(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourcePath, descriptor, password: password);

        // the password only opens the source: PDF/A does not allow encryption, so the output is not encrypted
        Assert.DoesNotContain("/Encrypt", System.Text.Encoding.Latin1.GetString(await File.ReadAllBytesAsync(targetPath)));

        using var document = PdfReader.Open(targetPath);
        Assert.IsGreaterThan(0, document.Pages.Count);
        Assert.IsTrue(document.Internals.Catalog.Elements.ContainsKey("/AF"), "Invoice is not attached as associated file.");

        var loaded = await InvoicePdfProcessor.LoadFromPdfAsync(targetPath);
        Assert.AreEqual(descriptor.InvoiceNo, loaded.InvoiceNo);
    } // !TestFileWithPassword()


    /// <summary>
    /// /F and /UF of the file specification of the embedded invoice; read with PDFsharp, since the dictionaries are in compressed object streams
    /// </summary>
    private static void _AssertFileSpecificationNames(byte[] pdf, string expectedFilename)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        var fileSpecification = (document.Internals.Catalog.Elements.GetArray("/AF")?.Elements[0] as PdfReference)?.Value as PdfDictionary;
        Assert.IsNotNull(fileSpecification);
        Assert.AreEqual(expectedFilename, fileSpecification.Elements.GetString("/F"));
        Assert.AreEqual(expectedFilename, fileSpecification.Elements.GetString("/UF"));
    } // !_AssertFileSpecificationNames()


    [TestMethod]
    public async Task TestSaveFilenameVersion1()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);
            
        var descriptor = InvoiceProvider.CreateInvoice();
        var targetStream = new MemoryStream();
        await using (var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, descriptor);
        }            

        var pdfRawString = System.Text.Encoding.UTF8.GetString(targetStream.ToArray());

        var designatedFilename = "ZUGFeRD-invoice.xml";
        _AssertFileSpecificationNames(targetStream.ToArray(), designatedFilename);
        Assert.Contains($"<zf:DocumentFileName>{designatedFilename}</zf:DocumentFileName>", pdfRawString);
        Assert.Contains($"<zf:Version>1.0</zf:Version>", pdfRawString);
    } // !TestFileWithPassword()


    [TestMethod]
    public async Task TestSaveFilenameVersion20()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);
            
        var descriptor = InvoiceProvider.CreateInvoice();
        var targetStream = new MemoryStream();
        await using (var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version20, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, descriptor);
        }            

        var pdfRawString = System.Text.Encoding.UTF8.GetString(targetStream.ToArray());

        var designatedFilename = "zugferd-invoice.xml";
        _AssertFileSpecificationNames(targetStream.ToArray(), designatedFilename);
        Assert.Contains($"<zf:DocumentFileName>{designatedFilename}</zf:DocumentFileName>", pdfRawString);
        Assert.Contains($"<zf:Version>1.0</zf:Version>", pdfRawString);
    } // !TestFileWithPassword()


    [TestMethod]
    public async Task TestSaveFilenameVersion23()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);
            
        var descriptor = InvoiceProvider.CreateInvoice();
        var targetStream = new MemoryStream();
        await using (var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, descriptor);
        }            

        var pdfRawString = System.Text.Encoding.UTF8.GetString(targetStream.ToArray());

        var designatedFilename = "factur-x.xml";
        _AssertFileSpecificationNames(targetStream.ToArray(), designatedFilename);
        Assert.Contains($"<fx:DocumentFileName>{designatedFilename}</fx:DocumentFileName>", pdfRawString);
        Assert.Contains($"<fx:Version>1.0</fx:Version>", pdfRawString);
    } // !TestSaveFilenameVersion23()


    [TestMethod]
    public async Task TestSaveFilenameVersion23XRechnung()
    {
        var sourcePath = @"..\..\..\dummy.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);
            
        var descriptor = InvoiceProvider.CreateInvoice();
        var targetStream = new MemoryStream();
        await using (var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, sourceStream, descriptor);
        }            

        var pdfRawString = System.Text.Encoding.UTF8.GetString(targetStream.ToArray());

        var designatedFilename = "xrechnung.xml";
        _AssertFileSpecificationNames(targetStream.ToArray(), designatedFilename);
        Assert.Contains($"<fx:DocumentFileName>{designatedFilename}</fx:DocumentFileName>", pdfRawString);
        Assert.Contains($"<fx:Version>3.0</fx:Version>", pdfRawString);
    } // !TestFileWithPassword()


    [TestMethod]
    public async Task TestWithoutBasefont()
    {
        var sourcePath = @"..\..\..\PDF-without-basefont.pdf";
        sourcePath = _makeSurePathIsCrossPlatformCompatible(sourcePath);
            
        var descriptor = InvoiceProvider.CreateInvoice();
        var targetStream = new MemoryStream();
        await using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read);
        // no exception shall be thrown here, even if the source PDF is missing the BaseFont entry in its font definitions. The save process should be able to handle this gracefully and embed the necessary fonts as needed.
        await InvoicePdfProcessor.SaveToPdfAsync(targetStream, ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII, sourceStream, descriptor);

        await _AssertEmbeddedInvoiceAsync(targetStream, descriptor);
    } // !TestWithoutBasefont()


    private static async Task _AssertEmbeddedInvoiceAsync(string pdfPath, InvoiceDescriptor expected)
    {
        Assert.IsTrue(File.Exists(pdfPath), "Output PDF was not created.");

        var loaded = await InvoicePdfProcessor.LoadFromPdfAsync(pdfPath);
        Assert.IsNotNull(loaded, "No invoice found in output PDF.");
        Assert.AreEqual(expected.InvoiceNo, loaded.InvoiceNo);
    } // !_AssertEmbeddedInvoiceAsync()


    private static async Task _AssertEmbeddedInvoiceAsync(Stream pdfStream, InvoiceDescriptor expected)
    {
        Assert.IsGreaterThan(0L, pdfStream.Length, "Output PDF is empty.");
        pdfStream.Seek(0, SeekOrigin.Begin);

        var loaded = await InvoicePdfProcessor.LoadFromPdfAsync(pdfStream);
        Assert.IsNotNull(loaded, "No invoice found in output PDF.");
        Assert.AreEqual(expected.InvoiceNo, loaded.InvoiceNo);
    } // !_AssertEmbeddedInvoiceAsync()
}
