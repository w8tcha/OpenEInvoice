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
/// Code for free text unstructured information about the invoice as a whole
/// </summary>
public enum ContentCodes
{
    /// <summary>
    /// Simple retention of title: the goods remain our property until paid in full
    /// (German standard text: "Die Ware bleibt bis zur vollständigen Bezahlung unser Eigentum.")
    /// </summary>
    EEV,

    /// <summary>
    /// Extended retention of title: the goods remain our property until all receivables are paid in full
    /// (German standard text: "Die Ware bleibt bis zur vollständigen Bezahlung aller Forderungen unser Eigentum.")
    /// </summary>
    WEV,

    /// <summary>
    /// Prolonged retention of title: the goods remain our property until paid in full, also if they are resold or processed
    /// (German standard text: "Die Ware bleibt bis zur vollständigen Bezahlung unser Eigentum. Dies gilt auch im Falle
    /// der Weiterveräußerung oder -verarbeitung der Ware.")
    /// </summary>
    VEV,

    /// <summary>
    /// Price reductions result from discount and bonus agreements
    /// (German standard text: "Es ergeben sich Entgeltminderungen auf Grund von Rabatt- und Bonusvereinbarungen.")
    /// </summary>
    ST1,

    /// <summary>
    /// Price reductions result from our current framework and terms agreements
    /// (German standard text: "Entgeltminderungen ergeben sich aus unseren aktuellen Rahmen- und Konditionsvereinbarungen.")
    /// </summary>
    ST2,

    /// <summary>
    /// Discount or bonus agreements exist
    /// (German standard text: "Es bestehen Rabatt- oder Bonusvereinbarungen.")
    /// </summary>
    ST3        
}
