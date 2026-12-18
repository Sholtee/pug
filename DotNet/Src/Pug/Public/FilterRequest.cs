/********************************************************************************
* FilterRequest.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;

namespace Pug
{
    /// <summary>
    /// Contains the content and evaluated arguments for a template filter invocation.
    /// </summary>
    /// <remarks>
    /// Set the required content and arguments in an object initializer. The cancellation token is optional.
    /// The default value and <see cref="Empty"/> contain empty content and arguments.
    /// </remarks>
    /// <example><code><![CDATA[
    /// options = options.WithFilter("uppercase", request =>
    ///     new ValueTask<string>(request.Content.ToUpperInvariant()));
    /// ]]></code></example>
    public readonly struct FilterRequest
    {
        /// <summary>
        /// Gets the default request with no content or arguments.
        /// </summary>
        public static FilterRequest Empty => default;

        /// <summary>
        /// Gets or initializes the required filter content.
        /// </summary>
        /// <remarks>
        /// Filter blocks evaluate C# expressions and render interpolated tags as HTML.
        /// Filtered includes provide literal file content. Use an empty string when there is no content.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public required string Content
        {
            get => field ?? string.Empty;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Gets or initializes the required list of evaluated named arguments in source order.
        /// </summary>
        /// <remarks>
        /// Use an empty list when there are no arguments. Repeated names are preserved; the filter decides how to handle them.
        /// A valueless argument has the Boolean value <see langword="true"/>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public required IReadOnlyList<KeyValuePair<string, object?>> Arguments
        {
            get => field ?? [];
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Gets or initializes the cancellation token for the render invoking the filter.
        /// </summary>
        public CancellationToken CancellationToken { get; init; }
    }
}
