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
/// Price type codes (UNTDID 5387) for item gross and net prices
///
/// BT-X-617, BT-X-618 (Factur-X 1.10 / ZUGFeRD 2.6, Extended)
///
/// A price without a price type code is the price that is applied to the item.
/// Prices with a price type code are given for information only.
/// </summary>
public enum PriceTypeCodes
{
    /// <summary>
    /// New price
    /// </summary>
    [EnumStringValue("AAK")]
    AAK,

    /// <summary>
    /// Old price
    /// </summary>
    [EnumStringValue("AAL")]
    AAL
}
