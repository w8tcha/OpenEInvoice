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
/// An additional gross or net price of an invoice line that is given for information only,
/// e.g. the old or the new price of the item.
///
/// The price that is applied to the item is given in TradeLineItem.GrossUnitPrice and
/// TradeLineItem.NetUnitPrice.
///
/// Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only
/// </summary>
public class ItemPrice
{
    /// <summary>
    /// Type of the price, e.g. old or new price
    ///
    /// BT-X-617 (gross price), BT-X-618 (net price)
    /// </summary>
    public PriceTypeCodes TypeCode { get; set; }

    /// <summary>
    /// Unit price, excluding VAT
    ///
    /// BT-148 (gross price), BT-146 (net price)
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// The number of item units to which the price applies; the unit code of the line is used
    ///
    /// BT-149-1 (gross price), BT-149 (net price)
    /// </summary>
    public decimal? BasisQuantity { get; set; }

    /// <summary>
    /// Unit price including VAT
    ///
    /// BT-X-621 (gross price), BT-X-619 (net price)
    /// </summary>
    public decimal? AmountIncludingVAT { get; set; }
}
