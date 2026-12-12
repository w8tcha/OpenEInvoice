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
/// Delivery term codes according to UNTDID 4053 + INCOTERMS code lists
/// Delivery terms (code), BT-X-145
/// </summary>
public enum TradeDeliveryTermCodes
{
    /// <summary>
    /// Delivery arranged by the supplier
    ///
    /// Indicates that the supplier will arrange delivery of the goods.
    /// </summary>
    [EnumStringValue("1")]
    _1,

    /// <summary>
    /// Delivery arranged by logistic service provider
    ///
    /// Code indicating that the logistic service provider has
    /// arranged the delivery of goods.
    /// </summary>
    [EnumStringValue("2")]
    _2,

    /// <summary>
    /// CFR
    /// Cost and Freight (insert named port of destination)
    /// </summary>
    [EnumStringValue("CFR")]
    CFR,

    /// <summary>
    /// CIF
    /// Cost, Insurance and Freight (insert named port of destination)
    /// </summary>
    [EnumStringValue("CIF")]
    CIF,

    /// <summary>
    /// CIP
    /// Carriage and Insurance Paid To (insert named place of destination)
    /// </summary>
    [EnumStringValue("CIP")]
    CIP,

    /// <summary>
    /// CPT
    /// Carriage Paid To (insert named place of destination)
    /// </summary>
    [EnumStringValue("CPT")]
    CPT,

    /// <summary>
    /// DAP
    /// Delivered at Place (insert named place of destination)
    /// </summary>
    [EnumStringValue("DAP")]
    DAP,

    /// <summary>
    /// DDP
    /// Delivered Duty Paid (insert named place of destination)
    /// </summary>
    [EnumStringValue("DDP")]
    DDP,

    /// <summary>
    /// DPU
    /// Delivered at Place Unloaded (insert named place of destination)
    /// </summary>
    [EnumStringValue("DPU")]
    DPU,

    /// <summary>
    /// EXW
    /// Ex Works (insert named place of delivery)
    /// </summary>
    [EnumStringValue("EXW")]
    EXW,

    /// <summary>
    /// FAS
    /// Free Alongside Ship (insert named port of shipment)
    /// </summary>
    [EnumStringValue("FAS")]
    FAS,

    /// <summary>
    /// FCA
    /// Free Carrier (insert named place of delivery)
    /// </summary>
    [EnumStringValue("FCA")]
    FCA,

    /// <summary>
    /// FOB
    /// Free on Board (insert named port of shipment)
    /// </summary>
    [EnumStringValue("FOB")]
    FOB
}
