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
public class CoreEnumTests
{
    [TestMethod]
    public void EnumToStringUsesMappingAttributeOrMemberName()
    {
        Assert.AreEqual("380", InvoiceType.Invoice.EnumToString());
        Assert.AreEqual("EUR", CurrencyCodes.EUR.EnumToString());
        // no mapping attribute: member name
        Assert.AreEqual("VAT", TaxTypes.VAT.EnumToString());
        Assert.AreEqual("S", TaxCategoryCodes.S.EnumToString());
        // undefined values are written as their number
        Assert.AreEqual("12345", ((TaxTypes)12345).EnumToString());
    }


    [TestMethod]
    public void NullableEnumToStringReturnsEmptyStringForNull()
    {
        TaxTypes? none = null;
        InvoiceType? invoice = InvoiceType.Invoice;

        Assert.AreEqual(string.Empty, none.EnumToString());
        Assert.AreEqual("380", invoice.EnumToString());
    }


    [TestMethod]
    public void EnumToStringRefusesProfile()
    {
        Profile? profile = Profile.Basic;

        Assert.Throws<InvalidOperationException>(() => EnumExtensions.EnumToString(Profile.Basic));
        Assert.Throws<InvalidOperationException>(() => profile.EnumToString());
    }


    [TestMethod]
    public void StringToEnumMatchesMappingAttributeCaseInsensitively()
    {
        Assert.AreEqual(InvoiceType.Invoice, "380".StringToEnum<InvoiceType>());
        Assert.AreEqual(CurrencyCodes.EUR, "eur".StringToEnum<CurrencyCodes>());
        Assert.AreEqual(TaxTypes.VAT, "vat".StringToEnum<TaxTypes>());
        Assert.AreEqual(TransportModeCodes.Road, "3".StringToEnum<TransportModeCodes>());
    }


    [TestMethod]
    public void StringToNullableEnumReturnsNullForEmptyOrUnknownValues()
    {
        Assert.IsNull(((string)null!).StringToNullableEnum<CurrencyCodes>());
        Assert.IsNull("".StringToNullableEnum<CurrencyCodes>());
        Assert.IsNull("XYZ".StringToNullableEnum<CurrencyCodes>());
        Assert.AreEqual(CurrencyCodes.USD, "USD".StringToNullableEnum<CurrencyCodes>());
    }


    [TestMethod]
    public void StringToEnumDoesNotMapUnknownNumericCodesToArbitraryMembers()
    {
        // "5" is no UNTDID 1001 code; it must not become the sixth member of InvoiceType
        Assert.IsNull("5".StringToNullableEnum<InvoiceType>());
        // 380 is the code of Invoice, but not its numeric value
        Assert.IsNull("999".StringToNullableEnum<InvoiceType>());
        Assert.IsNull("1".StringToNullableEnum<CurrencyCodes>());
        Assert.IsNull("0".StringToNullableEnum<TaxCategoryCodes>());
        Assert.IsNull("-1".StringToNullableEnum<TaxTypes>());
        Assert.IsNull("1,2".StringToNullableEnum<TaxTypes>());
    }


    [TestMethod]
    public void StringToEnumIgnoresSurroundingWhiteSpace()
    {
        Assert.AreEqual(InvoiceType.Invoice, " 380\n ".StringToNullableEnum<InvoiceType>());
        Assert.AreEqual(CurrencyCodes.EUR, "\tEUR ".StringToEnum<CurrencyCodes>());
        Assert.AreEqual(TaxCategoryCodes.S, " S ".StringToNullableEnum<TaxCategoryCodes>());
        Assert.IsNull("   ".StringToNullableEnum<TaxCategoryCodes>());
    }


    [TestMethod]
    public void IntToEnumAndEnumToIntRoundTrip()
    {
        Assert.AreEqual(ZUGFeRDVersion.Version23, 230.IntToEnum<ZUGFeRDVersion>());
        Assert.AreEqual(230, ZUGFeRDVersion.Version23.EnumToInt());
        Assert.AreEqual(default, 231.IntToEnum<ZUGFeRDVersion>());
        Assert.AreEqual(AdditionalReferencedDocumentTypeCode.ReferenceDocument, 916.IntToEnum<AdditionalReferencedDocumentTypeCode>());
    }


    [TestMethod]
    public void InChecksNullableEnumMembership()
    {
        TaxCategoryCodes? none = null;
        TaxCategoryCodes? standard = TaxCategoryCodes.S;

        Assert.IsFalse(none.In(TaxCategoryCodes.S, TaxCategoryCodes.Z));
        Assert.IsTrue(standard.In(TaxCategoryCodes.S, TaxCategoryCodes.Z));
        Assert.IsFalse(standard.In(TaxCategoryCodes.Z));
        Assert.IsFalse(standard.In());
    }


    [TestMethod]
    public void ZUGFeRDVersionExtensions()
    {
        Assert.AreEqual("1.0", ZUGFeRDVersion.Version1.GetDottedVersion());
        Assert.AreEqual("2.0", ZUGFeRDVersion.Version20.GetDottedVersion());
        Assert.AreEqual("2.3", ZUGFeRDVersion.Version23.GetDottedVersion());
        Assert.AreEqual(string.Empty, ((ZUGFeRDVersion)1).GetDottedVersion());

        Assert.AreEqual("Version20", ZUGFeRDVersion.Version20.EnumToString());
        Assert.AreEqual(ZUGFeRDVersion.Version20, default(ZUGFeRDVersion).FromString("Version20"));
        Assert.AreEqual(ZUGFeRDVersion.Version23, default(ZUGFeRDVersion).FromString("version23"));
    }


    [TestMethod]
    public void TaxRegistrationSchemeIDFromString()
    {
        Assert.AreEqual(TaxRegistrationSchemeID.VA, default(TaxRegistrationSchemeID).FromString("VA"));
        Assert.AreEqual(TaxRegistrationSchemeID.FC, default(TaxRegistrationSchemeID).FromString("fc"));
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, default(TaxRegistrationSchemeID).FromString("XX"));
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, default(TaxRegistrationSchemeID).FromString(null!));
        Assert.AreEqual("VA", TaxRegistrationSchemeID.VA.EnumToString());
    }


    [TestMethod]
    public void TaxRegistrationSchemeIDFromStringRejectsNumbersAndTrims()
    {
        // "1" is not a scheme; it must not become the member with ordinal 1 (VA)
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, default(TaxRegistrationSchemeID).FromString("1"));
        Assert.AreEqual(TaxRegistrationSchemeID.Unknown, default(TaxRegistrationSchemeID).FromString("7"));
        Assert.AreEqual(TaxRegistrationSchemeID.VA, default(TaxRegistrationSchemeID).FromString(" VA "));
    }
}
