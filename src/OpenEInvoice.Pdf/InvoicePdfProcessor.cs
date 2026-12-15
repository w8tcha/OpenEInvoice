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
using System.Threading.Tasks;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf;

/// <summary>
/// Reads and writes hybrid invoices: PDF/A-3 files with the invoice embedded as XML (ZUGFeRD / Factur-X, XRechnung)
/// </summary>
public static class InvoicePdfProcessor
{
    /// <summary>
    /// Reads the invoice embedded in a ZUGFeRD / Factur-X PDF, asynchronously.
    /// The embedded XML file (factur-x.xml, zugferd-invoice.xml, xrechnung.xml and others) is read with InvoiceDescriptor.Load().
    /// </summary>
    /// <param name="pdfStream">The PDF, readable</param>
    /// <returns>The invoice, or null if the PDF contains no embedded invoice</returns>
    public static async Task<InvoiceDescriptor> LoadFromPdfAsync(Stream pdfStream)
    {
        return await InvoiceDescriptorPdfLoader.LoadAsync(pdfStream);
    } // !LoadFromPdfAsync()


    /// <summary>
    /// Reads the invoice embedded in a ZUGFeRD / Factur-X PDF.
    /// The embedded XML file (factur-x.xml, zugferd-invoice.xml, xrechnung.xml and others) is read with InvoiceDescriptor.Load().
    /// </summary>
    /// <param name="pdfStream">The PDF, readable</param>
    /// <returns>The invoice, or null if the PDF contains no embedded invoice</returns>
    public static InvoiceDescriptor LoadFromPdf(Stream pdfStream)
    {
        return InvoiceDescriptorPdfLoader.LoadAsync(pdfStream)
            .GetAwaiter()
            .GetResult();
    } // !LoadFromPdf()


    /// <summary>
    /// Reads the invoice embedded in a ZUGFeRD / Factur-X PDF, asynchronously.
    /// The embedded XML file (factur-x.xml, zugferd-invoice.xml, xrechnung.xml and others) is read with InvoiceDescriptor.Load().
    /// </summary>
    /// <param name="pdfPath">The path of the PDF file</param>
    /// <returns>The invoice, or null if the PDF contains no embedded invoice</returns>
    public static async Task<InvoiceDescriptor> LoadFromPdfAsync(string pdfPath)
    {
        return await InvoiceDescriptorPdfLoader.LoadAsync(pdfPath);
    } // !LoadFromPdfAsync()


    /// <summary>
    /// Reads the invoice embedded in a ZUGFeRD / Factur-X PDF.
    /// The embedded XML file (factur-x.xml, zugferd-invoice.xml, xrechnung.xml and others) is read with InvoiceDescriptor.Load().
    /// </summary>
    /// <param name="pdfPath">The path of the PDF file</param>
    /// <returns>The invoice, or null if the PDF contains no embedded invoice</returns>
    public static InvoiceDescriptor LoadFromPdf(string pdfPath)
    {
        return InvoiceDescriptorPdfLoader.LoadAsync(pdfPath)
            .GetAwaiter()
            .GetResult();
    } // !LoadFromPdf()


    /// <summary>
    /// Returns the invoice XML embedded in a ZUGFeRD / Factur-X PDF as it is stored, without reading it into an <see cref="InvoiceDescriptor"/>.
    /// Use it to validate or archive the original XML. A leading UTF-8 byte order mark is removed.
    /// </summary>
    /// <param name="pdfStream">The PDF, readable</param>
    /// <returns>The XML bytes, or null if the PDF contains no embedded invoice</returns>
    public static byte[] ExtractInvoiceXml(Stream pdfStream)
    {
        return InvoiceDescriptorPdfLoader.ExtractXml(pdfStream);
    } // !ExtractInvoiceXml()


    /// <summary>
    /// Writes the invoice as XML and embeds it into the source PDF, giving a PDF/A-3 hybrid invoice (ZUGFeRD / Factur-X), asynchronously.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfStream">The stream the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="pdfSourceStream">The visual PDF of the invoice, readable</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="password">The user or owner password to open a protected source PDF; null for none. The output is never encrypted, since PDF/A does not allow encryption.</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static async Task SaveToPdfAsync(Stream targetPdfStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, Stream pdfSourceStream, InvoiceDescriptor descriptor, string password = null)
    {
        await InvoiceDescriptorPdfSaver.SaveAsync(targetPdfStream, version, profile, format, pdfSourceStream, descriptor, password);
    } // !SaveToPdfAsync()


