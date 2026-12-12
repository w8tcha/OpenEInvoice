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

namespace OpenEInvoice.Validator;

/// <summary>
/// Describes a rule pack: where it comes from and which files of it the validator uses
/// </summary>
public sealed class RulePackInfo
{
    internal RulePackInfo(RulePackId id, string name, string version, string folderName, Uri? downloadUri, string? downloadSha256, string license, IReadOnlyList<RulePackFile> files)
    {
        Id = id;
        Name = name;
        Version = version;
        FolderName = folderName;
        DownloadUri = downloadUri;
        DownloadSha256 = downloadSha256;
        License = license;
        Files = files;
    }

    /// <summary>The rule pack id</summary>
    public RulePackId Id { get; }

    /// <summary>A readable name</summary>
    public string Name { get; }

    /// <summary>The version of the artefacts</summary>
    public string Version { get; }

    /// <summary>The folder below <see cref="RulePackStore.Directory"/> the pack is installed to</summary>
    public string FolderName { get; }

    /// <summary>The official download, or null if the pack must be imported from a local file</summary>
    public Uri? DownloadUri { get; }

    /// <summary>The SHA-256 hash of the download, lower case hex</summary>
    public string? DownloadSha256 { get; }

    /// <summary>The license of the artefacts. They are downloaded by the user, not shipped with OpenEInvoice.</summary>
    public string License { get; }

    /// <summary>The files the validator uses, with their pinned hashes</summary>
    public IReadOnlyList<RulePackFile> Files { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Name} {Version}";
}


/// <summary>
/// A file of a rule pack
/// </summary>
/// <param name="Path">The path below the pack folder, with forward slashes</param>
/// <param name="Sha256">The SHA-256 hash of the file, lower case hex</param>
public sealed record RulePackFile(string Path, string Sha256)
{
    /// <summary>The file name without folders</summary>
    public string FileName => Path.Substring(Path.LastIndexOf('/') + 1);
}
