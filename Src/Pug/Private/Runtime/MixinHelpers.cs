/********************************************************************************
* MixinHelpers.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

namespace Pug.Internals
{
    /// <summary>
    /// Provides runtime values used by generated mixin code.
    /// </summary>
    public static class MixinHelpers
    {
        /// <summary>
        /// Gets the stable callback used when a mixin call has no nested content.
        /// </summary>
        /// <remarks>The callback completes synchronously without producing output.</remarks>
        public static Func<ValueTask> NoContent { get; } = static () => default;
    }
}
