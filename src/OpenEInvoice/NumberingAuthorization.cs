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
/// Authorization of an invoice number range by the tax administration, e.g. the DIAN numbering resolution in Colombia
/// (sts:InvoiceControl) or the CAE of the DGI in Uruguay (CAEData). Written only to the national formats that require it.
/// </summary>
public class NumberingAuthorization
{
    /// <summary>
    /// Number of the authorization, e.g. the DIAN resolution number
    /// </summary>
    public string ID { get; set; }

    /// <summary>
    /// First day of validity
    /// </summary>
    public DateTime? StartDate { get; set; }

    /// <summary>
    /// Last day of validity
    /// </summary>
    public DateTime? EndDate { get; set; }

    /// <summary>
    /// Prefix of the authorized invoice numbers, e.g. SETP
    /// </summary>
    public string Prefix { get; set; }

    /// <summary>
    /// First authorized number (without prefix)
    /// </summary>
    public long? From { get; set; }

    /// <summary>
    /// Last authorized number (without prefix)
    /// </summary>
    public long? To { get; set; }

    /// <summary>
    /// Technical key of the number range (DIAN clave técnica). It is part of the document key (CUFE) calculation and is not written itself.
    /// </summary>
    public string TechnicalKey { get; set; }
} // !NumberingAuthorization
