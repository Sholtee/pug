/********************************************************************************
* MixinHelpers.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

#pragma warning disable RS0016 // Pug.Internals members are not public API; public accessibility is required by generated code.

namespace Pug.Internals
{
    /// <summary>
    /// Provides runtime values used by generated mixin code.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    public static class MixinHelpers
    {
        /// <summary>
        /// Gets the stable callback used when a mixin call has no nested content.
        /// </summary>
        /// <remarks>The callback completes synchronously without producing output.</remarks>
        public static Func<ValueTask> NoContent { get; } = static () => default;
    }
}

#pragma warning restore RS0016
