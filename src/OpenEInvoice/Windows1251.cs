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




using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenEInvoice;

/// <summary>
/// The code page windows-1251 (Cyrillic) for XML text, which is not available on every target framework.
/// Characters that it cannot encode are written as character references, so the text must be XML.
/// </summary>
internal static class Windows1251
{
    /// <summary>
    /// The characters of the bytes 0x80 to 0xBF; 0x98 is not assigned. 0xC0 to 0xFF are U+0410 to U+044F.
    /// </summary>
    private const string _High = "\u0402\u0403\u201A\u0453\u201E\u2026\u2020\u2021\u20AC\u2030\u0409\u2039\u040A\u040C\u040B\u040F"
        + "\u0452\u2018\u2019\u201C\u201D\u2022\u2013\u2014\uFFFD\u2122\u0459\u203A\u045A\u045C\u045B\u045F"
        + "\u00A0\u040E\u045E\u0408\u00A4\u0490\u00A6\u00A7\u0401\u00A9\u0404\u00AB\u00AC\u00AD\u00AE\u0407"
        + "\u00B0\u00B1\u0406\u0456\u0491\u00B5\u00B6\u00B7\u0451\u2116\u0454\u00BB\u0458\u0405\u0455\u0457";

    private static readonly Dictionary<char, byte> _Bytes = _CreateBytes();


    private static Dictionary<char, byte> _CreateBytes()
    {
        var bytes = new Dictionary<char, byte>();
        for (var i = 0; i < _High.Length; i++)
        {
            if (_High[i] != '\uFFFD')
            {
                bytes[_High[i]] = (byte)(0x80 + i);
            }
        }
        for (var i = 0; i < 64; i++)
        {
            bytes[(char)(0x410 + i)] = (byte)(0xC0 + i);
        }
        return bytes;
    } // !_CreateBytes()


    internal static byte[] Encode(string xml)
    {
        var bytes = new List<byte>(xml.Length);
        var i = 0;
        while (i < xml.Length)
        {
            var c = xml[i++];
            if (c < 0x80)
            {
                bytes.Add((byte)c);
            }
            else if (_Bytes.TryGetValue(c, out var b))
            {
                bytes.Add(b);
            }
            else
            {
                var code = char.IsHighSurrogate(c) && (i < xml.Length) ? char.ConvertToUtf32(c, xml[i++]) : c;
                bytes.AddRange(Encoding.ASCII.GetBytes("&#" + code.ToString(CultureInfo.InvariantCulture) + ";"));
            }
        }
        return bytes.ToArray();
    } // !Encode()


    internal static string Decode(byte[] bytes)
    {
        var text = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            text.Append(b switch
            {
                < 0x80 => (char)b,
                < 0xC0 => _High[b - 0x80],
                _ => (char)(0x410 + b - 0xC0)
            });
        }
        return text.ToString();
    } // !Decode()
} // !Windows1251
