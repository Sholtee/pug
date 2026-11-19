/********************************************************************************
* JsonModelOptions.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug
{
    using Runtime;

    /// <summary>
    /// Controls how a <see cref="JsonModel"/> names its members and matches case throughout the JSON tree.
    /// </summary>
    /// <example><code>
    /// JsonModelOptions options = JsonModelOptions.Default with { IgnoreCase = false };
    /// JsonModel model = new("""{"Day":"Monday"}""", options);
    /// DayOfWeek day = model.JsonData.Day;
    /// </code></example>
    public sealed record JsonModelOptions
    {
        /// <summary>
        /// Gets or initializes whether member lookup and conversion of JSON strings to enum names ignore case.
        /// </summary>
        /// <remarks>Defaults to <see langword="true"/>. Member names use ordinal comparison.</remarks>
        public bool IgnoreCase { get; init; } = true;

        /// <summary>
        /// Gets or initializes the function that maps each JSON property name to its stored member name.
        /// </summary>
        /// <remarks>
        /// The function runs once per property during construction. It must return a non-null string.
        /// Return a C# identifier spelling to support dynamic member access. Enumeration exposes the returned
        /// name verbatim. Names within an object must be distinct under <see cref="IgnoreCase"/>.
        /// The default maps JSON names such as <c>first-name</c> and <c>123</c> to <c>first_name</c> and <c>_123</c>.
        /// </remarks>
        /// <example><code>
        /// JsonModelOptions options = new() { NameNormalizer = name => name == "first-name" ? "FirstName" : JsonModelOptions.Default.NameNormalizer(name) };
        /// </code></example>
        /// <exception cref="ArgumentNullException">The assigned function is null.</exception>
        public Func<string, string> NameNormalizer
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        } = JsonObject.NormalizeName;

        /// <summary>
        /// Gets the shared defaults for case-insensitive matching and C# member names.
        /// </summary>
        public static JsonModelOptions Default { get; } = new();
    }
}
