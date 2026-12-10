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
public class CoreXmlWriterTests
{
    private const string RamNamespace = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";

    private sealed class WriterFixture : IDisposable
    {
        private readonly MemoryStream _Stream = new();
        public ProfileAwareXmlTextWriter Writer { get; }

        public WriterFixture(Profile profile, bool clean = false)
        {
            Writer = new ProfileAwareXmlTextWriter(_Stream, profile, clean);
            Writer.SetNamespaces(new Dictionary<string, string> { { "ram", RamNamespace } });
        }

        public string Output()
        {
            Writer.Flush();
            return Encoding.UTF8.GetString(_Stream.ToArray());
        }

        public void Dispose()
        {
            Writer.Close();
            _Stream.Dispose();
        }
    }


    private static string Compact(string xml)
    {
        const string declaration = "<?xml version=\"1.0\" encoding=\"utf-8\"?>";
        var compact = string.Concat(xml.Split(new[] { '\r', '\n' }, StringSplitOptions.None).Select(l => l.Trim()));
        return compact.StartsWith(declaration, StringComparison.Ordinal) ? compact[declaration.Length..] : compact;
    }


    [TestMethod]
    public void EmptyElementsAreSuppressed()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "Empty");
        f.Writer.WriteStartElement("ram", "Nested");
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();
        f.Writer.WriteElementString("ram", "Value", "x");
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:Value>x</ram:Value></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void ContentInNestedElementFlushesAllAncestors()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "A");
        f.Writer.WriteStartElement("ram", "B");
        f.Writer.WriteElementString("ram", "C", "1");
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:A><ram:B><ram:C>1</ram:C></ram:B></ram:A></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void ForceWriteKeepsEmptyVisibleElements()
    {
        using var f = new WriterFixture(Profile.Basic);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "Mandatory", forceWrite: true);
        f.Writer.WriteEndElement();
        // forced, but not visible in Basic: still suppressed
        f.Writer.WriteStartElement("ram", "ExtendedOnly", Profile.Extended, forceWrite: true);
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:Mandatory /></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void ElementsOfOtherProfilesAreSuppressedIncludingChildren()
    {
        using var f = new WriterFixture(Profile.Basic);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "ExtendedOnly", Profile.Extended);
        f.Writer.WriteElementString("ram", "Child", "hidden");
        f.Writer.WriteStartElement("ram", "Grandchild", Profile.Basic);
        f.Writer.WriteElementString("ram", "Deep", "hidden");
        f.Writer.WriteAttributeString("attr", "hidden");
        f.Writer.WriteValue("hidden");
        f.Writer.WriteComment("hidden");
        f.Writer.WriteRawString("hidden");
        f.Writer.WriteRawIndention();
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();
        f.Writer.WriteElementString("ram", "BasicOrComfort", "shown", Profile.Basic | Profile.Comfort);
        f.Writer.WriteElementString("ram", "ComfortOnly", "hidden", Profile.Comfort);
        f.Writer.WriteEndElement();

        var output = Compact(f.Output());
        Assert.DoesNotContain("hidden", output);
        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:BasicOrComfort>shown</ram:BasicOrComfort></ram:Root>", output);
    }


    [TestMethod]
    public void AttributesCountAsContentAndRespectProfiles()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "ID");
        f.Writer.WriteAttributeString("schemeID", "0088");
        f.Writer.WriteAttributeString("extendedOnly", "x", Profile.Extended);
        f.Writer.WriteAttributeString("comfortToo", "y", Profile.Comfort | Profile.Extended);
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:ID schemeID=\"0088\" comfortToo=\"y\" /></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void PrefixedAttributesAreWrittenWithTheirPrefix()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteAttributeString("xmlns", "ram", RamNamespace);
        f.Writer.WriteElementString("ram", "A", "1");
        f.Writer.WriteEndElement();

        var doc = new XmlDocument();
        doc.LoadXml(f.Output());
        Assert.AreEqual(RamNamespace, doc.DocumentElement!.NamespaceURI);
        Assert.AreEqual("1", doc.DocumentElement.FirstChild!.InnerText);
    }


    [TestMethod]
    public void WriteValueAndCommentFlushPendingElements()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteComment("header");
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "A");
        f.Writer.WriteValue("value");
        f.Writer.WriteEndElement();
        f.Writer.WriteStartElement("ram", "B");
        f.Writer.WriteComment("comment");
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<!--header--><ram:Root xmlns:ram=\"{RamNamespace}\"><ram:A>value</ram:A><ram:B><!--comment--></ram:B></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void WriteOptionalElementStringSkipsBlankValues()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteOptionalElementString("ram", "Null", null!);
        f.Writer.WriteOptionalElementString("ram", "Blank", "  ");
        f.Writer.WriteOptionalElementString("ram", "Value", "v");
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:Value>v</ram:Value></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void ElementsWithoutPrefixUseExplicitNamespaceOrNone()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("", "Root");
        f.Writer.WriteElementString("", "Plain", null!, "a");
        f.Writer.WriteElementString("", "Qualified", "urn:test", "b");
        f.Writer.WriteEndElement();

        Assert.AreEqual("<Root><Plain>a</Plain><Qualified xmlns=\"urn:test\">b</Qualified></Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void ElementsWithNullPrefixAreWrittenWithoutPrefix()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement(null!, "Root");
        f.Writer.WriteStartElement(null!, "Child");
        f.Writer.WriteElementString(null!, "Plain", "a");
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        Assert.AreEqual("<Root><Child><Plain>a</Plain></Child></Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void IllegalCharactersAreRejectedByDefault()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");

        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteElementString("ram", "A", "a\u0001b"));
        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteOptionalElementString("ram", "A", "a\u0001b"));
        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteValue("a\u0001b"));
        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteComment("a\u0001b"));
        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteRawString("a\u0001b"));
        // a lone surrogate is not a valid XML character either
        Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteElementString("ram", "A", "a\uD800"));
    }


    [TestMethod]
    public void IllegalCharactersAreRemovedWhenCleaningIsEnabled()
    {
        using var f = new WriterFixture(Profile.Comfort, clean: true);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteElementString("ram", "A", "a\u0001b\uD800");
        f.Writer.WriteOptionalElementString("ram", "B", "c\u0002d");
        f.Writer.WriteStartElement("ram", "C");
        f.Writer.WriteValue("e\u0003f");
        f.Writer.WriteEndElement();
        f.Writer.WriteComment("g\u0004h");
        // supplementary plane characters (surrogate pairs) are kept
        f.Writer.WriteElementString("ram", "D", "\U0001F600");
        f.Writer.WriteEndElement();

        Assert.AreEqual($"<ram:Root xmlns:ram=\"{RamNamespace}\"><ram:A>ab</ram:A><ram:B>cd</ram:B><ram:C>ef</ram:C><!--gh--><ram:D>\U0001F600</ram:D></ram:Root>", Compact(f.Output()));
    }


    [TestMethod]
    public void IllegalCharactersInAttributesAreRejectedOrCleanedLikeElementValues()
    {
        // attribute values carry user data, too, e.g. the file name of an attachment
        using (var f = new WriterFixture(Profile.Comfort))
        {
            f.Writer.WriteStartElement("ram", "Root");
            Assert.Throws<IllegalCharacterException>(() => f.Writer.WriteAttributeString("filename", "a\u0001b.pdf"));
        }

        using (var f = new WriterFixture(Profile.Comfort, clean: true))
        {
            f.Writer.WriteStartElement("ram", "Root");
            f.Writer.WriteAttributeString("filename", "a\u0001b.pdf");
            f.Writer.WriteEndElement();

            Assert.AreEqual($"<ram:Root filename=\"ab.pdf\" xmlns:ram=\"{RamNamespace}\" />", Compact(f.Output()));
        }
    }


    [TestMethod]
    public void RawStringIsFollowedByIndentedEndElement()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteStartElement("ram", "Note");
        f.Writer.WriteRawString("line1\n");
        f.Writer.WriteRawIndention();
        f.Writer.WriteRawString("line2");
        f.Writer.WriteEndElement();
        f.Writer.WriteEndElement();

        var doc = new XmlDocument();
        doc.LoadXml(f.Output());
        var text = doc.DocumentElement!.FirstChild!.InnerText;
        var lines = text.Split('\n').Select(l => l.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "line1", "line2" }, lines);
    }


    [TestMethod]
    public void RawStringDirectlyInTheRootElementCanBeClosed()
    {
        using var f = new WriterFixture(Profile.Comfort);
        f.Writer.WriteStartElement("ram", "Root");
        f.Writer.WriteRawString("text");
        f.Writer.WriteEndElement();

        var doc = new XmlDocument();
        doc.LoadXml(f.Output());
        Assert.AreEqual("text", doc.DocumentElement!.InnerText);
    }


    [TestMethod]
    public void WriteStartDocumentVariantsWriteDeclaration()
    {
        using (var f = new WriterFixture(Profile.Comfort))
        {
            f.Writer.WriteStartDocument();
            f.Writer.WriteStartElement("ram", "Root", forceWrite: true);
            f.Writer.WriteEndElement();
            f.Writer.WriteEndDocument();
            Assert.Contains("<?xml version=\"1.0\" encoding=\"utf-8\"?>", f.Output());
        }

        using (var f = new WriterFixture(Profile.Comfort))
        {
            f.Writer.WriteStartDocument(true);
            f.Writer.WriteStartElement("ram", "Root", forceWrite: true);
            f.Writer.WriteEndElement();
            f.Writer.WriteEndDocument();
            Assert.Contains("standalone=\"yes\"", f.Output());
        }
    }


    [TestMethod]
    public void FileConstructorWritesWithGivenEncoding()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-writer-{Guid.NewGuid():N}.xml");
        try
        {
            var writer = new ProfileAwareXmlTextWriter(path, Encoding.Unicode, Profile.Basic);
            writer.SetNamespaces(new Dictionary<string, string> { { "ram", RamNamespace } });
            writer.WriteStartDocument();
            writer.WriteStartElement("ram", "Root");
            writer.WriteElementString("ram", "A", "ä");
            writer.WriteEndElement();
            writer.WriteEndDocument();
            writer.Close();

            var bytes = File.ReadAllBytes(path);
            // UTF-16 LE BOM
            Assert.AreEqual(0xFF, bytes[0]);
            Assert.AreEqual(0xFE, bytes[1]);
            var doc = new XmlDocument();
            doc.Load(path);
            Assert.AreEqual("ä", doc.DocumentElement!.InnerText);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
