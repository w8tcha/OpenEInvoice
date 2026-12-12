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
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenEInvoice;

/// <summary>
/// ZUGFeRD allows reading and writing invoices in various profiles, each containing different density of information.
/// Values can be combined to describe the set of profiles an element is valid for.
/// </summary>
[Flags]
public enum Profile
{
    /// <summary>
    /// Fallback value
    /// </summary>
    Unknown = 65536,

    /// <summary>
    /// Contains core line
    /// information required or useful for buyers for their process automation.
    /// </summary>
    Basic = 1,

    /// <summary>
    /// The Comfort profile corresponds to the European standard EN 16931.
    ///
    /// Invoices in this profile contain all necessary information and thus are valid electronic invoices.
    /// </summary>
    Comfort = 2,

    /// <summary>
    /// Based on the Comfort/ EN 16931 profile. Contains additional information.
    /// </summary>
    Extended = 4,

    /// <summary>
    /// corresponding to the minimum invoice information
    /// Invoices in this profile are no valid electronic invoices.
    /// They contain document level invoice information that are mostly required or useful for buyers for their process automation.
    /// </summary>
    Minimum = 8,

    /// <summary>
    /// Invoices in this profile are no valid electronic invoices.
    /// They contain document level invoice information that are mostly required or useful for buyers for their process automation.
    /// </summary>
    BasicWL = 16,

    /// <summary>
    /// Invoice format based on EU Directive 2014/55/EU, adopted to Germany in E-Invoice Law of April 4, 2017 (BGBl. I p. 770)
    /// </summary>
    XRechnung = 32,

    /// <summary>
    /// Invoice format based on EU Directive 2014/55/EU, adopted to Germany in E-Invoice Law of April 4, 2017 (BGBl. I p. 770).
    /// Important note: using this profile will generate a version 1 XRechnung (as valid until 31/12/2020)
    /// </summary>
    XRechnung1 = 64,

    /// <summary>
    /// The e-reporting (https://www.impots.gouv.fr/e-reporting-la-transmission-de-donnees-de-transaction-ladministration)
    /// concern companies subject to VAT in France and trading with private individuals and, more generally, non-taxable persons
    /// (business to consumer or BtoC), with companies not established on French territory (i.e. taxable persons who do not have
    /// an establishment, domicile or habitual residence in France).
    /// </summary>
    EReporting = 128,

    /// <summary>
    /// Peppol BIS Billing 3.0, the EN 16931 specification of the Peppol network (https://docs.peppol.eu/poacc/billing/3.0/).
    /// It is used for invoices to public and private buyers in many countries, e.g. Belgium, the Netherlands,
    /// Norway, Sweden, Denmark, Ireland and Luxembourg. Only the UBL syntax is supported.
    /// </summary>
    Peppol = 256,

    /// <summary>
    /// Peppol PINT A-NZ, the billing specification of Australia and New Zealand (https://docs.peppol.eu/poac/aunz/pint-aunz/).
    /// Only the UBL syntax is supported.
    /// </summary>
    PintAUNZ = 512,

    /// <summary>
    /// Peppol PINT JP, the billing specification of Japan (https://docs.peppol.eu/poac/jp/pint-jp/).
    /// Only the UBL syntax is supported.
    /// </summary>
    PintJP = 1024,

    /// <summary>
    /// Peppol PINT SG, the billing specification of Singapore (InvoiceNow, https://docs.peppol.eu/poac/sg/pint-sg/).
    /// Only the UBL syntax is supported.
    /// </summary>
    PintSG = 2048,

    /// <summary>
    /// Peppol PINT MY, the billing specification of Malaysia (https://docs.peppol.eu/poac/my/pint-my/).
    /// Only the UBL syntax is supported.
    /// </summary>
    PintMY = 4096,

    /// <summary>
    /// Peppol PINT AE, the billing specification of the United Arab Emirates (https://docs.peppol.eu/poac/ae/pint-ae/).
    /// Only the UBL syntax is supported.
    /// </summary>
    PintAE = 8192,

