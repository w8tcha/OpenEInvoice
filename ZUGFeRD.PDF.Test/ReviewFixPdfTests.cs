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
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace s2industries.ZUGFeRD.PDF.Test;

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


    private static async Task<(PdfDocument Document, XmlDocument Xmp)> _SaveAndOpenAsync(ZUGFeRDVersion version, Profile profile, string sourceFile = "dummy.pdf")
    {
        var sourcePath = _makeSurePathIsCrossPlatformCompatible(@"..\..\..\" + sourceFile);
        var descriptor = InvoiceProvider.CreateInvoice();

        using var output = new MemoryStream();
        using (var source = File.OpenRead(sourcePath))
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
