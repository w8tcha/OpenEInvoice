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
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using Path = System.IO.Path;

namespace OpenEInvoice.Validator;

/// <summary>
/// The local folder holding the rule packs (official schemas and compiled Schematron rules).
/// Packs are downloaded from their official source with <see cref="RestoreAsync(CancellationToken)"/>
/// or imported from a local zip file or folder with <see cref="Import(RulePackId, string)"/>.
/// Every file is checked against the SHA-256 hash pinned in <see cref="RulePackCatalog"/>, when it is installed and again before it is used.
/// Only <see cref="RestoreAsync(CancellationToken)"/> accesses the network.
/// </summary>
public sealed class RulePackStore
{
    /// <summary>The environment variable that overrides <see cref="DefaultDirectory"/></summary>
    public const string DirectoryEnvironmentVariable = "OPENEINVOICE_RULES";

    private const int MaxNestedZipDepth = 2;

#if NETFRAMEWORK
    private readonly object _verifyLock = new();
#else
        private readonly Lock _verifyLock = new();
#endif
    private readonly HashSet<RulePackId> _verified = [];

    /// <summary>
    /// Uses <see cref="DefaultDirectory"/>
    /// </summary>
    public RulePackStore()
        : this(DefaultDirectory)
    {
    }

    /// <summary>
    /// Uses the given folder. It is created when a pack is installed.
    /// </summary>
    /// <param name="directory">The folder for the rule packs</param>
    public RulePackStore(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("A directory is required", nameof(directory));
        }