    /// <summary>
    /// NLCIUS, the Dutch core invoice usage specification of EN 16931 (SI-UBL 2.0 in UBL; https://github.com/peppolautoriteit-nl/validation).
    /// Written like the EN 16931 profile with its own specification identifier, in UBL and CII.
    /// </summary>
    NLCIUS = 16384,

    /// <summary>
    /// CIUS-RO, the Romanian core invoice usage specification of EN 16931 for e-Factura (RO_CIUS 1.0.1).
    /// Written like the EN 16931 profile with its own specification identifier, in UBL and CII.
    /// </summary>
    CIUSRO = 32768,

    /// <summary>
    /// CIUS-PT, the Portuguese core invoice usage specification of EN 16931 (CIUS-PT 2.1.1, eSPap).
    /// Written like the EN 16931 profile with its own specification identifier, in UBL and CII.
    /// </summary>
    CIUSPT = 131072,

    /// <summary>
    /// SRBDT, the Serbian core invoice usage specification of EN 16931 for the SEF system (srbdt:2022).
    /// Written like the EN 16931 profile with its own specification identifier, in UBL only.
    /// </summary>
    SRBDT = 262144,

    /// <summary>
    /// HR-CIUS 2025 with the Croatian extension (cius-2025 / ext-2025), the Croatian core invoice usage specification of EN 16931
    /// for Fiscalization 2.0. Written like the EN 16931 profile with its own specification identifier, in UBL only.
    /// </summary>
    HRCIUS = 524288,

    /// <summary>
    /// Peppol PINT OM, the billing specification of Oman (https://docs.peppol.eu/poac/om/pint-om/), reported to the Oman Tax Authority.
    /// Only the UBL syntax is supported.
    /// </summary>
    PintOM = 1048576
}


/// <summary>
/// Extension methods for <see cref="Profile"/>
/// </summary>
public static class ProfileExtensions
{
    /// <summary>
    /// Specification identifier (BT-24) of Peppol BIS Billing 3.0. National Peppol specifications append to it.
    /// </summary>
    internal const string PeppolBillingSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";

    /// <summary>
    /// Specification identifiers (BT-24) of the Peppol PINT billing specifications
    /// </summary>
    internal const string PintAUNZSpecificationIdentifier = "urn:peppol:pint:billing-1@aunz-1";
    internal const string PintJPSpecificationIdentifier = "urn:peppol:pint:billing-1@jp-1";
    internal const string PintSGSpecificationIdentifier = "urn:peppol:pint:billing-1@sg-1";
    internal const string PintMYSpecificationIdentifier = "urn:peppol:pint:billing-1@my-1";
    internal const string PintAESpecificationIdentifier = "urn:peppol:pint:billing-1@ae-1";
    internal const string PintOMSpecificationIdentifier = "urn:peppol:pint:billing-1@om-1";

    /// <summary>
    /// Specification identifiers (BT-24) of national core invoice usage specifications (CIUS) of EN 16931
    /// </summary>
    internal const string NLCIUSSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:fdc:nen.nl:nlcius:v1.0";
    internal const string CIUSROSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:efactura.mfinante.ro:CIUS-RO:1.0.1";
    internal const string CIUSPTSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:feap.gov.pt:CIUS-PT:2.1.1";
    internal const string SRBDTSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.rs:srbdt:2022";
    internal const string HRCIUSSpecificationIdentifier = "urn:cen.eu:en16931:2017#compliant#urn:mfin.gov.hr:cius-2025:1.0#conformant#urn:mfin.gov.hr:ext-2025:1.0";

    /// <summary>
    /// Business process identifier (BT-23) used by the Peppol PINT billing specifications
    /// </summary>
    internal const string PintBusinessProcessIdentifier = "urn:peppol:bis:billing";

