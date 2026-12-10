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
using System.IO;

using PdfSharp.Fonts;

namespace OpenEInvoice.Pdf;

/// <summary>
/// Cross-platform font resolver that uses installed system fonts
/// discovered by <see cref="FontInfoProvider"/>.
/// </summary>
internal class SystemFontResolver : IFontResolver
{
    private readonly Dictionary<string, InstalledFont> _fontsByName;

    internal SystemFontResolver() : this(FontInfoProvider.GetInstalledFonts())
    {
    }

    internal SystemFontResolver(IEnumerable<InstalledFont> installedFonts)
    {
        _fontsByName = new Dictionary<string, InstalledFont>(StringComparer.OrdinalIgnoreCase);
        foreach (var font in installedFonts)
        {
            // first entry wins for duplicate family names
            if (!_fontsByName.ContainsKey(font.FamilyName))
            {
                _fontsByName[font.FamilyName] = font;
            }
        }
    }

    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
    {
        // style-specific candidates first, the plain family last
        foreach (var (candidate, hasBold, hasItalic) in _BuildCandidates(familyName, bold, italic))
        {
            if (_fontsByName.TryGetValue(candidate, out var font))
            {
                // only simulate the styles the matched face does not provide itself
                return new FontResolverInfo(font.FilePath, bold && !hasBold, italic && !hasItalic);
            }
        }

        return null;
    }

    public byte[] GetFont(string faceName)
    {
        // faceName is the file path set in ResolveTypeface
        if (File.Exists(faceName))
        {
            return File.ReadAllBytes(faceName);
        }

#pragma warning disable S1168 // IFontResolver contract: null means the face is unknown
        return null;
#pragma warning restore S1168
    }

    private static (string Name, bool HasBold, bool HasItalic)[] _BuildCandidates(string familyName, bool isBold, bool isItalic)
    {
        if (isBold && isItalic)
        {
            return
            [
                ($"{familyName} Bold Italic", true, true),
                ($"{familyName} Bold Oblique", true, true),
                ($"{familyName} BoldItalic", true, true),
                ($"{familyName} Bold", true, false),
                ($"{familyName} Italic", false, true),
                ($"{familyName} Oblique", false, true),
                (familyName, false, false)
            ];
        }

        if (isBold)
        {
            return
            [
                ($"{familyName} Bold", true, false),
                (familyName, false, false)
            ];
        }

        if (isItalic)
        {
            return
            [
                ($"{familyName} Italic", false, true),
                ($"{familyName} Oblique", false, true),
                (familyName, false, false)
            ];
        }

        return [(familyName, false, false)];
    }
}