        Directory = Path.GetFullPath(directory);
    }

    /// <summary>
    /// The folder named by the environment variable OPENEINVOICE_RULES, or else OpenEInvoice/rules in the local application data folder
    /// </summary>
    public static string DefaultDirectory
    {
        get
        {
            var fromEnvironment = Environment.GetEnvironmentVariable(DirectoryEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(fromEnvironment))
            {
                return fromEnvironment;
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenEInvoice", "rules");
        }
    }

    /// <summary>The folder holding the rule packs</summary>
    public string Directory { get; }

    /// <summary>The largest download or zip entry accepted, in bytes. Default 64 MiB.</summary>
    public long MaxFileSize { get; init; } = 64L * 1024 * 1024;

    /// <summary>
    /// Returns true if all files of the pack are present. The hashes are not checked, see <see cref="Verify(RulePackId)"/>.
    /// </summary>
    /// <param name="id">The rule pack</param>
    /// <returns>True if the pack is installed</returns>
    public bool IsInstalled(RulePackId id)
    {
        var pack = RulePackCatalog.Get(id);
        return pack.Files.All(f => File.Exists(_GetFilePath(pack, f.Path)));
    } // !IsInstalled()

    /// <summary>
    /// Checks every file of the pack against its pinned SHA-256 hash
    /// </summary>
    /// <param name="id">The rule pack</param>
    /// <returns>The problems found; empty if the pack is complete and unchanged</returns>
    public IReadOnlyList<string> Verify(RulePackId id)
    {
        var pack = RulePackCatalog.Get(id);
        var problems = new List<string>();
        foreach (var file in pack.Files)
        {
            var path = _GetFilePath(pack, file.Path);
            if (!File.Exists(path))
            {
                problems.Add($"{file.Path}: missing");
                continue;
            }

            var hash = _Sha256(File.ReadAllBytes(path));
            if (hash != file.Sha256)
            {
                problems.Add($"{file.Path}: SHA-256 {hash} does not match the pinned {file.Sha256}");
            }
        }

        return problems;
    } // !Verify()

    /// <summary>
    /// Downloads every pack that has an official download and is not installed yet
    /// </summary>
    /// <param name="cancellationToken">Cancels the download</param>
    /// <returns>A task that completes when the packs are installed</returns>
    public async Task RestoreAsync(CancellationToken cancellationToken = default)
    {
        using var httpClient = new HttpClient();
        foreach (var pack in RulePackCatalog.All.Where(p => p.DownloadUri != null))
        {
            if (IsInstalled(pack.Id) && Verify(pack.Id).Count == 0)
            {
                continue;
            }

            await RestoreAsync(pack.Id, httpClient, cancellationToken).ConfigureAwait(false);
        }
    } // !RestoreAsync()

    /// <summary>
    /// Downloads the pack from its official source, checks the SHA-256 hash of the download and of every file, and installs it.
    /// An installed version of the pack is replaced.
    /// </summary>
    /// <param name="id">The rule pack</param>
    /// <param name="httpClient">The client to download with; a new one is used if null</param>
    /// <param name="cancellationToken">Cancels the download</param>
    /// <returns>A task that completes when the pack is installed</returns>
    /// <exception cref="RulePackException">The pack has no official download, or the download does not match its hash</exception>
    public async Task RestoreAsync(RulePackId id, HttpClient? httpClient, CancellationToken cancellationToken = default)
    {
        var pack = RulePackCatalog.Get(id);
        if (pack.DownloadUri == null)
        {
            throw new RulePackException(id, $"{pack.Name} cannot be downloaded automatically. Download it from the publisher and install it with RulePackStore.Import().");
        }

        var ownClient = httpClient == null;
        var client = httpClient ?? new HttpClient();
        try
        {
            using var response = await client.GetAsync(pack.DownloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxFileSize)
            {
                throw new RulePackException(id, $"The download of {pack.Name} is larger than {MaxFileSize} bytes");
            }

#if NETFRAMEWORK
            using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
#else
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
#endif
            var bytes = await _ReadLimitedAsync(body, id, cancellationToken).ConfigureAwait(false);
            var hash = _Sha256(bytes);
            if (!string.Equals(hash, pack.DownloadSha256, StringComparison.Ordinal))
            {
                throw new RulePackException(id, $"The download of {pack.Name} from {pack.DownloadUri} has the SHA-256 hash {hash}, expected {pack.DownloadSha256}");
            }

#if NETFRAMEWORK
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
#else
            await using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
#endif

            _Install(pack, _CollectFromZip(zip, 0));
        }
        catch (HttpRequestException ex)
        {
            throw new RulePackException(id, $"Could not download {pack.Name} from {pack.DownloadUri}: {ex.Message}", ex);
        }
        finally
        {
            if (ownClient)
            {
                client.Dispose();
            }
        }

        lock (_verifyLock)
        {
            _verified.Remove(id);
        }
    } // !RestoreAsync()

    /// <summary>
    /// Installs the pack from a local zip file or folder, for instance the Factur-X package of FNFE-MPE or the ZUGFeRD package of FeRD.
    /// The files are found by name anywhere in the zip file or folder, also in zip files inside it, and each must match its pinned hash.
    /// An installed version of the pack is replaced.
    /// </summary>
    /// <param name="id">The rule pack</param>
    /// <param name="path">A zip file or a folder</param>
    /// <exception cref="RulePackException">A file of the pack is missing or has a different hash</exception>
    public void Import(RulePackId id, string path)
    {
        var pack = RulePackCatalog.Get(id);
        if (System.IO.Directory.Exists(path))
        {
            _Install(pack, _CollectFromDirectory(path));
        }
        else if (File.Exists(path))
        {
            using var stream = File.OpenRead(path);
            Import(id, stream);
            return;
        }
        else
        {
            throw new FileNotFoundException("Neither a file nor a folder", path);
        }

        lock (_verifyLock)
        {
            _verified.Remove(id);
        }
    } // !Import()

    /// <summary>
    /// Installs the pack from a zip file, see <see cref="Import(RulePackId, string)"/>
    /// </summary>
    /// <param name="id">The rule pack</param>
    /// <param name="zipStream">The zip file, readable</param>
    /// <exception cref="RulePackException">A file of the pack is missing or has a different hash</exception>
    public void Import(RulePackId id, Stream zipStream)
    {
        var pack = RulePackCatalog.Get(id);
        try
        {
            using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
            _Install(pack, _CollectFromZip(zip, 0));
        }
        catch (InvalidDataException ex)
        {
            throw new RulePackException(id, $"Not a zip file: {ex.Message}", ex);
        }

        lock (_verifyLock)
        {
            _verified.Remove(id);
        }
    } // !Import()

    /// <summary>
    /// Returns the full path of a file of the pack after checking the hashes of the whole pack once per store instance
    /// </summary>
    internal string GetVerifiedFile(RulePackId id, string relativePath)
    {
        var pack = RulePackCatalog.Get(id);
        lock (_verifyLock)
        {
            if (!_verified.Contains(id))
            {
                if (!IsInstalled(id))
                {
                    var hint = pack.DownloadUri != null
                        ? "Call RulePackStore.RestoreAsync() to download it"
                        : "Download it from the publisher and install it with RulePackStore.Import()";
                    throw new RulePackException(id, $"The rule pack {pack} is not installed in {Directory}. {hint}.");
                }

                var problems = Verify(id);
                if (problems.Count > 0)
                {
                    throw new RulePackException(id, $"The rule pack {pack} in {Directory} was changed: {string.Join("; ", problems)}. Install it again.");
                }

                _verified.Add(id);
            }
        }

        return _GetFilePath(pack, relativePath);
    } // !GetVerifiedFile()

    /// <summary>Returns the folder the pack is installed to</summary>
    /// <param name="id">The rule pack</param>
    /// <returns>The full path of the folder</returns>
    public string GetPackDirectory(RulePackId id) => Path.Combine(Directory, RulePackCatalog.Get(id).FolderName);

    private string _GetFilePath(RulePackInfo pack, string relativePath)
    {
        return Path.Combine(Directory, pack.FolderName, relativePath.Replace('/', Path.DirectorySeparatorChar));
    } // !_GetFilePath()

    private void _Install(RulePackInfo pack, IEnumerable<Candidate> candidates)
    {
        var wanted = pack.Files
            .GroupBy(f => f.FileName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        foreach (var candidate in candidates)
        {
            if (!wanted.TryGetValue(candidate.FileName, out var files) || files.All(f => found.ContainsKey(f.Path)))
            {
                continue;
            }

            var bytes = candidate.Read();
            var hash = _Sha256(bytes);
            foreach (var file in files.Where(f => f.Sha256 == hash && !found.ContainsKey(f.Path)))
            {
                found[file.Path] = bytes;
            }
        }

        var missing = pack.Files.Where(f => !found.ContainsKey(f.Path)).Select(f => f.Path).ToList();
        if (missing.Count > 0)
        {
            throw new RulePackException(pack.Id, $"{pack} is incomplete or a different version: no file with the expected content for {string.Join(", ", missing)}");
        }

        var target = Path.Combine(Directory, pack.FolderName);
        var temp = target + ".tmp-" + Guid.NewGuid().ToString("N");
        foreach (var file in pack.Files)
        {
            var path = Path.Combine(temp, file.Path.Replace('/', Path.DirectorySeparatorChar));
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, found[file.Path]);
        }

        if (System.IO.Directory.Exists(target))
        {
            System.IO.Directory.Delete(target, recursive: true);
        }

        System.IO.Directory.Move(temp, target);
    } // !_Install()

    private IEnumerable<Candidate> _CollectFromDirectory(string directory)
    {
        foreach (var path in System.IO.Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var fileName = Path.GetFileName(path);
            if (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(path);
                foreach (var candidate in _CollectFromZip(zip, 1))
                {
                    yield return candidate;
                }
            }
            else if (new FileInfo(path).Length <= MaxFileSize)
            {
                yield return new Candidate(fileName, () => File.ReadAllBytes(path));
            }
        }
    } // !_CollectFromDirectory()

    private IEnumerable<Candidate> _CollectFromZip(ZipArchive zip, int depth)
    {
        foreach (var entry in zip.Entries)
        {
            if (entry.Length > MaxFileSize || string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            if (entry.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                if (depth >= MaxNestedZipDepth)
                {
                    continue;
                }

                using var nested = new ZipArchive(new MemoryStream(_ReadEntry(entry), writable: false), ZipArchiveMode.Read);
                foreach (var candidate in _CollectFromZip(nested, depth + 1))
                {
                    yield return candidate;
                }
            }
            else
            {
                var current = entry;
                yield return new Candidate(entry.Name, () => _ReadEntry(current));
            }
        }
    } // !_CollectFromZip()

    private byte[] _ReadEntry(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxFileSize)
            {
                throw new InvalidDataException($"The zip entry {entry.FullName} is larger than {MaxFileSize} bytes");
            }
        }

        return buffer.ToArray();
    } // !_ReadEntry()

    private async Task<byte[]> _ReadLimitedAsync(Stream body, RulePackId id, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await buffer.WriteAsync(chunk, 0, read, cancellationToken).ConfigureAwait(false);
            if (buffer.Length > MaxFileSize)
            {
                throw new RulePackException(id, $"The download is larger than {MaxFileSize} bytes");
            }
        }

        return buffer.ToArray();
    } // !_ReadLimitedAsync()

    private static string _Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record Candidate(string FileName, Func<byte[]> Read);
}
