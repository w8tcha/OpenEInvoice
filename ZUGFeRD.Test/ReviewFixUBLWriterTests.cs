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

namespace s2industries.ZUGFeRD.Test
{
    [TestClass]
    public class ReviewFixUBLWriterTests : TestBase
    {
        private static XmlDocument _SaveAsUBL(InvoiceDescriptor desc, out XmlNamespaceManager nsmgr)
        {
            var ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            ms.Seek(0, SeekOrigin.Begin);

            var doc = new XmlDocument();
            doc.Load(ms);
            nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
            return doc;
        } // !_SaveAsUBL()


        [TestMethod]
        public void TestAddressLineIsWrittenDirectlyBeforeCountry()
        {
            var desc = InvoiceProvider.CreateInvoice();
            desc.Seller.AddressLine3 = "Building 7";
            desc.Seller.CountrySubdivisionName = "Bayern";

            var doc = _SaveAsUBL(desc, out var nsmgr);

            var address = doc.SelectSingleNode("//cac:AccountingSupplierParty/cac:Party/cac:PostalAddress", nsmgr);
            Assert.IsNotNull(address);

            var childNames = address.ChildNodes.OfType<XmlElement>().Select(e => e.LocalName).ToList();
            CollectionAssert.AreEqual(new[] { "StreetName", "CityName", "PostalZone", "CountrySubentity", "AddressLine", "Country" }, childNames);
            Assert.AreEqual("Building 7", address.SelectSingleNode("cac:AddressLine/cbc:Line", nsmgr)?.InnerText);
        } // !TestAddressLineIsWrittenDirectlyBeforeCountry()
    }
}
