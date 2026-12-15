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

/// <summary>Reading invoice XML into an <see cref="InvoiceDescriptor"/>: OpenEInvoice against ZUGFeRD-csharp 18.0.1.</summary>
[BenchmarkCategory("Xml", "Read")]
public class XmlReadBenchmarks
{
    private byte[] _xml = [];

    [Params("xRechnung CII.xml", "xRechnung UBL.xml", "EXTENDED_Warenrechnung.xml", "generated-100", "generated-1000")]
    public string Invoice { get; set; } = "";

    [GlobalSetup]
    public void Setup() => _xml = TestData.Get(Invoice);

    [Benchmark(Baseline = true, Description = "ZUGFeRD-csharp 18.0.1")]
    public object Upstream_Load() => Upstream.InvoiceDescriptor.Load(new MemoryStream(_xml, writable: false));

    [Benchmark(Description = "OpenEInvoice")]
    public object OpenEInvoice_Load() => InvoiceDescriptor.Load(new MemoryStream(_xml, writable: false));
}
