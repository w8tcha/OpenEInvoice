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
/// Checks that an invoice does not carry codes that have no representation in the output,
/// i.e. the <c>Unknown</c> members that the readers set for unknown or missing codes.
/// </summary>
internal static class UnknownCodeValidator
{
    /// <summary>
    /// Returns false (or throws an <see cref="UnsupportedException"/> if <paramref name="throwExceptions"/> is set)
    /// if the invoice type or one of the currencies is <c>Unknown</c>.
    /// </summary>
    internal static bool Validate(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        if (descriptor.Type == InvoiceType.Unknown)
        {
            error = "Invoice type (BT-3) is unknown, please set a valid invoice type before saving.";
        }
        else if (descriptor.Currency == CurrencyCodes.Unknown)
        {
            error = "Invoice currency (BT-5) is unknown, please set a valid currency before saving.";
        }
        else if (descriptor.TaxCurrency == CurrencyCodes.Unknown)
        {
            error = "Tax currency (BT-6) is unknown, please set a valid currency or none before saving.";
        }
        else if (descriptor.TaxApplicableTradeCurrencyExchange != null
            && (descriptor.TaxApplicableTradeCurrencyExchange.SourceCurrency == CurrencyCodes.Unknown
                || descriptor.TaxApplicableTradeCurrencyExchange.TargetCurrency == CurrencyCodes.Unknown))
        {
            error = "Currency of the tax currency exchange (BG-X-80) is unknown, please set valid currencies before saving.";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new UnsupportedException(error);
        }
        return false;
    } // !Validate()
}
