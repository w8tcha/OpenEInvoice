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
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf;

/// <summary>
/// Signs PDFs with a PAdES baseline B-B signature (ETSI EN 319 142-1): a detached CMS signature (SubFilter
/// ETSI.CAdES.detached) with the ESS signing-certificate-v2 attribute, in an invisible signature field. The signature is
/// appended as incremental update, so the signed file is the unchanged original plus the update: a PDF/A-3 stays
/// PDF/A-3, and existing signatures stay valid.
/// </summary>
internal static class PdfSigner
{
    /// <summary>Ten digits per offset: room for files up to 9.3 GB, more than a PDF with 32-bit offsets can have</summary>
    private const long ByteRangePlaceholder = 9999999999;

    /// <summary>Annotation flags Print and Locked: PDF/A requires Print, Locked keeps viewers from moving the field</summary>
    private const int WidgetFlags = 4 | 128;

    private const string SigningCertificateV2Oid = "1.2.840.113549.1.9.16.2.47";
    private const string DataContentTypeOid = "1.2.840.113549.1.7.1";


    internal static byte[] Sign(byte[] pdf, PdfSignatureOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var digest = _Digest(options.DigestAlgorithm);
        var file = PdfFile.Open(pdf);
        if (file.Trailer["Root"] is not PdfReference catalogReference)
        {
            throw new PdfFormatException("The PDF file has no indirect document catalog");
        }

        var (pageReference, page) = _FirstPage(file);
        var form = file.Catalog.GetDictionary("AcroForm");
        var existingFields = form?.GetArray("Fields");
        var fieldName = options.FieldName ?? _FreeFieldName(existingFields);
        if (_FieldNames(existingFields).Contains(fieldName))
        {
            throw new ArgumentException($"The PDF already has a field named \"{fieldName}\"", nameof(options));
        }

        var signingTime = options.SigningTime ?? DateTimeOffset.Now;
        signingTime = signingTime.AddTicks(-(signingTime.Ticks % TimeSpan.TicksPerSecond));
        var reserved = _ReservedSize(options);

        // /ByteRange and /Contents first: they are found by searching the written object, before any text value
        var signature = new PdfDictionary
        {
            ["Type"] = new PdfName("Sig"),
            ["Filter"] = new PdfName("Adobe.PPKLite"),
            ["SubFilter"] = new PdfName("ETSI.CAdES.detached"),
            ["ByteRange"] = new PdfArray([new PdfInteger(0), new PdfInteger(ByteRangePlaceholder), new PdfInteger(ByteRangePlaceholder), new PdfInteger(ByteRangePlaceholder)]),
            ["Contents"] = new PdfString(new byte[reserved], isHex: true),
            ["M"] = PdfString.FromAscii(InvoiceDescriptorPdfSaver._FormatPdfDateTime(signingTime))
        };
        var signerName = options.SignerName ?? options.Certificate.GetNameInfo(X509NameType.SimpleName, false);
        _SetText(signature, "Name", signerName);
        _SetText(signature, "Reason", options.Reason);
        _SetText(signature, "Location", options.Location);
        _SetText(signature, "ContactInfo", options.ContactInfo);

        // an invisible field: zero size, with an empty appearance, which PDF/A requires for every widget
        var appearance = new PdfDictionary
        {
            ["Type"] = new PdfName("XObject"),
            ["Subtype"] = new PdfName("Form"),
            ["BBox"] = _ZeroRectangle(),
            StreamData = []
        };
        var field = PdfReference.To(new PdfDictionary
        {
            ["Type"] = new PdfName("Annot"),
            ["Subtype"] = new PdfName("Widget"),
            ["FT"] = new PdfName("Sig"),
            ["T"] = PdfString.FromText(fieldName),
            ["V"] = PdfReference.To(signature),
            ["F"] = new PdfInteger(WidgetFlags),
            ["Rect"] = _ZeroRectangle(),
            ["P"] = pageReference,
            ["AP"] = new PdfDictionary { ["N"] = PdfReference.To(appearance) }
        });

        var newPage = _Copy(page);
        var annotations = new PdfArray(page.GetArray("Annots")?.Items ?? []);
        annotations.Add(field);
        newPage["Annots"] = annotations;

        // the form is written into the catalog; an indirect form of the file is no longer referenced
        var newForm = form != null ? _Copy(form) : new PdfDictionary();
        var fields = new PdfArray(existingFields?.Items ?? []);
        fields.Add(field);
        newForm["Fields"] = fields;
        newForm["SigFlags"] = new PdfInteger(3); // SignaturesExist, AppendOnly
        newForm.Remove("NeedAppearances"); // PDF/A forbids it, and a viewer regenerating appearances would change the file
        var newCatalog = _Copy(file.Catalog);
        newCatalog["AcroForm"] = newForm;

        var (data, offsets) = PdfWriter.WriteUpdate(file, [(catalogReference, newCatalog), (pageReference, newPage)]);

        // the byte range: everything except the hex string of /Contents, delimiters included
        var objectStart = (int)offsets[signature];
        var contentsStart = _IndexOf(data, "/Contents<", objectStart) + "/Contents".Length;
        var contentsEnd = contentsStart + 2 + (reserved * 2);
        var byteRangeStart = _IndexOf(data, "/ByteRange[", objectStart) + "/ByteRange".Length;
        var byteRangeEnd = Array.IndexOf(data, (byte)']', byteRangeStart);
        var byteRange = string.Format(CultureInfo.InvariantCulture, "[0 {0} {1} {2}", contentsStart, contentsEnd, data.Length - contentsEnd);
        var byteRangeText = PdfText.Latin1Bytes(byteRange.PadRight(byteRangeEnd - byteRangeStart));
        Buffer.BlockCopy(byteRangeText, 0, data, byteRangeStart, byteRangeText.Length);

        var signedBytes = new byte[contentsStart + (data.Length - contentsEnd)];
        Buffer.BlockCopy(data, 0, signedBytes, 0, contentsStart);
        Buffer.BlockCopy(data, contentsEnd, signedBytes, contentsStart, data.Length - contentsEnd);
        var cms = _CreateCms(signedBytes, options, digest);
        if (cms.Length > reserved)
        {
            throw new InvalidOperationException($"The signature needs {cms.Length} bytes, {reserved} were reserved");
        }

        var hex = PdfText.Latin1Bytes(BitConverter.ToString(cms).Replace("-", ""));
        Buffer.BlockCopy(hex, 0, data, contentsStart + 1, hex.Length);
        return data;
    } // !Sign()


