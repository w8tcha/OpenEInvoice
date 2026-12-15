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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.XPath;

namespace OpenEInvoice;

internal static class XmlUtils
{
    /// <summary>
    /// Compiled XPath expressions, by namespace bindings and expression. The readers evaluate the same few hundred
    /// expressions for every invoice and every line item; compiling them is far more expensive than evaluating them.
    /// Sharing is safe: XPathNavigator.Evaluate works on a clone of the compiled query, and the namespace prefixes are
    /// resolved once, when the expression is compiled.
    /// </summary>
    private static readonly ConcurrentDictionary<string, NamespaceBindings> _BindingsByKey = new(StringComparer.Ordinal);

    /// <summary>Bounds the cache, since namespace bindings may come from the documents read.</summary>
    private const int _MaxBindings = 256;

    /// <summary>Bounds the expressions of one set of bindings, since expressions may be built from document content.</summary>
    private const int _MaxExpressionsPerBindings = 4096;

    /// <summary>The expressions compiled without namespace manager.</summary>
    private static readonly NamespaceBindings _NoBindings = new(string.Empty, null);

    /// <summary>The bindings of each namespace manager, so that a query needs no lookup by the bindings themselves.</summary>
    private static readonly ConditionalWeakTable<XmlNamespaceManager, NamespaceBindings> _Bindings = new();

    private sealed class NamespaceBindings
    {
        internal readonly string Key;

        /// <summary>A copy of the bindings with its own name table, so that the cache keeps no document alive.</summary>
        internal readonly XmlNamespaceManager Context;

        internal readonly ConcurrentDictionary<string, XPathExpression> Expressions = new(StringComparer.Ordinal);

        internal NamespaceBindings(string key, XmlNamespaceManager context)
        {
            Key = key;
            Context = context;
        }

        /// <summary>The shared bindings with the same namespaces as <paramref name="nsmgr"/>.</summary>
        internal static NamespaceBindings For(XmlNamespaceManager nsmgr)
        {
            var namespaces = nsmgr.GetNamespacesInScope(XmlNamespaceScope.ExcludeXml).OrderBy(b => b.Key, StringComparer.Ordinal).ToList();
            var sb = new StringBuilder();
            foreach (var binding in namespaces)
            {
                sb.Append(binding.Key).Append('=').Append(binding.Value).Append('\n');
            }

            var key = sb.ToString();
            if (_BindingsByKey.TryGetValue(key, out var bindings))
            {
                return bindings;
            }

            var context = new XmlNamespaceManager(new NameTable());
            foreach (var binding in namespaces.Where(b => b.Key.Length > 0))
            {
                context.AddNamespace(binding.Key, binding.Value);
            }

            if (_BindingsByKey.Count >= _MaxBindings)
            {
                _BindingsByKey.Clear();
            }

            return _BindingsByKey.GetOrAdd(key, _ => new NamespaceBindings(key, context));
        }
    }


