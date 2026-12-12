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
/// The modality of the Bolivian online invoicing (SIAT)
/// </summary>
public enum SiatModality
{
    /// <summary>
    /// Electronic invoice, signed by the issuer (facturaElectronica)
    /// </summary>
    Electronic = 1,

    /// <summary>
    /// Computerised invoice, without signature (facturaComputarizada)
    /// </summary>
    Computerized = 2
}


/// <summary>
/// The codes of the Bolivian tax service (SIN) for a SIAT invoice, see <see cref="ZUGFeRDFormats.Siat"/>
/// </summary>
public sealed class SiatSettings
{
    /// <summary>
    /// The daily code (CUFD) the SIN service solicitudCufd returned for the branch and point of sale
    /// </summary>
    public string Cufd { get; set; }

    /// <summary>
    /// The control code (codigoControl) returned with the CUFD; appended to the calculated CUF
    /// </summary>
    public string ControlCode { get; set; }

    /// <summary>
    /// The CUF, if calculated outside; else OpenEInvoice calculates it from the CUFD control code
    /// </summary>
    public string Cuf { get; set; }

    /// <summary>
    /// Electronic (signed) or computerised invoice, default computerised
    /// </summary>
    public SiatModality Modality { get; set; } = SiatModality.Computerized;

    /// <summary>
    /// Type of emission: 1 online (default), 2 offline, 3 bulk
    /// </summary>
    public int EmissionType { get; set; } = 1;

    /// <summary>
    /// Branch (codigoSucursal), 0 for the head office
    /// </summary>
    public int Branch { get; set; }

    /// <summary>
    /// Point of sale (codigoPuntoVenta), if registered
    /// </summary>
    public int? PointOfSale { get; set; }

    /// <summary>
    /// The legend of the consumer protection law the SIN assigns (leyenda)
    /// </summary>
    public string Legend { get; set; }

    /// <summary>
    /// The user of the invoicing system who issues the invoice (usuario)
    /// </summary>
    public string User { get; set; }

    /// <summary>
    /// The CAFC of an invoice issued in contingency, if any
    /// </summary>
    public string Cafc { get; set; }

    /// <summary>
    /// The exception code (codigoExcepcion) 1 to invoice a NIT the SIN does not confirm
    /// </summary>
    public int? ExceptionCode { get; set; }
}
