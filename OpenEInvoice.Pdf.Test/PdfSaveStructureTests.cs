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

using System.Security.Cryptography;
using System.Xml;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// Saves invoices into PDF files and checks the resulting PDF structure: XMP metadata, the associated file
/// and the PDF/A related catalog entries.
/// </summary>
[TestClass]
public sealed class PdfSaveStructureTests : TestBase
{
    private const string FerdNamespace = "urn:ferd:pdfa:CrossIndustryDocument:invoice:1p0#";
    private const string ZugferdNamespace = "urn:zugferd:pdfa:CrossIndustryDocument:invoice:2p0#";
    private const string FacturXNamespace = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    private static readonly string _dummyPdfPath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\dummy.pdf");


    private static async Task<byte[]> _SaveAsync(ZUGFeRDVersion version, Profile profile, InvoiceDescriptor? descriptor = null, string? sourcePath = null)
    {
        descriptor ??= InvoiceProvider.CreateInvoice();
        using var output = new MemoryStream();
        using (var source = File.OpenRead(sourcePath ?? _dummyPdfPath))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(output, version, profile, ZUGFeRDFormats.CII, source, descriptor);
        }
        return output.ToArray();
    } // !_SaveAsync()


    private static PdfDocument _Open(byte[] pdf)
    {
        return PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
    } // !_Open()


    private static XmlDocument _ReadXmp(PdfDocument document)
    {
        var metadata = document.Internals.Catalog.Elements.GetDictionary("/Metadata");
        Assert.IsNotNull(metadata, "Catalog has no /Metadata stream");
        var xmpText = System.Text.Encoding.UTF8.GetString(metadata.Stream.UnfilteredValue);

        // strip the xpacket processing instructions so the packet can be parsed as a plain XML document
        var start = xmpText.IndexOf("<rdf:RDF", StringComparison.Ordinal);
        var end = xmpText.LastIndexOf("</rdf:RDF>", StringComparison.Ordinal) + "</rdf:RDF>".Length;
        var xmp = new XmlDocument();
        xmp.LoadXml(xmpText[start..end]);
        return xmp;
    } // !_ReadXmp()


    private static string? _XmpProperty(XmlDocument xmp, string namespaceUri, string localName)
    {
        var nsmgr = new XmlNamespaceManager(xmp.NameTable);
        nsmgr.AddNamespace("p", namespaceUri);
        return xmp.SelectSingleNode($"//p:{localName}", nsmgr)?.InnerText;
    } // !_XmpProperty()


    private static PdfDictionary _GetSingleFilespec(PdfDocument document)
    {
        var af = document.Internals.Catalog.Elements.GetArray("/AF");
        Assert.IsNotNull(af, "Catalog has no /AF array");
        Assert.AreEqual(1, af.Elements.Count);
        var filespec = (af.Elements[0] as PdfReference)?.Value as PdfDictionary;
        Assert.IsNotNull(filespec);
        return filespec;
    } // !_GetSingleFilespec()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Basic, "ZUGFeRD-invoice.xml", FerdNamespace, "1.0", "BASIC", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, "ZUGFeRD-invoice.xml", FerdNamespace, "1.0", "COMFORT", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Extended, "ZUGFeRD-invoice.xml", FerdNamespace, "1.0", "EXTENDED", "/Alternative")]
    // the official ZUGFeRD 2.0 samples use version 1.0 of the 2p0 extension schema
    [DataRow(ZUGFeRDVersion.Version20, Profile.Minimum, "zugferd-invoice.xml", ZugferdNamespace, "1.0", "MINIMUM", "/Data")]
    [DataRow(ZUGFeRDVersion.Version20, Profile.BasicWL, "zugferd-invoice.xml", ZugferdNamespace, "1.0", "BASIC WL", "/Data")]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Basic, "zugferd-invoice.xml", ZugferdNamespace, "1.0", "BASIC", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort, "zugferd-invoice.xml", ZugferdNamespace, "1.0", "EN 16931", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended, "zugferd-invoice.xml", ZugferdNamespace, "1.0", "EXTENDED", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Minimum, "factur-x.xml", FacturXNamespace, "1.0", "MINIMUM", "/Data")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.BasicWL, "factur-x.xml", FacturXNamespace, "1.0", "BASIC WL", "/Data")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Basic, "factur-x.xml", FacturXNamespace, "1.0", "BASIC", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort, "factur-x.xml", FacturXNamespace, "1.0", "EN 16931", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Extended, "factur-x.xml", FacturXNamespace, "1.0", "EXTENDED", "/Alternative")]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, "xrechnung.xml", FacturXNamespace, "3.0", "XRECHNUNG", "/Alternative")]
    // XRechnung 1.2 as in the ZUGFeRD 2.1.1 samples (e.g. zugferd_2p1_XRECHNUNG_Einfach.pdf)
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung1, "xrechnung.xml", FacturXNamespace, "1.2", "XRECHNUNG", "/Alternative")]
    public async Task SaveWritesMatchingXmpAndAssociatedFile(ZUGFeRDVersion version, Profile profile, string fileName, string xmpNamespace, string? xmpVersion, string conformanceLevel, string relationship)
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        var pdf = await _SaveAsync(version, profile, descriptor);
        using var document = _Open(pdf);

        // --- XMP ---
        var xmp = _ReadXmp(document);
        Assert.AreEqual("INVOICE", _XmpProperty(xmp, xmpNamespace, "DocumentType"));
        Assert.AreEqual(fileName, _XmpProperty(xmp, xmpNamespace, "DocumentFileName"));
        Assert.AreEqual(conformanceLevel, _XmpProperty(xmp, xmpNamespace, "ConformanceLevel"));
        if (xmpVersion != null)
        {
            Assert.AreEqual(xmpVersion, _XmpProperty(xmp, xmpNamespace, "Version"));
        }
        Assert.AreEqual("3", _XmpProperty(xmp, "http://www.aiim.org/pdfa/ns/id/", "part"));
        // the output is not tagged, so it may only claim PDF/A-3b (like all official samples), not PDF/A-3a
        Assert.AreEqual("B", _XmpProperty(xmp, "http://www.aiim.org/pdfa/ns/id/", "conformance"));

        // --- file specification ---
        var filespec = _GetSingleFilespec(document);
        Assert.AreEqual("/Filespec", filespec.Elements.GetName("/Type"));
        Assert.AreEqual(fileName, filespec.Elements.GetString("/F"));
        Assert.AreEqual(fileName, filespec.Elements.GetString("/UF"));
        Assert.AreEqual(relationship, filespec.Elements.GetName("/AFRelationship"));

        // --- embedded file stream ---
        var ef = filespec.Elements.GetDictionary("/EF");
        Assert.IsNotNull(ef);
        var embeddedFile = ef.Elements.GetDictionary("/F");
        Assert.IsNotNull(embeddedFile);
        Assert.AreSame(embeddedFile, ef.Elements.GetDictionary("/UF"));
        Assert.AreEqual("/EmbeddedFile", embeddedFile.Elements.GetName("/Type"));
        Assert.AreEqual("/text/xml", embeddedFile.Elements.GetName("/Subtype"));

        var embeddedBytes = embeddedFile.Stream.UnfilteredValue;
        using var expectedXml = new MemoryStream();
        descriptor.Save(expectedXml, version, profile, ZUGFeRDFormats.CII);
        CollectionAssert.AreEqual(expectedXml.ToArray(), embeddedBytes);

        var parameters = embeddedFile.Elements.GetDictionary("/Params");
        Assert.IsNotNull(parameters);
        Assert.AreEqual(embeddedBytes.Length, parameters.Elements.GetInteger("/Size"));
        var expectedChecksum = Convert.ToHexString(MD5.HashData(embeddedBytes));
        StringAssert.Contains(parameters.Elements["/CheckSum"]!.ToString()!.ToUpperInvariant(), expectedChecksum);

        // --- name tree: the same file specification is listed as embedded file ---
        var names = document.Internals.Catalog.Elements.GetDictionary("/Names")?.Elements.GetDictionary("/EmbeddedFiles")?.Elements.GetArray("/Names");
        Assert.IsNotNull(names);
        Assert.AreEqual(2, names.Elements.Count);
        Assert.AreEqual(fileName, ((PdfString)names.Elements[0]).Value);
        Assert.AreSame(filespec, (names.Elements[1] as PdfReference)?.Value);

        // --- the invoice can be read back ---
        var loaded = await InvoicePdfProcessor.LoadFromPdfAsync(new MemoryStream(pdf));
        Assert.IsNotNull(loaded);
        Assert.AreEqual(descriptor.InvoiceNo, loaded.InvoiceNo);
        Assert.AreEqual(profile, loaded.Profile);
        Assert.AreEqual(descriptor.GrandTotalAmount, loaded.GrandTotalAmount);
    } // !SaveWritesMatchingXmpAndAssociatedFile()


    [TestMethod]
    public async Task SaveWritesPdfaCatalogEntries()
    {
        var pdf = await _SaveAsync(ZUGFeRDVersion.Version23, Profile.Comfort);
        using var document = _Open(pdf);
        var catalog = document.Internals.Catalog.Elements;

        // metadata stream must be uncompressed XML metadata
        var metadata = catalog.GetDictionary("/Metadata");
        Assert.IsNotNull(metadata);
        Assert.AreEqual("/Metadata", metadata.Elements.GetName("/Type"));
        Assert.AreEqual("/XML", metadata.Elements.GetName("/Subtype"));
        Assert.IsFalse(metadata.Elements.ContainsKey("/Filter"));
        var xmpText = System.Text.Encoding.UTF8.GetString(metadata.Stream.Value);
        StringAssert.StartsWith(xmpText, "<?xpacket begin=");
        StringAssert.EndsWith(xmpText.TrimEnd(), "<?xpacket end=\"w\"?>");

        // sRGB output intent
        var outputIntents = catalog.GetArray("/OutputIntents");
        Assert.IsNotNull(outputIntents);
        Assert.AreEqual(1, outputIntents.Elements.Count);
        var outputIntent = (outputIntents.Elements[0] as PdfReference)?.Value as PdfDictionary;
        Assert.IsNotNull(outputIntent);
        Assert.AreEqual("/GTS_PDFA1", outputIntent.Elements.GetName("/S"));
        Assert.AreEqual("sRGB IEC61966-2.1", outputIntent.Elements.GetString("/OutputConditionIdentifier"));
        var iccProfile = outputIntent.Elements.GetDictionary("/DestOutputProfile");
        Assert.IsNotNull(iccProfile);
        Assert.AreEqual(3, iccProfile.Elements.GetInteger("/N"));
        var icc = iccProfile.Stream.UnfilteredValue;
        Assert.IsGreaterThan(128, icc.Length);
        Assert.AreEqual("acsp", System.Text.Encoding.ASCII.GetString(icc, 36, 4), "ICC profile signature missing");

        Assert.IsTrue(catalog.GetDictionary("/MarkInfo")!.Elements.GetBoolean("/Marked"));
        Assert.AreEqual("/StructTreeRoot", catalog.GetDictionary("/StructTreeRoot")!.Elements.GetName("/Type"));

        // info dictionary
        Assert.AreEqual("OpenEInvoice.Pdf", document.Info.Creator);
    } // !SaveWritesPdfaCatalogEntries()


    [TestMethod]
    public async Task SaveKeepsAllPagesOfTheSourcePdf()
    {
        // build a three page source PDF with different page sizes
        var source = new PdfDocument();
        source.AddPage().Width = PdfSharp.Drawing.XUnit.FromPoint(300);
        source.AddPage().Width = PdfSharp.Drawing.XUnit.FromPoint(400);
        source.AddPage().Width = PdfSharp.Drawing.XUnit.FromPoint(500);
        var sourcePath = Path.Combine(Path.GetTempPath(), $"oei-three-pages-{Guid.NewGuid():N}.pdf");
        await source.SaveAsync(sourcePath);

        try
        {
            var pdf = await _SaveAsync(ZUGFeRDVersion.Version23, Profile.Comfort, sourcePath: sourcePath);
            using var document = _Open(pdf);

            Assert.AreEqual(3, document.PageCount);
            Assert.AreEqual(300, document.Pages[0].Width.Point, 0.01);
            Assert.AreEqual(400, document.Pages[1].Width.Point, 0.01);
            Assert.AreEqual(500, document.Pages[2].Width.Point, 0.01);
        }
        finally
        {
            File.Delete(sourcePath);
        }
    } // !SaveKeepsAllPagesOfTheSourcePdf()


    [TestMethod]
    public async Task SaveIsRepeatableOnTheSameDescriptor()
    {
        var descriptor = InvoiceProvider.CreateInvoice();

        var first = await _SaveAsync(ZUGFeRDVersion.Version23, Profile.Comfort, descriptor);
        var second = await _SaveAsync(ZUGFeRDVersion.Version23, Profile.Extended, descriptor);

        Assert.AreEqual(Profile.Comfort, (await InvoicePdfProcessor.LoadFromPdfAsync(new MemoryStream(first)))!.Profile);
        Assert.AreEqual(Profile.Extended, (await InvoicePdfProcessor.LoadFromPdfAsync(new MemoryStream(second)))!.Profile);
    } // !SaveIsRepeatableOnTheSameDescriptor()


    [TestMethod]
    public void SynchronousSaveToPathWritesLoadableFile()
    {
        var targetPath = Path.Combine(Path.GetTempPath(), $"oei-sync-{Guid.NewGuid():N}.pdf");
        try
        {
            InvoicePdfProcessor.SaveToPdf(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, _dummyPdfPath, InvoiceProvider.CreateInvoice());

            var loaded = InvoicePdfProcessor.LoadFromPdf(targetPath);
            Assert.IsNotNull(loaded);
            Assert.AreEqual("471102", loaded.InvoiceNo);
        }
        finally
        {
            File.Delete(targetPath);
        }
    } // !SynchronousSaveToPathWritesLoadableFile()


    [TestMethod]
    public void SynchronousSaveToStreamWritesLoadableFile()
    {
        using var output = new MemoryStream();
        using (var source = File.OpenRead(_dummyPdfPath))
        {
            InvoicePdfProcessor.SaveToPdf(output, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, source, InvoiceProvider.CreateInvoice());
        }

        output.Seek(0, SeekOrigin.Begin);
        var loaded = InvoicePdfProcessor.LoadFromPdf(output);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(Profile.XRechnung, loaded.Profile);
    } // !SynchronousSaveToStreamWritesLoadableFile()


    [TestMethod]
    public async Task SaveOverwritesExistingTargetFile()
    {
        var targetPath = Path.Combine(Path.GetTempPath(), $"oei-overwrite-{Guid.NewGuid():N}.pdf");
        await File.WriteAllTextAsync(targetPath, new string('x', 2_000_000));
        try
        {
            await InvoicePdfProcessor.SaveToPdfAsync(targetPath, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, _dummyPdfPath, InvoiceProvider.CreateInvoice());

            Assert.IsLessThan(2_000_000L, new FileInfo(targetPath).Length, "Old file content was not truncated");
            Assert.IsNotNull(await InvoicePdfProcessor.LoadFromPdfAsync(targetPath));
        }
        finally
        {
            File.Delete(targetPath);
        }
    } // !SaveOverwritesExistingTargetFile()


    [TestMethod]
    public async Task SaveWithNullSourceStreamThrowsArgumentNullException()
    {
        using var output = new MemoryStream();
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, (Stream)null!, InvoiceProvider.CreateInvoice()));
    } // !SaveWithNullSourceStreamThrowsArgumentNullException()


    [TestMethod]
    public async Task SaveWithNullDescriptorThrowsArgumentNullException()
    {
        using var output = new MemoryStream();
        using var source = File.OpenRead(_dummyPdfPath);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, source, null!));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync("out.pdf", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, _dummyPdfPath, null!));
        Assert.AreEqual(0, output.Length);
    } // !SaveWithNullDescriptorThrowsArgumentNullException()


    [TestMethod]
    public async Task SaveWithSourceThatIsNoPdfThrowsSaveFailedException()
    {
        using var output = new MemoryStream();
        using var source = new MemoryStream(System.Text.Encoding.ASCII.GetBytes("this is not a PDF file"));

        var ex = await Assert.ThrowsExactlyAsync<SaveFailedException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, source, InvoiceProvider.CreateInvoice()));
        Assert.IsNotNull(ex.InnerException);
        Assert.AreEqual(0, output.Length);
    } // !SaveWithSourceThatIsNoPdfThrowsSaveFailedException()


    [TestMethod]
    public async Task SaveWithWrongPasswordThrowsSaveFailedException()
    {
        using var output = new MemoryStream();
        using var source = File.OpenRead(_makeSurePathIsCrossPlatformCompatible(@"..\..\..\PDFWithPassword.pdf"));

        await Assert.ThrowsExactlyAsync<SaveFailedException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, source, InvoiceProvider.CreateInvoice(), password: "wrong password"));
        Assert.AreEqual(0, output.Length);
    } // !SaveWithWrongPasswordThrowsSaveFailedException()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    public async Task SaveVersion1WithProfileUnknownToZugferd1Throws(Profile profile)
    {
        using var output = new MemoryStream();
        using var source = File.OpenRead(_dummyPdfPath);

        await Assert.ThrowsExactlyAsync<UnsupportedException>(() =>
            InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version1, profile, ZUGFeRDFormats.CII, source, InvoiceProvider.CreateInvoice()));
        Assert.AreEqual(0, output.Length);
    } // !SaveVersion1WithProfileUnknownToZugferd1Throws()


    [TestMethod]
    public void SaveFailedExceptionKeepsMessageAndInnerException()
    {
        var inner = new InvalidOperationException("inner");

        var withDefaultMessage = new SaveFailedException(inner);
        Assert.AreEqual("Save failed", withDefaultMessage.Message);
        Assert.AreSame(inner, withDefaultMessage.InnerException);

        var withMessage = new SaveFailedException("custom", inner);
        Assert.AreEqual("custom", withMessage.Message);
        Assert.AreSame(inner, withMessage.InnerException);
    } // !SaveFailedExceptionKeepsMessageAndInnerException()
}
