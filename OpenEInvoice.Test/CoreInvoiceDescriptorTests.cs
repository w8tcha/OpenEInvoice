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


    [TestMethod]
    public void LoadAndGetVersionOfMissingFileNameTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"oei-missing-{Guid.NewGuid():N}.xml");

        var loadException = Assert.Throws<FileNotFoundException>(() => InvoiceDescriptor.Load(path));
        var versionException = Assert.Throws<FileNotFoundException>(() => InvoiceDescriptor.GetVersion(path));

        Assert.AreEqual(path, loadException.FileName);
        Assert.AreEqual(path, versionException.FileName);
    }
}
