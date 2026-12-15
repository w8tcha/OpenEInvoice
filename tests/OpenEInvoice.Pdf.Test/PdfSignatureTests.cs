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
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenEInvoice.Pdf.Test;

[TestClass]
public sealed class PdfSignatureTests : TestBase
{
    private static readonly Lazy<X509Certificate2> _RsaCertificate = new(() => _CreateCertificate(useEcdsa: false));
    private static readonly Lazy<X509Certificate2> _EcdsaCertificate = new(() => _CreateCertificate(useEcdsa: true));


    [TestMethod]
    public void SignedHybridPdfHasAnIntactPadesSignature()
    {
        var original = _HybridPdf();
        var options = new PdfSignatureOptions(_RsaCertificate.Value)
        {
            Reason = "Invoice approved",
            Location = "Berlin",
            ContactInfo = "+49 30 123456",
            SigningTime = new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.FromHours(1))
        };

        var signed = _Sign(original, options);

        var signatures = _GetSignatures(signed);
        Assert.HasCount(1, signatures);
        var signature = signatures[0];
        Assert.IsTrue(signature.IsIntact);
        Assert.IsTrue(signature.CoversWholeFile);
        Assert.AreEqual("Signature1", signature.FieldName);
        Assert.AreEqual("OpenEInvoice Test Signer", signature.SignerName);
        Assert.AreEqual("Invoice approved", signature.Reason);
        Assert.AreEqual("Berlin", signature.Location);
        Assert.AreEqual("+49 30 123456", signature.ContactInfo);
        Assert.AreEqual("ETSI.CAdES.detached", signature.SubFilter);
        Assert.AreEqual(options.SigningTime, signature.SigningTime);
        Assert.AreEqual(_RsaCertificate.Value.Thumbprint, signature.Certificate.Thumbprint);

