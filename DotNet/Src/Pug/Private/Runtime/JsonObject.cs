/********************************************************************************
* JsonObject.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Dynamic;
using System.IO;
using System.Text;
using System.Text.Json;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Runtime
{
    using Properties;

    /// <summary>
    /// Owns materialized JSON members without exposing mutable storage or document-backed values.
    /// </summary>
    internal sealed partial class JsonObject : DynamicObject, IDictionary
    {
        #region Private
        private readonly ReadOnlyDictionary<string, object?> _members;

        /// <summary>
        /// Converts the complete value graph before the parsing document is disposed.
        /// </summary>
        private static object? Materialize(JsonElement value, JsonModelOptions options)
        {
            return value.ValueKind switch
            {
                JsonValueKind.Object => new JsonObject(value, options),
                JsonValueKind.Array => MaterializeArray(value, options),
                JsonValueKind.String => new JsonValue
                (
                    value.GetString()!,
                    options.IgnoreCase
                ),
                JsonValueKind.Number => new JsonValue
                (
                    MaterializeNumber(value),
                    options.IgnoreCase
                ),
                JsonValueKind.True => new JsonValue(true, options.IgnoreCase),
                JsonValueKind.False => new JsonValue(false, options.IgnoreCase),
                _ => null
            };

            static ImmutableArray<object?> MaterializeArray(JsonElement array, JsonModelOptions options)
            {
                ImmutableArray<object?>.Builder items = ImmutableArray.CreateBuilder<object?>
                (
                    array.GetArrayLength()
                );
                foreach (JsonElement item in array.EnumerateArray())
                    items.Add
                    (
                        Materialize(item, options)
                    );

                return items.MoveToImmutable();
            }

            static object MaterializeNumber(JsonElement value)
            {
                if (value.TryGetInt64(out long integer))
                    return integer;

                if (!value.TryGetDouble(out double number) || double.IsInfinity(number))
                    throw new OverflowException(Resources.JsonModel_NumberOutOfRange);

                return number;
            }
        }

        private IDictionary Dictionary => _members;
        #endregion

        /// <summary>
        /// Preserves identifier characters and replaces each invalid character with an underscore.
        /// </summary>
        public static string NormalizeName(string name)
        {
            if (name.Length is 0)
                return "_";

            StringBuilder result = new(name.Length + 1);
            if (!SyntaxFacts.IsIdentifierStartCharacter(name[0]) && SyntaxFacts.IsIdentifierPartCharacter(name[0]))
                result.Append('_');

            foreach (char character in name)
                result.Append
                (
                    SyntaxFacts.IsIdentifierPartCharacter(character) ? character : '_'
                );

            // The C# binder ignores Unicode formatting characters in identifier names.
            return SyntaxFactory
                .ParseToken
                (
                    result.ToString()
                )
                .ValueText;
        }

        /// <summary>
        /// Copies an object element into a read-only graph using the model's member names and case rules.
        /// </summary>
        /// <param name="json">The object element to copy, including all nested objects and arrays.</param>
        /// <param name="options">The settings shared by this object and its descendants.</param>
        /// <remarks>The resulting graph does not depend on the source document's lifetime.</remarks>
        /// <exception cref="ArgumentException">The element is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        public JsonObject(JsonElement json, JsonModelOptions options)
        {
            if (json is not { ValueKind: JsonValueKind.Object })
                throw new ArgumentException(Resources.JsonModel_InvalidRoot, nameof(json));

            Dictionary<string, object?> members = new
            (
                options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
            );

            foreach (JsonProperty property in json.EnumerateObject())
            {
                string name = options.NameNormalizer(property.Name);
                if (members.ContainsKey(name))
                    throw new ArgumentException(Resources.JsonModel_NameCollision, "json");

                members.Add
                (
                    name,
                    Materialize(property.Value, options)
                );
            }

            _members = new ReadOnlyDictionary<string, object?>(members);
        }

        /// <summary>
        /// Parses a JSON string into a read-only graph using the default JSON parsing limits.
        /// </summary>
        /// <param name="json">The JSON object to parse.</param>
        /// <param name="options">The model settings, or null for the defaults.</param>
        /// <returns>The materialized object, independent of the temporary parsing document.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        public static JsonObject FromString(string json, JsonModelOptions? options = null)
        {
            using JsonDocument document = JsonDocument.Parse(json ?? throw new ArgumentNullException(nameof(json)));

            return new JsonObject(document.RootElement, options ?? JsonModelOptions.Default);
        }

        /// <summary>
        /// Reads a UTF-8 JSON object into a read-only graph using the default JSON parsing limits.
        /// </summary>
        /// <param name="json">The readable stream to consume from its current position to the end.</param>
        /// <param name="options">The model settings, or null for the defaults.</param>
        /// <returns>The materialized object, independent of the input stream.</returns>
        /// <remarks>The caller owns the stream; this method leaves it open on success and failure.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        /// <exception cref="NotSupportedException">The stream does not support reading.</exception>
        /// <exception cref="IOException">An error occurs while reading the stream.</exception>
        /// <exception cref="ObjectDisposedException">The stream has been disposed.</exception>
        public static JsonObject FromStream(Stream json, JsonModelOptions? options = null)
        {
            using JsonDocument document = JsonDocument.Parse(json ?? throw new ArgumentNullException(nameof(json)));

            return new JsonObject(document.RootElement, options ?? JsonModelOptions.Default);
        }

        /// <summary>
        /// Looks up a normalized member name using the model's case rule.
        /// </summary>
        /// <param name="binder">The dynamic member access containing the name to look up.</param>
        /// <param name="result">The stored value, or null when the member is absent or contains JSON null.</param>
        /// <returns>True if the member exists, including when its value is null; otherwise false.</returns>
        public override bool TryGetMember(GetMemberBinder binder, out object? result) => _members.TryGetValue(binder.Name, out result);

        #region IDictionary
        object? IDictionary.this[object key]
        {
            get => Dictionary[key];
            set => Dictionary[key] = value;
        }

        ICollection IDictionary.Keys => Dictionary.Keys;

        ICollection IDictionary.Values => Dictionary.Values;

        bool IDictionary.IsReadOnly => Dictionary.IsReadOnly;

        bool IDictionary.IsFixedSize => Dictionary.IsFixedSize;

        int ICollection.Count => _members.Count;

        bool ICollection.IsSynchronized => Dictionary.IsSynchronized;

        object ICollection.SyncRoot => Dictionary.SyncRoot;

        bool IDictionary.Contains(object key) => Dictionary.Contains(key);

        void IDictionary.Add(object key, object? value) => Dictionary.Add(key, value);

        void IDictionary.Clear() => Dictionary.Clear();

        void IDictionary.Remove(object key) => Dictionary.Remove(key);
        
        void ICollection.CopyTo(Array array, int index) => Dictionary.CopyTo(array, index);

        IDictionaryEnumerator IDictionary.GetEnumerator() => Dictionary.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => Dictionary.GetEnumerator();
        #endregion
    }
}
