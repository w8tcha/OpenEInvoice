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
using System.Text;
using OpenEInvoice.Pdf.Engine;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// The internal PDF engine: parser, writer, repair of damaged files and decryption.
/// PDFsharp creates the encrypted files and reads the written ones independently.
/// </summary>
[TestClass]
public sealed class PdfEngineTests
{
    private const string Title = "Rechnung Ä € 漢字";

    private static PdfObject _Parse(string text) => new PdfParser(Encoding.Latin1.GetBytes(text), null).ReadObject();


    [TestMethod]
    public void ParsesLiteralStringEscapes()
    {
        var value = (PdfString)_Parse("(a\\(b\\)c\\\\d\\n\\101\\7x (nested) \\\r\ncontinued\r\nline)");
        Assert.AreEqual("a(b)c\\d\nA\ax (nested) continued\nline", Encoding.Latin1.GetString(value.Value));
    } // !ParsesLiteralStringEscapes()


    [TestMethod]
    public void ParsesHexStringWithWhitespaceAndOddLength()
    {
        var value = (PdfString)_Parse("<48 65 6C\n6C 6F7>");
        Assert.AreSequenceEqual(new byte[] { 0x48, 0x65, 0x6C, 0x6C, 0x6F, 0x70 }, value.Value);
        Assert.IsTrue(value.IsHex);
    } // !ParsesHexStringWithWhitespaceAndOddLength()


    [TestMethod]
    public void ParsesNamesNumbersAndReferences()
    {
        var array = (PdfArray)_Parse("[/A#20B /text#2Fxml -.5 +3 4. 1 2 R 3 true null]");
        Assert.AreEqual("A B", ((PdfName)array.Items[0]).Value);
        Assert.AreEqual("text/xml", ((PdfName)array.Items[1]).Value);
        Assert.AreEqual(-0.5, ((PdfReal)array.Items[2]).Value);
        Assert.AreEqual(3, ((PdfInteger)array.Items[3]).Value);
        Assert.AreEqual(4, ((PdfReal)array.Items[4]).Value);
        var reference = (PdfReference)array.Items[5];
        Assert.AreEqual(1, reference.Number);
        Assert.AreEqual(2, reference.Generation);
        Assert.AreEqual(3, ((PdfInteger)array.Items[6]).Value);
        Assert.IsTrue(((PdfBoolean)array.Items[7]).Value);
        Assert.IsInstanceOfType<PdfNull>(array.Items[8]);
    } // !ParsesNamesNumbersAndReferences()


    [TestMethod]
    public void ParsesDictionaryWithCommentsNullValuesAndMissingValue()
    {
        var dictionary = (PdfDictionary)_Parse("<< /Type /Catalog % a comment >>\n /Removed null /Nested << /Size 5 >> /Missing >>");
        Assert.AreEqual("Catalog", dictionary.GetName("Type"));
        Assert.IsFalse(dictionary.ContainsKey("Removed"));
        Assert.AreEqual(5, dictionary.GetDictionary("Nested").GetInteger("Size"));
        Assert.IsFalse(dictionary.ContainsKey("Missing"));
    } // !ParsesDictionaryWithCommentsNullValuesAndMissingValue()


    [TestMethod]
    public void RejectsDataWithoutPdfHeader()
    {
        Assert.ThrowsExactly<PdfFormatException>(() => PdfFile.Open([.. "this is not a PDF file"u8]));
    } // !RejectsDataWithoutPdfHeader()


    [TestMethod]
    public void TextStringsUseUtf16ForNonAscii()
    {
        Assert.AreSequenceEqual([.. "Invoice"u8], PdfText.Encode("Invoice"));
        var encoded = PdfText.Encode(Title);
        Assert.AreEqual(0xFE, encoded[0]);
        Assert.AreEqual(0xFF, encoded[1]);
        Assert.AreEqual(Title, PdfText.Decode(encoded));
        // PDFDocEncoding: 0xA0 is the euro sign, 0x93 the ligature fi
        Assert.AreEqual("€ﬁ", PdfText.Decode([0xA0, 0x93]));
    } // !TextStringsUseUtf16ForNonAscii()


