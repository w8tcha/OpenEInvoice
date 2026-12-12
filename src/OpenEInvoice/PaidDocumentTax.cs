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
/// A tax of a paid invoice in proportion to the amount paid (CFDI: TrasladoDR or RetencionDR)
/// </summary>
public class PaidDocumentTax
{
    /// <summary>
    /// The tax: VAT (IVA), TaxTypes.IND for income tax (ISR) or TaxTypes.EXC for IEPS
    /// </summary>
    public TaxTypes TypeCode { get; set; } = TaxTypes.VAT;

    /// <summary>
    /// S or Z for a rate, E for exempt (Exento)
    /// </summary>
    public TaxCategoryCodes CategoryCode { get; set; } = TaxCategoryCodes.S;

    /// <summary>
    /// Tax rate in percent
    /// </summary>
    public decimal? Percent { get; set; }

    /// <summary>
    /// Fixed tax amount per unit (Cuota), instead of a rate
    /// </summary>
    public decimal? PerUnitAmount { get; set; }

    /// <summary>
    /// The basis of the tax paid (BaseDR), in the invoice currency
    /// </summary>
    public decimal BasisAmount { get; set; }

    /// <summary>
    /// The tax paid (ImporteDR), in the invoice currency; empty when exempt
    /// </summary>
    public decimal? TaxAmount { get; set; }

    /// <summary>
    /// The tax is withheld (RetencionDR)
    /// </summary>
    public bool Withheld { get; set; }
} // !PaidDocumentTax
