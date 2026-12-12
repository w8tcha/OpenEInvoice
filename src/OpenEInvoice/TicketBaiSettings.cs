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
/// The invoicing software and the chain of a TicketBAI invoice of the Basque provinces, see <see cref="ZUGFeRDFormats.TicketBai"/>
/// </summary>
public sealed class TicketBaiSettings
{
    /// <summary>
    /// TicketBAI licence of the software, up to 20 characters (LicenciaTBAI)
    /// </summary>
    public string License { get; set; }

    /// <summary>
    /// Spanish NIF of the developer of the software (EntidadDesarrolladora)
    /// </summary>
    public string DeveloperTaxId { get; set; }

    /// <summary>
    /// Name of the software, up to 120 characters
    /// </summary>
    public string SoftwareName { get; set; }

    /// <summary>
    /// Version of the software, up to 20 characters
    /// </summary>
    public string SoftwareVersion { get; set; }

    /// <summary>
    /// Serial number of the device that issues the invoice, up to 30 characters; optional
    /// </summary>
    public string DeviceSerialNumber { get; set; }

    /// <summary>
    /// The invoice issued before by the same issuer and device, null for the first invoice
    /// </summary>
    public TicketBaiInvoiceReference PreviousInvoice { get; set; }
} // !TicketBaiSettings


/// <summary>
/// The previous invoice of the TicketBAI chain
/// </summary>
public sealed class TicketBaiInvoiceReference
{
    /// <summary>
    /// Number of the invoice, with its series as series/number
    /// </summary>
    public string InvoiceNo { get; set; }

    /// <summary>
    /// Issue date of the invoice
    /// </summary>
    public DateTime InvoiceDate { get; set; }

    /// <summary>
    /// The signature value of the signed invoice; its first 100 characters are written
    /// </summary>
    public string SignatureValue { get; set; }
} // !TicketBaiInvoiceReference
