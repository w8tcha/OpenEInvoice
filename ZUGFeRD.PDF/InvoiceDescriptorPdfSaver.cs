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
using PdfSharp.Diagnostics;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using System.Linq;
using System.Diagnostics;



namespace s2industries.ZUGFeRD.PDF
{
    internal class InvoiceDescriptorPdfSaver
    {
        internal static async Task SaveAsync(Stream targetStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, Stream pdfSourceStream, InvoiceDescriptor descriptor, string password = null)
        {
            if (pdfSourceStream == null)
            {
                throw new ArgumentNullException("Invalid pdfSourceStream");
            }

            if (descriptor == null)
            {
                throw new ArgumentNullException("Invalid invoiceDescriptor");
            }

            var invoiceFilename = _DetermineFilenameBasedOnVersionAndProfile(version, profile);

            var xmlSourceStream = new MemoryStream();
            descriptor.Save(xmlSourceStream, version, profile, format);
            xmlSourceStream.Seek(0, SeekOrigin.Begin);

            byte[] outputDocumentBytes;

            try
            {
                outputDocumentBytes = _CreateFacturXBytes(pdfSourceStream, xmlSourceStream, version, profile, invoiceFilename, password: password);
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
                throw new ArgumentNullException("Invalid invoiceDescriptor");
            }

            using var pdfSourceStream = File.OpenRead(pdfSourcePath);
            using var targetStream = new MemoryStream();
            await SaveAsync(targetStream, version, profile, format, pdfSourceStream, descriptor, password);
            targetStream.Seek(0, SeekOrigin.Begin);
            System.IO.File.WriteAllBytes(targetPath, targetStream.ToArray());
        } // !SaveAsync()


