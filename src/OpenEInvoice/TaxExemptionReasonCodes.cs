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
/// VATEX code from PEPPOL BIS Billing 3.0 / EN16931 (CEF).
/// Source : https://docs.peppol.eu/poacc/billing/3.0/codelist/vatex/ (May/Nov 2025 releases).
/// </summary>
public enum TaxExemptionReasonCodes
{
    /// <summary>
    /// Exempt based on article 79, point c of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions relating to repayment of expenditures. Remark, Repayment of expenditure is not an exemption in the sense of the VAT Directive but may be handled as such in the context of the EN16931.
    /// </remarks>
    [EnumStringValue("VATEX-EU-79-C")]
    VATEX_EU_79_C,

    /// <summary>
    /// Exempt based on article 132 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions for certain activities in public interest.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132")]
    VATEX_EU_132,

    /// <summary>
    /// Exempt based on article 132, section 1 (a) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply by the public postal services of services other than passenger transport and telecommunications services, and the supply of goods incidental thereto.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1A")]
    VATEX_EU_132_1A,

    /// <summary>
    /// Exempt based on article 132, section 1 (b) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Hospital and medical care and closely related activities undertaken by bodies governed by public law or, under social conditions comparable with those applicable to bodies governed by public law, by hospitals, centres for medical treatment or diagnosis and other duly recognised establishments of a similar nature
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1B")]
    VATEX_EU_132_1B,

    /// <summary>
    /// Exempt based on article 132, section 1 (c) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The provision of medical care in the exercise of the medical and paramedical professions as defined by the Member State concerned.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1C")]
    VATEX_EU_132_1C,

    /// <summary>
    /// Exempt based on article 132, section 1 (d) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of human organs, blood and milk.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1D")]
    VATEX_EU_132_1D,

    /// <summary>
    /// Exempt based on article 132, section 1 (e) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services by dental technicians in their professional capacity and the supply of dental prostheses by dentists and dental technicians.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1E")]
    VATEX_EU_132_1E,

    /// <summary>
    /// Exempt based on article 132, section 1 (f) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services by independent groups of persons, who are carrying on an activity which is exempt from VAT or in relation to which they are not taxable persons, for the purpose of rendering their members the services directly necessary for the exercise of that activity, where those groups merely claim from their members exact reimbursement of their share of the joint expenses, provided that such exemption is not likely to cause distortion of competition.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1F")]
    VATEX_EU_132_1F,

    /// <summary>
    /// Exempt based on article 132, section 1 (g) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services and of goods closely linked to welfare and social security work, including those supplied by old people's homes, by bodies governed by public law or by other bodies recognised by the Member State concerned as being devoted to social wellbeing.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1G")]
    VATEX_EU_132_1G,

    /// <summary>
    /// Exempt based on article 132, section 1 (h) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services and of goods closely linked to the protection of children and young persons by bodies governed by public law or by other organisations recognised by the Member State concerned as being devoted to social wellbeing
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1H")]
    VATEX_EU_132_1H,

    /// <summary>
    /// Exempt based on article 132, section 1 (i) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The provision of children's or young people's education, school or university education, vocational training or retraining, including the supply of services and of goods closely related thereto, by bodies governed by public law having such as their aim or by other organisations recognised by the Member State concerned as having similar objects.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1I")]
    VATEX_EU_132_1I,

    /// <summary>
    /// Exempt based on article 132, section 1 (j) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Tuition given privately by teachers and covering school or university education.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1J")]
    VATEX_EU_132_1J,

    /// <summary>
    /// Exempt based on article 132, section 1 (k) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of staff by religious or philosophical institutions for the purpose of the activities referred to in points (b), (g), (h) and (i) and with a view to spiritual welfare.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1K")]
    VATEX_EU_132_1K,

    /// <summary>
    /// Exempt based on article 132, section 1 (l) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services, and the supply of goods closely linked thereto, to their members in their common interest in return for a subscription fixed in accordance with their rules by non-profitmaking organisations with aims of a political, trade-union, religious, patriotic, philosophical, philanthropic or civic nature, provided that this exemption is not likely to cause distortion of competition.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1L")]
    VATEX_EU_132_1L,

    /// <summary>
    /// Exempt based on article 132, section 1 (m) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of certain services closely linked to sport or physical education by non-profit-making organisations to persons taking part in sport or physical education.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1M")]
    VATEX_EU_132_1M,

    /// <summary>
    /// Exempt based on article 132, section 1 (n) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of certain cultural services, and the supply of goods closely linked thereto, by bodies governed by public law or by other cultural bodies recognised by the Member State concerned.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1N")]
    VATEX_EU_132_1N,

