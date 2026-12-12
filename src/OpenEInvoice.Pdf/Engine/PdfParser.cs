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
using System.Globalization;
using System.IO;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Reads PDF objects from bytes (ISO 32000-1, 7.2 and 7.3). Lenient where real-world files commonly deviate from the standard.
/// </summary>
internal sealed class PdfParser
{
    private const int MaxDepth = 256;

    private readonly byte[] _data;
    private readonly PdfFile _file;
    private int _depth;

    internal PdfParser(byte[] data, PdfFile file, int position = 0)
    {
        _data = data;
        _file = file;
        Position = position;
    }

    internal int Position { get; set; }

    internal bool AtEnd => Position >= _data.Length;


    internal static bool IsWhitespace(byte b) => b is 0 or 9 or 10 or 12 or 13 or 32;

    internal static bool IsDelimiter(byte b) => b is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';

    private static bool _IsRegular(byte b) => !IsWhitespace(b) && !IsDelimiter(b);


    /// <summary>Skips whitespace and comments</summary>
    internal void SkipWhitespace()
    {
        while (Position < _data.Length)
        {
            var b = _data[Position];
            if (IsWhitespace(b))
            {
                Position++;
            }
            else if (b == '%')
            {
                while (Position < _data.Length && _data[Position] != '\r' && _data[Position] != '\n')
                {
                    Position++;
                }
            }
            else
            {
                return;
            }
        }
    } // !SkipWhitespace()


    /// <summary>True if the keyword follows (after whitespace); the position is moved behind it</summary>
    internal bool TryReadKeyword(string keyword)
    {
        var start = Position;
        SkipWhitespace();
        if (_Matches(Position, keyword) && (Position + keyword.Length >= _data.Length || !_IsRegular(_data[Position + keyword.Length])))
        {
            Position += keyword.Length;
            return true;
        }

        Position = start;
        return false;
    } // !TryReadKeyword()


    private bool _Matches(int position, string text)
    {
        if (position < 0 || position + text.Length > _data.Length)
        {
            return false;
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (_data[position + i] != text[i])
            {
                return false;
            }
        }

        return true;
    } // !_Matches()


    /// <summary>Reads an unsigned integer token, or returns null (position unchanged)</summary>
    internal long? TryReadUnsigned()
    {
        var start = Position;
        SkipWhitespace();
        var begin = Position;
        long value = 0;
        while (Position < _data.Length && _data[Position] >= '0' && _data[Position] <= '9' && Position - begin < 18)
        {
            value = (value * 10) + (_data[Position] - '0');
            Position++;
        }

        if (Position == begin || (Position < _data.Length && _IsRegular(_data[Position])))
        {
            Position = start;
            return null;
        }

        return value;
    } // !TryReadUnsigned()


    /// <summary>Reads the next object; references are created for "n g R"</summary>
    internal PdfObject ReadObject()
    {
        SkipWhitespace();
        if (Position >= _data.Length)
        {
            throw new PdfFormatException("Unexpected end of data");
        }

        if (++_depth > MaxDepth)
        {
            throw new PdfFormatException("Objects are nested too deeply");
        }

        try
        {
            var b = _data[Position];
            switch (b)
            {
                case (byte)'/':
                    return _ReadName();
                case (byte)'(':
                    return _ReadLiteralString();
                case (byte)'[':
                    return _ReadArray();
                case (byte)'<':
                    return Position + 1 < _data.Length && _data[Position + 1] == '<' ? _ReadDictionary() : _ReadHexString();
                default:
                    if ((b >= '0' && b <= '9') || b == '+' || b == '-' || b == '.')
                    {
                        return _ReadNumberOrReference();
                    }

                    return _ReadKeywordObject();
            }
        }
        finally
        {
            _depth--;
        }
    } // !ReadObject()


