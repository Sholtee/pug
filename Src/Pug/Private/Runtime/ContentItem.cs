/********************************************************************************
* ContentItem.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a content value together with its HTML-escaping requirement.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public readonly record struct ContentItem(object? Value, bool MustEscape)
    {
        /// <summary>
        /// Creates a content item whose value must be HTML escaped.
        /// </summary>
        /// <param name="value">The content value.</param>
        /// <returns>The escaped content item.</returns>
        public static ContentItem Escaped(object? value) => new(value, true);

        /// <summary>
        /// Creates a content item containing trusted markup that must not be HTML escaped.
        /// </summary>
        /// <param name="value">The trusted content value.</param>
        /// <returns>The trusted content item.</returns>
        public static ContentItem Trusted(object? value) => new(value, false);

        /// <summary>
        /// Wraps a string as escaped content.
        /// </summary>
        /// <param name="value">The content value.</param>
        /// <remarks>
        /// This conversion cannot accept <see cref="object"/> because C# prohibits user-defined conversions between
        /// a type and its base type (CS0553). Use <see cref="Escaped(object?)"/> for arbitrary values.
        /// </remarks>
        public static implicit operator ContentItem(string? value) => Escaped(value);
    }
}
