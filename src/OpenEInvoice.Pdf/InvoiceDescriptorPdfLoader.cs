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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf;

internal static class InvoiceDescriptorPdfLoader
{
    private static readonly string[] _PotentialFilenames = ["zugferd.xml", "zugferd-invoice.xml", "factur-x.xml", "xrechnung.xml"];


    internal static Task<InvoiceDescriptor> LoadAsync(Stream pdfStream)
    {
        var result = _Load(pdfStream);
        return Task.FromResult(result);
    } // !LoadAsync()


    internal static Task<InvoiceDescriptor> LoadAsync(string pdfPath)
    {
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("File not found", pdfPath);
        }

        using var pdfStream = File.OpenRead(pdfPath);
        var result = _Load(pdfStream);
        return Task.FromResult(result);
    } // !LoadAsync()


    private static InvoiceDescriptor _Load(Stream pdfStream)
    {
        var document = PdfFile.Open(pdfStream);
        if (document.Catalog["AF"] == null)
        {
            throw new InvalidDataException("Could not find PDF Element AF containing the invoice");
        }

        var bytes = _ReadXmlBytes(document, removeByteOrderMark: false);
        if (bytes == null)
        {
            return null;
        }

        // the reader skips a byte order mark itself: no copy of the invoice without it
        var bom = _HasByteOrderMark(bytes) ? 3 : 0;
        var ms = new MemoryStream(bytes, bom, bytes.Length - bom, writable: false);
        return InvoiceDescriptor.Load(ms);
    } // !_Load()


    // null means "no embedded invoice", which differs from an empty file
#pragma warning disable S1168
    internal static byte[] ExtractXml(Stream pdfStream)
    {
        var document = PdfFile.Open(pdfStream);
        if (document.Catalog["AF"] == null)
        {
            return null;
        }

        return _ReadXmlBytes(document, removeByteOrderMark: true);
    } // !ExtractXml()


    private static byte[] _ReadXmlBytes(PdfFile document, bool removeByteOrderMark)
    {
        var stream = _GetEmbeddedXmlStream(document);
        if (stream == null)
        {
            return null;
        }
#pragma warning restore S1168

        var bytes = stream.DecodeStream();

        // remove a UTF-8 byte order mark
        if (removeByteOrderMark && _HasByteOrderMark(bytes))
        {
            var trimmed = new byte[bytes.Length - 3];
            Buffer.BlockCopy(bytes, 3, trimmed, 0, trimmed.Length);
            bytes = trimmed;
        }

        return bytes;
    } // !_ReadXmlBytes()


    private static bool _HasByteOrderMark(byte[] bytes) =>
        bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;


    /// <summary>
    /// The embedded file stream of the first associated file (/AF) whose name is one of the invoice file names
    /// </summary>
    private static PdfDictionary _GetEmbeddedXmlStream(PdfFile document)
    {
        if (document.Catalog.Get("AF") is not PdfArray associatedFiles)
        {
            return null;
        }

        for (var i = 0; i < associatedFiles.Count; i++)
        {
            // file specifications are usually referenced, but may also be stored directly in the array
            if (associatedFiles.Get(i) is not PdfDictionary fileSpecification || fileSpecification.GetDictionary("EF") is not { } embeddedFiles)
            {
                continue;
            }

            var filename = fileSpecification.GetText("F");
            if (string.IsNullOrWhiteSpace(filename) || !_PotentialFilenames.Any(name => name.Equals(filename, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if ((embeddedFiles.GetDictionary("F") ?? embeddedFiles.GetDictionary("UF")) is { IsStream: true } stream)
            {
                return stream;
            }
        }

        return null;
    } // !_GetEmbeddedXmlStream()
}
