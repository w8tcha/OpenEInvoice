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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

internal abstract class IInvoiceDescriptorReader
{
    protected Dictionary<string, string> _Namespaces = [];
    public abstract InvoiceDescriptor Load(Stream stream);
    public abstract bool IsReadableByThisReaderVersion(Stream stream);


    public InvoiceDescriptor Load(string filename)
    {
        if (!File.Exists(filename))
        {
            throw new FileNotFoundException($"Could not find invoice file '{filename}'.", filename);
        }

        // dispose the stream even if reading fails, otherwise the file stays locked
        using var fs = new FileStream(filename, FileMode.Open, FileAccess.Read);
        return Load(fs);
    } // !Load()


    public bool IsReadableByThisReaderVersion(string filename)
    {
        if (!File.Exists(filename))
        {
            throw new FileNotFoundException($"Could not find invoice file '{filename}'.", filename);
        }

        using var fs = new FileStream(filename, FileMode.Open, FileAccess.Read);
        return IsReadableByThisReaderVersion(fs);
    } // !IsReadableByThisReaderVersion()


    protected XmlNamespaceManager _CreateFixedNamespaceManager(XmlDocument doc)
    {
        var nsmgr = new XmlNamespaceManager(doc.NameTable);

        foreach (var ns in _Namespaces)
        {
            nsmgr.AddNamespace(ns.Key, ns.Value);
        }

        return nsmgr;
    }



    protected static bool _IsReadableByThisReaderVersion(Stream stream, IList<string> validURIs)
    {
        // the identifier may be surrounded by any white space, including line breaks and tabs
        return ReaderProbe.ContainsAnyIgnoringWhiteSpace(ReaderProbe.Text(stream), validURIs.Select(uri => ">" + uri + "<").ToList());
    } // !_IsReadableByThisReaderVersion()


    /// <summary>
    /// The text of the stream from its current position, decoded as UTF-8 (or as its byte order mark says), for the
    /// format detection. The stream position is not changed.
    /// </summary>
    protected static string _ReadProbeText(Stream stream) => ReaderProbe.Text(stream);
}


/// <summary>
/// Shares the decoded text of an invoice between the format detections of all readers while
/// <see cref="InvoiceDescriptor.Load(Stream)"/> looks for the reader of a stream: without it, each of the many readers
/// would read and decode the whole stream again. Outside such a scope, or for another stream or position, every call
/// reads the stream itself.
/// </summary>
internal sealed class ReaderProbe : IDisposable
{
    [ThreadStatic]
    private static ReaderProbe _current;

    private readonly Stream _stream;
    private readonly long _position;
    private readonly ReaderProbe _previous;
    private string _text;

    private ReaderProbe(Stream stream)
    {
        _stream = stream;
        _position = stream.Position;
        _previous = _current;
    }

    /// <summary>
    /// Starts sharing the text of <paramref name="stream"/> (from its current position) on this thread, until the
    /// returned scope is disposed.
    /// </summary>
    internal static ReaderProbe Begin(Stream stream)
    {
        var probe = new ReaderProbe(stream);
        _current = probe;
        return probe;
    }

    public void Dispose() => _End(this);

    private static void _End(ReaderProbe probe)
    {
        if (ReferenceEquals(_current, probe))
        {
            _current = probe._previous;
        }
    }

    /// <summary>The decoded text of the stream from its current position.</summary>
    internal static string Text(Stream stream)
    {
        var probe = _For(stream);
        return probe == null ? _Read(stream) : (probe._text ??= _Read(stream));
    }

    /// <summary>
    /// Whether the text contains one of the needles when all white space is removed from the text, ignoring case
    /// (ordinal), like <c>IndexOf(needle, StringComparison.OrdinalIgnoreCase)</c> on the text without white space,
    /// but without copying the text: invoices with attachments may have megabytes of Base64.
    /// </summary>
    internal static bool ContainsAnyIgnoringWhiteSpace(string text, IList<string> needles) => _ContainsAny(text, needles, lowerCase: false);


    /// <summary>
    /// Whether the text contains one of the needles when all blanks (U+0020) are removed from the text and it is in
    /// lower case (current culture), like <c>Replace(" ", "").ToLower().Contains(needle)</c>, but without copying
    /// the text. The needles must be in lower case (current culture) already.
    /// </summary>
    internal static bool ContainsAnyIgnoringSpacesLower(string text, IList<string> lowerCaseNeedles) => _ContainsAny(text, lowerCaseNeedles, lowerCase: true);


    private static bool _ContainsAny(string text, IList<string> needles, bool lowerCase)
    {
        if (needles.Any(n => n.Length == 0))
        {
            return true;
        }

        // jump between the first characters of the needles; for letters every position is a candidate,
        // since several characters may compare equal to them
        var firsts = needles.Select(n => n[0]).Distinct().ToArray();
        var everyPosition = firsts.Any(c => char.IsLetter(c) || _IsSkipped(c, lowerCase));

        var position = everyPosition ? 0 : text.IndexOfAny(firsts);
        while (position >= 0 && position < text.Length)
        {
            if (!_IsSkipped(text[position], lowerCase))
            {
                foreach (var needle in needles)
                {
                    if (_MatchesAt(text, position, needle, lowerCase))
                    {
                        return true;
                    }
                }
            }

            position = everyPosition ? position + 1 : text.IndexOfAny(firsts, position + 1);
        }

        return false;
    }


    private static bool _MatchesAt(string text, int position, string needle, bool lowerCase)
    {
        var k = 0;
        var j = position;
        while (k < needle.Length)
        {
            if (j >= text.Length)
            {
                return false;
            }

            var c = text[j++];
            if (_IsSkipped(c, lowerCase))
            {
                continue;
            }

            var equal = lowerCase
                ? char.ToLower(c, CultureInfo.CurrentCulture) == needle[k]
                : char.ToUpperInvariant(c) == char.ToUpperInvariant(needle[k]);
            if (!equal)
            {
                return false;
            }

            k++;
        }

        return true;
    }


    private static bool _IsSkipped(char c, bool lowerCase) => lowerCase ? c == ' ' : char.IsWhiteSpace(c);


    private static ReaderProbe _For(Stream stream)
    {
        var probe = _current;
        return probe != null && ReferenceEquals(probe._stream, stream) && stream.CanSeek && stream.Position == probe._position ? probe : null;
    }

    private static string _Read(Stream stream)
    {
        // detect from the current position, which is also where Load() starts reading
        var oldStreamPosition = stream.Position;
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true);
            return reader.ReadToEnd();
        }
        finally
        {
            stream.Position = oldStreamPosition;
        }
    }

}
