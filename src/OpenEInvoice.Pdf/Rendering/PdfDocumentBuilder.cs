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

/// <summary>An RGB color with components from 0 to 1</summary>
internal readonly struct PdfColor(double red, double green, double blue)
{
    internal static readonly PdfColor Black = new(0, 0, 0);

    internal double Red { get; } = red;

    internal double Green { get; } = green;

    internal double Blue { get; } = blue;

    internal static PdfColor Gray(double level) => new(level, level, level);
}


/// <summary>Horizontal alignment of a text at its x position</summary>
internal enum PdfTextAlign
{
    Left,
    Right
}


/// <summary>
/// One A4 page. Positions are given in points from the top left corner, text positions are baselines.
/// </summary>
internal sealed class PdfPageBuilder
{
    internal const double Width = 595.276;
    internal const double Height = 841.890;

    private readonly StringBuilder _content = new();

    internal HashSet<PdfFontResource> Fonts { get; } = [];

    internal Dictionary<string, PdfImageResource> Images { get; } = [];

    internal void Text(PdfFontResource font, double size, double x, double baseline, string text, PdfColor color, PdfTextAlign align = PdfTextAlign.Left)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (align == PdfTextAlign.Right)
        {
            x -= font.Measure(text, size);
        }

        Fonts.Add(font);
        _content.Append("BT ");
        _AppendColor(color, "rg");
        _content.Append(" /").Append(font.ResourceName).Append(' ');
        _AppendNumber(size).Append(" Tf ");
        _AppendNumber(x).Append(' ');
        _AppendNumber(Height - baseline).Append(" Td ")
            .Append(font.Encode(text)).Append(" Tj ET\n");
    } // !Text()


    internal void FillRectangle(double x, double top, double width, double height, PdfColor color)
    {
        _AppendColor(color, "rg").Append(' ');
        _AppendNumber(x).Append(' ');
        _AppendNumber(Height - top - height).Append(' ');
        _AppendNumber(width).Append(' ');
        _AppendNumber(height).Append(" re f\n");
    }

    internal void Line(double x1, double y1, double x2, double y2, double lineWidth, PdfColor color)
    {
        _AppendColor(color, "RG").Append(' ');
        _AppendNumber(lineWidth).Append(" w ");
        _AppendNumber(x1).Append(' ');
        _AppendNumber(Height - y1).Append(" m ");
        _AppendNumber(x2).Append(' ');
        _AppendNumber(Height - y2).Append(" l S\n");
    }

    internal void Image(PdfImageResource image, string name, double x, double top, double width, double height)
    {
        Images[name] = image;
        _content.Append("q ");
        _AppendNumber(width).Append(" 0 0 ");
        _AppendNumber(height).Append(' ');
        _AppendNumber(x).Append(' ');
        _AppendNumber(Height - top - height).Append(" cm /").Append(name).Append(" Do Q\n");
    }


    internal PdfDictionary CreatePage(PdfReference parent, Dictionary<PdfFontResource, PdfReference> fontReferences)
    {
        var fonts = new PdfDictionary();
        foreach (var font in Fonts.OrderBy(f => f.ResourceName, StringComparer.Ordinal))
        {
            fonts[font.ResourceName] = fontReferences[font];
        }

        var resources = new PdfDictionary { ["Font"] = fonts };
        if (Images.Count > 0)
        {
            var xObjects = new PdfDictionary();
            foreach (var image in Images)
            {
                xObjects[image.Key] = PdfReference.To(image.Value.XObject);
            }

            resources["XObject"] = xObjects;
        }

        return new PdfDictionary
        {
            ["Type"] = new PdfName("Page"),
            ["Parent"] = parent,
            ["MediaBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfReal(Width), new PdfReal(Height)]),
            ["Resources"] = resources,
            ["Contents"] = PdfReference.To(new PdfDictionary
            {
                ["Filter"] = new PdfName("FlateDecode"),
                StreamData = PdfFilters.Deflate(Encoding.ASCII.GetBytes(_content.ToString()))
            })
        };
    } // !CreatePage()


    private StringBuilder _AppendColor(PdfColor color, string operatorName)
    {
        _AppendNumber(color.Red).Append(' ');
        _AppendNumber(color.Green).Append(' ');
        return _AppendNumber(color.Blue).Append(' ').Append(operatorName);
    }


    /// <summary>
    /// Appends the number like <see cref="_Number"/>, without a string per number: a page has thousands of them.
    /// </summary>
    private StringBuilder _AppendNumber(double value)
    {
        var rounded = Math.Round(value, 3);
        if (double.IsNaN(rounded) || Math.Abs(rounded) >= 1e9)
        {
            return _content.Append(_Number(value));
        }

        // rounded has at most three decimals: in thousandths it is an integer
        var thousandths = (long)Math.Round(rounded * 1000);
        if (thousandths < 0)
        {
            _content.Append('-');
            thousandths = -thousandths;
        }

        _content.Append(thousandths / 1000);
        var fraction = (int)(thousandths % 1000);
        if (fraction != 0)
        {
            _content.Append('.').Append((char)('0' + fraction / 100));
            if (fraction % 100 != 0)
            {
                _content.Append((char)('0' + fraction / 10 % 10));
                if (fraction % 10 != 0)
                {
                    _content.Append((char)('0' + fraction % 10));
                }
            }
        }

        return _content;
    } // !_AppendNumber()


    private static string _Number(double value)
    {
        var text = Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    }
}


