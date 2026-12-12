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
/// Zusätzliche Produkteigenschaft
/// </summary>
public class ApplicableProductCharacteristic
{
    /// <summary>
    /// Item attribute code, e.g. COLOR_TEXT or MATERIAL.
    /// Without TypeCodeListID the code is taken from UNTDID 6313 or the FACTUR-X list (BR-FXEXT-27).
    ///
    /// BT-X-11 (Extended profile only)
    /// </summary>
    public string TypeCode { get; set; }

    /// <summary>
    /// Code list of the item attribute code: 6313, 6063, 7143, 7405 or FACTUR-X (BR-FXEXT-27).
    ///
    /// BT-X-11-1 (Factur-X 1.10 / ZUGFeRD 2.6, Extended profile only)
    /// </summary>
    public string TypeCodeListID { get; set; }

    /// <summary>
    /// Beschriebene Produkteigenschaft
    /// </summary>
    public string Description { get; set; }
    /// <summary>
    /// Wert der Eigenschaft
    ///
    /// Either Value or ValueMeasure may be given, not both (BR-FXEXT-BR-54-2).
    /// </summary>
    public string Value { get; set; }

    /// <summary>
    /// Numeric value of the attribute with a unit of measure, e.g. 2.5 kilogram.
    /// Either Value or ValueMeasure may be given, not both (BR-FXEXT-BR-54-2).
    ///
    /// BT-X-12 (Extended profile only)
    /// </summary>
    public decimal? ValueMeasure { get; set; }

    /// <summary>
    /// Unit of measure of ValueMeasure, required when ValueMeasure is given
    ///
    /// BT-X-12-0
    /// </summary>
    public QuantityCodes? ValueMeasureUnitCode { get; set; }
}
