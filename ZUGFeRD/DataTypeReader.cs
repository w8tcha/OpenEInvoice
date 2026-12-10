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
using System.Xml;

namespace s2industries.ZUGFeRD;

/// <summary>
/// Common reader for both qdt and udt data types
/// </summary>
internal static class DataTypeReader
{
    internal static DateTime? ReadFormattedIssueDateTime(XmlNode node, string xpath, XmlNamespaceManager nsmgr, DateTime? defaultValue = null)
    {
        try
        {
            var selectedNode = node.SelectSingleNode(xpath, nsmgr);
            return selectedNode == null ? defaultValue : XmlUtils.NodeAsDateTime(selectedNode, "./*[local-name()='DateTimeString']", nsmgr, defaultValue);
        }
        catch
        {
            // ignored: unparsable values fall back to the default value
        }

        return defaultValue;
    } // !ReadFormattedIssueDateTime()
}
