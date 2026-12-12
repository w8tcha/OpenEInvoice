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
/// Settings of a Russian universal transfer document, see <see cref="ZUGFeRDFormats.UpdRu"/>
/// </summary>
public sealed class UpdRuSettings
{
    /// <summary>
    /// The participant id of the sender at the operator of electronic document exchange (EDO), part of the file id; if empty, the INN and KPP of the seller
    /// </summary>
    public string SenderId { get; set; }

    /// <summary>
    /// The participant id of the recipient at the operator of electronic document exchange (EDO), part of the file id; if empty, the INN and KPP of the buyer
    /// </summary>
    public string RecipientId { get; set; }

    /// <summary>
    /// The full name of the signer (Подписант), surname first: "Иванов Иван Иванович"; if empty, the name of the seller contact
    /// </summary>
    public string SignerName { get; set; }

    /// <summary>
    /// The position of the signer (Должн), e.g. "Генеральный директор"
    /// </summary>
    public string SignerPosition { get; set; }

    /// <summary>
    /// How the authority of the signer is confirmed (СпосПодтПолном): 1 by the qualified electronic signature, 2 to 6 by a power of attorney or other document
    /// </summary>
    public string AuthorityMethod { get; set; } = "1";

    /// <summary>
    /// The content of the operation (СодОпер)
    /// </summary>
    public string OperationContent { get; set; } = "Товары переданы, работы выполнены, услуги оказаны";

    /// <summary>
    /// The program that wrote the file (ВерсПрог)
    /// </summary>
    public string Software { get; set; } = "OpenEInvoice";
} // !UpdRuSettings
