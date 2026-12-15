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
using System.Runtime.CompilerServices;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// A PDF object (ISO 32000-1, 7.3). Dictionary keys and names are stored without the leading slash.
/// </summary>
internal abstract class PdfObject
{
    /// <summary>The object itself, or the object a reference points to (null for a missing object)</summary>
    internal PdfObject Resolve()
    {
        var current = this;
        // "1 0 obj 2 0 R endobj" is legal, so references may be chained; the limit breaks cycles
        for (var i = 0; i < 32 && current is PdfReference reference; i++)
        {
            current = reference.Target;
        }

        return current is PdfReference or PdfNull ? null : current;
    } // !Resolve()
}


internal sealed class PdfNull : PdfObject
{
    internal static readonly PdfNull Instance = new();

    private PdfNull()
    {
    }
}


internal sealed class PdfBoolean : PdfObject
{
    internal static readonly PdfBoolean True = new(true);
    internal static readonly PdfBoolean False = new(false);

    internal bool Value { get; }

    private PdfBoolean(bool value)
    {
        Value = value;
    }

    internal static PdfBoolean Of(bool value) => value ? True : False;
}


internal sealed class PdfInteger : PdfObject
{
    internal long Value { get; }

    internal PdfInteger(long value)
    {
        Value = value;
    }
}


internal sealed class PdfReal : PdfObject
{
    internal double Value { get; }

    /// <summary>The number as written in the file, kept so that it is written back unchanged</summary>
    internal string Text { get; }

    internal PdfReal(double value, string text = null)
    {
        Value = value;
        Text = text ?? _Format(value);
    }

    private static string _Format(double value)
    {
        // PDF does not allow exponents
        var text = value.ToString("0.##########", CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    } // !_Format()
}


internal sealed class PdfString : PdfObject
{
    internal byte[] Value { get; set; }

    /// <summary>True if the string was written as hexadecimal string in the file</summary>
    internal bool IsHex { get; }

    internal PdfString(byte[] value, bool isHex = false)
    {
        Value = value ?? [];
        IsHex = isHex;
    }

    /// <summary>A text string (ISO 32000-1, 7.9.2.2): PDFDocEncoding, UTF-16BE or UTF-8</summary>
    internal string Text => PdfText.Decode(Value);

    internal static PdfString FromText(string text) => new(PdfText.Encode(text));

    /// <summary>A byte string written as it is, e.g. a file name or a date</summary>
    internal static PdfString FromAscii(string text) => new(PdfText.Latin1Bytes(text));
}


internal sealed class PdfName : PdfObject
{
    /// <summary>The name without slash and with #xx escapes resolved</summary>
    internal string Value { get; }

    internal PdfName(string value)
    {
        Value = value ?? string.Empty;
    }
}


internal sealed class PdfArray : PdfObject
{
    internal List<PdfObject> Items { get; } = [];

    internal PdfArray()
    {
    }

    internal PdfArray(IEnumerable<PdfObject> items)
    {
        Items.AddRange(items);
    }

    internal int Count => Items.Count;

    internal void Add(PdfObject item) => Items.Add(item ?? PdfNull.Instance);

    /// <summary>The item at the index, references resolved; null if missing</summary>
    internal PdfObject Get(int index) => index >= 0 && index < Items.Count ? Items[index]?.Resolve() : null;
}


/// <summary>
/// A dictionary, and a stream if <see cref="StreamData"/> is set. The keys keep their order.
/// </summary>
internal sealed class PdfDictionary : PdfObject
{
    private readonly List<string> _keys = [];
    private readonly Dictionary<string, PdfObject> _values = new(StringComparer.Ordinal);

    /// <summary>The stream data as stored in the file (still encoded with the stream's filters, already decrypted); null for a plain dictionary</summary>
    internal byte[] StreamData { get; set; }

    internal bool IsStream => StreamData != null;

    internal IReadOnlyList<string> Keys => _keys;

    /// <summary>The value as stored, references not resolved; null if the key is missing. Setting null removes the key.</summary>
    internal PdfObject this[string key]
    {
        get => _values.TryGetValue(key, out var value) ? value : null;
        set
        {
            if (value == null)
            {
                Remove(key);
                return;
            }

            if (!_values.ContainsKey(key))
            {
                _keys.Add(key);
            }

            _values[key] = value;
        }
    }

    internal bool ContainsKey(string key) => _values.ContainsKey(key);

    internal void Remove(string key)
    {
        if (_values.Remove(key))
        {
            _keys.Remove(key);
        }
    } // !Remove()

    /// <summary>The value with references resolved; null if missing or null</summary>
    internal PdfObject Get(string key) => this[key]?.Resolve();

    internal PdfDictionary GetDictionary(string key) => Get(key) as PdfDictionary;

    internal PdfArray GetArray(string key) => Get(key) as PdfArray;

    /// <summary>The name value without slash, or null</summary>
    internal string GetName(string key) => (Get(key) as PdfName)?.Value;

    internal long? GetInteger(string key) => Get(key) switch
    {
        PdfInteger i => i.Value,
        PdfReal r => (long)r.Value,
        _ => null
    };

    /// <summary>The value of a text string, or null</summary>
    internal string GetText(string key) => (Get(key) as PdfString)?.Text;

    /// <summary>The decoded stream data (filters applied)</summary>
    internal byte[] DecodeStream() => PdfFilters.Decode(this);
}


/// <summary>
/// An indirect reference. It points either into a parsed file (resolved on demand) or to an object created in memory.
/// </summary>
internal sealed class PdfReference : PdfObject
{
    private readonly PdfFile _file;
    private PdfObject _target;
    private bool _loaded;

    internal int Number { get; }
    internal int Generation { get; }

    /// <summary>True if the reference points into a parsed file, false for an object created in memory</summary>
    internal bool IsInFile => _file != null;

    internal PdfReference(PdfFile file, int number, int generation)
    {
        _file = file;
        Number = number;
        Generation = generation;
    }

    private PdfReference(PdfObject target)
    {
        _target = target;
        _loaded = true;
    }

    /// <summary>A reference to an object created in memory; the writer gives it an object number</summary>
    internal static PdfReference To(PdfObject target) => new(target ?? throw new ArgumentNullException(nameof(target)));

    /// <summary>The referenced object, PdfNull if it does not exist</summary>
    internal PdfObject Target
    {
        get
        {
            if (!_loaded)
            {
                _target = _file?.GetObject(Number) ?? PdfNull.Instance;
                _loaded = true;
            }

            return _target;
        }
    }
}


/// <summary>Compares objects by identity, also on frameworks without ReferenceEqualityComparer</summary>
internal sealed class PdfIdentityComparer : IEqualityComparer<PdfObject>
{
    internal static readonly PdfIdentityComparer Instance = new();

    public bool Equals(PdfObject x, PdfObject y) => ReferenceEquals(x, y);

    public int GetHashCode(PdfObject obj) => RuntimeHelpers.GetHashCode(obj);
}


#pragma warning disable S3871 // the engine is internal, its exceptions never leave OpenEInvoice.Pdf and OpenEInvoice.Validator
/// <summary>The file is not a PDF or is damaged beyond repair</summary>
internal sealed class PdfFormatException : Exception
{
    internal PdfFormatException(string message) : base(message)
    {
    }

    internal PdfFormatException(string message, Exception innerException) : base(message, innerException)
    {
    }
}


/// <summary>The PDF is encrypted and the password is missing or wrong</summary>
internal sealed class PdfPasswordException : Exception
{
    internal PdfPasswordException(string message) : base(message)
    {
    }
}
#pragma warning restore S3871
