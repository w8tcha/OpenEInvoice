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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace OpenEInvoice.Pdf;

internal static class FontInfoProvider
{
    private const int MacOsPlatformId = 1;
    private const int MacRomanEncodingId = 0;
    private const int UnicodePlatformId = 0;
    private const int WindowsPlatformId = 3;

    private static readonly Encoding _iso88591 = _GetCodePageEncoding("ISO-8859-1");
    private static readonly Encoding _macRoman = _GetCodePageEncoding("macintosh");
    private static readonly Encoding _utf16Be = Encoding.BigEndianUnicode;

    private static Encoding _GetCodePageEncoding(string name)
    {
        // registering the provider more than once is harmless
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(name);
    }

    internal static List<InstalledFont> GetInstalledFonts()
    {
        var fontDirectories = GetDefaultFontDirectories()
            .Where(Directory.Exists);

        // the file infos of a directory listing carry size and time stamp without opening the files
        var fontFiles = fontDirectories
            .AsParallel()
            .SelectMany(directory =>
                new DirectoryInfo(directory).EnumerateFiles("*.*", SearchOption.AllDirectories)
                    .Where(file =>
                        file.Name.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                        file.Name.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)))
            .GroupBy(file => file.FullName)
            .Select(group => group.First())
            .ToList();

        var installedFonts =
            new ConcurrentBag<InstalledFont>();

        Parallel.ForEach(fontFiles, fontFile =>
        {
            var fontPath = fontFile.FullName;
            var fontName = _GetFullFontNameCached(fontFile);

            if (!string.IsNullOrEmpty(fontName))
            {
                installedFonts.Add(new InstalledFont
                {
                    FamilyName = fontName,
                    FilePath = fontPath
                });
            }
        });

