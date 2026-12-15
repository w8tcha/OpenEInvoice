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
using System.Linq;
using System.Text;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf.Rendering;

/// <summary>
/// A TrueType font used by rendered pages: maps text to glyph ids, measures it and writes the font as a subset
/// Type0/CIDFontType2 font with Identity-H encoding and a ToUnicode CMap, so the text stays searchable and copyable.
/// </summary>
internal sealed class PdfFontResource
{
    private readonly TrueTypeFont _font;
    private readonly SortedDictionary<int, string> _usedGlyphs = [];
    private readonly int _fallbackGlyph;

    /// <summary>Name of the font in the page resources, e.g. F1</summary>
    internal string ResourceName { get; }

    internal PdfFontResource(TrueTypeFont font, string resourceName)
    {
        _font = font;
        ResourceName = resourceName;
        _fallbackGlyph = font.GetGlyphId('?');
    }

    /// <summary>Distance from the baseline to the top of capital letters, in points</summary>
    internal double CapHeight(double size) => _font.CapHeight * size / _font.UnitsPerEm;

    /// <summary>Recommended distance between two baselines, in points</summary>
    internal double LineHeight(double size) => (_font.Ascender - _font.Descender + _font.LineGap) * size / _font.UnitsPerEm;

    /// <summary>The width of a text in points</summary>
    internal double Measure(string text, double size)
    {
        // called for every candidate line while wrapping text: no allocations
        var advance = 0;
        var i = 0;
        while (text != null && i < text.Length)
        {
            if (_NextGlyph(text, ref i, out var glyph, out _, out _))
            {
                advance += _font.GetAdvance(glyph);
            }
        }

        return (double)advance * size / _font.UnitsPerEm;
    } // !Measure()


    /// <summary>The text as hex string of glyph ids for the Tj operator; the glyphs are recorded for the subset</summary>
    internal string Encode(string text)
    {
        var builder = new StringBuilder(2 + 4 * (text?.Length ?? 0)).Append('<');
        var i = 0;
        while (text != null && i < text.Length)
        {
            var start = i;
            if (!_NextGlyph(text, ref i, out var glyph, out var replacement, out _))
            {
                continue;
            }

            builder.Append(_Hex[(glyph >> 12) & 0xF]).Append(_Hex[(glyph >> 8) & 0xF]).Append(_Hex[(glyph >> 4) & 0xF]).Append(_Hex[glyph & 0xF]);
            if (!_usedGlyphs.ContainsKey(glyph))
            {
                _usedGlyphs[glyph] = replacement != '\0' ? replacement.ToString() : text.Substring(start, i - start);
            }
        }

        return builder.Append('>').ToString();
    } // !Encode()


    /// <summary>
    /// The font dictionary with the subset font program; call it after all pages are drawn.
    /// </summary>
    internal PdfDictionary CreateFontDictionary()
    {
        var name = _SubsetTag() + "+" + _font.PostScriptName;
        var scale = 1000.0 / _font.UnitsPerEm;
        int Scaled(double value) => (int)Math.Round(value * scale);

        var fontFile = _font.Subset(_usedGlyphs.Keys);
        var descriptor = new PdfDictionary
        {
            ["Type"] = new PdfName("FontDescriptor"),
            ["FontName"] = new PdfName(name),
            ["Flags"] = new PdfInteger(32 + (_font.ItalicAngle != 0 ? 64 : 0)),
            ["FontBBox"] = new PdfArray(_font.BoundingBox.Select(v => (PdfObject)new PdfInteger(Scaled(v)))),
            ["ItalicAngle"] = new PdfReal(_font.ItalicAngle),
            ["Ascent"] = new PdfInteger(Scaled(_font.Ascender)),
            ["Descent"] = new PdfInteger(Scaled(_font.Descender)),
            ["CapHeight"] = new PdfInteger(Scaled(_font.CapHeight)),
            ["StemV"] = new PdfInteger(_font.WeightClass >= 600 ? 140 : 80),
            ["FontFile2"] = PdfReference.To(new PdfDictionary
            {
                ["Length1"] = new PdfInteger(fontFile.Length),
                ["Filter"] = new PdfName("FlateDecode"),
                StreamData = PdfFilters.Deflate(fontFile)
            })
        };

        // widths of the used glyphs; all other glyphs are never shown
        var widths = new PdfArray();
        foreach (var glyph in _usedGlyphs.Keys)
        {
            widths.Items.Add(new PdfInteger(glyph));
            widths.Items.Add(new PdfArray([new PdfInteger(Scaled(_font.GetAdvance(glyph)))]));
        }

        var cidFont = new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("CIDFontType2"),
            ["BaseFont"] = new PdfName(name),
            ["CIDSystemInfo"] = new PdfDictionary
            {
                ["Registry"] = PdfString.FromAscii("Adobe"),
                ["Ordering"] = PdfString.FromAscii("Identity"),
                ["Supplement"] = new PdfInteger(0)
            },
            ["FontDescriptor"] = PdfReference.To(descriptor),
            ["DW"] = new PdfInteger(Scaled(_font.GetAdvance(0))),
            ["W"] = widths,
            ["CIDToGIDMap"] = new PdfName("Identity")
        };