        private static byte[] _CreateFacturXBytes(Stream pdfStream, MemoryStream xmlStream, ZUGFeRDVersion version, Profile profile, string invoiceFilename, string documentTitle = null, string documentDescription = null, string password = null)
        {
            if (pdfStream == null)
            {
                throw new ArgumentNullException(nameof(pdfStream));
            }

            if (xmlStream == null)
            {
                throw new ArgumentNullException(nameof(xmlStream));
            }

            PdfDocument inputDocument;
            try
            {
                if (!string.IsNullOrWhiteSpace(password))
                {
                    inputDocument = PdfReader.Open(pdfStream, password, PdfDocumentOpenMode.Import);
                }
                else
                {
                    inputDocument = PdfReader.Open(pdfStream, PdfDocumentOpenMode.Import);
                }
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }

            var safeDocumentTitle = "Invoice";
            if (!string.IsNullOrWhiteSpace(documentTitle))
            {
                safeDocumentTitle = documentTitle;
            }

            var safeDocumentDescription = "Invoice";
            if (!string.IsNullOrWhiteSpace(documentDescription))
            {
                safeDocumentDescription = documentDescription;
            }


            var outputDocument = new PdfDocument();

            try
            {
                outputDocument.Options.ManualXmpGeneration = true;
            }
            catch (MissingMethodException ex)
            {
                throw new SaveFailedException("Please reference PDFsharp-extended. This fork of PDFsharp is required for PDF/A generation", ex);
            }

            if (!string.IsNullOrWhiteSpace(password))
            {
                outputDocument.SecuritySettings.UserPassword = password;
            }

            for (var i = 0; i < inputDocument.PageCount; i++)
            {
                outputDocument.AddPage(inputDocument.Pages[i]);
            }

            var xmlChecksum = string.Empty;
            byte[] xmlFileBytes = null;
            using (var md5 = MD5.Create())
            {                
                xmlStream.Seek(0, SeekOrigin.Begin);
                xmlFileBytes = new byte[xmlStream.Length];
                xmlStream.Read(xmlFileBytes, 0, (int)xmlStream.Length);

                xmlStream.Seek(0, SeekOrigin.Begin);
                var hashBytes = md5.ComputeHash(xmlStream);
                xmlChecksum = BitConverter.ToString(hashBytes).Replace("-", "").ToUpperInvariant();
            }

            var xmlFileEncodedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(xmlFileBytes);

            var xmlParamsDict = new PdfDictionary();
            xmlParamsDict.Elements.Add("/CheckSum", new PdfLiteral($"<{xmlChecksum}>"));
            xmlParamsDict.Elements.Add("/ModDate", new PdfString(_FormatPdfDateTime(DateTime.UtcNow)));
            xmlParamsDict.Elements.Add("/Size", new PdfInteger(xmlFileBytes.Length));



            var fStreamDict = new PdfDictionary();
            fStreamDict.CreateStream(xmlFileEncodedBytes);
            fStreamDict.Elements.Add("/Filter", new PdfName("/FlateDecode"));
            fStreamDict.Elements.Add("/Type", new PdfName("/EmbeddedFile"));
            fStreamDict.Elements.Add("/Params", xmlParamsDict);
            fStreamDict.Elements.Add("/Subtype", new PdfName("/text/xml"));
            outputDocument.Internals.AddObject(fStreamDict);


            string relationship;
            switch (profile)
            {
                case Profile.Minimum:
                case Profile.BasicWL:
                    relationship = "Data";
                    break;
                default:
                    relationship = "Alternative";
                    break;
            };

            var af0Dict = new PdfDictionary();
            af0Dict.Elements.Add("/AFRelationship", new PdfName($"/{relationship}"));
            af0Dict.Elements.Add("/Desc", new PdfString("Factur-X XML file"));
            af0Dict.Elements.Add("/Type", new PdfName("/Filespec"));
            af0Dict.Elements.Add("/F", new PdfString(invoiceFilename));
            var af1Dict = new PdfDictionary();
            af1Dict.Elements.Add("/F", fStreamDict.Reference);
            af1Dict.Elements.Add("/UF", fStreamDict.Reference);

            af0Dict.Elements.Add("/EF", af1Dict);
            af0Dict.Elements.Add("/UF", new PdfString(invoiceFilename));
            outputDocument.Internals.AddObject(af0Dict);

            var afPdfArray = new PdfArray();
            afPdfArray.Elements.Add(af0Dict.Reference);
            outputDocument.Internals.AddObject(afPdfArray);
            outputDocument.Internals.Catalog.Elements.Add("/AF", afPdfArray.Reference);


            var dateTimeNow = DateTime.UtcNow;
            var conformanceLevelName = profile.GetXMPName();

            string xmpVersion;            
            switch (version)
            {
                case ZUGFeRDVersion.Version1:
                    xmpVersion = "1.0";
                    break;
                case ZUGFeRDVersion.Version20:
                    xmpVersion = "2p0";
                    break;
                case ZUGFeRDVersion.Version23:
                    xmpVersion = (profile == Profile.XRechnung) ? "3.0" : "1.0"; // ZUGFeRD 2.3 = Factur-X 1.0
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(version), "Unknown version");
            }

            var metadataResource = "";
            switch (version)
            {
                case ZUGFeRDVersion.Version1: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-1.0.xml"; break;
                case ZUGFeRDVersion.Version20: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-2.0.xml"; break;
                case ZUGFeRDVersion.Version23: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-2.3.xml"; break;
            }

            var pdfMetadataTemplate = System.Text.Encoding.Default.GetString(_LoadEmbeddedResource(metadataResource));
            var xmpmeta = pdfMetadataTemplate
                .Replace("{{InvoiceFilename}}", invoiceFilename)
                .Replace("{{CreationDate}}", _FormatXMPDateTime(dateTimeNow))
                .Replace("{{ModificationDate}}", _FormatXMPDateTime(dateTimeNow))
                .Replace("{{DocumentTitle}}", safeDocumentTitle)
                .Replace("{{Version}}", xmpVersion)
                .Replace("{{DocumentDescription}}", safeDocumentDescription)
                .Replace("{{ConformanceLevel}}", conformanceLevelName);

            var metadataBytes = System.Text.Encoding.UTF8.GetBytes(xmpmeta);
            if (metadataBytes[metadataBytes.Length - 1] == 0x0A) // remove trailing EOL
            {
                var trimmedMetadataBytes = new byte[metadataBytes.Length - 1];
                Array.Copy(metadataBytes, trimmedMetadataBytes, trimmedMetadataBytes.Length); // remove eol marker
                metadataBytes = trimmedMetadataBytes;
            }
            

