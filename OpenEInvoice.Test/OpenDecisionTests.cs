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
}
