/********************************************************************************
* AsyncFilterDelegate.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents an asynchronous named template filter.
    /// </summary>
    /// <param name="content">
    /// The filter content. Filter blocks evaluate Pug interpolations containing C# expressions;
    /// filtered includes provide literal file content.
    /// </param>
    /// <param name="arguments">The evaluated named arguments.</param>
    /// <param name="cancellationToken">The cancellation token for the current render invocation.</param>
    /// <returns>An operation producing the trusted markup to write to the rendered document.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    /// <remarks>
    /// Unlike PugJS compile-time filters, these filters run during rendering. Returned markup is trusted and written
    /// without XML escaping, so filters are responsible for handling untrusted input safely.
    /// </remarks>
    /// <example><code><![CDATA[include:markdown(breaks=true) article.md]]></code></example>
    public delegate ValueTask<string> AsyncFilterDelegate(string content, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default);
}
