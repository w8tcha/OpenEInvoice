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
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using OpenEInvoice.Pdf;
using Saxon.Api;

namespace OpenEInvoice.Validator;

/// <summary>
/// Validates e-invoices (XML or ZUGFeRD / Factur-X PDF) against the XML schema and the official Schematron rules:
/// EN 16931 (CII and UBL), XRechnung 3.0, Peppol BIS Billing 3.0 and the Factur-X / ZUGFeRD profiles.
/// The rules are chosen from the specification identifier (BT-24) of the invoice.
/// A schema error stops the validation, like in the KoSIT validator.
/// </summary>
/// <remarks>
/// The rule packs must be installed in the <see cref="RulePackStore"/> first.
/// Compiled stylesheets and schemas are cached, so create one validator and reuse it; it is thread-safe.
/// </remarks>
public sealed partial class EInvoiceValidator
{
    private const string CiiNamespace = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string RamNamespace = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private const string UblInvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string UblCreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    private const string CbcNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private const string ZugferdOneNamespace = "urn:ferd:CrossIndustryDocument:invoice:1p0";
    private static readonly XNamespace SvrlNamespace = "http://purl.oclc.org/dsdl/svrl";

    private readonly Processor _processor = new(false);
    private readonly ConcurrentDictionary<string, Lazy<XsltExecutable>> _stylesheets = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<XmlSchemaSet>> _schemas = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<KositScenarioSet>> _scenarioSets = new(StringComparer.Ordinal);

    /// <summary>
    /// Uses a <see cref="RulePackStore"/> in <see cref="RulePackStore.DefaultDirectory"/>
    /// </summary>
    public EInvoiceValidator()
        : this(new RulePackStore())
    {
    }

    /// <summary>
    /// Uses the given rule pack store
    /// </summary>
    /// <param name="store">The installed rule packs</param>
    public EInvoiceValidator(RulePackStore store)
    {
        Store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>The installed rule packs</summary>
    public RulePackStore Store { get; }

    /// <summary>The largest document accepted, in bytes. Default 64 MiB.</summary>
    public long MaxDocumentSize { get; init; } = 64L * 1024 * 1024;

    /// <summary>
    /// Validates an XML or PDF file. PDF is recognised by its content, not by the file extension.
    /// </summary>
    /// <param name="path">The file</param>
    /// <param name="cancellationToken">Cancels the validation between steps</param>
    /// <returns>The validation report</returns>
    /// <exception cref="RulePackException">A rule pack the document needs is not installed or was changed</exception>
    public ValidationReport Validate(string path, CancellationToken cancellationToken = default)
    {
        using var stream = File.OpenRead(path);
        return Validate(stream, cancellationToken);
    } // !Validate()

    /// <summary>
    /// Validates an XML document or a PDF, read from the current position of the stream to its end.
    /// PDF is recognised by its content.
    /// </summary>
    /// <param name="stream">The document, readable</param>
    /// <param name="cancellationToken">Cancels the validation between steps</param>
    /// <returns>The validation report</returns>
    /// <exception cref="RulePackException">A rule pack the document needs is not installed or was changed</exception>
    public ValidationReport Validate(Stream stream, CancellationToken cancellationToken = default)
    {
        var bytes = _ReadAll(stream);
        if (_IsPdf(bytes))
        {
            return _ValidatePdf(bytes, cancellationToken);
        }

        return _ValidateXml(bytes, new ValidationReport(), cancellationToken);
    } // !Validate()

    /// <summary>
    /// Validates an XML or PDF file on a worker thread
    /// </summary>
    /// <param name="path">The file</param>
    /// <param name="cancellationToken">Cancels the validation between steps</param>
    /// <returns>The validation report</returns>
    public Task<ValidationReport> ValidateAsync(string path, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Validate(path, cancellationToken), cancellationToken);
    } // !ValidateAsync()

