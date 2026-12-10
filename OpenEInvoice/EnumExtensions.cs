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
using System.Linq;
using System.Reflection;


namespace OpenEInvoice;

internal static class EnumExtensions
{
    internal static string EnumToString<T>(this T value) where T : Enum
    {
        if (typeof(T) == typeof(Profile))
        {
            throw new InvalidOperationException("This method is not allowed for Profile enum. Please use Profile extension functions instead.");
        }

        // eventually use attribute value
        var field = value.GetType().GetField(value.ToString());
        if (field != null)
        {
            // Prüft, ob das EnumStringValueAttribute gesetzt ist
            var attribute = field.GetCustomAttribute<EnumStringValueAttribute>();
            if (attribute != null)
            {
                return attribute.Value;
            }
        }

        return value.ToString("g");
    } // !EnumToString()


    internal static string EnumToString<T>(this T? value) where T : struct, Enum
    {
        if (typeof(T) == typeof(Profile))
        {
            throw new InvalidOperationException("This method is not allowed for Profile enum. Please use Profile extension functions instead.");
        }

        if (!value.HasValue)
        {
            return string.Empty;
        }

        return value.Value.EnumToString();
    } // !EnumToString()


    internal static T IntToEnum<T>(this int value) where T : Enum
    {
        if (Enum.IsDefined(typeof(T), value))
        {
            return (T)Enum.ToObject(typeof(T), value);
        }
        else
        {
            return default;
        }
    } // !IntToEnum()

    extension(string value)
    {
        /// <summary>
        /// Converts a code into a member of the non-nullable enum <typeparamref name="T"/>.
        ///
        /// If the code is missing or unknown, the enum's <c>Unknown</c> member is returned when the enum defines one
        /// (e.g. <see cref="CurrencyCodes.Unknown"/>, <see cref="InvoiceType.Unknown"/>, <see cref="TaxRegistrationSchemeID.Unknown"/>).
        /// Enums without an <c>Unknown</c> member fall back to <c>default(T)</c>; use <c>StringToNullableEnum</c>
        /// for those wherever the target property is nullable, so that unknown codes do not silently turn into an
        /// unrelated member.
        /// </summary>
        internal T StringToEnum<T>() where T : struct, Enum
        {
            var result = value.StringToNullableEnum<T>();
            if (result.HasValue)
            {
                return result.Value;
            }
            else
            {
                return _UnknownMember<T>() ?? default;
            }
        }

        internal T? StringToNullableEnum<T>() where T : struct, Enum
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            // codes in pretty printed XML may be surrounded by white space
            var code = value.Trim();

            // find out if we have custom mapping
            foreach (var field in typeof(T).GetFields())
            {
                var attribute = field.GetCustomAttribute<EnumStringValueAttribute>();
                if (attribute != null &&
                    (attribute.Value.Equals(code, StringComparison.OrdinalIgnoreCase) ||
                     attribute.LegacyValues.Any(v => v.Equals(code, StringComparison.OrdinalIgnoreCase))))
                {
                    return (T)field.GetValue(null);
                }
            }

            // Otherwise the code must be a member name. Enum.TryParse would also accept numbers and comma
            // separated lists, mapping an unknown code such as "5" to whichever member has that ordinal.
            if (_IsIdentifier(code) && Enum.TryParse(code, true, out T result))
            {
                return result;
            }
            else
            {
                return null;
            }
        }
    } // !StringToEnum()


    // !StringToNullableEnum()


    /// <summary>
    /// Returns the member named <c>Unknown</c> if <typeparamref name="T"/> defines one, otherwise null.
    /// </summary>
    private static T? _UnknownMember<T>() where T : struct, Enum
    {
        if (Enum.IsDefined(typeof(T), "Unknown"))
        {
            return (T)Enum.Parse(typeof(T), "Unknown");
        }

        return null;
    } // !_UnknownMember()


    private static bool _IsIdentifier(string value)
    {
        return (char.IsLetter(value[0]) || value[0] == '_')
            && value.All(c => char.IsLetterOrDigit(c) || c == '_');
    } // !_IsIdentifier()


    internal static int EnumToInt<T>(this T value) where T : Enum
    {
        return (int)(object)value;
    } // !EnumToInt()


/*
        internal static string GetDescriptionAttribute<T>(this T value) where T : Enum
        {
            FieldInfo field = value.GetType().GetField(value.ToString());
            if (field == null)
            {
                return null;
            }
            DescriptionAttribute attribute = field.GetCustomAttribute<DescriptionAttribute>();
            return attribute?.Description;
        } // !GetDescriptionAttribute()


        internal static T FromDescription<T>(string code) where T : Enum
        {
            if (string.IsNullOrEmpty(code))
            {
                return default;
            }
            foreach (T value in Enum.GetValues(typeof(T)))
            {
                var description = value.GetDescriptionAttribute();
                if (description != null && description.Equals(code, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }
            return default;
        } // !FromDescription()
        */


    internal static bool In<T>(this T? input, params T[] allowedValues) where T : struct, Enum
    {
        if (input == null)
        {
            return false;
        }

        return allowedValues.Contains(input.Value);
    } // !In()
}
