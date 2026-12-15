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
using System.IO.Compression;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Stream filters (ISO 32000-1, 7.4): decoding of the general-purpose filters, Flate encoding.
/// Image-only filters (DCTDecode, JPXDecode, CCITTFaxDecode, JBIG2Decode) are not needed and not supported.
/// </summary>
internal static class PdfFilters
{
    internal static byte[] Decode(PdfDictionary stream)
    {
        var data = stream.StreamData ?? [];
        var filters = _AsList(stream.Get("Filter") ?? stream.Get("F"));
        var parameters = _AsList(stream.Get("DecodeParms") ?? stream.Get("DP"));

        // the decoded size an embedded file (or a stream) states: lets the last filter allocate its output once
        var decodedLength = stream.GetInteger("DL") ?? stream.GetDictionary("Params")?.GetInteger("Size");
        for (var i = 0; i < filters.Count; i++)
        {
            if (filters[i] is not PdfName name)
            {
                throw new InvalidDataException("A stream filter is not a name");
            }

            var parms = i < parameters.Count ? parameters[i] as PdfDictionary : null;
            data = Decode(name.Value, data, parms, i == filters.Count - 1 ? decodedLength : null);
        }

        return data;
    } // !Decode()


    internal static byte[] Decode(string filter, byte[] data, PdfDictionary parms, long? decodedLength = null)
    {
        switch (filter)
        {
            case "FlateDecode":
            case "Fl":
                // with a predictor the inflated data is not the decoded data
                return _ApplyPredictor(Inflate(data, parms == null ? decodedLength : null), parms);
            case "LZWDecode":
            case "LZW":
                return _ApplyPredictor(_LzwDecode(data, (parms?.GetInteger("EarlyChange") ?? 1) != 0), parms);
            case "ASCIIHexDecode":
            case "AHx":
                return _AsciiHexDecode(data);
            case "ASCII85Decode":
            case "A85":
                return _Ascii85Decode(data);
            case "RunLengthDecode":
            case "RL":
                return _RunLengthDecode(data);
            case "Crypt":
                return data; // decryption happens when the object is read
            default:
                throw new NotSupportedException($"The stream filter {filter} is not supported");
        }
    } // !Decode()


    private static List<PdfObject> _AsList(PdfObject value) => value switch
    {
        null => [],
        PdfArray array => array.Items.ConvertAll(item => item.Resolve()),
        _ => [value]
    };


    /// <summary>zlib (RFC 1950) or raw deflate data; damaged data is decoded as far as possible</summary>
    /// <param name="data">The compressed data</param>
    /// <param name="expectedLength">The decoded length, if known: the output is allocated once. A wrong value only costs a copy.</param>
    internal static byte[] Inflate(byte[] data, long? expectedLength = null)
    {
        var offset = 0;
        if (data.Length >= 2 && (data[0] & 0x0F) == 8 && ((data[0] << 8) | data[1]) % 31 == 0)
        {
            offset = 2; // zlib header; the Adler-32 checksum at the end is ignored by DeflateStream
        }

        using var input = new MemoryStream(data, offset, data.Length - offset, writable: false);
        using var deflate = new DeflateStream(input, CompressionMode.Decompress);
        // deflate shrinks data at most about 1032 times: a larger stated length is wrong, maybe on purpose
        var capacity = expectedLength is > 0 and <= MaxPresizedLength && expectedLength.Value <= (long)data.Length * 1032 + 1024
            ? (int)expectedLength.Value
            : 0;
        using var output = new MemoryStream(capacity);
        var buffer = new byte[16384];
        try
        {
            int read;
            while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
            }
        }
        catch (InvalidDataException) when (output.Length > 0)
        {
            // damaged or truncated data: keep what could be decoded, as other readers do
        }

