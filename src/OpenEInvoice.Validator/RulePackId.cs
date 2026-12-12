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

namespace OpenEInvoice.Validator;

/// <summary>
/// Identifies a set of official validation artefacts (XML schemas and compiled Schematron rules)
/// </summary>
public enum RulePackId
{
    /// <summary>
    /// The XRechnung validator configuration of KoSIT. Contains the UBL 2.1 and CII D16B schemas,
    /// the EN 16931 rules of CEN and the XRechnung rules. Also used for invoices that only claim EN 16931.
    /// </summary>
    XRechnung,

    /// <summary>
    /// The Peppol BIS Billing 3.0 validator configuration of KoSIT (UBL only)
    /// </summary>
    PeppolBis,

    /// <summary>
    /// The schemas and Schematron of Factur-X / ZUGFeRD for the profiles MINIMUM to EXTENDED (CII only).
    /// Cannot be downloaded automatically, see <see cref="RulePackStore.Import(RulePackId, string)"/>.
    /// </summary>
    FacturX
}
