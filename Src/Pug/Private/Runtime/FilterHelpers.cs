/********************************************************************************
* FilterHelpers.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Threading.Tasks;

namespace Pug.Runtime
{
    using Properties;

    /// <summary>
    /// Provides runtime operations used by generated filter code.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public static class FilterHelpers
    {
        private static readonly IReadOnlyDictionary<string, object?> s_noArguments = new Dictionary<string, object?>(0);

        private static async ValueTask WriteAsync(HtmlWriter htmlWriter, IReadOnlyDictionary<string, AsyncFilterDelegate> filters, string name, string content, IReadOnlyDictionary<string, object?> arguments)
        {
            if (!filters.TryGetValue(name, out AsyncFilterDelegate? filter))
                throw new KeyNotFoundException(string.Format(Resources.Culture, Resources.FilterHelpers_FilterNotFound, name));

            htmlWriter.WriteRaw(await filter(content, arguments, htmlWriter.CancellationToken).ConfigureAwait(false));
        }

        /// <summary>
        /// Builds a filter body and its named arguments, invokes the registered filter, and writes its trusted result.
        /// </summary>
        /// <param name="htmlWriter">The writer receiving the trusted filter result.</param>
        /// <param name="filters">The filters available to the template.</param>
        /// <param name="name">The registered filter name.</param>
        /// <param name="content">The filter body segments in document order.</param>
        /// <param name="arguments">The evaluated named arguments in source order.</param>
        /// <returns>A task representing the asynchronous filter invocation and write.</returns>
        /// <exception cref="KeyNotFoundException"><paramref name="name"/> is not registered.</exception>
        /// <exception cref="OperationCanceledException">The writer's invocation token is canceled.</exception>
        public static ValueTask WriteAsync(HtmlWriter htmlWriter, IReadOnlyDictionary<string, AsyncFilterDelegate> filters, string name, object?[] content, KeyValuePair<string, object?>[] arguments)
        {
            StringBuilder contentBuilder = new();

            for (int i = 0; i < content.Length; i++)
                contentBuilder.Append(content[i]);

            Dictionary<string, object?> argumentDictionary = new(arguments.Length);

            for (int i = 0; i < arguments.Length; i++)
                argumentDictionary[arguments[i].Key] = arguments[i].Value;

            return WriteAsync(htmlWriter, filters, name, contentBuilder.ToString(), argumentDictionary);
        }

        /// <summary>
        /// Invokes a registered filter without body content or named arguments and writes its trusted result.
        /// </summary>
        /// <param name="htmlWriter">The writer receiving the trusted filter result.</param>
        /// <param name="filters">The filters available to the template.</param>
        /// <param name="name">The registered filter name.</param>
        /// <returns>A task representing the asynchronous filter invocation and write.</returns>
        /// <exception cref="KeyNotFoundException"><paramref name="name"/> is not registered.</exception>
        /// <exception cref="OperationCanceledException">The writer's invocation token is canceled.</exception>
        public static ValueTask WriteAsync(HtmlWriter htmlWriter, IReadOnlyDictionary<string, AsyncFilterDelegate> filters, string name) =>
            WriteAsync(htmlWriter, filters, name, string.Empty, s_noArguments);
    }
}