    /// <summary>
    /// Writes the invoice as XML and embeds it into the source PDF, giving a PDF/A-3 hybrid invoice (ZUGFeRD / Factur-X).
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfStream">The stream the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="pdfSourceStream">The visual PDF of the invoice, readable</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="password">The user or owner password to open a protected source PDF; null for none. The output is never encrypted, since PDF/A does not allow encryption.</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static void SaveToPdf(Stream targetPdfStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, Stream pdfSourceStream, InvoiceDescriptor descriptor, string password = null)
    {
        InvoiceDescriptorPdfSaver.SaveAsync(targetPdfStream, version, profile, format, pdfSourceStream, descriptor, password)
            .GetAwaiter()
            .GetResult();
    } // !SaveToPdf()


    /// <summary>
    /// Writes the invoice as XML and embeds it into the source PDF file, giving a PDF/A-3 hybrid invoice (ZUGFeRD / Factur-X) in the target file, asynchronously.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfPath">The path the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="pdfSourcePath">The path of the visual PDF of the invoice</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="password">The user or owner password to open a protected source PDF; null for none. The output is never encrypted, since PDF/A does not allow encryption.</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static async Task SaveToPdfAsync(string targetPdfPath, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, string pdfSourcePath, InvoiceDescriptor descriptor, string password = null)
    {
        await InvoiceDescriptorPdfSaver.SaveAsync(targetPdfPath, version, profile, format, pdfSourcePath, descriptor, password);
    } // !SaveToPdfAsync()


    /// <summary>
    /// Writes the invoice as XML and embeds it into the source PDF file, giving a PDF/A-3 hybrid invoice (ZUGFeRD / Factur-X) in the target file.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfPath">The path the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="pdfSourcePath">The path of the visual PDF of the invoice</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="password">The user or owner password to open a protected source PDF; null for none. The output is never encrypted, since PDF/A does not allow encryption.</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static void SaveToPdf(string targetPdfPath, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, string pdfSourcePath, InvoiceDescriptor descriptor, string password = null)
    {
        InvoiceDescriptorPdfSaver.SaveAsync(targetPdfPath, version, profile, format, pdfSourcePath, descriptor, password)
            .GetAwaiter()
            .GetResult();
    } // !SaveToPdf()


    /// <summary>
    /// Renders the invoice as PDF with <see cref="InvoicePdfRenderer"/> and embeds it as XML, giving a PDF/A-3 hybrid
    /// invoice (ZUGFeRD / Factur-X) without a visual PDF of your own, asynchronously. E.g. turns an XRechnung into a
    /// ZUGFeRD PDF: load it with InvoiceDescriptor.Load() and save it with Profile.XRechnung or Profile.Comfort.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfStream">The stream the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="renderOptions">Language and logo of the rendered PDF; null for German without logo</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static async Task SaveToPdfAsync(Stream targetPdfStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, InvoiceDescriptor descriptor, InvoiceRenderOptions renderOptions = null)
    {
        using var rendered = new MemoryStream(InvoicePdfRenderer.Render(descriptor, renderOptions));
        await InvoiceDescriptorPdfSaver.SaveAsync(targetPdfStream, version, profile, format, rendered, descriptor);
    } // !SaveToPdfAsync()


    /// <summary>
    /// Renders the invoice as PDF with <see cref="InvoicePdfRenderer"/> and embeds it as XML, giving a PDF/A-3 hybrid
    /// invoice (ZUGFeRD / Factur-X) without a visual PDF of your own. E.g. turns an XRechnung into a ZUGFeRD PDF:
    /// load it with InvoiceDescriptor.Load() and save it with Profile.XRechnung or Profile.Comfort.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfStream">The stream the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="renderOptions">Language and logo of the rendered PDF; null for German without logo</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static void SaveToPdf(Stream targetPdfStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, InvoiceDescriptor descriptor, InvoiceRenderOptions renderOptions = null)
    {
        SaveToPdfAsync(targetPdfStream, version, profile, format, descriptor, renderOptions)
            .GetAwaiter()
            .GetResult();
    } // !SaveToPdf()


    /// <summary>
    /// Renders the invoice as PDF with <see cref="InvoicePdfRenderer"/> and embeds it as XML, giving a PDF/A-3 hybrid
    /// invoice (ZUGFeRD / Factur-X) in the target file without a visual PDF of your own.
    /// Only the CII formats of ZUGFeRD / Factur-X and XRechnung can be embedded.
    /// </summary>
    /// <param name="targetPdfPath">The path the hybrid PDF is written to</param>
    /// <param name="version">The ZUGFeRD version of the embedded XML</param>
    /// <param name="profile">The profile of the embedded XML</param>
    /// <param name="format">The format of the embedded XML; must be CII</param>
    /// <param name="descriptor">The invoice</param>
    /// <param name="renderOptions">Language and logo of the rendered PDF; null for German without logo</param>
    /// <exception cref="UnsupportedException">The profile or format cannot be embedded in a PDF</exception>
    /// <exception cref="SaveFailedException">The PDF could not be created</exception>
    public static void SaveToPdf(string targetPdfPath, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, InvoiceDescriptor descriptor, InvoiceRenderOptions renderOptions = null)
    {
        using var target = new MemoryStream();
        SaveToPdf(target, version, profile, format, descriptor, renderOptions);
        File.WriteAllBytes(targetPdfPath, target.ToArray());
    } // !SaveToPdf()


