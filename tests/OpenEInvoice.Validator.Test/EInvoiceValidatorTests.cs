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
using OpenEInvoice.Pdf;
using OpenEInvoice.Test;

namespace OpenEInvoice.Validator.Test;

[TestClass]
public class EInvoiceValidatorTests
{
    private static string _Documentation(params string[] parts) => Path.Combine([TestSetup.RepositoryRoot, "documentation", .. parts]);

    [TestMethod]
    public void XRechnungTestSuiteIsValid()
    {
        var failures = new List<string>();
        var count = 0;
        foreach (var (name, content) in TestSetup.TestSuiteInstances())
        {
            count++;
            var report = TestSetup.Validator.Validate(new MemoryStream(content));
            if (!report.IsValid || report.Specification != InvoiceSpecification.XRechnung)
            {
                failures.Add($"{name}: {report} {string.Join(" | ", report.Errors)}");
            }
        }

        Assert.AreEqual(86, count);
        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void XRechnungReportDescribesTheRun()
    {
        var (_, content) = TestSetup.TestSuiteInstances().First(i => i.Name.EndsWith("01.01a-INVOICE_uncefact.xml", StringComparison.Ordinal));
        var report = TestSetup.Validator.Validate(new MemoryStream(content));

        Assert.AreEqual(ValidationStatus.Valid, report.Status);
        Assert.AreEqual(InvoiceSyntax.Cii, report.Syntax);
        Assert.AreEqual("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", report.SpecificationIdentifier);
        Assert.IsFalse(report.FromPdf);
        CollectionAssert.AreEqual(
            new[] { "XML schema CrossIndustryInvoice_100pD16B.xsd", "Schematron EN16931-CII-validation.xsl", "Schematron XRechnung-CII-validation.xsl" },
            report.Steps.Select(s => s.Name).ToArray());
    }

    [TestMethod]
    public void BrokenXRechnungReportsTheRules()
    {
        var (_, content) = TestSetup.TestSuiteInstances().First(i => i.Name.EndsWith("01.01a-INVOICE_ubl.xml", StringComparison.Ordinal));
        var xml = Encoding.UTF8.GetString(content);

        // drop the buyer reference (BR-DE-15) and break the payable amount (BR-CO-16)
        xml = System.Text.RegularExpressions.Regex.Replace(xml, @"<cbc:BuyerReference>[^<]*</cbc:BuyerReference>", "");
        xml = System.Text.RegularExpressions.Regex.Replace(xml, @"(<cbc:PayableAmount currencyID=""EUR"">)[^<]*", "${1}1.00");

        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual(InvoiceSyntax.UblInvoice, report.Syntax);
        var ruleIds = report.Errors.Select(e => e.RuleId).ToList();
        CollectionAssert.Contains(ruleIds, "BR-DE-15");
        CollectionAssert.Contains(ruleIds, "BR-CO-16");
        var finding = report.Errors.First(e => e.RuleId == "BR-DE-15");
        Assert.AreEqual("Schematron XRechnung-UBL-validation.xsl", finding.Step);
        Assert.IsFalse(string.IsNullOrEmpty(finding.Location));
        Assert.IsFalse(string.IsNullOrEmpty(finding.Test));
        StringAssert.Contains(finding.Message, "BT-10");
    }

    [TestMethod]
    public void SchemaErrorStopsTheValidation()
    {
        var (_, content) = TestSetup.TestSuiteInstances().First(i => i.Name.EndsWith("01.01a-INVOICE_ubl.xml", StringComparison.Ordinal));
        var xml = Encoding.UTF8.GetString(content).Replace("<cbc:IssueDate>", "<cbc:Unknown>x</cbc:Unknown><cbc:IssueDate>");

        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.HasCount(1, report.Steps);
        var error = report.Errors.First();
        Assert.AreEqual("XSD", error.RuleId);
        Assert.IsNotNull(error.Line);
    }

    [TestMethod]
    public void MalformedXmlIsInvalid()
    {
        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes("<Invoice><unclosed></Invoice>")));
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual("XML", report.Errors.Single().RuleId);
    }

    [TestMethod]
    public void DtdIsRejected()
    {
        const string xml = """<?xml version="1.0"?><!DOCTYPE r [<!ENTITY x SYSTEM "file:///c:/windows/win.ini">]><r>&x;</r>""";
        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual("XML", report.Errors.Single().RuleId);
    }

    [TestMethod]
    public void ZugferdOneIsNotCovered()
    {
        var path = _Documentation("zugferd10", "Beispiele", "ZUGFeRD-invoice.xml");
        var report = TestSetup.Validator.Validate(path);
        Assert.AreEqual(ValidationStatus.NotCovered, report.Status);
        Assert.AreEqual(InvoiceSyntax.Unknown, report.Syntax);
        StringAssert.Contains(report.Findings.Single().Message, "ZUGFeRD 1.0");
    }

    [TestMethod]
    public void FacturXExamplesAreValid()
    {
        var xml = _Documentation("zugferd26en", "Examples", "3. EN16931", "Facture_F20260023-LE_FOURNISSEUR-POUR-LE_CLIENT_EN16931_FX_CII_Commentee.xml");
        var report = TestSetup.Validator.Validate(xml);
        Assert.AreEqual(InvoiceSpecification.FacturXEn16931, report.Specification);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));

        foreach (var pdf in Directory.EnumerateFiles(_Documentation("zugferd26en", "Examples"), "*.pdf", SearchOption.AllDirectories))
        {
            var pdfReport = TestSetup.Validator.Validate(pdf);
            Assert.IsTrue(pdfReport.FromPdf, pdf);
            Assert.IsTrue(pdfReport.IsValid, pdf + Environment.NewLine + string.Join(Environment.NewLine, pdfReport.Errors));
            Assert.AreEqual(RulePackId.FacturX, pdfReport.Steps[0].Pack, pdf);
        }
    }

    [TestMethod]
    public void FacturXMinimumIsChecked()
    {
        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(RulePackStoreTests._MinimumInvoice())));
        Assert.AreEqual(InvoiceSpecification.FacturXMinimum, report.Specification);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));

        var broken = RulePackStoreTests._MinimumInvoice().Replace("<ram:TypeCode>380</ram:TypeCode>", "<ram:TypeCode>999</ram:TypeCode>");
        var brokenReport = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(broken)));
        Assert.AreEqual(ValidationStatus.Invalid, brokenReport.Status);
        Assert.AreEqual("Schematron FACTUR-X_MINIMUM.xslt", brokenReport.Errors.First().Step);
    }

    [TestMethod]
    public void PdfWithoutInvoiceIsInvalid()
    {
        using var pdf = new MemoryStream();
        using (var document = new PdfSharp.Pdf.PdfDocument())
        {
            document.AddPage();
            document.Save(pdf, closeStream: false);
        }

        pdf.Position = 0;
        var report = TestSetup.Validator.Validate(pdf);
        Assert.IsTrue(report.FromPdf);
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual("PDF-NO-XML", report.Errors.Single().RuleId);
    }

    [TestMethod]
    public void BrokenPdfIsInvalid()
    {
        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7\nthis is not a pdf")));
        Assert.AreEqual(ValidationStatus.Invalid, report.Status);
        Assert.AreEqual("PDF-READ", report.Errors.Single().RuleId);
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDFormats.UBL)]
    public void XRechnungWrittenByOpenEInvoiceIsValid(ZUGFeRDFormats format)
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        using var stream = new MemoryStream();
        descriptor.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, format);
        stream.Position = 0;

        var report = TestSetup.Validator.Validate(stream);

        Assert.AreEqual(InvoiceSpecification.XRechnung, report.Specification);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));
    }

    [TestMethod]
    [DataRow(Profile.Basic, InvoiceSpecification.FacturXBasic)]
    [DataRow(Profile.Comfort, InvoiceSpecification.FacturXEn16931)]
    [DataRow(Profile.Extended, InvoiceSpecification.FacturXExtended)]
    public void FacturXWrittenByOpenEInvoiceIsValid(Profile profile, InvoiceSpecification expected)
    {
        var descriptor = InvoiceProvider.CreateInvoice();
        using var stream = new MemoryStream();
        descriptor.Save(stream, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        stream.Position = 0;

        var report = TestSetup.Validator.Validate(stream);

        Assert.AreEqual(expected, report.Specification);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));
    }

    [TestMethod]
    public void PeppolWrittenByOpenEInvoiceIsValid()
    {
        if (TestSetup.PeppolUnavailableReason != null)
        {
            Assert.Inconclusive("Peppol rule pack could not be downloaded: " + TestSetup.PeppolUnavailableReason);
        }

        var descriptor = InvoiceProvider.CreateInvoice();
        using var stream = new MemoryStream();
        descriptor.Save(stream, ZUGFeRDVersion.Version23, Profile.Peppol, ZUGFeRDFormats.UBL);
        stream.Position = 0;

        var report = TestSetup.Validator.Validate(stream);

        Assert.AreEqual(InvoiceSpecification.PeppolBis, report.Specification);
        Assert.AreEqual(RulePackId.PeppolBis, report.Steps[0].Pack);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));
    }

    [TestMethod]
    [DataRow(Profile.XRechnung, false)]
    [DataRow(Profile.Comfort, false)]
    [DataRow(Profile.Extended, true)]
    public void SellerContactPointIsWrittenOnce(Profile profile, bool departmentExpected)
    {
        // the sample seller contact has a name and a department; both are BT-41 in CII (CII-SR-465)
        var descriptor = InvoiceProvider.CreateInvoice();
        using var stream = new MemoryStream();
        descriptor.Save(stream, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        var xml = Encoding.UTF8.GetString(stream.ToArray());
        stream.Position = 0;

        var report = TestSetup.Validator.Validate(stream);

        Assert.AreEqual(departmentExpected, xml.Contains("<ram:DepartmentName>Muster-Einkauf</ram:DepartmentName>", StringComparison.Ordinal));
        Assert.IsFalse(report.Findings.Any(f => f.RuleId == "CII-SR-465"), string.Join(Environment.NewLine, report.Findings));
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));
    }

    [TestMethod]
    public void UnknownSpecificationIsSchemaCheckedOnly()
    {
        var (_, content) = TestSetup.TestSuiteInstances().First(i => i.Name.EndsWith("01.01a-INVOICE_ubl.xml", StringComparison.Ordinal));
        var xml = System.Text.RegularExpressions.Regex.Replace(Encoding.UTF8.GetString(content), @"<cbc:CustomizationID>[^<]*</cbc:CustomizationID>", "<cbc:CustomizationID>urn:example:other</cbc:CustomizationID>");

        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        Assert.AreEqual(ValidationStatus.NotCovered, report.Status);
        Assert.AreEqual(InvoiceSpecification.Unknown, report.Specification);
        Assert.HasCount(1, report.Steps);
        Assert.AreEqual("COVERAGE", report.Findings.Single().RuleId);
    }

    [TestMethod]
    public void OtherCiusIsCheckedAgainstEn16931()
    {
        var (_, content) = TestSetup.TestSuiteInstances().First(i => i.Name.EndsWith("01.01a-INVOICE_ubl.xml", StringComparison.Ordinal));
        var xml = System.Text.RegularExpressions.Regex.Replace(Encoding.UTF8.GetString(content), @"<cbc:CustomizationID>[^<]*</cbc:CustomizationID>", "<cbc:CustomizationID>urn:cen.eu:en16931:2017#compliant#urn:example:cius</cbc:CustomizationID>");

        var report = TestSetup.Validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        Assert.AreEqual(InvoiceSpecification.En16931, report.Specification);
        Assert.IsTrue(report.IsValid, string.Join(Environment.NewLine, report.Errors));
        Assert.HasCount(2, report.Steps);
    }

    [TestMethod]
    public async Task ValidatorIsThreadSafe()
    {
        var instances = TestSetup.TestSuiteInstances().Take(12).ToList();
        var reports = await Task.WhenAll(instances.Select(i => TestSetup.Validator.ValidateAsync(new MemoryStream(i.Content))));
        Assert.IsTrue(reports.All(r => r.IsValid));
    }

    [TestMethod]
    public void ExtractInvoiceXmlReturnsTheEmbeddedFile()
    {
        var pdf = Directory.EnumerateFiles(_Documentation("zugferd26en", "Examples"), "*.pdf", SearchOption.AllDirectories).First();
        using var stream = File.OpenRead(pdf);
        var xml = InvoicePdfProcessor.ExtractInvoiceXml(stream);
        Assert.IsNotNull(xml);
        StringAssert.Contains(Encoding.UTF8.GetString(xml), "CrossIndustryInvoice");
    }
}
