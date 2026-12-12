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

namespace OpenEInvoice.Test;

[TestClass]
public class CoreProfileTests
{
    [TestMethod]
    [DataRow(Profile.Basic, "urn:ferd:CrossIndustryDocument:invoice:1p0:basic")]
    [DataRow(Profile.Comfort, "urn:ferd:CrossIndustryDocument:invoice:1p0:comfort")]
    [DataRow(Profile.Extended, "urn:ferd:CrossIndustryDocument:invoice:1p0:extended")]
    public void Version1ProfileUrnsRoundTrip(Profile profile, string urn)
    {
        Assert.AreEqual(urn, profile.EnumToString(ZUGFeRDVersion.Version1));
        Assert.AreEqual(profile, Profile.FromString(urn));
    }


    [TestMethod]
    [DataRow(Profile.Minimum, "urn:zugferd.de:2p0:minimum")]
    [DataRow(Profile.Basic, "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic")]
    [DataRow(Profile.BasicWL, "urn:zugferd.de:2p0:basicwl")]
    [DataRow(Profile.Comfort, "urn:cen.eu:en16931:2017")]
    [DataRow(Profile.Extended, "urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended")]
    public void Version20ProfileUrnsRoundTrip(Profile profile, string urn)
    {
        Assert.AreEqual(urn, profile.EnumToString(ZUGFeRDVersion.Version20));
        Assert.AreEqual(profile, Profile.FromString(urn));
    }


    [TestMethod]
    [DataRow(Profile.Minimum, "urn:factur-x.eu:1p0:minimum")]
    [DataRow(Profile.Basic, "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic")]
    [DataRow(Profile.BasicWL, "urn:factur-x.eu:1p0:basicwl")]
    [DataRow(Profile.Comfort, "urn:cen.eu:en16931:2017")]
    [DataRow(Profile.Extended, "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended")]
    [DataRow(Profile.XRechnung1, "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2")]
    [DataRow(Profile.XRechnung, "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0")]
    [DataRow(Profile.EReporting, "urn.cpro.gouv.fr:1p0:ereporting")]
    public void Version23ProfileUrnsRoundTrip(Profile profile, string urn)
    {
        Assert.AreEqual(urn, profile.EnumToString(ZUGFeRDVersion.Version23));
        Assert.AreEqual(profile, Profile.FromString(urn));
    }


