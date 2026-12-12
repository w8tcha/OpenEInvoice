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
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;

using OpenEInvoice.Pdf.Engine;



namespace OpenEInvoice.Pdf;

internal static class InvoiceDescriptorPdfSaver
{
    /// <summary>
    /// Creator tool written to both the document information dictionary (/Creator) and the XMP metadata (xmp:CreatorTool).
    /// PDF/A requires both values to be identical.
    /// </summary>
    internal const string CreatorTool = "OpenEInvoice.Pdf";

    internal static async Task SaveAsync(Stream targetStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, Stream pdfSourceStream, InvoiceDescriptor descriptor, string password = null)
    {
        if (pdfSourceStream == null)
        {
            throw new ArgumentNullException(nameof(pdfSourceStream));
        }

        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        // Factur-X / ZUGFeRD define no conformance level for Peppol BIS, PINT or a national CIUS; these invoices are exchanged as plain XML
        if (profile is Profile.Peppol or Profile.PintAUNZ or Profile.PintJP or Profile.PintSG or Profile.PintMY or Profile.PintAE or Profile.PintOM or Profile.NLCIUS or Profile.CIUSRO or Profile.CIUSPT or Profile.SRBDT or Profile.HRCIUS)
        {
            throw new UnsupportedException($"Profile {profile} cannot be embedded in a PDF, save it as XML instead.");
        }

        // national formats such as KSeF FA(3) are not part of Factur-X / ZUGFeRD
        if (format is not (ZUGFeRDFormats.CII or ZUGFeRDFormats.UBL))
        {
            throw new UnsupportedException($"Format {format} cannot be embedded in a PDF, save it as XML instead.");
        }

        var invoiceFilename = _DetermineFilenameBasedOnVersionAndProfile(version, profile);

        var xmlSourceStream = new MemoryStream();
        descriptor.Save(xmlSourceStream, version, profile, format);
        xmlSourceStream.Seek(0, SeekOrigin.Begin);

        byte[] outputDocumentBytes;

        try
        {
            outputDocumentBytes = _CreateFacturXBytes(pdfSourceStream, xmlSourceStream, version, profile, invoiceFilename, author: descriptor?.Seller?.Name, password: password);
        }
        catch (Exception ex)
        {
            throw new SaveFailedException(ex);
        }

        try
        {
            await targetStream
                .WriteAsync(outputDocumentBytes, 0, outputDocumentBytes.Length)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw new SaveFailedException(ex);
        }
    } // !SaveAsync()


    internal static async Task SaveAsync(string targetPath, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, string pdfSourcePath, InvoiceDescriptor descriptor, string password = null)
    {
        if (!File.Exists(pdfSourcePath))
        {
            throw new FileNotFoundException("File not found", pdfSourcePath);
        }

        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

#if NETFRAMEWORK
        using var pdfSourceStream = File.OpenRead(pdfSourcePath);
#else
        await using var pdfSourceStream = File.OpenRead(pdfSourcePath);
#endif
        using var targetStream = new MemoryStream();
        await SaveAsync(targetStream, version, profile, format, pdfSourceStream, descriptor, password);
        targetStream.Seek(0, SeekOrigin.Begin);
#if NETFRAMEWORK
        using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
#else
        await using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
#endif
        await targetStream.CopyToAsync(fileStream);
    } // !SaveAsync()


    /// <summary>
    /// Catalog entries of the source PDF that are kept: they describe the pages and need no other catalog entry.
    /// Everything else (outlines, forms, JavaScript, open actions, old metadata and attachments) is dropped, as before with PDFsharp's page import.
    /// </summary>
    private static readonly string[] _KeptCatalogEntries = ["PageLabels", "Lang", "ViewerPreferences", "OCProperties", "Dests", "StructTreeRoot", "MarkInfo"];


