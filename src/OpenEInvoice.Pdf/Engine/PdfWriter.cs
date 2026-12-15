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
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Writes a complete, unencrypted PDF file. Only the objects reachable from the catalog and the info dictionary are
/// written, renumbered from 1. Dictionaries and other non-stream objects are compressed into object streams, with a
/// cross-reference stream (ISO 32000-1, 7.5.7 and 7.5.8), which PDF/A-2 and PDF/A-3 allow. The syntax follows the
/// PDF/A rules (ISO 19005-2, 6.1): binary comment after the header, EOL around stream data and object keywords,
/// /ID in the trailer.
/// </summary>
internal sealed class PdfWriter
{
    /// <summary>Objects per object stream: small enough that a reader decompresses little to get one object</summary>
    private const int ObjectsPerStream = 100;

    private readonly Dictionary<PdfObject, int> _numbers = new(PdfIdentityComparer.Instance);
    private readonly Queue<PdfObject> _pending = new();
    private bool _numbersClosed;

    /// <summary>The number the next new object gets</summary>
    private int _nextNumber = 1;

    /// <summary>An incremental update: references into the parsed file keep their numbers, only new objects are numbered</summary>
    private bool _update;

    private PdfWriter()
    {
    }


    /// <summary>Writes the file</summary>
    /// <param name="catalog">The document catalog</param>
    /// <param name="info">The document information dictionary, optional</param>
    /// <param name="fileId">The file identifier (16 bytes), written as both parts of /ID</param>
    internal static byte[] Write(PdfDictionary catalog, PdfDictionary info, byte[] fileId)
    {
        return new PdfWriter()._Write(catalog, info, fileId);
    } // !Write()


