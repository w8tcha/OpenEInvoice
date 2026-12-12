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
/// Detailed Information about Preceding Invoice
/// </summary>
public class InvoiceReferencedDocument : BaseReferencedDocument
{
    /// <summary>
    /// BT-X-332 - Can be used in the case of a final invoice following a prepaid invoice to refer to the previous prepaid invoices.
    /// Code list UNCL 1001 restricted as BT-3.
    /// </summary>
    public InvoiceType? TypeCode { get; set; }

    /// <summary>
    /// Line of the preceding invoice that is referenced.
    /// Only written for references on invoice line level.
    ///
    /// BT-X-540 (Extended profile only)
    /// </summary>
    public string LineID { get; set; }

    /// <summary>
    /// Unique identifier the tax authority gave the preceding invoice, e.g. the MyInvois UUID of the invoice a Malaysian credit note corrects.
    /// Written only to the national formats that use it.
    /// </summary>
    public string UniversallyUniqueIdentifier { get; set; }

    /// <summary>
    /// Total amount of the preceding invoice, e.g. the payable amount of the invoice a Jordanian JoFotara return refers to.
    /// Written only to the national formats that use it.
    /// </summary>
    public decimal? TotalAmount { get; set; }
}
