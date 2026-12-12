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
/// The envelope (Header) of a cXML InvoiceDetailRequest, see <see cref="ZUGFeRDFormats.Cxml"/>. Without settings, From and To are the
/// GLN of seller and buyer (domain GLN), else their VAT identifiers (domain VATID); the payload ID and the time stamp are generated.
/// </summary>
public sealed class CxmlSettings
{
    /// <summary>
    /// Identity of the sender organization (From), e.g. the Ariba Network ID of the supplier
    /// </summary>
    public string FromIdentity { get; set; }

    /// <summary>
    /// Credential domain of <see cref="FromIdentity"/>, default NetworkId
    /// </summary>
    public string FromDomain { get; set; } = "NetworkId";

    /// <summary>
    /// Identity of the receiving organization (To), e.g. the Ariba Network ID of the buyer
    /// </summary>
    public string ToIdentity { get; set; }

    /// <summary>
    /// Credential domain of <see cref="ToIdentity"/>, default NetworkId
    /// </summary>
    public string ToDomain { get; set; } = "NetworkId";

    /// <summary>
    /// Identity of the system that sends the document (Sender); default the From identity
    /// </summary>
    public string SenderIdentity { get; set; }

    /// <summary>
    /// Credential domain of <see cref="SenderIdentity"/>; default the From domain
    /// </summary>
    public string SenderDomain { get; set; }

    /// <summary>
    /// The shared secret that authenticates the sender, if the receiver requires one
    /// </summary>
    public string SharedSecret { get; set; }

    /// <summary>
    /// The user agent of the sending application
    /// </summary>
    public string UserAgent { get; set; } = "OpenEInvoice";

    /// <summary>
    /// The unique payload ID of the document; default generated from time, invoice number and a random number
    /// </summary>
    public string PayloadId { get; set; }

    /// <summary>
    /// The time stamp of the document; default now
    /// </summary>
    public DateTimeOffset? Timestamp { get; set; }

    /// <summary>
    /// Sends the request in deployment mode test
    /// </summary>
    public bool Test { get; set; }

    /// <summary>
    /// The language of names and descriptions (xml:lang), default en-US
    /// </summary>
    public string Language { get; set; } = "en-US";
} // !CxmlSettings
