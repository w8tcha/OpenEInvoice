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
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes a JSON document through the JSON writer of the framework, so that no further library is needed
/// </summary>
internal sealed class JsonOutput : IDisposable
{
    private readonly XmlDictionaryWriter _Writer;

    /// <summary>
    /// Replace double quotes in strings by single quotes, for schemas that forbid them
    /// </summary>
    public bool ReplaceQuotes { get; set; }


    public JsonOutput(Stream stream)
    {
        _Writer = JsonReaderWriterFactory.CreateJsonWriter(stream, new UTF8Encoding(false), false, true, "  ");
        _Writer.WriteStartElement("root");
        _Writer.WriteAttributeString("type", "object");
    } // !JsonOutput()


    /// <summary>
    /// Starts an object property
    /// </summary>
    public void StartObject(string name) => _Start(name, "object");


    /// <summary>
    /// Starts an array property
    /// </summary>
    public void StartArray(string name) => _Start(name, "array");


    /// <summary>
    /// Starts an object in an array
    /// </summary>
    public void StartItem() => _Start("item", "object");


    /// <summary>
    /// Ends the current object or array
    /// </summary>
    public void End() => _Writer.WriteEndElement();


    /// <summary>
    /// Writes a string property, nothing for an empty value
    /// </summary>
    public void String(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _Writer.WriteElementString(name, ReplaceQuotes ? value.Trim().Replace("\"", "'") : value.Trim());
        }
    } // !String()


    /// <summary>
    /// Writes a null property
    /// </summary>
    public void Null(string name)
    {
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", "null");
        _Writer.WriteEndElement();
    } // !Null()


    /// <summary>
    /// Writes a string property, null for an empty value
    /// </summary>
    public void StringOrNull(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Null(name);
        }
        else
        {
            String(name, value);
        }
    } // !StringOrNull()


    /// <summary>
    /// Writes a string value in an array
    /// </summary>
    public void StringItem(string value) => _Writer.WriteElementString("item", value);


    /// <summary>
    /// Writes a number property rounded to at most the given decimals, nothing for no value
    /// </summary>
    public void Number(string name, decimal? value, int decimals)
    {
        if (!value.HasValue)
        {
            return;
        }
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", "number");
        _Writer.WriteString(Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero).ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), CultureInfo.InvariantCulture));
        _Writer.WriteEndElement();
    } // !Number()


    public void Dispose()
    {
        _Writer.WriteEndElement(); // !root
        _Writer.Flush();
        _Writer.Dispose();
    } // !Dispose()


    private void _Start(string name, string type)
    {
        _Writer.WriteStartElement(name);
        _Writer.WriteAttributeString("type", type);
    } // !_Start()


    /// <summary>
    /// Reads a JSON document as XML: properties are elements, array entries are elements named item
    /// </summary>
    internal static XmlDocument Read(Stream stream)
    {
        var doc = new XmlDocument();
        using var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max);
        doc.Load(reader);
        return doc;
    } // !Read()
} // !JsonOutput
