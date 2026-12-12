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
using System.Globalization;

namespace OpenEInvoice.Pdf;

/// <summary>
/// Options for rendering an invoice as PDF with <see cref="InvoicePdfRenderer"/>
/// </summary>
public sealed class InvoiceRenderOptions
{
    /// <summary>
    /// The culture for texts, numbers and dates. Cultures with the language German (de) get German texts, all others
    /// English texts; numbers and dates always follow the culture. Default: de-DE.
    /// </summary>
    public CultureInfo Culture { get; set; } = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>
    /// A logo shown top right on the first page, as JPEG or PNG file content; null for none.
    /// It is scaled to fit 60 x 22 mm without distortion.
    /// </summary>
    public byte[] Logo { get; set; }
}
