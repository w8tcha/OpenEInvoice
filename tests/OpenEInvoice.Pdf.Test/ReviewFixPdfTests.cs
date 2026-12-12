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

using System.Xml;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

[TestClass]
public sealed class ReviewFixPdfTests : TestBase
{
    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort)]
    public async Task XmpExtensionSchemaMatchesPropertyNamespace(ZUGFeRDVersion version, Profile profile)
    {
        var (_, xmp) = await _SaveAndOpenAsync(version, profile);

        var nsmgr = new XmlNamespaceManager(xmp.NameTable);
        nsmgr.AddNamespace("rdf", "http://www.w3.org/1999/02/22-rdf-syntax-ns#");
        nsmgr.AddNamespace("pdfaSchema", "http://www.aiim.org/pdfa/ns/schema#");

        var schemaNamespaces = xmp.SelectNodes("//pdfaSchema:namespaceURI", nsmgr)!
            .Cast<XmlNode>()
            .Select(n => n.InnerText.Trim())
            .ToList();

        // every namespace used for the ZUGFeRD/Factur-X properties must be described by an extension schema
        var propertyNodes = xmp.SelectNodes("//rdf:Description/*[local-name()='DocumentFileName']", nsmgr)!
            .Cast<XmlNode>()
            .ToList();
        Assert.IsNotEmpty(propertyNodes);
        foreach (var node in propertyNodes)
        {
            CollectionAssert.Contains(schemaNamespaces, node.NamespaceURI);
        }
    } // !XmpExtensionSchemaMatchesPropertyNamespace()


    [TestMethod]
    [DataRow(Profile.Peppol)]
    [DataRow(Profile.PintAUNZ)]
    [DataRow(Profile.PintJP)]
    [DataRow(Profile.PintSG)]
    [DataRow(Profile.PintMY)]
    [DataRow(Profile.PintAE)]
    [DataRow(Profile.NLCIUS)]
    [DataRow(Profile.CIUSRO)]
    [DataRow(Profile.CIUSPT)]
    [DataRow(Profile.SRBDT)]
    [DataRow(Profile.HRCIUS)]
    public async Task PeppolCannotBeEmbedded(Profile profile)
    {
        var sourcePath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\dummy.pdf");
        await using var source = File.OpenRead(sourcePath);

        await Assert.ThrowsExactlyAsync<UnsupportedException>(() => InvoicePdfProcessor.SaveToPdfAsync(new MemoryStream(), ZUGFeRDVersion.Version23,
            profile, ZUGFeRDFormats.UBL, source, InvoiceProvider.CreateInvoice()));
    } // !PeppolCannotBeEmbedded()


    [TestMethod]
    public async Task KsefFa3CannotBeEmbedded()
    {
        var sourcePath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\dummy.pdf");
        await using var source = File.OpenRead(sourcePath);

        await Assert.ThrowsExactlyAsync<UnsupportedException>(() => InvoicePdfProcessor.SaveToPdfAsync(new MemoryStream(), ZUGFeRDVersion.Version23,
            Profile.Comfort, ZUGFeRDFormats.KsefFa3, source, InvoiceProvider.CreateInvoice()));
    } // !KsefFa3CannotBeEmbedded()


    [TestMethod]
    public void PdfDateTimeUsesLocalTimeWithMatchingOffset()
    {
        var east = new DateTimeOffset(2026, 12, 10, 8, 34, 46, TimeSpan.FromHours(1));
        Assert.AreEqual("D:20261210083446+01'00'", InvoiceDescriptorPdfSaver._FormatPdfDateTime(east));

        var west = new DateTimeOffset(2026, 12, 10, 2, 34, 46, TimeSpan.FromHours(-5));
        Assert.AreEqual("D:20261210023446-05'00'", InvoiceDescriptorPdfSaver._FormatPdfDateTime(west));

        var newfoundland = new DateTimeOffset(2026, 12, 10, 4, 4, 46, new TimeSpan(-3, -30, 0));
        Assert.AreEqual("D:20261210040446-03'30'", InvoiceDescriptorPdfSaver._FormatPdfDateTime(newfoundland));

        var utc = new DateTime(2026, 12, 10, 7, 34, 46, DateTimeKind.Utc);
        Assert.AreEqual("D:20261210073446+00'00'", InvoiceDescriptorPdfSaver._FormatPdfDateTime(utc));
    } // !PdfDateTimeUsesLocalTimeWithMatchingOffset()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version20, Profile.Comfort)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort)]
    public async Task InfoDictionaryMatchesXmpMetadata(ZUGFeRDVersion version, Profile profile)
    {
        var (document, xmp) = await _SaveAndOpenAsync(version, profile);

        var nsmgr = new XmlNamespaceManager(xmp.NameTable);
        nsmgr.AddNamespace("pdf", "http://ns.adobe.com/pdf/1.3/");
        nsmgr.AddNamespace("xmp", "http://ns.adobe.com/xap/1.0/");

        var info = document.Info.Elements;

        Assert.AreEqual(info.GetString("/Producer"), xmp.SelectSingleNode("//pdf:Producer", nsmgr)?.InnerText);
        Assert.AreEqual(info.GetString("/Creator"), xmp.SelectSingleNode("//xmp:CreatorTool", nsmgr)?.InnerText);

        // the seller is the author, in the info dictionary and in dc:creator
        nsmgr.AddNamespace("dc", "http://purl.org/dc/elements/1.1/");
        nsmgr.AddNamespace("rdf", "http://www.w3.org/1999/02/22-rdf-syntax-ns#");
        Assert.AreEqual(InvoiceProvider.CreateInvoice().Seller.Name, info.GetString("/Author"));
        Assert.AreEqual(info.GetString("/Author"), xmp.SelectSingleNode("//dc:creator/rdf:Seq/rdf:li", nsmgr)?.InnerText);

        var xmpCreateDate = DateTimeOffset.Parse(xmp.SelectSingleNode("//xmp:CreateDate", nsmgr)!.InnerText, System.Globalization.CultureInfo.InvariantCulture);
        var xmpModifyDate = DateTimeOffset.Parse(xmp.SelectSingleNode("//xmp:ModifyDate", nsmgr)!.InnerText, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(info.GetString("/CreationDate"), InvoiceDescriptorPdfSaver._FormatPdfDateTime(xmpCreateDate));
        Assert.AreEqual(info.GetString("/ModDate"), InvoiceDescriptorPdfSaver._FormatPdfDateTime(xmpModifyDate));
    } // !InfoDictionaryMatchesXmpMetadata()


    [TestMethod]
    public async Task NoAuthorWithoutSellerName()
    {
        var (document, xmp) = await _SaveAndOpenAsync(ZUGFeRDVersion.Version23, Profile.Comfort, configure: d => d.Seller.Name = null);

        var nsmgr = new XmlNamespaceManager(xmp.NameTable);
        nsmgr.AddNamespace("dc", "http://purl.org/dc/elements/1.1/");
        Assert.IsEmpty(document.Info.Elements.GetString("/Author"));
        Assert.IsNull(xmp.SelectSingleNode("//dc:creator", nsmgr));
    } // !NoAuthorWithoutSellerName()


    [TestMethod]
    [DataRow("Arial-BoldMT", (int)PdfFontStyle.Bold, "arialbd.ttf")]
    [DataRow("Arial,Bold", (int)PdfFontStyle.Bold, "arialbd.ttf")]
    [DataRow("Arial-BoldItalicMT", (int)PdfFontStyle.BoldItalic, "arialbi.ttf")]
    [DataRow("Arial-ItalicMT", (int)PdfFontStyle.Italic, "ariali.ttf")]
    [DataRow("ArialMT", (int)PdfFontStyle.Regular, "arial.ttf")]
    [DataRow("/Arial", (int)PdfFontStyle.Regular, "arial.ttf")]
    [DataRow("Times-Roman", (int)PdfFontStyle.Regular, "times.ttf")]
    [DataRow("Times-Bold", (int)PdfFontStyle.Bold, "timesbd.ttf")]
    [DataRow("TimesNewRomanPSMT", (int)PdfFontStyle.Regular, "times.ttf")]
    [DataRow("Courier-Bold", (int)PdfFontStyle.Bold, "courbd.ttf")]
    public void FindInstalledFontRespectsStyle(string baseFont, int style, string expectedFile)
    {
        var installedFonts = new List<InstalledFont>
        {
            new() { FamilyName = "Arial", FilePath = "arial.ttf" },
            new() { FamilyName = "Arial Bold", FilePath = "arialbd.ttf" },
            new() { FamilyName = "Arial Italic", FilePath = "ariali.ttf" },
            new() { FamilyName = "Arial Bold Italic", FilePath = "arialbi.ttf" },
            new() { FamilyName = "Times New Roman", FilePath = "times.ttf" },
            new() { FamilyName = "Times New Roman Bold", FilePath = "timesbd.ttf" },
            new() { FamilyName = "Courier New", FilePath = "cour.ttf" },
            new() { FamilyName = "Courier New Bold", FilePath = "courbd.ttf" }
        };

        var match = InvoiceDescriptorPdfSaver._FindInstalledFont(installedFonts, baseFont, (PdfFontStyle)style);
        Assert.IsNotNull(match);
        Assert.AreEqual(expectedFile, match.FilePath);
    } // !FindInstalledFontRespectsStyle()


    private static async Task<(PdfDocument Document, XmlDocument Xmp)> _SaveAndOpenAsync(ZUGFeRDVersion version, Profile profile, string sourceFile = "dummy.pdf", Action<InvoiceDescriptor>? configure = null)
    {
        var sourcePath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\" + sourceFile);
        var descriptor = InvoiceProvider.CreateInvoice();
        configure?.Invoke(descriptor);

        using var output = new MemoryStream();
        await using (var source = File.OpenRead(sourcePath))
        {
            await InvoicePdfProcessor.SaveToPdfAsync(output, version, profile, ZUGFeRDFormats.CII, source, descriptor);
        }

        output.Seek(0, SeekOrigin.Begin);
        var document = PdfReader.Open(output, PdfDocumentOpenMode.Import);

        var metadata = document.Internals.Catalog.Elements.GetDictionary("/Metadata");
        Assert.IsNotNull(metadata);
        var metadataBytes = metadata.Stream.UnfilteredValue;
        var xmpText = System.Text.Encoding.UTF8.GetString(metadataBytes);

        // strip the xpacket processing instructions so the packet can be parsed as a plain XML document
        var start = xmpText.IndexOf("<rdf:RDF", StringComparison.Ordinal);
        var end = xmpText.LastIndexOf("</rdf:RDF>", StringComparison.Ordinal) + "</rdf:RDF>".Length;
        var xmp = new XmlDocument();
        xmp.LoadXml(xmpText[start..end]);

        return (document, xmp);
    } // !_SaveAndOpenAsync()
}
