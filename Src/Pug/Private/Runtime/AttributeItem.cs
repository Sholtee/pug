/********************************************************************************
* AttributeItem.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Runtime
{
    /// <summary>
    /// Describes the state of an <see cref="AttributeItem"/>.
    /// </summary>
    [Flags]
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public enum AttributeItemFlags : byte
    {
        /// <summary>
        /// The item represents a valueless explicit attribute.
        /// </summary>
        None = 0,

        /// <summary>
        /// The explicit attribute has a value.
        /// </summary>
        HasValue = 1 << 0,

        /// <summary>
        /// The value contains an attribute spread.
        /// </summary>
        Spread = 1 << 1,

        /// <summary>
        /// Attribute values must be HTML escaped.
        /// </summary>
        MustEscape = 1 << 2
    }

    /// <summary>
    /// Represents an explicit element attribute or an attribute spread evaluated by generated code.
    /// </summary>
    /// <param name="Name">The explicit attribute name.</param>
    /// <param name="Value">The explicit attribute value or attribute-spread dictionary.</param>
    /// <param name="Flags">The item state.</param>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public readonly record struct AttributeItem(string? Name, object? Value, AttributeItemFlags Flags)
    {
        /// <summary>
        /// Creates an escaped attribute-spread item.
        /// </summary>
        /// <param name="spread">The attributes contributed by the spread.</param>
        public AttributeItem(IDictionary spread) : this(spread, true) { }

        /// <summary>
        /// Creates an attribute-spread item.
        /// </summary>
        /// <param name="spread">The attributes contributed by the spread.</param>
        /// <param name="mustEscape">Whether the contributed values must be HTML escaped.</param>
        public AttributeItem(IDictionary spread, bool mustEscape) : this
        (
            null,
            spread,
            AttributeItemFlags.Spread | (mustEscape ? AttributeItemFlags.MustEscape : AttributeItemFlags.None)
        )
        { }

        /// <summary>
        /// Creates a valueless explicit attribute item.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        public AttributeItem(string name) : this(name, null, AttributeItemFlags.None) { }

        /// <summary>
        /// Creates an escaped explicit attribute item.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        /// <param name="value">The attribute value.</param>
        public AttributeItem(string name, object? value) : this(name, value, true) { }

        /// <summary>
        /// Creates an explicit attribute item.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        /// <param name="value">The attribute value.</param>
        /// <param name="mustEscape">Whether the value must be HTML escaped.</param>
        public AttributeItem(string name, object? value, bool mustEscape) : this
        (
            name,
            value,
            AttributeItemFlags.HasValue | (mustEscape ? AttributeItemFlags.MustEscape : AttributeItemFlags.None)
        )
        { }
    }
}
