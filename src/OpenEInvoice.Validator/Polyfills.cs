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

// Members of newer .NET versions that the validator uses, for its .NET Framework builds.
// The .NET 10 and later builds use the real members; nothing here is compiled for them.
#if NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.CompilerServices
{
#pragma warning disable S2094 // the compiler looks for this type by name
    /// <summary>Lets the compiler emit init-only setters and records</summary>
    internal static class IsExternalInit;
#pragma warning restore S2094

    /// <summary>Lets the compiler pass the argument expression to <c>ThrowIfNull</c></summary>
    [AttributeUsage(AttributeTargets.Parameter)]
    internal sealed class CallerArgumentExpressionAttribute(string parameterName) : Attribute
    {
        public string ParameterName { get; } = parameterName;
    }
}

namespace System.Collections.Generic
{
    /// <summary>Compares objects by reference</summary>
    internal sealed class ReferenceEqualityComparer : IEqualityComparer<object?>
    {
        public static ReferenceEqualityComparer Instance { get; } = new();

        private ReferenceEqualityComparer()
        {
        }

        public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

        public int GetHashCode(object? obj) => RuntimeHelpers.GetHashCode(obj!);
    }
}

namespace OpenEInvoice.Validator
{
    internal static class NetFrameworkPolyfills
    {
        extension(ArgumentNullException)
        {
            public static void ThrowIfNull(object? argument, [CallerArgumentExpression(nameof(argument))] string? paramName = null)
            {
                if (argument == null)
                {
                    throw new ArgumentNullException(paramName);
                }
            }
        }

        extension(OperatingSystem)
        {
            public static bool IsWindows() => Environment.OSVersion.Platform == PlatformID.Win32NT;
        }

        extension(Encoding)
        {
            public static Encoding Latin1 => Encoding.GetEncoding(28591);
        }

        extension(Convert)
        {
            public static string ToHexStringLower(byte[] bytes)
            {
                var builder = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes)
                {
                    builder.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        extension(SHA256)
        {
            public static byte[] HashData(byte[] source)
            {
                using var sha = SHA256.Create();
                return sha.ComputeHash(source);
            }
        }

        extension(File)
        {
            public static async Task WriteAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken)
            {
                using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
                await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
            }
        }

        extension(Stream stream)
        {
            public Task<int> ReadAsync(byte[] buffer, CancellationToken cancellationToken) => stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
        }

        extension(HttpContent content)
        {
            public Task<Stream> ReadAsStreamAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return content.ReadAsStreamAsync();
            }
        }

        extension(StreamReader reader)
        {
            /// <remarks>The read cannot be cancelled on .NET Framework; it ends when the process ends.</remarks>
            public Task<string> ReadToEndAsync(CancellationToken cancellationToken) => reader.ReadToEndAsync();
        }

        extension(Process process)
        {
            public async Task WaitForExitAsync(CancellationToken cancellationToken)
            {
                var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                process.EnableRaisingEvents = true;
                process.Exited += (_, _) => exited.TrySetResult(true);
                if (process.HasExited)
                {
                    exited.TrySetResult(true);
                }

                using (cancellationToken.Register(() => exited.TrySetCanceled(cancellationToken)))
                {
                    await exited.Task.ConfigureAwait(false);
                }

                // the redirected output has been read to its end as well
                process.WaitForExit();
            }

            /// <summary>Stops the process and, on Windows, the processes it started (veraPDF runs Java from a batch file)</summary>
            public void Kill(bool entireProcessTree)
            {
                if (entireProcessTree && OperatingSystem.IsWindows())
                {
                    using var taskkill = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), $"/PID {process.Id} /T /F")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    taskkill?.WaitForExit();
                    if (process.HasExited)
                    {
                        return;
                    }
                }

                process.Kill();
            }
        }
    }
}
#endif
