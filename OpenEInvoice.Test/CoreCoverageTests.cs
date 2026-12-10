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
public class CoreCoverageTests
{
    [TestMethod]
    public void OptionsBuilderCreatesEmptyOptions()
    {
        var options = InvoiceOptionsBuilder.Create().Build();

        Assert.IsFalse(options.IncludeXmlComments);
        Assert.IsFalse(options.AutomaticallyCleanInvalidCharacters);
        Assert.IsEmpty(options.XmlHeaderComments);
    }


    [TestMethod]
    public void OptionsBuilderConfiguresAllOptions()
    {
        var options = InvoiceOptionsBuilder.Create()
            .EnableXmlComments()
            .AutomaticallyCleanInvalidCharacters()
            .AddHeaderXmlComment("first")
            .AddHeaderXmlComment(" ")
            .AddHeaderXmlComment((string)null!)
            .AddHeaderXmlComment(["second", "third"])
            .Build();

        Assert.IsTrue(options.IncludeXmlComments);
        Assert.IsTrue(options.AutomaticallyCleanInvalidCharacters);
        CollectionAssert.AreEqual(new[] { "first", "second", "third" }, options.XmlHeaderComments);
    }


    [TestMethod]
    public void OptionsBuilderDefaultsDisableXmlComments()
    {
        var options = InvoiceOptionsBuilder.Create().EnableXmlComments().UseRecommendedDefaults().Build();

        Assert.IsFalse(options.IncludeXmlComments);
        Assert.IsFalse(InvoiceOptionsBuilder.CreateDefault().Build().IncludeXmlComments);
        Assert.IsFalse(InvoiceOptionsBuilder.Create().EnableXmlComments(false).Build().IncludeXmlComments);
    }


    [TestMethod]
    public void OptionsBuilderFromCopiesTheOptions()
    {
        var original = InvoiceOptionsBuilder.Create().EnableXmlComments().AddHeaderXmlComment("original").Build();

        var copy = InvoiceOptionsBuilder.From(original).AddHeaderXmlComment("added").AutomaticallyCleanInvalidCharacters().Build();

        Assert.AreNotSame(original, copy);
        Assert.IsTrue(copy.IncludeXmlComments);
        Assert.IsTrue(copy.AutomaticallyCleanInvalidCharacters);
        CollectionAssert.AreEqual(new[] { "original", "added" }, copy.XmlHeaderComments);
        // the original is not changed
        CollectionAssert.AreEqual(new[] { "original" }, original.XmlHeaderComments);
        Assert.IsFalse(original.AutomaticallyCleanInvalidCharacters);
    }


