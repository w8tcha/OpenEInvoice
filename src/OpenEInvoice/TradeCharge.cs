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
/// Allowance or charge
///
/// Example:
/// <SpecifiedTradeAllowanceCharge>
///   <ChargeIndicator>false</ChargeIndicator>
///      <BasisAmount currencyID="EUR">137.30</BasisAmount>
///      <ActualAmount>13.73</ActualAmount>
///      <Reason>Sondernachlass</Reason>
///      <CategoryTradeTax>
///        <TypeCode>VAT</TypeCode>
///        <CategoryCode>S</CategoryCode>
///        <ApplicablePercent>7</ApplicablePercent>
///      </CategoryTradeTax>
///    </SpecifiedTradeAllowanceCharge>
/// </summary>
public class TradeCharge : AbstractTradeAllowanceCharge
{
    /// <summary>
    /// Initializes a new charge
    /// </summary>
    public TradeCharge()
    {
        ChargeIndicator = true;
    } // !TradeCharge()



    /// <summary>
    /// The reason code for the surcharge or discount
    /// </summary>
    public ChargeReasonCodes? ReasonCode { get; internal set; }

    /// <summary>
    /// Type of a non-VAT tax that is charged, e.g. an excise duty (UNTDID 5153 without VAT).
    /// Written instead of ReasonCode, as ReasonCode with listID="5153".
    ///
    /// BT-177-1 (document level), BT-193-1 (invoice line), BT-X-616-1 (item price)
    /// (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public TaxTypes? NonVATTaxCode { get; set; }
}
