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
using System.Text;

namespace OpenEInvoice.Test;

/// <summary>
/// The format detection matches identifiers in the invoice text without copying it. These tests compare the matching
/// with the copying implementation it replaced.
/// </summary>
[TestClass]
public class ReaderProbeTests
{
    private const string Alphabet = "<>=\"aAbBiIİıKkxX:/.#_ \t\r\n  ";

    private static readonly string[] Needles = [">urn:cen.eu:en16931:2017<", ">urn:factur-x.eu:1p0:minimum<", "=\"urn:oasis:names:specification:ubl:schema:xsd:invoice-2\"", ">aBi<", "=\"ik\""];


    private static bool ExpectedIgnoringWhiteSpace(string text, IList<string> needles)
    {
        var stripped = new string([.. text.Where(c => !char.IsWhiteSpace(c))]);
        return needles.Any(n => stripped.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
    }


    private static bool ExpectedIgnoringSpacesLower(string text, IList<string> needles)
    {
        var data = text.Replace(" ", string.Empty).ToLower();
        return needles.Any(n => data.Contains(n.ToLower()));
    }


    /// <summary>Random text that often contains a needle, broken up by white space and with mixed case</summary>
    private static string RandomText(Random random)
    {
        var sb = new StringBuilder();
        var parts = random.Next(1, 6);
        for (var p = 0; p < parts; p++)
        {
            for (var i = random.Next(0, 12); i > 0; i--)
            {
                sb.Append(Alphabet[random.Next(Alphabet.Length)]);
            }

            if (random.Next(3) > 0)
            {
                var needle = Needles[random.Next(Needles.Length)];
                var cut = random.Next(needle.Length + 1);
                foreach (var c in needle.Substring(0, cut))
                {
                    sb.Append(random.Next(2) == 0 ? char.ToUpperInvariant(c) : c);
                    if (random.Next(8) == 0)
                    {
                        sb.Append(" \t\r\n "[random.Next(5)]);
                    }
                }
            }
        }

        return sb.ToString();
    }


    [TestMethod]
    [DataRow("en-US")]
    [DataRow("tr-TR")]
    public void MatchesLikeTheCopyingImplementation(string cultureName)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(cultureName);
        try
        {
            var random = new Random(4711);
            var lowerNeedles = Needles.Select(n => n.ToLower()).ToList();
            for (var i = 0; i < 20000; i++)
            {
                var text = RandomText(random);
                Assert.AreEqual(ExpectedIgnoringWhiteSpace(text, Needles), ReaderProbe.ContainsAnyIgnoringWhiteSpace(text, Needles), text);
                Assert.AreEqual(ExpectedIgnoringSpacesLower(text, Needles), ReaderProbe.ContainsAnyIgnoringSpacesLower(text, lowerNeedles), text);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }


    [TestMethod]
    public void IdentifierSplitByLineBreaksIsFound()
    {
        var text = "<ram:ID>\r\n  urn:cen.eu:\n\ten16931:2017\r\n</ram:ID>";
        Assert.IsTrue(ReaderProbe.ContainsAnyIgnoringWhiteSpace(text, [">urn:cen.eu:en16931:2017<"]));
        Assert.IsFalse(ReaderProbe.ContainsAnyIgnoringWhiteSpace(text, [">urn:cen.eu:en16931:2018<"]));
    }
}