    private static byte[] _CreateFacturXBytes(Stream pdfStream, MemoryStream xmlStream, ZUGFeRDVersion version, Profile profile, string invoiceFilename, string documentTitle = null, string documentDescription = null, string author = null, string password = null)
    {
        if (pdfStream == null)
        {
            throw new ArgumentNullException(nameof(pdfStream));
        }

        if (xmlStream == null)
        {
            throw new ArgumentNullException(nameof(xmlStream));
        }

        // the password only opens the source; the result is never encrypted, since PDF/A does not allow encryption
        var source = PdfFile.Open(pdfStream, password);
        var sourceCatalog = source.Catalog;
        if (source.GetPages().Count == 0)
        {
            throw new PdfFormatException("The PDF file has no pages");
        }

        var safeDocumentTitle = string.IsNullOrWhiteSpace(documentTitle) ? "Invoice" : documentTitle;
        var safeDocumentDescription = string.IsNullOrWhiteSpace(documentDescription) ? "Invoice" : documentDescription;

        var catalog = new PdfDictionary
        {
            ["Type"] = new PdfName("Catalog"),
            ["Pages"] = sourceCatalog["Pages"]
        };
        foreach (var key in _KeptCatalogEntries)
        {
            if (sourceCatalog[key] != null)
            {
                catalog[key] = sourceCatalog[key];
            }
        }

        var xmlFileBytes = xmlStream.ToArray();
        string xmlChecksum;
#pragma warning disable S4790 // /Params /CheckSum of an embedded file is an MD5 digest by definition (ISO 32000-1, 7.11.4), not a security feature
        using (var md5 = MD5.Create())
#pragma warning restore S4790
        {
            xmlChecksum = BitConverter.ToString(md5.ComputeHash(xmlFileBytes)).Replace("-", "").ToUpperInvariant();
        }

        // one timestamp (local time, whole seconds) for the info dictionary, the XMP metadata and the embedded file,
        // since PDF/A requires the info dictionary dates to match their XMP counterparts
        var dateTimeNow = DateTime.Now;
        dateTimeNow = dateTimeNow.AddTicks(-(dateTimeNow.Ticks % TimeSpan.TicksPerSecond));
        var pdfDate = PdfString.FromAscii(_FormatPdfDateTime(dateTimeNow));

        var embeddedFile = new PdfDictionary
        {
            ["Type"] = new PdfName("EmbeddedFile"),
            ["Subtype"] = new PdfName("text/xml"),
            ["Filter"] = new PdfName("FlateDecode"),
            ["Params"] = new PdfDictionary
            {
                ["CheckSum"] = new PdfString(_HexToBytes(xmlChecksum), isHex: true),
                ["ModDate"] = pdfDate,
                ["Size"] = new PdfInteger(xmlFileBytes.Length)
            },
            StreamData = PdfFilters.Deflate(xmlFileBytes)
        };
        var embeddedFileReference = PdfReference.To(embeddedFile);

        var relationship = profile switch
        {
            Profile.Minimum or Profile.BasicWL => "Data",
            _ => "Alternative"
        };

        var fileSpecification = new PdfDictionary
        {
            ["Type"] = new PdfName("Filespec"),
            ["F"] = PdfString.FromAscii(invoiceFilename),
            ["UF"] = PdfString.FromText(invoiceFilename),
            ["Desc"] = PdfString.FromText("Factur-X XML file"),
            ["AFRelationship"] = new PdfName(relationship),
            ["EF"] = new PdfDictionary
            {
                ["F"] = embeddedFileReference,
                ["UF"] = embeddedFileReference
            }
        };
        var fileSpecificationReference = PdfReference.To(fileSpecification);
        catalog["AF"] = PdfReference.To(new PdfArray([fileSpecificationReference]));

        var names = new PdfDictionary
        {
            ["EmbeddedFiles"] = new PdfDictionary
            {
                ["Names"] = new PdfArray([PdfString.FromAscii(invoiceFilename), fileSpecificationReference])
            }
        };
        // named destinations of links on the pages
        if (sourceCatalog.GetDictionary("Names")?["Dests"] is { } destinations)
        {
            names["Dests"] = destinations;
        }

        catalog["Names"] = names;

        var producer = _Producer();
        var info = new PdfDictionary
        {
            ["Creator"] = PdfString.FromText(CreatorTool),
            ["Producer"] = PdfString.FromText(producer),
            ["CreationDate"] = pdfDate,
            ["ModDate"] = pdfDate
        };
        if (!string.IsNullOrWhiteSpace(author))
        {
            // PDF/A: /Author and dc:creator must be identical
            info["Author"] = PdfString.FromText(author);
        }

        // ZUGFeRD 1.0 names its profiles BASIC, COMFORT and EXTENDED; "EN 16931" only exists from ZUGFeRD 2.0 on
        var conformanceLevelName = (version == ZUGFeRDVersion.Version1 && profile == Profile.Comfort) ? "COMFORT" : profile.GetXMPName();
        string xmpVersion = version switch
        {
            ZUGFeRDVersion.Version1 => "1.0",
            ZUGFeRDVersion.Version20 => "1.0", // the schema version lives in the namespace (...:invoice:2p0#), the property is 1.0
            // ZUGFeRD 2.3 = Factur-X 1.0, the XRECHNUNG conformance level carries the XRechnung version instead
            ZUGFeRDVersion.Version23 => profile switch
            {
                Profile.XRechnung => "3.0",
                Profile.XRechnung1 => "1.2",
                _ => "1.0"
            },
            _ => throw new ArgumentOutOfRangeException(nameof(version), "Unknown version")
        };
        var metadataResource = version switch
        {
            ZUGFeRDVersion.Version1 => "OpenEInvoice.Pdf.Resources.PdfMetadataTemplate-1.0.xml",
            ZUGFeRDVersion.Version20 => "OpenEInvoice.Pdf.Resources.PdfMetadataTemplate-2.0.xml",
            _ => "OpenEInvoice.Pdf.Resources.PdfMetadataTemplate-2.3.xml"
        };

        var pdfMetadataTemplate = System.Text.Encoding.UTF8.GetString(_LoadEmbeddedResource(metadataResource));
        if (string.IsNullOrWhiteSpace(author))
        {
            // without an author, dc:creator is left out (the info dictionary has no /Author either)
            pdfMetadataTemplate = System.Text.RegularExpressions.Regex.Replace(pdfMetadataTemplate, @"\s*<dc:creator>.*?</dc:creator>", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        }

        var xmpmeta = pdfMetadataTemplate
            .Replace("{{Author}}", System.Security.SecurityElement.Escape(author ?? string.Empty))
            .Replace("{{InvoiceFilename}}", invoiceFilename)
            .Replace("{{Producer}}", System.Security.SecurityElement.Escape(producer))
            .Replace("{{CreatorTool}}", System.Security.SecurityElement.Escape(CreatorTool))
            .Replace("{{CreationDate}}", _FormatXMPDateTime(dateTimeNow))
            .Replace("{{ModificationDate}}", _FormatXMPDateTime(dateTimeNow))
            .Replace("{{DocumentTitle}}", safeDocumentTitle)
            .Replace("{{Version}}", xmpVersion)
            .Replace("{{DocumentDescription}}", safeDocumentDescription)
            .Replace("{{ConformanceLevel}}", conformanceLevelName);

        var metadataBytes = System.Text.Encoding.UTF8.GetBytes(xmpmeta);
        if (metadataBytes.Length > 0 && metadataBytes[metadataBytes.Length - 1] == 0x0A) // remove trailing EOL
        {
            Array.Resize(ref metadataBytes, metadataBytes.Length - 1);
        }

        // uncompressed, so that tools can find the XMP packet without parsing the PDF
        catalog["Metadata"] = PdfReference.To(new PdfDictionary
        {
            ["Type"] = new PdfName("Metadata"),
            ["Subtype"] = new PdfName("XML"),
            StreamData = metadataBytes
        });

        if (catalog["StructTreeRoot"] == null)
        {
            catalog["MarkInfo"] = new PdfDictionary { ["Marked"] = PdfBoolean.True };
            catalog["StructTreeRoot"] = PdfReference.To(new PdfDictionary { ["Type"] = new PdfName("StructTreeRoot") });
        }

        var iccProfile = PdfReference.To(new PdfDictionary
        {
            ["N"] = new PdfInteger(3),
            StreamData = _LoadEmbeddedResource("OpenEInvoice.Pdf.Resources.sRGB-IEC61966-2.1.icc")
        });
        var outputIntent = new PdfDictionary
        {
            ["Type"] = new PdfName("OutputIntent"),
            ["S"] = new PdfName("GTS_PDFA1"),
            ["OutputConditionIdentifier"] = PdfString.FromAscii("sRGB IEC61966-2.1"),
            ["DestOutputProfile"] = iccProfile
        };
        catalog["OutputIntents"] = new PdfArray([PdfReference.To(outputIntent)]);

        _EmbedFonts(source);
        _DisableImageInterpolation(source);

        return PdfWriter.Write(catalog, info, _NewFileId());
    } // !_CreateFacturXBytes()


    /// <summary>
    /// PDF/A forbids image interpolation (ISO 19005-3, 6.2.8): /Interpolate true of the image XObjects is set to false.
    /// Covers the resources of the pages, of their annotation appearances and, recursively, of form XObjects and patterns.
    /// Inline images in content streams are not changed.
    /// </summary>
    private static void _DisableImageInterpolation(PdfFile document)
    {
        var visited = new HashSet<PdfObject>(PdfIdentityComparer.Instance);

        foreach (var page in document.GetPages())
        {
            _DisableImageInterpolationInResources(PdfFile.GetInheritedAttribute(page, "Resources") as PdfDictionary, visited);

            var annotations = page.GetArray("Annots");
            for (var i = 0; annotations != null && i < annotations.Items.Count; i++)
            {
                var appearances = (annotations.Get(i) as PdfDictionary)?.GetDictionary("AP");
                foreach (var key in new[] { "N", "R", "D" })
                {
                    var appearance = appearances?.Get(key) as PdfDictionary;
                    if (appearance == null)
                    {
                        continue;
                    }

                    if (appearance.IsStream)
                    {
                        _DisableImageInterpolationInXObject(appearance, visited);
                    }
                    else
                    {
                        // appearance subdictionary with one stream per state
                        foreach (var state in appearance.Keys.ToList())
                        {
                            _DisableImageInterpolationInXObject(appearance.Get(state) as PdfDictionary, visited);
                        }
                    }
                }
            }
        }
    } // !_DisableImageInterpolation()


    private static void _DisableImageInterpolationInResources(PdfDictionary resources, HashSet<PdfObject> visited)
    {
        if (resources == null || !visited.Add(resources))
        {
            return;
        }

        foreach (var category in new[] { "XObject", "Pattern" })
        {
            var entries = resources.GetDictionary(category);
            if (entries == null)
            {
                continue;
            }

            foreach (var key in entries.Keys.ToList())
            {
                _DisableImageInterpolationInXObject(entries.Get(key) as PdfDictionary, visited);
            }
        }
    } // !_DisableImageInterpolationInResources()


    private static void _DisableImageInterpolationInXObject(PdfDictionary xObject, HashSet<PdfObject> visited)
    {
        if (xObject == null || !visited.Add(xObject))
        {
            return;
        }

        if (xObject.GetName("Subtype") == "Image")
        {
            if (xObject.Get("Interpolate") != null)
            {
                xObject["Interpolate"] = PdfBoolean.False;
            }

            // soft mask and explicit mask are images, too
            _DisableImageInterpolationInXObject(xObject.Get("SMask") as PdfDictionary, visited);
            _DisableImageInterpolationInXObject(xObject.Get("Mask") as PdfDictionary, visited);
            return;
        }

        // form XObjects and tiling patterns carry their own resources
        _DisableImageInterpolationInResources(xObject.GetDictionary("Resources"), visited);
    } // !_DisableImageInterpolationInXObject()


    /// <summary>The producer written to /Producer and pdf:Producer, which PDF/A requires to be identical</summary>
    private static string _Producer()
    {
        var assemblyVersion = typeof(InvoiceDescriptorPdfSaver).Assembly.GetName().Version;
        return assemblyVersion == null ? CreatorTool : $"{CreatorTool} {assemblyVersion.ToString(3)}";
    } // !_Producer()


    private static byte[] _NewFileId()
    {
#pragma warning disable S4790 // the file identifier only has to be unique, it is no security feature
        using var md5 = MD5.Create();
#pragma warning restore S4790
        return md5.ComputeHash(Guid.NewGuid().ToByteArray());
    } // !_NewFileId()


    private static byte[] _HexToBytes(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        return bytes;
    } // !_HexToBytes()


    /// <summary>
    /// PDF/A requires embedded fonts: fonts of the pages that are not embedded get the font file of the matching installed font
    /// </summary>
    private static void _EmbedFonts(PdfFile document)
    {
        var installedFonts = FontInfoProvider.GetInstalledFonts();

        var processedDescriptors = new HashSet<PdfObject>(PdfIdentityComparer.Instance);

        foreach (var page in document.GetPages())
        {
            var fonts = (PdfFile.GetInheritedAttribute(page, "Resources") as PdfDictionary)?.GetDictionary("Font");
            if (fonts == null)
            {
                continue;
            }

            foreach (var fontKey in fonts.Keys)
            {
                if (fonts.Get(fontKey) is not PdfDictionary font)
                {
                    continue;
                }

                var fontDescriptor = font.GetDictionary("FontDescriptor");
                if (fontDescriptor == null)
                {
                    continue;
                }

                // skip if font data is already embedded
                if (fontDescriptor.ContainsKey("FontFile") ||
                    fontDescriptor.ContainsKey("FontFile2") ||
                    fontDescriptor.ContainsKey("FontFile3"))
                {
                    continue;
                }

                // avoid processing the same descriptor referenced from multiple pages
                if (!processedDescriptors.Add(fontDescriptor))
                {
                    continue;
                }

                var baseFont = font.GetName("BaseFont");
                if (string.IsNullOrWhiteSpace(baseFont))
                {
                    continue;
                }

                baseFont = baseFont.Substring(baseFont.LastIndexOf('+') + 1);
                if (string.IsNullOrWhiteSpace(baseFont))
                {
                    continue;
                }

                _ExtractFontValues(baseFont, font, out var fontFamily, out var fontStyle);

                var match = _FindInstalledFont(installedFonts, baseFont, fontStyle);
                if (match == null || !File.Exists(match.FilePath))
                {
                    Debug.WriteLine(
                        $"Could not find installed font file for '{baseFont}' (family: '{fontFamily}').");
                    continue;
                }

                try
                {
                    var fontFileBytes = File.ReadAllBytes(match.FilePath);
                    fontDescriptor["FontFile2"] = PdfReference.To(new PdfDictionary
                    {
                        ["Filter"] = new PdfName("FlateDecode"),
                        ["Length1"] = new PdfInteger(fontFileBytes.Length),
                        StreamData = PdfFilters.Deflate(fontFileBytes)
                    });
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"Could not embed font '{fontFamily}' from '{match.FilePath}'. Exception: {ex}");
                }
            }
        }
    } // !_EmbedFonts()