    private PdfObject _ReadKeywordObject()
    {
        var start = Position;
        while (Position < _data.Length && _IsRegular(_data[Position]))
        {
            Position++;
        }

        var keyword = PdfText.Latin1String(_data, start, Position - start);
        switch (keyword)
        {
            case "true": return PdfBoolean.True;
            case "false": return PdfBoolean.False;
            case "null": return PdfNull.Instance;
            default:
                Position = start;
                throw new PdfFormatException($"Unexpected token '{(keyword.Length > 0 ? keyword : ((char)_data[start]).ToString())}' at offset {start}");
        }
    } // !_ReadKeywordObject()


    private PdfName _ReadName()
    {
        Position++; // '/'
        var buffer = new MemoryStream();
        while (Position < _data.Length && _IsRegular(_data[Position]))
        {
            var b = _data[Position];
            if (b == '#' && Position + 2 < _data.Length && _HexValue(_data[Position + 1]) >= 0 && _HexValue(_data[Position + 2]) >= 0)
            {
                buffer.WriteByte((byte)((_HexValue(_data[Position + 1]) << 4) | _HexValue(_data[Position + 2])));
                Position += 3;
            }
            else
            {
                buffer.WriteByte(b);
                Position++;
            }
        }

        var bytes = buffer.ToArray();
        return new PdfName(PdfText.Latin1String(bytes, 0, bytes.Length));
    } // !_ReadName()


    private PdfObject _ReadNumberOrReference()
    {
        var start = Position;
        while (Position < _data.Length && ((_data[Position] >= '0' && _data[Position] <= '9') || _data[Position] is (byte)'+' or (byte)'-' or (byte)'.'))
        {
            Position++;
        }

        var text = PdfText.Latin1String(_data, start, Position - start);
        if (text.IndexOf('.') < 0 && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
        {
            // "n g R"?
            if (integer >= 0 && integer <= int.MaxValue)
            {
                var afterNumber = Position;
                var generation = TryReadUnsigned();
                if (generation.HasValue && generation.Value <= 65535)
                {
                    SkipWhitespace();
                    if (Position < _data.Length && _data[Position] == 'R' && (Position + 1 >= _data.Length || !_IsRegular(_data[Position + 1])))
                    {
                        Position++;
                        return new PdfReference(_file, (int)integer, (int)generation.Value);
                    }
                }

                Position = afterNumber;
            }

            return new PdfInteger(integer);
        }

        // lenient: "--5", "4.-5" and similar are read as far as possible, as most readers do
        var cleaned = _CleanReal(text);
        if (!double.TryParse(cleaned, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var real))
        {
            real = 0;
            cleaned = "0";
        }

        return new PdfReal(real, cleaned);
    } // !_ReadNumberOrReference()


    private static string _CleanReal(string text)
    {
        var builder = new System.Text.StringBuilder();
        var seenDot = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if ((c == '-' || c == '+') && builder.Length == 0)
            {
                if (c == '-')
                {
                    builder.Append(c);
                }
            }
            else if (c == '.' && !seenDot)
            {
                seenDot = true;
                builder.Append(c);
            }
            else if (c >= '0' && c <= '9')
            {
                builder.Append(c);
            }
        }

        var result = builder.ToString();
        if (result.StartsWith("-.", StringComparison.Ordinal))
        {
            result = "-0" + result.Substring(1);
        }
        else if (result.StartsWith(".", StringComparison.Ordinal))
        {
            result = "0" + result;
        }

        if (result.EndsWith(".", StringComparison.Ordinal))
        {
            result = result.Substring(0, result.Length - 1);
        }

        return result.Length == 0 || result == "-" ? "0" : result;
    } // !_CleanReal()


