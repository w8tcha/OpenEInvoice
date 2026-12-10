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
using System.Globalization;
using System.Xml;

namespace OpenEInvoice.Test;

[TestClass]
public class CoreXmlUtilsTests
{
    private static XmlElement Root(string innerXml)
    {
        var doc = new XmlDocument();
        doc.LoadXml($"<root>{innerXml}</root>");
        return doc.DocumentElement!;
    }


    private static void RunInCulture(string cultureName, Action action)
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(cultureName);
            CultureInfo.CurrentUICulture = new CultureInfo(cultureName);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }


    [TestMethod]
    public void NodeExistsHandlesNullNodeMissingNodeAndInvalidXPath()
    {
        var root = Root("<a/>");

        Assert.IsFalse(XmlUtils.NodeExists(null!, "a"));
        Assert.IsTrue(XmlUtils.NodeExists(root, "a"));
        Assert.IsFalse(XmlUtils.NodeExists(root, "b"));
        Assert.IsFalse(XmlUtils.NodeExists(root, "a[["));
        // prefix without namespace manager is an XPathException, too
        Assert.IsFalse(XmlUtils.NodeExists(root, "ram:a"));
    }


    [TestMethod]
    public void NodeAsStringReturnsInnerTextOrDefault()
    {
        var root = Root("<a>x<b>y</b></a><e/>");

        Assert.AreEqual("xy", XmlUtils.NodeAsString(root, "a"));
        Assert.AreEqual("", XmlUtils.NodeAsString(root, "e", defaultValue: "d"));
        Assert.AreEqual("d", XmlUtils.NodeAsString(root, "missing", defaultValue: "d"));
        Assert.AreEqual("d", XmlUtils.NodeAsString(null!, "a", defaultValue: "d"));
        Assert.AreEqual("d", XmlUtils.NodeAsString(root, "a[[", defaultValue: "d"));
    }


    [TestMethod]
    public void NodeAsBoolInterpretsTrueAndOneAndFallsBackToDefault()
    {
        var root = Root("<t> TRUE </t><one>1</one><f>false</f><zero>0</zero><yes>yes</yes><empty></empty>");

        Assert.IsTrue(XmlUtils.NodeAsBool(root, "t", defaultValue: false));
        Assert.IsTrue(XmlUtils.NodeAsBool(root, "one", defaultValue: false));
        Assert.IsFalse(XmlUtils.NodeAsBool(root, "f"));
        Assert.IsFalse(XmlUtils.NodeAsBool(root, "zero"));
        Assert.IsFalse(XmlUtils.NodeAsBool(root, "yes"));

        // missing or empty values return the default, which is true unless specified
        Assert.IsTrue(XmlUtils.NodeAsBool(root, "missing"));
        Assert.IsFalse(XmlUtils.NodeAsBool(root, "missing", defaultValue: false));
        Assert.IsFalse(XmlUtils.NodeAsBool(root, "empty", defaultValue: false));
        Assert.IsTrue(XmlUtils.NodeAsBool(null!, "t"));
        Assert.IsFalse(XmlUtils.NodeAsBool(null!, "t", defaultValue: false));
    }


    [TestMethod]
    public void NodeAsIntParsesIntegersAndFallsBackToDefault()
    {
        var root = Root("<i>42</i><n>-7</n><d>4.2</d><s>abc</s>");

        Assert.AreEqual(42, XmlUtils.NodeAsInt(root, "i"));
        Assert.AreEqual(-7, XmlUtils.NodeAsInt(root, "n"));
        Assert.AreEqual(5, XmlUtils.NodeAsInt(root, "d", defaultValue: 5));
        Assert.AreEqual(5, XmlUtils.NodeAsInt(root, "s", defaultValue: 5));
        Assert.AreEqual(5, XmlUtils.NodeAsInt(root, "missing", defaultValue: 5));
        Assert.AreEqual(5, XmlUtils.NodeAsInt(null!, "i", defaultValue: 5));
    }


    [TestMethod]
    public void NodeAsDecimalUsesInvariantCultureRegardlessOfCurrentCulture()
    {
        var root = Root("<a>1234.56</a><b> -0.5 </b><c>100</c><d>abc</d><e></e>");

        foreach (var culture in new[] { "de-DE", "en-US", "fr-FR" })
        {
            RunInCulture(culture, () =>
            {
                Assert.AreEqual(1234.56m, XmlUtils.NodeAsDecimal(root, "a"), culture);
                Assert.AreEqual(-0.5m, XmlUtils.NodeAsDecimal(root, "b"), culture);
                Assert.AreEqual(100m, XmlUtils.NodeAsDecimal(root, "c"), culture);
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "d"), culture);
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "e"), culture);
                Assert.AreEqual(7m, XmlUtils.NodeAsDecimal(root, "missing", defaultValue: 7m), culture);
            });
        }

        Assert.AreEqual(3m, XmlUtils.NodeAsDecimal(null!, "a", defaultValue: 3m));
    }


    [TestMethod]
    public void NodeAsDecimalDoesNotTreatCommaAsThousandsSeparator()
    {
        // xs:decimal knows no group separators; "1,5" must not silently become 15
        var root = Root("<a>1,5</a><b>1,234.50</b><c>(5)</c><d>¤5</d>");

        foreach (var culture in new[] { "de-DE", "en-US" })
        {
            RunInCulture(culture, () =>
            {
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "a"), culture);
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "b"), culture);
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "c"), culture);
                Assert.IsNull(XmlUtils.NodeAsDecimal(root, "d"), culture);
            });
        }
    }


    [TestMethod]
    public void NodeAsDateTimeReadsFormat102And610()
    {
        var root = Root("<a format=\"102\"> 20240229 </a><b format=\"610\">202402</b>");

        Assert.AreEqual(new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "a"));
        Assert.AreEqual(new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "b"));
    }


    [TestMethod]
    public void NodeAsDateTimeRejectsWrongLengthForFixedFormats()
    {
        var root = Root("<a format=\"102\">2024022</a><b format=\"610\">2024021</b><c format=\"616\">20241</c>");

        Assert.Throws<Exception>(() => XmlUtils.NodeAsDateTime(root, "a"));
        Assert.Throws<Exception>(() => XmlUtils.NodeAsDateTime(root, "b"));
        Assert.Throws<Exception>(() => XmlUtils.NodeAsDateTime(root, "c"));
    }


    [TestMethod]
    public void NodeAsDateTimeReadsFormat616Weeks()
    {
        var root = Root("<a format=\"616\">202401</a><b format=\"616\">202400</b><c format=\"616\">202453</c>");

        Assert.AreEqual(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "a"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "b"));
        // 2024 has only 52 ISO weeks
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "c"));
    }


    [TestMethod]
    public void NodeAsDateTimeFallsBackToLengthBasedFormats()
    {
        var root = Root("<a>20240115</a><b>2024-01-15</b><c>2024-01-15+01:00</c><d>2024-01-15T13:45:30</d>");

        Assert.AreEqual(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "a"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "b"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "c"));
        var withTime = XmlUtils.NodeAsDateTime(root, "d");
        Assert.AreEqual(new DateTime(2024, 1, 15, 13, 45, 30, DateTimeKind.Unspecified), withTime);
        Assert.AreEqual(DateTimeKind.Unspecified, withTime?.Kind);
    }


    [TestMethod]
    public void NodeAsDateTimeReturnsDefaultForMissingAndNullForEmptyValues()
    {
        var root = Root("<empty>  </empty>");
        var fallback = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

        Assert.AreEqual(fallback, XmlUtils.NodeAsDateTime(root, "missing", defaultValue: fallback));
        Assert.AreEqual(fallback, XmlUtils.NodeAsDateTime(null!, "missing", defaultValue: fallback));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "empty", defaultValue: fallback));
    }


    [TestMethod]
    public void NodeAsDateTimeReturnsNullForNonNumericParts()
    {
        var root = Root("<a>2024AB15</a><b>2024-xx-15</b><c>2024-01-15Tab:00:00</c>");

        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "a"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "b"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "c"));
    }


    [TestMethod]
    public void NodeAsDateTimeReturnsNullForImpossibleDates()
    {
        var root = Root("<a format=\"102\">20240230</a><b>20241301</b><c>2024-1-5</c><d format=\"610\">202400</d><e>2024-02-30</e><f>2024-01-15T25:00:00</f>");

        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "a"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "b"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "c"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "d"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "e"));
        Assert.IsNull(XmlUtils.NodeAsDateTime(root, "f"));
    }


    [TestMethod]
    public void NodeAsDateTimeAcceptsXsdDatesAndDateTimesWithTimeZone()
    {
        var root = Root("<a>2024-01-15Z</a><b>2024-01-15-05:00</b><c>2024-01-15T13:45:30Z</c><d>2024-01-15T13:45:30.123+01:00</d><e>2024-01-15T13:45:30.5</e>");

        Assert.AreEqual(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "a"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "b"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 13, 45, 30, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "c"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 13, 45, 30, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "d"));
        Assert.AreEqual(new DateTime(2024, 1, 15, 13, 45, 30, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "e"));
    }


    [TestMethod]
    public void NodeAsDateTimeAcceptsNineteenCharacterDateTimesWithOtherSeparators()
    {
        var root = Root("<a>2024/01/15 13:45:30</a>");

        Assert.AreEqual(new DateTime(2024, 1, 15, 13, 45, 30, DateTimeKind.Unspecified), XmlUtils.NodeAsDateTime(root, "a"));
    }


    [TestMethod]
    public void NodeAsDateTimeRejectsUnsupportedLengths()
    {
        var root = Root("<a>2024-01-5</a>");

        Assert.Throws<UnsupportedException>(() => XmlUtils.NodeAsDateTime(root, "a"));
    }


    [TestMethod]
    public void NodeAsEnumMapsDefinedIntegersAndFallsBackToDefault()
    {
        var root = Root("<a>200</a><b>999</b><c>abc</c>");

        Assert.AreEqual(ZUGFeRDVersion.Version20, XmlUtils.NodeAsEnum<ZUGFeRDVersion>(root, "a"));
        Assert.AreEqual(ZUGFeRDVersion.Version1, XmlUtils.NodeAsEnum(root, "b", defaultValue: ZUGFeRDVersion.Version1));
        Assert.AreEqual(ZUGFeRDVersion.Version23, XmlUtils.NodeAsEnum(root, "c", defaultValue: ZUGFeRDVersion.Version23));
    }
}
