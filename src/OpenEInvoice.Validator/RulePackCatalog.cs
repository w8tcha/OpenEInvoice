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

namespace OpenEInvoice.Validator;

#pragma warning disable S1075 // the official download locations are pinned on purpose, together with their hashes
/// <summary>
/// The rule packs the validator knows, with the official source and the SHA-256 hash of every file it uses.
/// A file whose hash differs is never used.
/// </summary>
public static class RulePackCatalog
{
    /// <summary>XRechnung 3.0.2 validator configuration of KoSIT: UBL 2.1 and CII D16B schemas, EN 16931 rules (CEN 1.3.16) and XRechnung rules (Schematron 2.6.0)</summary>
    public static RulePackInfo XRechnung { get; } = new(
        RulePackId.XRechnung,
        "XRechnung validator configuration (KoSIT)",
        "3.0.2 / 2026-08-31",
        "xrechnung-2026-08-31",
        new Uri("https://github.com/itplr-kosit/validator-configuration-xrechnung/releases/download/v2026-08-31/xrechnung-3.0.2-validator-configuration-2026-08-31.zip"),
        "2530cd107c414511c5d0462ec10f886910395abfca820db82e83d70bf01221a8",
        "Apache-2.0 (KoSIT), EN 16931 rules EUPL-1.2 (CEN)",
        [
            new("scenarios.xml", "3e8161a39dfaa6aea4d990b279aab848be4f4c6169e820f354a159bda7693fb0"),
            new("resources/cii/16b/xsd/CrossIndustryInvoice_100pD16B.xsd", "3baf143b90f289d62c5dfb086aa51fa183490a2d0b38a40c6b31dcae0760f2ba"),
            new("resources/cii/16b/xsd/CrossIndustryInvoice_QualifiedDataType_100pD16B.xsd", "6649215914728652e883662bec1d3eab008c215e86a59f3bb417db9723ee8c5c"),
            new("resources/cii/16b/xsd/CrossIndustryInvoice_ReusableAggregateBusinessInformationEntity_100pD16B.xsd", "1c42244298a863bcc0b5196983ff0a5d084fcabe58aea77ef82b242e7cd0ddfd"),
            new("resources/cii/16b/xsd/CrossIndustryInvoice_UnqualifiedDataType_100pD16B.xsd", "04fce6f6f28521886731294be18a4e6bb5cb3003456457d99ad5c4d3e652f497"),
            new("resources/cii/16b/xsl/EN16931-CII-validation.xsl", "0911e927f13f9ae2cdc7f973643f27bf0ad3c5da02483c04a5b8a47eb4822199"),
            new("resources/ubl/2.1/xsd/common/CCTS_CCT_SchemaModule-2.1.xsd", "dd546e4809df86b6445589f69f0d6c9df162840ae386574ddfc1da7638103e15"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonAggregateComponents-2.1.xsd", "580b5af6f68f7f556bd15945ba0e819cbf561442c81694f9b9468036ebedec4d"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonBasicComponents-2.1.xsd", "a3b349bf92e5cff26e303d2f05b7e00c884dcafcfd9e12755fb80289abf5e22e"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonExtensionComponents-2.1.xsd", "ad7a4e490978adfbcfc5ec0bb20941cf11ac960ccf0c4de8791a7c731a8dbe87"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonSignatureComponents-2.1.xsd", "4fa9e2370100040fe14c43e135ef77e2eb66b21cb8dbfc2ffb8d82ae991fe92e"),
            new("resources/ubl/2.1/xsd/common/UBL-CoreComponentParameters-2.1.xsd", "8be3379dbdcbcc7802fafdd16bac72c48fff1c0bb364213a31a17911dd06100b"),
            new("resources/ubl/2.1/xsd/common/UBL-ExtensionContentDataType-2.1.xsd", "fcee77a11870208e6377ea6311b9f2a050bca24bdad8606ea02d71e9f9e72f8d"),
            new("resources/ubl/2.1/xsd/common/UBL-QualifiedDataTypes-2.1.xsd", "7dcb156e610239c97ae70940cf4653b88e48c3595bf5f56a2204a32e2893e6cf"),
            new("resources/ubl/2.1/xsd/common/UBL-SignatureAggregateComponents-2.1.xsd", "9234c2ca48dbfa9a22a786112bb075c5922a305170920eaab1e3c04fa0b7344b"),
            new("resources/ubl/2.1/xsd/common/UBL-SignatureBasicComponents-2.1.xsd", "0fbe2d7afff0c1e11164b8ec83e13f18801021c3c87e390a9d76f9cf862f6a64"),
            new("resources/ubl/2.1/xsd/common/UBL-UnqualifiedDataTypes-2.1.xsd", "09052d406b4293e2a5f9c2bfee6df10ad4d8d5f0b36e24a6349d7f7936d89eb6"),
            new("resources/ubl/2.1/xsd/common/UBL-XAdESv132-2.1.xsd", "a4f726bcf8cc3f7d9ffa4dab99e005535a8e8b60dced1e5d94578d2e05afa96e"),
            new("resources/ubl/2.1/xsd/common/UBL-XAdESv141-2.1.xsd", "1fa4625e9cefcb7a9abb5ac1b64315547450031eece8a55bd584e4ba4b79dbc1"),
            new("resources/ubl/2.1/xsd/common/UBL-xmldsig-core-schema-2.1.xsd", "101909c9f06456d61ddcc4fb982f1d40dc357b439f393b1a2eb46e42acd60809"),
            new("resources/ubl/2.1/xsd/maindoc/UBL-Invoice-2.1.xsd", "3a5aacd823f0e5b8f25ae7b5191c2002d5333ba351d87de9371ed62dca2b2b0c"),
            new("resources/ubl/2.1/xsd/maindoc/UBL-CreditNote-2.1.xsd", "1e117b6c1ab713604b29b0d685442a81a0c78a82575445ee8c43e6050cda7454"),
            new("resources/ubl/2.1/xsl/EN16931-UBL-validation.xsl", "759f2d2e830c7fd1d5a6e8b4f61e5dbafc7a7805862c4ae1c749eeac6adde698"),
            new("resources/xrechnung/3.0.2/xsl/XRechnung-CII-validation.xsl", "ec54f662803a87f527ec606d1320bc404f1657a848af6a76f37f32905e4aac40"),
            new("resources/xrechnung/3.0.2/xsl/XRechnung-UBL-validation.xsl", "e32d831668facbbd5136cc0119bf1dd6f92ac20738aa3b3f021586f5a305c738")
        ]);