/// <summary>
/// Pages of a document written top to bottom: keeps the current page and the vertical position, starts new pages
/// when content does not fit and writes the finished document.
/// </summary>
internal sealed class PdfDocumentBuilder
{
    private readonly List<PdfPageBuilder> _pages = [];
    private readonly double _top;
    private readonly double _bottom;

    /// <summary>Called after a new page was started, e.g. to repeat a table header</summary>
    internal Action OnNewPage { get; set; }

    internal PdfFontResource Regular { get; }

    internal PdfFontResource Bold { get; }

    internal PdfPageBuilder Page => _pages[_pages.Count - 1];

    internal IReadOnlyList<PdfPageBuilder> Pages => _pages;

    /// <summary>Current vertical position in points from the top of the page</summary>
    internal double Y { get; set; }

    internal double Bottom => _bottom;

    /// <param name="regular">Regular font</param>
    /// <param name="bold">Bold font</param>
    /// <param name="top">Where content starts on the following pages</param>
    /// <param name="bottom">Where content ends on every page (start of the footer)</param>
    internal PdfDocumentBuilder(PdfFontResource regular, PdfFontResource bold, double top, double bottom)
    {
        Regular = regular;
        Bold = bold;
        _top = top;
        _bottom = bottom;
        _pages.Add(new PdfPageBuilder());
        Y = top;
    }

    internal void NewPage()
    {
        _pages.Add(new PdfPageBuilder());
        Y = _top;
        OnNewPage?.Invoke();
    }

    /// <summary>Starts a new page if the given height does not fit below the current position</summary>
    internal bool EnsureSpace(double height)
    {
        if (Y + height <= _bottom || Y <= _top)
        {
            return false;
        }

        NewPage();
        return true;
    }


    /// <summary>Splits a text into lines that fit the width; line breaks in the text are kept</summary>
    internal static List<string> Wrap(PdfFontResource font, double size, string text, double width)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return lines;
        }

        foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = string.Empty;
            // runs of spaces would indent the wrapped lines
            foreach (var word in paragraph.Split([' '], StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.Measure(candidate, size) <= width)
                {
                    line = candidate;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                // words longer than the width are broken between characters
                line = word;
                while (line.Length > 1 && font.Measure(line, size) > width)
                {
                    var fit = line.Length - 1;
                    while (fit > 1 && font.Measure(line.Substring(0, fit), size) > width)
                    {
                        fit--;
                    }

                    lines.Add(line.Substring(0, fit));
                    line = line.Substring(fit);
                }
            }

            lines.Add(line.TrimEnd());
        }

        // trailing empty lines carry no content
        while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    } // !Wrap()


    /// <summary>Writes the pages as PDF document</summary>
    internal byte[] Write(PdfDictionary info, byte[] fileId)
    {
        var fontReferences = _pages.SelectMany(p => p.Fonts).Distinct()
            .ToDictionary(f => f, f => PdfReference.To(f.CreateFontDictionary()));

        var pageTree = new PdfDictionary { ["Type"] = new PdfName("Pages") };
        var pageTreeReference = PdfReference.To(pageTree);
        var kids = new PdfArray(_pages.Select(p => (PdfObject)PdfReference.To(p.CreatePage(pageTreeReference, fontReferences))));
        pageTree["Kids"] = kids;
        pageTree["Count"] = new PdfInteger(_pages.Count);

        var catalog = new PdfDictionary
        {
            ["Type"] = new PdfName("Catalog"),
            ["Pages"] = pageTreeReference
        };

        return PdfWriter.Write(catalog, info, fileId);
    } // !Write()
}
