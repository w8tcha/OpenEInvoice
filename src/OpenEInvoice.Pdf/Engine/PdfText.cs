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
using System.Text;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Text strings (ISO 32000-1, 7.9.2.2): PDFDocEncoding or UTF-16BE with byte order mark, UTF-8 with byte order mark from PDF 2.0 on
/// </summary>
internal static class PdfText
{
    /// <summary>PDFDocEncoding where it differs from Latin-1: 0x18-0x1F and 0x80-0xA0 (ISO 32000-1, Annex D.2); 0 = undefined</summary>
    private static readonly char[] _PdfDocDiffs = _BuildPdfDocTable();

    internal static string Decode(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0)
        {
            return string.Empty;
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, (bytes.Length - 2) & ~1);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        var chars = new char[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            var mapped = _PdfDocDiffs[bytes[i]];
            chars[i] = mapped != '\0' ? mapped : (char)bytes[i];
        }

        return new string(chars);
    } // !Decode()


    /// <summary>ASCII text is written as it is, anything else as UTF-16BE with byte order mark</summary>
    internal static byte[] Encode(string text)
    {
        text ??= string.Empty;
        foreach (var c in text)
        {
            if (c > 0x7E || (c < 0x20 && c != '\n' && c != '\r' && c != '\t'))
            {
                var utf16 = Encoding.BigEndianUnicode.GetBytes(text);
                var result = new byte[utf16.Length + 2];
                result[0] = 0xFE;
                result[1] = 0xFF;
                System.Array.Copy(utf16, 0, result, 2, utf16.Length);
                return result;
            }
        }

        return Latin1Bytes(text);
    } // !Encode()


    /// <summary>Latin-1 (Encoding.Latin1 does not exist on .NET Standard 2.0); characters above 0xFF become '?'</summary>
    internal static byte[] Latin1Bytes(string text)
    {
        var bytes = new byte[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            bytes[i] = text[i] <= 0xFF ? (byte)text[i] : (byte)'?';
        }

        return bytes;
    } // !Latin1Bytes()


    internal static string Latin1String(byte[] bytes, int offset, int count)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++)
        {
            chars[i] = (char)bytes[offset + i];
        }

        return new string(chars);
    } // !Latin1String()


    private static char[] _BuildPdfDocTable()
    {
        var table = new char[256];
        // 0x18-0x1F
        "˘ˇˆ˙˝˛˚˜".CopyTo(0, table, 0x18, 8);
        // 0x80-0xA0
        "•†‡…—–ƒ⁄‹›−‰„“”‘’‚™ﬁﬂŁŒŠŸŽıłœšž�€"
            .CopyTo(0, table, 0x80, 33);
        return table;
    } // !_BuildPdfDocTable()
}
