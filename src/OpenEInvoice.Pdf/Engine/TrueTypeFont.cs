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

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Reads the metrics of a TrueType font (glyph-outline 'glyf' fonts) and writes subsets of it for embedding.
/// Glyph ids are kept in the subset, so a PDF can use them as CIDs with an identity CIDToGIDMap.
/// </summary>
internal sealed class TrueTypeFont
{
    private readonly byte[] _data;
    private readonly Dictionary<string, (int Offset, int Length)> _tables = new(StringComparer.Ordinal);
    private readonly Dictionary<int, int> _cmap = [];
    private readonly ushort[] _advances;
    private readonly int[] _glyphOffsets;

    /// <summary>The PostScript name, e.g. Lato-Regular</summary>
    internal string PostScriptName { get; }

    internal int UnitsPerEm { get; }

    internal int GlyphCount { get; }

    /// <summary>Font bounding box in font units: xMin, yMin, xMax, yMax</summary>
    internal short[] BoundingBox { get; }

    internal short Ascender { get; }

    internal short Descender { get; }

    internal short LineGap { get; }

    internal short CapHeight { get; }

    internal double ItalicAngle { get; }

    internal int WeightClass { get; }

    internal TrueTypeFont(byte[] data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));

        var version = _UInt32(0);
        if (version != 0x00010000 && version != 0x74727565) // 1.0 or 'true'
        {
            throw new NotSupportedException("Only TrueType fonts with glyph outlines are supported.");
        }

        int numTables = _UInt16(4);
        for (var i = 0; i < numTables; i++)
        {
            var record = 12 + (i * 16);
            var tag = Encoding.ASCII.GetString(_data, record, 4);
            _tables[tag] = ((int)_UInt32(record + 8), (int)_UInt32(record + 12));
        }

        foreach (var required in new[] { "head", "hhea", "hmtx", "maxp", "loca", "glyf" })
        {
            if (!_tables.ContainsKey(required))
            {
                throw new NotSupportedException($"The font has no '{required}' table.");
            }
        }

        var head = _tables["head"].Offset;
        UnitsPerEm = _UInt16(head + 18);
        BoundingBox = [_Int16(head + 36), _Int16(head + 38), _Int16(head + 40), _Int16(head + 42)];
        var longOffsets = _Int16(head + 50) != 0;

        GlyphCount = _UInt16(_tables["maxp"].Offset + 4);

        var hhea = _tables["hhea"].Offset;
        Ascender = _Int16(hhea + 4);
        Descender = _Int16(hhea + 6);
        LineGap = _Int16(hhea + 8);
        int numberOfHMetrics = _UInt16(hhea + 34);

        _advances = new ushort[GlyphCount];
        var hmtx = _tables["hmtx"].Offset;
        for (var glyph = 0; glyph < GlyphCount; glyph++)
        {
            // glyphs after the last metric repeat its advance
            _advances[glyph] = _UInt16(hmtx + (Math.Min(glyph, numberOfHMetrics - 1) * 4));
        }

        _glyphOffsets = new int[GlyphCount + 1];
        var loca = _tables["loca"].Offset;
        for (var glyph = 0; glyph <= GlyphCount; glyph++)
        {
            _glyphOffsets[glyph] = longOffsets ? (int)_UInt32(loca + (glyph * 4)) : _UInt16(loca + (glyph * 2)) * 2;
        }

        CapHeight = (short)(Ascender * 0.7);
        if (_tables.TryGetValue("OS/2", out var os2))
        {
            WeightClass = _UInt16(os2.Offset + 4);
            if (_UInt16(os2.Offset) >= 2 && os2.Length >= 90)
            {
                CapHeight = _Int16(os2.Offset + 88);
            }
        }

        if (_tables.TryGetValue("post", out var post))
        {
            ItalicAngle = _Int16(post.Offset + 4) + (_UInt16(post.Offset + 6) / 65536.0);
        }

        PostScriptName = _ReadPostScriptName() ?? "Font";
        // subsets for embedding have no cmap: PDF maps text to glyphs itself
        if (_tables.ContainsKey("cmap"))
        {
            _ReadCmap();
        }
    } // !TrueTypeFont()


    /// <summary>The glyph id of a Unicode code point, 0 (.notdef) if the font has none</summary>
    internal int GetGlyphId(int codePoint) => _cmap.TryGetValue(codePoint, out var glyph) ? glyph : 0;


    /// <summary>The advance width of a glyph in font units</summary>
    internal int GetAdvance(int glyphId) => glyphId >= 0 && glyphId < GlyphCount ? _advances[glyphId] : 0;


    /// <summary>
    /// Writes a font with only the given glyphs (plus .notdef and the components of composite glyphs). The glyph ids
    /// stay the same, the outlines of all other glyphs are removed.
    /// </summary>
    internal byte[] Subset(IEnumerable<int> glyphIds)
    {
        var keep = new HashSet<int> { 0 };
        var pending = new Stack<int>(glyphIds.Where(g => g > 0 && g < GlyphCount));
        while (pending.Count > 0)
        {
            var glyph = pending.Pop();
            if (!keep.Add(glyph))
            {
                continue;
            }

            foreach (var component in _CompositeComponents(glyph))
            {
                pending.Push(component);
            }
        }

        // glyf and loca with the kept outlines; loca is always written with long offsets
        var glyf = new MemoryStream();
        var loca = new byte[(GlyphCount + 1) * 4];
        var glyfStart = _tables["glyf"].Offset;
        for (var glyph = 0; glyph < GlyphCount; glyph++)
        {
            _WriteUInt32(loca, glyph * 4, (uint)glyf.Length);
            var length = _glyphOffsets[glyph + 1] - _glyphOffsets[glyph];
            if (keep.Contains(glyph) && length > 0)
            {
                glyf.Write(_data, glyfStart + _glyphOffsets[glyph], length);
                while (glyf.Length % 4 != 0)
                {
                    glyf.WriteByte(0);
                }
            }
        }

        _WriteUInt32(loca, GlyphCount * 4, (uint)glyf.Length);

        var head = _Copy("head");
        _WriteUInt32(head, 8, 0); // checkSumAdjustment, set below
        head[50] = 0;
        head[51] = 1; // indexToLocFormat: long

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["head"] = head,
            ["hhea"] = _Copy("hhea"),
            ["maxp"] = _Copy("maxp"),
            ["hmtx"] = _Copy("hmtx"),
            ["loca"] = loca,
            ["glyf"] = glyf.ToArray()
        };

        // hinting programs, so that the kept glyphs render as in the original font
        foreach (var optional in new[] { "cvt ", "fpgm", "prep", "OS/2" })
        {
            if (_tables.ContainsKey(optional))
            {
                tables[optional] = _Copy(optional);
            }
        }

        var font = _WriteFont(tables);

        // checkSumAdjustment makes the checksum of the whole font 0xB1B0AFBA
        var headOffset = _TableOffset(font, "head");
        _WriteUInt32(font, headOffset + 8, unchecked(0xB1B0AFBA - _Checksum(font, 0, font.Length)));
        return font;
    } // !Subset()


    private IEnumerable<int> _CompositeComponents(int glyph)
    {
        var start = _tables["glyf"].Offset + _glyphOffsets[glyph];
        var length = _glyphOffsets[glyph + 1] - _glyphOffsets[glyph];
        if (length < 10 || _Int16(start) >= 0)
        {
            yield break; // empty or simple glyph
        }

        const int argsAreWords = 0x0001, haveScale = 0x0008, moreComponents = 0x0020, haveXAndYScale = 0x0040, haveTwoByTwo = 0x0080;
        var position = start + 10;
        int flags;
        do
        {
            flags = _UInt16(position);
            yield return _UInt16(position + 2);
            position += 4 + ((flags & argsAreWords) != 0 ? 4 : 2);
            if ((flags & haveScale) != 0)
            {
                position += 2;
            }
            else if ((flags & haveXAndYScale) != 0)
            {
                position += 4;
            }
            else if ((flags & haveTwoByTwo) != 0)
            {
                position += 8;
            }
        }
        while ((flags & moreComponents) != 0 && position < start + length);
    } // !_CompositeComponents()


    private void _ReadCmap()
    {
        var cmap = _tables["cmap"].Offset;
        int count = _UInt16(cmap + 2);
        int format4 = -1, format12 = -1;
        for (var i = 0; i < count; i++)
        {
            int platform = _UInt16(cmap + 4 + (i * 8));
            int encoding = _UInt16(cmap + 6 + (i * 8));
            var offset = cmap + (int)_UInt32(cmap + 8 + (i * 8));
            int format = _UInt16(offset);
            var unicode = platform == 0 || (platform == 3 && (encoding == 1 || encoding == 10));
            if (!unicode)
            {
                continue;
            }

            if (format == 12)
            {
                format12 = offset;
            }
            else if (format == 4 && format4 < 0)
            {
                format4 = offset;
            }
        }

        if (format12 >= 0)
        {
            var groups = (int)_UInt32(format12 + 12);
            for (var i = 0; i < groups; i++)
            {
                var group = format12 + 16 + (i * 12);
                var startCode = (int)_UInt32(group);
                var endCode = (int)_UInt32(group + 4);
                var startGlyph = (int)_UInt32(group + 8);
                for (var code = startCode; code <= endCode && code <= 0x10FFFF; code++)
                {
                    _cmap[code] = startGlyph + (code - startCode);
                }
            }
        }
        else if (format4 >= 0)
        {
            var segments = _UInt16(format4 + 6) / 2;
            var endCodes = format4 + 14;
            var startCodes = endCodes + (segments * 2) + 2;
            var deltas = startCodes + (segments * 2);
            var rangeOffsets = deltas + (segments * 2);
            for (var segment = 0; segment < segments; segment++)
            {
                int end = _UInt16(endCodes + (segment * 2));
                int start = _UInt16(startCodes + (segment * 2));
                var delta = _Int16(deltas + (segment * 2));
                int rangeOffset = _UInt16(rangeOffsets + (segment * 2));
                for (var code = start; code <= end && code != 0xFFFF; code++)
                {
                    int glyph;
                    if (rangeOffset == 0)
                    {
                        glyph = (code + delta) & 0xFFFF;
                    }
                    else
                    {
                        var address = rangeOffsets + (segment * 2) + rangeOffset + ((code - start) * 2);
                        glyph = _UInt16(address);
                        if (glyph != 0)
                        {
                            glyph = (glyph + delta) & 0xFFFF;
                        }
                    }

                    if (glyph != 0)
                    {
                        _cmap[code] = glyph;
                    }
                }
            }
        }
    } // !_ReadCmap()


    private string _ReadPostScriptName()
    {
        if (!_tables.TryGetValue("name", out var name))
        {
            return null;
        }

        int count = _UInt16(name.Offset + 2);
        var strings = name.Offset + _UInt16(name.Offset + 4);
        for (var i = 0; i < count; i++)
        {
            var record = name.Offset + 6 + (i * 12);
            int platform = _UInt16(record);
            if (_UInt16(record + 6) != 6) // name id 6: PostScript name
            {
                continue;
            }

            int length = _UInt16(record + 8);
            var offset = strings + _UInt16(record + 10);
            var text = platform == 3 || platform == 0
                ? Encoding.BigEndianUnicode.GetString(_data, offset, length)
                : Encoding.ASCII.GetString(_data, offset, length);
            return new string(text.Where(c => c > ' ' && c < 127 && "[](){}<>/%".IndexOf(c) < 0).ToArray());
        }

        return null;
    } // !_ReadPostScriptName()


    private static byte[] _WriteFont(SortedDictionary<string, byte[]> tables)
    {
        var numTables = tables.Count;
        var entrySelector = 0;
        while ((1 << (entrySelector + 1)) <= numTables)
        {
            entrySelector++;
        }

        var searchRange = (1 << entrySelector) * 16;
        var headerLength = 12 + (numTables * 16);
        var length = headerLength + tables.Values.Sum(t => (t.Length + 3) & ~3);
        var font = new byte[length];

        _WriteUInt32(font, 0, 0x00010000);
        _WriteUInt16(font, 4, numTables);
        _WriteUInt16(font, 6, searchRange);
        _WriteUInt16(font, 8, entrySelector);
        _WriteUInt16(font, 10, (numTables * 16) - searchRange);

        var position = headerLength;
        var index = 0;
        foreach (var table in tables)
        {
            var record = 12 + (index++ * 16);
            Encoding.ASCII.GetBytes(table.Key, 0, 4, font, record);
            Buffer.BlockCopy(table.Value, 0, font, position, table.Value.Length);
            _WriteUInt32(font, record + 4, _Checksum(font, position, (table.Value.Length + 3) & ~3));
            _WriteUInt32(font, record + 8, (uint)position);
            _WriteUInt32(font, record + 12, (uint)table.Value.Length);
            position += (table.Value.Length + 3) & ~3;
        }

        return font;
    } // !_WriteFont()


    private static int _TableOffset(byte[] font, string tag)
    {
        int numTables = (font[4] << 8) | font[5];
        for (var i = 0; i < numTables; i++)
        {
            var record = 12 + (i * 16);
            if (Encoding.ASCII.GetString(font, record, 4) == tag)
            {
                return (font[record + 8] << 24) | (font[record + 9] << 16) | (font[record + 10] << 8) | font[record + 11];
            }
        }

        return -1;
    } // !_TableOffset()


    private static uint _Checksum(byte[] data, int offset, int length)
    {
        uint sum = 0;
        for (var i = 0; i < length; i += 4)
        {
            uint word = 0;
            for (var j = 0; j < 4; j++)
            {
                word = (word << 8) | (offset + i + j < data.Length && i + j < length ? data[offset + i + j] : (byte)0);
            }

            sum = unchecked(sum + word);
        }

        return sum;
    } // !_Checksum()


    private byte[] _Copy(string tag)
    {
        var (offset, length) = _tables[tag];
        var copy = new byte[length];
        Buffer.BlockCopy(_data, offset, copy, 0, length);
        return copy;
    }

    private ushort _UInt16(int offset) => (ushort)((_data[offset] << 8) | _data[offset + 1]);

    private short _Int16(int offset) => (short)((_data[offset] << 8) | _data[offset + 1]);

    private uint _UInt32(int offset) => ((uint)_data[offset] << 24) | ((uint)_data[offset + 1] << 16) | ((uint)_data[offset + 2] << 8) | _data[offset + 3];

    private static void _WriteUInt16(byte[] data, int offset, int value)
    {
        data[offset] = (byte)(value >> 8);
        data[offset + 1] = (byte)value;
    }

    private static void _WriteUInt32(byte[] data, int offset, uint value)
    {
        data[offset] = (byte)(value >> 24);
        data[offset + 1] = (byte)(value >> 16);
        data[offset + 2] = (byte)(value >> 8);
        data[offset + 3] = (byte)value;
    }
}
