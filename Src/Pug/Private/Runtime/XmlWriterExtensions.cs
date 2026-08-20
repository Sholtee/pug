/********************************************************************************
* XmlTextWriterExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml;

namespace Pug.Internals
{
    /// <summary>
    /// Provides extension methods for the <see cref="XmlWriter"/> class.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public static class XmlWriterExtensions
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
            if (attribute.Spread is IDictionary spread)
                return (value = spread[name]) is not null || spread.Contains(name);

            if (attribute.Name is not null && attribute.Name == name)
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

        extension(XmlWriter xmlWriter)
        {
            /// <summary>
            /// Writes an ordered sequence of explicit attributes and attribute spreads.
            /// </summary>
            /// <param name="attributes">
            /// The evaluated attribute items. Class and style values are merged; later ordinary values replace
            /// earlier values with the same name.
            /// </param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteAttributes(params ReadOnlySpan<AttributeItem> attributes)
            {
                const string
                    c_class = "class",
                    c_style = "style";

                WriteMergedAttribute(xmlWriter, attributes, c_class, false, WriteClassValues);
                WriteMergedAttribute(xmlWriter, attributes, c_style, true, WriteStyleValues);

                KeyedList<string, AttributeItem> resolvedAttributes = new(static attribute => attribute.Name!);

                for (int i = 0; i < attributes.Length; i++)
                {
                    if (attributes[i].Spread is IDictionary spread)
                    {
                        foreach (DictionaryEntry entry in spread)
                            AddOrReplaceAttribute
                            (
                                resolvedAttributes,
                                new AttributeItem
                                (
                                    Stringify(entry.Key),
                                    entry.Value,
                                    attributes[i].MustEscape
                                )
                            );

                        continue;
                    }

                    AddOrReplaceAttribute(resolvedAttributes, attributes[i]);
                }

                for (int i = 0; i < resolvedAttributes.Count; i++)
                {
                    AttributeItem attribute = resolvedAttributes[i];

                    string name = attribute.Name!, text = Stringify(attribute.Value);

                    if (attribute.MustEscape)
                        xmlWriter.WriteAttributeString(name, text);
                    else
                    {
                        xmlWriter.WriteStartAttribute(name);
                        xmlWriter.WriteRaw(text);
                        xmlWriter.WriteEndAttribute();
                    }
                }

                return xmlWriter;

                static void AddOrReplaceAttribute(KeyedList<string, AttributeItem> resolvedAttributes, AttributeItem attribute)
                {
                    if (attribute.Name is c_class or c_style)
                        return;

                    resolvedAttributes.Remove(attribute.Name!);
                    resolvedAttributes.Add(attribute);
                }

                static void WriteMergedAttribute(XmlWriter xmlWriter, ReadOnlySpan<AttributeItem> attributes, string name, bool initialMergeState, WriteMergedValues writeValues)
                {
                    bool hasAttribute = false, mergeState = initialMergeState;

                    for (int i = 0; i < attributes.Length; i++)
                    {
                        if (!TryGetValue(attributes[i], name, out object? value))
                            continue;

                        if (!hasAttribute)
                        {
                            xmlWriter.WriteStartAttribute(name);
                            hasAttribute = true;
                        }

                        writeValues(xmlWriter, value, !attributes[i].MustEscape, ref mergeState);
                    }

                    if (hasAttribute)
                        xmlWriter.WriteEndAttribute();
                }
            }

            /// <summary>
            /// Writes content values in order, honoring each item's escaping requirement.
            /// </summary>
            /// <param name="values">The values to write.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteContent(params ReadOnlySpan<ContentItem> values)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    string text = values[i].Value?.ToString() ?? string.Empty;

                    if (values[i].MustEscape)
                        xmlWriter.WriteString(text);
                    else
                        xmlWriter.WriteRaw(text);
                }

                return xmlWriter;
            }
        }
    }
}
