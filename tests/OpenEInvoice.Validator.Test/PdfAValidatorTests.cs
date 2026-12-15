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

using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

using OpenEInvoice.Pdf;
using OpenEInvoice.Test;

namespace OpenEInvoice.Validator.Test;

[TestClass]
public class PdfAValidatorTests
{
    private static readonly PdfAValidator _BuiltInOnly = new(new PdfAValidatorOptions { UseVeraPdf = false });

    private static string _PdfTestFile(string name) => Path.Combine(TestSetup.RepositoryRoot, "tests", "OpenEInvoice.Pdf.Test", name);

    private static byte[] _HybridPdf(Profile profile = Profile.Comfort)
    {
        using var source = File.OpenRead(_PdfTestFile("dummy.pdf"));
        using var output = new MemoryStream();
        InvoicePdfProcessor.SaveToPdf(output, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII, source, InvoiceProvider.CreateInvoice());
        return output.ToArray();
    }

    [TestMethod]
    [DataRow(Profile.Minimum, "MINIMUM", "factur-x.xml")]
    [DataRow(Profile.Comfort, "EN 16931", "factur-x.xml")]
    [DataRow(Profile.Extended, "EXTENDED", "factur-x.xml")]
    [DataRow(Profile.XRechnung, "XRECHNUNG", "xrechnung.xml")]
    public async Task HybridPdfWrittenByOpenEInvoicePassesTheBuiltInChecks(Profile profile, string level, string fileName)
    {
        var report = await _BuiltInOnly.ValidateAsync(new MemoryStream(_HybridPdf(profile)));

        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Findings));
        Assert.IsEmpty(report.Warnings, string.Join(Environment.NewLine, report.Warnings));
        Assert.AreEqual(3, report.PdfAPart);
        Assert.AreEqual("B", report.PdfAConformance);
        Assert.AreEqual(level, report.InvoiceConformanceLevel);
        Assert.AreEqual(fileName, report.InvoiceFileName);
        Assert.AreEqual(VeraPdfOutcome.NotRun, report.VeraPdf);
    }

    [TestMethod]
    public async Task OfficialSamplesPassTheBuiltInChecks()
    {
        var files = Directory.EnumerateFiles(Path.Combine(TestSetup.RepositoryRoot, "documentation", "zugferd26en", "Examples"), "*.pdf", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(TestSetup.RepositoryRoot, "demodata", "zugferd23"), "*.pdf"))
            .ToList();
        Assert.IsNotEmpty(files);

        foreach (var file in files)
        {
            var report = await _BuiltInOnly.ValidateAsync(file);
            Assert.IsTrue(report.IsValid, file + Environment.NewLine + string.Join(Environment.NewLine, report.Errors));
        }
    }

    [TestMethod]
    public async Task PlainPdfIsNoHybridInvoice()
    {
        var report = await _BuiltInOnly.ValidateAsync(_PdfTestFile("dummy.pdf"));

        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        var ids = report.Errors.Select(e => e.RuleId).ToList();
        CollectionAssert.Contains(ids, "FX-AF");
        Assert.IsTrue(ids.Contains("PDFA-ID") || ids.Contains("PDFA-XMP"), string.Join(", ", ids));
    }

    [TestMethod]
    public async Task ConformanceLevelMustMatchTheXml()
    {
        // same length, so the cross-reference offsets stay valid
        var pdf = Encoding.Latin1.GetString(_HybridPdf(Profile.Comfort))
            .Replace("<fx:ConformanceLevel>EN 16931</fx:ConformanceLevel>", "<fx:ConformanceLevel>EXTENDED</fx:ConformanceLevel>");

        var report = await _BuiltInOnly.ValidateAsync(new MemoryStream(Encoding.Latin1.GetBytes(pdf)));

        Assert.AreEqual("EXTENDED", report.InvoiceConformanceLevel);
        var error = report.Errors.Single();
        Assert.AreEqual("FX-XMP-CONFORMANCE", error.RuleId);
        Assert.Contains("urn:cen.eu:en16931:2017", error.Message);
    }

    [TestMethod]
    public async Task FontsThatAreNotEmbeddedAreReported()
    {
        var report = await _BuiltInOnly.ValidateAsync(_PdfTestFile("not-embedded.pdf"));
        var fonts = report.Errors.Where(e => e.RuleId == "PDFA-FONT").ToList();
        Assert.IsNotEmpty(fonts, string.Join(Environment.NewLine, report.Findings));
        Assert.Contains("is not embedded", fonts[0].Message);
    }

    [TestMethod]
    public async Task EncryptedPdfIsRejected()
    {
        var report = await _BuiltInOnly.ValidateAsync(_PdfTestFile("PDFWithPassword.pdf"));
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual("PDF-ENCRYPTED", report.Errors.First().RuleId);
    }

    [TestMethod]
    public async Task NonPdfIsRejected()
    {
        var report = await _BuiltInOnly.ValidateAsync(new MemoryStream([.. "<Invoice/>"u8]));
        Assert.AreEqual("PDF-READ", report.Errors.Single().RuleId);
    }

    [TestMethod]
    public async Task MissingVeraPdfIsReported()
    {
        var missing = Path.Combine(Path.GetTempPath(), "no-such-verapdf-" + Guid.NewGuid().ToString("N"));

        var optional = await new PdfAValidator(new PdfAValidatorOptions { VeraPdfPath = missing }).ValidateAsync(new MemoryStream(_HybridPdf()));
        Assert.IsTrue(optional.IsValid);
        Assert.AreEqual(FindingSeverity.Information, optional.Findings.Single(f => f.RuleId == "VERAPDF-MISSING").Severity);

        var required = await new PdfAValidator(new PdfAValidatorOptions { VeraPdfPath = missing, RequireVeraPdf = true }).ValidateAsync(new MemoryStream(_HybridPdf()));
        Assert.IsFalse(required.IsValid);
        Assert.AreEqual("VERAPDF-MISSING", required.Errors.Single().RuleId);
    }

    [TestMethod]
    public async Task VeraPdfCompliantReportIsRead()
    {
        var report = await _WithFakeVeraPdf(CompliantReport, 0);

        Assert.AreEqual(VeraPdfOutcome.Compliant, report.VeraPdf);
        Assert.AreEqual("PDF/A-3B validation profile", report.VeraPdfProfile);
        Assert.AreEqual("1.30.4", report.VeraPdfVersion);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Findings));
    }

    [TestMethod]
    public async Task VeraPdfFailedRulesBecomeFindings()
    {
        var report = await _WithFakeVeraPdf(NonCompliantReport, 1);

        Assert.AreEqual(VeraPdfOutcome.NotCompliant, report.VeraPdf);
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        var finding = report.Errors.Single(f => f.Step == "veraPDF");
        Assert.AreEqual("6.2.11.4.1-1", finding.RuleId);
        Assert.Contains("ISO 19005-3:2012 6.2.11.4.1", finding.Message);
        Assert.Contains("font programs", finding.Message);
        Assert.Contains("(2 occurrences)", finding.Message);
        Assert.AreEqual("root/document[0]/pages[0](3 0 obj PDPage)/contentStream[0]/operators[2]/font[0](Arial)", finding.Location);
        Assert.AreEqual("fontFile_size == 1", finding.Test);
    }

    [TestMethod]
    public async Task VeraPdfParseErrorIsAWarningUnlessRequired()
    {
        var report = await _WithFakeVeraPdf("", 7);
        Assert.AreEqual(VeraPdfOutcome.Failed, report.VeraPdf);
        Assert.IsTrue(report.IsValid);
        Assert.AreEqual(FindingSeverity.Warning, report.Findings.Single(f => f.RuleId == "VERAPDF-FAILED").Severity);
    }

    /// <summary>
    /// Runs the validator with a script in place of veraPDF that prints the given report and ends with the given exit code
    /// </summary>
    private static async Task<PdfAReport> _WithFakeVeraPdf(string reportXml, int exitCode)
    {
        var folder = Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "verapdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "report.xml"), reportXml);
            string script;
            if (OperatingSystem.IsWindows())
            {
                script = Path.Combine(folder, "verapdf.cmd");
                await File.WriteAllTextAsync(script, $"@type \"%~dp0report.xml\"\r\n@exit /b {exitCode}\r\n");
            }
            else
            {
                script = Path.Combine(folder, "verapdf");
                await File.WriteAllTextAsync(script, $"#!/bin/sh\ncat \"$(dirname \"$0\")/report.xml\"\nexit {exitCode}\n");
#if NET
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#endif
            }

            var validator = new PdfAValidator(new PdfAValidatorOptions { VeraPdfPath = script });
            return await validator.ValidateAsync(new MemoryStream(_HybridPdf()));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // shape of the veraPDF machine readable report, see https://docs.verapdf.org/cli/validation/
    private const string CompliantReport = """
        <?xml version="1.0" encoding="utf-8"?>
        <report>
          <buildInformation>
            <releaseDetails id="core" version="1.30.4" buildDate="2026-10-01T00:00:00Z"></releaseDetails>
          </buildInformation>
          <jobs>
            <job>
              <item size="12345"><name>invoice.pdf</name></item>
              <validationReport jobEndStatus="normal" profileName="PDF/A-3B validation profile" statement="PDF file is compliant with Validation Profile requirements." isCompliant="true">
                <details passedRules="146" failedRules="0" passedChecks="1200" failedChecks="0"></details>
              </validationReport>
            </job>
          </jobs>
        </report>
        """;

    private const string NonCompliantReport = """
        <?xml version="1.0" encoding="utf-8"?>
        <report>
          <buildInformation>
            <releaseDetails id="core" version="1.30.4" buildDate="2026-10-01T00:00:00Z"></releaseDetails>
          </buildInformation>
          <jobs>
            <job>
              <item size="12345"><name>invoice.pdf</name></item>
              <validationReport jobEndStatus="normal" profileName="PDF/A-3B validation profile" statement="PDF file is not compliant with Validation Profile requirements." isCompliant="false">
                <details passedRules="145" failedRules="1" passedChecks="1198" failedChecks="2">
                  <rule specification="ISO 19005-3:2012" clause="6.2.11.4.1" testNumber="1" status="failed" passedChecks="0" failedChecks="2">
                    <description>The font programs for all fonts used for rendering within a conforming file shall be embedded within that file, as defined in ISO 32000-1:2008, 9.9.</description>
                    <object>PDFont</object>
                    <test>fontFile_size == 1</test>
                    <check status="failed">
                      <context>root/document[0]/pages[0](3 0 obj PDPage)/contentStream[0]/operators[2]/font[0](Arial)</context>
                    </check>
                  </rule>
                </details>
              </validationReport>
            </job>
          </jobs>
        </report>
        """;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SignedHybridPdfStillPassesTheBuiltInChecks(bool useEcdsa)
    {
        using var certificate = _CreateSigningCertificate(useEcdsa);
        using var signed = new MemoryStream();
        await InvoicePdfProcessor.SignPdfAsync(new MemoryStream(_HybridPdf()), signed, new PdfSignatureOptions(certificate) { Reason = "Invoice approved" });

        var report = await _BuiltInOnly.ValidateAsync(new MemoryStream(signed.ToArray()));
        var signature = InvoicePdfProcessor.GetSignatures(new MemoryStream(signed.ToArray())).Single();

        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Findings));
        Assert.IsEmpty(report.Warnings, string.Join(Environment.NewLine, report.Warnings));
        Assert.AreEqual(3, report.PdfAPart);
        Assert.IsTrue(signature.IsIntact);
        Assert.IsTrue(signature.CoversWholeFile);

        // PAdES forbids the signing-time attribute; .NET Framework must not add it either
        var text = Encoding.GetEncoding(28591).GetString(signed.ToArray());
        var hex = Regex.Match(text, "/Contents<([0-9A-F]+)>").Groups[1].Value;
        var padded = Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
        // the value is padded with zero bytes: the DER length (long form, 2 or 3 bytes for a CMS) tells where it ends
        var lengthBytes = padded[1] & 0x7F;
        var length = padded.Skip(2).Take(lengthBytes).Aggregate(0, (total, b) => (total << 8) | b);
        var der = padded.Take(2 + lengthBytes + length).ToArray();
        var cms = new SignedCms();
        cms.Decode(der);
        var attributes = cms.SignerInfos[0].SignedAttributes.Cast<CryptographicAttributeObject>().Select(a => a.Oid.Value).ToList();
        CollectionAssert.Contains(attributes, "1.2.840.113549.1.9.16.2.47");
        CollectionAssert.DoesNotContain(attributes, "1.2.840.113549.1.9.5");
    }

    /// <summary>A self-signed certificate as loaded from a PFX file; also on .NET Framework, where SignedCms is the one of System.Security</summary>
    private static X509Certificate2 _CreateSigningCertificate(bool useEcdsa)
    {
        var subject = new X500DistinguishedName("CN=OpenEInvoice Test Signer");
        X509Certificate2 created;
        if (useEcdsa)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            created = new CertificateRequest(subject, key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        }
        else
        {
            using var key = RSA.Create(2048);
            created = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        }

        using (created)
        {
#pragma warning disable SYSLIB0057 // X509CertificateLoader is not available on .NET Framework
            return new X509Certificate2(created.Export(X509ContentType.Pfx), (string?)null, X509KeyStorageFlags.EphemeralKeySet);
#pragma warning restore SYSLIB0057
        }
    }
}
