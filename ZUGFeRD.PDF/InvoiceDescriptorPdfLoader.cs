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
using System.Threading;
using System.Threading.Tasks;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using static PdfSharp.Pdf.PdfDictionary;

namespace s2industries.ZUGFeRD.PDF
{
    internal class InvoiceDescriptorPdfLoader
    {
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
            using var pdfDocument = PdfReader.Open(pdfStream, PdfDocumentOpenMode.Import);
            return _LoadXml(pdfDocument);
        } // !_Load()


        private static InvoiceDescriptor _LoadXml(PdfDocument document)
        {
            var stream = _GetEmbeddedXmlStream(document);
            if (stream == null)
            {
                return null;
            }

            byte[] bytes;
            // TryUnfilter() is marked obsolete in favor of TryUncompress(), but TryUncompress()
            // cannot decode some embedded invoices (see LoadTests.BasicLoadFileWithNonLowerXMLName)
#pragma warning disable CS0618
            if (stream.TryUnfilter())
#pragma warning restore CS0618
            {
                bytes = stream.Value;
            }
            else
            {
                var flate = new PdfSharp.Pdf.Filters.FlateDecode();
                bytes = flate.Decode(stream.Value, new PdfSharp.Pdf.Filters.FilterParms(null));
            }

            // UTF-8 BOM sauber entfernen
            if (bytes.Length >= 3 &&
                bytes[0] == 0xEF &&
                bytes[1] == 0xBB &&
                bytes[2] == 0xBF)
            {
                var trimmed = new byte[bytes.Length - 3];
                Buffer.BlockCopy(bytes, 3, trimmed, 0, trimmed.Length);
                bytes = trimmed;
            }

            var ms = new MemoryStream(bytes, writable: false);
            return InvoiceDescriptor.Load(ms);
        } // !_LoadXml()


        private static PdfStream _GetEmbeddedXmlStream(PdfDocument document, string xmlFileName = null)
        {
            var potentialFilenames = new List<string>() { "zugferd.xml", "zugferd-invoice.xml", "factur-x.xml", "xrechnung.xml" };
            if (!string.IsNullOrWhiteSpace(xmlFileName))
            {
                potentialFilenames.Add(xmlFileName);
                potentialFilenames = [.. potentialFilenames.Distinct()];
            }

            if (!document.Internals.Catalog.Elements.ContainsKey("/AF"))
            {
                throw new Exception($"Could not find PDF Element AF containing {xmlFileName}");
            }

            var element = document.Internals.Catalog.Elements["/AF"];

            if (element is PdfReference)
            {
                var objectReferece = element as PdfReference;
                element = objectReferece.Value;
            }


            if (element is PdfArray xObject)
            {
                foreach (var pdfElement in xObject.Elements)
                {
                    if (pdfElement is not PdfReference)
                    {
                        continue;
                    }

                    var reference = (PdfReference)pdfElement;
                    if (reference.Value is not PdfDictionary)
                    {
                        continue;
                    }

                    var dict = (PdfDictionary)reference.Value;
                    if (dict.Elements.ContainsKey("/EF") && dict.Elements.ContainsKey("/F"))
                    {
                        var filename = dict.Elements["/F"] as PdfString;

                        if (string.IsNullOrWhiteSpace(filename?.Value) || !potentialFilenames.Any(pfn => pfn.Equals(filename.Value, StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }


                        var efElement = dict.Elements["/EF"];

                        // the element might not be present directly, but be a reference only.
                        // Thus we have to iterate the references
                        while (efElement is PdfReference)
                        {
                            var efReference = efElement as PdfReference;
                            efElement = document.Internals.GetObject(efReference.ObjectID);
                        }

                        var efDict = efElement as PdfDictionary;

                        if (efDict.Elements["/F"] is PdfReference fDict)
                        {
                            var embeded = fDict.Value as PdfDictionary;
                            return embeded.Stream;
                        }
                    }
                } // !foreach(pdfElement)
            }
            return null;
        } // !_GetEmbeddedXmlStream()
    }
}
