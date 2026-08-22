/********************************************************************************
* MixinBlock.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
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
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public readonly record struct MixinBlock(Func<ValueTask> Callback)
    {
        /// <summary>
        /// Determines whether a caller supplied content for <paramref name="block"/>.
        /// </summary>
        public static implicit operator bool(MixinBlock block) => block.Callback is not null;

        /// <summary>
        /// Gets an awaiter for the supplied caller content.
        /// </summary>
        public ValueTaskAwaiter GetAwaiter() => Callback().GetAwaiter();
    }
}
