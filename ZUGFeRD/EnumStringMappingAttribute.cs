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
using System.Text;

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// Maps an enum field to its string representation in the invoice XML
    /// </summary>
    /// <remarks>
    /// Initializes the mapping
    /// </remarks>
    /// <param name="value">String representation used when writing</param>
    /// <param name="legacyValues">Additional string representations accepted when reading</param>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public class EnumStringValueAttribute(string value, params string[] legacyValues) : Attribute
    {
        /// <summary>
        /// String representation used when writing the enum value
        /// </summary>
        public string Value { get; } = value;
        /// <summary>
        /// Additional string representations that are accepted when reading the enum value
        /// </summary>
        public string[] LegacyValues { get; } = legacyValues ?? [];
    }
}
