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
/// Abstract base class for the various types
/// of charges
/// </summary>
public abstract class Charge
{
    /// <summary>
    /// Tax that is applied to the charge
    /// </summary>
    /// <value></value>
    public Tax Tax { get; set; }


    /// <summary>
    /// Monetary charge amount, presented in the respective currency
    /// </summary>
    /// <value></value>
    public decimal Amount { get; set; }


    /// <summary>
    /// Amount of the allowance or charge including VAT.
    /// Informative, for invoices that are based on prices including VAT.
    ///
    /// Item price allowance/charge: BT-X-620/BT-X-622,
    /// invoice line allowance/charge: BT-X-625/BT-X-626,
    /// document level allowance/charge: BT-X-627/BT-X-628,
    /// logistics service charge: BT-X-630
    /// (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public decimal? AmountIncludingVAT { get; set; }
}
