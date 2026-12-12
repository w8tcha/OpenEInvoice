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
using System.Threading.Tasks;
using OpenEInvoice.Pdf.Rendering;

namespace OpenEInvoice.Pdf;

/// <summary>
/// Renders an invoice as human-readable PDF (visualization): letterhead, address window, invoice details, lines,
/// totals, tax notes and payment information on A4 pages, in German or English.
/// The PDF has no embedded XML; to get a ZUGFeRD / Factur-X hybrid invoice in one step use the
/// <see cref="InvoicePdfProcessor"/>.SaveToPdf overloads without source PDF.
/// </summary>
/// <example>
/// <code>
/// var invoice = InvoiceDescriptor.Load("xrechnung.xml");
/// InvoicePdfRenderer.Render(invoice, "invoice.pdf", new InvoiceRenderOptions { Logo = File.ReadAllBytes("logo.png") });
/// </code>
/// </example>
public static class InvoicePdfRenderer
{
    /// <summary>Renders the invoice as PDF</summary>
    /// <param name="invoice">The invoice, e.g. read with InvoiceDescriptor.Load()</param>
    /// <param name="options">Language and logo; null for German without logo</param>
    /// <returns>The PDF file content</returns>
    /// <exception cref="ArgumentNullException">The invoice is null</exception>
    /// <exception cref="ArgumentException">The logo is no JPEG or PNG image</exception>
    public static byte[] Render(InvoiceDescriptor invoice, InvoiceRenderOptions options = null)
    {
        if (invoice == null)
        {
            throw new ArgumentNullException(nameof(invoice));
        }

        return InvoiceLayout.Render(invoice, options);
    } // !Render()


    /// <summary>Renders the invoice as PDF into a stream</summary>
    /// <param name="invoice">The invoice, e.g. read with InvoiceDescriptor.Load()</param>
    /// <param name="output">The stream the PDF is written to</param>
    /// <param name="options">Language and logo; null for German without logo</param>
    /// <exception cref="ArgumentNullException">The invoice or the stream is null</exception>
    /// <exception cref="ArgumentException">The logo is no JPEG or PNG image</exception>
    public static void Render(InvoiceDescriptor invoice, Stream output, InvoiceRenderOptions options = null)
    {
        if (output == null)
        {
            throw new ArgumentNullException(nameof(output));
        }

        var pdf = Render(invoice, options);
        output.Write(pdf, 0, pdf.Length);
    } // !Render()


    /// <summary>Renders the invoice as PDF file</summary>
    /// <param name="invoice">The invoice, e.g. read with InvoiceDescriptor.Load()</param>
    /// <param name="path">The file the PDF is written to; an existing file is overwritten</param>
    /// <param name="options">Language and logo; null for German without logo</param>
    /// <exception cref="ArgumentNullException">The invoice is null</exception>
    /// <exception cref="ArgumentException">The logo is no JPEG or PNG image</exception>
    public static void Render(InvoiceDescriptor invoice, string path, InvoiceRenderOptions options = null)
    {
        File.WriteAllBytes(path, Render(invoice, options));
    } // !Render()


    /// <summary>Renders the invoice as PDF into a stream, asynchronously</summary>
    /// <param name="invoice">The invoice, e.g. read with InvoiceDescriptor.Load()</param>
    /// <param name="output">The stream the PDF is written to</param>
    /// <param name="options">Language and logo; null for German without logo</param>
    /// <exception cref="ArgumentNullException">The invoice or the stream is null</exception>
    /// <exception cref="ArgumentException">The logo is no JPEG or PNG image</exception>
    public static async Task RenderAsync(InvoiceDescriptor invoice, Stream output, InvoiceRenderOptions options = null)
    {
        if (output == null)
        {
            throw new ArgumentNullException(nameof(output));
        }

        var pdf = Render(invoice, options);
        await output.WriteAsync(pdf, 0, pdf.Length).ConfigureAwait(false);
    } // !RenderAsync()
}
