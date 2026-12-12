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

namespace OpenEInvoice;

/// <summary>
/// Details of an advance payment in the Extended profile (BG-X-45).
/// </summary>
public class AdvancePayment
{
    /// <summary>
    /// Paid advance payment amount. Mandatory within BG-X-45.
    /// </summary>
    public decimal? PaidAmount { get; set; }

    /// <summary>
    /// Date of the receipt of payment.
    /// </summary>
    public DateTime? FormattedReceivedDateTime { get; set; }

    /// <summary>
    /// Taxes included in the advance payment. At least one entry is required.
    /// </summary>
    public List<Tax> IncludedTradeTaxes { get; internal set; } = [];

    /// <summary>
    /// Reference to the related advance payment invoice.
    /// </summary>
    public InvoiceReferencedDocument InvoiceSpecifiedReferencedDocument { get; internal set; }


    /// <summary>
    /// Adds an included tax.
    /// </summary>
    /// <param name="tax">Included tax</param>
    /// <returns>The added tax</returns>
    public Tax AddIncludedTradeTax(Tax tax)
    {
        if (tax == null)
        {
            throw new ArgumentNullException(nameof(tax));
        }

        IncludedTradeTaxes.Add(tax);
        return tax;
    } // !AddIncludedTradeTax()


    /// <summary>
    /// Creates or updates the reference to the related advance payment invoice.
    /// </summary>
    /// <param name="id">Invoice number</param>
    /// <param name="issueDateTime">Invoice date</param>
    /// <param name="typeCode">Invoice type</param>
    public void SetInvoiceReferencedDocument(string id, DateTime? issueDateTime = null, InvoiceType? typeCode = null)
    {
        InvoiceSpecifiedReferencedDocument ??= new InvoiceReferencedDocument();
        InvoiceSpecifiedReferencedDocument.ID = id;
        InvoiceSpecifiedReferencedDocument.IssueDateTime = issueDateTime;
        InvoiceSpecifiedReferencedDocument.TypeCode = typeCode;
    } // !SetInvoiceReferencedDocument()
}
