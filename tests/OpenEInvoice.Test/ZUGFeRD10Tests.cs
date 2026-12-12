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
using System.Xml;

namespace OpenEInvoice.Test;

[TestClass]
public class ZUGFeRD10Tests : TestBase
{

    [TestMethod]
    public void TestReferenceComfortInvoice()
    {
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Einfach.xml";
        path = _makeSurePathIsCrossPlatformCompatible(path);
        var desc = InvoiceDescriptor.Load(path);

        Assert.AreEqual(Profile.Comfort, desc.Profile);
        Assert.AreEqual(InvoiceType.Invoice, desc.Type);
        Assert.IsTrue(desc.IsTest);
    } // !TestReferenceComfortInvoice()


    [TestMethod]
    public void TestReferenceComfortInvoiceRabattiert()
    {
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Rabatte.xml";
        path = _makeSurePathIsCrossPlatformCompatible(path);

        var desc = InvoiceDescriptor.Load(path);

        desc.Save("test.xml", ZUGFeRDVersion.Version1, Profile.Comfort);

        Assert.AreEqual(Profile.Comfort, desc.Profile);
        Assert.AreEqual(InvoiceType.Invoice, desc.Type);
        Assert.AreEqual("Hausbank München", desc.CreditorBankAccounts[0].BankName);
    } // !TestReferenceComfortInvoiceRabattiert()


    [TestMethod]
    public void TestStoringInvoiceViaFile()
    {
        var path = "output.xml";
        var desc = InvoiceProvider.CreateInvoice();
        desc.Save(path, ZUGFeRDVersion.Version1, Profile.Comfort);

        var loaded = InvoiceDescriptor.Load(path);
        Assert.AreEqual(Profile.Comfort, loaded.Profile);
        Assert.AreEqual(desc.InvoiceNo, loaded.InvoiceNo);
        Assert.AreEqual(desc.InvoiceDate, loaded.InvoiceDate);
        Assert.AreEqual(desc.GetTradeLineItems().Count, loaded.GetTradeLineItems().Count);
        Assert.AreEqual(desc.GrandTotalAmount, loaded.GrandTotalAmount);
    } // !TestStoringInvoiceViaFile()


    [TestMethod]
    public void TestStoringInvoiceViaStreams()
    {
        var desc = InvoiceProvider.CreateInvoice();

        var path = "output_stream.xml";
        var saveStream = new FileStream(path, FileMode.Create);
        desc.Save(saveStream, ZUGFeRDVersion.Version1, Profile.Comfort);
        saveStream.Close();

        var loadStream = new FileStream(path, FileMode.Open);
        var desc2 = InvoiceDescriptor.Load(loadStream);
        loadStream.Close();

        Assert.AreEqual(Profile.Comfort, desc2.Profile);
        Assert.AreEqual(InvoiceType.Invoice, desc2.Type);


        // try again with a memory stream
        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version1, Profile.Comfort);

        var desc3 = InvoiceDescriptor.Load(ms);
        Assert.AreEqual(Profile.Comfort, desc3.Profile);
        Assert.AreEqual(desc.InvoiceNo, desc3.InvoiceNo);
        Assert.AreEqual(desc.GrandTotalAmount, desc3.GrandTotalAmount);
    } // !TestStoringInvoiceViaStream()


    /// <summary>
    /// This test ensure that a BIC is created for the debitor account if it specified (in contrary to later versions of ZUGFeRD)
    /// </summary>
    [TestMethod]
    public void TestBICIDForDebitorFinancialInstitution()
    {
        var desc = InvoiceProvider.CreateInvoice();
        //PayerSpecifiedDebtorFinancialInstitution
        desc.AddDebitorFinancialAccount("DE02120300000000202051", "MYBIC");

        var ms = new MemoryStream();
        desc.Save(ms, ZUGFeRDVersion.Version1, Profile.Comfort);

        ms.Seek(0, SeekOrigin.Begin);
        var doc = new XmlDocument();
        doc.Load(ms);
        var nsmgr = new XmlNamespaceManager(doc.NameTable);            
        nsmgr.AddNamespace("rsm", "urn:ferd:CrossIndustryDocument:invoice:1p0");
        nsmgr.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12");
        nsmgr.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:15");

        // no financial instituation shall be present for the debitor            
        var debitorFinancialInstitutions = doc.SelectNodes("//ram:ApplicableSupplyChainTradeSettlement/ram:SpecifiedTradeSettlementPaymentMeans/ram:PayerSpecifiedDebtorFinancialInstitution", nsmgr)!;
        Assert.HasCount(1, debitorFinancialInstitutions);
        Assert.AreEqual("MYBIC", debitorFinancialInstitutions[0]?.SelectSingleNode("./ram:BICID", nsmgr)?.InnerText);
    } // !TestBICIDForDebitorFinancialInstitution()


    [TestMethod]
    public void TestMissingPropertiesAreNull()
    {
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_COMFORT_Einfach.xml";
        path = _makeSurePathIsCrossPlatformCompatible(path);

        var invoiceDescriptor = InvoiceDescriptor.Load(path);

        Assert.IsTrue(invoiceDescriptor.TradeLineItems.TrueForAll(x => x.BillingPeriodStart == null));
        Assert.IsTrue(invoiceDescriptor.TradeLineItems.TrueForAll(x => x.BillingPeriodEnd == null));
    } // !TestMissingPropertiesAreNull()


    [TestMethod]
    public void TestSpecifiedTradePaymentTermsDescription()
    {
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_EXTENDED_Warenrechnung.xml";
        path = _makeSurePathIsCrossPlatformCompatible(path);

        var desc = InvoiceDescriptor.Load(path);
        Assert.IsNotNull(desc.GetTradePaymentTerms()[0].Description);
        Assert.AreEqual("Bei Zahlung innerhalb 14 Tagen gewähren wir 2,0% Skonto.", desc.GetTradePaymentTerms()[0].Description);
    } // !TestSpecifiedTradePaymentTermsDescription()


    [TestMethod]
    public void TestSpecifiedTradePaymentTermsCalculationPercent()
    {
        var path = @"..\..\..\..\..\demodata\zugferd10\ZUGFeRD_1p0_EXTENDED_Warenrechnung.xml";
        path = _makeSurePathIsCrossPlatformCompatible(path);

        var desc = InvoiceDescriptor.Load(path);

        Assert.IsNotNull(desc.GetTradePaymentTerms()[0].Percentage);
        Assert.AreEqual(2m, desc.GetTradePaymentTerms()[0].Percentage);
    } // !TestSpecifiedTradePaymentTermsCalculationPercent()
}
