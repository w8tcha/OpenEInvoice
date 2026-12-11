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
/// The invoicing software registered with the tax administration, e.g. at DIAN in Colombia (sts:SoftwareProvider).
/// Written only to the national formats that require it.
/// </summary>
public class IssuingSoftware
{
    /// <summary>
    /// Identifier of the software assigned by the tax administration
    /// </summary>
    public string ID { get; set; }

    /// <summary>
    /// Tax number of the software provider (for own software the seller's). Hacienda Costa Rica: ProveedorSistemas.
    /// </summary>
    public string ProviderID { get; set; }

    /// <summary>
    /// PIN of the software. It is part of the security code and document key calculations and is not written itself.
    /// </summary>
    public string Pin { get; set; }
} // !IssuingSoftware