    /// <summary>
    /// Exempt based on article 132, section 1 (o) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of services and goods, by organisations whose activities are exempt pursuant to points (b), (g), (h), (i), (l), (m) and (n), in connection with fund-raising events organised exclusively for their own benefit, provided that exemption is not likely to cause distortion of competition.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1O")]
    VATEX_EU_132_1O,

    /// <summary>
    /// Exempt based on article 132, section 1 (p) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of transport services for sick or injured persons in vehicles specially designed for the purpose, by duly authorised bodies.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1P")]
    VATEX_EU_132_1P,

    /// <summary>
    /// Exempt based on article 132, section 1 (q) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The activities, other than those of a commercial nature, carried out by public radio and television bodies.
    /// </remarks>
    [EnumStringValue("VATEX-EU-132-1Q")]
    VATEX_EU_132_1Q,

    /// <summary>
    /// Exempt based on article 143 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions on importation.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143")]
    VATEX_EU_143,

    /// <summary>
    /// Exempt based on article 143, section 1 (a) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The final importation of goods of which the supply by a taxable person would in all circumstances be exempt within their respective territory.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1A")]
    VATEX_EU_143_1A,

    /// <summary>
    /// Exempt based on article 143, section 1 (b) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The final importation of goods governed by Council Directives 69/169/EEC (1), 83/181/EEC (2) and 2006/79/EC (3).
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1B")]
    VATEX_EU_143_1B,

    /// <summary>
    /// Exempt based on article 143, section 1 (c) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The final importation of goods, in free circulation from a third territory forming part of the Community customs territory, which would be entitled to exemption under point (b) if they had been imported within the meaning of the first paragraph of Article 30
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1C")]
    VATEX_EU_143_1C,

    /// <summary>
    /// Exempt based on article 143, section 1 (d) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of goods dispatched or transported from a third territory or a third country into a Member State other than that in which the dispatch or transport of the goods ends, where the supply of such goods by the importer designated or recognised under Article 201 as liable for payment of VAT is exempt under Article 138.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1D")]
    VATEX_EU_143_1D,

    /// <summary>
    /// Exempt based on article 143, section 1 (e) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The reimportation, by the person who exported them, of goods in the state in which they were exported, where those goods are exempt from customs duties.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1E")]
    VATEX_EU_143_1E,

    /// <summary>
    /// Exempt based on article 143, section 1 (f) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation, under diplomatic and consular arrangements, of goods which are exempt from customs duties.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1F")]
    VATEX_EU_143_1F,

    /// <summary>
    /// Exempt based on article 143, section 1 (fa) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of goods by the European Community, the European Atomic Energy Community, the European Central Bank or the European Investment Bank, or by the bodies set up by the Communities to which the Protocol of 8 April 1965 on the privileges and immunities of the European Communities applies, within the limits and under the conditions of that Protocol and the agreements for its implementation or the headquarters agreements, in so far as it does not lead to distortion of competition
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1FA")]
    VATEX_EU_143_1FA,

    /// <summary>
    /// Exempt based on article 143, section 1 (g) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of goods by international bodies, other than those referred to in point (fa), recognised as such by the public authorities of the host Member State, or by members of such bodies, within the limits and under the conditions laid down by the international conventions establishing the bodies or by headquarters agreements
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1G")]
    VATEX_EU_143_1G,

    /// <summary>
    /// Exempt based on article 143, section 1 (h) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of goods, into Member States party to the North Atlantic Treaty, by the armed forces of other States party to that Treaty for the use of those forces or the civilian staff accompanying them or for supplying their messes or canteens where such forces take part in the common defence effort.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1H")]
    VATEX_EU_143_1H,

    /// <summary>
    /// Exempt based on article 143, section 1 (i) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of goods by the armed forces of the United Kingdom stationed in the island of Cyprus pursuant to the Treaty of Establishment concerning the Republic of Cyprus, dated 16 August 1960, which are for the use of those forces or the civilian staff accompanying them or for supplying their messes or canteens.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1I")]
    VATEX_EU_143_1I,

    /// <summary>
    /// Exempt based on article 143, section 1 (j) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation into ports, by sea fishing undertakings, of their catches, unprocessed or after undergoing preservation for marketing but before being supplied.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1J")]
    VATEX_EU_143_1J,

    /// <summary>
    /// Exempt based on article 143, section 1 (k) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of gold by central banks.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1K")]
    VATEX_EU_143_1K,

    /// <summary>
    /// Exempt based on article 143, section 1 (l) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The importation of gas through a natural gas system or any network connected to such a system or fed in from a vessel transporting gas into a natural gas system or any upstream pipeline network, of electricity or of heat or cooling energy through heating or cooling networks.
    /// </remarks>
    [EnumStringValue("VATEX-EU-143-1L")]
    VATEX_EU_143_1L,