    /// <summary>
    /// Maps PostScript family names to the full names of the corresponding TrueType fonts.
    /// </summary>
    private static readonly Dictionary<string, string> _PostScriptToTrueTypeFamilyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "ArialMT", "Arial" },
        { "Times", "Times New Roman" },
        { "TimesNewRomanPSMT", "Times New Roman" },
        { "Courier", "Courier New" },
        { "CourierNewPSMT", "Courier New" }
    };


    /// <summary>
    /// Finds the installed font file that matches the given base font (e.g. "Arial-BoldMT", "Arial,Bold") and style.
    /// Candidates are tried from the most specific (full name including style) to the plain family name.
    /// </summary>
    internal static InstalledFont _FindInstalledFont(List<InstalledFont> installedFonts, string baseFont, PdfFontStyle fontStyle)
    {
        baseFont = baseFont.TrimStart('/');
        var fontFamily = baseFont.Split([',', '-'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

        var families = new List<string>();
        if (_PostScriptToTrueTypeFamilyMap.TryGetValue(fontFamily, out var mapped))
        {
            families.Add(mapped);
        }
        families.Add(fontFamily);
        foreach (var suffix in new[] { "PSMT", "MT" })
        {
            if (fontFamily.Length > suffix.Length && fontFamily.EndsWith(suffix, StringComparison.Ordinal))
            {
                families.Add(fontFamily.Substring(0, fontFamily.Length - suffix.Length));
                break;
            }
        }

        var styleSuffix = string.Empty;
        if (fontStyle.HasFlag(PdfFontStyle.Bold) && fontStyle.HasFlag(PdfFontStyle.Italic))
        {
            styleSuffix = " Bold Italic";
        }
        else if (fontStyle.HasFlag(PdfFontStyle.Bold))
        {
            styleSuffix = " Bold";
        }
        else if (fontStyle.HasFlag(PdfFontStyle.Italic))
        {
            styleSuffix = " Italic";
        }

        // full name (e.g. "Arial Bold" from "Arial,Bold"), then family + style, then the plain family
        var candidates = new List<string> { baseFont.Replace(',', ' ').Replace('-', ' ') };
        if (styleSuffix.Length > 0)
        {
            candidates.AddRange(families.Select(family => family + styleSuffix));
        }
        else
        {
            candidates.AddRange(families.Select(family => family + " Regular"));
        }
        candidates.AddRange(families);

        foreach (var candidate in candidates)
        {
            var match = installedFonts.FirstOrDefault(f =>
                f.FamilyName.Equals(candidate, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                return match;
            }
        }

        return null;
    } // !_FindInstalledFont()

    private static void _ExtractFontValues(string baseFont, PdfDictionary fontDict, out string fontFamily, out PdfFontStyle fontStyle)
    {
        fontStyle = PdfFontStyle.Regular;

        // Split by comma or hyphen to detect styles
        var fontParts = baseFont.Split([',', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (fontParts.Length > 0)
        {
            fontFamily = fontParts[0].TrimStart('/'); // Base font name (e.g., "Arial")
        }
        else
        {
            fontFamily = string.Empty;
        }

        if (fontParts.Length > 1)
        {
            var stylePart = fontParts[1].ToLower();
            if (stylePart.IndexOf("bold", StringComparison.OrdinalIgnoreCase) > -1)
            {
                fontStyle |= PdfFontStyle.Bold;
            }

            if ((stylePart.IndexOf("italic", StringComparison.OrdinalIgnoreCase) > -1) ||
                (stylePart.IndexOf("oblique", StringComparison.OrdinalIgnoreCase) > -1))
            {
                fontStyle |= PdfFontStyle.Italic;
            }
        }

        // Check FontDescriptor flags (if available)
        var flags = fontDict.GetDictionary("FontDescriptor")?.GetInteger("Flags");
        if (flags.HasValue)
        {
            if ((flags.Value & 0x40000) != 0) fontStyle |= PdfFontStyle.Bold;   // ForceBold flag (bit 19)
            if ((flags.Value & 0x40) != 0) fontStyle |= PdfFontStyle.Italic; // Italic flag (bit 7)
        }
    } // !_ExtractFontValues()


    private static string _DetermineFilenameBasedOnVersionAndProfile(ZUGFeRDVersion version, Profile profile)
    {
        if (version == ZUGFeRDVersion.Version1)
        {
            return "ZUGFeRD-invoice.xml";
        }
        else if (version == ZUGFeRDVersion.Version20)
        {
            return "zugferd-invoice.xml";
        }
        else
        {
            if ((profile == Profile.XRechnung1) || (profile == Profile.XRechnung))
            {
                return "xrechnung.xml";
            }
        }

        return "factur-x.xml";
    } // !_DetermineFilenameBasedOnVersionAndProfile()


    internal static string _FormatPdfDateTime(DateTimeOffset dateTime)
    {
        // Format the offset as "+HH'mm'" or "-HH'mm'" (the sign is written once, the parts are absolute values)
        var offset = dateTime.Offset;
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var absoluteOffset = offset.Duration();
        var offsetString = string.Format(CultureInfo.InvariantCulture, "{0}{1:00}'{2:00}'", sign, absoluteOffset.Hours, absoluteOffset.Minutes);

        // Format the datetime according to the PDF specification
        return $"D:{dateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}{offsetString}";
    } // !_FormatPdfDateTime()


    private static string _FormatXMPDateTime(DateTimeOffset dateTime)
    {
        // seconds and offset are included so the value matches the info dictionary date (see PDF/A, ISO 19005-2, 6.6.2.3.1)
        return dateTime.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
    } // !_FormatXMPDateTime()


    private static byte[] _LoadEmbeddedResource(string path)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(path);
        if (stream == null)
        {
            throw new InvalidOperationException($"Embedded resource {path} is missing");
        }

        using var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    } // !_LoadEmbeddedResource()
}