        // a correct expected length fills the buffer exactly: no copy
        return capacity > 0 && output.Length == capacity ? output.GetBuffer() : output.ToArray();
    } // !Inflate()


    /// <summary>The largest decoded length that is allocated up front</summary>
    private const int MaxPresizedLength = 256 * 1024 * 1024;


    /// <summary>Compresses into zlib format (RFC 1950), as FlateDecode expects</summary>
    internal static byte[] Deflate(byte[] data)
    {
        using var output = new MemoryStream();
        output.WriteByte(0x78);
        output.WriteByte(0x9C);
        using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(data, 0, data.Length);
        }

        // Adler-32, big-endian
        uint a = 1, b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }

        var adler = (b << 16) | a;
        output.WriteByte((byte)(adler >> 24));
        output.WriteByte((byte)(adler >> 16));
        output.WriteByte((byte)(adler >> 8));
        output.WriteByte((byte)adler);
        return output.ToArray();
    } // !Deflate()


    /// <summary>PNG (10-15) and TIFF (2) predictors (ISO 32000-1, 7.4.4.4)</summary>
    private static byte[] _ApplyPredictor(byte[] data, PdfDictionary parms)
    {
        var predictor = parms?.GetInteger("Predictor") ?? 1;
        if (predictor <= 1)
        {
            return data;
        }

        var colors = (int)Math.Max(1, parms.GetInteger("Colors") ?? 1);
        var bitsPerComponent = (int)Math.Max(1, parms.GetInteger("BitsPerComponent") ?? 8);
        var columns = (int)Math.Max(1, parms.GetInteger("Columns") ?? 1);
        var bytesPerPixel = Math.Max(1, (colors * bitsPerComponent + 7) / 8);
        var rowLength = (colors * bitsPerComponent * columns + 7) / 8;

        if (predictor == 2)
        {
            if (bitsPerComponent != 8)
            {
                throw new NotSupportedException("The TIFF predictor is only supported for 8 bits per component");
            }

            var result = (byte[])data.Clone();
            for (var row = 0; row < result.Length; row += rowLength)
            {
                for (var i = row + bytesPerPixel; i < Math.Min(row + rowLength, result.Length); i++)
                {
                    result[i] = (byte)(result[i] + result[i - bytesPerPixel]);
                }
            }

            return result;
        }

        // PNG: every row starts with its filter type byte
        using var output = new MemoryStream();
        var previous = new byte[rowLength];
        var current = new byte[rowLength];
        for (var position = 0; position < data.Length; position += rowLength + 1)
        {
            var type = data[position];
            var available = Math.Min(rowLength, data.Length - position - 1);
            Array.Clear(current, 0, rowLength);
            Buffer.BlockCopy(data, position + 1, current, 0, Math.Max(0, available));
            for (var i = 0; i < rowLength; i++)
            {
                var left = i >= bytesPerPixel ? current[i - bytesPerPixel] : 0;
                var up = previous[i];
                var upLeft = i >= bytesPerPixel ? previous[i - bytesPerPixel] : 0;
                current[i] = type switch
                {
                    1 => (byte)(current[i] + left),
                    2 => (byte)(current[i] + up),
                    3 => (byte)(current[i] + ((left + up) >> 1)),
                    4 => (byte)(current[i] + _Paeth(left, up, upLeft)),
                    _ => current[i]
                };
            }

            output.Write(current, 0, Math.Max(0, available));
            (previous, current) = (current, previous);
        }

        return output.ToArray();
    } // !_ApplyPredictor()


    private static int _Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    } // !_Paeth()


    private static byte[] _LzwDecode(byte[] data, bool earlyChange)
    {
        using var output = new MemoryStream();
        var table = new List<byte[]>(4096);
        void Reset()
        {
            table.Clear();
            for (var i = 0; i < 256; i++)
            {
                table.Add([(byte)i]);
            }

            table.Add(null); // 256 clear table
            table.Add(null); // 257 end of data
        }

        Reset();
        var codeLength = 9;
        long bitBuffer = 0;
        var bitCount = 0;
        byte[] previous = null;
        foreach (var value in data)
        {
            bitBuffer = (bitBuffer << 8) | value;
            bitCount += 8;
            while (bitCount >= codeLength)
            {
                var code = (int)((bitBuffer >> (bitCount - codeLength)) & ((1 << codeLength) - 1));
                bitCount -= codeLength;
                if (code == 256)
                {
                    Reset();
                    codeLength = 9;
                    previous = null;
                    continue;
                }

                if (code == 257)
                {
                    return output.ToArray();
                }

                byte[] entry;
                if (code < table.Count && table[code] != null)
                {
                    entry = table[code];
                    if (previous != null && table.Count < 4096)
                    {
                        table.Add(_Append(previous, entry[0]));
                    }
                }
                else if (previous != null && code == table.Count)
                {
                    entry = _Append(previous, previous[0]);
                    if (table.Count < 4096)
                    {
                        table.Add(entry);
                    }
                }
                else
                {
                    return output.ToArray(); // damaged data
                }

                output.Write(entry, 0, entry.Length);
                previous = entry;

                var limit = table.Count + (earlyChange ? 1 : 0);
                if (limit >= 2048)
                {
                    codeLength = 12;
                }
                else if (limit >= 1024)
                {
                    codeLength = 11;
                }
                else if (limit >= 512)
                {
                    codeLength = 10;
                }
            }
        }

        return output.ToArray();
    } // !_LzwDecode()


    private static byte[] _Append(byte[] bytes, byte value)
    {
        var result = new byte[bytes.Length + 1];
        Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length);
        result[bytes.Length] = value;
        return result;
    } // !_Append()


    private static byte[] _AsciiHexDecode(byte[] data)
    {
        using var output = new MemoryStream();
        var high = -1;
        foreach (var b in data)
        {
            if (b == '>')
            {
                break;
            }

            int value = b switch
            {
                >= (byte)'0' and <= (byte)'9' => b - '0',
                >= (byte)'a' and <= (byte)'f' => b - 'a' + 10,
                >= (byte)'A' and <= (byte)'F' => b - 'A' + 10,
                _ => -1
            };
            if (value < 0)
            {
                continue;
            }

            if (high < 0)
            {
                high = value;
            }
            else
            {
                output.WriteByte((byte)((high << 4) | value));
                high = -1;
            }
        }

        if (high >= 0)
        {
            output.WriteByte((byte)(high << 4));
        }

        return output.ToArray();
    } // !_AsciiHexDecode()


    private static byte[] _Ascii85Decode(byte[] data)
    {
        using var output = new MemoryStream();
        var group = new int[5];
        var count = 0;
        var start = data.Length >= 2 && data[0] == '<' && data[1] == '~' ? 2 : 0;
        for (var i = start; i < data.Length; i++)
        {
            var b = data[i];
            if (b == '~')
            {
                break;
            }

            if (b == 'z' && count == 0)
            {
                output.Write(new byte[4], 0, 4);
                continue;
            }

            if (b < '!' || b > 'u')
            {
                continue; // whitespace
            }

            group[count++] = b - '!';
            if (count == 5)
            {
                _WriteAscii85Group(output, group, 4);
                count = 0;
            }
        }

        if (count > 1)
        {
            for (var i = count; i < 5; i++)
            {
                group[i] = 84; // pad with 'u'
            }

            _WriteAscii85Group(output, group, count - 1);
        }

        return output.ToArray();
    } // !_Ascii85Decode()


    private static void _WriteAscii85Group(MemoryStream output, int[] group, int bytes)
    {
        long value = 0;
        foreach (var digit in group)
        {
            value = (value * 85) + digit;
        }

        for (var i = 0; i < bytes; i++)
        {
            output.WriteByte((byte)(value >> (24 - (8 * i))));
        }
    } // !_WriteAscii85Group()


    private static byte[] _RunLengthDecode(byte[] data)
    {
        using var output = new MemoryStream();
        var i = 0;
        while (i < data.Length)
        {
            var length = data[i++];
            if (length == 128)
            {
                break;
            }

            if (length < 128)
            {
                var count = Math.Min(length + 1, data.Length - i);
                output.Write(data, i, count);
                i += count;
            }
            else if (i < data.Length)
            {
                var value = data[i++];
                for (var j = 0; j < 257 - length; j++)
                {
                    output.WriteByte(value);
                }
            }
        }

        return output.ToArray();
    } // !_RunLengthDecode()
}