    /// <summary>
    /// Exempt based on article 144 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions for services linked to the import of goods
    /// </remarks>
    [EnumStringValue("VATEX-EU-144")]
    VATEX_EU_144,

    /// <summary>
    /// Exempt based on article 146 section 1 (e) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exempt Exemptions for services linked to the export of goods
    /// </remarks>
    [EnumStringValue("VATEX-EU-146-1E")]
    VATEX_EU_146_1E,

    /// <summary>
    /// Exempt based on article 148 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions related to international transport.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148")]
    VATEX_EU_148,

    /// <summary>
    /// Exempt based on article 148, section (a) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Fuel supplies for commercial international transport vessels
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-A")]
    VATEX_EU_148_A,

    /// <summary>
    /// Exempt based on article 148, section (b) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Fuel supplies for fighting ships in international transport.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-B")]
    VATEX_EU_148_B,

    /// <summary>
    /// Exempt based on article 148, section (c) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Maintenance, modification, chartering and hiring of international transport vessels.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-C")]
    VATEX_EU_148_C,

    /// <summary>
    /// Exempt based on article 148, section (d) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Supply to of other services to commercial international transport vessels.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-D")]
    VATEX_EU_148_D,

    /// <summary>
    /// Exempt based on article 148, section (e) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Fuel supplies for aircraft on international routes.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-E")]
    VATEX_EU_148_E,

    /// <summary>
    /// Exempt based on article 148, section (f) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Maintenance, modification, chartering and hiring of aircraft on international routes.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-F")]
    VATEX_EU_148_F,

    /// <summary>
    /// Exempt based on article 148, section (g) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Supply to of other services to aircraft on international routes.
    /// </remarks>
    [EnumStringValue("VATEX-EU-148-G")]
    VATEX_EU_148_G,

    /// <summary>
    /// Exempt based on article 151 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions relating to certain Transactions treated as exports.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151")]
    VATEX_EU_151,

    /// <summary>
    /// Exempt based on article 151, section 1 (a) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services under diplomatic and consular arrangements.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1A")]
    VATEX_EU_151_1A,

    /// <summary>
    /// Exempt based on article 151, section 1 (aa) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services to the European Community, the European Atomic Energy Community, the European Central Bank or the European Investment Bank, or to the bodies set up by the Communities to which the Protocol of 8 April 1965 on the privileges and immunities of the European Communities applies, within the limits and under the conditions of that Protocol and the agreements for its implementation or the headquarters agreements, in so far as it does not lead to distortion of competition.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1AA")]
    VATEX_EU_151_1AA,

    /// <summary>
    /// Exempt based on article 151, section 1 (b) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services to international bodies, other than those referred to in point (aa), recognised as such by the public authorities of the host Member States, and to members of such bodies, within the limits and under the conditions laid down by the international conventions establishing the bodies or by headquarters agreements.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1B")]
    VATEX_EU_151_1B,

    /// <summary>
    /// Exempt based on article 151, section 1 (c) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services within a Member State which is a party to the North Atlantic Treaty, intended either for the armed forces of other States party to that Treaty for the use of those forces, or of the civilian staff accompanying them, or for supplying their messes or canteens when such forces take part in the common defence effort.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1C")]
    VATEX_EU_151_1C,

    /// <summary>
    /// Exempt based on article 151, section 1 (d) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services to another Member State, intended for the armed forces of any State which is a party to the North Atlantic Treaty, other than the Member State of destination itself, for the use of those forces, or of the civilian staff accompanying them, or for supplying their messes or canteens when such forces take part in the common defence effort.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1D")]
    VATEX_EU_151_1D,

    /// <summary>
    /// Exempt based on article 151, section 1 (e) of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// The supply of goods or services to the armed forces of the United Kingdom stationed in the island of Cyprus pursuant to the Treaty of Establishment concerning the Republic of Cyprus, dated 16 August 1960, which are for the use of those forces, or of the civilian staff accompanying them, or for supplying their messes or canteens.
    /// </remarks>
    [EnumStringValue("VATEX-EU-151-1E")]
    VATEX_EU_151_1E,

    /// <summary>
    /// Exempt based on article 159 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Exemptions for services linked to supplies of goods intended to be placed under customs warehouses, warehouses other than customs warehouses and similar arrangements.
    /// </remarks>
    [EnumStringValue("VATEX-EU-159")]
    VATEX_EU_159,

    /// <summary>
    /// Exempt based on article 309 of Council Directive 2006/112/EC
    /// </summary>
    /// <remarks>
    /// Travel agents performed outside of EU.
    /// </remarks>
    [EnumStringValue("VATEX-EU-309")]
    VATEX_EU_309,