        return [.. installedFonts];
    }

    /// <summary>
    /// The full names of the font files read so far, with the size and time stamp the file had. A system has hundreds
    /// of font files; reading the name table of each one again for every PDF would cost several milliseconds.
    /// </summary>
    private static readonly ConcurrentDictionary<string, (long Length, DateTime LastWriteTimeUtc, string FullName)> _FullFontNames = new(StringComparer.Ordinal);


    private static string _GetFullFontNameCached(FileInfo file)
    {
        long length;
        DateTime lastWriteTimeUtc;
        try
        {
            length = file.Length;
            lastWriteTimeUtc = file.LastWriteTimeUtc;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return TryGetFullFontName(file.FullName);
        }

        if (_FullFontNames.TryGetValue(file.FullName, out var cached)
            && cached.Length == length && cached.LastWriteTimeUtc == lastWriteTimeUtc)
        {
            return cached.FullName;
        }

        var fullName = TryGetFullFontName(file.FullName);
        _FullFontNames[file.FullName] = (length, lastWriteTimeUtc, fullName);
        return fullName;
    } // !_GetFullFontNameCached()


    internal static IEnumerable<string> GetDefaultFontDirectories()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var fontDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

            if (!string.IsNullOrEmpty(fontDirectory))
            {
                yield return fontDirectory;
            }
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            yield return "/System/Library/Fonts";
            yield return "/Library/Fonts";

            var fontDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Fonts");

            yield return fontDirectory;
        }
        else
        {
            yield return "/usr/share/fonts";
            yield return "/usr/local/share/fonts";

            var fontDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Personal),
                ".fonts");

            yield return fontDirectory;
        }
    }

    private static Encoding GetEncoding(ushort platformId, ushort encodingId)
    {
        switch (platformId)
        {
            // all strings of the Windows platform are UTF-16BE, whatever the encoding id (Symbol, Unicode BMP, ShiftJIS, ...)
            case UnicodePlatformId:
            case WindowsPlatformId:
                return _utf16Be;

            case MacOsPlatformId when encodingId == MacRomanEncodingId:
                return _macRoman;

            default:

                return _iso88591;
        }
    }

    private static ushort ReadUInt16BigEndian(BinaryReader reader)
    {
        var b = reader.ReadBytes(2);

        return (ushort) ((b[0] << 8) | b[1]);
    }

    private static uint ReadUInt32BigEndian(BinaryReader reader)
    {
        var b = reader.ReadBytes(4);

        return (uint) ((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]);
    }

    internal static string TryGetFullFontName(string path)
    {
        if (!File.Exists(path))
        {
            return string.Empty;
        }

        try
        {
            using var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read);
            using var binaryReader = new BinaryReader(fileStream);
            //	Header
            //	------
            //	Bytes: 
            //  0-3: sfntVersion
            //  4-5: numberOfTables
            //  6-7: searchRange
            //  8-9: entrySelector
            //  10-11: rangeShift
            //
            //	TableRecords
            //	------------
            //	Bytes:
            //	12-n: tableRecord n (16 Bytes)
            //

            const int numberOfTablesOffset = 4;
            const int tableRecordsOffset = 12;
            const int tableRecordEntryLength = 4;
            const string nameTag = "name";

            if (fileStream.Length < 12)
            {
                return string.Empty;
            }

            fileStream.Seek(numberOfTablesOffset, SeekOrigin.Begin);

            var numberOfTables = ReadUInt16BigEndian(binaryReader);

            fileStream.Seek(tableRecordsOffset, SeekOrigin.Begin);
            var nameTableRecordOffset = -1;
            var nameTableRecordLength = 0;

            for (var i = 0; i < numberOfTables; i++)
            {
                //	TableRecord
                //	-----------
                //	Bytes:
                //  0-3: tag
                //	4-7: checksum
                //	8-11: offset
                //	12-15: length

                var tag = Encoding.ASCII.GetString(binaryReader.ReadBytes(tableRecordEntryLength));
                binaryReader.ReadUInt32(); // checksum
                var offset = ReadUInt32BigEndian(binaryReader);
                var length = ReadUInt32BigEndian(binaryReader);

                if (tag != nameTag)
                {
                    continue;
                }

                nameTableRecordOffset = (int) offset;
                nameTableRecordLength = (int) length;

                break;
            }

            if (nameTableRecordOffset < 0 || nameTableRecordLength <= 0)
            {
                return string.Empty;
            }

            //	NameTableRecord
            //	---------------
            //	Bytes:
            //	0-1: format
            //	2-3: count
            //	4-5: stringOffset
            //	6-n: count * NameRecord
            //
            //	NameRecord
            //	----------
            //	0-1: platformId
            //	2-3: encodingId
            //	4-5: languageId
            //	6-7: nameId
            //	8-9: length
            //	10-11: offset

            const int nameTableRecordCountOffset = 2;

            fileStream.Seek(nameTableRecordOffset + nameTableRecordCountOffset, SeekOrigin.Begin);

            var count = ReadUInt16BigEndian(binaryReader);
            var stringOffset = ReadUInt16BigEndian(binaryReader);

            for (var i = 0; i < count; i++)
            {
                const int fullFontNameId = 4;

                var platformId = ReadUInt16BigEndian(binaryReader);
                var encodingId = ReadUInt16BigEndian(binaryReader);
                binaryReader.BaseStream.Seek(2, SeekOrigin.Current); // languageId
                var nameId = ReadUInt16BigEndian(binaryReader);
                var length = ReadUInt16BigEndian(binaryReader);
                var offset = ReadUInt16BigEndian(binaryReader);

                if (nameId != fullFontNameId)
                {
                    continue;
                }

                long absolutePos = nameTableRecordOffset + stringOffset + offset;

                if (absolutePos + length > fileStream.Length)
                {
                    continue;
                }

                fileStream.Seek(absolutePos, SeekOrigin.Begin);
                var bytes = binaryReader.ReadBytes(length);

                var encoding = GetEncoding(platformId, encodingId);

                return encoding.GetString(bytes);
            }
        }
        catch (Exception)
        {
            return string.Empty;
        }

        return string.Empty;
    }
}
