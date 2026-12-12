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
using System.Linq;

namespace OpenEInvoice.Validator;

/// <summary>
/// Settings of the <see cref="PdfAValidator"/>
/// </summary>
public sealed class PdfAValidatorOptions
{
    /// <summary>The environment variable that names the veraPDF command line program, if <see cref="VeraPdfPath"/> is not set</summary>
    public const string VeraPdfEnvironmentVariable = "OPENEINVOICE_VERAPDF";

    /// <summary>
    /// Run veraPDF if it can be found. Default true.
    /// </summary>
    public bool UseVeraPdf { get; init; } = true;

    /// <summary>
    /// The veraPDF command line program (verapdf, or verapdf.bat on Windows). If null, the environment variable
    /// OPENEINVOICE_VERAPDF is used, then the folders in PATH.
    /// </summary>
    public string? VeraPdfPath { get; init; }

    /// <summary>
    /// Report an error if veraPDF cannot be found or run. Default false: the built-in checks are reported and veraPDF is skipped with a hint.
    /// </summary>
    public bool RequireVeraPdf { get; init; }

    /// <summary>The time veraPDF may take for one file. Default 5 minutes.</summary>
    public TimeSpan VeraPdfTimeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>The largest PDF accepted, in bytes. Default 64 MiB.</summary>
    public long MaxDocumentSize { get; init; } = 64L * 1024 * 1024;
}


/// <summary>
/// How the veraPDF part of a PDF/A check ended
/// </summary>
public enum VeraPdfOutcome
{
    /// <summary>veraPDF was not used (switched off or not found)</summary>
    NotRun,

    /// <summary>veraPDF found the file compliant with the PDF/A profile it claims</summary>
    Compliant,

    /// <summary>veraPDF found violations of the PDF/A profile</summary>
    NotCompliant,

    /// <summary>veraPDF could not check the file (parse error, encryption, timeout, unexpected output)</summary>
    Failed
}


/// <summary>
/// The result of a PDF/A conformance check of a hybrid invoice (ZUGFeRD / Factur-X)
/// </summary>
public sealed class PdfAReport
{
    /// <summary>Valid if no check reported an error, otherwise Invalid</summary>
    public ValidationStatus Status { get; internal set; }

    /// <summary>True if <see cref="Status"/> is <see cref="ValidationStatus.Valid"/></summary>
    public bool IsValid => Status == ValidationStatus.Valid;

    /// <summary>The PDF/A part claimed in the XMP metadata (pdfaid:part), e.g. 3</summary>
    public int? PdfAPart { get; internal set; }

    /// <summary>The PDF/A conformance level claimed in the XMP metadata (pdfaid:conformance), e.g. B</summary>
    public string? PdfAConformance { get; internal set; }

    /// <summary>The conformance level of the embedded invoice in the XMP metadata (fx:ConformanceLevel), e.g. EN 16931</summary>
    public string? InvoiceConformanceLevel { get; internal set; }

    /// <summary>The name of the embedded invoice in the XMP metadata (fx:DocumentFileName)</summary>
    public string? InvoiceFileName { get; internal set; }

    /// <summary>How the veraPDF check ended</summary>
    public VeraPdfOutcome VeraPdf { get; internal set; }

    /// <summary>The validation profile veraPDF used, e.g. "PDF/A-3B validation profile"</summary>
    public string? VeraPdfProfile { get; internal set; }

    /// <summary>The version of veraPDF</summary>
    public string? VeraPdfVersion { get; internal set; }

    /// <summary>All findings; <see cref="ValidationFinding.Step"/> is "Built-in" or "veraPDF"</summary>
    public IReadOnlyList<ValidationFinding> Findings => FindingList;

    /// <summary>The findings with severity error</summary>
    public IEnumerable<ValidationFinding> Errors => FindingList.Where(f => f.Severity == FindingSeverity.Error);

    /// <summary>The findings with severity warning</summary>
    public IEnumerable<ValidationFinding> Warnings => FindingList.Where(f => f.Severity == FindingSeverity.Warning);

    internal List<ValidationFinding> FindingList { get; } = [];

    /// <inheritdoc/>
    public override string ToString()
    {
        var claimed = PdfAPart.HasValue ? $"PDF/A-{PdfAPart}{PdfAConformance?.ToLowerInvariant()}" : "no PDF/A identification";
        return $"{Status}: {claimed}, veraPDF {VeraPdf}, {Errors.Count()} errors, {Warnings.Count()} warnings";
    }
}