    internal static XmlNode SelectSingleNode(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
    {
        var navigator = node.CreateNavigator();
        var result = navigator?.SelectSingleNode(_Compile(xpath, nsmgr));
        return (result as IHasXmlNode)?.GetNode();
    } // !SelectSingleNode()


    /// <summary>
    /// <see cref="XmlNode.SelectNodes(string, XmlNamespaceManager)"/> with a compiled expression from the cache.
    /// A namespace manager may get more namespaces after its first use here, but must not bind a prefix again.
    /// </summary>
    internal static List<XmlNode> SelectNodes(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
    {
        var nodes = new List<XmlNode>();
        var navigator = node.CreateNavigator();
        if (navigator == null)
        {
            return nodes;
        }

        var iterator = navigator.Select(_Compile(xpath, nsmgr));
        while (iterator.MoveNext())
        {
            if (iterator.Current is IHasXmlNode hasNode)
            {
                nodes.Add(hasNode.GetNode());
            }
        }

        return nodes;
    } // !SelectNodes()


    /// <summary><see cref="SelectSingleNode(XmlNode, string, XmlNamespaceManager)"/> as extension method.</summary>
    internal static XmlNode SelectSingle(this XmlNode node, string xpath, XmlNamespaceManager nsmgr = null) => SelectSingleNode(node, xpath, nsmgr);


    /// <summary><see cref="SelectNodes(XmlNode, string, XmlNamespaceManager)"/> as extension method.</summary>
    internal static List<XmlNode> SelectAll(this XmlNode node, string xpath, XmlNamespaceManager nsmgr = null) => SelectNodes(node, xpath, nsmgr);

    private static XPathExpression _Compile(string xpath, XmlNamespaceManager nsmgr)
    {
        var bindings = nsmgr == null ? _NoBindings : _Bindings.GetValue(nsmgr, NamespaceBindings.For);
        if (bindings.Expressions.TryGetValue(xpath, out var expression))
        {
            return expression;
        }

        // throws XPathException for an invalid expression or an unknown prefix, like XmlNode.SelectNodes()
        try
        {
            expression = bindings.Context == null ? XPathExpression.Compile(xpath) : XPathExpression.Compile(xpath, bindings.Context);
        }
        catch (XPathException) when (nsmgr != null)
        {
            // a reader may add a namespace to its manager after the first query: take the bindings again
            _Bindings.Remove(nsmgr);
            bindings = _Bindings.GetValue(nsmgr, NamespaceBindings.For);
            expression = XPathExpression.Compile(xpath, bindings.Context);
        }

        if (bindings.Expressions.Count >= _MaxExpressionsPerBindings)
        {
            bindings.Expressions.Clear();
        }

        bindings.Expressions.TryAdd(xpath, expression);
        return expression;
    } // !_Compile()


    internal static bool NodeExists(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (node == null)
        {
            return false;
        }
        try
        {
            return SelectSingleNode(node, xpath, nsmgr) != null;
        }
        catch (XPathException)
        {
            return false;
        }
    } // !NodeExists()


    internal static bool NodeAsBool(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, bool defaultValue = true)
    {
        if (node == null)
        {
            return defaultValue;
        }

        var value = NodeAsString(node, xpath, nsmgr);
        if (value == string.Empty)
        {
            return defaultValue;
        }
        else
        {
            if (value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) || (value.Trim() == "1"))
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    } // !NodeAsBool()


    internal static string NodeAsString(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, string defaultValue = "")
    {
        if (node == null)
        {
            return defaultValue;
        }

        try
        {
            var selectedNode = SelectSingleNode(node, xpath, nsmgr);
            return selectedNode == null ? defaultValue : selectedNode.InnerText;
        }
        catch (XPathException)
        {
            return defaultValue;
        }
    } // NodeAsString()


    internal static int NodeAsInt(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, int defaultValue = 0)
    {
        if (node == null)
        {
            return defaultValue;
        }

        var temp = NodeAsString(node, xpath, nsmgr, "");
        if (int.TryParse(temp, out var retval))
        {
            return retval;
        }
        else
        {
            return defaultValue;
        }
    } // !NodeAsInt()


    /// <summary>
    ///  reads the value from given xpath and interprets the value as decimal
    /// </summary>
    internal static decimal? NodeAsDecimal(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, decimal? defaultValue = default)
    {
        if (node == null)
        {
            return defaultValue;
        }

        var temp = NodeAsString(node, xpath, nsmgr, "");
        // xs:decimal has no group separators, currency symbols or parentheses: NumberStyles.Any would read "1,5" as 15
        if (decimal.TryParse(temp, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var retval))
        {
            return retval;
        }
        else
        {
            return defaultValue;
        }
    } // !NodeAsDecimal()


    /// <summary>
    ///  reads the value from given xpath and interprets the value as date time
    /// </summary>
    internal static DateTime? NodeAsDateTime(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, DateTime? defaultValue = null)
    {
        if (node == null)
        {
            return defaultValue;
        }

        var format = string.Empty;
        var dateNode = SelectSingleNode(node, xpath, nsmgr);
        if (dateNode == null)
        {
            return defaultValue;
        }

        if (((XmlElement)dateNode).HasAttribute("format"))
        {
            format = dateNode.Attributes["format"].InnerText;
        }

        var rawValue = dateNode.InnerText;

        if (string.IsNullOrWhiteSpace(rawValue)) // we have to deal with real-life ZUGFeRD files :(
        {
            return null;
        }

        // to protect from space and /r /n characters
        rawValue = rawValue.Trim();

        switch (format)
        {
            case "102":
            {
                if (rawValue.Length != 8)
                {
                    throw new FormatException("Wrong length of datetime element (format 102)");
                }

                var year = rawValue.Substring(0, 4);
                var month = rawValue.Substring(4, 2);
                var day = rawValue.Substring(6, 2);

                return _safeParseDateTime(year, month, day);
            }
            case "610":
            {
                if (rawValue.Length != 6)
                {
                    throw new FormatException("Wrong length of datetime element (format 610)");
                }

                var year = rawValue.Substring(0, 4);
                var month = rawValue.Substring(4, 2);
                var day = "1";

                return _safeParseDateTime(year, month, day);
            }
            case "616":
            {
                if (rawValue.Length != 6)
                {
                    throw new FormatException("Wrong length of datetime element (format 616)");
                }

                var year = rawValue.Substring(0, 4);
                var week = rawValue.Substring(4, 2);
                var yearNumber = int.Parse(year);
                var weekNumber = int.Parse(week);
                if (weekNumber < 1 || weekNumber > 53)
                {
                    return null;
                }

                // code from https://capens.net/content/get-first-day-given-week-iso-8601
                var jan4 = new DateTime(yearNumber, 1, 4, 0, 0, 0, DateTimeKind.Unspecified);
                var day = jan4.AddDays((weekNumber - 1) * 7); // get a day in the requested week
                var dayOfWeek = ((int)day.DayOfWeek + 6) % 7; // get day of week, with [mon = 0 ... sun = 6] instead of [sun = 0 ... sat = 6]
                var monday = day.AddDays(-dayOfWeek);
                // An ISO week belongs to the year of its Thursday. Week 53 of 2024 is not a week of 2024.
                if (monday.AddDays(3).Year != yearNumber)
                {
                    return null;
                }

                return monday;
            }
        }

        // if none of the codes above is present, use fallback approach
        if (rawValue.Length == 8) // yyyyMMdd
        {
            var year = rawValue.Substring(0, 4);
            var month = rawValue.Substring(4, 2);
            var day = rawValue.Substring(6, 2);

            return _safeParseDateTime(year, month, day);
        }
        else if (rawValue.Length >= 10 && rawValue[4] == '-' && rawValue[7] == '-')
        {
            // xs:date / xs:dateTime: yyyy-mm-dd[Thh:mm:ss[.fff]][Z|(+|-)hh:mm]
            // invoice dates carry no time zone information, so a time zone is ignored
            var year = rawValue.Substring(0, 4);
            var month = rawValue.Substring(5, 2);
            var day = rawValue.Substring(8, 2);
            var rest = rawValue.Substring(10);

            if (rest.Length == 0 || _IsTimeZone(rest))
            {
                return _safeParseDateTime(year, month, day);
            }

            if (rest.Length >= 9 && rest[0] == 'T' && rest[3] == ':' && rest[6] == ':')
            {
                var tail = rest.Substring(9);
                if (tail.Length > 1 && tail[0] == '.' && char.IsDigit(tail[1]))
                {
                    var end = 1;
                    while (end < tail.Length && char.IsDigit(tail[end]))
                    {
                        end++;
                    }

                    tail = tail.Substring(end);
                }

                if (tail.Length == 0 || _IsTimeZone(tail))
                {
                    return _safeParseDateTime(year, month, day, rest.Substring(1, 2), rest.Substring(4, 2), rest.Substring(7, 2));
                }
            }
        }

        if (rawValue.Length == 19) // yyyy-mm-ddThh:mm:ss with arbitrary separators
        {
            var year = rawValue.Substring(0, 4);
            var month = rawValue.Substring(5, 2);
            var day = rawValue.Substring(8, 2);

            var hour = rawValue.Substring(11, 2);
            var minute = rawValue.Substring(14, 2);
            var second = rawValue.Substring(17, 2);


            return _safeParseDateTime(year, month, day, hour, minute, second);
        }
        else
        {
            throw new UnsupportedException("Invalid length of datetime value");
        }
    } // !NodeAsDateTime()


    private static bool _IsTimeZone(string value)
    {
        if (value == "Z")
        {
            return true;
        }

        return value.Length == 6
            && (value[0] == '+' || value[0] == '-')
            && char.IsDigit(value[1]) && char.IsDigit(value[2])
            && value[3] == ':'
            && char.IsDigit(value[4]) && char.IsDigit(value[5]);
    } // !_IsTimeZone()


    private static bool _TryParseDigits(string value, out int result)
    {
        // digits only: no signs, no white space, independent of the current culture
        return int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out result);
    } // !_TryParseDigits()


    private static DateTime? _safeParseDateTime(string year, string month, string day, string hour = "0", string minute = "0", string second = "0")
    {
        if (!_TryParseDigits(year, out var yearParsed)
            || !_TryParseDigits(month, out var monthParsed)
            || !_TryParseDigits(day, out var dayParsed)
            || !_TryParseDigits(hour, out var hourParsed)
            || !_TryParseDigits(minute, out var minuteParsed)
            || !_TryParseDigits(second, out var secondParsed))
        {
            return null;
        }

        // impossible dates such as 2024-02-30 or month 13 are treated like unreadable values
        if (yearParsed < 1 || monthParsed < 1 || monthParsed > 12
            || dayParsed < 1 || dayParsed > DateTime.DaysInMonth(yearParsed, monthParsed)
            || hourParsed > 23 || minuteParsed > 59 || secondParsed > 59)
        {
            return null;
        }

        // invoice dates carry no time zone information
        return new DateTime(yearParsed, monthParsed, dayParsed, hourParsed, minuteParsed, secondParsed, DateTimeKind.Unspecified);
    } // !_safeParseDateTime()
}
