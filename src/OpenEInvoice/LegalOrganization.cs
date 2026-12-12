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
/// Details about a legal organization
/// </summary>
public class LegalOrganization
{
    /// <summary>
    /// Create a new LegalOrganization instance
    /// </summary>
    public LegalOrganization()
    {
        ID = null;
        TradingBusinessName = string.Empty;
    }
    /// <summary>
    /// Create a new LegalOrganization instance
    /// </summary>
    /// <param name="schemeID">Scheme of the legal registration identifier (BT-30-1, BT-47-1)</param>
    /// <param name="id">Legal registration identifier (BT-30, BT-47)</param>
    /// <param name="tradingBusinessName">Trading name (BT-28, BT-45)</param>
    public LegalOrganization(GlobalIDSchemeIdentifiers? schemeID, string id = "", string tradingBusinessName = "")
    {
        ID = new GlobalID(schemeID, id);
        TradingBusinessName = tradingBusinessName;
    }
    /// <summary>
    /// Legal organization ID
    /// </summary>
    public GlobalID ID { get; set; }

    /// <summary>
    /// A name by which the party is known, other than party name (also known as Business name).
    /// </summary>
    public string TradingBusinessName { get; set; }

    /// <summary>
    /// Type of the legal registration identifier, written to UBL as the scheme agency ID of the identifier
    /// (cbc:CompanyID/@schemeAgencyID).
    ///
    /// Peppol PINT AE: BTAE-15 (seller) and BTAE-16 (buyer), "TL" (commercial/trade license), "EID" (Emirates ID),
    /// "PAS" (passport) or "CD" (cabinet decision).
    /// </summary>
    public string RegistrationTypeCode { get; set; }

    /// <summary>
    /// Issuer of the legal registration identifier, written to UBL as the scheme agency name of the identifier
    /// (cbc:CompanyID/@schemeAgencyName).
    ///
    /// Peppol PINT AE: the authority name for a trade license (BTAE-12 seller, BTAE-11 buyer), or the ISO 3166-1
    /// code of the issuing country for a passport (BTAE-18 seller, BTAE-19 buyer).
    /// </summary>
    public string RegistrationAuthority { get; set; }
}
