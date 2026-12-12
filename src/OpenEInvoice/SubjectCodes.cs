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
/// UNTDID 4451 — Text subject qualifier
/// Version 24A
/// https://service.unece.org/trade/untdid/d23a/tred/tred4451.htm
/// </summary>
public enum SubjectCodes
{
    /// <summary>
    /// Terms of payments
    /// </summary>
    /// [4276] Conditions of payment between the parties to a transaction(generic term).
    AAB,

    /// <summary>
    /// Dangerous goods additional information
    /// </summary>
    /// Additional information concerning dangerous goods.
    AAC,

    /// <summary>
    /// General information
    /// </summary>
    /// General information about this purchase
    AAI,

    /// <summary>
    /// Additional conditions for this purchase
    ///
    /// Information on retention of title
    /// </summary>
    AAJ,

    /// <summary>
    /// Price conditions
    ///
    /// Information on reductions of the price (e.g. discounts or bonus agreements)
    /// </summary>
    AAK,

    /// <summary>
    /// Government information
    /// </summary>
    /// Self explanatory.
    ABL,

    /// <summary>
    /// Accounting information
    /// </summary>
    /// Accounting information about this purchase
    ABN,

    /// <summary>
    /// Factor assignment clause
    /// </summary>
    /// Assignment based on an agreement between seller and factor.
    ACC,

    /// <summary>
    /// Additional information
    /// </summary>
    /// Additional information about this purchase
    ACB,

    /// <summary>
    /// Text subject is note.
    /// </summary>
    ADU,

    /// <summary>
    /// Instructions to the paying and/or accepting and/or negotiating bank
    /// </summary>
    AET,

    /// <summary>
    /// Consignment routing
    /// </summary>
    /// Information on routing of the consignment.
    AIN,

    /// <summary>
    /// Processing Instructions
    /// </summary>
    BAR,

    /// <summary>
    /// Waste information
    /// </summary>
    /// Text describing waste related information.
    BLU,

    /// <summary>
    /// Order information
    /// </summary>
    COI,

    /// <summary>
    /// Customs declaration information
    /// </summary>
    /// Note contains customs declaration information.
    CUS,

    /// <summary>
    /// Payment detail/remittance information
    /// </summary>
    /// The free text contains payment details.
    PMD,
        
    /// <summary>
    /// Delivery information
    /// </summary>
    DEL,
        
    /// <summary>
    /// Delivery instructions
    /// </summary>
    /// The free text contains delivery instructions.
    DIN,

    /// <summary>
    /// Payment information
    ///
    /// Notification of the assignment of the
    /// receivable (e.g. to a factoring company)
    /// </summary>
    PMT,

    /// <summary>
    /// Price calculation formula
    ///
    /// For example the meter reading,
    /// meter etc. or other notes
    /// regarding billing.
    /// </summary>
    PRF,

    /// <summary>
    /// Regulatory information
    ///
    /// Information about the supplying company
    /// (managing director, commercial register number
    /// etc.)
    /// </summary>
    REG,

    /// <summary>
    /// Supplier remarks
    /// Remarks from or for a supplier of goods or services.
    /// </summary>
    SUR,

    /// <summary>
    /// Tax declaration
    ///
    /// Reason for the tax exemption
    /// </summary>
    TXD,

    /// <summary>
    /// Warehouse instruction/information
    ///
    /// Note contains warehouse information.
    /// </summary>
    WHI,

    /// <summary>
    /// Mutually defined
    ///
    /// Note contains information mutually defined by trading partners.
    /// </summary>
    ZZZ,

    /// <summary>
    /// Other service information
    /// OSI is a code from the UNTDID 4451 code list.
    /// </summary>
    OSI,

    /// <summary>
    /// Certification statements
    ///
    /// Information about certifications (ZUGFeRD 1.0, free texts at line item level)
    /// </summary>
    AAY,

    /// <summary>
    /// Product information
    ///
    /// Product information such as serial number/batch,
    /// WEEE number, model number etc. (ZUGFeRD 1.0, free texts at line item level)
    /// </summary>
    PRD
}
