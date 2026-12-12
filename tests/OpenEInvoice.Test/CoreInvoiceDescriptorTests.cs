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


    private const string MinimalCii = """
                                      <?xml version="1.0" encoding="utf-8"?>
                                      <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100">
                                        <rsm:ExchangedDocumentContext>
                                          <ram:GuidelineSpecifiedDocumentContextParameter>
                                            <ram:ID>urn:factur-x.eu:1p0:minimum</ram:ID>
                                          </ram:GuidelineSpecifiedDocumentContextParameter>
                                        </rsm:ExchangedDocumentContext>
                                        <rsm:ExchangedDocument>
                                          <ram:ID>R-1</ram:ID>
                                        </rsm:ExchangedDocument>
                                      </rsm:CrossIndustryInvoice>
                                      """;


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


    [TestMethod]
    [DataRow(@"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Einfach.xml", ZUGFeRDVersion.Version1)]
    [DataRow(@"..\..\..\..\..\demodata\zugferd20\zugferd_2p0_BASIC_Einfach.xml", ZUGFeRDVersion.Version20)]
    [DataRow(@"..\..\..\..\..\demodata\zugferd22\zugferd_23_namespace.xml", ZUGFeRDVersion.Version23)]
    [DataRow(@"..\..\..\..\..\demodata\xRechnung\xRechnung UBL.xml", ZUGFeRDVersion.Version23)]
    [DataRow(@"..\..\..\..\..\demodata\xRechnung\xRechnung CII.xml", ZUGFeRDVersion.Version23)]
    public void GetVersionDetectsEveryVersionFromFileAndStream(string relativePath, ZUGFeRDVersion expected)
    {
        var path = relativePath.Replace('\\', Path.DirectorySeparatorChar);

        Assert.AreEqual(expected, InvoiceDescriptor.GetVersion(path));
        using var stream = File.OpenRead(path);
        stream.Position = 7;
        Assert.AreEqual(expected, InvoiceDescriptor.GetVersion(stream));
        // detection must not move the stream
        Assert.AreEqual(7, stream.Position);
    }


    [TestMethod]
    public void UnknownDocumentsAreRejectedWithUnsupportedException()
    {
        var path = TempFile("<?xml version=\"1.0\"?><Invoice><ID>urn:example:not-an-invoice</ID></Invoice>");
        try
        {
            Assert.Throws<UnsupportedException>(() => InvoiceDescriptor.GetVersion(path));
            Assert.Throws<UnsupportedException>(() => InvoiceDescriptor.Load(path));
            using var stream = File.OpenRead(path);
            Assert.Throws<UnsupportedException>(() => InvoiceDescriptor.GetVersion(stream));
            Assert.Throws<UnsupportedException>(() => InvoiceDescriptor.Load(stream));
        }
        finally
        {
            File.Delete(path);
        }
    }


    [TestMethod]
    public void SaveRejectsUndefinedVersion()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        using var stream = new MemoryStream();

        Assert.Throws<UnsupportedException>(() => descriptor.Save(stream, (ZUGFeRDVersion)999));
    }


    [TestMethod]
    public void CreateInvoiceSetsHeaderFields()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 3, 4, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.CHF, "REF-1");

        Assert.AreEqual("R-1", descriptor.InvoiceNo);
        Assert.AreEqual(new DateTime(2024, 3, 4, 0, 0, 0, DateTimeKind.Unspecified), descriptor.InvoiceDate);
        Assert.AreEqual(CurrencyCodes.CHF, descriptor.Currency);
        Assert.AreEqual("REF-1", descriptor.PaymentReference);
        Assert.AreEqual(InvoiceType.Invoice, descriptor.Type);
        Assert.IsFalse(descriptor.AnyTradeLineItems());
        Assert.IsFalse(descriptor.AnyApplicableTradeTaxes());
        Assert.IsFalse(descriptor.AnyCreditorFinancialAccount());
        Assert.IsFalse(descriptor.AnyDebitorFinancialAccount());
        Assert.IsFalse(descriptor.AnyReceivableSpecifiedTradeAccountingAccounts());
    }


    [TestMethod]
    public void PartyAndContactSettersStoreAllValues()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        var legal = new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001123452", "Legal");

        descriptor.SetBuyer("Buyer", "12345", "City", "Street", CountryCodes.AT, "B-1", new GlobalID(GlobalIDSchemeIdentifiers.GLN, "1"), "Receiver", legal, "Tyrol", "Line 3");
        descriptor.SetSeller("Seller", "54321", "Town", "Road", CountryCodes.DE, "S-1", null, null, "Description", "Bavaria", "Seller line 3");
        descriptor.SetBuyerContact("Buyer Contact", "Purchasing", "buyer@example.org", "+49 1", "+49 2");
        descriptor.SetSellerContact(emailAddress: "seller@example.org");
        descriptor.SetSpecifiedProcuringProject("P-1", "Project");

        Assert.AreEqual("Buyer", descriptor.Buyer.Name);
        Assert.AreEqual("B-1", descriptor.Buyer.ID.ID);
        Assert.IsNull(descriptor.Buyer.ID.SchemeID);
        Assert.AreEqual("Receiver", descriptor.Buyer.ContactName);
        Assert.AreEqual("Tyrol", descriptor.Buyer.CountrySubdivisionName);
        Assert.AreEqual("Line 3", descriptor.Buyer.AddressLine3);
        Assert.AreEqual(CountryCodes.AT, descriptor.Buyer.Country);
        Assert.AreSame(legal, descriptor.Buyer.SpecifiedLegalOrganization);
        Assert.AreEqual("1", descriptor.Buyer.GlobalID.ID);

        Assert.AreEqual("Description", descriptor.Seller.Description);
        Assert.AreEqual("Bavaria", descriptor.Seller.CountrySubdivisionName);
        Assert.AreEqual("Seller line 3", descriptor.Seller.AddressLine3);

        Assert.AreEqual("Buyer Contact", descriptor.BuyerContact.Name);
        Assert.AreEqual("Purchasing", descriptor.BuyerContact.OrgUnit);
        Assert.AreEqual("buyer@example.org", descriptor.BuyerContact.EmailAddress);
        Assert.AreEqual("+49 1", descriptor.BuyerContact.PhoneNo);
        Assert.AreEqual("+49 2", descriptor.BuyerContact.FaxNo);
        Assert.AreEqual("", descriptor.SellerContact.Name);
        Assert.AreEqual("seller@example.org", descriptor.SellerContact.EmailAddress);

        Assert.AreEqual("P-1", descriptor.SpecifiedProcuringProject.ID);
        Assert.AreEqual("Project", descriptor.SpecifiedProcuringProject.Name);
    }


    [TestMethod]
    public void TaxRegistrationsAreKeptPerParty()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddBuyerTaxRegistration("DE1", TaxRegistrationSchemeID.VA);
        descriptor.AddSellerTaxRegistration("DE2", TaxRegistrationSchemeID.VA);
        descriptor.AddSellerTaxRegistration("201/113/40209", TaxRegistrationSchemeID.FC);
        descriptor.AddSellerTaxRepresentativeTaxRegistration("DE3", TaxRegistrationSchemeID.VA);
        descriptor.AddShipToTaxRegistration("DE4", TaxRegistrationSchemeID.VA);
        descriptor.AddInvoiceeTaxRegistration("DE5", TaxRegistrationSchemeID.FC);

        Assert.AreEqual("DE1", descriptor.GetBuyerTaxRegistration().Single().No);
        Assert.AreSequenceEqual(["DE2", "201/113/40209"], [.. descriptor.GetSellerTaxRegistration().Select(t => t.No)]);
        Assert.AreEqual(TaxRegistrationSchemeID.FC, descriptor.GetSellerTaxRegistration()[1].SchemeID);
        Assert.AreEqual("DE3", descriptor.GetSellerTaxRepresentativeTaxRegistration().Single().No);
        Assert.AreEqual("DE4", descriptor.GetShipToTaxRegistration().Single().No);
        Assert.AreEqual(TaxRegistrationSchemeID.FC, descriptor.GetInvoiceeTaxRegistration().Single().SchemeID);
    }


    [TestMethod]
    public void DocumentLevelAllowancesAndChargesAreSeparated()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, "Discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.Discount);
        descriptor.AddTradeAllowance(200m, CurrencyCodes.EUR, 20m, 10m, "Percent discount", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.AddTradeCharge(50m, CurrencyCodes.EUR, 5m, "Freight", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.Packing);
        descriptor.AddTradeCharge(null, CurrencyCodes.EUR, 7m, 3.5m, "Percent charge", TaxTypes.VAT, TaxCategoryCodes.Z, 0m);

        var allowances = descriptor.GetTradeAllowances();
        var charges = descriptor.GetTradeCharges();

        Assert.HasCount(2, allowances);
        Assert.HasCount(2, charges);
        Assert.IsFalse(allowances.Any(a => a.ChargeIndicator));
        Assert.IsTrue(charges.All(c => c.ChargeIndicator));

        Assert.AreEqual(10m, allowances[0].ActualAmount);
        Assert.AreEqual(10m, allowances[0].Amount);
        Assert.IsNull(allowances[0].ChargePercentage);
        Assert.AreEqual(AllowanceReasonCodes.Discount, allowances[0].ReasonCode);
        Assert.AreEqual(10m, allowances[1].ChargePercentage);
        Assert.AreEqual(200m, allowances[1].BasisAmount);

        Assert.AreEqual(ChargeReasonCodes.Packing, charges[0].ReasonCode);
        Assert.IsNull(charges[0].ChargePercentage);
        Assert.AreEqual(3.5m, charges[1].ChargePercentage);
        Assert.IsNull(charges[1].BasisAmount);
        Assert.AreEqual(TaxCategoryCodes.Z, charges[1].Tax.CategoryCode);
        Assert.AreEqual(0m, charges[1].Tax.Percent);
    }


    [TestMethod]
    public void PaymentTermsCanBeAddedAndCleared()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddTradePaymentTerms("2% Skonto", new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Unspecified), PaymentTermsType.Skonto, 14, 2m, 100m, 2m, new DateTime(2024, 1, 14, 0, 0, 0, DateTimeKind.Unspecified));

        var terms = descriptor.GetTradePaymentTerms().Single();
        Assert.AreEqual("2% Skonto", terms.Description);
        Assert.AreEqual(PaymentTermsType.Skonto, terms.PaymentTermsType);
        Assert.AreEqual(14, terms.DueDays);
        Assert.AreEqual(2m, terms.Percentage);
        Assert.AreEqual(100m, terms.BaseAmount);
        Assert.AreEqual(2m, terms.ActualAmount);
        Assert.AreEqual(new DateTime(2024, 1, 14, 0, 0, 0, DateTimeKind.Unspecified), terms.MaturityDate);

        descriptor.ClearTradePaymentTerms();
        Assert.IsEmpty(descriptor.GetTradePaymentTerms());
    }


    [TestMethod]
    public void PaymentMeansSettersReplacePreviousPaymentMeans()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);

        descriptor.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, "Info", "DE98ZZZ09999999999", "MANDATE");
        Assert.AreEqual(PaymentMeansTypeCodes.SEPACreditTransfer, descriptor.PaymentMeans.TypeCode);
        Assert.AreEqual("DE98ZZZ09999999999", descriptor.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual("MANDATE", descriptor.PaymentMeans.SEPAMandateReference);

        descriptor.SetPaymentMeansSepaDirectDebit("CREDITOR", "MANDATE-2", "Direct debit");
        Assert.AreEqual(PaymentMeansTypeCodes.SEPADirectDebit, descriptor.PaymentMeans.TypeCode);
        Assert.AreEqual("CREDITOR", descriptor.PaymentMeans.SEPACreditorIdentifier);
        Assert.AreEqual("Direct debit", descriptor.PaymentMeans.Information);

        descriptor.SetPaymentMeansBankCard("1234", "Max Mustermann", "Card");
        Assert.AreEqual(PaymentMeansTypeCodes.BankCard, descriptor.PaymentMeans.TypeCode);
        Assert.AreEqual("1234", descriptor.PaymentMeans.FinancialCard.Id);
        Assert.AreEqual("Max Mustermann", descriptor.PaymentMeans.FinancialCard.CardholderName);
        Assert.AreEqual("Card", descriptor.PaymentMeans.Information);
        Assert.IsNull(descriptor.PaymentMeans.SEPACreditorIdentifier);
    }


    [TestMethod]
    public void FinancialAccountsAndAccountingAccounts()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001", "ID", "12030000", "Bank", "Owner");
        descriptor.AddDebitorFinancialAccount("DE02500105170137075030", "INGDDEFFXXX", bankName: "Other bank");
        descriptor.AddReceivableSpecifiedTradeAccountingAccount("4711", AccountingAccountTypeCodes.Financial);

        Assert.IsTrue(descriptor.AnyCreditorFinancialAccount());
        Assert.IsTrue(descriptor.AnyDebitorFinancialAccount());
        Assert.IsTrue(descriptor.AnyReceivableSpecifiedTradeAccountingAccounts());

        var creditor = descriptor.GetCreditorFinancialAccounts().Single();
        Assert.AreEqual("DE02120300000000202051", creditor.IBAN);
        Assert.AreEqual("BYLADEM1001", creditor.BIC);
        Assert.AreEqual("12030000", creditor.Bankleitzahl);
        Assert.AreEqual("Owner", creditor.Name);
        var debitor = descriptor.GetDebitorFinancialAccounts().Single();
        Assert.AreEqual("Other bank", debitor.BankName);
        Assert.IsNull(debitor.Name);
        var account = descriptor.GetReceivableSpecifiedTradeAccountingAccounts().Single();
        Assert.AreEqual("4711", account.TradeAccountID);
        Assert.AreEqual(AccountingAccountTypeCodes.Financial, account.TradeAccountTypeCode);
    }


    [TestMethod]
    public void ReferencedDocumentSetters()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        var date = new DateTime(2023, 12, 1, 0, 0, 0, DateTimeKind.Unspecified);

        descriptor.SetBuyerOrderReferenceDocument("PO-1", date);
        descriptor.SetDespatchAdviceReferencedDocument("DA-1", date);
        descriptor.SetReceivingAdviceReferencedDocument("RA-1");
        descriptor.SetDeliveryNoteReferenceDocument("DN-1", date);
        descriptor.SetContractReferencedDocument("C-1", null);
        descriptor.AddInvoiceReferencedDocument("R-0", date, InvoiceType.Correction);
        descriptor.AddInvoiceReferencedDocument("R-00");
        descriptor.AddAdditionalReferencedDocument("A-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, date, "Sheet", ReferenceTypeCodes.AAB, [1, 2], "sheet.pdf", "https://example.org");

        Assert.AreEqual("PO-1", descriptor.OrderNo);
        Assert.AreEqual(date, descriptor.OrderDate);
        Assert.AreEqual("DA-1", descriptor.DespatchAdviceReferencedDocument.ID);
        Assert.AreEqual(date, descriptor.DespatchAdviceReferencedDocument.IssueDateTime);
        Assert.AreEqual("RA-1", descriptor.ReceivingAdviceReferencedDocument.ID);
        Assert.IsNull(descriptor.ReceivingAdviceReferencedDocument.IssueDateTime);
        Assert.AreEqual("DN-1", descriptor.DeliveryNoteReferencedDocument.ID);
        Assert.AreEqual("C-1", descriptor.ContractReferencedDocument.ID);
        Assert.IsNull(descriptor.ContractReferencedDocument.IssueDateTime);

        var invoiceReferences = descriptor.GetInvoiceReferencedDocuments();
        Assert.HasCount(2, invoiceReferences);
        Assert.AreEqual(InvoiceType.Correction, invoiceReferences[0].TypeCode);
        Assert.IsNull(invoiceReferences[1].TypeCode);

        var additional = descriptor.GetAdditionalReferencedDocuments().Single();
        Assert.AreEqual("A-1", additional.ID);
        Assert.AreEqual(AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, additional.TypeCode);
        Assert.AreEqual(ReferenceTypeCodes.AAB, additional.ReferenceTypeCode);
        Assert.AreEqual("sheet.pdf", additional.Filename);
        Assert.AreEqual("https://example.org", additional.URIID);
        Assert.AreSequenceEqual(new byte[] { 1, 2 }, additional.AttachmentBinaryObject);
    }


    [TestMethod]
    public void TotalsTaxesNotesAndServiceCharges()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.SetTotals(100m, 5m, 10m, 95m, 18.05m, 113.05m, 13.05m, 100m, 0m);
        var tax = descriptor.AddApplicableTradeTax(95m, 19m, 18.05m, TaxTypes.VAT, TaxCategoryCodes.S, 5m, TaxExemptionReasonCodes.VATEX_EU_79_C, "reason", 100m);
        descriptor.AddNote("Note", SubjectCodes.AAI, ContentCodes.EEV);
        descriptor.AddLogisticsServiceCharge(5m, "Shipping", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        descriptor.SetTaxTotalInAccountingCurrency(20m, CurrencyCodes.CHF);
        descriptor.SetBillingPeriod(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified)).SetBillingPeriod(null, new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified));
        var advance = descriptor.AddAdvancePayment(13.05m, new DateTime(2023, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));

        Assert.AreEqual(100m, descriptor.LineTotalAmount);
        Assert.AreEqual(5m, descriptor.ChargeTotalAmount);
        Assert.AreEqual(10m, descriptor.AllowanceTotalAmount);
        Assert.AreEqual(95m, descriptor.TaxBasisAmount);
        Assert.AreEqual(18.05m, descriptor.TaxTotalAmount);
        Assert.AreEqual(113.05m, descriptor.GrandTotalAmount);
        Assert.AreEqual(13.05m, descriptor.TotalPrepaidAmount);
        Assert.AreEqual(100m, descriptor.DuePayableAmount);
        Assert.AreEqual(0m, descriptor.RoundingAmount);

        Assert.IsTrue(descriptor.AnyApplicableTradeTaxes());
        Assert.AreSame(tax, descriptor.GetApplicableTradeTaxes().Single());
        Assert.AreEqual(5m, tax.AllowanceChargeBasisAmount);
        Assert.AreEqual(100m, tax.LineTotalBasisAmount);
        Assert.AreEqual(TaxExemptionReasonCodes.VATEX_EU_79_C, tax.ExemptionReasonCode);

        var note = descriptor.GetNotes().Single();
        Assert.AreEqual("Note", note.Content);
        Assert.AreEqual(SubjectCodes.AAI, note.SubjectCode);
        Assert.AreEqual(ContentCodes.EEV, note.ContentCode);

        var serviceCharge = descriptor.GetLogisticsServiceCharges().Single();
        Assert.AreEqual(5m, serviceCharge.Amount);
        Assert.AreEqual("Shipping", serviceCharge.Description);
        Assert.AreEqual(19m, serviceCharge.Tax.Percent);

        Assert.AreEqual(20m, descriptor.TaxTotalAmountInAccountingCurrency);
        Assert.AreEqual(CurrencyCodes.CHF, descriptor.TaxCurrency);

        Assert.IsNull(descriptor.BillingPeriodStart);
        Assert.AreEqual(new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified), descriptor.BillingPeriodEnd);

        Assert.AreSame(advance, descriptor.GetAdvancePayments().Single());
        Assert.AreEqual(13.05m, advance.PaidAmount);
    }


    [TestMethod]
    public void TradeLineItemsGetSequentialIdsAfterTheHighestNumericId()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);

        var first = descriptor.AddTradeLineItem("A", 1m, QuantityCodes.H87);
        var second = descriptor.AddTradeLineItem("B", 1m, QuantityCodes.H87);
        descriptor.AddTradeLineItem("10", "C", 1m, QuantityCodes.H87);
        descriptor.AddTradeLineItem("X-1", "D", 1m, QuantityCodes.H87);
        var next = descriptor.AddTradeLineCommentItem("comment");

        Assert.AreEqual("1", first.AssociatedDocument.LineID);
        Assert.AreEqual("2", second.AssociatedDocument.LineID);
        Assert.AreEqual("11", next.AssociatedDocument.LineID);
        Assert.IsTrue(descriptor.AnyTradeLineItems());
        Assert.HasCount(5, descriptor.GetTradeLineItems());
    }


    [TestMethod]
    public void TradeLineItemIdsMustBeUniqueAndNotEmpty()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        descriptor.AddTradeLineItem("A-1", "A", 1m, QuantityCodes.H87);

        Assert.Throws<ArgumentException>(() => descriptor.AddTradeLineItem("a-1", "B", 1m, QuantityCodes.H87));
        Assert.Throws<ArgumentException>(() => descriptor.AddTradeLineItem(" ", "B", 1m, QuantityCodes.H87));
        Assert.Throws<ArgumentException>(() => descriptor.AddTradeLineCommentItemWithLineID(lineID: "A-1", comment: "comment"));
        Assert.Throws<ArgumentException>(() => descriptor.AddTradeLineCommentItemWithLineID(lineID: "", comment: "comment"));
        Assert.HasCount(1, descriptor.GetTradeLineItems());
    }


    [TestMethod]
    public void TradeLineCommentItemIsAZeroPricedItemWithANote()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);

        var item = descriptor.AddTradeLineCommentItemWithLineID("L1", "Just a comment", "Name", "SKU");
        var plain = descriptor.AddTradeLineCommentItemWithLineID(lineID: "L2", comment: "Other comment");

        Assert.AreEqual("L1", item.AssociatedDocument.LineID);
        Assert.AreEqual("Just a comment", item.AssociatedDocument.Notes.Single().Content);
        Assert.AreEqual("Name", item.Name);
        Assert.AreEqual("SKU", item.SellerAssignedID);
        Assert.AreEqual(0m, item.NetUnitPrice);
        Assert.AreEqual(0m, item.GrossUnitPrice);
        Assert.AreEqual(0m, item.BilledQuantity);
        Assert.AreEqual(QuantityCodes.C62, item.UnitCode);
        Assert.AreEqual(TaxCategoryCodes.O, item.TaxCategoryCode);
        Assert.IsNull(plain.Name);
        Assert.IsNull(plain.SellerAssignedID);
    }


    [TestMethod]
    public void AddTradeLineItemStoresAllParameters()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        var id = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4012345678901");

        var item = descriptor.AddTradeLineItem("Item", 9.5m, QuantityCodes.KGM, "Description", 2m, 10m, 4m, 19m,
            TaxTypes.VAT, TaxCategoryCodes.S, 19m, "comment", id, "S-1", "B-1",
            "DN-1", new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified), "PO-L1", "PO-1", new DateTime(2024, 1, 3, 0, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified));

        Assert.AreEqual("Description", item.Description);
        Assert.AreEqual(2m, item.NetQuantity);
        Assert.AreEqual(10m, item.GrossUnitPrice);
        Assert.AreEqual(4m, item.BilledQuantity);
        Assert.AreEqual(19m, item.LineTotalAmount);
        Assert.AreSame(id, item.GlobalID);
        Assert.AreEqual("S-1", item.SellerAssignedID);
        Assert.AreEqual("B-1", item.BuyerAssignedID);
        Assert.AreEqual("comment", item.AssociatedDocument.Notes.Single().Content);
        Assert.AreEqual("DN-1", item.DeliveryNoteReferencedDocument.ID);
        Assert.AreEqual(new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Unspecified), item.DeliveryNoteReferencedDocument.IssueDateTime);
        Assert.AreEqual("PO-1", item.BuyerOrderReferencedDocument.ID);
        Assert.AreEqual("PO-L1", item.BuyerOrderReferencedDocument.LineID);
        Assert.AreEqual(new DateTime(2024, 1, 3, 0, 0, 0, DateTimeKind.Unspecified), item.BuyerOrderReferencedDocument.IssueDateTime);
        Assert.AreEqual(new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Unspecified), item.BillingPeriodEnd);

        // only a date is enough to create the references
        var dated = descriptor.AddTradeLineItem("Dated", 1m, QuantityCodes.H87, deliveryNoteDate: new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Unspecified), buyerOrderDate: new DateTime(2024, 2, 2, 0, 0, 0, DateTimeKind.Unspecified));
        Assert.AreEqual(new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Unspecified), dated.DeliveryNoteReferencedDocument.IssueDateTime);
        Assert.AreEqual(new DateTime(2024, 2, 2, 0, 0, 0, DateTimeKind.Unspecified), dated.BuyerOrderReferencedDocument.IssueDateTime);

        var bare = descriptor.AddTradeLineItem("Bare", 1m, QuantityCodes.H87);
        Assert.IsNull(bare.DeliveryNoteReferencedDocument);
        Assert.IsNull(bare.BuyerOrderReferencedDocument);
        Assert.IsEmpty(bare.AssociatedDocument.Notes);
    }


    [TestMethod]
    public void Version1InvoiceWithImpossibleDeliveryDateCanBeLoaded()
    {
        // the official sample ZUGFeRD_1p0_EXTENDED_Kostenrechnung.pdf contains the date 20139102 (month 91)
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_EXTENDED_Warenrechnung.xml".Replace('\\', Path.DirectorySeparatorChar);
        var xml = File.ReadAllText(path).Replace(">20130805<", ">20139102<");
        Assert.Contains(">20139102<", xml);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var descriptor = InvoiceDescriptor.Load(stream);

        Assert.AreEqual(new DateTime(2013, 8, 6, 0, 0, 0, DateTimeKind.Unspecified), descriptor.InvoiceDate);
        Assert.IsNull(descriptor.ActualDeliveryDate);
    }


    [TestMethod]
    public void AddingItemsWorksWhenAnExistingItemHasNoLineId()
    {
        var descriptor = InvoiceDescriptor.CreateInvoice("R-1", new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), CurrencyCodes.EUR);
        // e.g. an item added through the list returned by GetTradeLineItems()
        descriptor.GetTradeLineItems().Add(new TradeLineItem(null!) { Name = "Without id" });

        var item = descriptor.AddTradeLineItem("A", 1m, QuantityCodes.H87);
        var comment = descriptor.AddTradeLineCommentItemWithLineID(lineID: "C", comment: "comment");

        Assert.AreEqual("1", item.AssociatedDocument.LineID);
        Assert.AreEqual("C", comment.AssociatedDocument.LineID);
        Assert.HasCount(3, descriptor.GetTradeLineItems());
    }
}
