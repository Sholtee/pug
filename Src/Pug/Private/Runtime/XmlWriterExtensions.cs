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
    using ResolvedAttributes = KeyedList<string, (string Name, object Value, bool WriteRaw)>;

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
        private static string Stringify(object value) => value is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture)
            : value.ToString();

        extension(XmlWriter xmlWriter)
        {
            /// <summary>
            /// Writes a merged <c>class</c> attribute, optionally without XML escaping selected values.
            /// </summary>
            /// <param name="rawValueIndices">Indices of values that should be written without XML escaping.</param>
            /// <param name="classes">Class values to merge.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteClass(ReadOnlySpan<int> rawValueIndices, params ReadOnlySpan<object> classes)
            {
                xmlWriter.WriteStartAttribute("class");

                bool hasValue = false;

                for (int i = 0; i < classes.Length; i++)
                    WriteValues(xmlWriter, classes[i], rawValueIndices.IndexOf(i) >= 0, ref hasValue);

                xmlWriter.WriteEndAttribute();
                return xmlWriter;

                static void WriteValues(XmlWriter xmlWriter, object values, bool writeRaw, ref bool hasValue)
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
                            foreach (object value in enumerable)
                                WriteValue(xmlWriter, value, writeRaw, ref hasValue);
                            break;

                        default:
                            WriteValue(xmlWriter, values, writeRaw, ref hasValue);
                            break;
                    }

                    static void WriteValue(XmlWriter xmlWriter, object value, bool writeRaw, ref bool hasValue)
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
            }

            /// <summary>
            /// Writes a merged <c>style</c> attribute, optionally without XML escaping selected values.
            /// </summary>
            /// <param name="rawValueIndices">Indices of values that should be written without XML escaping.</param>
            /// <param name="styles">CSS fragments or dictionaries containing CSS property names and values.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteStyle(ReadOnlySpan<int> rawValueIndices, params ReadOnlySpan<object> styles)
            {
                xmlWriter.WriteStartAttribute("style");

                bool hasSemicolon = true;

                for (int i = 0; i < styles.Length; i++)
                    WriteValues(xmlWriter, styles[i], rawValueIndices.IndexOf(i) >= 0, ref hasSemicolon);

                xmlWriter.WriteEndAttribute();
                return xmlWriter;

                static void WriteValues(XmlWriter xmlWriter, object values, bool writeRaw, ref bool hasSemicolon)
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

                    static string WriteText(XmlWriter xmlWriter, object value, bool writeRaw)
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
            }

            /// <summary>
            /// Writes an ordered sequence of explicit attributes and attribute spreads, applying later ordinary
            /// attribute values over earlier values with the same name.
            /// </summary>
            /// <param name="rawValueIndices">
            /// Indices of items whose values should be written without XML escaping. For a spread, the setting
            /// applies to every value contributed by its dictionary.
            /// </param>
            /// <param name="attributes">
            /// The ordered attribute items. A <see cref="DictionaryEntry" /> represents an explicit attribute and an
            /// <see cref="IDictionary" /> represents an attribute spread.
            /// </param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            /// <remarks>
            /// The <c>class</c> and <c>style</c> attributes are excluded because generated code merges them through
            /// <c>WriteClass</c> and <c>WriteStyle</c>.
            /// </remarks>
            public XmlWriter WriteAttributes(ReadOnlySpan<int> rawValueIndices, params ReadOnlySpan<object> attributes)
            {
                ResolvedAttributes resolvedAttributes = new(static attribute => attribute.Name);

                for (int i = 0; i < attributes.Length; i++)
                {
                    if (attributes[i] is IDictionary spread)
                    {
                        bool writeRaw = rawValueIndices.IndexOf(i) >= 0;
                        foreach (DictionaryEntry entry in spread)
                            Resolve(resolvedAttributes, entry, writeRaw);

                        continue;
                    }

                    Resolve(resolvedAttributes, (DictionaryEntry) attributes[i], rawValueIndices.IndexOf(i) >= 0);
                }

                for (int i = 0; i < resolvedAttributes.Count; i++)
                {
                    (string name, object value, bool writeRaw) = resolvedAttributes[i];

                    string text = Stringify(value);

                    if (writeRaw)
                        xmlWriter.WriteRawAttribute(name, text);
                    else
                        xmlWriter.WriteAttributeString(name, text);
                }

                return xmlWriter;

                static void Resolve(ResolvedAttributes resolvedAttributes, DictionaryEntry entry, bool writeRaw)
                {
                    string name = Stringify(entry.Key);
                    if (name is "class" or "style")
                        return;

                    resolvedAttributes.Remove(name);
                    resolvedAttributes.Add((name, entry.Value, writeRaw));
                }
            }

            /// <summary>
            /// Writes an attribute without XML escaping its value.
            /// </summary>
            /// <param name="localName">The local name of the attribute.</param>
            /// <param name="value">The raw attribute value.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteRawAttribute(string localName, string value)
            {
                xmlWriter.WriteStartAttribute(localName);
                xmlWriter.WriteRaw(value);
                xmlWriter.WriteEndAttribute();

                return xmlWriter;
            }

            /// <summary>
            /// Writes the string representation of an object as escaped XML content.
            /// </summary>
            /// <param name="value">The object to write. A <see langword="null"/> value is written as an empty string.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteString(object value)
            {
                xmlWriter.WriteString(value?.ToString() ?? string.Empty);
                return xmlWriter;
            }

            /// <summary>
            /// Writes the string representation of an object without XML escaping.
            /// </summary>
            /// <param name="value">The object to write. A <see langword="null"/> value is written as an empty string.</param>
            /// <returns><paramref name="xmlWriter"/>.</returns>
            public XmlWriter WriteRawString(object value)
            {
                xmlWriter.WriteRaw(value?.ToString() ?? string.Empty);
                return xmlWriter;
            }
        }
    }
}