    /// <summary>
    /// Reverse charge
    /// </summary>
    /// <remarks>
    /// Supports EN 16931-1 rule BR-AE-10 - Only use with VAT category code AE
    /// </remarks>
    [EnumStringValue("VATEX-EU-AE")]
    VATEX_EU_AE,

    /// <summary>
    /// Intra-Community acquisition from second hand means of transport
    /// </summary>
    /// <remarks>
    /// Second-hand means of transport - Indication that VAT has been paid according to the relevant transitional arrangements - Only use with VAT category code E
    /// </remarks>
    [EnumStringValue("VATEX-EU-D")]
    VATEX_EU_D,

    /// <summary>
    /// Intra-Community acquisition of second hand goods
    /// </summary>
    /// <remarks>
    /// Second-hand goods - Indication that the VAT margin scheme for second-hand goods has been applied. - Only use with VAT category code E
    /// </remarks>
    [EnumStringValue("VATEX-EU-F")]
    VATEX_EU_F,

    /// <summary>
    /// Export outside the EU
    /// </summary>
    /// <remarks>
    /// Supports EN 16931-1 rule BR-G-10 - Only use with VAT category code G
    /// </remarks>
    [EnumStringValue("VATEX-EU-G")]
    VATEX_EU_G,

    /// <summary>
    /// Intra-Community acquisition of works of art
    /// </summary>
    /// <remarks>
    /// Works of art - Indication that the VAT margin scheme for works of art has been applied. - Only use with VAT category code E
    /// </remarks>
    [EnumStringValue("VATEX-EU-I")]
    VATEX_EU_I,

    /// <summary>
    /// Intra-Community supply
    /// </summary>
    /// <remarks>
    /// Supports EN 16931-1 rule BR-IC-10 - Only use with VAT category code K
    /// </remarks>
    [EnumStringValue("VATEX-EU-IC")]
    VATEX_EU_IC,

    /// <summary>
    /// Not subject to VAT
    /// </summary>
    /// <remarks>
    /// Supports EN 16931-1 rule BR-O-10 - Only use with VAT category code O
    /// </remarks>
    [EnumStringValue("VATEX-EU-O")]
    VATEX_EU_O,

    /// <summary>
    /// Intra-Community acquisition of collectors items and antiques
    /// </summary>
    /// <remarks>
    /// Collectors' items and antiques - Indication that the VAT margin scheme for collector's items and antiques has been applied. - Only use with VAT category code E
    /// </remarks>
    [EnumStringValue("VATEX-EU-J")]
    VATEX_EU_J,

    /// <summary>
    /// France domestic VAT franchise in base
    /// </summary>
    /// <remarks>
    /// For domestic invoicing in France
    /// </remarks>
    [EnumStringValue("VATEX-FR-FRANCHISE")]
    VATEX_FR_FRANCHISE,

    /// <summary>
    /// France domestic Credit Notes without VAT, due to supplier forfeit of VAT for discount
    /// </summary>
    /// <remarks>
    /// For domestic Credit Notes only in France
    /// </remarks>
    [EnumStringValue("VATEX-FR-CNWVAT")]
    VATEX_FR_CNWVAT,

    /// <summary>
    /// Exempt based on article 153 of Council Directive 2006/112/EC
    /// </summary>
    [EnumStringValue("VATEX-EU-153")]
    VATEX_EU_153,

    /// <summary>
    /// Exempt based on 1 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-1")]
    VATEX_FR_CGI261_1,

    /// <summary>
    /// Exempt based on 2 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-2")]
    VATEX_FR_CGI261_2,

    /// <summary>
    /// Exempt based on 3 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-3")]
    VATEX_FR_CGI261_3,

    /// <summary>
    /// Exempt based on 4 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-4")]
    VATEX_FR_CGI261_4,

    /// <summary>
    /// Exempt based on 5 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-5")]
    VATEX_FR_CGI261_5,

    /// <summary>
    /// Exempt based on 7 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-7")]
    VATEX_FR_CGI261_7,

    /// <summary>
    /// Exempt based on 8 of article 261 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261-8")]
    VATEX_FR_CGI261_8,

    /// <summary>
    /// Exempt based on article 261 A of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261A")]
    VATEX_FR_CGI261A,

    /// <summary>
    /// Exempt based on article 261 B of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261B")]
    VATEX_FR_CGI261B,

    /// <summary>
    /// Exempt based on 1° of article 261 C of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261C-1")]
    VATEX_FR_CGI261C_1,

    /// <summary>
    /// Exempt based on 2° of article 261 C of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261C-2")]
    VATEX_FR_CGI261C_2,

    /// <summary>
    /// Exempt based on 3° of article 261 C of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261C-3")]
    VATEX_FR_CGI261C_3,

