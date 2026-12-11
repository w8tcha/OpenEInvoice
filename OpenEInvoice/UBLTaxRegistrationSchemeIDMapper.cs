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

namespace OpenEInvoice;

internal static class UBLTaxRegistrationSchemeIDMapper
{
    internal static TaxRegistrationSchemeID Map(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        // GST is the VAT of Australia, New Zealand and Singapore (Peppol PINT), its identifier takes the place of the VAT identifier
        if (trimmed.Equals("VAT", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("VA", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("GST", StringComparison.OrdinalIgnoreCase))
        {
            return TaxRegistrationSchemeID.VA;
        }
        else if (trimmed.Length > 0)
        {
            // In UBL the VAT identifier (BT-31/BT-48/BT-63) is the one with tax scheme "VAT", any other tax scheme
            // (e.g. "ID", "FC", "TAX", "AAA") marks the local tax registration identifier (BT-32)
            return TaxRegistrationSchemeID.FC;
        }
        else
        {
            return TaxRegistrationSchemeID.Unknown;
        }
    } // !Map()


    internal static string Map(TaxRegistrationSchemeID type)
    {
        if (type == TaxRegistrationSchemeID.VA)
        {
            return "VAT";
        }
        else if (type == TaxRegistrationSchemeID.FC)
        {
            return "ID";
        }
        else
        {
            // Unknown has no code representation, the caller omits the tax scheme ID
            return null;
        }
    } // !Map()
}
