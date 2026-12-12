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
/// Settings of an El Salvador DTE, see <see cref="ZUGFeRDFormats.DteSv"/>
/// </summary>
public sealed class DteSvSettings
{
    /// <summary>
    /// The environment (ambiente): 00 test, 01 production
    /// </summary>
    public string Environment { get; set; } = "00";

    /// <summary>
    /// The establishment of the control number: type M (casa matriz), B (bodega), S (sucursal) or P (patio) and three digits, e.g. M001
    /// </summary>
    public string Establishment { get; set; } = "M001";

    /// <summary>
    /// The point of sale of the control number: P and three digits, e.g. P001
    /// </summary>
    public string PointOfSale { get; set; } = "P001";

    /// <summary>
    /// The code of the establishment assigned by the taxpayer (codEstable, four characters), written to facturas and comprobantes de crédito fiscal
    /// </summary>
    public string EstablishmentCode { get; set; }

    /// <summary>
    /// The code of the point of sale assigned by the taxpayer (codPuntoVenta), written to facturas and comprobantes de crédito fiscal
    /// </summary>
    public string PointOfSaleCode { get; set; }
} // !DteSvSettings
