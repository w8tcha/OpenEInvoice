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

using System.Collections.Generic;

namespace OpenEInvoice;

/// <summary>
/// Options controlling how an invoice is written
/// </summary>
public sealed class InvoiceFormatOptions
{
    /// <summary>
    /// Comments that are written at the beginning of the XML document
    /// </summary>
    public List<string> XmlHeaderComments { get; set; } = [];
    /// <summary>
    /// Write descriptive XML comments into the invoice
    /// </summary>
    public bool IncludeXmlComments { get; internal set; } = false;
    /// <summary>
    /// Remove characters that are not allowed in XML before writing
    /// </summary>
    public bool AutomaticallyCleanInvalidCharacters { get; internal set; } = false;
    /// <summary>
    /// The invoicing system and the hash chain for <see cref="ZUGFeRDFormats.Verifactu"/>
    /// </summary>
    public VerifactuSettings Verifactu { get; set; }
    /// <summary>
    /// The invoicing software and the chain for <see cref="ZUGFeRDFormats.TicketBai"/>
    /// </summary>
    public TicketBaiSettings TicketBai { get; set; }
    /// <summary>
    /// The CUFD, the point of sale and the legend for <see cref="ZUGFeRDFormats.Siat"/>
    /// </summary>
    public SiatSettings Siat { get; set; }
    /// <summary>
    /// The interchange envelope for <see cref="ZUGFeRDFormats.Edifact"/>
    /// </summary>
    public EdifactSettings Edifact { get; set; }
    /// <summary>
    /// The envelope (From, To, Sender, payload ID) for <see cref="ZUGFeRDFormats.Cxml"/>
    /// </summary>
    public CxmlSettings Cxml { get; set; }
    /// <summary>
    /// The sandbox scenario for <see cref="ZUGFeRDFormats.FbrDi"/>
    /// </summary>
    public FbrDiSettings FbrDi { get; set; }
    /// <summary>
    /// The environment, establishment and point of sale for <see cref="ZUGFeRDFormats.DteSv"/>
    /// </summary>
    public DteSvSettings DteSv { get; set; }
    /// <summary>
    /// The tax office and signer for <see cref="ZUGFeRDFormats.PnUa"/>
    /// </summary>
    public PnUaSettings PnUa { get; set; }
    /// <summary>
    /// The business process for <see cref="ZUGFeRDFormats.Dbna"/>
    /// </summary>
    public DbnaSettings Dbna { get; set; }
    /// <summary>
    /// The signer and exchange ids for <see cref="ZUGFeRDFormats.UpdRu"/>
    /// </summary>
    public UpdRuSettings UpdRu { get; set; }


    internal InvoiceFormatOptions Clone()
    {
        return new InvoiceFormatOptions
        {
            XmlHeaderComments = [.. XmlHeaderComments],
            IncludeXmlComments = IncludeXmlComments,
            AutomaticallyCleanInvalidCharacters = AutomaticallyCleanInvalidCharacters,
            Verifactu = Verifactu,
            TicketBai = TicketBai,
            Siat = Siat,
            Edifact = Edifact,
            Cxml = Cxml,
            FbrDi = FbrDi,
            DteSv = DteSv,
            PnUa = PnUa,
            Dbna = Dbna,
            UpdRu = UpdRu
        };
    } // !Clone()
}
