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
/// A payment received for one or more invoices issued before, as reported in a payment receipt.
///
/// Written only to CFDI (Mexico): an InvoiceDescriptor with received payments and without lines is written as a
/// CFDI of type P with the payment supplement (Complemento para recepción de pagos 2.0), as required for invoices
/// paid in instalments or after their issue (MetodoPago PPD).
/// </summary>
public class ReceivedPayment
{
    /// <summary>
    /// Date and time of the payment (FechaPago)
    /// </summary>
    public DateTime Date { get; set; }

    /// <summary>
    /// Means of payment, mapped to the SAT payment form as for invoices (cash 01, cheque 02, card 04 or 28, otherwise transfer 03)
    /// </summary>
    public PaymentMeansTypeCodes? TypeCode { get; set; } = PaymentMeansTypeCodes.CreditTransferNonSEPA;

    /// <summary>
    /// Currency of the payment
    /// </summary>
    public CurrencyCodes Currency { get; set; } = CurrencyCodes.MXN;

    /// <summary>
    /// Exchange rate of the payment currency to MXN (TipoCambioP); required for a currency other than MXN
    /// </summary>
    public decimal? ExchangeRate { get; set; }

    /// <summary>
    /// Amount paid in the payment currency (Monto). If empty, the sum of the amounts paid for the documents is written.
    /// </summary>
    public decimal? Amount { get; set; }

    /// <summary>
    /// Reference of the payment, e.g. the bank transaction number (NumOperacion)
    /// </summary>
    public string OperationNo { get; set; }

    /// <summary>
    /// Tax ID (RFC) of the bank of the payer's account (RfcEmisorCtaOrd), or XEXX010101000 for a foreign bank
    /// </summary>
    public string PayerBankTaxId { get; set; }

    /// <summary>
    /// Name of a foreign bank of the payer (NomBancoOrdExt)
    /// </summary>
    public string PayerBankName { get; set; }

    /// <summary>
    /// Account of the payer (CtaOrdenante)
    /// </summary>
    public string PayerAccount { get; set; }

    /// <summary>
    /// Tax ID (RFC) of the bank of the payee's account (RfcEmisorCtaBen)
    /// </summary>
    public string PayeeBankTaxId { get; set; }

    /// <summary>
    /// Account of the payee (CtaBeneficiario)
    /// </summary>
    public string PayeeAccount { get; set; }

    /// <summary>
    /// The invoices this payment settles, completely or in part
    /// </summary>
    public List<PaidDocument> Documents { get; set; } = [];
} // !ReceivedPayment
