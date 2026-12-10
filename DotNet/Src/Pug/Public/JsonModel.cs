/********************************************************************************
* JsonModel.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;

namespace Pug
{
    using Properties;
    using Runtime;

    /// <summary>
    /// Supplies a read-only JSON object as a reusable template model.
    /// </summary>
    /// <remarks>
    /// This model relies on dynamic binding and is incompatible with Native AOT and trimming.
    /// Construction parses and copies the entire graph. Copies of the model share immutable data.
    /// By default, member names are case-sensitive. Invalid C# identifier characters become underscores,
    /// an empty name becomes an underscore and a leading identifier-part character such as a digit
    /// receives an underscore prefix. C# ignores Unicode formatting characters in the resulting name.
    /// Keywords can be accessed with the C# <c>@</c> escape.
    /// <see cref="JsonModelOptions"/> configures name normalization and case matching for the entire model.
    /// Names that collide under the selected rules are rejected at every object level.
    /// Each object implements read-only <see cref="System.Collections.IDictionary"/> with normalized string keys.
    /// Enumeration yields <see cref="System.Collections.DictionaryEntry"/> values.
    /// Arrays expose <c>Length</c> and support read-only indexing and enumeration. Missing members and dynamic mutation
    /// throw runtime binder exceptions; mutation through collection interfaces throws
    /// <see cref="NotSupportedException"/>. JSON null is represented by CLR null.
    /// Non-null scalars are private dynamic wrappers. Typed assignments, casts, and template loops support
    /// primitive, decimal, and DateTime conversions using invariant culture, including nullable
    /// targets. String-to-enum conversion uses the model's case rule. Expected conversion
    /// failures and unsupported target types produce runtime binder exceptions; unexpected
    /// exceptions propagate.
    /// Assigning a scalar to object retains its wrapper. Cast to a concrete CLR type before
    /// type tests or passing a scalar to an API that relies on its runtime type.
    /// </remarks>
    /// <example><code>
    /// JsonModel model = new("{\"Customer\":{\"Name\":\"Ada\"}}");
    /// string name = model.JsonData.Customer.Name;
    /// JsonModel order = new("{\"count\":42,\"date\":\"2026-11-16\",\"day\":\"Monday\"}");
    /// int count = order.JsonData.count;
    /// DateTime date = order.JsonData.date;
    /// DayOfWeek day = order.JsonData.day;
    /// </code></example>
    public readonly struct JsonModel
    {
        private const string c_dynamicCodeMessage = "JSON models use dynamic binding, which requires runtime code generation. Use statically typed models for Native AOT.";

        private const string c_unreferencedCodeMessage = "JSON models use dynamic binding, which may access members removed by trimming. Use statically typed models instead.";

        private readonly JsonObject? _data;

        /// <summary>
        /// Parses a JSON object and materializes its read-only values once.
        /// </summary>
        /// <param name="json">A JSON object, using the default <see cref="JsonDocument.Parse(string, JsonDocumentOptions)"/> parsing limits.</param>
        /// <param name="options">Member naming and conversion settings. Omit or pass null to use <see cref="JsonModelOptions.Default"/>.</param>
        /// <remarks>
        /// Integer literals within the signed 64-bit range become <see cref="long"/> values.
        /// Other numbers, including decimal and exponent forms, become finite <see cref="double"/>
        /// values with ordinary floating-point rounding and underflow.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null or the name normalizer returns null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or member names collide under the selected naming and case rules.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        [SuppressMessage("ApiDesign", "RS0026", Justification = "String and stream inputs use the same optional model settings.")]
        [RequiresDynamicCode(c_dynamicCodeMessage)]
        [RequiresUnreferencedCode(c_unreferencedCodeMessage)]
        public JsonModel(string json, JsonModelOptions? options = null) => _data = JsonObject.FromString(json, options);

        /// <summary>
        /// Reads a UTF-8 JSON object from a stream and materializes its read-only values once.
        /// </summary>
        /// <param name="json">A readable stream, consumed from its current position to the end using the default JSON parsing limits.</param>
        /// <param name="options">Member naming and conversion settings. Omit or pass null to use <see cref="JsonModelOptions.Default"/>.</param>
        /// <remarks>
        /// The caller owns the stream, which remains open even if construction fails.
        /// After construction, the model is independent of the stream and can be used after it is disposed.
        /// Numbers follow the same rules as <see cref="JsonModel(string, JsonModelOptions)"/>.
        /// </remarks>
        /// <example><code>
        /// using Stream json = File.OpenRead("model.json");
        /// JsonModel model = new(json);
        /// </code></example>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null or the name normalizer returns null.</exception>
        /// <exception cref="JsonException">The JSON is malformed or exceeds the default maximum depth of 64.</exception>
        /// <exception cref="ArgumentException">The root is not an object, or member names collide under the selected naming and case rules.</exception>
        /// <exception cref="OverflowException">A number overflows <see cref="double"/>.</exception>
        /// <exception cref="NotSupportedException">The stream does not support reading.</exception>
        /// <exception cref="IOException">An error occurs while reading the stream.</exception>
        /// <exception cref="ObjectDisposedException">The stream has been disposed.</exception>
        [SuppressMessage("ApiDesign", "RS0026", Justification = "String and stream inputs use the same optional model settings.")]
        [RequiresDynamicCode(c_dynamicCodeMessage)]
        [RequiresUnreferencedCode(c_unreferencedCodeMessage)]
        public JsonModel(Stream json, JsonModelOptions? options = null) => _data = JsonObject.FromStream(json, options);

        /// <summary>
        /// Gets the read-only dynamic JSON object using this model's member names and case rule.
        /// </summary>
        /// <exception cref="InvalidOperationException">This model is default-initialized.</exception>
        public dynamic JsonData => _data ?? throw new InvalidOperationException(Resources.JsonModel_Uninitialized);
    }
}
