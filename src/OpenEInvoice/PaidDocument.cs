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
using System.Linq;

namespace OpenEInvoice;

/// <summary>
/// An invoice settled, completely or in part, by a received payment (CFDI: DoctoRelacionado)
/// </summary>
public class PaidDocument
{
    /// <summary>
    /// Identifier of the paid invoice: for CFDI the folio fiscal (UUID) of its stamp
    /// </summary>
    public string ID { get; set; }

    /// <summary>
    /// Series of the paid invoice, if it has one
    /// </summary>
    public string Series { get; set; }

    /// <summary>
    /// Number (folio) of the paid invoice
    /// </summary>
    public string InvoiceNo { get; set; }

    /// <summary>
    /// Currency of the paid invoice; the balances and the paid amount are in this currency
    /// </summary>
    public CurrencyCodes Currency { get; set; } = CurrencyCodes.MXN;

    /// <summary>
    /// Units of the invoice currency that equal one unit of the payment currency (EquivalenciaDR); 1 when both are the same
    /// </summary>
    public decimal? Equivalence { get; set; }

    /// <summary>
    /// Number of the instalment, counting from 1 (NumParcialidad)
    /// </summary>
    public int Instalment { get; set; } = 1;

    /// <summary>
    /// Balance of the invoice before this payment (ImpSaldoAnt); the invoice total for the first instalment
    /// </summary>
    public decimal PreviousBalance { get; set; }

    /// <summary>
    /// Amount paid for the invoice by this payment (ImpPagado)
    /// </summary>
    public decimal PaidAmount { get; set; }

    /// <summary>
    /// Balance left after this payment (ImpSaldoInsoluto)
    /// </summary>
    public decimal RemainingBalance => PreviousBalance - PaidAmount;

    /// <summary>
    /// The taxes of the invoice in proportion to the amount paid; empty if the invoice is not subject to tax (ObjetoImpDR 01)
    /// </summary>
    public List<PaidDocumentTax> Taxes { get; set; } = [];


    /// <summary>
    /// Creates the paid document of a CFDI invoice, with its taxes in proportion of the paid amount to the invoice total
    /// </summary>
    /// <param name="invoice">The paid invoice, as written to CFDI</param>
    /// <param name="id">The folio fiscal (UUID) of the stamped invoice</param>
    /// <param name="paidAmount">The amount paid, in the invoice currency</param>
    /// <param name="previousBalance">The balance before the payment; the invoice total if empty</param>
    /// <param name="instalment">The number of the instalment</param>
    public static PaidDocument FromInvoice(InvoiceDescriptor invoice, string id, decimal paidAmount, decimal? previousBalance = null, int instalment = 1)
    {
        var concepts = InvoiceDescriptorCfdiWriter.Concepts(invoice);
        var taxes = concepts.SelectMany(c => c.Taxes).ToList();
        var total = concepts.Sum(c => c.Amount - c.Discount) + taxes.Sum(t => (t.Withheld ? -1m : 1m) * (t.Amount ?? 0m));
        var share = total == 0m ? 0m : paidAmount / total;
        var document = new PaidDocument
        {
            ID = id,
            InvoiceNo = invoice.InvoiceNo,
            Currency = invoice.Currency,
            Instalment = instalment,
            PreviousBalance = previousBalance ?? total,
            PaidAmount = paidAmount
        };
        foreach (var group in taxes.GroupBy(t => (t.Tax, t.Factor, t.Rate, t.Withheld)))
        {
            document.Taxes.Add(new PaidDocumentTax
            {
                TypeCode = group.Key.Tax switch { "001" => TaxTypes.IND, "002" => TaxTypes.VAT, _ => TaxTypes.EXC },
                CategoryCode = group.Key.Factor == "Exento" ? TaxCategoryCodes.E : ((group.Key.Rate ?? 0m) == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S),
                Percent = group.Key.Factor == "Tasa" ? group.Key.Rate * 100m : null,
                PerUnitAmount = group.Key.Factor == "Cuota" ? group.Key.Rate : null,
                BasisAmount = Math.Round(group.Sum(t => t.Base) * share, 6, MidpointRounding.AwayFromZero),
                TaxAmount = group.Key.Factor == "Exento" ? null : Math.Round(group.Sum(t => t.Amount ?? 0m) * share, 6, MidpointRounding.AwayFromZero),
                Withheld = group.Key.Withheld
            });
        }
        return document;
    } // !FromInvoice()
} // !PaidDocument
