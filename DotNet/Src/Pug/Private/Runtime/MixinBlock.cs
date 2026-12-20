/********************************************************************************
* MixinBlock.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Pug.Runtime
{
    /// <summary>
    /// Represents the optional content supplied by a mixin caller.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A caller block has two roles in generated mixin code: its value indicates whether the caller supplied nested
    /// content, and awaiting it renders that content asynchronously. This wrapper combines those roles so
    /// <see langword="default"/> can represent missing content, <c>if (block)</c> can test for content, and
    /// <c>await block</c> can render it. Without the wrapper, generated code would need a separate presence value and
    /// callback, or special-case every test and invocation of the Pug <c>block</c> keyword.
    /// </para>
    /// <para>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </para>
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public readonly record struct MixinBlock(Func<ValueTask> Callback)
    {
        /// <summary>
        /// Determines whether a caller supplied content for <paramref name="block"/>.
        /// </summary>
        public static implicit operator bool(MixinBlock block) => block.Callback is not null;

        /// <summary>
        /// Gets an awaiter for the supplied caller content, or completes immediately when no content was supplied.
        /// </summary>
        public ValueTaskAwaiter GetAwaiter() => (Callback?.Invoke() ?? default).GetAwaiter();
    }
}
