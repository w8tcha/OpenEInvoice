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
using System.Collections.Generic;

namespace OpenEInvoice;

/// <summary>
/// Fluent builder for <see cref="InvoiceFormatOptions"/>
/// </summary>
public sealed class InvoiceOptionsBuilder
{
    private readonly InvoiceFormatOptions _options;

    private InvoiceOptionsBuilder()
    {
        _options = new InvoiceFormatOptions();
    } // !InvoiceOptionsBuilder()


    private InvoiceOptionsBuilder(InvoiceFormatOptions baseOptions)
    {
        _options = baseOptions?.Clone() ?? throw new ArgumentNullException(nameof(baseOptions));
    } // !InvoiceOptionsBuilder()


    /// <summary>
    /// Creates a builder with empty options
    /// </summary>
    public static InvoiceOptionsBuilder Create()
    {
        return new InvoiceOptionsBuilder();
    } // !Create()


    /// <summary>
    /// Creates a builder based on a copy of existing options
    /// </summary>
    /// <param name="options">Options to start from</param>
    public static InvoiceOptionsBuilder From(InvoiceFormatOptions options)
    {
        return new InvoiceOptionsBuilder(options);
    } // !From()


    /// <summary>
    /// Creates a builder with the recommended default options
    /// </summary>
    public static InvoiceOptionsBuilder CreateDefault()
    {
        return Create().UseRecommendedDefaults();
    } // !CreateDefault()


    /// <summary>
    /// Returns the configured options. Each call returns a new copy, so later changes to the builder
    /// do not affect options that were already built.
    /// </summary>
    public InvoiceFormatOptions Build()
    {
        return _options.Clone();
    } // !Build()


    /// <summary>
    /// Enables or disables descriptive XML comments in the invoice
    /// </summary>
    /// <param name="enable">True to write XML comments</param>
    public InvoiceOptionsBuilder EnableXmlComments(bool enable = true)
    {
        _options.IncludeXmlComments = enable;
        return this;
    } // !EnableXmlComments()


    /// <summary>
    /// Adds comments that are written at the beginning of the XML document.
    /// Empty comments are ignored, like in the single comment overload.
    /// </summary>
    /// <param name="comments">Comments to add, null adds nothing</param>
    public InvoiceOptionsBuilder AddHeaderXmlComment(List<string> comments)
    {
        foreach (var comment in comments ?? [])
        {
            AddHeaderXmlComment(comment);
        }
        return this;
    } // !AddHeaderXmlComment()


    /// <summary>
    /// Adds a comment that is written at the beginning of the XML document.
    /// Empty comments are ignored.
    /// </summary>
    /// <param name="comment">Comment to add</param>
    public InvoiceOptionsBuilder AddHeaderXmlComment(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return this;
        }
        _options.XmlHeaderComments.Add(comment);
        return this;
    } // !AddHeaderXmlComment()


    /// <summary>
    /// Applies the recommended default options
    /// </summary>
    public InvoiceOptionsBuilder UseRecommendedDefaults()
    {
        return EnableXmlComments(false);
    } // !UseRecommendedDefaults()


    /// <summary>
    /// Removes characters that are not allowed in XML before writing
    /// </summary>
    public InvoiceOptionsBuilder AutomaticallyCleanInvalidCharacters()
    {
        _options.AutomaticallyCleanInvalidCharacters = true;
        return this;
    } // !AutomaticallyCleanInvalidCharacters()


    /// <summary>
    /// Sets the invoicing system and the hash chain for writing a Spanish VERI*FACTU billing record
    /// </summary>
    /// <param name="settings">The settings, kept as given so that their <see cref="VerifactuSettings.LastRecord"/> is updated</param>
    public InvoiceOptionsBuilder UseVerifactu(VerifactuSettings settings)
    {
        _options.Verifactu = settings;
        return this;
    } // !UseVerifactu()


    /// <summary>
    /// Sets the invoicing software and the chain for writing a TicketBAI invoice of the Basque provinces
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseTicketBai(TicketBaiSettings settings)
    {
        _options.TicketBai = settings;
        return this;
    } // !UseTicketBai()


    /// <summary>
    /// Sets the CUFD, the point of sale and the legend for writing a Bolivian SIAT invoice
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseSiat(SiatSettings settings)
    {
        _options.Siat = settings;
        return this;
    } // !UseSiat()


    /// <summary>
    /// Sets the interchange envelope (sender, recipient, control reference) for writing a UN/EDIFACT INVOIC
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseEdifact(EdifactSettings settings)
    {
        _options.Edifact = settings;
        return this;
    } // !UseEdifact()


    /// <summary>
    /// Sets the envelope (From, To, Sender, payload ID) for writing a cXML InvoiceDetailRequest
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseCxml(CxmlSettings settings)
    {
        _options.Cxml = settings;
        return this;
    } // !UseCxml()


    /// <summary>
    /// Sets the sandbox scenario for writing a Pakistani FBR Digital Invoicing document
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseFbrDi(FbrDiSettings settings)
    {
        _options.FbrDi = settings;
        return this;
    } // !UseFbrDi()


    /// <summary>
    /// Sets the environment, establishment and point of sale for writing an El Salvador DTE
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseDteSv(DteSvSettings settings)
    {
        _options.DteSv = settings;
        return this;
    } // !UseDteSv()


    /// <summary>
    /// Sets the tax office and signer for writing a Ukrainian tax invoice
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UsePnUa(PnUaSettings settings)
    {
        _options.PnUa = settings;
        return this;
    } // !UsePnUa()


    /// <summary>
    /// Sets the business process for writing a DBNAlliance invoice or credit note
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseDbna(DbnaSettings settings)
    {
        _options.Dbna = settings;
        return this;
    } // !UseDbna()


    /// <summary>
    /// Sets the signer and exchange ids for writing a Russian universal transfer document
    /// </summary>
    /// <param name="settings">The settings</param>
    public InvoiceOptionsBuilder UseUpdRu(UpdRuSettings settings)
    {
        _options.UpdRu = settings;
        return this;
    } // !UseUpdRu()
}