    internal static List<PdfSignatureInfo> GetSignatures(byte[] pdf)
    {
        var file = PdfFile.Open(pdf);
        var result = new List<PdfSignatureInfo>();
        var visited = new HashSet<PdfObject>(PdfIdentityComparer.Instance);
        _CollectSignatures(file.Catalog.GetDictionary("AcroForm")?.GetArray("Fields"), null, null, pdf, visited, result);
        return result;
    } // !GetSignatures()


    private static void _CollectSignatures(PdfArray fields, string parentName, string parentType, byte[] pdf, HashSet<PdfObject> visited, List<PdfSignatureInfo> result)
    {
        for (var i = 0; fields != null && i < fields.Items.Count; i++)
        {
            if (fields.Get(i) is not PdfDictionary field || !visited.Add(field))
            {
                continue;
            }

            var partialName = field.GetText("T");
            var name = parentName == null ? partialName : partialName == null ? parentName : parentName + "." + partialName;
            var fieldType = field.GetName("FT") ?? parentType; // the field type is inherited
            if (fieldType == "Sig" && field.Get("V") is PdfDictionary value)
            {
                result.Add(_Read(value, name, pdf));
            }

            _CollectSignatures(field.GetArray("Kids"), name, fieldType, pdf, visited, result);
        }
    } // !_CollectSignatures()


    private static PdfSignatureInfo _Read(PdfDictionary value, string fieldName, byte[] pdf)
    {
        var info = new PdfSignatureInfo
        {
            FieldName = fieldName,
            SignerName = value.GetText("Name"),
            Reason = value.GetText("Reason"),
            Location = value.GetText("Location"),
            ContactInfo = value.GetText("ContactInfo"),
            SigningTime = _ParsePdfDate(value.GetText("M")),
            SubFilter = value.GetName("SubFilter")
        };

        var range = value.GetArray("ByteRange");
        var contents = (value.Get("Contents") as PdfString)?.Value;
        if (range == null || range.Items.Count != 4 || contents == null)
        {
            return info;
        }

        var bounds = new long[4];
        for (var i = 0; i < 4; i++)
        {
            bounds[i] = (range.Get(i) as PdfInteger)?.Value ?? -1;
        }

        if (bounds[0] < 0 || bounds[1] < 0 || bounds[2] < bounds[0] + bounds[1] || bounds[3] < 0 || bounds[2] + bounds[3] > pdf.Length)
        {
            return info;
        }

        info.CoversWholeFile = bounds[0] == 0 && bounds[2] + bounds[3] == pdf.Length;
        var signedBytes = new byte[bounds[1] + bounds[3]];
        Buffer.BlockCopy(pdf, (int)bounds[0], signedBytes, 0, (int)bounds[1]);
        Buffer.BlockCopy(pdf, (int)bounds[2], signedBytes, (int)bounds[1], (int)bounds[3]);

        try
        {
            var cms = new SignedCms(new ContentInfo(new Oid(DataContentTypeOid), signedBytes), detached: true);
            cms.Decode(_TrimDer(contents));
            if (cms.SignerInfos.Count != 1)
            {
                return info;
            }

            var signer = cms.SignerInfos[0];
            info.Certificate = signer.Certificate;
            signer.CheckSignature(verifySignatureOnly: true);
            info.IsIntact = true;
        }
        catch (CryptographicException)
        {
            info.IsIntact = false;
        }

        return info;
    } // !_Read()


