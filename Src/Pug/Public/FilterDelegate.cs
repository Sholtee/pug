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
    /// <param name="content">The fully interpolated filter body, or the literal file contents captured by a filtered include.</param>
    /// <param name="arguments">The evaluated named arguments.</param>
    /// <returns>The trusted markup to write to the rendered document.</returns>
    /// <remarks>
    /// Filters run during rendering. Filtered includes read their files during compilation and pass
    /// that captured text without Pug interpolation. The returned markup is written without XML escaping.
    /// </remarks>
    /// <example><code><![CDATA[include:markdown(breaks=true) article.md]]></code></example>
    public delegate ValueTask<string> FilterDelegate(string content, IReadOnlyDictionary<string, object?> arguments);
}
