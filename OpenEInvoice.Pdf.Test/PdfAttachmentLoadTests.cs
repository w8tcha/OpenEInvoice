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

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// Tests for reading the invoice XML from PDF files with different attachment layouts.
/// The PDFs are built in memory with PDFsharp so every layout can be described precisely.
/// </summary>
[TestClass]
public sealed class PdfAttachmentLoadTests : TestBase
{
    private sealed record Attachment(string FileName, byte[] Content, bool Compress = true, bool DirectFilespec = false);


    private static byte[] _InvoiceXml(ZUGFeRDVersion version = ZUGFeRDVersion.Version23, Profile profile = Profile.Comfort)
    {
        using var ms = new MemoryStream();
        InvoiceProvider.CreateInvoice().Save(ms, version, profile);
        return ms.ToArray();
    } // !_InvoiceXml()


    /// <summary>
    /// Creates a one page PDF that lists the given attachments in the catalog /AF array
    /// </summary>
    private static MemoryStream _CreatePdf(params Attachment[] attachments)
    {
        var document = new PdfDocument();
        document.AddPage();

        if (attachments.Length > 0)
        {
            var afArray = new PdfArray();
            foreach (var attachment in attachments)
            {
                var fileStream = new PdfDictionary();
                if (attachment.Compress)
                {
                    fileStream.CreateStream(PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(attachment.Content));
                    fileStream.Elements.Add("/Filter", new PdfName("/FlateDecode"));
                }
                else
                {
                    fileStream.CreateStream(attachment.Content);
                }
                fileStream.Elements.Add("/Type", new PdfName("/EmbeddedFile"));
                document.Internals.AddObject(fileStream);

                var efDict = new PdfDictionary();
                efDict.Elements.Add("/F", fileStream.Reference);

                var filespec = new PdfDictionary();
                filespec.Elements.Add("/Type", new PdfName("/Filespec"));
                filespec.Elements.Add("/F", new PdfString(attachment.FileName));
                filespec.Elements.Add("/UF", new PdfString(attachment.FileName));
                filespec.Elements.Add("/EF", efDict);

                if (attachment.DirectFilespec)
                {
                    afArray.Elements.Add(filespec);
                }
                else
                {
                    document.Internals.AddObject(filespec);
                    afArray.Elements.Add(filespec.Reference!);
                }
            }
            document.Internals.Catalog.Elements.Add("/AF", afArray);
        }

        var output = new MemoryStream();
        document.Save(output, false);
        output.Seek(0, SeekOrigin.Begin);
        return output;
    } // !_CreatePdf()


    [TestMethod]
    [DataRow("factur-x.xml")]
    [DataRow("zugferd-invoice.xml")]
    [DataRow("ZUGFeRD-invoice.xml")]
    [DataRow("xrechnung.xml")]
    [DataRow("zugferd.xml")]
    [DataRow("FACTUR-X.XML")]
    public async Task LoadFindsInvoiceUnderAllKnownFileNames(string fileName)
    {
        using var pdf = _CreatePdf(new Attachment(fileName, _InvoiceXml()));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
        Assert.AreEqual(Profile.Comfort, desc.Profile);
    } // !LoadFindsInvoiceUnderAllKnownFileNames()


    [TestMethod]
    [DataRow("invoice.xml")]
    [DataRow("factur-x.xml.bak")]
    [DataRow("readme.txt")]
    public async Task LoadReturnsNullForUnknownAttachmentName(string fileName)
    {
        using var pdf = _CreatePdf(new Attachment(fileName, _InvoiceXml()));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNull(desc);
    } // !LoadReturnsNullForUnknownAttachmentName()


    [TestMethod]
    public async Task LoadReturnsNullForEmptyAssociatedFilesArray()
    {
        var document = new PdfDocument();
        document.AddPage();
        document.Internals.Catalog.Elements.Add("/AF", new PdfArray());
        using var pdf = new MemoryStream();
        await document.SaveAsync(pdf, false);
        pdf.Seek(0, SeekOrigin.Begin);

        Assert.IsNull(await InvoicePdfProcessor.LoadFromPdfAsync(pdf));
    } // !LoadReturnsNullForEmptyAssociatedFilesArray()