    /// <summary>Peppol BIS Billing 3.0.21 validator configuration of KoSIT: UBL 2.1 schemas, EN 16931 and Peppol rules</summary>
    public static RulePackInfo PeppolBis { get; } = new(
        RulePackId.PeppolBis,
        "Peppol BIS Billing 3.0 validator configuration (KoSIT)",
        "3.0.21",
        "peppol-bis-3.0.21",
        new Uri("https://github.com/itplr-kosit/validator-configuration-bis/releases/download/release-3.0.21/validation-configuration-bis-3.0.21.zip"),
        "399395de5f6240a76ccc5751e4ee9dd329e37f5f7cfe4ee5c93188294ce8cd68",
        "Apache-2.0 (KoSIT, OpenPeppol), EN 16931 rules EUPL-1.2 (CEN)",
        [
            new("scenarios.xml", "d888eaf4311bf08b71311c5ea8d90dfa326748e7733f797662a796cfa217ae36"),
            new("resources/ubl/2.1/xsd/common/CCTS_CCT_SchemaModule-2.1.xsd", "dd546e4809df86b6445589f69f0d6c9df162840ae386574ddfc1da7638103e15"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonAggregateComponents-2.1.xsd", "580b5af6f68f7f556bd15945ba0e819cbf561442c81694f9b9468036ebedec4d"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonBasicComponents-2.1.xsd", "a3b349bf92e5cff26e303d2f05b7e00c884dcafcfd9e12755fb80289abf5e22e"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonExtensionComponents-2.1.xsd", "ad7a4e490978adfbcfc5ec0bb20941cf11ac960ccf0c4de8791a7c731a8dbe87"),
            new("resources/ubl/2.1/xsd/common/UBL-CommonSignatureComponents-2.1.xsd", "4fa9e2370100040fe14c43e135ef77e2eb66b21cb8dbfc2ffb8d82ae991fe92e"),
            new("resources/ubl/2.1/xsd/common/UBL-CoreComponentParameters-2.1.xsd", "8be3379dbdcbcc7802fafdd16bac72c48fff1c0bb364213a31a17911dd06100b"),
            new("resources/ubl/2.1/xsd/common/UBL-ExtensionContentDataType-2.1.xsd", "fcee77a11870208e6377ea6311b9f2a050bca24bdad8606ea02d71e9f9e72f8d"),
            new("resources/ubl/2.1/xsd/common/UBL-QualifiedDataTypes-2.1.xsd", "7dcb156e610239c97ae70940cf4653b88e48c3595bf5f56a2204a32e2893e6cf"),
            new("resources/ubl/2.1/xsd/common/UBL-SignatureAggregateComponents-2.1.xsd", "9234c2ca48dbfa9a22a786112bb075c5922a305170920eaab1e3c04fa0b7344b"),
            new("resources/ubl/2.1/xsd/common/UBL-SignatureBasicComponents-2.1.xsd", "0fbe2d7afff0c1e11164b8ec83e13f18801021c3c87e390a9d76f9cf862f6a64"),
            new("resources/ubl/2.1/xsd/common/UBL-UnqualifiedDataTypes-2.1.xsd", "09052d406b4293e2a5f9c2bfee6df10ad4d8d5f0b36e24a6349d7f7936d89eb6"),
            new("resources/ubl/2.1/xsd/common/UBL-XAdESv132-2.1.xsd", "a4f726bcf8cc3f7d9ffa4dab99e005535a8e8b60dced1e5d94578d2e05afa96e"),
            new("resources/ubl/2.1/xsd/common/UBL-XAdESv141-2.1.xsd", "1fa4625e9cefcb7a9abb5ac1b64315547450031eece8a55bd584e4ba4b79dbc1"),
            new("resources/ubl/2.1/xsd/common/UBL-xmldsig-core-schema-2.1.xsd", "101909c9f06456d61ddcc4fb982f1d40dc357b439f393b1a2eb46e42acd60809"),
            new("resources/ubl/2.1/xsd/maindoc/UBL-Invoice-2.1.xsd", "3a5aacd823f0e5b8f25ae7b5191c2002d5333ba351d87de9371ed62dca2b2b0c"),
            new("resources/ubl/2.1/xsd/maindoc/UBL-CreditNote-2.1.xsd", "1e117b6c1ab713604b29b0d685442a81a0c78a82575445ee8c43e6050cda7454"),
            new("resources/peppol/billing-bis/3.0.21/CEN-EN16931-UBL.xslt", "a8a54aef3699057a3820cd2ebcac8ea3c364a6ebaf4a237e62064a5bc2877c4a"),
            new("resources/peppol/billing-bis/3.0.21/PEPPOL-EN16931-UBL.xslt", "8c6b935b1bc0bb17d29d949b0aa27ecc62021b613b9fba173cd6bfec6b3f0008")
        ]);

    /// <summary>
    /// Factur-X 1.10.0 / ZUGFeRD 2.6.0 schemas and Schematron for the profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.
    /// FNFE-MPE and FeRD hand the package out only after a registration, so it cannot be downloaded automatically:
    /// import the zip file or its folder with <see cref="RulePackStore.Import(RulePackId, string)"/>.
    /// </summary>
    public static RulePackInfo FacturX { get; } = new(
        RulePackId.FacturX,
        "Factur-X 1.10.0 / ZUGFeRD 2.6.0 (FNFE-MPE, FeRD)",
        "1.10.0",
        "facturx-1.10.0",
        null,
        null,
        "see the license file in the Factur-X / ZUGFeRD package",
        [
            new("facturx/FACTUR-X_MINIMUM.xslt", "1be81b7e3be22426e8b8d3dbdb663235916befff9a1fccb33cb4ed0e11e465b5"),
            new("facturx/FACTUR-X_MINIMUM_codedb.xml", "ed8f11f20a9186e4c7f140cc9d46a17c4a057315cc2b23abe909c9f6f917fad5"),
            new("facturx/Factur-X_1.10.0_MINIMUM.xsd", "1e888d4723ee501d63daf824952ee45e029c3e7b734243a8b49fa95786b4e8c7"),
            new("facturx/Factur-X_1.10.0_MINIMUM_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd", "7830de0041e47dd035fb482d369414422768ff215a3cf668f9fa83f720cec2cc"),
            new("facturx/Factur-X_1.10.0_MINIMUM_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd", "eefc88c1cfad6cf91c8ce0bf7c5d12578248349e6f392ad34ca52f42fb50f68d"),
            new("facturx/Factur-X_1.10.0_MINIMUM_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd", "72be86f8bfb1cf8de66964f828f1b3f7c30d077dc0e62aedb661ed9d7a30dce9"),
            new("facturx/FACTUR-X_BASIC-WL.xslt", "05d6d47e517b54ca13b29b39176d2c47b1b80ef94fb2596fec37fec5996fae8b"),
            new("facturx/FACTUR-X_BASIC-WL_codedb.xml", "b239c06b699182d278877e2b7a5a5bc74ce13fe1d5412532b428f63091981ff0"),
            new("facturx/Factur-X_1.10.0_BASICWL.xsd", "6715207cd034eb7bbc22760efca9858f39e44607345b3f172a6bdc6c7d86b5d4"),
            new("facturx/Factur-X_1.10.0_BASICWL_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd", "fd6958ad55567fbffb127b62b80d9cc76039a6f90315b81cba890646b824743f"),
            new("facturx/Factur-X_1.10.0_BASICWL_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd", "e5578750c720928bc35ccd700f038abd492d0671c33198c314a30df62f005b5b"),
            new("facturx/Factur-X_1.10.0_BASICWL_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd", "b4f37707cfc2da2f08679bb3503fd565d2ddc50dc6f58d877f8ee070f59a6f47"),
            new("facturx/FACTUR-X_BASIC.xslt", "b99c92620a408a44311e5359e7da3eb58af8f07bc1991ab08d28aef88699d2bc"),
            new("facturx/FACTUR-X_BASIC_codedb.xml", "7882b7d9618d015461756c38a1b35b473a2eacad886d35d58930b3442134f59d"),
            new("facturx/Factur-X_1.10.0_BASIC.xsd", "78f181e8b5ef8923c65792a6d7509398ed657f79b194b34af2065d37adb41a61"),
            new("facturx/Factur-X_1.10.0_BASIC_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd", "fd6958ad55567fbffb127b62b80d9cc76039a6f90315b81cba890646b824743f"),
            new("facturx/Factur-X_1.10.0_BASIC_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd", "72a286d0aa05fbde77716727be9e41798d438d86b98a2bf4f4fcbbd8107da7a2"),
            new("facturx/Factur-X_1.10.0_BASIC_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd", "f6baf87cd3d6ae7b26fe6c6677307bbd13c98c2ce22d29403089ad614a837aaf"),
            new("facturx/FACTUR-X_EN16931.xslt", "a43fc97dfe21b8ab18aa58d43b82a082a35c32b5ad5be33b773b67875f4c3891"),
            new("facturx/FACTUR-X_EN16931_codedb.xml", "47591485f0ebcdcef9a0701d39497877900b5d4f06586543343e81ddc4a4a34b"),
            new("facturx/Factur-X_1.10.0_EN16931.xsd", "d9f7287b26e2ba5f23bf34e32977c87a33dc852cf2d8982d116396a6ab6335d9"),
            new("facturx/Factur-X_1.10.0_EN16931_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd", "5a3ce756cfa8d4f2ff3165d68123cfb7fbf3c7b64664edb0de38cca64d5c413b"),
            new("facturx/Factur-X_1.10.0_EN16931_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd", "c1e02ee4345bde92c0531b23116b960abd468e4135c26bda9c8f5df8d8f02bce"),
            new("facturx/Factur-X_1.10.0_EN16931_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd", "42dff1106693881863ca87dbd0201d7374df088ee6ae5ec9400460c5ea062f97"),
            new("facturx/FACTUR-X_EXTENDED.xslt", "79c9cca44e1013530df588614c590313085eefca5f6c9430dc818f877e44b4e0"),
            new("facturx/FACTUR-X_EXTENDED_codedb.xml", "d74c27c134c8e7a797becfb1b3bd831312f16d4840b9b417cf52f011fbfc39b6"),
            new("facturx/Factur-X_1.10.0_EXTENDED.xsd", "26c7836b39fad2a2567a84c55ce08a5d8387d587cf8a2322a610dc3257caacf6"),
            new("facturx/Factur-X_1.10.0_EXTENDED_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd", "3cb5d6238e2500b36fe6f5ec692699dbb5bf2fa61217601853b473e7c547882f"),
            new("facturx/Factur-X_1.10.0_EXTENDED_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd", "57969d73505cb0c53a36e81b925fec6c491b704804c77e6480507e820f0bec70"),
            new("facturx/Factur-X_1.10.0_EXTENDED_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd", "d2eb00c8aebdb8291288c2c8a00960a7e242772b8fab5d1c06ac5b4e23ca35fb")
        ]);

    /// <summary>All known rule packs</summary>
    public static IReadOnlyList<RulePackInfo> All { get; } = [XRechnung, PeppolBis, FacturX];

    /// <summary>Returns the rule pack with the given id</summary>
    /// <param name="id">The rule pack id</param>
    /// <returns>The rule pack</returns>
    public static RulePackInfo Get(RulePackId id)
    {
        return All.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown rule pack");
    } // !Get()
}