    private PdfString _ReadLiteralString()
    {
        Position++; // '('
        var buffer = new MemoryStream();
        var nesting = 1;
        while (Position < _data.Length)
        {
            var b = _data[Position++];
            switch (b)
            {
                case (byte)'(':
                    nesting++;
                    buffer.WriteByte(b);
                    break;
                case (byte)')':
                    if (--nesting == 0)
                    {
                        return new PdfString(buffer.ToArray());
                    }

                    buffer.WriteByte(b);
                    break;
                case (byte)'\\':
                    _ReadEscape(buffer);
                    break;
                case (byte)'\r':
                    // an unescaped end-of-line is read as a single line feed
                    if (Position < _data.Length && _data[Position] == '\n')
                    {
                        Position++;
                    }

                    buffer.WriteByte((byte)'\n');
                    break;
                default:
                    buffer.WriteByte(b);
                    break;
            }
        }

        // unterminated: take what is there
        return new PdfString(buffer.ToArray());
    } // !_ReadLiteralString()


    private void _ReadEscape(MemoryStream buffer)
    {
        if (Position >= _data.Length)
        {
            return;
        }

        var e = _data[Position++];
        switch (e)
        {
            case (byte)'n': buffer.WriteByte((byte)'\n'); break;
            case (byte)'r': buffer.WriteByte((byte)'\r'); break;
            case (byte)'t': buffer.WriteByte((byte)'\t'); break;
            case (byte)'b': buffer.WriteByte(8); break;
            case (byte)'f': buffer.WriteByte(12); break;
            case (byte)'\r':
                // line continuation
                if (Position < _data.Length && _data[Position] == '\n')
                {
                    Position++;
                }

                break;
            case (byte)'\n':
                break;
            default:
                if (e >= '0' && e <= '7')
                {
                    var value = e - '0';
                    for (var i = 0; i < 2 && Position < _data.Length && _data[Position] >= '0' && _data[Position] <= '7'; i++)
                    {
                        value = (value * 8) + (_data[Position++] - '0');
                    }

                    buffer.WriteByte((byte)value);
                }
                else
                {
                    // \( \) \\ and unknown escapes: the character itself
                    buffer.WriteByte(e);
                }

                break;
        }
    } // !_ReadEscape()


    private PdfString _ReadHexString()
    {
        Position++; // '<'
        var buffer = new MemoryStream();
        var high = -1;
        while (Position < _data.Length)
        {
            var b = _data[Position++];
            if (b == '>')
            {
                break;
            }

            var value = _HexValue(b);
            if (value < 0)
            {
                continue; // whitespace and invalid characters
            }

            if (high < 0)
            {
                high = value;
            }
            else
            {
                buffer.WriteByte((byte)((high << 4) | value));
                high = -1;
            }
        }

        if (high >= 0)
        {
            buffer.WriteByte((byte)(high << 4)); // odd number of digits: the last one is followed by 0
        }

        return new PdfString(buffer.ToArray(), isHex: true);
    } // !_ReadHexString()


    private PdfArray _ReadArray()
    {
        Position++; // '['
        var array = new PdfArray();
        while (true)
        {
            SkipWhitespace();
            if (Position >= _data.Length)
            {
                return array; // unterminated
            }

            if (_data[Position] == ']')
            {
                Position++;
                return array;
            }

            if (_IsStructureEnd())
            {
                return array; // missing ']' before ">>" or "endobj"
            }

            array.Add(ReadObject());
        }
    } // !_ReadArray()


    private PdfDictionary _ReadDictionary()
    {
        Position += 2; // "<<"
        var dictionary = new PdfDictionary();
        while (true)
        {
            SkipWhitespace();
            if (Position >= _data.Length)
            {
                return dictionary; // unterminated
            }

            if (_data[Position] == '>' && Position + 1 < _data.Length && _data[Position + 1] == '>')
            {
                Position += 2;
                return dictionary;
            }

            if (_data[Position] != '/')
            {
                if (_Matches(Position, "endobj") || _Matches(Position, "stream"))
                {
                    return dictionary; // missing ">>"
                }

                // not a key: skip the value
                ReadObject();
                continue;
            }

            var key = _ReadName().Value;
            SkipWhitespace();
            if (Position >= _data.Length || (_data[Position] == '>' && Position + 1 < _data.Length && _data[Position + 1] == '>'))
            {
                // "/Key >>": the value is missing
                continue;
            }

            var value = ReadObject();
            if (value is not PdfNull)
            {
                // a null value is the same as a missing key (ISO 32000-1, 7.3.7)
                dictionary[key] = value;
            }
        }
    } // !_ReadDictionary()