    [TestMethod]
    [DataRow("urn:ferd:invoice:1.0:basic", Profile.Basic)]
    [DataRow("urn:ferd:invoice:rc:basic", Profile.Basic)]
    [DataRow("urn:ferd:invoice:1.0:comfort", Profile.Comfort)]
    [DataRow("urn:ferd:invoice:rc:comfort", Profile.Comfort)]
    [DataRow("urn:ferd:CrossIndustryDocument:invoice:1p0:E", Profile.Comfort)]
    [DataRow("urn:ferd:invoice:1.0:extended", Profile.Extended)]
    [DataRow("urn:ferd:invoice:rc:extended", Profile.Extended)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:comfort", Profile.Comfort)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.0", Profile.XRechnung)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.1", Profile.XRechnung)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.2", Profile.XRechnung)]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3", Profile.XRechnung)]
    [DataRow("URN:FACTUR-X.EU:1P0:MINIMUM", Profile.Minimum)]
    [DataRow("urn:example:unknown", Profile.Unknown)]
    [DataRow("", Profile.Unknown)]
    public void FromStringMapsLegacyAndUnknownUrns(string urn, Profile expected)
    {
        Assert.AreEqual(expected, Profile.FromString(urn));
    }


    private static InvoiceDescriptor LoadCii(string guideline)
    {
        var xml = $"""
                   <?xml version="1.0" encoding="utf-8"?>
                   <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100" xmlns:udt="urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100">
                     <rsm:ExchangedDocumentContext>
                       <ram:GuidelineSpecifiedDocumentContextParameter>
                         <ram:ID>{guideline}</ram:ID>
                       </ram:GuidelineSpecifiedDocumentContextParameter>
                     </rsm:ExchangedDocumentContext>
                     <rsm:ExchangedDocument>
                       <ram:ID>471102</ram:ID>
                       <ram:TypeCode>380</ram:TypeCode>
                     </rsm:ExchangedDocument>
                   </rsm:CrossIndustryInvoice>
                   """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        return InvoiceDescriptor.Load(stream);
    }


    [TestMethod]
    public void XRechnungExtensionIdentifierIsReadAsXRechnung()
    {
        const string urn = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0";

        Assert.AreEqual(Profile.XRechnung, Profile.FromString(urn));

        var descriptor = LoadCii(urn);
        Assert.AreEqual(Profile.XRechnung, descriptor.Profile);
        Assert.AreEqual("471102", descriptor.InvoiceNo);
    }


    [TestMethod]
    public void GuidelineIdentifierOnItsOwnLineIsDetected()
    {
        var descriptor = LoadCii("\r\n        urn:cen.eu:en16931:2017\r\n\t");

        Assert.AreEqual(Profile.Comfort, descriptor.Profile);
        Assert.AreEqual("471102", descriptor.InvoiceNo);
    }


    [TestMethod]
    public void FromStringIgnoresSurroundingWhiteSpaceAndNull()
    {
        Assert.AreEqual(Profile.Comfort, Profile.FromString(" urn:cen.eu:en16931:2017\r\n "));
        Assert.AreEqual(Profile.Extended, Profile.FromString("\turn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended"));
        Assert.AreEqual(Profile.Unknown, Profile.FromString(null!));
    }


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    [DataRow(Profile.XRechnung)]
    [DataRow(Profile.XRechnung1)]
    [DataRow(Profile.EReporting)]
    [DataRow(Profile.Unknown)]
    public void Version1RejectsProfilesItDoesNotKnow(Profile profile)
    {
        Assert.Throws<Exception>(() => profile.EnumToString(ZUGFeRDVersion.Version1));
    }


    [TestMethod]
    [DataRow(Profile.XRechnung)]
    [DataRow(Profile.XRechnung1)]
    [DataRow(Profile.EReporting)]
    [DataRow(Profile.Unknown)]
    public void Version20RejectsProfilesItDoesNotKnow(Profile profile)
    {
        Assert.Throws<Exception>(() => profile.EnumToString(ZUGFeRDVersion.Version20));
    }


    [TestMethod]
    public void Version23RejectsUnknownAndCombinedProfiles()
    {
        Assert.Throws<Exception>(() => Profile.Unknown.EnumToString(ZUGFeRDVersion.Version23));
        Assert.Throws<Exception>(() => (Profile.Basic | Profile.Comfort).EnumToString(ZUGFeRDVersion.Version23));
    }


    [TestMethod]
    public void EnumToStringRejectsUndefinedVersion()
    {
        Assert.Throws<UnsupportedException>(() => Profile.Basic.EnumToString((ZUGFeRDVersion)999));
    }


    [TestMethod]
    [DataRow(Profile.Minimum, "MINIMUM")]
    [DataRow(Profile.Basic, "BASIC")]
    [DataRow(Profile.BasicWL, "BASIC WL")]
    [DataRow(Profile.Comfort, "EN 16931")]
    [DataRow(Profile.Extended, "EXTENDED")]
    [DataRow(Profile.XRechnung, "XRECHNUNG")]
    [DataRow(Profile.XRechnung1, "XRECHNUNG")]
    [DataRow(Profile.EReporting, "EREPORTING")]
    public void GetXMPNameMatchesFacturXConformanceLevels(Profile profile, string expected)
    {
        Assert.AreEqual(expected, profile.GetXMPName());
    }


    [TestMethod]
    public void InChecksProfileMembership()
    {
        Assert.IsTrue(Profile.Basic.In(Profile.Minimum, Profile.Basic));
        Assert.IsFalse(Profile.Extended.In(Profile.Minimum, Profile.Basic));
        Assert.IsFalse(Profile.Extended.In());
    }
}