            //            var metadataEncodedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(metadataBytes);

            var metadataDictionary = new PdfDictionary();

            metadataDictionary.CreateStream(metadataBytes);
        //    metadataDictionary.Elements.Add("/Filter", new PdfName("/FlateDecode"));
            metadataDictionary.Elements.Add("/Subtype", new PdfName("/XML"));
            metadataDictionary.Elements.Add("/Type", new PdfName("/Metadata"));

            outputDocument.Internals.AddObject(metadataDictionary);
            outputDocument.Internals.Catalog.Elements.Add("/Metadata", metadataDictionary.Reference);

            var namesPdfArray = new PdfArray();
            namesPdfArray.Elements.Add(new PdfString(invoiceFilename));
            namesPdfArray.Elements.Add(af0Dict.Reference);
            var embeddedFilesDict = new PdfDictionary();
            embeddedFilesDict.Elements.Add("/Names", namesPdfArray);
            var namesDict = new PdfDictionary();
            namesDict.Elements.Add("/EmbeddedFiles", embeddedFilesDict);
            outputDocument.Internals.Catalog.Elements.Add("/Names", namesDict);

            // MarkInfo
            var markInfoDict = new PdfDictionary();
            markInfoDict.Elements.Add("/Marked", new PdfBoolean(true));
            outputDocument.Internals.Catalog.Elements.Add("/MarkInfo", markInfoDict);

            // StructureRoot
            var structTreeRoot = new PdfDictionary
            {
                Elements =
                {
                    ["/Type"] = new PdfName("/StructTreeRoot")
                }
            };
            var structElement = new PdfDictionary
            {
                Elements =
                {
                    ["/Type"] = new PdfName("/StructElem"),
                    ["/S"] = new PdfName("/Document"),
                    ["/P"] = structTreeRoot
                }
            };
            outputDocument.Internals.Catalog.Elements.Add("/StructTreeRoot", structTreeRoot);

            // Profile
            var rgbProfileDict = new PdfDictionary();
            rgbProfileDict.CreateStream(_LoadEmbeddedResource("s2industries.ZUGFeRD.PDF.Resources.sRGB-IEC61966-2.1.icc"));
            rgbProfileDict.Elements.Add("/N", new PdfInteger(3));
            outputDocument.Internals.AddObject(rgbProfileDict);

            var outputIntent0Dict = new PdfDictionary();
            outputIntent0Dict.Elements.Add("/DestOutputProfile", rgbProfileDict.Reference);
            outputIntent0Dict.Elements.Add("/OutputConditionIdentifier", new PdfString("sRGB IEC61966-2.1"));
            outputIntent0Dict.Elements.Add("/S", new PdfName("/GTS_PDFA1"));
            outputIntent0Dict.Elements.Add("/Type", new PdfName("/OutputIntent"));
            outputDocument.Internals.AddObject(outputIntent0Dict);

            var outputIntentsArray = new PdfArray();
            outputIntentsArray.Elements.Add(outputIntent0Dict.Reference);
            outputDocument.Internals.Catalog.Elements.Add("/OutputIntents", outputIntentsArray);
            outputDocument.Info.Creator = "S2 Industries";

            _EmbedFonts(outputDocument);

            var memoryStream = new MemoryStream();
            try
            {
                outputDocument.Save(memoryStream);
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }
            memoryStream.Seek(0, SeekOrigin.Begin);
            return memoryStream.ToArray();
        } // !_CreateFacturXBytes()


        private static void _EmbedFonts(PdfDocument pdfDocument)
        {
            var installedFonts = FontInfoProvider.GetInstalledFonts();

            var postScriptToTrueTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Arial-BoldMT", "Arial Bold" },
                { "ArialMT", "Arial" },
                { "Times-Roman", "Times New Roman" },
                { "Courier-Bold", "Courier New" }
            };

            var processedDescriptors = new HashSet<int>();

