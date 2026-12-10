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

/// <summary>
/// Tests for behaviour decided after the coverage round (validation, stream handling, API details).
/// </summary>
[TestClass]
public class OpenDecisionTests : TestBase
{
    [TestMethod]
    public void TestSaveToStreamValidatesLikeSaveToFile()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.SellerContact = null; // BR-DE-2: XRechnung requires the seller contact

        Assert.ThrowsExactly<MissingDataException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.XRechnung));
        Assert.ThrowsExactly<MissingDataException>(() => desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL));

        // profiles without that rule still accept the invoice
        desc.Save(new MemoryStream(), ZUGFeRDVersion.Version23, Profile.Comfort);
    } // !TestSaveToStreamValidatesLikeSaveToFile()


    [TestMethod]
    [DataRow(ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII)]
    // 2.0 EN16931 shares its identifier with 2.1+ and is detected as 2.3, so use Extended here
    [DataRow(ZUGFeRDVersion.Version20, Profile.Extended, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)]
    public void TestLoadReadsFromCurrentStreamPosition(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        var invoice = new MemoryStream();
        InvoiceProvider.CreateInvoice().Save(invoice, version, profile, format);

        // an invoice after other content: detection and loading must both start at the current position
        var stream = new MemoryStream();
        // e.g. an invoice of another version written before it into the same stream
        var other = new MemoryStream();
        InvoiceProvider.CreateInvoice().Save(other, version == ZUGFeRDVersion.Version1 ? ZUGFeRDVersion.Version23 : ZUGFeRDVersion.Version1, Profile.Extended);
        var prefix = other.ToArray();
        stream.Write(prefix, 0, prefix.Length);
        invoice.CopyTo(stream);
        stream.Position = prefix.Length;

        Assert.AreEqual(version, InvoiceDescriptor.GetVersion(stream));
        Assert.AreEqual(prefix.Length, stream.Position);
        Assert.AreEqual("471102", InvoiceDescriptor.Load(stream).InvoiceNo);
    } // !TestLoadReadsFromCurrentStreamPosition()


    [TestMethod]
    public void TestLoadDirectlyAfterSave()
    {
        var stream = new MemoryStream();
        InvoiceProvider.CreateInvoice().Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort);

        // Save() resets the position, no rewinding needed
        Assert.AreEqual(0, stream.Position);
        Assert.AreEqual("471102", InvoiceDescriptor.Load(stream).InvoiceNo);
    } // !TestLoadDirectlyAfterSave()


    [TestMethod]
    [DataRow(Profile.Minimum)]
    [DataRow(Profile.BasicWL)]
    public void TestValidatorReportsWrongTypeForVersion20MinimumAndBasicWL(Profile profile)
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = profile;

        var result = InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version20);
        Assert.IsTrue(result.Messages.Any(m => m.Contains("751")), string.Join(Environment.NewLine, result.Messages));
        Assert.IsFalse(result.IsValid);

        // the type is reported, not changed
        Assert.AreEqual(InvoiceType.Invoice, desc.Type);

        desc.Type = InvoiceType.InvoiceInformation;
        Assert.IsFalse(InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version20).Messages.Any(m => m.Contains("751")));

        // other versions and profiles are not affected
        desc.Type = InvoiceType.Invoice;
        Assert.IsFalse(InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version23).Messages.Any(m => m.Contains("751")));
        desc.Profile = Profile.Comfort;
        Assert.IsFalse(InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version20).Messages.Any(m => m.Contains("751")));
    } // !TestValidatorReportsWrongTypeForVersion20MinimumAndBasicWL()


    [TestMethod]
    public void TestTradeLineCommentItemOverloadsAreUnambiguous()
    {
        var desc = new InvoiceDescriptor();

        // positional calls always mean (comment, name, sellerAssignedID) with an automatic line id
        var auto = desc.AddTradeLineCommentItem("Comment text", "Name", "TEXT");
        Assert.AreEqual("Comment text", auto.AssociatedDocument.Notes[0].Content);
        Assert.AreEqual("Name", auto.Name);
        Assert.AreEqual("TEXT", auto.SellerAssignedID);
        Assert.AreEqual("1", auto.AssociatedDocument.LineID);

        var twoArgs = desc.AddTradeLineCommentItem("Second comment", "Name 2");
        Assert.AreEqual("Second comment", twoArgs.AssociatedDocument.Notes[0].Content);
        Assert.AreEqual("2", twoArgs.AssociatedDocument.LineID);

        // an explicit line id needs the dedicated method
        var explicitId = desc.AddTradeLineCommentItemWithLineID("C-10", "Third comment", "Name 3");
        Assert.AreEqual("C-10", explicitId.AssociatedDocument.LineID);
        Assert.AreEqual("Third comment", explicitId.AssociatedDocument.Notes[0].Content);
        Assert.AreEqual("Name 3", explicitId.Name);
    } // !TestTradeLineCommentItemOverloadsAreUnambiguous()


    [TestMethod]
    public void TestInvoiceOptionsBuilderBuildReturnsIndependentOptions()
    {
        var builder = InvoiceOptionsBuilder.Create().AddHeaderXmlComment("first");
        var built = builder.Build();

        builder.AddHeaderXmlComment("second").EnableXmlComments();

        CollectionAssert.AreEqual(new List<string> { "first" }, built.XmlHeaderComments);
        Assert.IsFalse(built.IncludeXmlComments);
        CollectionAssert.AreEqual(new List<string> { "first", "second" }, builder.Build().XmlHeaderComments);
    } // !TestInvoiceOptionsBuilderBuildReturnsIndependentOptions()


    [TestMethod]
    public void TestInvoiceOptionsBuilderListOverloadIgnoresNullAndBlankComments()
    {
        var options = InvoiceOptionsBuilder.Create()
            .AddHeaderXmlComment((List<string>?)null)
            .AddHeaderXmlComment(["valid", "", "   ", null])
            .Build();

        CollectionAssert.AreEqual(new List<string> { "valid" }, options.XmlHeaderComments);
    } // !TestInvoiceOptionsBuilderListOverloadIgnoresNullAndBlankComments()


    [TestMethod]
    public void TestBrDe17RespectsThrowExceptionsFlag()
    {
        var desc = InvoiceProvider.CreateInvoice();
        desc.Profile = Profile.XRechnung;
        desc.Type = InvoiceType.InvoiceInformation; // not allowed by BR-DE-17

        var writer = new InvoiceDescriptor23Writer();
        Assert.IsFalse(writer.Validate(desc, throwExceptions: false));
        Assert.ThrowsExactly<UnsupportedException>(() => writer.Validate(desc, throwExceptions: true));
    } // !TestBrDe17RespectsThrowExceptionsFlag()


    [TestMethod]
    public void TestUnsupportedProfileMessageNamesVersion()
    {
        var ex = Assert.ThrowsExactly<UnsupportedException>(() => Profile.Unknown.EnumToString(ZUGFeRDVersion.Version23));
        StringAssert.Contains(ex.Message, "2.3");
    } // !TestUnsupportedProfileMessageNamesVersion()


    [TestMethod]
    public void TestValidatorMessagesDoNotDependOnCulture()
    {
        var desc = InvoiceProvider.CreateInvoice();
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            var invariant = InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version23).Messages;

            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var german = InvoiceValidator.Validate(desc, ZUGFeRDVersion.Version23).Messages;

            CollectionAssert.AreEqual(invariant, german);
            Assert.IsTrue(german.Any(m => System.Text.RegularExpressions.Regex.IsMatch(m, @"\d\.\d{4}")), "amounts use '.' as decimal separator");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    } // !TestValidatorMessagesDoNotDependOnCulture()
}
