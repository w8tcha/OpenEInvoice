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
using System.Text;
using System.Xml;

namespace OpenEInvoice.Test;

[TestClass]
public class CoreInvoiceDescriptorTests
{
    private static string TempFile(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-core-{Guid.NewGuid():N}.xml");
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }


    [TestMethod]
    public void LoadFromFileReleasesTheFileWhenParsingFails()
    {
        // detected as CII 2.3, but not well-formed
        var path = TempFile("<rsm:CrossIndustryInvoice><ram:ID>urn:cen.eu:en16931:2017</ram:ID>");

        Assert.Throws<XmlException>(() => InvoiceDescriptor.Load(path));

        // the file must not be kept open by the failed load
        File.Delete(path);
        Assert.IsFalse(File.Exists(path));
    }


    private const string MinimalCii = @"<?xml version=""1.0"" encoding=""utf-8""?>
<rsm:CrossIndustryInvoice xmlns:rsm=""urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100"" xmlns:ram=""urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100"">
  <rsm:ExchangedDocumentContext>
    <ram:GuidelineSpecifiedDocumentContextParameter>
      <ram:ID>urn:factur-x.eu:1p0:minimum</ram:ID>
    </ram:GuidelineSpecifiedDocumentContextParameter>
  </rsm:ExchangedDocumentContext>
  <rsm:ExchangedDocument>
    <ram:ID>R-1</ram:ID>
  </rsm:ExchangedDocument>
</rsm:CrossIndustryInvoice>";


    /// <summary>
    /// A readable stream that cannot seek, like a network or decompression stream
    /// </summary>
    private sealed class ForwardOnlyStream(byte[] data) : Stream
    {
        private readonly MemoryStream _Inner = new(data);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _Inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }


    [TestMethod]
    public void LoadAndGetVersionRejectClosedStreamsWithIllegalStreamException()
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(MinimalCii));
        stream.Dispose();

        Assert.Throws<IllegalStreamException>(() => InvoiceDescriptor.Load(stream));
        Assert.Throws<IllegalStreamException>(() => InvoiceDescriptor.GetVersion(stream));
    }


    [TestMethod]
    public void LoadAndGetVersionRejectNullStream()
    {
        Assert.Throws<ArgumentNullException>(() => InvoiceDescriptor.Load((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => InvoiceDescriptor.GetVersion((Stream)null!));
    }


    [TestMethod]
    public void LoadAndGetVersionAcceptNonSeekableStreams()
    {
        var bytes = Encoding.UTF8.GetBytes(MinimalCii);

        Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(new ForwardOnlyStream(bytes)));
        var descriptor = InvoiceDescriptor.Load(new ForwardOnlyStream(bytes));
        Assert.AreEqual("R-1", descriptor.InvoiceNo);
        Assert.AreEqual(Profile.Minimum, descriptor.Profile);
    }


    [TestMethod]
    public void LoadAndGetVersionOfMissingFileNameTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-missing-{Guid.NewGuid():N}.xml");

        var loadException = Assert.Throws<FileNotFoundException>(() => InvoiceDescriptor.Load(path));
        var versionException = Assert.Throws<FileNotFoundException>(() => InvoiceDescriptor.GetVersion(path));

        Assert.AreEqual(path, loadException.FileName);
        Assert.AreEqual(path, versionException.FileName);
    }
}
