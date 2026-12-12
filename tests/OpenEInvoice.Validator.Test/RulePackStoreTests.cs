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

namespace OpenEInvoice.Validator.Test;

[TestClass]
public class RulePackStoreTests
{
    [TestMethod]
    public void CatalogPinsEveryFile()
    {
        foreach (var pack in RulePackCatalog.All)
        {
            Assert.IsNotEmpty(pack.Files, pack.Name);
            foreach (var file in pack.Files)
            {
                Assert.AreEqual(64, file.Sha256.Length, file.Path);
            }
        }

        Assert.IsNull(RulePackCatalog.FacturX.DownloadUri);
        Assert.IsNotNull(RulePackCatalog.XRechnung.DownloadUri);
    }

    [TestMethod]
    public void ImportedPacksVerify()
    {
        Assert.IsEmpty(TestSetup.Store.Verify(RulePackId.XRechnung));
        Assert.IsEmpty(TestSetup.Store.Verify(RulePackId.FacturX));
        Assert.IsTrue(TestSetup.Store.IsInstalled(RulePackId.XRechnung));
    }

    [TestMethod]
    public void ChangedFileIsDetected()
    {
        var store = new RulePackStore(Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "tamper-" + Guid.NewGuid().ToString("N")));
        try
        {
            store.Import(RulePackId.FacturX, Path.Combine(TestSetup.RepositoryRoot, "documentation", "zugferd26en", "Schema"));
            Assert.IsEmpty(store.Verify(RulePackId.FacturX));

            var stylesheet = Path.Combine(store.GetPackDirectory(RulePackId.FacturX), "facturx", "FACTUR-X_MINIMUM.xslt");
            File.AppendAllText(stylesheet, "<!-- changed -->");

            Assert.HasCount(1, store.Verify(RulePackId.FacturX));
            var validator = new EInvoiceValidator(store);
            var xml = _MinimumInvoice();
            var ex = Assert.ThrowsExactly<RulePackException>(() => validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(xml))));
            StringAssert.Contains(ex.Message, "FACTUR-X_MINIMUM.xslt");
        }
        finally
        {
            Directory.Delete(store.Directory, recursive: true);
        }
    }

    [TestMethod]
    public void MissingPackThrows()
    {
        var store = new RulePackStore(Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "empty-" + Guid.NewGuid().ToString("N")));
        var validator = new EInvoiceValidator(store);
        var ex = Assert.ThrowsExactly<RulePackException>(() => validator.Validate(new MemoryStream(Encoding.UTF8.GetBytes(_MinimumInvoice()))));
        Assert.AreEqual(RulePackId.FacturX, ex.Pack);
        StringAssert.Contains(ex.Message, "Import");
    }

    [TestMethod]
    public void ImportOfWrongFilesFails()
    {
        var store = new RulePackStore(Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "wrong-" + Guid.NewGuid().ToString("N")));
        var ex = Assert.ThrowsExactly<RulePackException>(() => store.Import(RulePackId.FacturX, Path.Combine(TestSetup.RepositoryRoot, "documentation", "zugferd20")));
        StringAssert.Contains(ex.Message, "incomplete");
        Assert.IsFalse(Directory.Exists(store.Directory) && Directory.EnumerateFileSystemEntries(store.Directory).Any());
    }

    [TestMethod]
    public async Task FacturXCannotBeDownloaded()
    {
        var store = new RulePackStore(Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "dl-" + Guid.NewGuid().ToString("N")));
        await Assert.ThrowsExactlyAsync<RulePackException>(() => store.RestoreAsync(RulePackId.FacturX, null));
    }

    internal static string _MinimumInvoice() => """
        <?xml version="1.0" encoding="UTF-8"?>
        <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100" xmlns:udt="urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100">
          <rsm:ExchangedDocumentContext>
            <ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>urn:factur-x.eu:1p0:minimum</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter>
          </rsm:ExchangedDocumentContext>
          <rsm:ExchangedDocument>
            <ram:ID>R-1</ram:ID>
            <ram:TypeCode>380</ram:TypeCode>
            <ram:IssueDateTime><udt:DateTimeString format="102">20260101</udt:DateTimeString></ram:IssueDateTime>
          </rsm:ExchangedDocument>
          <rsm:SupplyChainTradeTransaction>
            <ram:ApplicableHeaderTradeAgreement>
              <ram:SellerTradeParty>
                <ram:Name>Seller</ram:Name>
                <ram:PostalTradeAddress><ram:CountryID>DE</ram:CountryID></ram:PostalTradeAddress>
                <ram:SpecifiedTaxRegistration><ram:ID schemeID="VA">DE123456789</ram:ID></ram:SpecifiedTaxRegistration>
              </ram:SellerTradeParty>
              <ram:BuyerTradeParty><ram:Name>Buyer</ram:Name></ram:BuyerTradeParty>
            </ram:ApplicableHeaderTradeAgreement>
            <ram:ApplicableHeaderTradeDelivery/>
            <ram:ApplicableHeaderTradeSettlement>
              <ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>
              <ram:SpecifiedTradeSettlementHeaderMonetarySummation>
                <ram:TaxBasisTotalAmount>100.00</ram:TaxBasisTotalAmount>
                <ram:TaxTotalAmount currencyID="EUR">19.00</ram:TaxTotalAmount>
                <ram:GrandTotalAmount>119.00</ram:GrandTotalAmount>
                <ram:DuePayableAmount>119.00</ram:DuePayableAmount>
              </ram:SpecifiedTradeSettlementHeaderMonetarySummation>
            </ram:ApplicableHeaderTradeSettlement>
          </rsm:SupplyChainTradeTransaction>
        </rsm:CrossIndustryInvoice>
        """;
}
