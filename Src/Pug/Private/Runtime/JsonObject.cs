/********************************************************************************
* JsonObject.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Runtime
{
    using Properties;

    /// <summary>
    /// Owns materialized JSON members without exposing mutable storage or document-backed values.
    /// </summary>
    internal sealed partial class JsonObject : DynamicObject, IEnumerable<KeyValuePair<string, object?>>
    {
        #region Private
        private readonly Dictionary<string, object?> _members = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Converts the complete value graph before the parsing document is disposed.
        /// </summary>
        private static object? Materialize(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Object => new JsonObject(value),
            JsonValueKind.Array => new ReadOnlyCollection<object?>
            (
                [.. value.EnumerateArray().Select(Materialize)]
            ),
            JsonValueKind.String => new JsonValue
            (
                value.GetString()!
            ),
            JsonValueKind.Number => new JsonValue
            (
                MaterializeNumber(value)
            ),
            JsonValueKind.True => new JsonValue(true),
            JsonValueKind.False => new JsonValue(false),
            _ => null
        };

        /// <summary>
        /// Uses signed 64-bit integers when possible, otherwise finite double values.
        /// </summary>
        private static object MaterializeNumber(JsonElement value)
        {
            if (value.TryGetInt64(out long integer))
                return integer;

            if (!value.TryGetDouble(out double number) || double.IsInfinity(number))
                throw new OverflowException(Resources.JsonModel_NumberOutOfRange);

            return number;
        }

        /// <summary>
        /// Preserves identifier characters and replaces each invalid character with an underscore.
        /// </summary>
        private static string NormalizeName(string name)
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

        #endregion

        /// <summary>
        /// Copies an object element into a read-only graph with normalized, case-insensitive member names.
        /// </summary>
        /// <param name="json">The object element to copy, including all nested objects and arrays.</param>
        /// <remarks>The resulting graph does not depend on the source document's lifetime.</remarks>
        /// <exception cref="ArgumentException">The element is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        public JsonObject(JsonElement json)
        {
            if (json is not { ValueKind: JsonValueKind.Object })
                throw new ArgumentException(Resources.JsonModel_InvalidRoot, nameof(json));

            foreach (JsonProperty property in json.EnumerateObject())
            {
                string name = NormalizeName(property.Name);
                if (_members.ContainsKey(name))
                    throw new ArgumentException(Resources.JsonModel_NameCollision, "json");

                _members.Add
                (
                    name,
                    Materialize(property.Value)
                );
            }
        }

        /// <summary>
        /// Parses a JSON string into a read-only graph using the default JSON parsing limits.
        /// </summary>
        /// <param name="json">The JSON object to parse.</param>
        /// <returns>The materialized object, independent of the temporary parsing document.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        public static JsonObject FromString(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json ?? throw new ArgumentNullException(nameof(json)));

            return new JsonObject(document.RootElement);
        }

        /// <summary>
        /// Reads a UTF-8 JSON object into a read-only graph using the default JSON parsing limits.
        /// </summary>
        /// <param name="json">The readable stream to consume from its current position to the end.</param>
        /// <returns>The materialized object, independent of the input stream.</returns>
        /// <remarks>The caller owns the stream; this method leaves it open on success and failure.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or object names collide after normalization.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        /// <exception cref="NotSupportedException">The stream does not support reading.</exception>
        /// <exception cref="IOException">An error occurs while reading the stream.</exception>
        /// <exception cref="ObjectDisposedException">The stream has been disposed.</exception>
        public static JsonObject FromStream(Stream json)
        {
            using JsonDocument document = JsonDocument.Parse(json ?? throw new ArgumentNullException(nameof(json)));

            return new JsonObject(document.RootElement);
        }

        /// <summary>
        /// Looks up a normalized member name without regard to case.
        /// </summary>
        /// <param name="binder">The dynamic member access containing the name to look up.</param>
        /// <param name="result">The stored value, or null when the member is absent or contains JSON null.</param>
        /// <returns>True if the member exists, including when its value is null; otherwise false.</returns>
        public override bool TryGetMember(GetMemberBinder binder, out object? result) => _members.TryGetValue(binder.Name, out result);

        /// <summary>
        /// Enumerates normalized member names and their stored values, including JSON nulls.
        /// </summary>
        public IEnumerator<KeyValuePair<string, dynamic?>> GetEnumerator() => _members.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
