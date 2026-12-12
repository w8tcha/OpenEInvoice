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




namespace OpenEInvoice;

/// <summary>
/// Settings of a Ukrainian tax invoice, see <see cref="ZUGFeRDFormats.PnUa"/>
/// </summary>
public sealed class PnUaSettings
{
    /// <summary>
    /// The code of the tax office of the seller (C_STI_ORIG, three or four digits, e.g. 2650): region and district
    /// </summary>
    public string TaxOfficeCode { get; set; }

    /// <summary>
    /// The name of the person who drew up the tax invoice (HBOS); if empty, the name of the seller contact
    /// </summary>
    public string SignerName { get; set; }

    /// <summary>
    /// The tax number (RNOKPP, ten digits) or passport of the person who drew up the tax invoice (HKBOS)
    /// </summary>
    public string SignerTaxNumber { get; set; }

    /// <summary>
    /// The software written to the header (SOFTWARE); empty to leave it out
    /// </summary>
    public string Software { get; set; } = "OpenEInvoice";
} // !PnUaSettings