    /// <summary>
    /// Signs a PDF, e.g. a hybrid invoice from SaveToPdf, with a PAdES baseline B-B signature (ETSI.CAdES.detached) in
    /// an invisible signature field. The signature is appended as incremental update: the original bytes stay
    /// unchanged, a PDF/A-3 stays PDF/A-3 and signatures already in the file stay valid.
    /// </summary>
    /// <param name="pdfStream">The PDF to sign, readable; it is not changed</param>
    /// <param name="targetPdfStream">The stream the signed PDF is written to</param>
    /// <param name="options">The certificate with private key, and the details of the signature</param>
    /// <exception cref="ArgumentNullException">A stream or the options are null</exception>
    /// <exception cref="ArgumentException">The field name is already used, or the digest algorithm is not supported</exception>
    /// <exception cref="InvalidDataException">The data is not a PDF, is damaged, or is encrypted</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The private key cannot sign</exception>
    public static async Task SignPdfAsync(Stream pdfStream, Stream targetPdfStream, PdfSignatureOptions options)
    {
        if (targetPdfStream == null)
        {
            throw new ArgumentNullException(nameof(targetPdfStream));
        }

        var signed = _Sign(await _ReadAllAsync(pdfStream).ConfigureAwait(false), options);
        await targetPdfStream.WriteAsync(signed, 0, signed.Length).ConfigureAwait(false);
    } // !SignPdfAsync()


    /// <summary>
    /// Signs a PDF, e.g. a hybrid invoice from SaveToPdf, with a PAdES baseline B-B signature (ETSI.CAdES.detached) in
    /// an invisible signature field. The signature is appended as incremental update: the original bytes stay
    /// unchanged, a PDF/A-3 stays PDF/A-3 and signatures already in the file stay valid.
    /// </summary>
    /// <param name="pdfStream">The PDF to sign, readable; it is not changed</param>
    /// <param name="targetPdfStream">The stream the signed PDF is written to</param>
    /// <param name="options">The certificate with private key, and the details of the signature</param>
    /// <exception cref="ArgumentNullException">A stream or the options are null</exception>
    /// <exception cref="ArgumentException">The field name is already used, or the digest algorithm is not supported</exception>
    /// <exception cref="InvalidDataException">The data is not a PDF, is damaged, or is encrypted</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The private key cannot sign</exception>
    public static void SignPdf(Stream pdfStream, Stream targetPdfStream, PdfSignatureOptions options)
    {
        SignPdfAsync(pdfStream, targetPdfStream, options)
            .GetAwaiter()
            .GetResult();
    } // !SignPdf()


    /// <summary>
    /// Signs a PDF file with a PAdES baseline B-B signature; see <see cref="SignPdf(Stream, Stream, PdfSignatureOptions)"/>.
    /// The source and target path may be the same.
    /// </summary>
    /// <param name="pdfPath">The PDF to sign</param>
    /// <param name="targetPdfPath">The path the signed PDF is written to</param>
    /// <param name="options">The certificate with private key, and the details of the signature</param>
    public static void SignPdf(string pdfPath, string targetPdfPath, PdfSignatureOptions options)
    {
        File.WriteAllBytes(targetPdfPath, _Sign(File.ReadAllBytes(pdfPath), options));
    } // !SignPdf()


    /// <summary>
    /// The digital signatures of a PDF, with whether each is intact (valid and covering unchanged bytes) and covers the
    /// whole file. The trust in the signers' certificates is not checked.
    /// </summary>
    /// <param name="pdfStream">The PDF, readable</param>
    /// <returns>The signatures in the order of the form fields; empty if the PDF is not signed</returns>
    /// <exception cref="InvalidDataException">The data is not a PDF</exception>
    public static IReadOnlyList<PdfSignatureInfo> GetSignatures(Stream pdfStream)
    {
        var pdf = _ReadAllAsync(pdfStream).GetAwaiter().GetResult();
        try
        {
            return PdfSigner.GetSignatures(pdf);
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfPasswordException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    } // !GetSignatures()


    private static byte[] _Sign(byte[] pdf, PdfSignatureOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        try
        {
            return PdfSigner.Sign(pdf, options);
        }
        catch (Exception ex) when (ex is PdfFormatException or PdfPasswordException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    } // !_Sign()


    private static async Task<byte[]> _ReadAllAsync(Stream stream)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer).ConfigureAwait(false);
        return buffer.ToArray();
    } // !_ReadAllAsync()
}