    private static byte[] _CreateCms(byte[] signedBytes, PdfSignatureOptions options, Oid digest)
    {
        var certificate = options.Certificate;
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, certificate)
        {
            DigestAlgorithm = digest,
            // a self-signed certificate is its own root: excluding the root would leave out the signer's certificate
            IncludeOption = certificate.Subject == certificate.Issuer
                ? X509IncludeOption.EndCertOnly
                : X509IncludeOption.ExcludeRoot
        };
        signer.Certificates.AddRange(options.AdditionalCertificates);

        // PAdES requires signing-certificate-v2 and forbids signing-time (the time is /M); content type and message
        // digest are added by SignedCms
        signer.SignedAttributes.Add(new AsnEncodedData(new Oid(SigningCertificateV2Oid), _SigningCertificateV2(certificate, options.DigestAlgorithm)));

        var cms = new SignedCms(new ContentInfo(new Oid(DataContentTypeOid), signedBytes), detached: true);
        cms.ComputeSignature(signer, silent: true);
        return cms.Encode();
    } // !_CreateCms()


    /// <summary>
    /// SigningCertificateV2 ::= SEQUENCE { certs SEQUENCE OF ESSCertIDv2 } with one ESSCertIDv2 ::= SEQUENCE {
    /// hashAlgorithm AlgorithmIdentifier DEFAULT sha256, certHash OCTET STRING } (RFC 5035)
    /// </summary>
    private static byte[] _SigningCertificateV2(X509Certificate2 certificate, HashAlgorithmName algorithm)
    {
        byte[] hash;
        using (var hasher = _CreateHash(algorithm))
        {
            hash = hasher.ComputeHash(certificate.RawData);
        }

        var certHash = _Der(0x04, hash);
        var certId = algorithm == HashAlgorithmName.SHA256
            ? _Der(0x30, certHash) // the default algorithm is left out, as DER requires
            : _Der(0x30, _Der(0x30, _Der(0x06, _DigestOidBytes(algorithm))), certHash);
        return _Der(0x30, _Der(0x30, certId));
    } // !_SigningCertificateV2()


    private static HashAlgorithm _CreateHash(HashAlgorithmName algorithm)
    {
        if (algorithm == HashAlgorithmName.SHA384)
        {
            return SHA384.Create();
        }

        return algorithm == HashAlgorithmName.SHA512 ? SHA512.Create() : SHA256.Create();
    } // !_CreateHash()


    private static Oid _Digest(HashAlgorithmName algorithm)
    {
        if (algorithm == HashAlgorithmName.SHA256)
        {
            return new Oid("2.16.840.1.101.3.4.2.1");
        }

        if (algorithm == HashAlgorithmName.SHA384)
        {
            return new Oid("2.16.840.1.101.3.4.2.2");
        }

        if (algorithm == HashAlgorithmName.SHA512)
        {
            return new Oid("2.16.840.1.101.3.4.2.3");
        }

        throw new ArgumentException($"The digest algorithm {algorithm.Name} is not supported, use SHA-256, SHA-384 or SHA-512", nameof(algorithm));
    } // !_Digest()


    /// <summary>The DER contents of the OID 2.16.840.1.101.3.4.2.x</summary>
    private static byte[] _DigestOidBytes(HashAlgorithmName algorithm)
    {
        byte last = algorithm == HashAlgorithmName.SHA384 ? (byte)2 : (byte)3;
        return [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, last];
    } // !_DigestOidBytes()


    private static byte[] _Der(byte tag, params byte[][] parts)
    {
        var length = 0;
        foreach (var part in parts)
        {
            length += part.Length;
        }

        using var output = new MemoryStream();
        output.WriteByte(tag);
        if (length < 0x80)
        {
            output.WriteByte((byte)length);
        }
        else if (length < 0x100)
        {
            output.WriteByte(0x81);
            output.WriteByte((byte)length);
        }
        else
        {
            output.WriteByte(0x82);
            output.WriteByte((byte)(length >> 8));
            output.WriteByte((byte)length);
        }

        foreach (var part in parts)
        {
            output.Write(part, 0, part.Length);
        }

        return output.ToArray();
    } // !_Der()


    /// <summary>
    /// The DER value at the start: /Contents is padded with zero bytes to the reserved size, which the CMS decoder may
    /// reject as trailing data
    /// </summary>
    private static byte[] _TrimDer(byte[] value)
    {
        if (value.Length < 2)
        {
            return value;
        }

        long length = value[1];
        var header = 2;
        if ((value[1] & 0x80) != 0)
        {
            var count = value[1] & 0x7F;
            if (count == 0 || count > 4 || value.Length < 2 + count)
            {
                return value; // indefinite or unreadable length: leave it to the decoder
            }

            length = 0;
            for (var i = 0; i < count; i++)
            {
                length = (length << 8) | value[2 + i];
            }

            header += count;
        }

        var total = header + length;
        if (total >= value.Length)
        {
            return value;
        }

        var result = new byte[total];
        Buffer.BlockCopy(value, 0, result, 0, (int)total);
        return result;
    } // !_TrimDer()


    /// <summary>Room for the CMS: the embedded certificates plus signature, attributes and structure</summary>
    private static int _ReservedSize(PdfSignatureOptions options)
    {
        var size = 8192 + options.Certificate.RawData.Length;
        foreach (var certificate in options.AdditionalCertificates)
        {
            size += certificate.RawData.Length;
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllFlags;
        chain.Build(options.Certificate);
        foreach (var element in chain.ChainElements)
        {
            size += element.Certificate.RawData.Length;
        }

        return size;
    } // !_ReservedSize()


    /// <summary>The first page with its reference, by the first kid on each level of the page tree</summary>
    private static (PdfReference Reference, PdfDictionary Page) _FirstPage(PdfFile file)
    {
        var node = file.Catalog["Pages"];
        for (var depth = 0; depth < 64; depth++)
        {
            if (node is not PdfReference reference || reference.Resolve() is not PdfDictionary dictionary)
            {
                break;
            }

            if (dictionary.GetName("Type") == "Page" || dictionary["Kids"] == null)
            {
                return (reference, dictionary);
            }

            var kids = dictionary.GetArray("Kids");
            node = kids != null && kids.Items.Count > 0 ? kids.Items[0] : null;
        }

        throw new PdfFormatException("The PDF file has no page to put the signature field on");
    } // !_FirstPage()


    private static HashSet<string> _FieldNames(PdfArray fields)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; fields != null && i < fields.Items.Count; i++)
        {
            var name = (fields.Get(i) as PdfDictionary)?.GetText("T");
            if (name != null)
            {
                names.Add(name);
            }
        }

        return names;
    } // !_FieldNames()


    private static string _FreeFieldName(PdfArray fields)
    {
        var names = _FieldNames(fields);
        var number = 1;
        while (names.Contains("Signature" + number.ToString(CultureInfo.InvariantCulture)))
        {
            number++;
        }

        return "Signature" + number.ToString(CultureInfo.InvariantCulture);
    } // !_FreeFieldName()


    /// <summary>A shallow copy: values stay shared, references keep pointing into the file</summary>
    private static PdfDictionary _Copy(PdfDictionary source)
    {
        var copy = new PdfDictionary { StreamData = source.StreamData };
        foreach (var key in source.Keys)
        {
            copy[key] = source[key];
        }

        return copy;
    } // !_Copy()


    private static void _SetText(PdfDictionary dictionary, string key, string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            dictionary[key] = PdfString.FromText(text);
        }
    } // !_SetText()


    private static PdfArray _ZeroRectangle() => new([new PdfInteger(0), new PdfInteger(0), new PdfInteger(0), new PdfInteger(0)]);


    private static int _IndexOf(byte[] data, string text, int start)
    {
        var pattern = PdfText.Latin1Bytes(text);
        for (var i = start; i <= data.Length - pattern.Length; i++)
        {
            var match = true;
            for (var j = 0; j < pattern.Length && match; j++)
            {
                match = data[i + j] == pattern[j];
            }

            if (match)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"{text} was not found in the written signature");
    } // !_IndexOf()


    /// <summary>A PDF date "D:YYYYMMDDHHmmSSOHH'mm'" (ISO 32000-1, 7.9.4); the parts after the year are optional</summary>
    internal static DateTimeOffset? _ParsePdfDate(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var value = text.StartsWith("D:", StringComparison.Ordinal) ? text.Substring(2) : text;
        int Part(int start, int length, int fallback) =>
            value.Length >= start + length && int.TryParse(value.Substring(start, length), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : fallback;

        var year = Part(0, 4, -1);
        if (year < 1)
        {
            return null;
        }

        var offset = TimeSpan.Zero;
        if (value.Length > 14 && (value[14] == '+' || value[14] == '-'))
        {
            offset = new TimeSpan(Part(15, 2, 0), Part(18, 2, 0), 0);
            if (value[14] == '-')
            {
                offset = offset.Negate();
            }
        }

        try
        {
            return new DateTimeOffset(year, Part(4, 2, 1), Part(6, 2, 1), Part(8, 2, 0), Part(10, 2, 0), Part(12, 2, 0), offset);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    } // !_ParsePdfDate()
}