    /// <summary>
    /// Exempt based on 1° of article 261 D of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261D-1")]
    VATEX_FR_CGI261D_1,

    /// <summary>
    /// Exempt based on 1°bis of article 261 D of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261D-1BIS")]
    VATEX_FR_CGI261D_1BIS,

    /// <summary>
    /// Exempt based on 2° of article 261 D of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261D-2")]
    VATEX_FR_CGI261D_2,

    /// <summary>
    /// Exempt based on 3° of article 261 D of the Code Général des Impôts (CGI ; General tax code)
    /// Exonération de TVA - Article 261 D-3° du Code Général des Impôts
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261D-3")]
    VATEX_FR_CGI261D_3,

    /// <summary>
    /// Exempt based on 4° of article 261 D of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261D-4")]
    VATEX_FR_CGI261D_4,

    /// <summary>
    /// Exempt based on 1° of article 261 E of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261E-1")]
    VATEX_FR_CGI261E_1,

    /// <summary>
    /// Exempt based on 2° of article 261 E of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI261E-2")]
    VATEX_FR_CGI261E_2,

    /// <summary>
    /// Exempt based on article 277 A of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI277A")]
    VATEX_FR_CGI277A,

    /// <summary>
    /// Exempt based on article 275 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI275")]
    VATEX_FR_CGI275,

    /// <summary>
    /// Exempt based on article 298 sexdecies A of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-298SEXDECIESA")]
    VATEX_FR_298SEXDECIESA,

    /// <summary>
    /// Exempt based on article 295 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-CGI295")]
    VATEX_FR_CGI295,

    /// <summary>
    /// Exempt based on 2 of article 283 of the Code Général des Impôts (CGI ; General tax code)
    /// </summary>
    [EnumStringValue("VATEX-FR-AE")]
    VATEX_FR_AE,

    /// <summary>
    /// Exempt based on article 135, section 1 of Council Directive 2006/112/EC
    /// </summary>
    [EnumStringValue("VATEX-EU-135-1")]
    VATEX_EU_135_1,

    /// <summary>
    /// Transaction not subject to VAT based on Articles 7 and 15 of Law 37/1992, Article 9 of Law 20/1991, Article 6 of Law 8/1991 and others. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-N1")]
    VATEX_ES_N1,

    /// <summary>
    /// Transaction not subject to VAT based on place-of-supply rules. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-N2")]
    VATEX_ES_N2,

    /// <summary>
    /// Exempt based on Article 20 of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA20")]
    VATEX_ES_IVA20,

    /// <summary>
    /// Exempt based on Article 21 of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA21")]
    VATEX_ES_IVA21,

    /// <summary>
    /// Exempt based on Article 22 of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA22")]
    VATEX_ES_IVA22,

    /// <summary>
    /// Exempt based on Articles 23/24 of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA23/24")]
    VATEX_ES_IVA23_24,

    /// <summary>
    /// Exempt based on Article 25 of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA25")]
    VATEX_ES_IVA25,

    /// <summary>
    /// Exempt based on Article 140 bis of Law 37/1992 of 28 December. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IVA140BIS")]
    VATEX_ES_IVA140BIS,

    /// <summary>
    /// Exempt based on other grounds. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-OTROS")]
    VATEX_ES_OTROS,

    /// <summary>
    /// Exempt based on Chapter I of the Consolidated Text approved by Legislative Decree 1/2025. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC1TR")]
    VATEX_ES_IGIC1TR,

    /// <summary>
    /// Exempt based on Article 11 of Law 20/1991 of 7 June. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC11")]
    VATEX_ES_IGIC11,

    /// <summary>
    /// Exempt based on Article 12 of Law 20/1991 of 7 June. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC12")]
    VATEX_ES_IGIC12,

    /// <summary>
    /// Exempt based on Article 13 of Law 20/1991 of 7 June. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC13")]
    VATEX_ES_IGIC13,

    /// <summary>
    /// Exempt based on Article 25 of Law 19/1994 of 6 July. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC25")]
    VATEX_ES_IGIC25,

    /// <summary>
    /// Exempt based on Article 47 of Law 19/1994 of 6 July. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC47")]
    VATEX_ES_IGIC47,

    /// <summary>
    /// Exempt based on Article 90 of the Consolidated Text approved by Legislative Decree 1/2025. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IGIC90")]
    VATEX_ES_IGIC90,

    /// <summary>
    /// Exempt based on Article 7 of Law 8/1991 of 25 March. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IPSI7")]
    VATEX_ES_IPSI7,

    /// <summary>
    /// Exempt based on Article 8 of Law 8/1991 of 25 March. Only for domestic invoicing in Spain
    /// </summary>
    [EnumStringValue("VATEX-ES-IPSI8")]
    VATEX_ES_IPSI8,

