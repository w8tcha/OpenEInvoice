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
/// The interchange envelope (UNB) of a UN/EDIFACT INVOIC, see <see cref="ZUGFeRDFormats.Edifact"/>. Everything is optional: without
/// settings, sender and recipient are the GLN of seller and buyer, else their VAT identifiers.
/// </summary>
public sealed class EdifactSettings
{
    /// <summary>
    /// Identification of the sender in the interchange (UNB 0004)
    /// </summary>
    public string SenderId { get; set; }

    /// <summary>
    /// Code qualifier of the sender identification (UNB 0007), e.g. 14 for a GLN or ZZZ for a mutually defined one
    /// </summary>
    public string SenderQualifier { get; set; }

    /// <summary>
    /// Identification of the recipient in the interchange (UNB 0010)
    /// </summary>
    public string RecipientId { get; set; }

    /// <summary>
    /// Code qualifier of the recipient identification (UNB 0007)
    /// </summary>
    public string RecipientQualifier { get; set; }

    /// <summary>
    /// Interchange control reference (UNB 0020), up to 14 characters; default the invoice number
    /// </summary>
    public string ControlReference { get; set; }

    /// <summary>
    /// Date and time of preparation of the interchange (UNB); default the time of writing
    /// </summary>
    public DateTime? PreparationTime { get; set; }

    /// <summary>
    /// Marks the interchange as test (UNB 0035 = 1)
    /// </summary>
    public bool Test { get; set; }
}
