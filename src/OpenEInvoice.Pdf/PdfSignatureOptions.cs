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
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace OpenEInvoice.Pdf;

/// <summary>
/// How <see cref="InvoicePdfProcessor.SignPdf(System.IO.Stream, System.IO.Stream, PdfSignatureOptions)"/> signs a PDF:
/// the certificate with its private key and the optional details shown by PDF viewers.
/// </summary>
public sealed class PdfSignatureOptions
{
    /// <summary>Signs with the certificate</summary>
    /// <param name="certificate">The signer's certificate with its private key, e.g. loaded from a PFX file or the certificate store</param>
    /// <exception cref="ArgumentNullException">The certificate is null</exception>
    /// <exception cref="ArgumentException">The certificate has no private key</exception>
    public PdfSignatureOptions(X509Certificate2 certificate)
    {
        Certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        if (!certificate.HasPrivateKey)
        {
            throw new ArgumentException("The certificate has no private key, it cannot sign", nameof(certificate));
        }
    } // !PdfSignatureOptions()


    /// <summary>The signer's certificate with its private key</summary>
    public X509Certificate2 Certificate { get; }

    /// <summary>
    /// Certificates embedded in addition to the signer's, e.g. intermediate certificates that are not in the
    /// certificate store. The chain the store can build is embedded anyway, without the root certificate.
    /// </summary>
    public X509Certificate2Collection AdditionalCertificates { get; } = new();

    /// <summary>The digest algorithm: SHA-256 (default), SHA-384 or SHA-512</summary>
    public HashAlgorithmName DigestAlgorithm { get; set; } = HashAlgorithmName.SHA256;

    /// <summary>The name of the signature field; null for the next free name "Signature1", "Signature2" and so on</summary>
    public string FieldName { get; set; }

    /// <summary>The signer's name shown by PDF viewers; null for the common name of the certificate</summary>
    public string SignerName { get; set; }

    /// <summary>The reason for signing, e.g. "Invoice approved"; optional</summary>
    public string Reason { get; set; }

    /// <summary>Where the document was signed, e.g. a city; optional</summary>
    public string Location { get; set; }

    /// <summary>How to contact the signer, e.g. a phone number; optional</summary>
    public string ContactInfo { get; set; }

    /// <summary>
    /// The signing time written to the signature dictionary (/M); null for now. This is the time claimed by the signer,
    /// not a trusted timestamp.
    /// </summary>
    public DateTimeOffset? SigningTime { get; set; }
}