            for (var pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
            {
                var page = pdfDocument.Pages[pageIndex];
                PdfDictionary resources = page.Resources;
                if (resources == null || !resources.Elements.ContainsKey("/Font"))
                {
                    continue;
                }

                var fonts = resources.Elements.GetDictionary("/Font");
                foreach (var fontKey in fonts.Elements.Keys)
                {
                    var font = fonts.Elements.GetDictionary(fontKey);
                    if (font == null)
                    {
                        continue;
                    }

                    var fontDescriptor = font.Elements.GetDictionary("/FontDescriptor");
                    if (fontDescriptor == null)
                    {
                        continue;
                    }

                    // skip if font data is already embedded
                    if (fontDescriptor.Elements.ContainsKey("/FontFile") ||
                        fontDescriptor.Elements.ContainsKey("/FontFile2") ||
                        fontDescriptor.Elements.ContainsKey("/FontFile3"))
                    {
                        continue;
                    }

                    // avoid processing the same descriptor referenced from multiple pages
                    if (fontDescriptor.Reference != null &&
                        !processedDescriptors.Add(fontDescriptor.Reference.ObjectNumber))
                    {
                        continue;
                    }

                    var baseFont = font.Elements.GetString("/BaseFont");
                    if (string.IsNullOrWhiteSpace(baseFont))
                    {
                        continue;
                    }

                    baseFont = baseFont.Split('+').Last();
                    _ExtractFontValues(baseFont, fonts, out var fontFamily, out _);

                    if (!installedFonts.Any(f => f.FamilyName.Equals(fontFamily, StringComparison.OrdinalIgnoreCase)) &&
                        postScriptToTrueTypeMap.TryGetValue(fontFamily, out var mapped))
                    {
                        fontFamily = mapped;
                    }

                    if (string.IsNullOrWhiteSpace(fontFamily))
                    {
                        continue;
                    }

                    var match = _FindInstalledFont(installedFonts, baseFont, fontFamily);
                    if (match == null || !File.Exists(match.FilePath))
                    {
                        Debug.WriteLine(
                            $"Could not find installed font file for '{baseFont}' (family: '{fontFamily}').");
                        continue;
                    }

                    try
                    {
                        var fontFileBytes = File.ReadAllBytes(match.FilePath);
                        var compressedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(fontFileBytes);

                        var fontFileStream = new PdfDictionary();
                        fontFileStream.CreateStream(compressedBytes);
                        fontFileStream.Elements.Add("/Filter", new PdfName("/FlateDecode"));
                        fontFileStream.Elements.Add("/Length1", new PdfInteger(fontFileBytes.Length));
                        pdfDocument.Internals.AddObject(fontFileStream);

                        fontDescriptor.Elements["/FontFile2"] = fontFileStream.Reference;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Could not embed font '{fontFamily}' from '{match.FilePath}'. Exception: {ex}");
                    }
                }
            }
        }


        /// <summary>
        /// Finds the best matching installed font by trying the full font name first,
        /// then falling back to the base family name.
        /// </summary>
        private static InstalledFont _FindInstalledFont(List<InstalledFont> installedFonts, string baseFont, string fontFamily)
        {
            // try full name (e.g. "Arial Bold" from "Arial,Bold")
            var fullFontName = baseFont.TrimStart('/').Replace(',', ' ').Replace('-', ' ');
            var match = installedFonts.FirstOrDefault(f =>
                f.FamilyName.Equals(fullFontName, StringComparison.OrdinalIgnoreCase));

            if (match == null)
            {
                match = installedFonts.FirstOrDefault(f =>
                    f.FamilyName.Equals(fontFamily, StringComparison.OrdinalIgnoreCase));
            }

            return match;
        }

        private static List<XFont> _LoadFonts(PdfDocument pdfDocument)
        {
            IEnumerable<InstalledFont> availableFontFamilies = FontInfoProvider.GetInstalledFonts();

            var retval = new List<XFont>();

         //   var fontManager = SKFontManager.Default;
          //  var availableFamilies = fontManager.FontFamilies;

            // Postscript to TrueType mapping as the PDF file contains the Postscript names of the font
            var postScriptToTrueTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Arial-BoldMT", "Arial Bold" },
                { "ArialMT", "Arial" },
                { "Times-Roman", "Times New Roman" },
                { "Courier-Bold", "Courier New" }
                // add more mappings here if needed
            };

