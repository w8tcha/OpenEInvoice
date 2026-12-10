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

namespace OpenEInvoice.Pdf.Test;

[TestClass]
public sealed class SystemFontResolverTests
{
    private static SystemFontResolver _CreateResolver()
    {
        return new SystemFontResolver(
        [
            new InstalledFont { FamilyName = "Arial", FilePath = "arial.ttf" },
            new InstalledFont { FamilyName = "Arial Bold", FilePath = "arialbd.ttf" },
            new InstalledFont { FamilyName = "Arial Italic", FilePath = "ariali.ttf" },
            new InstalledFont { FamilyName = "Arial Bold Italic", FilePath = "arialbi.ttf" },
            new InstalledFont { FamilyName = "Sans", FilePath = "sans.ttf" },
            new InstalledFont { FamilyName = "Sans Oblique", FilePath = "sans-oblique.ttf" },
            new InstalledFont { FamilyName = "Sans Bold", FilePath = "sans-bold.ttf" },
            new InstalledFont { FamilyName = "Serif Italic", FilePath = "serif-italic.ttf" },
            new InstalledFont { FamilyName = "Plain", FilePath = "plain.ttf" },
            new InstalledFont { FamilyName = "Plain", FilePath = "plain-duplicate.ttf" },
        ]);
    } // !_CreateResolver()


    [TestMethod]
    [DataRow("Arial", false, false, "arial.ttf")]
    [DataRow("Arial", true, false, "arialbd.ttf")]
    [DataRow("Arial", false, true, "ariali.ttf")]
    [DataRow("Arial", true, true, "arialbi.ttf")]
    [DataRow("arial", true, false, "arialbd.ttf")]
    [DataRow("Sans", false, true, "sans-oblique.ttf")]
    public void ResolvesMatchingFaceWithoutSimulation(string family, bool bold, bool italic, string expectedFile)
    {
        var info = _CreateResolver().ResolveTypeface(family, bold, italic);

        Assert.IsNotNull(info);
        Assert.AreEqual(expectedFile, info.FaceName);
        // the face already has the requested style, PDFsharp must not embolden or slant it a second time
        Assert.IsFalse(info.MustSimulateBold);
        Assert.IsFalse(info.MustSimulateItalic);
    } // !ResolvesMatchingFaceWithoutSimulation()


    [TestMethod]
    [DataRow("Plain", true, false, "plain.ttf", true, false)]
    [DataRow("Plain", false, true, "plain.ttf", false, true)]
    [DataRow("Plain", true, true, "plain.ttf", true, true)]
    [DataRow("Sans", true, true, "sans-bold.ttf", false, true)]
    [DataRow("Serif", true, true, "serif-italic.ttf", true, false)]
    public void SimulatesStyleMissingInTheResolvedFace(string family, bool bold, bool italic, string expectedFile, bool simulateBold, bool simulateItalic)
    {
        var info = _CreateResolver().ResolveTypeface(family, bold, italic);

        Assert.IsNotNull(info);
        Assert.AreEqual(expectedFile, info.FaceName);
        Assert.AreEqual(simulateBold, info.MustSimulateBold);
        Assert.AreEqual(simulateItalic, info.MustSimulateItalic);
    } // !SimulatesStyleMissingInTheResolvedFace()


    [TestMethod]
    public void ReturnsNullForUnknownFamily()
    {
        Assert.IsNull(_CreateResolver().ResolveTypeface("Does Not Exist", false, false));
        Assert.IsNull(_CreateResolver().ResolveTypeface("Does Not Exist", true, true));
    } // !ReturnsNullForUnknownFamily()


    [TestMethod]
    public void GetFontReturnsFileContentOrNull()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-resolver-{Guid.NewGuid():N}.ttf");
        File.WriteAllBytes(path, [1, 2, 3]);
        try
        {
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, _CreateResolver().GetFont(path));
        }
        finally
        {
            File.Delete(path);
        }

        Assert.IsNull(_CreateResolver().GetFont(path));
    } // !GetFontReturnsFileContentOrNull()


    [TestMethod]
    public void ResolvesInstalledFontsOfThisMachine()
    {
        var installed = FontInfoProvider.GetInstalledFonts();
        var font = installed.First(f => !string.IsNullOrWhiteSpace(f.FamilyName));

        var info = new SystemFontResolver().ResolveTypeface(font.FamilyName, false, false);

        Assert.IsNotNull(info);
        Assert.IsTrue(installed.Any(f => f.FilePath == info.FaceName && f.FamilyName.Equals(font.FamilyName, StringComparison.OrdinalIgnoreCase)));
    } // !ResolvesInstalledFontsOfThisMachine()
}