    [TestMethod]
    public void FlateRoundTripAndPredictor()
    {
        var data = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("factur-x ", 200)));
        Assert.AreSequenceEqual(data, PdfFilters.Inflate(PdfFilters.Deflate(data)));

        // PNG "Up" predictor, 2 columns: rows [1 2], [1 2] + [3 4] = [4 6]
        var predicted = PdfFilters.Deflate([2, 1, 2, 2, 3, 4]);
        var parms = new PdfDictionary { ["Predictor"] = new PdfInteger(12), ["Columns"] = new PdfInteger(2) };
        Assert.AreSequenceEqual(new byte[] { 1, 2, 4, 6 }, PdfFilters.Decode("FlateDecode", predicted, parms));
    } // !FlateRoundTripAndPredictor()


    [TestMethod]
    public void AsciiFiltersDecode()
    {
        Assert.AreSequenceEqual([.. "Hello"u8], PdfFilters.Decode("ASCIIHexDecode", [.. "48656c6c6f>"u8], null));
        Assert.AreSequenceEqual([.. "Hello"u8], PdfFilters.Decode("ASCII85Decode", [.. "87cURDZ~>"u8], null));
    } // !AsciiFiltersDecode()


    private static byte[] _WriteSample(out PdfDictionary shared)
    {
        shared = new PdfDictionary { ["Shared"] = PdfBoolean.True };
        var sharedReference = PdfReference.To(shared);
        var page = new PdfDictionary
        {
            ["Type"] = new PdfName("Page"),
            ["MediaBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfReal(595.28), new PdfInteger(842)]),
            ["Contents"] = PdfReference.To(new PdfDictionary
            {
                // only reachable through a stream dictionary, like the /Resources of a form XObject
                ["OnlyFromStream"] = PdfReference.To(new PdfDictionary { ["Marker"] = new PdfName("Found") }),
                StreamData = [.. "0 0 m 10 10 l S"u8]
            }),
            ["A"] = sharedReference,
            ["B"] = sharedReference
        };
        var pages = new PdfDictionary
        {
            ["Type"] = new PdfName("Pages"),
            ["Count"] = new PdfInteger(1)
        };
        var pageReference = PdfReference.To(page);
        pages["Kids"] = new PdfArray([pageReference]);
        var pagesReference = PdfReference.To(pages);
        page["Parent"] = pagesReference;
        var catalog = new PdfDictionary { ["Type"] = new PdfName("Catalog"), ["Pages"] = pagesReference };
        var info = new PdfDictionary { ["Title"] = PdfString.FromText(Title) };
        return PdfWriter.Write(catalog, info, new byte[16]);
    } // !_WriteSample()


    private static void _AssertSample(PdfFile file)
    {
        Assert.AreEqual(Title, file.Info.GetText("Title"));
        var pages = file.GetPages();
        Assert.HasCount(1, pages);
        Assert.AreEqual("0 0 m 10 10 l S", Encoding.ASCII.GetString(pages[0].GetDictionary("Contents").DecodeStream()));
        Assert.AreEqual("Found", pages[0].GetDictionary("Contents").GetDictionary("OnlyFromStream")?.GetName("Marker"));
        Assert.AreEqual(595.28, ((PdfReal)pages[0].GetArray("MediaBox").Get(2)).Value);
        Assert.AreSame(pages[0].Get("A"), pages[0].Get("B"), "an object referenced twice is written once");
    } // !_AssertSample()


    [TestMethod]
    public void WrittenFileReadsBack()
    {
        var bytes = _WriteSample(out _);

        _AssertSample(PdfFile.Open(bytes));

        // independently: PDFsharp
        using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
        Assert.AreEqual(1, document.PageCount);
        Assert.AreEqual(Title, document.Info.Title);
    } // !WrittenFileReadsBack()


    [TestMethod]
    public void WrittenFileFollowsPdfASyntax()
    {
        var bytes = _WriteSample(out _);
        var text = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF-1.7\n%", text);
        Assert.IsTrue(bytes[10] > 127 && bytes[11] > 127 && bytes[12] > 127 && bytes[13] > 127, "binary comment after the header");
        Assert.Contains("/ID[<", text);
        Assert.DoesNotContain("/Encrypt", text);
        Assert.EndsWith("%%EOF\n", text);
    } // !WrittenFileFollowsPdfASyntax()


    [TestMethod]
    public void RepairsWrongStartXref()
    {
        var text = Encoding.Latin1.GetString(_WriteSample(out _));
        var damaged = Encoding.Latin1.GetBytes(System.Text.RegularExpressions.Regex.Replace(text, @"startxref\n\d+", "startxref\n999999"));

        var file = PdfFile.Open(damaged);
        Assert.IsTrue(file.WasRepaired);
        _AssertSample(file);
    } // !RepairsWrongStartXref()


    [TestMethod]
    public void RepairsShiftedOffsets()
    {
        // line ends converted from LF to CRLF, as git can do to PDF files: every offset after the first line end is wrong
        var text = Encoding.Latin1.GetString(_WriteSample(out _));
        var binaryStart = text.IndexOf("stream\n", StringComparison.Ordinal);
        var shifted = text.Substring(0, binaryStart).Replace("\n", "\r\n") + text.Substring(binaryStart);

        var file = PdfFile.Open(Encoding.Latin1.GetBytes(shifted));
        Assert.IsTrue(file.WasRepaired);
        _AssertSample(file);
    } // !RepairsShiftedOffsets()


    [TestMethod]
    public void ReadsFileWithGarbageBeforeHeader()
    {
        var bytes = _WriteSample(out _);
        var prefixed = "garbage\n"u8.ToArray().Concat(bytes).ToArray();

        _AssertSample(PdfFile.Open(prefixed));
    } // !ReadsFileWithGarbageBeforeHeader()


    [TestMethod]
    public void ReadsIncrementalUpdateNewestRevisionWins()
    {
        var bytes = _WriteSample(out _);
        var original = PdfFile.Open(bytes);
        var infoReference = (PdfReference)original.Trailer["Info"];
        var previousXref = Encoding.Latin1.GetString(bytes).LastIndexOf("startxref\n", StringComparison.Ordinal);
        var previousOffset = Encoding.Latin1.GetString(bytes).Substring(previousXref + 10).Split('\n')[0];
        var rootReference = (PdfReference)original.Trailer["Root"];

        // an incremental update replacing the info dictionary, with a classic cross-reference table
        var update = new StringBuilder();
        var objectOffset = bytes.Length;
        update.Append($"{infoReference.Number} 0 obj\n<</Title(Updated)>>\nendobj\n");
        var xrefOffset = objectOffset + update.Length;
        update.Append($"xref\n{infoReference.Number} 1\n{objectOffset:D10} 00000 n\r\n");
        update.Append($"trailer\n<</Size 100/Root {rootReference.Number} 0 R/Info {infoReference.Number} 0 R/Prev {previousOffset}>>\nstartxref\n{xrefOffset}\n%%EOF\n");
        var updated = bytes.Concat(Encoding.Latin1.GetBytes(update.ToString())).ToArray();

        var file = PdfFile.Open(updated);
        Assert.IsFalse(file.WasRepaired);
        Assert.AreEqual("Updated", file.Info.GetText("Title"));
        Assert.HasCount(1, file.GetPages());
    } // !ReadsIncrementalUpdateNewestRevisionWins()


    private static byte[] _CreateEncrypted(Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler> setEncryption)
    {
        var document = new PdfSharp.Pdf.PdfDocument();
        document.Info.Title = Title;
        var page = document.AddPage();
        using (var graphics = XGraphics.FromPdfPage(page))
        {
            graphics.DrawRectangle(XBrushes.Black, 10, 20, 30, 40);
        }

        document.SecuritySettings.UserPassword = "user";
        document.SecuritySettings.OwnerPassword = "owner";
        setEncryption(document.SecurityHandler);
        using var output = new MemoryStream();
        document.Save(output);
        return output.ToArray();
    } // !_CreateEncrypted()


    private static IEnumerable<object[]> EncryptionVariants =>
    [
        ["RC4 40 bit", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV1())],
        ["RC4 128 bit", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV2With128Bits())],
        ["RC4 128 bit V4", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV4UsingRC4(true))],
        ["AES-128", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV4UsingAES(true))],
        ["AES-128, metadata not encrypted", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV4UsingAES(false))],
        ["AES-256", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV5(true))],
        ["AES-256, metadata not encrypted", (Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler>)(h => h.SetEncryptionToV5(false))]
    ];


    [TestMethod]
    [DynamicData(nameof(EncryptionVariants))]
    public void DecryptsWithUserAndOwnerPassword(string variant, Action<PdfSharp.Pdf.Security.PdfStandardSecurityHandler> setEncryption)
    {
        var bytes = _CreateEncrypted(setEncryption);

        foreach (var password in new[] { "user", "owner" })
        {
            var file = PdfFile.Open(bytes, password);
            Assert.IsTrue(file.IsEncrypted, variant);
            Assert.AreEqual(Title, file.Info.GetText("Title"), $"{variant}, password {password}");
            var content = Encoding.Latin1.GetString(file.GetPages()[0].GetDictionary("Contents").DecodeStream());
            Assert.Contains(" re", content, $"{variant}, password {password}");
        }

        Assert.ThrowsExactly<PdfPasswordException>(() => PdfFile.Open(bytes, "wrong"), variant);
        Assert.ThrowsExactly<PdfPasswordException>(() => PdfFile.Open(bytes), variant);
    } // !DecryptsWithUserAndOwnerPassword()


    [TestMethod]
    public async Task SavesEncryptedSourceAsUnencryptedHybridInvoice()
    {
        var source = _CreateEncrypted(h => h.SetEncryptionToV5(true));
        var descriptor = InvoiceProvider.CreateInvoice();
        using var output = new MemoryStream();

        await InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, new MemoryStream(source), descriptor, password: "owner");

        var file = PdfFile.Open(output.ToArray());
        Assert.IsFalse(file.IsEncrypted);
        Assert.Contains(" re", Encoding.Latin1.GetString(file.GetPages()[0].GetDictionary("Contents").DecodeStream()));
        output.Position = 0;
        Assert.AreEqual(descriptor.InvoiceNo, (await InvoicePdfProcessor.LoadFromPdfAsync(output)).InvoiceNo);
    } // !SavesEncryptedSourceAsUnencryptedHybridInvoice()


    [TestMethod]
    public async Task SaveKeepsStructureTreeOfTaggedSource()
    {
        var bytes = _WriteSample(out _);
        var file = PdfFile.Open(bytes);
        var structTreeRoot = new PdfDictionary { ["Type"] = new PdfName("StructTreeRoot"), ["K"] = new PdfDictionary { ["S"] = new PdfName("Document") } };
        var catalog = file.Catalog;
        catalog["StructTreeRoot"] = PdfReference.To(structTreeRoot);
        catalog["MarkInfo"] = new PdfDictionary { ["Marked"] = PdfBoolean.True };
        catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert(1)") };
        var tagged = PdfWriter.Write(catalog, file.Info, new byte[16]);

        using var output = new MemoryStream();
        await InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, new MemoryStream(tagged), InvoiceProvider.CreateInvoice());

        var result = PdfFile.Open(output.ToArray()).Catalog;
        Assert.AreEqual("Document", result.GetDictionary("StructTreeRoot").GetDictionary("K").GetName("S"));
        Assert.IsFalse(result.ContainsKey("OpenAction"), "actions of the source are dropped");
        Assert.IsNotNull(result.GetArray("AF"));
    } // !SaveKeepsStructureTreeOfTaggedSource()


    [TestMethod]
    public async Task SaveDisablesImageInterpolation()
    {
        var bytes = _WriteSample(out _);
        var file = PdfFile.Open(bytes);
        static PdfDictionary Image(string name) => new() { ["Type"] = new PdfName("XObject"), ["Subtype"] = new PdfName("Image"), ["Width"] = new PdfInteger(1), ["Height"] = new PdfInteger(1), ["ColorSpace"] = new PdfName("DeviceGray"), ["BitsPerComponent"] = new PdfInteger(8), ["Interpolate"] = PdfBoolean.True, ["Name"] = new PdfName(name), StreamData = [0] };
        var mask = Image("Mask");
        var direct = Image("Direct");
        direct["SMask"] = PdfReference.To(mask);
        var nested = Image("Nested");
        var form = new PdfDictionary { ["Type"] = new PdfName("XObject"), ["Subtype"] = new PdfName("Form"), ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(1), new PdfInteger(1)]), ["Resources"] = new PdfDictionary { ["XObject"] = new PdfDictionary { ["I1"] = PdfReference.To(nested) } }, StreamData = [] };
        var page = file.GetPages()[0];
        page["Resources"] = new PdfDictionary { ["XObject"] = new PdfDictionary { ["I0"] = PdfReference.To(direct), ["F0"] = PdfReference.To(form) } };
        var source = PdfWriter.Write(file.Catalog, file.Info, new byte[16]);

        using var output = new MemoryStream();
        await InvoicePdfProcessor.SaveToPdfAsync(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, new MemoryStream(source), InvoiceProvider.CreateInvoice());

        var xObjects = PdfFile.Open(output.ToArray()).GetPages()[0].GetDictionary("Resources").GetDictionary("XObject");
        var savedDirect = xObjects.GetDictionary("I0");
        var savedNested = xObjects.GetDictionary("F0").GetDictionary("Resources").GetDictionary("XObject").GetDictionary("I1");
        foreach (var image in new[] { savedDirect, savedDirect.GetDictionary("SMask"), savedNested })
        {
            Assert.IsFalse(((PdfBoolean)image.Get("Interpolate")).Value, image.GetName("Name"));
        }
    } // !SaveDisablesImageInterpolation()


    [TestMethod]
    [DataRow(null)]
    [DataRow(0L)]
    [DataRow(1L)]
    [DataRow(9999L)]
    [DataRow(10000L)]
    [DataRow(10001L)]
    [DataRow(long.MaxValue)]
    public void InflateDecodesWhateverDecodedLengthTheStreamStates(long? statedLength)
    {
        // the stated length (/DL, /Params /Size) only sizes the output buffer; a wrong one must not change the data
        var data = new byte[10000];
        new Random(1).NextBytes(data);
        var stream = new PdfDictionary { ["Filter"] = new PdfName("FlateDecode"), StreamData = PdfFilters.Deflate(data) };
        if (statedLength.HasValue)
        {
            stream["Params"] = new PdfDictionary { ["Size"] = new PdfInteger(statedLength.Value) };
        }

        var decoded = stream.DecodeStream();
        Assert.HasCount(data.Length, decoded);
        Assert.AreSequenceEqual(data, decoded);
    } // !InflateDecodesWhateverDecodedLengthTheStreamStates()
}