    [TestMethod]
    public async Task LoadSkipsOtherAttachmentsAndPicksTheInvoice()
    {
        using var pdf = _CreatePdf(
            new Attachment("picture.png", [0x89, 0x50, 0x4E, 0x47]),
            new Attachment("appendix.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7")),
            new Attachment("xrechnung.xml", _InvoiceXml(ZUGFeRDVersion.Version23, Profile.XRechnung)));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
        Assert.AreEqual(Profile.XRechnung, desc.Profile);
    } // !LoadSkipsOtherAttachmentsAndPicksTheInvoice()


    [TestMethod]
    public async Task LoadUsesFirstInvoiceAttachmentIfThereAreSeveral()
    {
        var first = InvoiceProvider.CreateInvoice();
        first.InvoiceNo = "FIRST";
        var second = InvoiceProvider.CreateInvoice();
        second.InvoiceNo = "SECOND";

        using var firstXml = new MemoryStream();
        first.Save(firstXml, ZUGFeRDVersion.Version23, Profile.Comfort);
        using var secondXml = new MemoryStream();
        second.Save(secondXml, ZUGFeRDVersion.Version23, Profile.Comfort);

        using var pdf = _CreatePdf(new Attachment("factur-x.xml", firstXml.ToArray()), new Attachment("zugferd-invoice.xml", secondXml.ToArray()));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("FIRST", desc.InvoiceNo);
    } // !LoadUsesFirstInvoiceAttachmentIfThereAreSeveral()


    [TestMethod]
    public async Task LoadFindsInvoiceInDirectFileSpecification()
    {
        // the /AF array may hold the file specification dictionaries directly instead of references to them
        using var pdf = _CreatePdf(new Attachment("readme.txt", [0x41], DirectFilespec: true), new Attachment("factur-x.xml", _InvoiceXml(), DirectFilespec: true));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
    } // !LoadFindsInvoiceInDirectFileSpecification()


    [TestMethod]
    public async Task LoadReadsUncompressedAttachment()
    {
        using var pdf = _CreatePdf(new Attachment("factur-x.xml", _InvoiceXml(), Compress: false));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
    } // !LoadReadsUncompressedAttachment()


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LoadStripsUtf8ByteOrderMark(bool compress)
    {
        var xml = _InvoiceXml();
        var hasBom = xml.Length >= 3 && xml[0] == 0xEF && xml[1] == 0xBB && xml[2] == 0xBF;
        byte[] withBom = hasBom ? xml : [0xEF, 0xBB, 0xBF, .. xml];

        using var pdf = _CreatePdf(new Attachment("factur-x.xml", withBom, Compress: compress));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
    } // !LoadStripsUtf8ByteOrderMark()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Extended)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Extended)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung)]
    public async Task LoadDetectsVersionOfEmbeddedXml(ZUGFeRDVersion version, Profile profile)
    {
        using var pdf = _CreatePdf(new Attachment("factur-x.xml", _InvoiceXml(version, profile)));

        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(pdf);

        Assert.IsNotNull(desc);
        Assert.AreEqual("471102", desc.InvoiceNo);
        Assert.AreEqual(profile, desc.Profile);
    } // !LoadDetectsVersionOfEmbeddedXml()


    [TestMethod]
    public void LoadThrowsForPdfWithoutAssociatedFiles()
    {
        using var pdf = _CreatePdf();

        var ex = Assert.ThrowsExactly<InvalidDataException>(() => InvoicePdfProcessor.LoadFromPdf(pdf));
        StringAssert.StartsWith(ex.Message, "Could not find PDF Element AF");
    } // !LoadThrowsForPdfWithoutAssociatedFiles()


    [TestMethod]
    public async Task LoadThrowsForStreamThatIsNoPdf()
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><root/>"));

        await Assert.ThrowsAsync<Exception>(() => InvoicePdfProcessor.LoadFromPdfAsync(stream));
    } // !LoadThrowsForStreamThatIsNoPdf()


    [TestMethod]
    public async Task LoadThrowsForEmptyStream()
    {
        using var stream = new MemoryStream();

        await Assert.ThrowsAsync<Exception>(() => InvoicePdfProcessor.LoadFromPdfAsync(stream));
    } // !LoadThrowsForEmptyStream()


    [TestMethod]
    public void SynchronousLoadFromPathAndStreamReturnTheSameInvoice()
    {
        var path = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\..\documentation\zugferd23en\Examples\3. EN16931\EN16931_Einfach\EN16931_Einfach.pdf");

        var fromPath = InvoicePdfProcessor.LoadFromPdf(path);
        using var stream = File.OpenRead(path);
        var fromStream = InvoicePdfProcessor.LoadFromPdf(stream);

        Assert.IsNotNull(fromPath);
        Assert.IsNotNull(fromStream);
        Assert.AreEqual("471102", fromPath.InvoiceNo);
        Assert.AreEqual(fromPath.InvoiceNo, fromStream.InvoiceNo);
        Assert.AreEqual(Profile.Comfort, fromPath.Profile);
        Assert.AreEqual(fromPath.GrandTotalAmount, fromStream.GrandTotalAmount);
    } // !SynchronousLoadFromPathAndStreamReturnTheSameInvoice()


    [TestMethod]
    public void SynchronousLoadFromNonExistingPathThrows()
    {
        Assert.ThrowsExactly<FileNotFoundException>(() => InvoicePdfProcessor.LoadFromPdf("doesnotexist.pdf"));
    } // !SynchronousLoadFromNonExistingPathThrows()


    [TestMethod]
    [DataRow(@"..\..\..\..\documentation\zugferd10\Beispiele\ZUGFeRD_1p0_COMFORT_Einfach.pdf", "471102", Profile.Comfort)]
    [DataRow(@"..\..\..\..\documentation\zugferd20\Beispiele\EN16931\zugferd_2p0_EN16931_Einfach.pdf", "471102", Profile.Comfort)]
    [DataRow(@"..\..\..\..\documentation\zugferd23en\Examples\0. MINIMUM\MINIMUM_Rechnung\MINIMUM_Rechnung.pdf", "471102", Profile.Minimum)]
    [DataRow(@"..\..\..\..\documentation\zugferd23en\Examples\1. BASIC WL\BASIC-WL_Einfach\BASIC-WL_Einfach.pdf", "TX-471102", Profile.BasicWL)]
    [DataRow(@"..\..\..\..\documentation\zugferd23en\Examples\5. XRECHNUNG\XRECHNUNG_Einfach\XRECHNUNG_Einfach.pdf", "471102", Profile.XRechnung)]
    // XRechnung with a PNG and a PDF attached in front of the invoice XML
    [DataRow(@"..\..\..\..\documentation\zugferd23en\Examples\5. XRECHNUNG\XRECHNUNG_Elektron\XRECHNUNG_Elektron.pdf", "181301674", Profile.XRechnung)]
    public async Task LoadOfficialSamples(string path, string expectedInvoiceNo, Profile expectedProfile)
    {
        var desc = await InvoicePdfProcessor.LoadFromPdfAsync(_makeSurePathIsCrossPlatformCompatible(path));

        Assert.IsNotNull(desc);
        Assert.AreEqual(expectedInvoiceNo, desc.InvoiceNo);
        Assert.AreEqual(expectedProfile, desc.Profile);
    } // !LoadOfficialSamples()
}
