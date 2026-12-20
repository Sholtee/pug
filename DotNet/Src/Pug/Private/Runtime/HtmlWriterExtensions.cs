/********************************************************************************
* HtmlWriterExtensions.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml;

namespace Pug.Runtime
{
    /// <summary>
    /// Controls how the HTML writer writes attributes.
    /// </summary>
    [Flags]
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Public accessibility is required by generated code.")]
    public enum AttributeWritingFlags : byte
    {
        /// <summary>
        /// Writes boolean attributes with their name as the value.
        /// </summary>
        None = 0,

        /// <summary>
        /// Writes boolean attributes as bare names.
        /// </summary>
        Terse = 1 << 0
    }

    /// <summary>
    /// Extends <see cref="HtmlWriter"/> to emit markup from generated render methods.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public static class HtmlWriterExtensions
    {
        #region Private
        private const string
            c_class = "class",
            c_style = "style";

        private delegate void WriteMergedValuesDelegate(XmlWriter xmlWriter, object? values, bool writeRaw, ref bool mergeState);

        private static string Stringify(object? value) => value switch
        {
            null => string.Empty,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };

        private static bool TryGetValue(AttributeItem attribute, string name, out object? value)
        {
            if (attribute.Flags.HasFlag(AttributeItemFlags.Spread))
            {
                IDictionary spread = (IDictionary) attribute.Value!;

                // Some IDictionary indexers throw for missing keys, so only read the value after Contains succeeds.
                if (spread.Contains(name))
                {
                    value = JsonObject.Unwrap(spread[name]);
                    return true;
                }
            }
            else if (attribute.Name == name && attribute.Flags.HasFlag(AttributeItemFlags.HasValue))
            {
                value = JsonObject.Unwrap(attribute.Value);
                return true;
            }

            value = null;
            return false;
        }

        private static void WriteClassValues(XmlWriter xmlWriter, object? values, bool writeRaw, ref bool hasValue)
        {
            switch (values)
            {
                case string:
                    goto default;

                // Arrays and List<T> commonly implement IList; indexing avoids
                // allocating an interface enumerator.
                case IList list:
                    for (int i = 0; i < list.Count; i++)
                        WriteValue(xmlWriter, list[i], writeRaw, ref hasValue);
                    break;

                case IEnumerable enumerable:
                    foreach (object? value in enumerable)
                        WriteValue(xmlWriter, value, writeRaw, ref hasValue);
                    break;

                default:
                    WriteValue(xmlWriter, values, writeRaw, ref hasValue);
                    break;
            }

            static void WriteValue(XmlWriter xmlWriter, object? value, bool writeRaw, ref bool hasValue)
            {
                if (value is null)
                    return;

                if (hasValue)
                    xmlWriter.WriteRaw(" ");

                string text = value.ToString();

                if (writeRaw)
                    xmlWriter.WriteRaw(text);
                else
                    xmlWriter.WriteString(text);

                hasValue = true;
            }
        }

        private static void WriteStyleValues(XmlWriter xmlWriter, object? values, bool writeRaw, ref bool hasSemicolon)
        {
            const string c_semicolon = ";";

            switch (values)
            {
                case IDictionary dict:
                    foreach (DictionaryEntry entry in dict)
                    {
                        if (!hasSemicolon)
                            xmlWriter.WriteRaw(c_semicolon);

                        WriteText(xmlWriter, entry.Key, writeRaw);
                        xmlWriter.WriteRaw(":");
                        WriteText(xmlWriter, entry.Value, writeRaw);
                        xmlWriter.WriteRaw(c_semicolon);

                        hasSemicolon = true;
                    }
                    return;

                default:
                    if (!hasSemicolon)
                        xmlWriter.WriteRaw(c_semicolon);

                    ReadOnlySpan<char> trimmedText = WriteText(xmlWriter, values, writeRaw).AsSpan().TrimEnd();
                    hasSemicolon = trimmedText.IsEmpty || trimmedText.EndsWith(c_semicolon);
                    return;
            }

            static string WriteText(XmlWriter xmlWriter, object? value, bool writeRaw)
            {
                // CultureInfo.InvariantCulture uses . as the decimal separator
                string text = Stringify(value);

                if (writeRaw)
                    xmlWriter.WriteRaw(text);
                else
                    xmlWriter.WriteString(text);

                return text;
            }
        }

        private static void WriteMergedAttribute
        (
            HtmlWriter htmlWriter,
            IReadOnlyList<AttributeItem> attributes,
            string name,
            bool mergeState,
            bool terse,
            WriteMergedValuesDelegate writeValues
        )
        {
            bool
                hasBooleanValue = false,
                hasValue = false;

            for (int i = 0; i < attributes.Count; i++)
            {
                AttributeItem attribute = attributes[i];

                // HasValue describes the source syntax, not whether the evaluated Value is non-null:
                // class       => HasValue is false => retain a boolean attribute
                // class=null  => HasValue is true  => omit the attribute
                // class=false => HasValue is true  => omit the attribute
                // class=true  => HasValue is true  => retain a boolean attribute
                // class="x"   => HasValue is true  => write the merged value
                if (attribute.Name == name && !attribute.Flags.HasFlag(AttributeItemFlags.HasValue))
                {
                    hasBooleanValue = true;
                    continue;
                }

                if (!TryGetValue(attribute, name, out object? value) || value is null or false)
                    continue;

                if (value is true)
                {
                    hasBooleanValue = true;
                    continue;
                }

                if (!hasValue)
                {
                    htmlWriter.WriteStartAttribute(name);
                    hasValue = true;
                }

                writeValues
                (
                    htmlWriter,
                    value,
                    !attribute.Flags.HasFlag(AttributeItemFlags.MustEscape),
                    ref mergeState
                );
            }

            if (hasValue)
                htmlWriter.WriteEndAttribute();
            else if (hasBooleanValue)
                // When all matching values are valueless or true
                WriteBooleanAttribute(htmlWriter, name, terse);
        }

        private static void WriteBooleanAttribute(HtmlWriter htmlWriter, string name, bool terse)
        {
            if (terse)
                htmlWriter.WriteValuelessAttribute(name);
            else
                htmlWriter.WriteAttributeString(name, name);
        }
        #endregion

        extension(HtmlWriter htmlWriter)
        {
            /// <summary>
            /// Writes an ordered sequence of explicit attributes and attribute spreads.
            /// </summary>
            /// <param name="attributes">
            /// The evaluated attribute items. Class and style values are merged; later ordinary values replace
            /// earlier values with the same name.
            /// </param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteAttributes(params IReadOnlyList<AttributeItem> attributes) => htmlWriter.WriteAttributes(AttributeWritingFlags.None, attributes);

            /// <summary>
            /// Writes an ordered sequence of explicit attributes and attribute spreads.
            /// </summary>
            /// <param name="flags">The settings for writing attributes.</param>
            /// <param name="attributes">
            /// The evaluated attribute items. Class and style values are merged; later ordinary values replace
            /// earlier values with the same name.
            /// </param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteAttributes(AttributeWritingFlags flags, params IReadOnlyList<AttributeItem> attributes)
            {
                bool terse = (flags & AttributeWritingFlags.Terse) is not 0;

                WriteMergedAttribute(htmlWriter, attributes, c_class, false, terse, WriteClassValues);
                WriteMergedAttribute(htmlWriter, attributes, c_style, true, terse, WriteStyleValues);

                KeyedList<string, AttributeItem> resolvedAttributes = new(static attribute => attribute.Name!);

                for (int i = 0; i < attributes.Count; i++)
                {
                    AttributeItem attribute = attributes[i];

                    if (attribute.Flags.HasFlag(AttributeItemFlags.Spread))
                    {
                        IDictionary spread = (IDictionary) attribute.Value!;

                        foreach (DictionaryEntry entry in spread)
                            AddOrReplaceAttribute
                            (
                                resolvedAttributes,
                                Attribute.Item
                                (
                                    Stringify(entry.Key),
                                    entry.Value,
                                    attribute.Flags.HasFlag(AttributeItemFlags.MustEscape)
                                )
                            );

                        continue;
                    }

                    AddOrReplaceAttribute(resolvedAttributes, attribute);
                }

                for (int i = 0; i < resolvedAttributes.Count; i++)
                {
                    AttributeItem attribute = resolvedAttributes[i];

                    string name = attribute.Name!;

                    // HasValue describes the source syntax, not whether the evaluated Value is non-null:
                    // disabled       => HasValue is false => write a boolean attribute
                    // disabled=null  => HasValue is true  => omit the attribute
                    // disabled=false => HasValue is true  => omit the attribute
                    // disabled=true  => HasValue is true  => write a boolean attribute
                    // disabled="x"   => HasValue is true  => write the supplied value
                    if (!attribute.Flags.HasFlag(AttributeItemFlags.HasValue))
                    {
                        WriteBooleanAttribute(htmlWriter, name, terse);
                        continue;
                    }

                    object? value = JsonObject.Unwrap(attribute.Value);
                    if (value is null or false)
                        continue;

                    if (value is true)
                    {
                        WriteBooleanAttribute(htmlWriter, name, terse);
                        continue;
                    }

                    string text = Stringify(value);

                    if (attribute.Flags.HasFlag(AttributeItemFlags.MustEscape))
                        htmlWriter.WriteAttributeString(name, text);
                    else
                    {
                        htmlWriter.WriteStartAttribute(name);
                        htmlWriter.WriteRaw(text);
                        htmlWriter.WriteEndAttribute();
                    }
                }

                return htmlWriter;

                static void AddOrReplaceAttribute(KeyedList<string, AttributeItem> resolvedAttributes, AttributeItem attribute)
                {
                    if (attribute.Name is not (c_class or c_style))
                    {
                        resolvedAttributes.Remove(attribute.Name!);
                        resolvedAttributes.Add(attribute);
                    }
                }
            }

            /// <summary>
            /// Writes escaped content values in order.
            /// </summary>
            /// <param name="values">The values to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteContent(params IReadOnlyList<object?> values)
            {
                for (int i = 0; i < values.Count; i++)
                    htmlWriter.WriteString
                    (
                        Stringify(values[i])
                    );

                return htmlWriter;
            }

            /// <summary>
            /// Writes trusted content values in order without escaping them.
            /// </summary>
            /// <param name="values">The trusted values to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteTrustedContent(params IReadOnlyList<object?> values)
            {
                for (int i = 0; i < values.Count; i++)
                    htmlWriter.WriteRaw
                    (
                        Stringify(values[i])
                    );

                return htmlWriter;
            }
        }
    }
}
