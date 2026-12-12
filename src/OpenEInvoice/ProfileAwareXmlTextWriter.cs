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
using System.Linq;
using System.Text;
using System.Xml;

namespace OpenEInvoice;

internal class StackInfo
{
    public Profile Profile;
    public bool IsVisible;
    public string Prefix;
    public string LocalName;
    public bool IsWritten;
    public bool ForceWrite;
}

/// <summary>
/// Profile-aware XML writer that wraps an <see cref="XmlWriter"/> and adds two
/// central behaviours:
///
/// <para><strong>1. Profile filtering:</strong><br/>
/// Every XML element and attribute can be associated with a <see cref="Profile"/>.
/// Elements whose profile does not match the writer's <c>CurrentProfile</c> are
/// silently suppressed – including all child elements. This allows a single
/// code path to produce XML for different ZUGFeRD/XRechnung profiles.</para>
///
/// <para><strong>2. Suppression of empty elements (deferred writing):</strong><br/>
/// Start elements are <em>not</em> written to the underlying
/// <see cref="XmlWriter"/> immediately. Instead,
/// <see cref="WriteStartElement"/> merely stores the element information (prefix, local name,
/// profile, visibility) on an internal stack.
/// The actual start tag is only written to the output once
/// concrete content is written inside the element – i.e. when one of the
/// following methods is called:
/// <list type="bullet">
///   <item><see cref="WriteElementString(string, string, string, string, Profile)"/></item>
///   <item><see cref="WriteAttributeString(string, string, string, Profile)"/></item>
///   <item><see cref="WriteValue"/></item>
///   <item><see cref="WriteComment"/></item>
///   <item><see cref="WriteRawString"/></item>
///   <item><see cref="WriteRawIndention"/></item>
/// </list>
/// If <see cref="WriteEndElement"/> is reached without any content having been written,
/// neither the start tag nor the end tag is emitted – the empty element is thus
/// removed from the output entirely.</para>
///
/// <para><strong>Internal operation:</strong><br/>
/// <see cref="StackInfo.IsWritten"/> tracks whether a start tag has already been written
/// ("flushed"). Before any content is written, the private
/// method <c>_FlushPendingStartElements()</c> walks the stack from the root to the
/// current element and writes all pending (visible, not yet
/// written) start tags in document order. This ensures
/// that parent elements are opened before their child elements.</para>
///
/// <para><strong>Examples:</strong></para>
///
/// <para><em>Example 1 – Empty element is suppressed:</em></para>
/// <code>
/// writer.WriteStartElement("ram", "PartyName");
/// // no content written
/// writer.WriteEndElement();
/// // Result: nothing is written to the output
/// </code>
///
/// <para><em>Example 2 – Element with content is written normally:</em></para>
/// <code>
/// writer.WriteStartElement("ram", "PartyName");
///   writer.WriteElementString("ram", "Name", "Lieferant GmbH");
/// writer.WriteEndElement();
/// // Result: &lt;ram:PartyName&gt;&lt;ram:Name&gt;Lieferant GmbH&lt;/ram:Name&gt;&lt;/ram:PartyName&gt;
/// </code>
///
/// <para><em>Example 3 – Nested empty elements are all suppressed:</em></para>
/// <code>
/// writer.WriteStartElement("ram", "SellerTradeParty");
///   writer.WriteStartElement("ram", "PostalTradeAddress");
///     // no content
///   writer.WriteEndElement();
/// writer.WriteEndElement();
/// // Result: nothing is written – both elements are suppressed,
/// //         since neither of them has content
/// </code>
///
/// <para><em>Example 4 – Nested elements where only the inner one has content:</em></para>
/// <code>
/// writer.WriteStartElement("ram", "SellerTradeParty");
///   writer.WriteStartElement("ram", "PostalTradeAddress");
///     writer.WriteElementString("ram", "CityName", "Berlin");
///   writer.WriteEndElement();
/// writer.WriteEndElement();
/// // Result: both elements are written because the inner element has content.
/// //         This triggers flushing of all ancestor start tags:
/// // &lt;ram:SellerTradeParty&gt;
/// //   &lt;ram:PostalTradeAddress&gt;
/// //     &lt;ram:CityName&gt;Berlin&lt;/ram:CityName&gt;
/// //   &lt;/ram:PostalTradeAddress&gt;
/// // &lt;/ram:SellerTradeParty&gt;
/// </code>
///
/// <para><em>Example 5 – Element with only an attribute is written (attributes count as content):</em></para>
/// <code>
/// writer.WriteStartElement("ram", "ID");
///   writer.WriteAttributeString("schemeID", "0088");
/// writer.WriteEndElement();
/// // Result:&lt;ram:ID schemeID="0088" /&gt;
/// </code>
/// </summary>
internal class ProfileAwareXmlTextWriter
{
    private readonly XmlWriter TextWriter;
    private readonly Stack<StackInfo> XmlStack = new();
    private readonly Profile CurrentProfile;
    private Dictionary<string, string> Namespaces = [];
    private readonly bool _AutomaticallyCleanInvalidXmlCharacters = false;

