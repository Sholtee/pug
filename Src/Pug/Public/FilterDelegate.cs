/********************************************************************************
* FilterDelegate.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents a named template filter.
    /// </summary>
    /// <param name="content">The fully interpolated filter body.</param>
    /// <param name="arguments">The evaluated named arguments.</param>
    /// <returns>The trusted markup to write to the rendered document.</returns>
    /// <remarks>The returned markup is written without XML escaping.</remarks>
    public delegate ValueTask<string> FilterDelegate(string content, IReadOnlyDictionary<string, object?> arguments);
}
