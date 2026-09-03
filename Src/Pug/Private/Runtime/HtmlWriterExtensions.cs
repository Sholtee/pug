/********************************************************************************
* HtmlWriterExtensions.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml;

namespace Pug.Runtime
{
    /// <summary>
    /// Provides extension methods for the <see cref="HtmlWriter"/> class.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public static class HtmlWriterExtensions
    {
        #region Private
        private delegate void WriteMergedValues(XmlWriter xmlWriter, object? values, bool writeRaw, ref bool mergeState);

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
                return (value = spread[name]) is not null || spread.Contains(name);
            }

            if (attribute.Name == name && attribute.Flags.HasFlag(AttributeItemFlags.HasValue))
            {
                value = attribute.Value;
                return true;
            }

            value = null;
            return false;
        }

        private static void WriteClassValues(XmlWriter xmlWriter, object? values, bool writeRaw, ref bool hasValue)
        {
            switch (values)
            {
                case null:
                    return;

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
                case null:
                    return;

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
            public HtmlWriter WriteAttributes(params ReadOnlySpan<AttributeItem> attributes)
            {
                const string
                    c_class = "class",
                    c_style = "style";

                WriteMergedAttribute(htmlWriter, attributes, c_class, false, WriteClassValues);
                WriteMergedAttribute(htmlWriter, attributes, c_style, true, WriteStyleValues);

                KeyedList<string, AttributeItem> resolvedAttributes = new(static attribute => attribute.Name!);

                for (int i = 0; i < attributes.Length; i++)
                {
                    if (attributes[i].Flags.HasFlag(AttributeItemFlags.Spread))
                    {
                        IDictionary spread = (IDictionary) attributes[i].Value!;

                        foreach (DictionaryEntry entry in spread)
                            AddOrReplaceAttribute
                            (
                                resolvedAttributes,
                                new AttributeItem
                                (
                                    Stringify(entry.Key),
                                    entry.Value,
                                    attributes[i].Flags.HasFlag(AttributeItemFlags.MustEscape)
                                )
                            );

                        continue;
                    }

                    AddOrReplaceAttribute(resolvedAttributes, attributes[i]);
                }

                for (int i = 0; i < resolvedAttributes.Count; i++)
                {
                    AttributeItem attribute = resolvedAttributes[i];

                    string name = attribute.Name!;

                    if (!attribute.Flags.HasFlag(AttributeItemFlags.HasValue))
                    {
                        htmlWriter.WriteValuelessAttribute(name);
                        continue;
                    }

                    string text = Stringify(attribute.Value);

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
                    if (attribute.Name is c_class or c_style)
                        return;

                    resolvedAttributes.Remove(attribute.Name!);
                    resolvedAttributes.Add(attribute);
                }

                static void WriteMergedAttribute(HtmlWriter htmlWriter, ReadOnlySpan<AttributeItem> attributes, string name, bool initialMergeState, WriteMergedValues writeValues)
                {
                    bool hasAttribute = false, hasValue = false, mergeState = initialMergeState;

                    for (int i = 0; i < attributes.Length; i++)
                    {
                        if (attributes[i].Name == name && !attributes[i].Flags.HasFlag(AttributeItemFlags.HasValue))
                        {
                            hasAttribute = true;
                            continue;
                        }

                        if (!TryGetValue(attributes[i], name, out object? value))
                            continue;

                        hasAttribute = true;

                        if (!hasValue)
                        {
                            htmlWriter.WriteStartAttribute(name);
                            hasValue = true;
                        }

                        writeValues
                        (
                            htmlWriter,
                            value,
                            !attributes[i].Flags.HasFlag(AttributeItemFlags.MustEscape),
                            ref mergeState
                        );
                    }

                    if (hasValue)
                        htmlWriter.WriteEndAttribute();
                    else if (hasAttribute)
                        htmlWriter.WriteValuelessAttribute(name);
                }
            }

            /// <summary>
            /// Writes an escaped content value.
            /// </summary>
            /// <param name="value">The value to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteContent(object? value)
            {
                htmlWriter.WriteString(Stringify(value));
                return htmlWriter;
            }

            /// <summary>
            /// Writes escaped content values in order.
            /// </summary>
            /// <param name="values">The values to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteContent(params ReadOnlySpan<object?> values)
            {
                for (int i = 0; i < values.Length; i++)
                    htmlWriter.WriteString(Stringify(values[i]));

                return htmlWriter;
            }

            /// <summary>
            /// Writes a trusted content value without escaping it.
            /// </summary>
            /// <param name="value">The trusted value to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteTrustedContent(object? value)
            {
                htmlWriter.WriteRaw(Stringify(value));
                return htmlWriter;
            }

            /// <summary>
            /// Writes trusted content values in order without escaping them.
            /// </summary>
            /// <param name="values">The trusted values to write.</param>
            /// <returns><paramref name="htmlWriter"/>.</returns>
            public HtmlWriter WriteTrustedContent(params ReadOnlySpan<object?> values)
            {
                for (int i = 0; i < values.Length; i++)
                    htmlWriter.WriteRaw(Stringify(values[i]));

                return htmlWriter;
            }
        }
    }
}