            for (var pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
            {
                var page = pdfDocument.Pages[pageIndex];

                // Get the page's resources
                PdfDictionary resources = page.Resources;
                if (resources == null || !resources.Elements.ContainsKey("/Font"))
                {
                    continue;
                }

                var fonts = resources.Elements.GetDictionary("/Font");

                foreach (var fontNameInPdfFile in fonts.Elements.Keys)
                {
                    var font = fonts.Elements.GetDictionary(fontNameInPdfFile);
                    if (font == null)
                    {
                        continue;
                    }

                    var baseFont = font.Elements.GetString("/BaseFont").Split('+').Last();

                    _ExtractFontValues(baseFont, fonts, out var fontFamily, out var fontStyle);

                    // bool existsInSystem = availableFamilies.Any(f => f.Equals(fontFamily, StringComparison.OrdinalIgnoreCase));
                    var existsInSystem = availableFontFamilies.Any(f => f.FamilyName.Equals(fontFamily, StringComparison.OrdinalIgnoreCase));                                          


                    if (!existsInSystem && (postScriptToTrueTypeMap.TryGetValue(fontFamily, out var tempFontName)))
                    {
                        fontFamily = tempFontName;
                    }

                    if (string.IsNullOrWhiteSpace(fontFamily))
                    {
                        continue;
                    }

                    try
                    {
                        var embeddedFont = new XFont(fontFamily, 10, fontStyle);
                        retval.Add(embeddedFont);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Could not load font '{fontFamily}' with style '{fontStyle}'. Exception: {ex}");
                    }
                }
            }

            return retval;
        } // !_LoadFonts()


        private static void _ExtractFontValues(string baseFont, PdfDictionary fontDict, out string fontFamily, out XFontStyleEx fontStyle)
        {
            fontStyle = XFontStyleEx.Regular;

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
                    fontStyle |= XFontStyleEx.Bold;
                }

                if ((stylePart.IndexOf("italic", StringComparison.OrdinalIgnoreCase) > -1) ||
                    (stylePart.IndexOf("oblique", StringComparison.OrdinalIgnoreCase) > -1))
                {
                    fontStyle |= XFontStyleEx.Italic;
                }
            }

            // Check FontDescriptor flags (if available)
            if (fontDict.Elements.ContainsKey("/FontDescriptor"))
            {
                var fontDescriptor = fontDict.Elements.GetDictionary("/FontDescriptor");
                if (fontDescriptor.Elements.ContainsKey("/Flags"))
                {
                    var flags = fontDescriptor.Elements.GetInteger("/Flags");
                    if ((flags & 0x40000) != 0) fontStyle |= XFontStyleEx.Bold;   // Bold flag
                    if ((flags & 0x10) != 0) fontStyle |= XFontStyleEx.Italic; // Italic flag
                }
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


        private static string _FormatPdfDateTime(DateTime dateTime)
        {
            // Get the offset for the current time zone
            var offset = TimeZoneInfo.Local.GetUtcOffset(dateTime);

            // Format the offset as "+HH'mm'" or "-HH'mm'"
            var offsetString = $"{(offset >= TimeSpan.Zero ? "+" : "-")}{offset.Hours:00}'{offset.Minutes:00}'";

            // Format the datetime according to the PDF specification
            return $"D:{dateTime:yyyyMMddHHmmss}{offsetString}";
        } // !_FormatPdfDateTime()


        private static string _FormatXMPDateTime(DateTime dateTime)
        {
            var utcTime = dateTime.ToUniversalTime();
            return $"{utcTime:yyyy-MM-ddTHH:mm}Z";
        } // !_FormatXMPDateTime()


        private static byte[] _LoadEmbeddedResource(string path)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream(path);
            if (stream == null)
            {
                return null;
            }

            using var memoryStream = new MemoryStream();
            stream.CopyTo(memoryStream);
            return memoryStream.ToArray();
        } // !_LoadEmbeddedResource()
    }
}