        return new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("Type0"),
            ["BaseFont"] = new PdfName(name),
            ["Encoding"] = new PdfName("Identity-H"),
            ["DescendantFonts"] = new PdfArray([PdfReference.To(cidFont)]),
            ["ToUnicode"] = PdfReference.To(new PdfDictionary
            {
                ["Filter"] = new PdfName("FlateDecode"),
                StreamData = PdfFilters.Deflate(Encoding.ASCII.GetBytes(_ToUnicodeCMap()))
            })
        };
    } // !CreateFontDictionary()


    private const string _Hex = "0123456789ABCDEF";


    /// <summary>
    /// The next glyph of a text, from position <paramref name="i"/>, which is moved behind its characters. Returns
    /// false for a dropped control character. Characters the font has no glyph for are shown as '?' (PDF/A forbids
    /// references to .notdef); <paramref name="replacement"/> is the character the glyph shows instead of the text's
    /// characters ('\0' if it shows them).
    /// </summary>
    private bool _NextGlyph(string text, ref int i, out int glyph, out char replacement, out int length)
    {
        int codePoint = text[i];
        length = 1;
        if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
        {
            codePoint = char.ConvertToUtf32(text[i], text[i + 1]);
            length = 2;
        }

        i += length;
        replacement = '\0';
        glyph = 0;

        if (codePoint == '\t' || codePoint == 0xA0)
        {
            codePoint = ' ';
            replacement = ' ';
        }
        else if (codePoint < 32 || (codePoint >= 0x7F && codePoint < 0xA0))
        {
            return false;
        }

        glyph = _font.GetGlyphId(codePoint);
        if (glyph == 0)
        {
            glyph = _fallbackGlyph;
            replacement = '?';
        }

        return true;
    } // !_NextGlyph()


    private string _ToUnicodeCMap()
    {
        var builder = new StringBuilder()
            .Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n")
            .Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n")
            .Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n")
            .Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");

        var entries = _usedGlyphs.ToList();
        for (var start = 0; start < entries.Count; start += 100)
        {
            var block = entries.Skip(start).Take(100).ToList();
            builder.Append(block.Count.ToString(CultureInfo.InvariantCulture)).Append(" beginbfchar\n");
            foreach (var entry in block)
            {
                builder.Append('<').Append(entry.Key.ToString("X4", CultureInfo.InvariantCulture)).Append("> <");
                foreach (var b in Encoding.BigEndianUnicode.GetBytes(entry.Value))
                {
                    builder.Append(b.ToString("X2", CultureInfo.InvariantCulture));
                }

                builder.Append(">\n");
            }

            builder.Append("endbfchar\n");
        }

        return builder.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
    } // !_ToUnicodeCMap()


    /// <summary>Six capital letters that identify the subset (ISO 32000-1, 9.6.4), derived from the used glyphs</summary>
    private string _SubsetTag()
    {
        unchecked
        {
            var hash = 17u;
            foreach (var glyph in _usedGlyphs.Keys)
            {
                hash = (hash * 31) + (uint)glyph;
            }

            foreach (var c in ResourceName)
            {
                hash = (hash * 31) + c;
            }

            var tag = new char[6];
            for (var i = 0; i < 6; i++)
            {
                tag[i] = (char)('A' + (hash % 26));
                hash /= 26;
            }

            return new string(tag);
        }
    } // !_SubsetTag()
}
