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

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// Tests reading the full font name from the OpenType 'name' table, using minimal synthetic font files.
/// </summary>
[TestClass]
public sealed class FontNameReaderTests
{
    private readonly List<string> _files = [];


    [TestCleanup]
    public void TestCleanup()
    {
        foreach (var file in _files.Where(File.Exists))
        {
            File.Delete(file);
        }
    } // !TestCleanup()


    private sealed record NameRecord(ushort PlatformId, ushort EncodingId, ushort NameId, byte[] Value, int? OffsetOverride = null);


    private static byte[] _Utf16Be(string s) => Encoding.BigEndianUnicode.GetBytes(s);


    private static void _WriteUInt16(List<byte> target, int value)
    {
        target.Add((byte)(value >> 8));
        target.Add((byte)value);
    } // !_WriteUInt16()


    private static void _WriteUInt32(List<byte> target, uint value)
    {
        target.Add((byte)(value >> 24));
        target.Add((byte)(value >> 16));
        target.Add((byte)(value >> 8));
        target.Add((byte)value);
    } // !_WriteUInt32()


    /// <summary>
    /// Builds a font file that only consists of the offset table, the table records and a 'name' table
    /// </summary>
    private static byte[] _BuildFont(IList<NameRecord> records, string tableTag = "name", int extraTables = 0)
    {
        var nameTable = new List<byte>();
        var strings = new List<byte>();
        var headerLength = 6 + (records.Count * 12);

        _WriteUInt16(nameTable, 0); // format
        _WriteUInt16(nameTable, records.Count);
        _WriteUInt16(nameTable, headerLength); // stringOffset
        foreach (var record in records)
        {
            _WriteUInt16(nameTable, record.PlatformId);
            _WriteUInt16(nameTable, record.EncodingId);
            _WriteUInt16(nameTable, 0x409); // languageId
            _WriteUInt16(nameTable, record.NameId);
            _WriteUInt16(nameTable, record.Value.Length);
            _WriteUInt16(nameTable, record.OffsetOverride ?? strings.Count);
            strings.AddRange(record.Value);
        }
        nameTable.AddRange(strings);

        var tableCount = 1 + extraTables;
        var font = new List<byte>();
        _WriteUInt32(font, 0x00010000); // sfntVersion
        _WriteUInt16(font, tableCount);
        _WriteUInt16(font, 0); // searchRange
        _WriteUInt16(font, 0); // entrySelector
        _WriteUInt16(font, 0); // rangeShift

        var nameTableOffset = (uint)(12 + (tableCount * 16));
        for (var i = 0; i < extraTables; i++)
        {
            font.AddRange(Encoding.ASCII.GetBytes("head"));
            _WriteUInt32(font, 0); // checksum
            _WriteUInt32(font, nameTableOffset);
            _WriteUInt32(font, 0);
        }
        font.AddRange(Encoding.ASCII.GetBytes(tableTag));
        _WriteUInt32(font, 0); // checksum
        _WriteUInt32(font, nameTableOffset);
        _WriteUInt32(font, (uint)nameTable.Count);
        font.AddRange(nameTable);
        return [.. font];
    } // !_BuildFont()


    private string _WriteFontFile(byte[] content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-font-{Guid.NewGuid():N}.ttf");
        File.WriteAllBytes(path, content);
        _files.Add(path);
        return path;
    } // !_WriteFontFile()


    [TestMethod]
    public void ReadsMacRomanName()
    {
        var path = _WriteFontFile(_BuildFont([new NameRecord(1, 0, 4, Encoding.ASCII.GetBytes("Test Sans Bold"))]));

        Assert.AreEqual("Test Sans Bold", FontInfoProvider.TryGetFullFontName(path));
    } // !ReadsMacRomanName()


    [TestMethod]
    [DataRow((ushort)0, (ushort)3)] // Unicode platform, Unicode 2.0 BMP
    [DataRow((ushort)3, (ushort)1)] // Windows platform, Unicode BMP
    [DataRow((ushort)3, (ushort)10)] // Windows platform, Unicode full repertoire
    [DataRow((ushort)3, (ushort)0)] // Windows platform, Symbol (strings are UTF-16BE as well)
    public void ReadsUtf16Names(ushort platformId, ushort encodingId)
    {
        var path = _WriteFontFile(_BuildFont([new NameRecord(platformId, encodingId, 4, _Utf16Be("Test Symbol Ä"))]));

        Assert.AreEqual("Test Symbol Ä", FontInfoProvider.TryGetFullFontName(path));
    } // !ReadsUtf16Names()


    [TestMethod]
    public void SkipsOtherNameIdsAndTables()
    {
        var path = _WriteFontFile(_BuildFont(
            [
                new NameRecord(3, 1, 1, _Utf16Be("Family")),
                new NameRecord(3, 1, 2, _Utf16Be("Bold")),
                new NameRecord(3, 1, 4, _Utf16Be("Family Bold"))
            ],
            extraTables: 2));

        Assert.AreEqual("Family Bold", FontInfoProvider.TryGetFullFontName(path));
    } // !SkipsOtherNameIdsAndTables()


    [TestMethod]
    public void SkipsFullNameRecordsPointingBehindTheEndOfTheFile()
    {
        var path = _WriteFontFile(_BuildFont(
            [
                new NameRecord(3, 1, 4, _Utf16Be("Broken"), OffsetOverride: 60000),
                new NameRecord(3, 1, 4, _Utf16Be("Valid"))
            ]));

        Assert.AreEqual("Valid", FontInfoProvider.TryGetFullFontName(path));
    } // !SkipsFullNameRecordsPointingBehindTheEndOfTheFile()


    [TestMethod]
    public void ReturnsEmptyStringWithoutFullName()
    {
        var path = _WriteFontFile(_BuildFont([new NameRecord(3, 1, 1, _Utf16Be("Family"))]));

        Assert.AreEqual(string.Empty, FontInfoProvider.TryGetFullFontName(path));
    } // !ReturnsEmptyStringWithoutFullName()


    [TestMethod]
    public void ReturnsEmptyStringWithoutNameTable()
    {
        var path = _WriteFontFile(_BuildFont([new NameRecord(3, 1, 4, _Utf16Be("Hidden"))], tableTag: "cmap"));

        Assert.AreEqual(string.Empty, FontInfoProvider.TryGetFullFontName(path));
    } // !ReturnsEmptyStringWithoutNameTable()


    [TestMethod]
    public void ReturnsEmptyStringForTooShortFile()
    {
        var path = _WriteFontFile([0x00, 0x01, 0x00, 0x00, 0x00]);

        Assert.AreEqual(string.Empty, FontInfoProvider.TryGetFullFontName(path));
    } // !ReturnsEmptyStringForTooShortFile()


    [TestMethod]
    public void ReturnsEmptyStringForTruncatedFile()
    {
        var font = _BuildFont([new NameRecord(3, 1, 4, _Utf16Be("Truncated"))]);

        // keep the offset table and the start of the table records only
        var path = _WriteFontFile(font[..20]);

        Assert.AreEqual(string.Empty, FontInfoProvider.TryGetFullFontName(path));
    } // !ReturnsEmptyStringForTruncatedFile()


    [TestMethod]
    public void ReturnsEmptyStringForMissingFile()
    {
        Assert.AreEqual(string.Empty, FontInfoProvider.TryGetFullFontName(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.ttf")));
    } // !ReturnsEmptyStringForMissingFile()
}
