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

using System.Collections.Generic;
using System.Linq;

namespace OpenEInvoice.Validator;

/// <summary>
/// The overall result of a validation
/// </summary>
public enum ValidationStatus
{
    /// <summary>The document passed the schema and all rules that apply to it; there may be warnings</summary>
    Valid,

    /// <summary>The document failed the schema or at least one rule with the level error or fatal, or could not be read</summary>
    Invalid,

    /// <summary>The document passed the schema, but no business rules are available for its specification identifier</summary>
    NotCovered
}


/// <summary>
/// The severity of a finding
/// </summary>
public enum FindingSeverity
{
    /// <summary>A hint (Schematron flag information)</summary>
    Information,

    /// <summary>A warning; the document is still valid (Schematron flag warning)</summary>
    Warning,

    /// <summary>An error; the document is invalid (schema error, Schematron flag fatal or error)</summary>
    Error
}


/// <summary>
/// The syntax of the validated XML
/// </summary>
public enum InvoiceSyntax
{
    /// <summary>Not an invoice syntax the validator knows</summary>
    Unknown,

    /// <summary>UN/CEFACT Cross Industry Invoice (ZUGFeRD 2.x, Factur-X, XRechnung CII)</summary>
    Cii,

    /// <summary>UBL 2.1 Invoice</summary>
    UblInvoice,

    /// <summary>UBL 2.1 CreditNote</summary>
    UblCreditNote
}


/// <summary>
/// The specification the document was checked against, detected from its specification identifier (BT-24)
/// </summary>
public enum InvoiceSpecification
{
    /// <summary>No rules are available for the specification identifier; only the schema was checked</summary>
    Unknown,

    /// <summary>EN 16931 core rules only (plain EN 16931, or a CIUS whose own rules are not available)</summary>
    En16931,

    /// <summary>XRechnung 3.0 (also the extension and CVD)</summary>
    XRechnung,

    /// <summary>Peppol BIS Billing 3.0</summary>
    PeppolBis,

    /// <summary>Factur-X / ZUGFeRD MINIMUM</summary>
    FacturXMinimum,

    /// <summary>Factur-X / ZUGFeRD BASIC WL</summary>
    FacturXBasicWL,

    /// <summary>Factur-X / ZUGFeRD BASIC</summary>
    FacturXBasic,

    /// <summary>Factur-X / ZUGFeRD EN 16931 (COMFORT)</summary>
    FacturXEn16931,

    /// <summary>Factur-X / ZUGFeRD EXTENDED</summary>
    FacturXExtended
}


/// <summary>
/// One problem or hint found in the document
/// </summary>
public sealed class ValidationFinding
{
    /// <summary>The severity</summary>
    public FindingSeverity Severity { get; init; }

    /// <summary>The rule id, e.g. BR-CO-10 or BR-DE-1; XSD for schema errors; or an id of this validator such as PDF-NO-XML</summary>
    public string RuleId { get; init; } = "";

    /// <summary>The message of the rule or the schema validator</summary>
    public string Message { get; init; } = "";

    /// <summary>The XPath of the element concerned, if the rule reports one</summary>
    public string? Location { get; init; }

    /// <summary>The XPath test of the Schematron rule that failed</summary>
    public string? Test { get; init; }

    /// <summary>The line in the XML, for schema errors</summary>
    public int? Line { get; init; }

    /// <summary>The column in the XML, for schema errors</summary>
    public int? Column { get; init; }

    /// <summary>The name of the step (schema or Schematron file) that produced the finding</summary>
    public string Step { get; init; } = "";

    /// <inheritdoc/>
    public override string ToString()
    {
        var where = Line.HasValue ? $" (line {Line}, column {Column})" : (string.IsNullOrEmpty(Location) ? "" : $" ({Location})");
        return $"{Severity} [{RuleId}] {Message}{where}";
    }
}


/// <summary>
/// A schema or Schematron check that was run
/// </summary>
/// <param name="Name">What was checked, e.g. "XML schema UBL-Invoice-2.1.xsd"</param>
/// <param name="Pack">The rule pack the artefact belongs to</param>
/// <param name="PackVersion">The version of the rule pack</param>
public sealed record ValidationStep(string Name, RulePackId Pack, string PackVersion);


/// <summary>
/// The result of validating one document
/// </summary>
public sealed class ValidationReport
{
    /// <summary>The overall result</summary>
    public ValidationStatus Status { get; internal set; }

    /// <summary>True if <see cref="Status"/> is <see cref="ValidationStatus.Valid"/></summary>
    public bool IsValid => Status == ValidationStatus.Valid;

    /// <summary>The detected syntax</summary>
    public InvoiceSyntax Syntax { get; internal set; }

    /// <summary>The specification the rules were chosen for</summary>
    public InvoiceSpecification Specification { get; internal set; }

    /// <summary>The specification identifier (BT-24) of the document: GuidelineSpecifiedDocumentContextParameter in CII, CustomizationID in UBL</summary>
    public string? SpecificationIdentifier { get; internal set; }

    /// <summary>The name of the validation scenario, e.g. "EN16931 XRechnung (CII)" from the KoSIT configuration or "Factur-X 1.10.0 EN16931"</summary>
    public string? ScenarioName { get; internal set; }

    /// <summary>True if the XML was taken from a PDF</summary>
    public bool FromPdf { get; internal set; }

    /// <summary>The checks that were run, in order</summary>
    public IReadOnlyList<ValidationStep> Steps => StepList;

    /// <summary>All findings, in the order they were found</summary>
    public IReadOnlyList<ValidationFinding> Findings => FindingList;

    /// <summary>The findings with severity error</summary>
    public IEnumerable<ValidationFinding> Errors => FindingList.Where(f => f.Severity == FindingSeverity.Error);

    /// <summary>The findings with severity warning</summary>
    public IEnumerable<ValidationFinding> Warnings => FindingList.Where(f => f.Severity == FindingSeverity.Warning);

    internal List<ValidationStep> StepList { get; } = [];

    internal List<ValidationFinding> FindingList { get; } = [];

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Status}: {Specification} ({Syntax}), {Errors.Count()} errors, {Warnings.Count()} warnings";
    }
}
