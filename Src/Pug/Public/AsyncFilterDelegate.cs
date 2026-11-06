/********************************************************************************
* AsyncFilterDelegate.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents an asynchronous named template filter.
    /// </summary>
    /// <param name="request">The filter content, evaluated named arguments, and render cancellation token.</param>
    /// <returns>An operation producing the trusted markup to write to the rendered document.</returns>
    /// <exception cref="OperationCanceledException">The render token is canceled.</exception>
    /// <remarks>
    /// Unlike PugJS compile-time filters, these filters run during rendering. Returned markup is trusted and written
    /// without XML escaping, so filters are responsible for handling untrusted input safely.
    /// </remarks>
    /// <example><code><![CDATA[include:markdown(breaks=true) article.md]]></code></example>
    public delegate ValueTask<string> AsyncFilterDelegate(FilterRequest request);
}
