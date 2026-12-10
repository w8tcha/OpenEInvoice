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
using System.Xml.XPath;

namespace OpenEInvoice;

internal static class XmlUtils
{
    internal static bool NodeExists(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
    {
        if (node == null)
        {
            return false;
        }
        try
        {
            return node.SelectSingleNode(xpath, nsmgr) != null;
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
            var selectedNode = node.SelectSingleNode(xpath, nsmgr);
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
        var dateNode = node.SelectSingleNode(xpath, nsmgr);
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
                    throw new Exception("Wrong length of datetime element (format 102)");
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
                    throw new Exception("Wrong length of datetime element (format 610)");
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
                    throw new Exception("Wrong length of datetime element (format 616)");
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


    internal static T NodeAsEnum<T>(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, T defaultValue = default) where T : Enum
    {
        var value = NodeAsInt(node, xpath, nsmgr);
        if (Enum.IsDefined(typeof(T), value))
        {
            return (T)(object)value;
        }
        else
        {
            return defaultValue;
        }
    } // !NodeAsEnum<T>()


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