    private byte[] _Write(PdfDictionary catalog, PdfDictionary info, byte[] fileId)
    {
        var rootNumber = _NumberOf(catalog);
        var infoNumber = info != null ? _NumberOf(info) : 0;

        // serialize everything first: this numbers all reachable objects
        var streams = new List<(int Number, byte[] Dictionary, byte[] Data)>();
        var compressible = new List<(int Number, byte[] Body)>();
        while (_pending.Count > 0)
        {
            var value = _pending.Dequeue();
            var number = _numbers[value];
            if (value is PdfDictionary { IsStream: true } stream)
            {
                // the dictionary is serialized now too: objects only it refers to (e.g. the /Resources of a form XObject) must be numbered here
                var dictionary = new MemoryStream();
                _WriteDictionary(dictionary, stream, stream.StreamData.Length);
                streams.Add((number, dictionary.ToArray(), stream.StreamData));
            }
            else
            {
                var body = new MemoryStream();
                _WriteValue(body, value, topLevel: true);
                compressible.Add((number, body.ToArray()));
            }
        }

        var objectCount = _numbers.Count;
        _numbersClosed = true;
        var offsets = new long[objectCount + 1];
        var containers = new int[objectCount + 1];
        var indexes = new int[objectCount + 1];

        var output = new MemoryStream();
        _WriteAscii(output, "%PDF-1.7\n");
        // a comment with bytes above 127, so that transfer programs treat the file as binary (and as PDF/A requires)
        output.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n'], 0, 6);

        foreach (var (number, dictionary, data) in streams)
        {
            offsets[number] = output.Position;
            _WriteAscii(output, number.ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
            output.Write(dictionary, 0, dictionary.Length);
            _WriteStreamData(output, data);
        }

        var nextNumber = objectCount + 1;
        var objectStreamOffsets = new List<long>();
        for (var start = 0; start < compressible.Count; start += ObjectsPerStream)
        {
            var count = Math.Min(ObjectsPerStream, compressible.Count - start);
            var streamNumber = nextNumber++;
            var header = new StringBuilder();
            var content = new MemoryStream();
            for (var i = 0; i < count; i++)
            {
                var (number, body) = compressible[start + i];
                containers[number] = streamNumber;
                indexes[number] = i;
                header.Append(number.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(content.Position.ToString(CultureInfo.InvariantCulture)).Append(' ');
                content.Write(body, 0, body.Length);
                content.WriteByte((byte)'\n');
            }

            var headerBytes = PdfText.Latin1Bytes(header.ToString());
            var data = new byte[headerBytes.Length + content.Length];
            Buffer.BlockCopy(headerBytes, 0, data, 0, headerBytes.Length);
            Buffer.BlockCopy(content.ToArray(), 0, data, headerBytes.Length, (int)content.Length);
            var compressed = PdfFilters.Deflate(data);

            objectStreamOffsets.Add(output.Position);
            _WriteAscii(output, streamNumber.ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
            _WriteAscii(output, "<</Type/ObjStm/N " + count.ToString(CultureInfo.InvariantCulture)
                + "/First " + headerBytes.Length.ToString(CultureInfo.InvariantCulture)
                + "/Filter/FlateDecode/Length " + compressed.Length.ToString(CultureInfo.InvariantCulture) + ">>");
            _WriteStreamData(output, compressed);
        }

        // the cross-reference stream: type 0 free, 1 in the file, 2 in an object stream; /W [1 4 2]
        var xrefNumber = nextNumber;
        var xrefOffset = output.Position;
        var size = xrefNumber + 1;
        var entries = new byte[size * 7];
        _SetEntry(entries, 0, 0, 0, 65535);
        for (var number = 1; number <= objectCount; number++)
        {
            if (containers[number] > 0)
            {
                _SetEntry(entries, number, 2, containers[number], indexes[number]);
            }
            else
            {
                _SetEntry(entries, number, 1, offsets[number], 0);
            }
        }

        for (var i = 0; i < objectStreamOffsets.Count; i++)
        {
            _SetEntry(entries, objectCount + 1 + i, 1, objectStreamOffsets[i], 0);
        }

        _SetEntry(entries, xrefNumber, 1, xrefOffset, 0);
        var xrefData = PdfFilters.Deflate(entries);

        var id = _HexString(fileId);
        var trailer = new StringBuilder();
        trailer.Append(xrefNumber.ToString(CultureInfo.InvariantCulture)).Append(" 0 obj\n");
        trailer.Append("<</Type/XRef/Size ").Append(size.ToString(CultureInfo.InvariantCulture));
        trailer.Append("/W[1 4 2]/Root ").Append(rootNumber.ToString(CultureInfo.InvariantCulture)).Append(" 0 R");
        if (infoNumber > 0)
        {
            trailer.Append("/Info ").Append(infoNumber.ToString(CultureInfo.InvariantCulture)).Append(" 0 R");
        }

        trailer.Append("/ID[").Append(id).Append(id).Append(']');
        trailer.Append("/Filter/FlateDecode/Length ").Append(xrefData.Length.ToString(CultureInfo.InvariantCulture)).Append(">>");
        _WriteAscii(output, trailer.ToString());
        _WriteStreamData(output, xrefData);
        _WriteAscii(output, "startxref\n" + xrefOffset.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
        return output.ToArray();
    } // !_Write()


    /// <summary>
    /// Appends an incremental update (ISO 32000-1, 7.5.6): the replaced objects under their numbers and the new objects
    /// they refer to, all uncompressed, then a cross-reference section of the kind the file ends with (table or stream)
    /// with /Prev to the previous one. The bytes of the file stay as they are, so signatures over them stay valid.
    /// </summary>
    /// <param name="file">The parsed file; neither repaired nor encrypted</param>
    /// <param name="replaced">Objects of the file with their new values</param>
    /// <returns>The updated file and, by object, the offset at which each written object starts</returns>
    internal static (byte[] Data, Dictionary<PdfObject, long> Offsets) WriteUpdate(PdfFile file, IReadOnlyList<(PdfReference Reference, PdfDictionary Value)> replaced)
    {
        if (file.WasRepaired || file.StartXref < 0 || file.HeaderOffset != 0)
        {
            throw new PdfFormatException("The PDF file is damaged, an update cannot be appended to it");
        }

        if (file.IsEncrypted)
        {
            throw new PdfFormatException("The PDF file is encrypted, an update cannot be appended to it");
        }

        return new PdfWriter { _update = true, _nextNumber = file.NextObjectNumber }._WriteUpdate(file, replaced);
    } // !WriteUpdate()


    private (byte[] Data, Dictionary<PdfObject, long> Offsets) _WriteUpdate(PdfFile file, IReadOnlyList<(PdfReference Reference, PdfDictionary Value)> replaced)
    {
        var data = file.Data;
        var output = new MemoryStream(data.Length + 16384);
        output.Write(data, 0, data.Length);
        if (data.Length > 0 && data[data.Length - 1] != '\n' && data[data.Length - 1] != '\r')
        {
            output.WriteByte((byte)'\n');
        }

        var offsets = new Dictionary<PdfObject, long>(PdfIdentityComparer.Instance);
        var entries = new SortedDictionary<int, (long Offset, int Generation)>();
        foreach (var (reference, value) in replaced)
        {
            offsets[value] = output.Position;
            entries[reference.Number] = (output.Position, reference.Generation);
            _WriteIndirectObject(output, reference.Number, reference.Generation, value);
        }

        while (_pending.Count > 0)
        {
            var value = _pending.Dequeue();
            var number = _numbers[value];
            offsets[value] = output.Position;
            entries[number] = (output.Position, 0);
            _WriteIndirectObject(output, number, 0, value);
        }

        _numbersClosed = true;

        var trailer = file.Trailer;
        var originalId = (trailer.GetArray("ID")?.Get(0) as PdfString)?.Value;
        var newId = _NewId();
        var ids = "[" + _HexString(originalId ?? newId) + _HexString(newId) + "]";
        var references = new MemoryStream();
        _WriteAscii(references, "/Root ");
        _WriteValue(references, trailer["Root"]);
        if (trailer["Info"] != null)
        {
            _WriteAscii(references, "/Info ");
            _WriteValue(references, trailer["Info"]);
        }

        var rootAndInfo = PdfText.Latin1String(references.ToArray(), 0, (int)references.Length);
        var previous = file.StartXref.ToString(CultureInfo.InvariantCulture);
        var xrefOffset = output.Position;

        if (_IsXrefTable(data, file.StartXref))
        {
            var table = new StringBuilder("xref\n");
            foreach (var (start, count) in _Runs(entries.Keys))
            {
                table.Append(start.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(count.ToString(CultureInfo.InvariantCulture)).Append('\n');
                for (var number = start; number < start + count; number++)
                {
                    var (offset, generation) = entries[number];
                    // each entry is exactly 20 bytes (ISO 32000-1, 7.5.4)
                    table.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(' ')
                        .Append(generation.ToString("D5", CultureInfo.InvariantCulture)).Append(" n\r\n");
                }
            }

            var size = Math.Max(file.NextObjectNumber, _nextNumber);
            table.Append("trailer\n<</Size ").Append(size.ToString(CultureInfo.InvariantCulture)).Append(rootAndInfo)
                .Append("/ID").Append(ids).Append("/Prev ").Append(previous).Append(">>\n");
            _WriteAscii(output, table.ToString());
        }
        else
        {
            var xrefNumber = _nextNumber++;
            entries[xrefNumber] = (xrefOffset, 0);
            var index = new StringBuilder();
            var rows = new MemoryStream();
            var row = new byte[7];
            foreach (var (start, count) in _Runs(entries.Keys))
            {
                index.Append(index.Length > 0 ? " " : "").Append(start.ToString(CultureInfo.InvariantCulture))
                    .Append(' ').Append(count.ToString(CultureInfo.InvariantCulture));
                for (var number = start; number < start + count; number++)
                {
                    var (offset, generation) = entries[number];
                    _SetEntry(row, 0, 1, offset, generation);
                    rows.Write(row, 0, row.Length);
                }
            }

            var xrefData = PdfFilters.Deflate(rows.ToArray());
            var size = Math.Max(file.NextObjectNumber, _nextNumber);
            _WriteAscii(output, xrefNumber.ToString(CultureInfo.InvariantCulture) + " 0 obj\n<</Type/XRef/Size "
                + size.ToString(CultureInfo.InvariantCulture) + "/Index[" + index + "]/W[1 4 2]" + rootAndInfo
                + "/ID" + ids + "/Prev " + previous
                + "/Filter/FlateDecode/Length " + xrefData.Length.ToString(CultureInfo.InvariantCulture) + ">>");
            _WriteStreamData(output, xrefData);
        }

        _WriteAscii(output, "startxref\n" + xrefOffset.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
        return (output.ToArray(), offsets);
    } // !_WriteUpdate()


    private void _WriteIndirectObject(MemoryStream output, int number, int generation, PdfObject value)
    {
        _WriteAscii(output, number.ToString(CultureInfo.InvariantCulture) + " " + generation.ToString(CultureInfo.InvariantCulture) + " obj\n");
        if (value is PdfDictionary { IsStream: true } stream)
        {
            _WriteDictionary(output, stream, stream.StreamData.Length);
            _WriteStreamData(output, stream.StreamData);
        }
        else
        {
            _WriteValue(output, value, topLevel: true);
            _WriteAscii(output, "\nendobj\n");
        }
    } // !_WriteIndirectObject()


    /// <summary>The section at the offset is a cross-reference table (keyword xref), not a cross-reference stream</summary>
    private static bool _IsXrefTable(byte[] data, long offset)
    {
        var position = (int)offset;
        while (position < data.Length && PdfParser.IsWhitespace(data[position]))
        {
            position++;
        }

        return position + 4 <= data.Length && PdfText.Latin1String(data, position, 4) == "xref";
    } // !_IsXrefTable()


    /// <summary>Consecutive object numbers as (first number, count)</summary>
    private static IEnumerable<(int Start, int Count)> _Runs(IEnumerable<int> sortedNumbers)
    {
        var start = -1;
        var count = 0;
        foreach (var number in sortedNumbers)
        {
            if (count > 0 && number == start + count)
            {
                count++;
                continue;
            }

            if (count > 0)
            {
                yield return (start, count);
            }

            start = number;
            count = 1;
        }

        if (count > 0)
        {
            yield return (start, count);
        }
    } // !_Runs()


    private static byte[] _NewId()
    {
#pragma warning disable S4790 // the file identifier only has to be unique, it is no security feature
        using var md5 = System.Security.Cryptography.MD5.Create();
#pragma warning restore S4790
        return md5.ComputeHash(Guid.NewGuid().ToByteArray());
    } // !_NewId()


    private static void _WriteStreamData(MemoryStream output, byte[] data)
    {
        _WriteAscii(output, "\nstream\n");
        output.Write(data, 0, data.Length);
        _WriteAscii(output, "\nendstream\nendobj\n");
    } // !_WriteStreamData()


    private static void _SetEntry(byte[] entries, int number, int type, long field2, int field3)
    {
        if (field2 > uint.MaxValue)
        {
            throw new InvalidOperationException("The PDF file is larger than 4 GB");
        }

        var position = number * 7;
        entries[position] = (byte)type;
        entries[position + 1] = (byte)(field2 >> 24);
        entries[position + 2] = (byte)(field2 >> 16);
        entries[position + 3] = (byte)(field2 >> 8);
        entries[position + 4] = (byte)field2;
        entries[position + 5] = (byte)(field3 >> 8);
        entries[position + 6] = (byte)field3;
    } // !_SetEntry()


    /// <summary>The object number; a new object is queued for writing</summary>
    private int _NumberOf(PdfObject value)
    {
        if (!_numbers.TryGetValue(value, out var number))
        {
            if (_numbersClosed)
            {
                throw new InvalidOperationException("An object was found after all objects were numbered");
            }

            number = _nextNumber++;
            _numbers[value] = number;
            _pending.Enqueue(value);
        }

        return number;
    } // !_NumberOf()



    private void _WriteValue(MemoryStream output, PdfObject value, bool topLevel = false)
    {
        switch (value)
        {
            case null:
            case PdfNull:
                _WriteAscii(output, "null");
                break;
            case PdfBoolean boolean:
                _WriteAscii(output, boolean.Value ? "true" : "false");
                break;
            case PdfInteger integer:
                _WriteAscii(output, integer.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case PdfReal real:
                _WriteAscii(output, real.Text);
                break;
            case PdfName name:
                _WriteName(output, name.Value);
                break;
            case PdfString text:
                _WriteString(output, text);
                break;
            case PdfArray array:
                output.WriteByte((byte)'[');
                for (var i = 0; i < array.Items.Count; i++)
                {
                    if (i > 0)
                    {
                        _WriteSeparator(output, array.Items[i]);
                    }

                    _WriteValue(output, array.Items[i]);
                }

                output.WriteByte((byte)']');
                break;
            case PdfReference reference:
                _WriteReference(output, reference);
                break;
            case PdfDictionary { IsStream: true } when !topLevel:
                // a stream must be an indirect object
                _WriteAscii(output, _NumberOf(value).ToString(CultureInfo.InvariantCulture) + " 0 R");
                break;
            case PdfDictionary dictionary:
                _WriteDictionary(output, dictionary, -1);
                break;
            default:
                throw new InvalidOperationException($"Unknown PDF object type {value.GetType().Name}");
        }
    } // !_WriteValue()


    /// <summary>A space before a value that does not start with a delimiter, e.g. "/Size 5" but "/Type/Catalog"</summary>
    private static void _WriteSeparator(MemoryStream output, PdfObject value)
    {
        if (value is not (PdfName or PdfString or PdfArray or PdfDictionary { IsStream: false }))
        {
            output.WriteByte((byte)' ');
        }
    } // !_WriteSeparator()


    private void _WriteReference(MemoryStream output, PdfReference reference)
    {
        if (_update && reference.IsInFile)
        {
            // an object of the file: it keeps its number, whether or not this update replaces it
            _WriteAscii(output, reference.Number.ToString(CultureInfo.InvariantCulture) + " "
                + reference.Generation.ToString(CultureInfo.InvariantCulture) + " R");
            return;
        }

        var target = reference.Resolve();
        if (target == null)
        {
            _WriteAscii(output, "null"); // a reference to a missing object is a reference to null
            return;
        }

        _WriteAscii(output, _NumberOf(target).ToString(CultureInfo.InvariantCulture) + " 0 R");
    } // !_WriteReference()


    private void _WriteDictionary(MemoryStream output, PdfDictionary dictionary, int streamLength)
    {
        _WriteAscii(output, "<<");
        foreach (var key in dictionary.Keys)
        {
            if (streamLength >= 0 && key == "Length")
            {
                continue; // written below with the actual length
            }

            var value = dictionary[key];
            if (value is PdfReference reference && reference.Resolve() == null)
            {
                continue; // a reference to a missing object: same as a missing key
            }

            // a key starts with a delimiter, so it needs no separator
            _WriteName(output, key);
            _WriteSeparator(output, value);
            _WriteValue(output, value);
        }

        if (streamLength >= 0)
        {
            _WriteAscii(output, "/Length " + streamLength.ToString(CultureInfo.InvariantCulture));
        }

        _WriteAscii(output, ">>");
    } // !_WriteDictionary()


    private static void _WriteName(MemoryStream output, string name)
    {
        output.WriteByte((byte)'/');
        foreach (var c in name)
        {
            var b = c <= 0xFF ? (byte)c : (byte)'?';
            if (b < 0x21 || b > 0x7E || b == '#' || PdfParser.IsDelimiter(b))
            {
                _WriteAscii(output, "#" + b.ToString("X2", CultureInfo.InvariantCulture));
            }
            else
            {
                output.WriteByte(b);
            }
        }
    } // !_WriteName()


    private static void _WriteString(MemoryStream output, PdfString text)
    {
        var bytes = text.Value;
        var printable = !text.IsHex;
        foreach (var b in bytes)
        {
            if (b < 0x20 || b > 0x7E)
            {
                printable = false;
                break;
            }
        }

        if (!printable)
        {
            _WriteAscii(output, _HexString(bytes));
            return;
        }

        output.WriteByte((byte)'(');
        foreach (var b in bytes)
        {
            if (b == '(' || b == ')' || b == '\\')
            {
                output.WriteByte((byte)'\\');
            }

            output.WriteByte(b);
        }

        output.WriteByte((byte)')');
    } // !_WriteString()


    private static string _HexString(byte[] bytes)
    {
        var builder = new StringBuilder((bytes.Length * 2) + 2);
        builder.Append('<');
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("X2", CultureInfo.InvariantCulture));
        }

        return builder.Append('>').ToString();
    } // !_HexString()


    private static void _WriteAscii(MemoryStream output, string text)
    {
        var bytes = PdfText.Latin1Bytes(text);
        output.Write(bytes, 0, bytes.Length);
    } // !_WriteAscii()
}