    /// <summary>
    /// In case we are writing raw values, the automatic indention of end elements might get broken.
    /// In order to heal that, we need to manually add indention.
    /// </summary>
    private bool _NeedToIndentEndElement = false;

    public ProfileAwareXmlTextWriter(string filename, Encoding encoding, Profile profile, bool automaticallyCleanInvalicXmlCharacters = false)
    {
        TextWriter = XmlWriter.Create(filename, new XmlWriterSettings()
        {
            Encoding = encoding,
            Indent = true
        });

        CurrentProfile = profile;
        _AutomaticallyCleanInvalidXmlCharacters = automaticallyCleanInvalicXmlCharacters;
    } // !ProfileAwareXmlTextWriter()

    public ProfileAwareXmlTextWriter(System.IO.Stream w, Profile profile, bool automaticallyCleanInvalicXmlCharacters = false)
    {
        TextWriter = XmlWriter.Create(w, new XmlWriterSettings()
        {
            Encoding = new UTF8Encoding(false, true),
            Indent = true
        });
        CurrentProfile = profile;
        _AutomaticallyCleanInvalidXmlCharacters = automaticallyCleanInvalicXmlCharacters;
    } // !ProfileAwareXmlTextWriter()

    public void Close()
    {
        TextWriter?.Close();
    } // !Close()

    public void Flush()
    {
        TextWriter?.Flush();
    } // !Flush()

    /// <summary>
    /// Opens an element. The start tag is written lazily once content is written.
    /// If <paramref name="forceWrite"/> is set, the element is written even if it stays empty
    /// (as long as it is visible for the current profile), e.g. for schema-mandatory containers.
    /// </summary>
    public void WriteStartElement(string prefix, string localName, Profile profile = Profile.Unknown, bool forceWrite = false)
    {
        var safeProfile = profile;
        if (profile == Profile.Unknown)
        {
            safeProfile = CurrentProfile;
        }

        if (!_IsNodeVisible() || !_DoesProfileFitToCurrentProfile(safeProfile))
        {
            XmlStack.Push(new StackInfo() { Profile = safeProfile, IsVisible = false, Prefix = prefix, LocalName = localName, ForceWrite = forceWrite });
        }
        else
        {
            XmlStack.Push(new StackInfo() { Profile = safeProfile, IsVisible = true, Prefix = prefix, LocalName = localName, ForceWrite = forceWrite });
        }
    } // !WriteStartElement()

    public void WriteEndElement()
    {
        var infoForCurrentXmlLevel = XmlStack.Peek();
        if (infoForCurrentXmlLevel.ForceWrite && infoForCurrentXmlLevel.IsVisible && !infoForCurrentXmlLevel.IsWritten)
        {
            // mandatory element without content: write start tag (and pending ancestors) now
            _FlushPendingStartElements();
        }

        XmlStack.Pop();
        if (infoForCurrentXmlLevel.IsWritten)
        {
            if (_NeedToIndentEndElement)
            {
                WriteRawIndention();
                _NeedToIndentEndElement = false;
            }

            TextWriter?.WriteEndElement();
        }
    } // !WriteEndElement()

