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
/// Detailed information about a party that has a certain role within an invoice
/// </summary>
public class Party
{
    /// <summary>
    /// Party identifier
    /// </summary>
    public GlobalID ID { get; set; }

    /// <summary>
    /// The full formal name by which the party is registered in the national registry of legal entities or as a Taxable person or otherwise trades as a person or persons.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// other legal information (Seller only)
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Name of the contact at the party
    /// </summary>
    public string ContactName { get; set; }

    /// <summary>
    /// City, not including postcode (separate property)
    /// </summary>
    public string City { get; set; }

    /// <summary>
    /// Party postcode, represented in the respective country format
    /// </summary>
    public string Postcode { get; set; }

    /// <summary>
    /// Party country
    /// </summary>
    public CountryCodes? Country { get; set; }

    /// <summary>
    /// Street name and number
    /// e.g. used for BT-35, BT-50
    /// </summary>
    public string Street { get; set; }

    /// <summary>
    /// Additional address line (LineTwo in CII, AddressLine2 in UBL)
    /// e.g. used for BT-36, BT-51
    /// </summary>
    public string Street2 { get; set; }
    /// <summary>
    /// Global identifier
    /// </summary>
    public GlobalID GlobalID { get; set; }

    /// <summary>
    /// Address line 3
    /// It's an additional line to give more details to the address.
    /// This field is purely optional.
    /// e.g. used for BT-162, BT-164, BT-165
    /// </summary>
    public string AddressLine3 { get; set; }

    /// <summary>
    /// Geographic coordinates of the address: latitude and longitude in decimal degrees, separated by a comma (e.g. +8.9824,-79.5199).
    /// This field is purely optional.
    /// e.g. used for the location of the issuer of a Panamanian electronic invoice (dCoordEm)
    /// </summary>
    public string Coordinates { get; set; }

    /// <summary>
    /// Country subdivision (e.g. Niedersachsen, Bayern)
    /// This field is purely optional.
    /// e.g. used for BT-39, BT-54, BT-68, BT-79
    /// </summary>
    public string CountrySubdivisionName { get; set; }

    /// <summary>
    /// Official code of the city or municipality, e.g. the IBGE municipality code in Brazil (NF-e cMun, seven digits)
    /// or the DANE code in Colombia. Written only to the national formats that require it.
    /// </summary>
    public string CityCode { get; set; }

    /// <summary>
    /// Official code of the district within the municipality, e.g. the distrito of an El Salvador DTE address. Written only to the national formats that require it.
    /// </summary>
    public string DistrictCode { get; set; }

    /// <summary>
    /// Building number of the address, e.g. the four digit building number of the Saudi national address (ZATCA). Written only to the
    /// national formats that require it; without it they take the number from the street where possible.
    /// </summary>
    public string BuildingNumber { get; set; }

    /// <summary>
    /// Code of the branch as registered with the tax authority, e.g. the ETA branch id in Egypt (0 for the head office). Written only to the
    /// national formats that require it.
    /// </summary>
    public string BranchID { get; set; }

    /// <summary>
    /// Name of the tax office responsible for the party, e.g. the vergi dairesi of the Turkish UBL-TR invoice. Written only to the national formats
    /// that use it.
    /// </summary>
    public string TaxOffice { get; set; }

    /// <summary>
    /// Tourism tax registration number of the party, e.g. for the Malaysian MyInvois e-invoice. Written only to the national formats that use it.
    /// </summary>
    public string TourismTaxRegistration { get; set; }

    /// <summary>
    /// Legal organization
    /// </summary>
    public LegalOrganization SpecifiedLegalOrganization { get; set; }
}
