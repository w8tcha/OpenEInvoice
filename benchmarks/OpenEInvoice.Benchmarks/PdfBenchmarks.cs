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
using OpenEInvoice.Pdf;
using Upstream = s2industries.ZUGFeRD;
using UpstreamPdf = s2industries.ZUGFeRD.PDF;

namespace OpenEInvoice.Benchmarks;

/// <summary>Reading the invoice of a ZUGFeRD / Factur-X PDF: OpenEInvoice.Pdf against ZUGFeRD.PDF-csharp 18.0.1 (PDFsharp-extended).</summary>
[BenchmarkCategory("Pdf", "Read")]
public class PdfReadBenchmarks
{
    private byte[] _pdf = [];

    [Params("EN16931_Einfach.pdf", "EXTENDED_Warenrechnung.pdf", "XRECHNUNG_Elektron.pdf")]
    public string Pdf { get; set; } = "";

    [GlobalSetup]
    public void Setup() => _pdf = TestData.Get(Pdf);

    [Benchmark(Baseline = true, Description = "ZUGFeRD.PDF-csharp 18.0.1")]
    public object Upstream_LoadFromPdf() => UpstreamPdf.InvoicePdfProcessor.LoadFromPdf(new MemoryStream(_pdf, writable: false));

    [Benchmark(Description = "OpenEInvoice.Pdf")]
    public object OpenEInvoice_LoadFromPdf() => InvoicePdfProcessor.LoadFromPdf(new MemoryStream(_pdf, writable: false));
}

/// <summary>
/// Embedding the invoice XML into an existing PDF (PDF/A-3 conversion): OpenEInvoice.Pdf against
/// ZUGFeRD.PDF-csharp 18.0.1 (PDFsharp-extended).
/// </summary>
[BenchmarkCategory("Pdf", "Write")]
public class PdfWriteBenchmarks
{
    private byte[] _sourcePdf = [];
    private InvoiceDescriptor _invoice = null!;
    private Upstream.InvoiceDescriptor _upstreamInvoice = null!;
    private MemoryStream _output = null!;

    [Params(10, 1000)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _sourcePdf = TestData.Get("dummy.pdf");
        byte[] xml = TestData.Get(TestData.GeneratedPrefix + Lines.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _invoice = InvoiceDescriptor.Load(new MemoryStream(xml));
        _upstreamInvoice = Upstream.InvoiceDescriptor.Load(new MemoryStream(xml));
        _output = new MemoryStream();
    }

    [Benchmark(Baseline = true, Description = "ZUGFeRD.PDF-csharp 18.0.1")]
    public long Upstream_SaveToPdf()
    {
        _output.SetLength(0);
        UpstreamPdf.InvoicePdfProcessor.SaveToPdf(_output, Upstream.ZUGFeRDVersion.Version23, Upstream.Profile.Comfort, Upstream.ZUGFeRDFormats.CII,
            new MemoryStream(_sourcePdf, writable: false), _upstreamInvoice);
        return _output.Length;
    }

    [Benchmark(Description = "OpenEInvoice.Pdf")]
    public long OpenEInvoice_SaveToPdf()
    {
        _output.SetLength(0);
        InvoicePdfProcessor.SaveToPdf(_output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII,
            new MemoryStream(_sourcePdf, writable: false), _invoice);
        return _output.Length;
    }
}

/// <summary>
/// Rendering an invoice as PDF and creating a complete ZUGFeRD PDF without source PDF. OpenEInvoice only: the
/// upstream library has no PDF renderer (ZUGFeRD.Render produced HTML).
/// </summary>
[BenchmarkCategory("Pdf", "Render")]
public class PdfRenderBenchmarks
{
    private InvoiceDescriptor _invoice = null!;
    private MemoryStream _output = null!;

    [Params(10, 1000)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _invoice = TestData.CreateInvoice(Lines);
        _output = new MemoryStream();
    }

    [Benchmark(Baseline = true)]
    public long Render()
    {
        _output.SetLength(0);
        InvoicePdfRenderer.Render(_invoice, _output);
        return _output.Length;
    }

    [Benchmark]
    public long SaveToPdf_WithoutSource()
    {
        _output.SetLength(0);
        InvoicePdfProcessor.SaveToPdf(_output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, _invoice);
        return _output.Length;
    }
}
