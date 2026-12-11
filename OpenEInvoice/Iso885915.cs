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


using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenEInvoice;

/// <summary>
/// Minimal ISO-8859-15 (Latin-9) codec for XML documents, so no code page provider is needed.
/// ISO-8859-15 equals ISO-8859-1 except for eight positions.
/// </summary>
internal static class Iso885915
{
    private static readonly char[] _Differences = ['\u20AC', '\u0160', '\u0161', '\u017D', '\u017E', '\u0152', '\u0153', '\u0178'];
    private static readonly byte[] _DifferenceBytes = [0xA4, 0xA6, 0xA8, 0xB4, 0xB8, 0xBC, 0xBD, 0xBE];


    /// <summary>
    /// Encodes serialized XML; characters outside ISO-8859-15 are written as character references.
    /// The XML must not contain such characters in names, comments or processing instructions.
    /// </summary>
    internal static byte[] EncodeXml(string xml)
    {
        using var ms = new MemoryStream(xml.Length + 64);
        var i = 0;
        while (i < xml.Length)
        {
            var c = xml[i++];
            var index = System.Array.IndexOf(_Differences, c);
            if (index >= 0)
            {
                ms.WriteByte(_DifferenceBytes[index]);
            }
            else if ((c < 0x100) && (System.Array.IndexOf(_DifferenceBytes, (byte)c) < 0))
            {
                ms.WriteByte((byte)c);
            }
            else
            {
                var codePoint = char.IsHighSurrogate(c) && (i < xml.Length) && char.IsLowSurrogate(xml[i])
                    ? char.ConvertToUtf32(c, xml[i++])
                    : c;
                var reference = Encoding.ASCII.GetBytes("&#x" + codePoint.ToString("X", System.Globalization.CultureInfo.InvariantCulture) + ";");
                ms.Write(reference, 0, reference.Length);
            }
        }
        return ms.ToArray();
    } // !EncodeXml()


    /// <summary>
    /// Decodes an XML document as text: ISO-8859-15 or ISO-8859-1 if declared so, UTF-8 otherwise.
    /// The XML declaration is removed, so the text can be loaded with XmlDocument.LoadXml().
    /// </summary>
    internal static string DecodeXml(byte[] data)
    {
        string text;
        var head = Encoding.ASCII.GetString(data, 0, System.Math.Min(data.Length, 200));
        var declared = Regex.Match(head, "^\\s*<\\?xml[^>]*encoding\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase, System.TimeSpan.FromSeconds(1));
        var encoding = declared.Success ? declared.Groups[1].Value.ToUpperInvariant() : "UTF-8";
        if ((encoding == "ISO-8859-15") || (encoding == "LATIN-9") || (encoding == "ISO-8859-1") || (encoding == "LATIN1") || (encoding == "LATIN-1"))
        {
            var latin9 = encoding.EndsWith("15") || (encoding == "LATIN-9");
            var chars = new char[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                var index = latin9 ? System.Array.IndexOf(_DifferenceBytes, data[i]) : -1;
                chars[i] = index >= 0 ? _Differences[index] : (char)data[i];
            }
            text = new string(chars);
        }
        else
        {
            var bom = (data.Length >= 3) && (data[0] == 0xEF) && (data[1] == 0xBB) && (data[2] == 0xBF) ? 3 : 0;
            text = Encoding.UTF8.GetString(data, bom, data.Length - bom);
        }
        return Regex.Replace(text, "^\\s*<\\?xml[^>]*\\?>", string.Empty, RegexOptions.None, System.TimeSpan.FromSeconds(1));
    } // !DecodeXml()
} // !Iso885915