    extension(Profile)
    {
        internal static Profile FromString(string s)
        {
            var profileMap = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase)
            {
                // v1
                { "urn:ferd:invoice:1.0:basic", Profile.Basic },
                { "urn:ferd:invoice:rc:basic", Profile.Basic },
                { "urn:ferd:CrossIndustryDocument:invoice:1p0:basic", Profile.Basic },
                { "urn:ferd:invoice:1.0:comfort", Profile.Comfort },
                { "urn:ferd:invoice:rc:comfort", Profile.Comfort },
                { "urn:ferd:CrossIndustryDocument:invoice:1p0:comfort", Profile.Comfort },
                { "urn:ferd:CrossIndustryDocument:invoice:1p0:E", Profile.Comfort },
                { "urn:ferd:invoice:1.0:extended", Profile.Extended },
                { "urn:ferd:invoice:rc:extended", Profile.Extended },
                { "urn:ferd:CrossIndustryDocument:invoice:1p0:extended", Profile.Extended },

                // v2
                { "urn:zugferd.de:2p0:minimum", Profile.Minimum },
                { "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic", Profile.Basic },
                { "urn:zugferd.de:2p0:basicwl", Profile.BasicWL },
                { "urn:cen.eu:en16931:2017", Profile.Comfort },
                { "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:comfort", Profile.Comfort },
                { "urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended", Profile.Extended },

                // v2.3
                { "urn:factur-x.eu:1p0:minimum", Profile.Minimum },
                { "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", Profile.Basic },
                { "urn:factur-x.eu:1p0:basicwl", Profile.BasicWL },
                // { "urn:cen.eu:en16931:2017", Profile.Comfort }, already inserted for v2. In case we remove v2, this line should be uncommented
                { "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", Profile.Extended },
                { "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2", Profile.XRechnung1 },
                { "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.0", Profile.XRechnung },
                { "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.1", Profile.XRechnung },
                { "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.2", Profile.XRechnung },
                { "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3", Profile.XRechnung },
                { "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", Profile.XRechnung },
                // accepted by the CII reader; there is no separate profile for the XRechnung extension
                { "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0", Profile.XRechnung },
                { "urn.cpro.gouv.fr:1p0:ereporting", Profile.EReporting },
                { PeppolBillingSpecificationIdentifier, Profile.Peppol },
                { PintAUNZSpecificationIdentifier, Profile.PintAUNZ },
                { PintJPSpecificationIdentifier, Profile.PintJP },
                { PintSGSpecificationIdentifier, Profile.PintSG },
                { PintMYSpecificationIdentifier, Profile.PintMY },
                { PintAESpecificationIdentifier, Profile.PintAE },
                { PintOMSpecificationIdentifier, Profile.PintOM },
                { NLCIUSSpecificationIdentifier, Profile.NLCIUS },
                { CIUSROSpecificationIdentifier, Profile.CIUSRO },
                { CIUSPTSpecificationIdentifier, Profile.CIUSPT },
                { SRBDTSpecificationIdentifier, Profile.SRBDT },
                { HRCIUSSpecificationIdentifier, Profile.HRCIUS }
            };

