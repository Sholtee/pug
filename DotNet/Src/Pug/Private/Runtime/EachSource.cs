/********************************************************************************
* EachSource.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Runtime
{
    /// <summary>
    /// Keeps the element and key types of a generated <c>each</c> loop statically bound.
    /// </summary>
    /// <remarks>
    /// Passing a <c>dynamic</c> collection directly to <c>Each&lt;T&gt;</c> makes the result dynamic too.
    /// A constructor call still has a known result type, so <c>new EachSource(items).Each&lt;T&gt;()</c>
    /// lets Roslyn infer the loop variables from a single occurrence of each declared type.
    /// Repeating the types in generated declarations would report the same error several times.
    /// <para>
    /// This type is public so generated code can access it. It is an implementation detail outside
    /// the supported public API.
    /// </para>
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public readonly struct EachSource(IEnumerable source)
    {
        /// <summary>
        /// Enumerates the values of the source.
        /// </summary>
        public IEnumerable<TValue> Each<TValue>() => source.Each<TValue>();

        /// <summary>
        /// Enumerates the values of the source with their keys or indexes.
        /// </summary>
        public IEnumerable<KeyValuePair<TKey, TValue>> Each<TKey, TValue>() => source.Each<TKey, TValue>();
    }
}
