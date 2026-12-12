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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace OpenEInvoice.Validator;

/// <summary>
/// Runs the veraPDF command line program (https://verapdf.org, MPL-2.0 / GPL-3.0) as a separate process
/// and turns its XML report into findings. veraPDF and Java are installed by the user; nothing is bundled.
/// </summary>
internal static partial class VeraPdfRunner
{
    internal const string Step = "veraPDF";

    internal static string? Locate(PdfAValidatorOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.VeraPdfPath))
        {
            return File.Exists(options.VeraPdfPath) ? Path.GetFullPath(options.VeraPdfPath) : null;
        }

        var fromEnvironment = Environment.GetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return File.Exists(fromEnvironment) ? Path.GetFullPath(fromEnvironment) : null;
        }

        var names = OperatingSystem.IsWindows() ? new[] { "verapdf.bat", "verapdf.cmd", "verapdf.exe" } : new[] { "verapdf" };
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var folder in path.Split(Path.PathSeparator).Select(f => f.Trim()).Where(f => f.Length > 0))
        {
            foreach (var name in names)
            {
                var candidate = Path.Combine(folder, name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    } // !Locate()

    internal static async Task RunAsync(string executable, byte[] pdf, PdfAValidatorOptions options, PdfAReport report, CancellationToken cancellationToken)
    {
        // our own file name, so nothing from the caller ends up on the command line
        var file = Path.Combine(Path.GetTempPath(), "openeinvoice-" + Guid.NewGuid().ToString("N") + ".pdf");
        await File.WriteAllBytesAsync(file, pdf, cancellationToken).ConfigureAwait(false);
        try
        {
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
#if NETFRAMEWORK
            // the file name is our own temp path and contains no quotes
            start.Arguments = "--format xml --defaultflavour 3b \"" + file + "\"";
#else
            start.ArgumentList.Add("--format");
            start.ArgumentList.Add("xml");
            start.ArgumentList.Add("--defaultflavour");
            start.ArgumentList.Add("3b");
            start.ArgumentList.Add(file);
#endif

            using var process = Process.Start(start) ?? throw new InvalidOperationException("veraPDF could not be started");
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.VeraPdfTimeout);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                cancellationToken.ThrowIfCancellationRequested();
                _Failed(report, options, $"veraPDF did not finish within {options.VeraPdfTimeout}.");
                return;
            }

            var xml = await output.ConfigureAwait(false);
            var stderr = await error.ConfigureAwait(false);
            switch (process.ExitCode)
            {
                case 0:
                case 1:
                    ParseReport(xml, report, options);
                    break;
                case 7:
                    _Failed(report, options, "veraPDF could not parse the PDF.");
                    break;
                case 8:
                    _Failed(report, options, "veraPDF could not check the PDF because it is encrypted.");
                    break;
                default:
                    _Failed(report, options, $"veraPDF ended with exit code {process.ExitCode}: {_Excerpt(stderr)}");
                    break;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            _Failed(report, options, $"veraPDF could not be run: {ex.Message}");
        }
        finally
        {
            File.Delete(file);
        }
    } // !RunAsync()

    /// <summary>
    /// Reads the veraPDF machine readable report (--format xml)
    /// </summary>
    internal static void ParseReport(string output, PdfAReport report, PdfAValidatorOptions options)
    {
        var start = output.IndexOf("<report", StringComparison.Ordinal);
        XDocument document;
        try
        {
            if (start < 0)
            {
                throw new XmlException("no <report> element in the output");
            }

            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(output.Substring(start)), settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            _Failed(report, options, $"The veraPDF report could not be read: {ex.Message}");
            return;
        }

        report.VeraPdfVersion = document.Descendants("releaseDetails")
            .FirstOrDefault(r => (string?)r.Attribute("id") == "core")?.Attribute("version")?.Value;

        var validation = document.Descendants("validationReport").FirstOrDefault();
        if (validation == null)
        {
            var exception = document.Descendants("taskException").Select(e => _Normalize(e.Value)).FirstOrDefault(m => m.Length > 0);
            _Failed(report, options, "veraPDF did not validate the file" + (exception != null ? $": {exception}" : "."));
            return;
        }

        report.VeraPdfProfile = (string?)validation.Attribute("profileName");
        var compliant = string.Equals((string?)validation.Attribute("isCompliant"), "true", StringComparison.OrdinalIgnoreCase);
        foreach (var rule in validation.Descendants("rule").Where(r => (string?)r.Attribute("status") == "failed"))
        {
            var clause = (string?)rule.Attribute("clause");
            var testNumber = (string?)rule.Attribute("testNumber");
            var specification = (string?)rule.Attribute("specification");
            var checks = rule.Elements("check").Where(c => (string?)c.Attribute("status") != "passed").ToList();
            var errorMessage = checks.Select(c => _Normalize(c.Element("errorMessage")?.Value ?? "")).FirstOrDefault(m => m.Length > 0);
            var failed = (string?)rule.Attribute("failedChecks");

            var message = _Normalize(rule.Element("description")?.Value ?? "");
            if (errorMessage != null)
            {
                message += " " + errorMessage;
            }

            if (int.TryParse(failed, out var count) && count > 1)
            {
                message += $" ({count} occurrences)";
            }

            report.FindingList.Add(new ValidationFinding
            {
                Severity = FindingSeverity.Error,
                RuleId = $"{clause}-{testNumber}",
                Message = string.IsNullOrEmpty(specification) ? message : $"{specification} {clause}: {message}",
                Location = checks.Select(c => c.Element("context")?.Value.Trim()).FirstOrDefault(c => !string.IsNullOrEmpty(c)),
                Test = _Normalize(rule.Element("test")?.Value ?? ""),
                Step = Step
            });
        }

        report.VeraPdf = compliant ? VeraPdfOutcome.Compliant : VeraPdfOutcome.NotCompliant;
        if (!compliant && !report.FindingList.Any(f => f.Step == Step))
        {
            // veraPDF lists the failed rules only with details; keep the verdict visible anyway
            report.FindingList.Add(new ValidationFinding
            {
                Severity = FindingSeverity.Error,
                RuleId = "VERAPDF",
                Message = _Normalize((string?)validation.Attribute("statement") ?? "The file is not compliant with the PDF/A profile."),
                Step = Step
            });
        }
    } // !ParseReport()

    private static void _Failed(PdfAReport report, PdfAValidatorOptions options, string message)
    {
        report.VeraPdf = VeraPdfOutcome.Failed;
        report.FindingList.Add(new ValidationFinding
        {
            Severity = options.RequireVeraPdf ? FindingSeverity.Error : FindingSeverity.Warning,
            RuleId = "VERAPDF-FAILED",
            Message = message,
            Step = Step
        });
    } // !_Failed()

    private static string _Excerpt(string text)
    {
        var normalized = _Normalize(text);
        return normalized.Length > 500 ? normalized.Substring(0, 500) + "..." : normalized;
    } // !_Excerpt()

    private static string _Normalize(string text) => Whitespace().Replace(text, " ").Trim();

#if NET7_0_OR_GREATER
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
#else
    private static Regex Whitespace() => WhitespaceRegex;
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled, Regex.InfiniteMatchTimeout);
#endif
}
