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

using System.IO.Compression;

namespace OpenEInvoice.Validator.Test;

/// <summary>
/// Installs the rule packs once for all tests, into a temporary folder.
/// XRechnung and Factur-X are imported from the official files in documentation/, Peppol is downloaded if the network allows it.
/// </summary>
[TestClass]
public static class TestSetup
{
    internal static string RepositoryRoot { get; private set; } = "";
    internal static RulePackStore Store { get; private set; } = null!;
    internal static EInvoiceValidator Validator { get; private set; } = null!;
    internal static string? PeppolUnavailableReason { get; private set; }

    internal static string XRechnungTestSuite => Path.Combine(RepositoryRoot, "documentation", "xRechnung", "XRechnung 3.0.2", "xrechnung-3.0.2-testsuite-2026-08-31.zip");

    [AssemblyInitialize]
    public static void Initialize(TestContext context)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpenEInvoice.slnx")))
        {
            dir = dir.Parent;
        }

        RepositoryRoot = dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
        Store = new RulePackStore(Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "rules"));

        if (Store.Verify(RulePackId.XRechnung).Count > 0)
        {
            Store.Import(RulePackId.XRechnung, Path.Combine(RepositoryRoot, "documentation", "xRechnung", "XRechnung 3.0.2", "xrechnung-3.0.2-validator-configuration-2026-08-31.zip"));
        }

        if (Store.Verify(RulePackId.FacturX).Count > 0)
        {
            Store.Import(RulePackId.FacturX, Path.Combine(RepositoryRoot, "documentation", "zugferd26en", "Schema"));
        }

        if (Store.Verify(RulePackId.PeppolBis).Count > 0)
        {
            try
            {
                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromSeconds(60);
                Store.RestoreAsync(RulePackId.PeppolBis, client, context.CancellationToken).GetAwaiter().GetResult();
            }
            catch (RulePackException ex)
            {
                PeppolUnavailableReason = ex.Message;
            }
            catch (TaskCanceledException ex)
            {
                PeppolUnavailableReason = ex.Message;
            }
        }

        Validator = new EInvoiceValidator(Store);
    }

    internal static IEnumerable<(string Name, byte[] Content)> TestSuiteInstances()
    {
        using var zip = ZipFile.OpenRead(XRechnungTestSuite);
        foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("instances/", StringComparison.Ordinal) && e.FullName.EndsWith(".xml", StringComparison.Ordinal)))
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            yield return (entry.FullName, buffer.ToArray());
        }
    }
}
