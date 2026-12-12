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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Validator;

/// <summary>
/// The built-in checks of a hybrid invoice PDF: the PDF/A identification and the requirements of ZUGFeRD / Factur-X
/// for the XMP metadata and the embedded XML, plus a few PDF/A rules that are easy to check (encryption, file identifier,
/// JavaScript, embedded fonts). It is a subset of PDF/A-3, not a full conformance check; veraPDF does that.
/// </summary>
internal static partial class HybridPdfChecks
{
    internal const string Step = "Built-in";

#pragma warning disable S5332 // XML namespace names, not URLs that are accessed
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";
    private static readonly XNamespace PdfAExtension = "http://www.aiim.org/pdfa/ns/extension/";
    private static readonly XNamespace PdfASchema = "http://www.aiim.org/pdfa/ns/schema#";
#pragma warning restore S5332

    /// <summary>The XMP namespaces of Factur-X / ZUGFeRD 2.1 and later, ZUGFeRD 2.0 and ZUGFeRD 1.0</summary>
    private static readonly string[] InvoiceXmpNamespaces =
    [
        "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#",
        "urn:zugferd:pdfa:CrossIndustryDocument:invoice:2p0#",
        "urn:ferd:pdfa:CrossIndustryDocument:invoice:1p0#"
    ];

    private static readonly string[] ConformanceLevels = ["MINIMUM", "BASIC WL", "BASIC", "COMFORT", "EN 16931", "EXTENDED", "XRECHNUNG"];
    private static readonly string[] Relationships = ["Data", "Source", "Alternative"];
    private static readonly string[] XmlMimeTypes = ["text/xml", "application/xml"];

    internal static void Run(byte[] pdf, PdfAReport report)
    {
        PdfDocument document;
        try
        {
            document = PdfReader.Open(new MemoryStream(pdf, writable: false), PdfDocumentOpenMode.Import);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (EncryptEntry().IsMatch(Latin1(pdf)))
            {
                _Add(report, FindingSeverity.Error, "PDF-ENCRYPTED", "The PDF is encrypted; PDF/A does not allow encryption.");
            }
            else
            {
                _Add(report, FindingSeverity.Error, "PDF-READ", $"The PDF could not be read: {ex.Message}");
            }

            return;
        }

        using (document)
        {
            if (document.SecuritySettings.IsEncrypted || EncryptEntry().IsMatch(Latin1(pdf)))
            {
                _Add(report, FindingSeverity.Error, "PDF-ENCRYPTED", "The PDF is encrypted; PDF/A does not allow encryption.");
            }

            if (!FileIdentifier().IsMatch(Latin1(pdf)))
            {
                _Add(report, FindingSeverity.Error, "PDFA-FILE-ID", "The file trailer has no file identifier (/ID), which PDF/A requires.");
            }

            var catalog = document.Internals.Catalog;
            _CheckXmp(catalog, report);
            _CheckOutputIntent(catalog, report);
            _CheckActions(catalog, report);
            _CheckFonts(document, report);
            _CheckEmbeddedInvoice(catalog, report);
        }
    } // !Run()