    /// <summary>
    /// UAE: certain financial services (Peppol PINT AE)
    /// </summary>
    [EnumStringValue("DL8.46.1")]
    DL8_46_1_AE,

    /// <summary>
    /// UAE: supply of residential units, lease or sale (Peppol PINT AE)
    /// </summary>
    [EnumStringValue("DL8.46.2")]
    DL8_46_2_AE,

    /// <summary>
    /// UAE: bare land (Peppol PINT AE)
    /// </summary>
    [EnumStringValue("DL8.46.3")]
    DL8_46_3_AE,

    /// <summary>
    /// UAE: local passenger transport (Peppol PINT AE)
    /// </summary>
    [EnumStringValue("DL8.46.4")]
    DL8_46_4_AE,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M01 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M01")]
    M01_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M02 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M02")]
    M02_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M04 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M04")]
    M04_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M05 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M05")]
    M05_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M06 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M06")]
    M06_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M07 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M07")]
    M07_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M09 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M09")]
    M09_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M10 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M10")]
    M10_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M11 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M11")]
    M11_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M12 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M12")]
    M12_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M13 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M13")]
    M13_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M14 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M14")]
    M14_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M15 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M15")]
    M15_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M16 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M16")]
    M16_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M19 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M19")]
    M19_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M20 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M20")]
    M20_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M21 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M21")]
    M21_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M25 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M25")]
    M25_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M26 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M26")]
    M26_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M30 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M30")]
    M30_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M31 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M31")]
    M31_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M32 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M32")]
    M32_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M33 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M33")]
    M33_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M34 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M34")]
    M34_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M40 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M40")]
    M40_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M41 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M41")]
    M41_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M42 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M42")]
    M42_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M43 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M43")]
    M43_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M44 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M44")]
    M44_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M45 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M45")]
    M45_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M46 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M46")]
    M46_PT,

    /// <summary>
    /// Portugal (CIUS-PT): exemption reason code M99 of the Portuguese tax authority (AT), see the AT code list for its legal basis
    /// </summary>
    [EnumStringValue("M99")]
    M99_PT,