    /// <summary>
    /// Validates an XML document or a PDF on a worker thread
    /// </summary>
    /// <param name="stream">The document, readable</param>
    /// <param name="cancellationToken">Cancels the validation between steps</param>
    /// <returns>The validation report</returns>
    public Task<ValidationReport> ValidateAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Validate(stream, cancellationToken), cancellationToken);
    } // !ValidateAsync()

    private ValidationReport _ValidatePdf(byte[] bytes, CancellationToken cancellationToken)
    {
        var report = new ValidationReport { FromPdf = true };
        byte[]? xml;
        try
        {
            xml = InvoicePdfProcessor.ExtractInvoiceXml(new MemoryStream(bytes, writable: false));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return _Fail(report, "PDF-READ", $"The PDF could not be read: {ex.Message}", "PDF");
        }

        if (xml == null)
        {
            return _Fail(report, "PDF-NO-XML", "The PDF contains no embedded invoice XML (factur-x.xml, zugferd-invoice.xml, xrechnung.xml or zugferd.xml referenced from /AF).", "PDF");
        }

        return _ValidateXml(xml, report, cancellationToken);
    } // !_ValidatePdf()

    private ValidationReport _ValidateXml(byte[] xml, ValidationReport report, CancellationToken cancellationToken)
    {
        XDocument document;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), _SecureReaderSettings());
            document = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            return _Fail(report, "XML", $"The document is not well-formed XML: {ex.Message}", "XML", ex.LineNumber, ex.LinePosition);
        }

        var root = document.Root!;
        report.Syntax = (root.Name.NamespaceName, root.Name.LocalName) switch
        {
            (CiiNamespace, "CrossIndustryInvoice") => InvoiceSyntax.Cii,
            (UblInvoiceNamespace, "Invoice") => InvoiceSyntax.UblInvoice,
            (UblCreditNoteNamespace, "CreditNote") => InvoiceSyntax.UblCreditNote,
            _ => InvoiceSyntax.Unknown
        };

        if (report.Syntax == InvoiceSyntax.Unknown)
        {
            var message = root.Name.NamespaceName == ZugferdOneNamespace
                ? "ZUGFeRD 1.0 is not supported; only CII D16B (ZUGFeRD 2.x, Factur-X, XRechnung) and UBL 2.1 can be validated."
                : $"The root element {{{root.Name.NamespaceName}}}{root.Name.LocalName} is neither a CII CrossIndustryInvoice nor a UBL 2.1 Invoice or CreditNote.";
            report.FindingList.Add(new ValidationFinding { Severity = FindingSeverity.Information, RuleId = "UNSUPPORTED-SYNTAX", Message = message, Step = "Detection" });
            report.Status = ValidationStatus.NotCovered;
            return report;
        }

        report.SpecificationIdentifier = report.Syntax == InvoiceSyntax.Cii
            ? root.Element(XName.Get("ExchangedDocumentContext", CiiNamespace))
                ?.Elements(XName.Get("GuidelineSpecifiedDocumentContextParameter", RamNamespace))
                .Select(e => e.Element(XName.Get("ID", RamNamespace))?.Value)
                .FirstOrDefault(v => v != null)
            : root.Element(XName.Get("CustomizationID", CbcNamespace))?.Value;

        var input = _BuildSaxonDocument(xml);
        var scenario = _SelectScenario(report.Syntax, report.SpecificationIdentifier?.Trim() ?? "", input);
        report.Specification = scenario.Specification;
        report.ScenarioName = scenario.Name;
        if (scenario.Note != null)
        {
            report.FindingList.Add(new ValidationFinding { Severity = FindingSeverity.Information, RuleId = "COVERAGE", Message = scenario.Note, Step = "Detection" });
        }

        var pack = RulePackCatalog.Get(scenario.Pack);

        // 1. XML schema
        cancellationToken.ThrowIfCancellationRequested();
        var schemaPath = Store.GetVerifiedFile(scenario.Pack, scenario.Schema);
        var schemaStep = "XML schema " + Path.GetFileName(schemaPath);
        report.StepList.Add(new ValidationStep(schemaStep, scenario.Pack, pack.Version));
        _ValidateSchema(xml, schemaPath, schemaStep, report);
        if (report.Errors.Any())
        {
            report.Status = ValidationStatus.Invalid;
            return report;
        }

        // 2. Schematron
        foreach (var schematron in scenario.Schematron)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stylesheetPath = Store.GetVerifiedFile(scenario.Pack, schematron);
            var step = "Schematron " + Path.GetFileName(stylesheetPath);
            report.StepList.Add(new ValidationStep(step, scenario.Pack, pack.Version));
            _RunSchematron(input, stylesheetPath, step, scenario, report);
        }

        if (report.Errors.Any())
        {
            report.Status = ValidationStatus.Invalid;
        }
        else
        {
            report.Status = scenario.Specification == InvoiceSpecification.Unknown ? ValidationStatus.NotCovered : ValidationStatus.Valid;
        }

        return report;
    } // !_ValidateXml()

    /// <summary>
    /// Factur-X profiles first, then the scenarios of the KoSIT configurations (XRechnung, EN 16931, Peppol), then the fallback
    /// </summary>
    private ValidationScenario _SelectScenario(InvoiceSyntax syntax, string identifier, XdmNode input)
    {
        var facturX = ValidationScenario.SelectFacturX(syntax, identifier, Store.IsInstalled(RulePackId.FacturX));
        if (facturX != null)
        {
            return facturX;
        }

        // Peppol is only required for Peppol invoices; the XRechnung pack is the base for everything else
        var peppolRequired = identifier.StartsWith(ValidationScenario.PeppolPrefix, StringComparison.Ordinal);
        foreach (var pack in new[] { RulePackId.XRechnung, RulePackId.PeppolBis })
        {
            if (pack == RulePackId.PeppolBis && !peppolRequired && !Store.IsInstalled(pack))
            {
                continue;
            }

            var scenarios = _GetScenarios(pack);
            var scenario = scenarios.Select(input);
            if (scenario != null)
            {
                return scenario;
            }
        }

        return ValidationScenario.Fallback(syntax, identifier);
    } // !_SelectScenario()

    private KositScenarioSet _GetScenarios(RulePackId pack)
    {
        var path = Store.GetVerifiedFile(pack, "scenarios.xml");
        return _scenarioSets.GetOrAdd(path, p => new Lazy<KositScenarioSet>(() => new KositScenarioSet(_processor, pack, p), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    } // !_GetScenarios()

    private void _ValidateSchema(byte[] xml, string schemaPath, string step, ValidationReport report)
    {
        var schemaSet = _schemas.GetOrAdd(schemaPath, p => new Lazy<XmlSchemaSet>(() => _LoadSchema(p), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        var settings = _SecureReaderSettings();
        settings.ValidationType = ValidationType.Schema;
        settings.Schemas = schemaSet;
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity != XmlSeverityType.Error)
            {
                return;
            }

            report.FindingList.Add(new ValidationFinding
            {
                Severity = FindingSeverity.Error,
                RuleId = "XSD",
                Message = e.Message,
                Line = e.Exception?.LineNumber,
                Column = e.Exception?.LinePosition,
                Step = step
            });
        };

        using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), settings);
        while (reader.Read())
        {
            // the handler collects the errors
        }
    } // !_ValidateSchema()

    private XmlSchemaSet _LoadSchema(string schemaPath)
    {
        var resolver = new PackFileResolver(Path.GetDirectoryName(Path.GetDirectoryName(schemaPath))!);
        var set = new XmlSchemaSet { XmlResolver = resolver };
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, MaxCharactersFromEntities = 1024 * 1024, XmlResolver = resolver };

        // XmlSchemaSet reads imported schemas with DTDs prohibited, but the W3C xmldsig schema of UBL has an internal DTD subset.
        // Load such schemas first, so the import finds them; they are hash-pinned and resolved only inside the pack.
        foreach (var file in System.IO.Directory.EnumerateFiles(resolver.Root, "*.xsd", SearchOption.AllDirectories))
        {
            if (File.ReadAllText(file).Contains("<!DOCTYPE", StringComparison.Ordinal))
            {
                using var dtdReader = XmlReader.Create(file, settings);
                set.Add(null, dtdReader);
            }
        }

        using (var reader = XmlReader.Create(schemaPath, settings))
        {
            set.Add(null, reader);
        }

        set.Compile();
        return set;
    } // !_LoadSchema()

    private XdmNode _BuildSaxonDocument(byte[] xml)
    {
        var builder = _processor.NewDocumentBuilder();
        builder.BaseUri = new Uri("urn:openeinvoice:invoice");
        using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), _SecureReaderSettings());
        return builder.Build(reader);
    } // !_BuildSaxonDocument()

    private void _RunSchematron(XdmNode input, string stylesheetPath, string step, ValidationScenario scenario, ValidationReport report)
    {
        var executable = _stylesheets.GetOrAdd(stylesheetPath, p => new Lazy<XsltExecutable>(() => _Compile(p), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        var transformer = executable.Load30();
        transformer.GlobalContextItem = input;
        var destination = new XdmDestination();
        try
        {
            transformer.ApplyTemplates(input, destination);
        }
#if NETFRAMEWORK
        catch (DynamicError ex)
#else
        catch (SaxonApiException ex)
#endif
        {
            report.FindingList.Add(new ValidationFinding
            {
                Severity = FindingSeverity.Error,
                RuleId = "SCHEMATRON-ERROR",
                Message = $"The rules could not be run on this document: {ex.Message}",
                Step = step
            });
            return;
        }

        var svrl = XDocument.Parse(destination.XdmNode.OuterXml);
        foreach (var element in svrl.Descendants())
        {
            var isAssert = element.Name == SvrlNamespace + "failed-assert";
            if (!isAssert && element.Name != SvrlNamespace + "successful-report")
            {
                continue;
            }

            var text = _Normalize(element.Element(SvrlNamespace + "text")?.Value ?? "");
            var id = (string?)element.Attribute("id");
            if (string.IsNullOrWhiteSpace(id))
            {
                var match = RuleIdInText().Match(text);
                id = match.Success ? match.Groups[1].Value : "";
            }

            id = id?.Trim() ?? "";
            var severity = scenario.CustomLevels.TryGetValue(id, out var customLevel) ? customLevel : _Severity((string?)element.Attribute("flag"));

            report.FindingList.Add(new ValidationFinding
            {
                Severity = severity,
                RuleId = id,
                Message = text,
                Location = (string?)element.Attribute("location"),
                Test = (string?)element.Attribute("test"),
                Step = step
            });
        }
    } // !_RunSchematron()

    private XsltExecutable _Compile(string stylesheetPath)
    {
        var compiler = _processor.NewXsltCompiler();
        var uri = new Uri(stylesheetPath);
        compiler.BaseUri = uri;
        using var stream = File.OpenRead(stylesheetPath);
#if NETFRAMEWORK
        return compiler.Compile(stream);
#else
        return compiler.Compile(stream, uri);
#endif
    } // !_Compile()

    private static FindingSeverity _Severity(string? flag)
    {
        return flag?.Trim().ToLowerInvariant() switch
        {
            "warning" or "warn" => FindingSeverity.Warning,
            "information" or "info" => FindingSeverity.Information,
            _ => FindingSeverity.Error
        };
    } // !_Severity()

    private static string _Normalize(string text) => Whitespace().Replace(text, " ").Trim();

    private static ValidationReport _Fail(ValidationReport report, string ruleId, string message, string step, int? line = null, int? column = null)
    {
        report.FindingList.Add(new ValidationFinding { Severity = FindingSeverity.Error, RuleId = ruleId, Message = message, Step = step, Line = line, Column = column });
        report.Status = ValidationStatus.Invalid;
        return report;
    } // !_Fail()

    private static XmlReaderSettings _SecureReaderSettings()
    {
        return new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 0,
            CloseInput = true
        };
    } // !_SecureReaderSettings()

    private byte[] _ReadAll(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxDocumentSize)
            {
                throw new InvalidDataException($"The document is larger than {MaxDocumentSize} bytes");
            }
        }

        return buffer.ToArray();
    } // !_ReadAll()

    private static bool _IsPdf(byte[] bytes)
    {
        // the header may be preceded by up to 1024 bytes of junk (PDF 32000-1, annex H)
        var limit = Math.Min(bytes.Length, 1024 + 5);
        var marker = "%PDF-"u8;
        return bytes.AsSpan(0, limit).IndexOf(marker) >= 0;
    } // !_IsPdf()

#if NET7_0_OR_GREATER
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
#else
    private static Regex Whitespace() => WhitespaceRegex;
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled, Regex.InfiniteMatchTimeout);
#endif

#if NET7_0_OR_GREATER
    [GeneratedRegex(@"^\[([A-Za-z0-9\-_.]+)\]")]
    private static partial Regex RuleIdInText();
#else
    private static Regex RuleIdInText() => RuleIdInTextRegex;
    private static readonly Regex RuleIdInTextRegex = new(@"^\[([A-Za-z0-9\-_.]+)\]", RegexOptions.Compiled, Regex.InfiniteMatchTimeout);
#endif

    /// <summary>
    /// Resolves schema includes and imports only inside the rule pack
    /// </summary>
    private sealed class PackFileResolver(string root) : XmlUrlResolver
    {
        public string Root { get; } = Path.GetFullPath(root);

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (!absoluteUri.IsFile || !Path.GetFullPath(absoluteUri.LocalPath).StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            {
                throw new XmlException($"The schema refers to {absoluteUri}, which is outside the rule pack");
            }

            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }
    }
}