    private bool _IsStructureEnd() => (_data[Position] == '>' && Position + 1 < _data.Length && _data[Position + 1] == '>') || _Matches(Position, "endobj");


    private static int _HexValue(byte b)
    {
        if (b >= '0' && b <= '9')
        {
            return b - '0';
        }

        if (b >= 'a' && b <= 'f')
        {
            return b - 'a' + 10;
        }

        if (b >= 'A' && b <= 'F')
        {
            return b - 'A' + 10;
        }

        return -1;
    } // !_HexValue()


    /// <summary>
    /// Reads "n g obj ... endobj" at the current position, including the stream data of a stream object.
    /// </summary>
    internal (int Number, int Generation, PdfObject Value) ReadIndirectObject()
    {
        var number = TryReadUnsigned();
        var generation = TryReadUnsigned();
        if (number == null || generation == null || number > int.MaxValue || generation > 65535 || !TryReadKeyword("obj"))
        {
            throw new PdfFormatException($"No object header at offset {Position}");
        }

        SkipWhitespace();
        PdfObject value;
        if (_Matches(Position, "endobj"))
        {
            value = PdfNull.Instance; // empty object
        }
        else
        {
            value = ReadObject();
        }

        if (value is PdfDictionary dictionary && TryReadKeyword("stream"))
        {
            dictionary.StreamData = _ReadStreamData(dictionary);
        }

        TryReadKeyword("endobj");
        return ((int)number.Value, (int)generation.Value, value);
    } // !ReadIndirectObject()


    private byte[] _ReadStreamData(PdfDictionary dictionary)
    {
        // "stream" is followed by CRLF or LF; a lone CR is tolerated
        if (Position < _data.Length && _data[Position] == '\r')
        {
            Position++;
        }

        if (Position < _data.Length && _data[Position] == '\n')
        {
            Position++;
        }

        var start = Position;
        long length = -1;
        try
        {
            length = dictionary.GetInteger("Length") ?? -1;
        }
        catch (Exception ex) when (ex is PdfFormatException or NotSupportedException or InvalidDataException)
        {
            // an unreadable indirect /Length: search for endstream instead
        }

        if (length >= 0 && start + length <= _data.Length)
        {
            var end = (int)(start + length);
            var check = new PdfParser(_data, null, end);
            if (check.TryReadKeyword("endstream"))
            {
                Position = check.Position;
                return _Slice(start, end);
            }
        }

        // the /Length is wrong or missing: the data ends at "endstream", without the end-of-line marker before it
        var index = _IndexOf("endstream", start);
        if (index < 0)
        {
            var endObject = _IndexOf("endobj", start);
            index = endObject < 0 ? _data.Length : endObject;
            Position = index;
        }
        else
        {
            Position = index + "endstream".Length;
        }

        var dataEnd = index;
        if (dataEnd > start && _data[dataEnd - 1] == '\n')
        {
            dataEnd--;
        }

        if (dataEnd > start && _data[dataEnd - 1] == '\r')
        {
            dataEnd--;
        }

        return _Slice(start, dataEnd);
    } // !_ReadStreamData()


    private byte[] _Slice(int start, int end)
    {
        var result = new byte[end - start];
        Buffer.BlockCopy(_data, start, result, 0, result.Length);
        return result;
    } // !_Slice()


    private int _IndexOf(string text, int start)
    {
        var first = (byte)text[0];
        for (var i = start; i <= _data.Length - text.Length; i++)
        {
            if (_data[i] == first && _Matches(i, text))
            {
                return i;
            }
        }

        return -1;
    } // !_IndexOf()
}
