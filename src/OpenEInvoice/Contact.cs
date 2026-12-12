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
/// Detail information of a contact person of e.g. a party
/// </summary>
public class Contact
{
    /// <summary>
    /// Contact Name
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Contact organizational unit (with a party).
    /// In CII it is written as DepartmentName; outside the EXTENDED profile only if <see cref="Name"/> is empty,
    /// because both are the contact point (BT-41 / BT-56), which EN 16931 allows only once (CII-SR-465 / CII-SR-466).
    /// UBL has no element for it.
    /// </summary>
    public string OrgUnit { get; set; }

    /// <summary>
    /// Contact email address
    /// </summary>
    public string EmailAddress { get; set; }

    /// <summary>
    /// Contact phone number
    /// </summary>
    public string PhoneNo { get; set; }


    /// <summary>
    /// Contact fax number
    /// </summary>
    public string FaxNo { get; set; }
}
