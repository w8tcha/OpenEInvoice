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

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// A parsed PDF file. Objects are read on demand through the cross-reference table or stream (ISO 32000-1, 7.5);
/// a damaged cross-reference is rebuilt by scanning the file for objects. Encrypted files are decrypted while reading.
/// </summary>
internal sealed class PdfFile
{
    private const int MaxObjectNumber = 8_388_607; // ISO 32000-1, Annex C

    private readonly struct XrefEntry
    {
        private XrefEntry(long offset, int generation, int streamNumber, int index)
        {
            Offset = offset;
            Generation = generation;
            StreamNumber = streamNumber;
            Index = index;
        }

        /// <summary>An object stored directly in the file at the offset; a negative offset marks a free object</summary>
        internal static XrefEntry InFile(long offset, int generation) => new(offset, generation, -1, 0);

        /// <summary>An object stored in an object stream</summary>
        internal static XrefEntry InObjectStream(int streamNumber, int index) => new(-1, 0, streamNumber, index);

        internal long Offset { get; }
        internal int Generation { get; }

        /// <summary>The object stream that holds the object, -1 for an object stored directly in the file</summary>
        internal int StreamNumber { get; }
        internal int Index { get; }
        internal bool IsCompressed => StreamNumber >= 0;
    }

    private readonly byte[] _data;
    private readonly int _headerOffset;
    private Dictionary<int, XrefEntry> _xref = [];
    private readonly Dictionary<int, PdfObject> _objects = [];
    private readonly HashSet<int> _loading = [];
    private readonly Dictionary<int, (byte[] Data, Dictionary<int, int> Offsets, int First)> _objectStreams = [];
    private PdfSecurityHandler _security;
    private int _encryptObjectNumber = -1;
    private bool _repaired;

    private PdfFile(byte[] data, int headerOffset)
    {
        _data = data;
        _headerOffset = headerOffset;
    }

    /// <summary>The trailer dictionary (of the most recent revision)</summary>
    internal PdfDictionary Trailer { get; private set; } = new();

    internal PdfDictionary Catalog => Trailer.GetDictionary("Root");

    internal PdfDictionary Info => Trailer.GetDictionary("Info");

    internal bool IsEncrypted => Trailer.ContainsKey("Encrypt");

    /// <summary>True if the cross-reference information was damaged and rebuilt by scanning the file</summary>
    internal bool WasRepaired => _repaired;

    /// <summary>The file data as read, starting at the first byte of the stream (bytes before the header included)</summary>
    internal byte[] Data => _data;

    /// <summary>Bytes before the %PDF- header; offsets in the file may be counted from the header</summary>
    internal int HeaderOffset => _headerOffset;

    /// <summary>The offset of the most recent cross-reference section, from startxref; -1 if there is none</summary>
    internal long StartXref { get; private set; } = -1;

    /// <summary>The lowest object number not used yet: the trailer /Size, or above the highest number in the cross-references</summary>
    internal int NextObjectNumber
    {
        get
        {
            var next = (int)Math.Min(int.MaxValue - 1, Math.Max(0, Trailer.GetInteger("Size") ?? 0));
            foreach (var number in _xref.Keys)
            {
                next = Math.Max(next, number + 1);
            }

            return Math.Max(next, 1);
        }
    }

    /// <summary>The version from the file header, e.g. "1.7"</summary>
    internal string HeaderVersion { get; private set; }