    /// <summary>
    /// Italy (FatturaPA): nature code N1, excluded under art. 15 DPR 633/72 (escluse ex art. 15)
    /// </summary>
    [EnumStringValue("N1")]
    N1_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N2.1, not subject to VAT under arts. 7 to 7-septies DPR 633/72 (non soggette, artt. da 7 a 7-septies)
    /// </summary>
    [EnumStringValue("N2.1")]
    N2_1_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N2.2, not subject to VAT, other cases (non soggette, altri casi)
    /// </summary>
    [EnumStringValue("N2.2")]
    N2_2_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.1, not taxable, exports (non imponibili, esportazioni)
    /// </summary>
    [EnumStringValue("N3.1")]
    N3_1_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.2, not taxable, intra-community supplies (non imponibili, cessioni intracomunitarie)
    /// </summary>
    [EnumStringValue("N3.2")]
    N3_2_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.3, not taxable, supplies to San Marino (non imponibili, cessioni verso San Marino)
    /// </summary>
    [EnumStringValue("N3.3")]
    N3_3_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.4, not taxable, transactions treated as exports (non imponibili, operazioni assimilate alle cessioni all'esportazione)
    /// </summary>
    [EnumStringValue("N3.4")]
    N3_4_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.5, not taxable, following declarations of intent (non imponibili, a seguito di dichiarazioni d'intento)
    /// </summary>
    [EnumStringValue("N3.5")]
    N3_5_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N3.6, not taxable, other transactions not counting towards the ceiling (non imponibili, altre operazioni che non concorrono alla formazione del plafond)
    /// </summary>
    [EnumStringValue("N3.6")]
    N3_6_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N4, exempt (esenti)
    /// </summary>
    [EnumStringValue("N4")]
    N4_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N5, margin scheme or VAT not shown on the invoice (regime del margine / IVA non esposta in fattura)
    /// </summary>
    [EnumStringValue("N5")]
    N5_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.1, reverse charge, scrap and other recovered materials (inversione contabile, cessione di rottami e altri materiali di recupero)
    /// </summary>
    [EnumStringValue("N6.1")]
    N6_1_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.2, reverse charge, gold and silver (inversione contabile, cessione di oro e argento)
    /// </summary>
    [EnumStringValue("N6.2")]
    N6_2_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.3, reverse charge, subcontracting in construction (inversione contabile, subappalto nel settore edile)
    /// </summary>
    [EnumStringValue("N6.3")]
    N6_3_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.4, reverse charge, sale of buildings (inversione contabile, cessione di fabbricati)
    /// </summary>
    [EnumStringValue("N6.4")]
    N6_4_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.5, reverse charge, mobile phones (inversione contabile, cessione di telefoni cellulari)
    /// </summary>
    [EnumStringValue("N6.5")]
    N6_5_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.6, reverse charge, electronic products (inversione contabile, cessione di prodotti elettronici)
    /// </summary>
    [EnumStringValue("N6.6")]
    N6_6_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.7, reverse charge, construction and related sectors (inversione contabile, prestazioni comparto edile e settori connessi)
    /// </summary>
    [EnumStringValue("N6.7")]
    N6_7_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.8, reverse charge, energy sector (inversione contabile, operazioni settore energetico)
    /// </summary>
    [EnumStringValue("N6.8")]
    N6_8_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N6.9, reverse charge, other cases (inversione contabile, altri casi)
    /// </summary>
    [EnumStringValue("N6.9")]
    N6_9_IT,

    /// <summary>
    /// Italy (FatturaPA): nature code N7, VAT paid in another EU state (IVA assolta in altro stato UE)
    /// </summary>
    [EnumStringValue("N7")]
    N7_IT,

    /// <summary>
    /// Saudi Arabia (ZATCA): exempt, Financial services mentioned in Article 29 of the VAT Regulations
    /// </summary>
    [EnumStringValue("VATEX-SA-29")]
    VATEX_SA_29,

    /// <summary>
    /// Saudi Arabia (ZATCA): exempt, Life insurance services mentioned in Article 29 of the VAT Regulations
    /// </summary>
    [EnumStringValue("VATEX-SA-29-7")]
    VATEX_SA_29_7,

    /// <summary>
    /// Saudi Arabia (ZATCA): exempt, Real estate transactions mentioned in Article 30 of the VAT Regulations
    /// </summary>
    [EnumStringValue("VATEX-SA-30")]
    VATEX_SA_30,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Export of goods
    /// </summary>
    [EnumStringValue("VATEX-SA-32")]
    VATEX_SA_32,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Export of services
    /// </summary>
    [EnumStringValue("VATEX-SA-33")]
    VATEX_SA_33,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, The international transport of Goods
    /// </summary>
    [EnumStringValue("VATEX-SA-34-1")]
    VATEX_SA_34_1,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, international transport of passengers
    /// </summary>
    [EnumStringValue("VATEX-SA-34-2")]
    VATEX_SA_34_2,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, services directly connected and incidental to a Supply of international passenger transport
    /// </summary>
    [EnumStringValue("VATEX-SA-34-3")]
    VATEX_SA_34_3,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Supply of a qualifying means of transport
    /// </summary>
    [EnumStringValue("VATEX-SA-34-4")]
    VATEX_SA_34_4,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Any services relating to Goods or passenger transportation, as defined in article twenty five of these Regulations
    /// </summary>
    [EnumStringValue("VATEX-SA-34-5")]
    VATEX_SA_34_5,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Medicines and medical equipment
    /// </summary>
    [EnumStringValue("VATEX-SA-35")]
    VATEX_SA_35,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Qualifying metals
    /// </summary>
    [EnumStringValue("VATEX-SA-36")]
    VATEX_SA_36,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Private education to citizen
    /// </summary>
    [EnumStringValue("VATEX-SA-EDU")]
    VATEX_SA_EDU,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, Private healthcare to citizen
    /// </summary>
    [EnumStringValue("VATEX-SA-HEA")]
    VATEX_SA_HEA,

    /// <summary>
    /// Saudi Arabia (ZATCA): zero rated, supply of qualified military goods
    /// </summary>
    [EnumStringValue("VATEX-SA-MLTRY")]
    VATEX_SA_MLTRY,

    /// <summary>
    /// Saudi Arabia (ZATCA): not subject to VAT (out of scope), the reason is given as text
    /// </summary>
    [EnumStringValue("VATEX-SA-OOS")]
    VATEX_SA_OOS,

    /// <summary>
    /// Oman (PINT OM): exempt, Qualifying Financial Services
    /// </summary>
    [EnumStringValue("VATEX-OM-01")]
    VATEX_OM_01,

    /// <summary>
    /// Oman (PINT OM): exempt, Educational Services and Related Goods and Services
    /// </summary>
    [EnumStringValue("VATEX-OM-02")]
    VATEX_OM_02,

    /// <summary>
    /// Oman (PINT OM): exempt, Healthcare Services and related Goods and Services
    /// </summary>
    [EnumStringValue("VATEX-OM-03")]
    VATEX_OM_03,

    /// <summary>
    /// Oman (PINT OM): exempt, Rental of properties for residential purposes
    /// </summary>
    [EnumStringValue("VATEX-OM-04")]
    VATEX_OM_04,

    /// <summary>
    /// Oman (PINT OM): exempt, Local Passenger Transport
    /// </summary>
    [EnumStringValue("VATEX-OM-05")]
    VATEX_OM_05,

    /// <summary>
    /// Oman (PINT OM): exempt, Undeveloped land (bare land)
    /// </summary>
    [EnumStringValue("VATEX-OM-06")]
    VATEX_OM_06,

    /// <summary>
    /// Oman (PINT OM): exempt, Resale of residential properties
    /// </summary>
    [EnumStringValue("VATEX-OM-07")]
    VATEX_OM_07,

    /// <summary>
    /// Oman (PINT OM): exempt, Imported goods supplied to diplomatic and consular bodies, international organizations, and the heads and members of diplomatic and consular bodies
    /// </summary>
    [EnumStringValue("VATEX-OM-08")]
    VATEX_OM_08,

    /// <summary>
    /// Oman (PINT OM): exempt, Imports for the Armed Forces and Internal Security Forces
    /// </summary>
    [EnumStringValue("VATEX-OM-09")]
    VATEX_OM_09,

    /// <summary>
    /// Oman (PINT OM): exempt, Imported supplies for non-profit charities
    /// </summary>
    [EnumStringValue("VATEX-OM-10")]
    VATEX_OM_10,

    /// <summary>
    /// Oman (PINT OM): exempt, Import of returned goods
    /// </summary>
    [EnumStringValue("VATEX-OM-11")]
    VATEX_OM_11,

    /// <summary>
    /// Oman (PINT OM): exempt, Imported Goods in cases where the supply of such Goods is exempted from Tax or subject to Tax at a rate of zero percent in the Final Destination Point of Entry
    /// </summary>
    [EnumStringValue("VATEX-OM-12")]
    VATEX_OM_12,

    /// <summary>
    /// Oman (PINT OM): zero rated, Qualifying Supply of Food items specified by a decision from the Chairman
    /// </summary>
    [EnumStringValue("VATZR-OM-01")]
    VATZR_OM_01,

    /// <summary>
    /// Oman (PINT OM): zero rated, Qualifying Supply of Medicines and medical equipment
    /// </summary>
    [EnumStringValue("VATZR-OM-02")]
    VATZR_OM_02,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply of investment gold, silver, and platinum
    /// </summary>
    [EnumStringValue("VATZR-OM-03")]
    VATZR_OM_03,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supplies of international and intra GCC transport of Goods or passengers
    /// </summary>
    [EnumStringValue("VATZR-OM-04")]
    VATZR_OM_04,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply of Services related to International and Intra GCC transportation of Goods or passengers
    /// </summary>
    [EnumStringValue("VATZR-OM-05")]
    VATZR_OM_05,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply of qualifying air, sea and land means of transport
    /// </summary>
    [EnumStringValue("VATZR-OM-06")]
    VATZR_OM_06,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply of rescue planes, and rescue and assistance boats
    /// </summary>
    [EnumStringValue("VATZR-OM-07")]
    VATZR_OM_07,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply of oil, oil derivatives and natural gas
    /// </summary>
    [EnumStringValue("VATZR-OM-08")]
    VATZR_OM_08,

    /// <summary>
    /// Oman (PINT OM): zero rated, Export of service
    /// </summary>
    [EnumStringValue("VATZR-OM-09")]
    VATZR_OM_09,

    /// <summary>
    /// Oman (PINT OM): zero rated, Direct export of goods
    /// </summary>
    [EnumStringValue("VATZR-OM-10")]
    VATZR_OM_10,

    /// <summary>
    /// Oman (PINT OM): zero rated, Indirect export of goods
    /// </summary>
    [EnumStringValue("VATZR-OM-11")]
    VATZR_OM_11,

    /// <summary>
    /// Oman (PINT OM): zero rated, Re-export of goods
    /// </summary>
    [EnumStringValue("VATZR-OM-12")]
    VATZR_OM_12,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply from a Special Zone to a Special Zone, or within a Special Zone
    /// </summary>
    [EnumStringValue("VATZR-OM-13")]
    VATZR_OM_13,

    /// <summary>
    /// Oman (PINT OM): zero rated, Supply from Mainland to Special Zone
    /// </summary>
    [EnumStringValue("VATZR-OM-14")]
    VATZR_OM_14,

    /// <summary>
    /// Oman (PINT OM): zero rated, Customs Duty Suspension Statuses to a Special Zone
    /// </summary>
    [EnumStringValue("VATZR-OM-15")]
    VATZR_OM_15,

    /// <summary>
    /// Oman (PINT OM): zero rated, Special Zone to Customs Duty Suspension Statuses
    /// </summary>
    [EnumStringValue("VATZR-OM-16")]
    VATZR_OM_16
}
