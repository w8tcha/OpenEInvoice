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
using System.Collections.ObjectModel;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Saxon.Api;

namespace OpenEInvoice.Validator;

/// <summary>
/// Which schema and Schematron files apply to a document, and which rule severities are overridden
/// </summary>
internal sealed record ValidationScenario(
    string Name,
    InvoiceSpecification Specification,
    RulePackId Pack,
    string Schema,
    IReadOnlyList<string> Schematron,
    IReadOnlyDictionary<string, FindingSeverity> CustomLevels,
    string? Note = null)
{
    internal const string XRechnungPrefix = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0";
    internal const string PeppolPrefix = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    internal const string En16931 = "urn:cen.eu:en16931:2017";

    private const string CiiSchema = "resources/cii/16b/xsd/CrossIndustryInvoice_100pD16B.xsd";
    private const string UblInvoiceSchema = "resources/ubl/2.1/xsd/maindoc/UBL-Invoice-2.1.xsd";
    private const string UblCreditNoteSchema = "resources/ubl/2.1/xsd/maindoc/UBL-CreditNote-2.1.xsd";
    private const string CenCii = "resources/cii/16b/xsl/EN16931-CII-validation.xsl";
    private const string CenUbl = "resources/ubl/2.1/xsl/EN16931-UBL-validation.xsl";

    private static readonly IReadOnlyDictionary<string, FindingSeverity> _NoCustomLevels = new ReadOnlyDictionary<string, FindingSeverity>(new Dictionary<string, FindingSeverity>());

    private static readonly Dictionary<string, InvoiceSpecification> _FacturXIdentifiers = new(StringComparer.Ordinal)
    {
        ["urn:factur-x.eu:1p0:minimum"] = InvoiceSpecification.FacturXMinimum,
        ["urn:zugferd.de:2p0:minimum"] = InvoiceSpecification.FacturXMinimum,
        ["urn:factur-x.eu:1p0:basicwl"] = InvoiceSpecification.FacturXBasicWL,
        ["urn:zugferd.de:2p0:basicwl"] = InvoiceSpecification.FacturXBasicWL,
        ["urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic"] = InvoiceSpecification.FacturXBasic,
        ["urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic"] = InvoiceSpecification.FacturXBasic,
        ["urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended"] = InvoiceSpecification.FacturXExtended,
        ["urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended"] = InvoiceSpecification.FacturXExtended,
    };

    /// <summary>
    /// Returns the Factur-X scenario for the identifier, or null if it is no Factur-X identifier.
    /// Plain EN 16931 CII counts as the Factur-X EN 16931 profile if the Factur-X pack is installed.
    /// </summary>
    internal static ValidationScenario? SelectFacturX(InvoiceSyntax syntax, string identifier, bool facturXInstalled)
    {
        if (syntax != InvoiceSyntax.Cii)
        {
            return null;
        }

        if (_FacturXIdentifiers.TryGetValue(identifier, out var profile))
        {
            return _FacturX(profile);
        }

        return identifier == En16931 && facturXInstalled ? _FacturX(InvoiceSpecification.FacturXEn16931) : null;
    } // !SelectFacturX()

    /// <summary>
    /// The scenario for documents no configuration matches: EN 16931 rules for other EN 16931 CIUS, else the schema only
    /// </summary>
    internal static ValidationScenario Fallback(InvoiceSyntax syntax, string identifier)
    {
        var schema = syntax switch
        {
            InvoiceSyntax.Cii => CiiSchema,
            InvoiceSyntax.UblCreditNote => UblCreditNoteSchema,
            _ => UblInvoiceSchema
        };

        if (identifier.StartsWith(En16931, StringComparison.Ordinal))
        {
            var note = identifier == En16931
                ? "The Factur-X rule pack is not installed, so the invoice was checked against the CII D16B schema and the EN 16931 rules only, not against the Factur-X EN 16931 profile."
                : $"No rules are available for the specification identifier '{identifier}', so the invoice was checked against the EN 16931 rules only.";
            return new("EN16931 (fallback)", InvoiceSpecification.En16931, RulePackId.XRechnung, schema, [syntax == InvoiceSyntax.Cii ? CenCii : CenUbl], _NoCustomLevels, note);
        }

        var unknownNote = identifier.Length == 0
            ? "The invoice has no specification identifier (BT-24), so only the XML schema was checked."
            : $"No rules are available for the specification identifier '{identifier}', so only the XML schema was checked.";
        return new("XML schema only", InvoiceSpecification.Unknown, RulePackId.XRechnung, schema, [], _NoCustomLevels, unknownNote);
    } // !Fallback()

    private static ValidationScenario _FacturX(InvoiceSpecification profile)
    {
        var (schemaName, schematronName) = profile switch
        {
            InvoiceSpecification.FacturXMinimum => ("MINIMUM", "MINIMUM"),
            InvoiceSpecification.FacturXBasicWL => ("BASICWL", "BASIC-WL"),
            InvoiceSpecification.FacturXBasic => ("BASIC", "BASIC"),
            InvoiceSpecification.FacturXEn16931 => ("EN16931", "EN16931"),
            _ => ("EXTENDED", "EXTENDED")
        };
        return new($"Factur-X 1.10.0 {schematronName}", profile, RulePackId.FacturX,
            $"facturx/Factur-X_1.10.0_{schemaName}.xsd", [$"facturx/FACTUR-X_{schematronName}.xslt"], _NoCustomLevels);
    } // !_FacturX()
}


