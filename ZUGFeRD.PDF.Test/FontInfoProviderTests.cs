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
using System.Runtime.InteropServices;

namespace s2industries.ZUGFeRD.PDF.Test;

[TestClass]
public class FontInfoProviderTests
{
    public TestContext TestContext { get; set; }

    [TestMethod]
    public void CheckGetInstalledFonts()
    {
        List<string> fontDirectories =
        [
            .. FontInfoProvider.GetDefaultFontDirectories()
                .Where(Directory.Exists)
        ];

        // valid font directories exist
        Assert.IsNotEmpty(fontDirectories);

        var fontFiles = fontDirectories.SelectMany(directory =>
                Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
                    .Where(file =>
                        file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                        file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        // ttf/otf are installed
        Assert.IsNotEmpty(fontFiles);

        List<InstalledFont> installedFonts = FontInfoProvider.GetInstalledFonts();

        // same for the method that reads the fonts
        Assert.IsNotEmpty(installedFonts);

        // no exceptional behavior when reading the files that leads to skipped fonts
        Assert.HasCount(installedFonts.Count, fontFiles);

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            // Arial, Verdana and Trebuchet MS are installed per default on win and osx
            Assert.Contains(font => font.FamilyName == "Arial", installedFonts);
            Assert.Contains(font => font.FamilyName == "Verdana", installedFonts);
            Assert.Contains(font => font.FamilyName == "Trebuchet MS", installedFonts);
        }
        else
        {
            // DejaVu Sans is the most common font on linux os
            Assert.Contains(font => font.FamilyName == "DejaVu Sans", installedFonts);
        }
    }
}
