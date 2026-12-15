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

using BenchmarkDotNet.Attributes;
using Upstream = s2industries.ZUGFeRD;

namespace OpenEInvoice.Benchmarks;

/// <summary>The output formats the write benchmarks cover.</summary>
public enum WriteTarget
{
    /// <summary>ZUGFeRD 2.3 / Factur-X, CII, profile EN 16931 (Comfort).</summary>
    Cii23_EN16931,

    /// <summary>XRechnung 3, CII syntax.</summary>
    XRechnung_CII,

    /// <summary>XRechnung 3, UBL syntax.</summary>
    XRechnung_UBL,

    /// <summary>ZUGFeRD 2.3, CII, profile Extended.</summary>
    Cii23_Extended,
}

/// <summary>
/// Writing an <see cref="InvoiceDescriptor"/> as XML: OpenEInvoice against ZUGFeRD-csharp 18.0.1. Both libraries get
/// the same invoice, read from the same generated XML in the setup; only <c>Save</c> is measured.
/// </summary>
[BenchmarkCategory("Xml", "Write")]
public class XmlWriteBenchmarks
{
    private InvoiceDescriptor _invoice = null!;
    private Upstream.InvoiceDescriptor _upstreamInvoice = null!;
    private MemoryStream _output = null!;

    [Params(WriteTarget.Cii23_EN16931, WriteTarget.XRechnung_CII, WriteTarget.XRechnung_UBL, WriteTarget.Cii23_Extended)]
    public WriteTarget Target { get; set; }

    [Params(10, 1000)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        byte[] xml = TestData.Get(TestData.GeneratedPrefix + Lines.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _invoice = InvoiceDescriptor.Load(new MemoryStream(xml));
        _upstreamInvoice = Upstream.InvoiceDescriptor.Load(new MemoryStream(xml));
        _output = new MemoryStream(capacity: xml.Length * 2);
    }

    [Benchmark(Baseline = true, Description = "ZUGFeRD-csharp 18.0.1")]
    public long Upstream_Save()
    {
        _output.SetLength(0);
        switch (Target)
        {
            case WriteTarget.Cii23_EN16931: _upstreamInvoice.Save(_output, Upstream.ZUGFeRDVersion.Version23, Upstream.Profile.Comfort, Upstream.ZUGFeRDFormats.CII); break;
            case WriteTarget.XRechnung_CII: _upstreamInvoice.Save(_output, Upstream.ZUGFeRDVersion.Version23, Upstream.Profile.XRechnung, Upstream.ZUGFeRDFormats.CII); break;
            case WriteTarget.XRechnung_UBL: _upstreamInvoice.Save(_output, Upstream.ZUGFeRDVersion.Version23, Upstream.Profile.XRechnung, Upstream.ZUGFeRDFormats.UBL); break;
            case WriteTarget.Cii23_Extended: _upstreamInvoice.Save(_output, Upstream.ZUGFeRDVersion.Version23, Upstream.Profile.Extended, Upstream.ZUGFeRDFormats.CII); break;
        }
        return _output.Length;
    }

    [Benchmark(Description = "OpenEInvoice")]
    public long OpenEInvoice_Save()
    {
        _output.SetLength(0);
        switch (Target)
        {
            case WriteTarget.Cii23_EN16931: _invoice.Save(_output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII); break;
            case WriteTarget.XRechnung_CII: _invoice.Save(_output, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII); break;
            case WriteTarget.XRechnung_UBL: _invoice.Save(_output, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL); break;
            case WriteTarget.Cii23_Extended: _invoice.Save(_output, ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII); break;
        }
        return _output.Length;
    }
}