/// <summary>
/// The scenarios of a KoSIT validator configuration (scenarios.xml): which documents they match,
/// which schema and Schematron files they run, and the severities they override (customLevel)
/// </summary>
internal sealed class KositScenarioSet
{
#pragma warning disable S5332 // an XML namespace name, not a URL that is accessed
    private static readonly XNamespace Ns = "http://www.xoev.de/de/validator/framework/1/scenarios";
#pragma warning restore S5332

    private readonly List<(XPathExecutable Match, ValidationScenario Scenario)> _scenarios = [];

    internal KositScenarioSet(Processor processor, RulePackId pack, string scenariosPath)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(scenariosPath, settings);
        var document = XDocument.Load(reader);

        foreach (var element in document.Root!.Elements(Ns + "scenario"))
        {
            var name = element.Element(Ns + "name")!.Value.Trim();
            var compiler = processor.NewXPathCompiler();
            foreach (var ns in element.Elements(Ns + "namespace"))
            {
                compiler.DeclareNamespace((string)ns.Attribute("prefix")!, ns.Value.Trim());
            }

            var match = compiler.Compile(element.Element(Ns + "match")!.Value.Trim());
            var schema = element.Element(Ns + "validateWithXmlSchema")!.Element(Ns + "resource")!.Element(Ns + "location")!.Value.Trim();
            var schematron = element.Elements(Ns + "validateWithSchematron")
                .Select(s => s.Element(Ns + "resource")!.Element(Ns + "location")!.Value.Trim())
                .ToList();
            var customLevels = (element.Element(Ns + "createReport")?.Elements(Ns + "customLevel") ?? [])
                .ToDictionary(c => c.Value.Trim(), c => _Level((string?)c.Attribute("level")), StringComparer.Ordinal);

            var specification = name.Contains("XRechnung", StringComparison.OrdinalIgnoreCase) ? InvoiceSpecification.XRechnung
                : name.Contains("Peppol", StringComparison.OrdinalIgnoreCase) ? InvoiceSpecification.PeppolBis
                : InvoiceSpecification.En16931;

            _scenarios.Add((match, new ValidationScenario(name, specification, pack, schema, schematron, new ReadOnlyDictionary<string, FindingSeverity>(customLevels))));
        }
    }

    /// <summary>Returns the first scenario whose match expression is true for the document, or null</summary>
    internal ValidationScenario? Select(XdmNode document)
    {
        foreach (var (match, scenario) in _scenarios)
        {
            var selector = match.Load();
            selector.ContextItem = document;
            if (selector.EffectiveBooleanValue())
            {
                return scenario;
            }
        }

        return null;
    } // !Select()

    private static FindingSeverity _Level(string? level)
    {
        return level?.Trim().ToLowerInvariant() switch
        {
            "information" or "info" => FindingSeverity.Information,
            "warning" or "warn" => FindingSeverity.Warning,
            _ => FindingSeverity.Error
        };
    } // !_Level()
}
