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
/// A charge that is collected on behalf of a third party, e.g. a fee or tax that the seller
/// collects for somebody else. The amount is not part of the invoice total (BT-112) but is
/// added to the amount due for payment (BT-115).
///
/// BG-34 (Factur-X 1.09+ / ZUGFeRD 2.5+, Extended profile only)
/// </summary>
public class FinancialAdjustment
{
    /// <summary>
    /// Description of the charge
    ///
    /// BT-180
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// Amount collected on behalf of the third party
    ///
    /// BT-179
    /// </summary>
    public decimal Amount { get; set; }
}
