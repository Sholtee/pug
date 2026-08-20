/********************************************************************************
* AttributeItem.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an explicit element attribute or an attribute spread evaluated by generated code.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public readonly record struct AttributeItem
    {
        internal string? Name { get; }

        internal object? Value { get; }

        internal bool HasValue { get; }

        internal IDictionary? Spread { get; }

        internal bool MustEscape { get; }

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
        public AttributeItem(IDictionary spread, bool mustEscape)
        {
            Spread = spread;
            MustEscape = mustEscape;
        }

        /// <summary>
        /// Creates a valueless explicit attribute item.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        public AttributeItem(string name)
        {
            Name = name;
        }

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
        public AttributeItem(string name, object? value, bool mustEscape)
        {
            Name = name;
            Value = value;
            HasValue = true;
            MustEscape = mustEscape;
        }
    }
}
