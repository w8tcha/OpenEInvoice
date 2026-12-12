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
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenEInvoice.Validator;

/// <summary>
/// Checks the PDF/A conformance of a hybrid invoice (ZUGFeRD / Factur-X PDF), separately from the validation of the invoice XML
/// (<see cref="EInvoiceValidator"/>).
/// </summary>
/// <remarks>
/// Two parts:
/// <list type="bullet">
/// <item>Built-in checks, always run: PDF/A identification in the XMP metadata, the Factur-X / ZUGFeRD XMP properties and their
/// extension schema, the embedded XML (associated file, AFRelationship, MIME type, conformance level matching the XML),
/// output intent, encryption, file identifier, JavaScript and embedded fonts. They cover the hybrid invoice requirements,
/// but only a subset of PDF/A-3.</item>
/// <item>veraPDF (https://verapdf.org), the reference PDF/A validator, for the complete check. It is a Java program the user installs;
/// it is found through <see cref="PdfAValidatorOptions.VeraPdfPath"/>, the environment variable OPENEINVOICE_VERAPDF or PATH.
/// Without it, the report says so and <see cref="PdfAReport.VeraPdf"/> is <see cref="VeraPdfOutcome.NotRun"/>.</item>
/// </list>
/// </remarks>
public sealed class PdfAValidator
{
    /// <summary>Uses the default options</summary>
    public PdfAValidator()
        : this(new PdfAValidatorOptions())
    {
    }

    /// <summary>Uses the given options</summary>
    /// <param name="options">The options</param>
    public PdfAValidator(PdfAValidatorOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>The options</summary>
    public PdfAValidatorOptions Options { get; }

    /// <summary>
    /// Checks a PDF file
    /// </summary>
    /// <param name="path">The PDF file</param>
    /// <param name="cancellationToken">Cancels the check; a running veraPDF process is stopped</param>
    /// <returns>The report</returns>
    public async Task<PdfAReport> ValidateAsync(string path, CancellationToken cancellationToken = default)
    {
#if NETFRAMEWORK
        using var stream = File.OpenRead(path);
#else
        await using var stream = File.OpenRead(path);
#endif
        return await ValidateAsync(stream, cancellationToken).ConfigureAwait(false);
    } // !ValidateAsync()

    /// <summary>
    /// Checks a PDF, read from the current position of the stream to its end
    /// </summary>
    /// <param name="pdf">The PDF, readable</param>
    /// <param name="cancellationToken">Cancels the check; a running veraPDF process is stopped</param>
    /// <returns>The report</returns>
    public async Task<PdfAReport> ValidateAsync(Stream pdf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        var bytes = await _ReadAllAsync(pdf, cancellationToken).ConfigureAwait(false);
        var report = new PdfAReport();

        if (bytes.AsSpan(0, Math.Min(bytes.Length, 1024 + 5)).IndexOf("%PDF-"u8) < 0)
        {
            report.FindingList.Add(new ValidationFinding { Severity = FindingSeverity.Error, RuleId = "PDF-READ", Message = "The file is not a PDF.", Step = HybridPdfChecks.Step });
            report.Status = ValidationStatus.Invalid;
            return report;
        }

        HybridPdfChecks.Run(bytes, report);
        cancellationToken.ThrowIfCancellationRequested();

        if (Options.UseVeraPdf)
        {
            var executable = VeraPdfRunner.Locate(Options);
            if (executable == null)
            {
                report.FindingList.Add(new ValidationFinding
                {
                    Severity = Options.RequireVeraPdf ? FindingSeverity.Error : FindingSeverity.Information,
                    RuleId = "VERAPDF-MISSING",
                    Message = "veraPDF was not found, so only the built-in checks were run. Install veraPDF (https://verapdf.org/software/) and set PdfAValidatorOptions.VeraPdfPath or the environment variable OPENEINVOICE_VERAPDF, or add it to PATH, for the complete PDF/A check.",
                    Step = VeraPdfRunner.Step
                });
            }
            else
            {
                await VeraPdfRunner.RunAsync(executable, bytes, Options, report, cancellationToken).ConfigureAwait(false);
            }
        }

        report.Status = report.Errors.Any() ? ValidationStatus.Invalid : ValidationStatus.Valid;
        return report;
    } // !ValidateAsync()

    /// <summary>
    /// Checks a PDF file and waits for the result
    /// </summary>
    /// <param name="path">The PDF file</param>
    /// <returns>The report</returns>
    public PdfAReport Validate(string path) => ValidateAsync(path).GetAwaiter().GetResult();

    /// <summary>
    /// Checks a PDF and waits for the result
    /// </summary>
    /// <param name="pdf">The PDF, readable</param>
    /// <returns>The report</returns>
    public PdfAReport Validate(Stream pdf) => ValidateAsync(pdf).GetAwaiter().GetResult();

    private async Task<byte[]> _ReadAllAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await buffer.WriteAsync(chunk, 0, read, cancellationToken).ConfigureAwait(false);
            if (buffer.Length > Options.MaxDocumentSize)
            {
                throw new InvalidDataException($"The document is larger than {Options.MaxDocumentSize} bytes");
            }
        }

        return buffer.ToArray();
    } // !_ReadAllAsync()
}
