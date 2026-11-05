/********************************************************************************
* FilterRequest.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug
{
    /// <summary>
    /// Contains the content and evaluated arguments for a template filter invocation.
    /// </summary>
    /// <example><code><![CDATA[
    /// options = options.WithFilter("uppercase", (request, cancellationToken) =>
    ///     new ValueTask<string>(request.Content.ToUpperInvariant()));
    /// ]]></code></example>
    public sealed record FilterRequest
    {
        /// <summary>
        /// Gets the shared request with no content or arguments.
        /// </summary>
        public static FilterRequest Empty { get; } = new()
        {
            Content = string.Empty,
            Arguments = []
        };

        /// <summary>
        /// Gets or initializes the required filter content.
        /// </summary>
        /// <remarks>
        /// Filter blocks evaluate Pug interpolations containing C# expressions;
        /// filtered includes provide literal file content. Use an empty string when there is no content.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public required string Content
        {
            get;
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
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }
    }
}