    [TestMethod]
    public void OptionsBuilderFromNullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => InvoiceOptionsBuilder.From(null!));
    }


    [TestMethod]
    public void HeaderCommentsAndXmlCommentsAreWrittenToTheInvoice()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.SetSeller("Seller", "12345", "City", "Street", CountryCodes.DE);
        descriptor.SetBuyer("Buyer", "12345", "City", "Street", CountryCodes.DE);
        var options = InvoiceOptionsBuilder.Create().AddHeaderXmlComment("Generated for a test").EnableXmlComments().Build();

        using var stream = new MemoryStream();
        descriptor.Save(stream, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, options);
        var xml = System.Text.Encoding.UTF8.GetString(stream.ToArray());

        Assert.Contains("<!--Generated for a test-->", xml);
    }


    [TestMethod]
    public void TradeCurrencyExchangeKeepsItsValues()
    {
        var withoutDate = new TradeCurrencyExchange(CurrencyCodes.USD, CurrencyCodes.EUR, 0.92m);
        var withDate = new TradeCurrencyExchange(CurrencyCodes.USD, CurrencyCodes.EUR, 0.93m, new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Unspecified));

        Assert.AreEqual(CurrencyCodes.USD, withoutDate.SourceCurrency);
        Assert.AreEqual(CurrencyCodes.EUR, withoutDate.TargetCurrency);
        Assert.AreEqual(0.92m, withoutDate.ConversionRate);
        Assert.IsNull(withoutDate.ConversionRateTimestamp);
        Assert.AreEqual(0.93m, withDate.ConversionRate);
        Assert.AreEqual(new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Unspecified), withDate.ConversionRateTimestamp);
    }


    [TestMethod]
    public void IllegalStreamExceptionKeepsMessage()
    {
        Assert.AreEqual("closed", new IllegalStreamException("closed").Message);
        Assert.AreEqual(string.Empty, new IllegalStreamException().Message);
    }


    [TestMethod]
    [DataRow("invoice.PDF", "application/pdf")]
    [DataRow("image.png", "image/png")]
    [DataRow("photo.jpg", "image/jpeg")]
    [DataRow("photo.JPEG", "image/jpeg")]
    [DataRow("data.csv", "text/csv")]
    [DataRow("sheet.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [DataRow("sheet.ods", "application/vnd.oasis.opendocument.spreadsheet")]
    [DataRow(@"C:\path\invoice.xml", "application/xml")]
    [DataRow("archive.zip", "application/octet-stream")]
    [DataRow("no-extension", "application/octet-stream")]
    [DataRow("trailing-dot.", "application/octet-stream")]
    [DataRow("", "application/octet-stream")]
    [DataRow("  ", "application/octet-stream")]
    [DataRow(null, "application/octet-stream")]
    public void MimeTypeMapperMapsSupportedExtensions(string filename, string expected)
    {
        Assert.AreEqual(expected, MimeTypeMapper.GetMimeType(filename));
    }


    [TestMethod]
    public void AdvancePaymentCollectsTaxesAndReference()
    {
        var advance = new AdvancePayment { PaidAmount = 119m };
        var tax = new Tax { BasisAmount = 100m, Percent = 19m, TaxAmount = 19m };

        Assert.AreSame(tax, advance.AddIncludedTradeTax(tax));
        Assert.Throws<ArgumentNullException>(() => advance.AddIncludedTradeTax(null!));
        Assert.AreSame(tax, advance.IncludedTradeTaxes.Single());

        advance.SetInvoiceReferencedDocument("R-0", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), InvoiceType.PrepaymentInvoice);
        var reference = advance.InvoiceSpecifiedReferencedDocument;
        advance.SetInvoiceReferencedDocument("R-00");

        Assert.AreSame(reference, advance.InvoiceSpecifiedReferencedDocument);
        Assert.AreEqual("R-00", reference.ID);
        Assert.IsNull(reference.IssueDateTime);
        Assert.IsNull(reference.TypeCode);
    }


    [TestMethod]
    public void TradeLineItemPriceAllowancesAndCharges()
    {
        var item = new TradeLineItem("1");
        item.AddTradeAllowance(CurrencyCodes.EUR, 100m, 10m, "Allowance", AllowanceReasonCodes.Discount)
            .AddTradeAllowance(CurrencyCodes.EUR, 100m, 5m, 5m, "Percent allowance")
            .AddTradeCharge(CurrencyCodes.EUR, 100m, 3m, "Charge", ChargeReasonCodes.Packing)
            .AddTradeCharge(CurrencyCodes.EUR, 100m, 2m, 2m, "Percent charge");

        Assert.HasCount(4, item.GetTradeAllowanceCharges());
        var allowances = item.GetTradeAllowances();
        var charges = item.GetTradeCharges();
        CollectionAssert.AreEqual(new[] { 10m, 5m }, allowances.Select(a => a.ActualAmount).ToArray());
        CollectionAssert.AreEqual(new[] { 3m, 2m }, charges.Select(c => c.ActualAmount).ToArray());
        Assert.AreEqual(AllowanceReasonCodes.Discount, allowances[0].ReasonCode);
        Assert.AreEqual(5m, allowances[1].ChargePercentage);
        Assert.AreEqual(ChargeReasonCodes.Packing, charges[0].ReasonCode);
        Assert.IsNull(charges[0].ChargePercentage);
        Assert.AreEqual(2m, charges[1].ChargePercentage);
        Assert.IsTrue(charges.All(c => c.ChargeIndicator));
        Assert.IsFalse(allowances.Any(a => a.ChargeIndicator));
    }


    [TestMethod]
    public void TradeLineItemSpecifiedAllowancesAndCharges()
    {
        var item = new TradeLineItem("1");
        item.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 100m, 10m, "Allowance")
            .AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 100m, 5m, 5m, "Percent allowance", AllowanceReasonCodes.Discount)
            .AddSpecifiedTradeCharge(CurrencyCodes.EUR, 100m, 3m, "Charge")
            .AddSpecifiedTradeCharge(CurrencyCodes.EUR, 100m, 2m, 2m, "Percent charge", ChargeReasonCodes.Packing);

        Assert.HasCount(2, item.GetSpecifiedTradeAllowances());
        Assert.HasCount(2, item.GetSpecifiedTradeCharges());
        Assert.AreEqual(5m, item.GetSpecifiedTradeAllowances()[1].ChargePercentage);
        Assert.AreEqual(ChargeReasonCodes.Packing, item.GetSpecifiedTradeCharges()[1].ReasonCode);
        // price level allowances and charges are kept apart
        Assert.IsEmpty(item.GetTradeAllowanceCharges());
    }


    [TestMethod]
    public void TradeLineItemFluentSetters()
    {
        var item = new TradeLineItem("2")
            .SetParentLineId("1")
            .SetLineStatus(LineStatusCodes.DocumentationClaim, LineStatusReasonCodes.DETAIL)
            .SetDeliveryNoteReferencedDocument("DN-1", new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified), "5")
            .SetContractReferencedDocument("C-1", new DateTime(2024, 1, 3, 0, 0, 0, DateTimeKind.Unspecified))
            .SetOrderReferencedDocument("PO-1", null, "7")
            .SetChargeFreeQuantity(1m, QuantityCodes.H87)
            .SetPackageQuantity(10m, QuantityCodes.C62)
            .SetBillingPeriod(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified))
            .AddIncludedReferencedProduct("Part", 2m, QuantityCodes.H87)
            .AddReceivableSpecifiedTradeAccountingAccount("4711", AccountingAccountTypeCodes.Financial)
            .AddAdditionalReferencedDocument("A-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.AAB, new DateTime(2024, 1, 4, 0, 0, 0, DateTimeKind.Unspecified))
            .AddAdditionalReferencedDocument("A-2", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, null, "Sheet", null, [1], "a.pdf", "https://example.org", "3");
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, "2024", "1234", "Class");
        item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, classCode: "9999");
        item.AddApplicableProductCharacteristic("Colour", "Red");

        Assert.AreEqual("1", item.AssociatedDocument.ParentLineID);
        Assert.AreEqual(LineStatusCodes.DocumentationClaim, item.AssociatedDocument.LineStatusCode);
        Assert.AreEqual(LineStatusReasonCodes.DETAIL, item.AssociatedDocument.LineStatusReasonCode);
        Assert.AreEqual("5", item.DeliveryNoteReferencedDocument.LineID);
        Assert.IsNull(item.ContractReferencedDocument.LineID);
        Assert.AreEqual("PO-1", item.BuyerOrderReferencedDocument.ID);
        Assert.AreEqual("7", item.BuyerOrderReferencedDocument.LineID);
        Assert.AreEqual(1m, item.ChargeFreeQuantity);
        Assert.AreEqual(QuantityCodes.H87, item.ChargeFreeUnitCode);
        Assert.AreEqual(10m, item.PackageQuantity);
        Assert.AreEqual(QuantityCodes.C62, item.PackageUnitCode);
        Assert.AreEqual(new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified), item.BillingPeriodEnd);
        Assert.AreEqual("Part", item.IncludedReferencedProducts.Single().Name);
        Assert.AreEqual("4711", item.ReceivableSpecifiedTradeAccountingAccounts.Single().TradeAccountID);
        Assert.HasCount(2, item.GetAdditionalReferencedDocuments());
        Assert.AreEqual(ReferenceTypeCodes.AAB, item.GetAdditionalReferencedDocuments()[0].ReferenceTypeCode);
        Assert.AreEqual("3", item.GetAdditionalReferencedDocuments()[1].LineID);
        Assert.IsTrue(item.AnyDesignatedProductClassifications());
        Assert.HasCount(2, item.GetDesignatedProductClassifications());
        Assert.AreEqual("Class", item.GetDesignatedProductClassificationsByClassCode("1234").Single().ClassName);
        Assert.IsEmpty(item.GetDesignatedProductClassificationsByClassCode("0000"));
        Assert.AreEqual("Red", item.ApplicableProductCharacteristics.Single().Value);
    }


    [TestMethod]
    public void NewTradeLineItemHasNoClassifications()
    {
        var item = new TradeLineItem("1");

        Assert.IsFalse(item.AnyDesignatedProductClassifications());
        Assert.AreEqual(TaxTypes.VAT, item.TaxType);
        Assert.AreEqual("1", item.AssociatedDocument.LineID);
    }
}