        // the invoice can still be read
        var invoice = InvoicePdfProcessor.LoadFromPdf(new MemoryStream(signed));
        Assert.AreEqual(InvoiceProvider.CreateInvoice().InvoiceNo, invoice.InvoiceNo);
    } // !SignedHybridPdfHasAnIntactPadesSignature()


    [TestMethod]
    public void SignatureIsAppendedWithoutChangingTheOriginalBytes()
    {
        var original = _HybridPdf();

        var signed = _Sign(original, new PdfSignatureOptions(_RsaCertificate.Value));

        Assert.IsGreaterThan(original.Length, signed.Length);
        CollectionAssert.AreEqual(original, signed.Take(original.Length).ToArray());
        StringAssert.EndsWith(Encoding.ASCII.GetString(signed, signed.Length - 7, 7), "%%EOF\n");
    } // !SignatureIsAppendedWithoutChangingTheOriginalBytes()


    [TestMethod]
    public void SignatureCoversTheWholeFileExceptItsOwnValue()
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value));

        var (byteRange, contents) = _ReadSignatureValue(signed);

        Assert.AreEqual(0, byteRange[0]);
        Assert.AreEqual((byte)'<', signed[byteRange[1]]);
        Assert.AreEqual((byte)'>', signed[byteRange[2] - 1]);
        Assert.AreEqual(signed.Length, byteRange[2] + byteRange[3]);
        Assert.IsNotNull(contents);
    } // !SignatureCoversTheWholeFileExceptItsOwnValue()


    [TestMethod]
    public void SignatureHasThePadesBaselineAttributes()
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value));
        var (byteRange, contents) = _ReadSignatureValue(signed);

        var signedBytes = signed.Take(byteRange[1]).Concat(signed.Skip(byteRange[2]).Take(byteRange[3])).ToArray();
        var cms = new SignedCms(new ContentInfo(signedBytes), detached: true);
        cms.Decode(contents);
        cms.CheckSignature(verifySignatureOnly: true);

        Assert.HasCount(1, cms.SignerInfos);
        var signer = cms.SignerInfos[0];
        Assert.AreEqual("2.16.840.1.101.3.4.2.1", signer.DigestAlgorithm.Value); // SHA-256
        var attributes = signer.SignedAttributes.Cast<CryptographicAttributeObject>().Select(a => a.Oid.Value).ToList();
        CollectionAssert.Contains(attributes, "1.2.840.113549.1.9.3"); // content type
        CollectionAssert.Contains(attributes, "1.2.840.113549.1.9.4"); // message digest
        CollectionAssert.Contains(attributes, "1.2.840.113549.1.9.16.2.47"); // signing-certificate-v2
        CollectionAssert.DoesNotContain(attributes, "1.2.840.113549.1.9.5"); // signing-time, forbidden by PAdES
        Assert.AreEqual(_RsaCertificate.Value.Thumbprint, signer.Certificate!.Thumbprint);

        // signing-certificate-v2 holds the SHA-256 hash of the signer's certificate
        var essCertId = signer.SignedAttributes.Cast<CryptographicAttributeObject>()
            .Single(a => a.Oid.Value == "1.2.840.113549.1.9.16.2.47").Values[0].RawData;
        var certificateHash = SHA256.HashData(_RsaCertificate.Value.RawData);
        Assert.IsTrue(essCertId.AsSpan().EndsWith(certificateHash));
    } // !SignatureHasThePadesBaselineAttributes()


    [TestMethod]
    public void ChangedSignedBytesBreakTheSignature()
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value) { Reason = "Approved" });

        var position = Encoding.Latin1.GetString(signed).IndexOf("(Approved)", StringComparison.Ordinal);
        Assert.IsGreaterThan(0, position);
        signed[position + 1] = (byte)'I'; // "(Ipproved)"

        var signature = _GetSignatures(signed).Single();
        Assert.AreEqual("Ipproved", signature.Reason);
        Assert.IsFalse(signature.IsIntact);
    } // !ChangedSignedBytesBreakTheSignature()


    [TestMethod]
    public void SecondSignatureKeepsTheFirstIntact()
    {
        var once = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value) { Reason = "Created" });
        var twice = _Sign(once, new PdfSignatureOptions(_EcdsaCertificate.Value) { Reason = "Approved" });

        var signatures = _GetSignatures(twice);

        Assert.HasCount(2, signatures);
        Assert.AreEqual("Signature1", signatures[0].FieldName);
        Assert.AreEqual("Created", signatures[0].Reason);
        Assert.IsTrue(signatures[0].IsIntact);
        Assert.IsFalse(signatures[0].CoversWholeFile);
        Assert.AreEqual("Signature2", signatures[1].FieldName);
        Assert.AreEqual("Approved", signatures[1].Reason);
        Assert.IsTrue(signatures[1].IsIntact);
        Assert.IsTrue(signatures[1].CoversWholeFile);
    } // !SecondSignatureKeepsTheFirstIntact()


    [TestMethod]
    [DataRow("SHA256")]
    [DataRow("SHA384")]
    [DataRow("SHA512")]
    public void EcdsaKeyAndDigestAlgorithmsSign(string algorithm)
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_EcdsaCertificate.Value)
        {
            DigestAlgorithm = new HashAlgorithmName(algorithm),
            FieldName = "Approval"
        });

        var signature = _GetSignatures(signed).Single();
        Assert.AreEqual("Approval", signature.FieldName);
        Assert.IsTrue(signature.IsIntact);
    } // !EcdsaKeyAndDigestAlgorithmsSign()


    [TestMethod]
    public void PdfWithCrossReferenceTableIsSigned()
    {
        // PDFsharp writes a classic cross-reference table; the update then ends with a table too
        byte[] original;
        using (var document = new PdfDocument())
        {
            document.AddPage();
            using var output = new MemoryStream();
            document.Save(output);
            original = output.ToArray();
        }

        var signed = _Sign(original, new PdfSignatureOptions(_RsaCertificate.Value));

        Assert.IsTrue(_GetSignatures(signed).Single().IsIntact);
        StringAssert.Contains(Encoding.Latin1.GetString(signed, original.Length, signed.Length - original.Length), "\ntrailer\n");
        using var reopened = PdfReader.Open(new MemoryStream(signed), PdfDocumentOpenMode.Import);
        Assert.AreEqual(1, reopened.PageCount);
    } // !PdfWithCrossReferenceTableIsSigned()


    [TestMethod]
    public void SignedPdfOpensInAnotherPdfLibrary()
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value));

        using var reopened = PdfReader.Open(new MemoryStream(signed), PdfDocumentOpenMode.Import);
        Assert.IsGreaterThanOrEqualTo(1, reopened.PageCount);
        var form = reopened.Internals.Catalog.Elements.GetDictionary("/AcroForm");
        Assert.IsNotNull(form);
        Assert.AreEqual(3, form.Elements.GetInteger("/SigFlags"));
    } // !SignedPdfOpensInAnotherPdfLibrary()


    [TestMethod]
    public void UnsignedPdfHasNoSignatures()
    {
        Assert.IsEmpty(_GetSignatures(_HybridPdf()));
    } // !UnsignedPdfHasNoSignatures()


    [TestMethod]
    public void UsedFieldNameIsRejected()
    {
        var signed = _Sign(_HybridPdf(), new PdfSignatureOptions(_RsaCertificate.Value));

        Assert.ThrowsExactly<ArgumentException>(() => _Sign(signed, new PdfSignatureOptions(_RsaCertificate.Value) { FieldName = "Signature1" }));
    } // !UsedFieldNameIsRejected()


    [TestMethod]
    public void CertificateWithoutPrivateKeyIsRejected()
    {
        using var publicOnly = X509CertificateLoader.LoadCertificate(_RsaCertificate.Value.RawData);

        Assert.ThrowsExactly<ArgumentException>(() => new PdfSignatureOptions(publicOnly));
    } // !CertificateWithoutPrivateKeyIsRejected()


    [TestMethod]
    public void UnsupportedDigestAlgorithmIsRejected()
    {
        var options = new PdfSignatureOptions(_RsaCertificate.Value) { DigestAlgorithm = HashAlgorithmName.MD5 };

        Assert.ThrowsExactly<ArgumentException>(() => _Sign(_HybridPdf(), options));
    } // !UnsupportedDigestAlgorithmIsRejected()


    [TestMethod]
    public void DataThatIsNoPdfIsRejected()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => _Sign(Encoding.ASCII.GetBytes("no pdf"), new PdfSignatureOptions(_RsaCertificate.Value)));
    } // !DataThatIsNoPdfIsRejected()


    [TestMethod]
    public async Task SignPdfAsyncWritesTheSameKindOfFile()
    {
        using var target = new MemoryStream();
        await InvoicePdfProcessor.SignPdfAsync(new MemoryStream(_HybridPdf()), target, new PdfSignatureOptions(_RsaCertificate.Value));

        Assert.IsTrue(_GetSignatures(target.ToArray()).Single().IsIntact);
    } // !SignPdfAsyncWritesTheSameKindOfFile()


    [TestMethod]
    public void SignPdfWithPathsReplacesTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenEInvoice-sign-" + Guid.NewGuid().ToString("N") + ".pdf");
        try
        {
            File.WriteAllBytes(path, _HybridPdf());
            InvoicePdfProcessor.SignPdf(path, path, new PdfSignatureOptions(_RsaCertificate.Value));

            Assert.IsTrue(_GetSignatures(File.ReadAllBytes(path)).Single().IsIntact);
        }
        finally
        {
            File.Delete(path);
        }
    } // !SignPdfWithPathsReplacesTheFile()


    private static byte[] _HybridPdf()
    {
        using var output = new MemoryStream();
        InvoicePdfProcessor.SaveToPdf(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, InvoiceProvider.CreateInvoice());
        return output.ToArray();
    } // !_HybridPdf()


    private static byte[] _Sign(byte[] pdf, PdfSignatureOptions options)
    {
        using var target = new MemoryStream();
        InvoicePdfProcessor.SignPdf(new MemoryStream(pdf), target, options);
        return target.ToArray();
    } // !_Sign()


    private static IReadOnlyList<PdfSignatureInfo> _GetSignatures(byte[] pdf) => InvoicePdfProcessor.GetSignatures(new MemoryStream(pdf));


    /// <summary>The /ByteRange and the DER value of /Contents of the last signature, read from the file text</summary>
    private static (int[] ByteRange, byte[] Contents) _ReadSignatureValue(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var match = Regex.Matches(text, @"/ByteRange\[\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s*\]/Contents<([0-9A-Fa-f]+)>")[^1];
        var byteRange = Enumerable.Range(1, 4).Select(i => int.Parse(match.Groups[i].Value, CultureInfo.InvariantCulture)).ToArray();
        var hex = match.Groups[5].Value;
        var contents = Convert.FromHexString(hex);

        // the value is padded with zero bytes: the DER length tells where it ends
        var reader = new System.Formats.Asn1.AsnReader(contents, System.Formats.Asn1.AsnEncodingRules.BER, new System.Formats.Asn1.AsnReaderOptions());
        var value = reader.ReadEncodedValue().ToArray();
        return (byteRange, value);
    } // !_ReadSignatureValue()


    private static X509Certificate2 _CreateCertificate(bool useEcdsa)
    {
        var subject = new X500DistinguishedName("CN=OpenEInvoice Test Signer, O=OpenEInvoice, C=DE");
        X509Certificate2 certificate;
        if (useEcdsa)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, critical: true));
            certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        }
        else
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, critical: true));
            certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        }

        // a certificate as loaded from a PFX file, the usual case
        using (certificate)
        {
            return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null, X509KeyStorageFlags.EphemeralKeySet);
        }
    } // !_CreateCertificate()
}
