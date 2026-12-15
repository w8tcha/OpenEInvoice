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
using System.Security.Cryptography.X509Certificates;

namespace OpenEInvoice.Pdf;

/// <summary>
/// A digital signature of a PDF, as read by <see cref="InvoicePdfProcessor.GetSignatures(System.IO.Stream)"/>.
/// <see cref="IsIntact"/> tells whether the signed bytes are unchanged; whether the certificate is trusted is up to
/// the caller, e.g. with <see cref="X509Chain"/> on <see cref="Certificate"/>.
/// </summary>
public sealed class PdfSignatureInfo
{
    /// <summary>The name of the signature field</summary>
    public string FieldName { get; internal set; }

    /// <summary>The signer's name from the signature dictionary (/Name)</summary>
    public string SignerName { get; internal set; }

    /// <summary>The reason for signing (/Reason)</summary>
    public string Reason { get; internal set; }

    /// <summary>Where the document was signed (/Location)</summary>
    public string Location { get; internal set; }

    /// <summary>How to contact the signer (/ContactInfo)</summary>
    public string ContactInfo { get; internal set; }

    /// <summary>The signing time claimed by the signer (/M); null if missing</summary>
    public DateTimeOffset? SigningTime { get; internal set; }

    /// <summary>The signature format, e.g. "ETSI.CAdES.detached" (PAdES) or "adbe.pkcs7.detached"</summary>
    public string SubFilter { get; internal set; }

    /// <summary>The signer's certificate from the signature; null if the signature could not be read</summary>
    public X509Certificate2 Certificate { get; internal set; }

    /// <summary>
    /// The signature is mathematically valid and the bytes it covers are unchanged. Says nothing about the trust in
    /// the certificate.
    /// </summary>
    public bool IsIntact { get; internal set; }

    /// <summary>
    /// The signature covers the whole file. False for a signature that was followed by changes, e.g. by a later
    /// signature; whether those changes are harmless is not checked.
    /// </summary>
    public bool CoversWholeFile { get; internal set; }
}