    public void WriteOptionalElementString(string prefix, string tagName, string value, Profile profile = Profile.Unknown)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        value = _EnsureValidXmlString(value);

        WriteElementString(prefix, tagName, value, profile);
    } // !WriteOptionalElementString()

    public void WriteElementString(string prefix, string localName, string ns, string value, Profile profile = Profile.Unknown)
    {
        value = _EnsureValidXmlString(value);

        var safeProfile = profile;
        if (profile == Profile.Unknown)
        {
            safeProfile = CurrentProfile;
        }

        if (TextWriter == null || !_IsNodeVisible() || !_DoesProfileFitToCurrentProfile(safeProfile))
        {
            return;
        }

        _FlushPendingStartElements();

        // write value
        if (!string.IsNullOrWhiteSpace(prefix))
        {
            TextWriter.WriteElementString(prefix, localName, ns, value);
        }
        else if (!string.IsNullOrWhiteSpace(ns))
        {
            TextWriter.WriteElementString(localName, ns, value);
        }
        else
        {
            TextWriter.WriteElementString(localName, value);
        }
    } // !WriteElementString()

    public void WriteStartDocument()
    {
        TextWriter?.WriteStartDocument();
    }

    public void WriteStartDocument(bool standalone)
    {
        TextWriter?.WriteStartDocument(standalone);
    }

    public void WriteEndDocument()
    {
        TextWriter?.WriteEndDocument();
    }

    public void WriteAttributeString(string prefix, string localName, string value, Profile profile = Profile.Unknown)
    {
        value = _EnsureValidXmlString(value);

        var infoForCurrentNode = XmlStack.First();
        if (!infoForCurrentNode.IsVisible)
        {
            return;
        }

        if (profile != Profile.Unknown)
        {
            var bitmask = profile & CurrentProfile;
            if (bitmask != CurrentProfile)
            {
                return;
            }
        }

        _FlushPendingStartElements();

        // write value
        if (!string.IsNullOrWhiteSpace(prefix))
        {
            TextWriter?.WriteAttributeString(prefix, localName, null, value);
        }
        else
        {
            TextWriter?.WriteAttributeString(localName, value);
        }
    } // !WriteAttributeString()

    public void WriteValue(string value)
    {
        value = _EnsureValidXmlString(value);

        var infoForCurrentNode = XmlStack.First();
        if (!infoForCurrentNode.IsVisible)
        {
            return;
        }

        _FlushPendingStartElements();

        // write value
        TextWriter?.WriteValue(value);
    } // !WriteAttributeString()

    public void WriteComment(string comment)
    {
        comment = _EnsureValidXmlString(comment);

        var infoForCurrentNode = XmlStack.FirstOrDefault();
        if (infoForCurrentNode is { IsVisible: false })
        {
            return;
        }

        _FlushPendingStartElements();

        // write value
        TextWriter?.WriteComment(comment);
    } // !WriteComment()

    public void WriteRawString(string value)
    {
        value = _EnsureValidXmlString(value);

        var infoForCurrentNode = XmlStack.First();
        if (!infoForCurrentNode.IsVisible)
        {
            return;
        }

        _FlushPendingStartElements();
        _NeedToIndentEndElement = true;

        // write value
        TextWriter?.WriteString(value);
    } // !WriteRawString()

    /// <summary>
    /// Writes the raw indention using IndentChars according to the current xml tree position.
    /// </summary>
    public void WriteRawIndention()
    {
        if (TextWriter == null)
        {
            return;
        }

        // the stack is empty when the end tag of the root element is indented
        var infoForCurrentNode = XmlStack.FirstOrDefault();
        if (infoForCurrentNode is { IsVisible: false })
        {
            return;
        }

        _FlushPendingStartElements();
        _NeedToIndentEndElement = true;

        // write value
        for (var i = 0; i < XmlStack.Count; i++)
        {
            TextWriter?.WriteString(TextWriter.Settings.IndentChars);
        }
    } // !WriteRawIndention()


    #region Stack Management
    private void _FlushPendingStartElements()
    {
        if (TextWriter == null)
        {
            return;
        }

        var items = XmlStack.ToArray();
        // items[0] = top (current), items[Length-1] = bottom (root)
        // iterate from root to current so start elements are written in document order
        for (var i = items.Length - 1; i >= 0; i--)
        {
            var info = items[i];
            if (!info.IsVisible)
            {
                return;
            }

            if (info.IsWritten)
            {
                continue;
            }

            var ns = info.Prefix != null && Namespaces.TryGetValue(info.Prefix, out string value) ? value : null;

            if (!string.IsNullOrWhiteSpace(info.Prefix))
            {
                TextWriter.WriteStartElement(info.Prefix, info.LocalName, ns);
            }
            else if (!string.IsNullOrWhiteSpace(ns))
            {
                TextWriter.WriteStartElement(info.LocalName, ns);
            }
            else
            {
                TextWriter.WriteStartElement(info.LocalName);
            }

            info.IsWritten = true;
        }
    } // !_FlushPendingStartElements()


    private bool _DoesProfileFitToCurrentProfile(Profile profile)
    {
        if (profile != Profile.Unknown)
        {
            var maskedProfile = (profile & CurrentProfile);
            if (maskedProfile != CurrentProfile)
            {
                return false;
            }
        }

        return true;
    } // !_DoesProfileFitToCurrentProfile()

    private bool _IsNodeVisible()
    {
        foreach (var stackInfo in XmlStack)
        {
            if (!stackInfo.IsVisible)
            {
                return false;
            }
        }

        return true;
    } // !_IsNodeVisible()
    #endregion // !Stack Management

    #region Convenience functions
    public void WriteElementString(string prefix, string localName, string value, Profile profile = Profile.Unknown)
    {
        WriteElementString(prefix, localName, null, value, profile);
    } // !WriteElementString()

    public void WriteAttributeString(string localName, string value, Profile profile = Profile.Unknown)
    {
        WriteAttributeString(null, localName, value, profile);
    } // !WriteAttributeString(

    internal void SetNamespaces(Dictionary<string, string> namespaces)
    {
        Namespaces = namespaces;
    }
    #endregion // !Convenience functions

    #region Cleanup functions
    private static bool ScanXmlString(string input, bool cleanInvalidCharacters, out string cleaned)
    {
        cleaned = input;

        if (string.IsNullOrEmpty(input))
            return true;

        var sb = cleanInvalidCharacters ? new StringBuilder(input.Length) : null;

        var len = input.Length;
        for (var i = 0; i < len; i++)
        {
            var current = input[i];

            // 1) Normal BMP XML char
            if (XmlConvert.IsXmlChar(current))
            {
                sb?.Append(current);
                continue;
            }

            // 2) Surrogate pair (supplementary plane)
            if (char.IsHighSurrogate(current) && i + 1 < len)
            {
                var next = input[i + 1];
                if (char.IsLowSurrogate(next) && XmlConvert.IsXmlSurrogatePair(next, current))
                {
                    sb?.Append(current);
                    sb?.Append(next);
#pragma warning disable S127 // the low surrogate of the pair is consumed here
                    i++;
#pragma warning restore S127
                    continue;
                }
            }

            // 3) Invalid XML char
            if (!cleanInvalidCharacters)
                return false;
        }

        if (sb != null)
            cleaned = sb.ToString();

        return true;
    }

    private static string _CleanInvalidXmlChars(string input)
    {
        ScanXmlString(input, true, out var cleaned);
        return cleaned;
    }

    private static bool _IsValidXmlString(string input)
    {
        return ScanXmlString(input, false, out _);
    }

    /// <summary>
    /// Returns the value if it only contains valid XML characters. Otherwise the invalid characters are
    /// removed if cleaning is enabled, or an IllegalCharacterException is thrown.
    /// </summary>
    private string _EnsureValidXmlString(string value)
    {
        if (_IsValidXmlString(value))
        {
            return value;
        }

        if (_AutomaticallyCleanInvalidXmlCharacters)
        {
            return _CleanInvalidXmlChars(value);
        }

        throw new IllegalCharacterException($"'{value}' contains illegal characters for xml.");
    }
    #endregion // !Cleanup function
}
