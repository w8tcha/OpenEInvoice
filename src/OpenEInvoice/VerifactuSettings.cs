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

/// <summary>
/// The invoicing system and the hash chain of a Spanish VERI*FACTU billing record, see <see cref="ZUGFeRDFormats.Verifactu"/>
/// </summary>
public sealed class VerifactuSettings
{
    /// <summary>
    /// Name of the producer of the invoicing system (NombreRazon)
    /// </summary>
    public string ProducerName { get; set; }

    /// <summary>
    /// Spanish NIF of the producer of the invoicing system
    /// </summary>
    public string ProducerTaxId { get; set; }

    /// <summary>
    /// Name of the invoicing system, up to 30 characters (NombreSistemaInformatico)
    /// </summary>
    public string SystemName { get; set; }

    /// <summary>
    /// Identifier of the invoicing system given by its producer, up to two characters (IdSistemaInformatico)
    /// </summary>
    public string SystemId { get; set; }

    /// <summary>
    /// Version of the invoicing system, up to 50 characters
    /// </summary>
    public string SystemVersion { get; set; }

    /// <summary>
    /// Number of the installation of the invoicing system, up to 100 characters (NumeroInstalacion)
    /// </summary>
    public string InstallationNumber { get; set; }

    /// <summary>
    /// The system can only be used in VERI*FACTU mode, sending every record to the tax agency (TipoUsoPosibleSoloVerifactu)
    /// </summary>
    public bool OnlyVerifactu { get; set; } = true;

    /// <summary>
    /// The system can be used for several taxpayers (TipoUsoPosibleMultiOT)
    /// </summary>
    public bool MultipleTaxpayersPossible { get; set; }

    /// <summary>
    /// The system is used for several taxpayers in this installation (IndicadorMultiplesOT)
    /// </summary>
    public bool MultipleTaxpayersInUse { get; set; }

    /// <summary>
    /// The previous billing record of the chain, null for the first record of the system
    /// </summary>
    public VerifactuRecordReference PreviousRecord { get; set; }

    /// <summary>
    /// Time the record is generated, with its time zone; the current time when null
    /// </summary>
    public DateTimeOffset? GeneratedAt { get; set; }

    /// <summary>
    /// The record written last with these settings, to be used as <see cref="PreviousRecord"/> of the next record
    /// </summary>
    public VerifactuRecordReference LastRecord { get; internal set; }
} // !VerifactuSettings


/// <summary>
/// A billing record of the VERI*FACTU hash chain
/// </summary>
public sealed class VerifactuRecordReference
{
    /// <summary>
    /// NIF of the issuer of the invoice (IDEmisorFactura)
    /// </summary>
    public string IssuerTaxId { get; set; }

    /// <summary>
    /// Number and series of the invoice (NumSerieFactura)
    /// </summary>
    public string InvoiceNo { get; set; }

    /// <summary>
    /// Issue date of the invoice
    /// </summary>
    public DateTime InvoiceDate { get; set; }

    /// <summary>
    /// Fingerprint (Huella) of the record: 64 hexadecimal characters
    /// </summary>
    public string Hash { get; set; }
} // !VerifactuRecordReference