            // the identifier may be surrounded by white space in pretty printed XML
            if (s != null && profileMap.TryGetValue(s.Trim(), out var profile))
            {
                return profile;
            }
            // national Peppol specifications (e.g. EHF) extend the Peppol identifier, see PEPPOL-EN16931-R004
            else if (s != null && s.Trim().StartsWith(PeppolBillingSpecificationIdentifier, StringComparison.OrdinalIgnoreCase))
            {
                return Profile.Peppol;
            }
            else
            {
                return Profile.Unknown;
            }
        } // !FromString()
    }


    /// <param name="_">Profile</param>
    extension(Profile _)
    {
        internal string EnumToString(ZUGFeRDVersion version)
        {
            switch (version)
            {
                case ZUGFeRDVersion.Version1:
                    return _ switch
                    {
                        Profile.Basic => "urn:ferd:CrossIndustryDocument:invoice:1p0:basic",
                        Profile.Comfort => "urn:ferd:CrossIndustryDocument:invoice:1p0:comfort",
                        Profile.Extended => "urn:ferd:CrossIndustryDocument:invoice:1p0:extended",
                        _ => throw new UnsupportedException($"Profile {_} is not supported by ZUGFeRD version 1.0")
                    };
                case ZUGFeRDVersion.Version20:
                    return _ switch
                    {
                        Profile.Minimum => "urn:zugferd.de:2p0:minimum",
                        Profile.Basic => "urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic",
                        Profile.BasicWL => "urn:zugferd.de:2p0:basicwl",
                        Profile.Comfort => "urn:cen.eu:en16931:2017",
                        Profile.Extended => "urn:cen.eu:en16931:2017#conformant#urn:zugferd.de:2p0:extended",
                        _ => throw new UnsupportedException($"Profile {_} is not supported by ZUGFeRD version 2.0")
                    };
                case ZUGFeRDVersion.Version23:
                    switch (_)
                    {
                        case Profile.Minimum: return "urn:factur-x.eu:1p0:minimum";
                        case Profile.Basic: return "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic";
                        case Profile.BasicWL: return "urn:factur-x.eu:1p0:basicwl";
                        case Profile.Comfort: return "urn:cen.eu:en16931:2017";
                        case Profile.Extended: return "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended";
                        case Profile.XRechnung1: return "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_1.2";
                        case Profile.XRechnung:
                        {
                            if (DateTime.Now >= new DateTime(2024, 02, 01, 0, 0, 0, DateTimeKind.Local))
                            {
                                return "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0";
                            }
                            else
                            {
                                return "urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3";
                            }
                        }
                        case Profile.EReporting: return "urn.cpro.gouv.fr:1p0:ereporting";
                        case Profile.Peppol: return PeppolBillingSpecificationIdentifier;
                        case Profile.PintAUNZ: return PintAUNZSpecificationIdentifier;
                        case Profile.PintJP: return PintJPSpecificationIdentifier;
                        case Profile.PintSG: return PintSGSpecificationIdentifier;
                        case Profile.PintMY: return PintMYSpecificationIdentifier;
                        case Profile.PintAE: return PintAESpecificationIdentifier;
                        case Profile.PintOM: return PintOMSpecificationIdentifier;
                        case Profile.NLCIUS: return NLCIUSSpecificationIdentifier;
                        case Profile.CIUSRO: return CIUSROSpecificationIdentifier;
                        case Profile.CIUSPT: return CIUSPTSpecificationIdentifier;
                        case Profile.SRBDT: return SRBDTSpecificationIdentifier;
                        case Profile.HRCIUS: return HRCIUSSpecificationIdentifier;
                        default: throw new UnsupportedException($"Profile {_} is not supported by ZUGFeRD version 2.3");
                    }
                default:
                    throw new UnsupportedException($"New ZUGFeRDVersion '{version}' defined but not implemented!");
            }
        }

        /// <summary>
        /// Returns the profile name as used in the PDF/A XMP metadata
        /// </summary>
        public string GetXMPName()
        {
            return _ switch
            {
                Profile.BasicWL => "BASIC WL",
                Profile.Comfort => "EN 16931",
                Profile.XRechnung1 or Profile.XRechnung => "XRECHNUNG",
                _ => _.ToString().ToUpper()
            };
        }

        internal bool In(params Profile[] allowedProfiles)
        {
            return allowedProfiles.Contains(_);
        }

        /// <summary>
        /// Peppol PINT billing specifications
        /// </summary>
        internal bool IsPint()
        {
            return _.In(Profile.PintAUNZ, Profile.PintJP, Profile.PintSG, Profile.PintMY, Profile.PintAE, Profile.PintOM);
        }

        /// <summary>
        /// Specifications of the Peppol network: Peppol BIS Billing 3.0 and the PINT specifications. They are UBL only.
        /// </summary>
        internal bool IsPeppol()
        {
            return (_ == Profile.Peppol) || _.IsPint();
        }

        /// <summary>
        /// National core invoice usage specifications (CIUS) of EN 16931. They are written like the EN 16931 profile
        /// (Comfort in CII, the full EN 16931 data model in UBL) with their own specification identifier.
        /// </summary>
        internal bool IsNationalCius()
        {
            return _.In(Profile.NLCIUS, Profile.CIUSRO, Profile.CIUSPT, Profile.SRBDT, Profile.HRCIUS);
        }
    }


    // !GetXMPName()
}
