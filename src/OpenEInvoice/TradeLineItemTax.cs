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
/// A further tax that applies to an invoice line besides its main tax category
/// (TradeLineItem.TaxCategoryCode), e.g. the Malaysian tourism tax (TTX, tax scheme AAL) on a hotel stay that also carries sales tax.
///
/// Only Peppol PINT allows more than one tax category on a line. It is written to UBL as a further
/// cac:ClassifiedTaxCategory, together with a line-level cac:TaxTotal that holds the amounts of the further taxes.
/// EN 16931 profiles allow one tax category per line (UBL-SR-48), so further taxes are not written there.
/// CFDI (Mexico) writes further taxes as IEPS (TaxTypes.EXC), and withheld VAT (TaxTypes.VAT) or income tax (TaxTypes.IND) as withholdings.
/// The further tax must also be part of the document tax breakdown (InvoiceDescriptor.Taxes).
/// </summary>
public class TradeLineItemTax
{
    /// <summary>
    /// Tax scheme, e.g. TaxTypes.AAL for the Malaysian tourism tax
    /// </summary>
    public TaxTypes? TypeCode { get; set; } = TaxTypes.VAT;

    /// <summary>
    /// Tax category, e.g. TaxCategoryCodes.TTX
    /// </summary>
    public TaxCategoryCodes? CategoryCode { get; set; }

    /// <summary>
    /// Tax rate in percent. Not written for categories without a rate (e.g. TTX, O).
    /// </summary>
    public decimal? Percent { get; set; }

    /// <summary>
    /// Fixed tax amount per unit, e.g. tourism tax per night
    /// </summary>
    public decimal? PerUnitAmount { get; set; }

    /// <summary>
    /// Unit the per-unit amount refers to, e.g. QuantityCodes.DAY
    /// </summary>
    public QuantityCodes? BaseUnitMeasure { get; set; }

    /// <summary>
    /// Tax amount of this line for this tax.
    /// If empty it is calculated as line net amount * Percent / 100, or as PerUnitAmount * billed quantity.
    /// </summary>
    public decimal? TaxAmount { get; set; }

    /// <summary>
    /// The tax is withheld by the buyer and deducted from the amount payable instead of being added to it,
    /// e.g. the Mexican income tax or VAT withholding (CFDI: Retencion). Written only to CFDI.
    /// </summary>
    public bool Withheld { get; set; }

    /// <summary>
    /// National name of the tax where the tax type code does not identify it, e.g. PIS, COFINS or IPI on a Brazilian NF-e
    /// </summary>
    public string SchemeName { get; set; }
} // !TradeLineItemTax
