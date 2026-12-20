/********************************************************************************
* Attribute.cs                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Pug.Runtime
{
    /// <summary>
    /// Creates attribute items for generated render methods.
    /// </summary>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Public accessibility is required by generated code.")]
    public static partial class Attribute
    {
        /// <summary>
        /// Creates a valueless attribute item.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AttributeItem Item(string name) => new(name, null, AttributeItemFlags.None);

        /// <summary>
        /// Creates an attribute item with an explicit value.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        /// <param name="value">The attribute value. A null value omits the attribute.</param>
        /// <param name="mustEscape">Whether the value must be HTML escaped.</param>
        /// <example><code>Attribute.Item("title", "Save &amp; close")</code></example>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AttributeItem Item(string name, object? value, bool mustEscape = true) => new
        (
            name,
            value,
            AttributeItemFlags.HasValue | (mustEscape ? AttributeItemFlags.MustEscape : AttributeItemFlags.None)
        );
    }
}