    internal static PdfFile Open(Stream stream, string password = null)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        return Open(_ReadAll(stream), password);
    } // !Open()


    /// <summary>
    /// The rest of the stream as array. For a seekable stream the array is allocated once with the right size,
    /// instead of growing a buffer and copying it at the end.
    /// </summary>
    private static byte[] _ReadAll(Stream stream)
    {
        if (stream.CanSeek)
        {
            var remaining = stream.Length - stream.Position;
            if (remaining >= 0 && remaining < int.MaxValue)
            {
                var data = new byte[remaining];
                var count = 0;
                int read;
                while (count < data.Length && (read = stream.Read(data, count, data.Length - count)) > 0)
                {
                    count += read;
                }

                if (count < data.Length)
                {
                    Array.Resize(ref data, count);
                    return data;
                }

                // the stream may have grown since its length was read
                var next = stream.ReadByte();
                if (next < 0)
                {
                    return data;
                }

                using var rest = new MemoryStream();
                rest.Write(data, 0, data.Length);
                rest.WriteByte((byte)next);
                stream.CopyTo(rest);
                return rest.ToArray();
            }
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    } // !_ReadAll()


    /// <summary>
    /// Opens the file. For an encrypted file the password may be the user or the owner password;
    /// without a password the empty user password is tried.
    /// </summary>
    /// <exception cref="PdfFormatException">The data is not a PDF file or damaged beyond repair</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password is missing or wrong</exception>
    internal static PdfFile Open(byte[] data, string password = null)
    {
        var headerOffset = _FindHeader(data);
        if (headerOffset < 0)
        {
            throw new PdfFormatException("The data is not a PDF file (no %PDF- header)");
        }

        var file = new PdfFile(data, headerOffset);
        file.HeaderVersion = _ReadHeaderVersion(data, headerOffset);
        file._ReadCrossReferences();
        file._InitSecurity(password);
        return file;
    } // !Open()


    private static int _FindHeader(byte[] data)
    {
        var limit = Math.Min(data.Length - 5, 1024);
        for (var i = 0; i <= limit; i++)
        {
            if (data[i] == '%' && data[i + 1] == 'P' && data[i + 2] == 'D' && data[i + 3] == 'F' && data[i + 4] == '-')
            {
                return i;
            }
        }

        return -1;
    } // !_FindHeader()


    private static string _ReadHeaderVersion(byte[] data, int headerOffset)
    {
        var start = headerOffset + 5;
        var end = start;
        while (end < data.Length && end - start < 8 && ((data[end] >= '0' && data[end] <= '9') || data[end] == '.'))
        {
            end++;
        }

        return PdfText.Latin1String(data, start, end - start);
    } // !_ReadHeaderVersion()


    private void _ReadCrossReferences()
    {
        try
        {
            var startXref = _FindStartXref();
            if (startXref >= 0)
            {
                _ReadXrefChain(startXref);
                StartXref = startXref;
            }
        }
        catch (Exception ex) when (ex is PdfFormatException or InvalidDataException or NotSupportedException or IndexOutOfRangeException or ArgumentException)
        {
            _xref.Clear();
            Trailer = new PdfDictionary();
        }

        if (!_IsUsable())
        {
            StartXref = -1;
            _Repair();
            if (!_IsUsable())
            {
                throw new PdfFormatException("The PDF file has no readable document catalog");
            }
        }
    } // !_ReadCrossReferences()


    /// <summary>The catalog can be read</summary>
    private bool _IsUsable()
    {
        try
        {
            return _xref.Count > 0 && Trailer.Get("Root") is PdfDictionary;
        }
        catch (Exception ex) when (ex is PdfFormatException or InvalidDataException or NotSupportedException)
        {
            return false;
        }
    } // !_IsUsable()


    private long _FindStartXref()
    {
        var start = Math.Max(0, _data.Length - 4096);
        for (var i = _data.Length - 9; i >= start; i--)
        {
            if (_data[i] == 's' && PdfText.Latin1String(_data, i, 9) == "startxref")
            {
                var parser = new PdfParser(_data, this, i + 9);
                return parser.TryReadUnsigned() ?? -1;
            }
        }

        return -1;
    } // !_FindStartXref()


    private void _ReadXrefChain(long startXref)
    {
        var visited = new HashSet<long>();
        long? offset = startXref;
        var first = true;
        while (offset.HasValue && visited.Add(offset.Value))
        {
            var trailer = _ReadXrefSection(offset.Value);
            if (first)
            {
                Trailer = trailer;
                first = false;
            }
            else
            {
                // older trailers only fill keys the newer ones lack
                foreach (var key in trailer.Keys)
                {
                    if (!Trailer.ContainsKey(key) && key is not ("Prev" or "XRefStm"))
                    {
                        Trailer[key] = trailer[key];
                    }
                }
            }

            offset = trailer.GetInteger("Prev");
        }
    } // !_ReadXrefChain()


    /// <summary>Reads a cross-reference table with trailer, or a cross-reference stream; returns the trailer</summary>
    private PdfDictionary _ReadXrefSection(long offset)
    {
        foreach (var candidate in new[] { offset, offset + _headerOffset })
        {
            if (candidate < 0 || candidate >= _data.Length)
            {
                continue;
            }

            var parser = new PdfParser(_data, this, (int)candidate);
            if (parser.TryReadKeyword("xref"))
            {
                return _ReadXrefTable(parser);
            }

            parser.Position = (int)candidate;
            if (parser.TryReadUnsigned() != null)
            {
                parser.Position = (int)candidate;
                var (_, _, value) = parser.ReadIndirectObject();
                if (value is PdfDictionary { IsStream: true } stream && stream.GetName("Type") == "XRef")
                {
                    _ReadXrefStream(stream);
                    return stream;
                }
            }
        }

        throw new PdfFormatException($"No cross-reference section at offset {offset}");
    } // !_ReadXrefSection()


    private PdfDictionary _ReadXrefTable(PdfParser parser)
    {
        while (true)
        {
            var start = parser.TryReadUnsigned();
            if (start == null)
            {
                break;
            }

            var count = parser.TryReadUnsigned() ?? throw new PdfFormatException("Damaged cross-reference table");
            for (long i = 0; i < count; i++)
            {
                var entryOffset = parser.TryReadUnsigned();
                var generation = parser.TryReadUnsigned();
                parser.SkipWhitespace();
                var type = parser.AtEnd ? (byte)0 : _data[parser.Position];
                if (entryOffset == null || generation == null || (type != 'n' && type != 'f'))
                {
                    throw new PdfFormatException("Damaged cross-reference table");
                }

                parser.Position++;
                var number = start.Value + i;
                if (type == 'n' && number > 0 && number <= MaxObjectNumber && !_xref.ContainsKey((int)number))
                {
                    _xref[(int)number] = XrefEntry.InFile(entryOffset.Value, (int)generation.Value);
                }
                else if (type == 'f' && number <= MaxObjectNumber && !_xref.ContainsKey((int)number))
                {
                    // free in this revision: older revisions must not bring the object back
                    _xref[(int)number] = XrefEntry.InFile(-1, (int)generation.Value);
                }
            }
        }

        if (!parser.TryReadKeyword("trailer"))
        {
            throw new PdfFormatException("The cross-reference table has no trailer");
        }

        if (parser.ReadObject() is not PdfDictionary trailer)
        {
            throw new PdfFormatException("The trailer is not a dictionary");
        }

        // hybrid-reference file: the cross-reference stream adds the compressed objects (ISO 32000-1, 7.5.8.4)
        var xrefStream = trailer.GetInteger("XRefStm");
        if (xrefStream.HasValue)
        {
            try
            {
                _ReadXrefSection(xrefStream.Value);
            }
            catch (PdfFormatException)
            {
                // without the stream the compressed objects are found by the repair, if needed
            }
        }

        return trailer;
    } // !_ReadXrefTable()


    private void _ReadXrefStream(PdfDictionary stream)
    {
        var widths = stream.GetArray("W") ?? throw new PdfFormatException("The cross-reference stream has no /W");
        if (widths.Count < 3)
        {
            throw new PdfFormatException("The cross-reference stream has an invalid /W");
        }

        var w = new int[3];
        for (var i = 0; i < 3; i++)
        {
            w[i] = (int)((widths.Get(i) as PdfInteger)?.Value ?? 0);
            if (w[i] < 0 || w[i] > 8)
            {
                throw new PdfFormatException("The cross-reference stream has an invalid /W");
            }
        }

        var size = stream.GetInteger("Size") ?? 0;
        var index = stream.GetArray("Index");
        var sections = new List<(long Start, long Count)>();
        if (index == null)
        {
            sections.Add((0, size));
        }
        else
        {
            for (var i = 0; i + 1 < index.Count; i += 2)
            {
                sections.Add(((index.Get(i) as PdfInteger)?.Value ?? 0, (index.Get(i + 1) as PdfInteger)?.Value ?? 0));
            }
        }

        var data = stream.DecodeStream();
        var entryLength = w[0] + w[1] + w[2];
        var position = 0;
        foreach (var (start, count) in sections)
        {
            for (long i = 0; i < count && position + entryLength <= data.Length; i++)
            {
                var type = w[0] == 0 ? 1 : _ReadField(data, ref position, w[0]);
                var field2 = _ReadField(data, ref position, w[1]);
                var field3 = _ReadField(data, ref position, w[2]);
                var number = start + i;
                if (number <= 0 || number > MaxObjectNumber || _xref.ContainsKey((int)number))
                {
                    continue;
                }

                switch (type)
                {
                    case 0:
                        _xref[(int)number] = XrefEntry.InFile(-1, (int)field3);
                        break;
                    case 1:
                        _xref[(int)number] = XrefEntry.InFile(field2, (int)field3);
                        break;
                    case 2:
                        _xref[(int)number] = XrefEntry.InObjectStream((int)field2, (int)field3);
                        break;
                    default:
                        break; // unknown types are references to the null object
                }
            }
        }
    } // !_ReadXrefStream()


    private static long _ReadField(byte[] data, ref int position, int width)
    {
        long value = 0;
        for (var i = 0; i < width; i++)
        {
            value = (value << 8) | data[position++];
        }

        return value;
    } // !_ReadField()


    /// <summary>
    /// Rebuilds the cross-reference information by scanning the file for "n g obj", the trailer and object streams
    /// </summary>
    private void _Repair()
    {
        _repaired = true;
        _objects.Clear();
        _objectStreams.Clear();
        var oldTrailer = Trailer;
        var xref = new Dictionary<int, XrefEntry>();

        // "n g obj" at the start of a token; the last occurrence wins, as incremental updates append
        for (var i = 0; i + 3 <= _data.Length; i++)
        {
            if (_data[i] != 'o' || _data[i + 1] != 'b' || _data[i + 2] != 'j' || (i + 3 < _data.Length && !PdfParser.IsWhitespace(_data[i + 3]) && !PdfParser.IsDelimiter(_data[i + 3])))
            {
                continue;
            }

            var headerStart = _FindObjectHeaderStart(i);
            if (headerStart < 0)
            {
                continue;
            }

            var parser = new PdfParser(_data, this, headerStart);
            var number = parser.TryReadUnsigned();
            var generation = parser.TryReadUnsigned();
            if (number is > 0 and <= MaxObjectNumber && generation is >= 0 and <= 65535)
            {
                xref[(int)number.Value] = XrefEntry.InFile(headerStart, (int)generation.Value);
            }
        }

        _xref = xref;

        // the last trailer with a /Root, merged with the ones before
        var trailer = new PdfDictionary();
        foreach (var position in _FindAll("trailer"))
        {
            try
            {
                var parser = new PdfParser(_data, this, position + 7);
                if (parser.ReadObject() is PdfDictionary dictionary)
                {
                    foreach (var key in dictionary.Keys)
                    {
                        if (key is not ("Prev" or "XRefStm"))
                        {
                            trailer[key] = dictionary[key];
                        }
                    }
                }
            }
            catch (PdfFormatException)
            {
                // a damaged trailer: try the next one
            }
        }

        // objects in object streams, and cross-reference streams as trailers
        var numbers = new List<int>(xref.Keys);
        numbers.Sort();
        foreach (var number in numbers)
        {
            PdfDictionary dictionary;
            try
            {
                dictionary = _ReadDirectObject(number, xref[number]) as PdfDictionary;
            }
            catch (Exception ex) when (ex is PdfFormatException or InvalidDataException or NotSupportedException)
            {
                continue;
            }

            if (dictionary?.GetName("Type") == "XRef")
            {
                foreach (var key in new[] { "Root", "Info", "ID", "Encrypt" })
                {
                    if (!trailer.ContainsKey(key) && dictionary.ContainsKey(key))
                    {
                        trailer[key] = dictionary[key];
                    }
                }
            }
            else if (dictionary?.GetName("Type") == "ObjStm")
            {
                _IndexObjectStream(number, dictionary);
            }
        }

        _objects.Clear();

        if (!trailer.ContainsKey("Root") && oldTrailer.ContainsKey("Root"))
        {
            trailer["Root"] = oldTrailer["Root"];
        }

        if (trailer.Get("Root") is not PdfDictionary)
        {
            // no usable trailer: look for the catalog itself
            foreach (var number in numbers)
            {
                try
                {
                    if (GetObject(number) is PdfDictionary dictionary && dictionary.GetName("Type") == "Catalog")
                    {
                        trailer["Root"] = new PdfReference(this, number, xref[number].Generation);
                    }
                }
                catch (Exception ex) when (ex is PdfFormatException or InvalidDataException or NotSupportedException)
                {
                    // skip unreadable objects
                }
            }

            _objects.Clear();
        }

        Trailer = trailer;
    } // !_Repair()


    /// <summary>The start of "n g" before "obj" at the position, or -1</summary>
    private int _FindObjectHeaderStart(int objPosition)
    {
        var i = objPosition - 1;
        var digitGroups = 0;
        var start = -1;
        while (digitGroups < 2)
        {
            while (i >= 0 && PdfParser.IsWhitespace(_data[i]))
            {
                i--;
            }

            var end = i;
            while (i >= 0 && _data[i] >= '0' && _data[i] <= '9' && end - i < 10)
            {
                i--;
            }

            if (i == end)
            {
                return -1;
            }

            start = i + 1;
            digitGroups++;
        }

        // the number must start a token
        return i < 0 || PdfParser.IsWhitespace(_data[i]) || PdfParser.IsDelimiter(_data[i]) ? start : -1;
    } // !_FindObjectHeaderStart()


    private IEnumerable<int> _FindAll(string keyword)
    {
        for (var i = 0; i + keyword.Length <= _data.Length; i++)
        {
            if (_data[i] == keyword[0] && PdfText.Latin1String(_data, i, keyword.Length) == keyword)
            {
                yield return i;
            }
        }
    } // !_FindAll()


    private void _IndexObjectStream(int streamNumber, PdfDictionary stream)
    {
        var count = stream.GetInteger("N") ?? 0;
        var data = stream.DecodeStream();
        var parser = new PdfParser(data, this);
        for (var i = 0; i < count; i++)
        {
            var number = parser.TryReadUnsigned();
            var offset = parser.TryReadUnsigned();
            if (number == null || offset == null)
            {
                break;
            }

            // objects found directly in the file take precedence
            if (number is > 0 and <= MaxObjectNumber && !_xref.ContainsKey((int)number.Value))
            {
                _xref[(int)number.Value] = XrefEntry.InObjectStream(streamNumber, i);
            }
        }
    } // !_IndexObjectStream()


    private void _InitSecurity(string password)
    {
        if (Trailer["Encrypt"] is PdfReference reference)
        {
            _encryptObjectNumber = reference.Number;
        }

        var encrypt = Trailer.GetDictionary("Encrypt");
        if (encrypt == null)
        {
            if (Trailer.ContainsKey("Encrypt"))
            {
                throw new PdfFormatException("The encryption dictionary cannot be read");
            }

            return;
        }

        var id = Trailer.GetArray("ID");
        var firstId = (id?.Get(0) as PdfString)?.Value ?? [];

        _security = PdfSecurityHandler.Create(encrypt, firstId, password);

        // objects read before (the catalog check) are not decrypted: forget them, including the targets the trailer's references hold
        _objects.Clear();
        _objectStreams.Clear();
        foreach (var key in new List<string>(Trailer.Keys))
        {
            if (Trailer[key] is PdfReference trailerReference)
            {
                Trailer[key] = new PdfReference(this, trailerReference.Number, trailerReference.Generation);
            }
        }
    } // !_InitSecurity()


    /// <summary>The object with the number, null if it does not exist or cannot be read</summary>
    internal PdfObject GetObject(int number)
    {
        if (_objects.TryGetValue(number, out var cached))
        {
            return cached;
        }

        if (!_xref.TryGetValue(number, out var entry) || (!entry.IsCompressed && entry.Offset < 0))
        {
            return null;
        }

        if (!_loading.Add(number))
        {
            return null; // a cycle, e.g. a stream whose /Length refers to itself
        }

        PdfObject value;
        try
        {
            value = entry.IsCompressed ? _ReadCompressedObject(number, entry) : _ReadDirectObject(number, entry);
        }
        catch (Exception ex) when (ex is PdfFormatException or InvalidDataException or NotSupportedException)
        {
            value = null;
        }
        finally
        {
            _loading.Remove(number);
        }

        if (value == null && !_repaired)
        {
            // the cross-reference is wrong: rebuild it and try again
            _Repair();
            return GetObject(number);
        }

        _objects[number] = value;
        return value;
    } // !GetObject()


    private PdfObject _ReadDirectObject(int number, XrefEntry entry)
    {
        PdfObject value = null;
        foreach (var offset in new[] { entry.Offset, entry.Offset + _headerOffset })
        {
            if (offset < 0 || offset >= _data.Length)
            {
                continue;
            }

            try
            {
                var parser = new PdfParser(_data, this, (int)offset);
                var (readNumber, readGeneration, readValue) = parser.ReadIndirectObject();
                if (readNumber == number)
                {
                    value = readValue;
                    if (_security != null && number != _encryptObjectNumber)
                    {
                        _Decrypt(value, number, readGeneration);
                    }

                    break;
                }
            }
            catch (PdfFormatException) when (offset != entry.Offset + _headerOffset && _headerOffset != 0)
            {
                // try the offset relative to the header
            }
        }

        if (value == null)
        {
            throw new PdfFormatException($"Object {number} is not at the offset the cross-reference gives");
        }

        return value;
    } // !_ReadDirectObject()


    private PdfObject _ReadCompressedObject(int number, XrefEntry entry)
    {
        if (!_objectStreams.TryGetValue(entry.StreamNumber, out var objectStream))
        {
            if (GetObject(entry.StreamNumber) is not PdfDictionary { IsStream: true } stream)
            {
                throw new PdfFormatException($"Object stream {entry.StreamNumber} is missing");
            }

            var data = stream.DecodeStream();
            var count = stream.GetInteger("N") ?? 0;
            var first = (int)(stream.GetInteger("First") ?? 0);
            var offsets = new Dictionary<int, int>();
            var header = new PdfParser(data, this);
            for (var i = 0; i < count; i++)
            {
                var objectNumber = header.TryReadUnsigned();
                var offset = header.TryReadUnsigned();
                if (objectNumber == null || offset == null)
                {
                    break;
                }

                offsets[(int)objectNumber.Value] = (int)offset.Value;
            }

            objectStream = (data, offsets, first);
            _objectStreams[entry.StreamNumber] = objectStream;
        }

        if (!objectStream.Offsets.TryGetValue(number, out var objectOffset))
        {
            throw new PdfFormatException($"Object {number} is not in object stream {entry.StreamNumber}");
        }

        // strings in object streams are not encrypted separately, the whole object stream is
        var parser = new PdfParser(objectStream.Data, this, objectStream.First + objectOffset);
        return parser.ReadObject();
    } // !_ReadCompressedObject()


    private void _Decrypt(PdfObject value, int number, int generation)
    {
        switch (value)
        {
            case PdfString text:
                text.Value = _security.DecryptString(text.Value, number, generation);
                break;
            case PdfArray array:
                foreach (var item in array.Items)
                {
                    _Decrypt(item, number, generation);
                }

                break;
            case PdfDictionary dictionary:
                foreach (var key in dictionary.Keys)
                {
                    _Decrypt(dictionary[key], number, generation);
                }

                if (dictionary.IsStream)
                {
                    _DecryptStream(dictionary, number, generation);
                }

                break;
        }
    } // !_Decrypt()


    private void _DecryptStream(PdfDictionary stream, int number, int generation)
    {
        var type = (stream["Type"] as PdfName)?.Value;
        if (type == "XRef" || (type == "Metadata" && !_security.EncryptMetadata))
        {
            return;
        }

        // a stream with its own crypt filter: only /Identity is supported, which means "not encrypted"
        var filters = stream["Filter"];
        if (filters is PdfArray array && array.Count > 0 && array.Items[0] is PdfName { Value: "Crypt" })
        {
            array.Items.RemoveAt(0);
            if (stream["DecodeParms"] is PdfArray parms && parms.Count > 0)
            {
                parms.Items.RemoveAt(0);
            }

            return;
        }

        if (filters is PdfName { Value: "Crypt" })
        {
            stream.Remove("Filter");
            stream.Remove("DecodeParms");
            return;
        }

        stream.StreamData = _security.DecryptStream(stream.StreamData, number, generation);
    } // !_DecryptStream()


    /// <summary>The leaves of the page tree in order</summary>
    internal List<PdfDictionary> GetPages()
    {
        var pages = new List<PdfDictionary>();
        var visited = new HashSet<PdfObject>(PdfIdentityComparer.Instance);
        _CollectPages(Catalog?.GetDictionary("Pages"), pages, visited, 0);
        return pages;
    } // !GetPages()


    private static void _CollectPages(PdfDictionary node, List<PdfDictionary> pages, HashSet<PdfObject> visited, int depth)
    {
        if (node == null || depth > 64 || !visited.Add(node))
        {
            return;
        }

        var kids = node.GetArray("Kids");
        if (node.GetName("Type") == "Pages" || (kids != null && node.GetName("Type") != "Page"))
        {
            if (kids == null)
            {
                return;
            }

            for (var i = 0; i < kids.Count; i++)
            {
                _CollectPages(kids.Get(i) as PdfDictionary, pages, visited, depth + 1);
            }
        }
        else
        {
            pages.Add(node);
        }
    } // !_CollectPages()


    /// <summary>A page attribute that may be inherited from the page tree (Resources, MediaBox, CropBox, Rotate)</summary>
    internal static PdfObject GetInheritedAttribute(PdfDictionary page, string key)
    {
        var node = page;
        for (var depth = 0; node != null && depth < 64; depth++)
        {
            var value = node.Get(key);
            if (value != null)
            {
                return value;
            }

            node = node.GetDictionary("Parent");
        }

        return null;
    } // !GetInheritedAttribute()
}