    private static void _CheckXmp(PdfDictionary catalog, PdfAReport report)
    {
        var metadata = Deref(catalog.Elements["/Metadata"]) as PdfDictionary;
        if (metadata?.Stream == null)
        {
            _Add(report, FindingSeverity.Error, "PDFA-XMP", "The document has no XMP metadata stream (/Metadata in the catalog), which PDF/A requires.");
            return;
        }

        XDocument xmp;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new MemoryStream(metadata.Stream.UnfilteredValue, writable: false), settings);
            xmp = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            _Add(report, FindingSeverity.Error, "PDFA-XMP", $"The XMP metadata is not well-formed XML: {ex.Message}");
            return;
        }

        var part = _XmpValue(xmp, PdfAId + "part");
        var conformance = _XmpValue(xmp, PdfAId + "conformance");
        if (part == null)
        {
            _Add(report, FindingSeverity.Error, "PDFA-ID", "The XMP metadata has no PDF/A identification (pdfaid:part), so the file does not claim to be PDF/A.");
        }
        else if (!int.TryParse(part, out var partNumber))
        {
            _Add(report, FindingSeverity.Error, "PDFA-ID", $"The PDF/A part '{part}' is not a number.");
        }
        else
        {
            report.PdfAPart = partNumber;
            report.PdfAConformance = conformance;
            if (partNumber == 4)
            {
                _Add(report, FindingSeverity.Warning, "PDFA-ID", "The file claims PDF/A-4, but ZUGFeRD / Factur-X hybrid invoices are specified as PDF/A-3; check that the recipient accepts PDF/A-4.");
            }
            else if (partNumber != 3)
            {
                _Add(report, FindingSeverity.Error, "PDFA-ID", $"The file claims PDF/A-{partNumber}, but ZUGFeRD / Factur-X hybrid invoices must be PDF/A-3, the part that allows embedded files.");
            }
            else if (conformance is not ("A" or "B" or "U"))
            {
                _Add(report, FindingSeverity.Error, "PDFA-ID", $"The PDF/A-3 conformance level '{conformance}' is not A, B or U.");
            }
        }

        // the Factur-X / ZUGFeRD properties and their declaration as PDF/A extension schema
        var invoiceNamespace = InvoiceXmpNamespaces.FirstOrDefault(ns => xmp.Descendants().Any(e => e.Name.NamespaceName == ns));
        if (invoiceNamespace == null)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP", "The XMP metadata has no Factur-X / ZUGFeRD properties (fx:DocumentType, fx:DocumentFileName, fx:Version, fx:ConformanceLevel).");
            return;
        }

        XNamespace fx = invoiceNamespace;
        var declared = xmp.Descendants(PdfAExtension + "schemas").Descendants(PdfASchema + "namespaceURI").Any(e => e.Value.Trim() == invoiceNamespace);
        if (!declared)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-EXTENSION", $"The namespace {invoiceNamespace} is used in the XMP metadata, but not declared as PDF/A extension schema (pdfaExtension:schemas), which PDF/A requires for properties outside the predefined schemas.");
        }

        var documentType = _XmpValue(xmp, fx + "DocumentType");
        if (documentType == null)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-DOCUMENTTYPE", "The XMP metadata has no DocumentType.");
        }
        else if (documentType != "INVOICE")
        {
            _Add(report, FindingSeverity.Warning, "FX-XMP-DOCUMENTTYPE", $"The DocumentType is '{documentType}', not INVOICE.");
        }

        report.InvoiceFileName = _XmpValue(xmp, fx + "DocumentFileName");
        if (report.InvoiceFileName == null)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-FILENAME", "The XMP metadata has no DocumentFileName.");
        }

        if (_XmpValue(xmp, fx + "Version") == null)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-VERSION", "The XMP metadata has no Version.");
        }

        report.InvoiceConformanceLevel = _XmpValue(xmp, fx + "ConformanceLevel");
        if (report.InvoiceConformanceLevel == null)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-CONFORMANCE", "The XMP metadata has no ConformanceLevel.");
        }
        else if (!ConformanceLevels.Contains(report.InvoiceConformanceLevel, StringComparer.Ordinal))
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-CONFORMANCE", $"The ConformanceLevel '{report.InvoiceConformanceLevel}' is not one of {string.Join(", ", ConformanceLevels)}.");
        }

    } // !_CheckXmp()

    private static void _CheckOutputIntent(PdfDictionary catalog, PdfAReport report)
    {
        var intents = Deref(catalog.Elements["/OutputIntents"]) as PdfArray;
        var pdfA = intents?.Elements.Select(Deref).OfType<PdfDictionary>()
            .FirstOrDefault(d => d.Elements.GetName("/S") == "/GTS_PDFA1");
        if (pdfA == null)
        {
            _Add(report, FindingSeverity.Warning, "PDFA-OUTPUTINTENT", "The document has no PDF/A output intent (/OutputIntents with /S /GTS_PDFA1); PDF/A requires one as soon as device-dependent colours are used.");
        }
        else if (Deref(pdfA.Elements["/DestOutputProfile"]) is not PdfDictionary)
        {
            _Add(report, FindingSeverity.Error, "PDFA-OUTPUTINTENT", "The PDF/A output intent has no ICC profile (/DestOutputProfile).");
        }
    } // !_CheckOutputIntent()

    private static void _CheckActions(PdfDictionary catalog, PdfAReport report)
    {
        var names = Deref(catalog.Elements["/Names"]) as PdfDictionary;
        if (names?.Elements.ContainsKey("/JavaScript") == true)
        {
            _Add(report, FindingSeverity.Error, "PDFA-JAVASCRIPT", "The document contains JavaScript (/Names /JavaScript), which PDF/A does not allow.");
        }

        if (Deref(catalog.Elements["/OpenAction"]) is PdfDictionary openAction && openAction.Elements.GetName("/S") == "/JavaScript")
        {
            _Add(report, FindingSeverity.Error, "PDFA-JAVASCRIPT", "The document runs JavaScript when it is opened (/OpenAction), which PDF/A does not allow.");
        }

        if (catalog.Elements.ContainsKey("/AA"))
        {
            _Add(report, FindingSeverity.Error, "PDFA-ACTIONS", "The document catalog has additional actions (/AA), which PDF/A does not allow.");
        }
    } // !_CheckActions()

    private static void _CheckFonts(PdfDocument document, PdfAReport report)
    {
        var visited = new HashSet<PdfObject>(ReferenceEqualityComparer.Instance);
        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in document.Pages)
        {
            _CheckResources(Deref(page.Elements["/Resources"]) as PdfDictionary, visited, reported, report);
        }
    } // !_CheckFonts()

    private static void _CheckResources(PdfDictionary? resources, HashSet<PdfObject> visited, HashSet<string> reported, PdfAReport report)
    {
        if (resources == null || !visited.Add(resources))
        {
            return;
        }

        if (Deref(resources.Elements["/Font"]) is PdfDictionary fonts)
        {
            foreach (var key in fonts.Elements.Keys)
            {
                if (Deref(fonts.Elements[key]) is PdfDictionary font && visited.Add(font) && !_IsEmbedded(font))
                {
                    var name = font.Elements.GetName("/BaseFont").TrimStart('/');
                    if (reported.Add(name))
                    {
                        _Add(report, FindingSeverity.Error, "PDFA-FONT", $"The font '{name}' is not embedded; PDF/A requires all fonts to be embedded.");
                    }
                }
            }
        }

        // form XObjects and Type 3 glyph procedures have their own resources
        if (Deref(resources.Elements["/XObject"]) is PdfDictionary xObjects)
        {
            foreach (var key in xObjects.Elements.Keys)
            {
                if (Deref(xObjects.Elements[key]) is PdfDictionary xObject && xObject.Elements.GetName("/Subtype") == "/Form")
                {
                    _CheckResources(Deref(xObject.Elements["/Resources"]) as PdfDictionary, visited, reported, report);
                }
            }
        }
    } // !_CheckResources()

    private static bool _IsEmbedded(PdfDictionary font)
    {
        var subtype = font.Elements.GetName("/Subtype");
        if (subtype == "/Type3")
        {
            return true; // glyphs are content streams
        }

        if (subtype == "/Type0")
        {
            var descendants = Deref(font.Elements["/DescendantFonts"]) as PdfArray;
            font = descendants?.Elements.Select(Deref).OfType<PdfDictionary>().FirstOrDefault() ?? font;
        }

        var descriptor = Deref(font.Elements["/FontDescriptor"]) as PdfDictionary;
        return descriptor != null
            && (descriptor.Elements.ContainsKey("/FontFile") || descriptor.Elements.ContainsKey("/FontFile2") || descriptor.Elements.ContainsKey("/FontFile3"));
    } // !_IsEmbedded()

    private static void _CheckEmbeddedInvoice(PdfDictionary catalog, PdfAReport report)
    {
        var associated = (Deref(catalog.Elements["/AF"]) as PdfArray)?.Elements.Select(Deref).OfType<PdfDictionary>().ToList() ?? [];
        if (associated.Count == 0)
        {
            _Add(report, FindingSeverity.Error, "FX-AF", "The document catalog has no associated files (/AF), so the invoice XML is not attached as PDF/A-3 requires.");
            return;
        }

        static string Name(PdfDictionary spec) => spec.Elements.GetString("/UF") is { Length: > 0 } uf ? uf : spec.Elements.GetString("/F");
        var invoice = report.InvoiceFileName != null
            ? associated.FirstOrDefault(s => string.Equals(Name(s), report.InvoiceFileName, StringComparison.Ordinal))
            : associated.FirstOrDefault(s => Name(s).EndsWith(".xml", StringComparison.OrdinalIgnoreCase));

        if (invoice == null)
        {
            var names = string.Join(", ", associated.Select(Name));
            _Add(report, FindingSeverity.Error, "FX-XMP-FILENAME", report.InvoiceFileName != null
                ? $"No associated file is named '{report.InvoiceFileName}' as the XMP metadata says; the associated files are: {names}."
                : $"No associated file is an XML file; the associated files are: {names}.");
            return;
        }

        var name = Name(invoice);
        if (!invoice.Elements.ContainsKey("/F") || !invoice.Elements.ContainsKey("/UF"))
        {
            _Add(report, FindingSeverity.Error, "FX-FILESPEC", $"The file specification of {name} must have both /F and /UF.");
        }

        var relationship = invoice.Elements.GetName("/AFRelationship").TrimStart('/');
        if (relationship.Length == 0)
        {
            _Add(report, FindingSeverity.Error, "FX-AF-RELATIONSHIP", $"The file specification of {name} has no /AFRelationship, which PDF/A-3 requires.");
        }
        else if (!Relationships.Contains(relationship, StringComparer.Ordinal))
        {
            _Add(report, FindingSeverity.Error, "FX-AF-RELATIONSHIP", $"The /AFRelationship of {name} is {relationship}; Factur-X / ZUGFeRD allow Data, Source or Alternative.");
        }
        else if (report.InvoiceConformanceLevel is "MINIMUM" or "BASIC WL" && relationship != "Data")
        {
            _Add(report, FindingSeverity.Warning, "FX-AF-RELATIONSHIP", $"The /AFRelationship of {name} is {relationship}; for MINIMUM and BASIC WL, which are not complete invoices, Factur-X recommends Data.");
        }

        var embeddedFiles = Deref(invoice.Elements["/EF"]) as PdfDictionary;
        var stream = (Deref(embeddedFiles?.Elements["/UF"]) ?? Deref(embeddedFiles?.Elements["/F"])) as PdfDictionary;
        if (stream?.Stream == null)
        {
            _Add(report, FindingSeverity.Error, "FX-EMBEDDED", $"The file specification of {name} has no embedded file stream (/EF).");
            return;
        }

        var mime = stream.Elements.GetName("/Subtype").TrimStart('/').Replace("#2F", "/", StringComparison.OrdinalIgnoreCase);
        if (mime.Length == 0)
        {
            _Add(report, FindingSeverity.Error, "FX-EMBEDDED-SUBTYPE", $"The embedded file {name} has no MIME type (/Subtype), which PDF/A-3 requires.");
        }
        else if (!XmlMimeTypes.Contains(mime, StringComparer.OrdinalIgnoreCase))
        {
            _Add(report, FindingSeverity.Warning, "FX-EMBEDDED-SUBTYPE", $"The MIME type of {name} is {mime}, expected text/xml.");
        }

        if (Deref(stream.Elements["/Params"]) is not PdfDictionary parameters || !parameters.Elements.ContainsKey("/ModDate"))
        {
            _Add(report, FindingSeverity.Warning, "FX-EMBEDDED-MODDATE", $"The embedded file {name} has no modification date (/Params /ModDate).");
        }

        if (!_InEmbeddedFilesTree(catalog, invoice))
        {
            _Add(report, FindingSeverity.Warning, "FX-NAMES", $"{name} is not listed in the embedded files name tree (/Names /EmbeddedFiles), so some PDF viewers do not show it as attachment.");
        }

        _CompareConformanceLevel(stream.Stream.UnfilteredValue, name, report);
    } // !_CheckEmbeddedInvoice()

    private static bool _InEmbeddedFilesTree(PdfDictionary catalog, PdfDictionary fileSpec)
    {
        var names = Deref(catalog.Elements["/Names"]) as PdfDictionary;
        var root = Deref(names?.Elements["/EmbeddedFiles"]) as PdfDictionary;
        var stack = new Stack<PdfDictionary>();
        if (root != null)
        {
            stack.Push(root);
        }

        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (!visited.Add(node))
            {
                continue;
            }

            if (Deref(node.Elements["/Names"]) is PdfArray pairs && pairs.Elements.Select(Deref).Any(v => ReferenceEquals(v, fileSpec)))
            {
                return true;
            }

            foreach (var kid in (Deref(node.Elements["/Kids"]) as PdfArray)?.Elements.Select(Deref).OfType<PdfDictionary>() ?? [])
            {
                stack.Push(kid);
            }
        }

        return false;
    } // !_InEmbeddedFilesTree()

    /// <summary>
    /// The ConformanceLevel in the XMP metadata must match the profile of the embedded XML
    /// </summary>
    private static void _CompareConformanceLevel(byte[] xml, string name, PdfAReport report)
    {
        if (report.InvoiceConformanceLevel == null)
        {
            return;
        }

        string? guideline;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), settings);
            var document = XDocument.Load(reader);
            guideline = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName is "ExchangedDocumentContext" or "SpecifiedExchangedDocumentContext")
                ?.Elements().FirstOrDefault(e => e.Name.LocalName == "GuidelineSpecifiedDocumentContextParameter")
                ?.Elements().FirstOrDefault(e => e.Name.LocalName == "ID")?.Value.Trim();
        }
        catch (XmlException ex)
        {
            _Add(report, FindingSeverity.Error, "FX-EMBEDDED-XML", $"The embedded file {name} is not well-formed XML: {ex.Message}");
            return;
        }

        var expected = guideline switch
        {
            null => null,
            _ when guideline.Contains("xrechnung", StringComparison.OrdinalIgnoreCase) => "XRECHNUNG",
            _ when guideline.EndsWith(":minimum", StringComparison.Ordinal) => "MINIMUM",
            _ when guideline.EndsWith(":basicwl", StringComparison.Ordinal) => "BASIC WL",
            _ when guideline.EndsWith(":basic", StringComparison.Ordinal) => "BASIC",
            _ when guideline.EndsWith(":extended", StringComparison.Ordinal) => "EXTENDED",
            _ when guideline.EndsWith(":comfort", StringComparison.Ordinal) => "COMFORT",
            "urn:cen.eu:en16931:2017" => "EN 16931",
            _ => null
        };

        if (expected != null && expected != report.InvoiceConformanceLevel)
        {
            _Add(report, FindingSeverity.Error, "FX-XMP-CONFORMANCE", $"The XMP metadata says ConformanceLevel '{report.InvoiceConformanceLevel}', but the embedded XML has the specification identifier '{guideline}' ({expected}).");
        }
    } // !_CompareConformanceLevel()

    private static string? _XmpValue(XDocument xmp, XName name)
    {
        // properties may be written as elements or as attributes of rdf:Description
        var value = xmp.Descendants(name).Select(e => e.Value).FirstOrDefault()
            ?? xmp.Descendants(Rdf + "Description").Select(d => (string?)d.Attribute(name)).FirstOrDefault(v => v != null);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    } // !_XmpValue()

    internal static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;

    private static string Latin1(byte[] bytes) => Encoding.Latin1.GetString(bytes);

    private static void _Add(PdfAReport report, FindingSeverity severity, string ruleId, string message)
    {
        report.FindingList.Add(new ValidationFinding { Severity = severity, RuleId = ruleId, Message = message, Step = Step });
    } // !_Add()

    [GeneratedRegex(@"/ID\s*\[")]
    private static partial Regex FileIdentifier();

    // the /Encrypt entry of the trailer or cross-reference stream: an indirect reference or a direct dictionary
    [GeneratedRegex(@"/Encrypt\s*(\d+\s+\d+\s+R|<<)")]
    private static partial Regex EncryptEntry();
}
