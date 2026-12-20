/********************************************************************************
* FilterHelpers.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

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
        private static async ValueTask WriteAsync(HtmlWriter htmlWriter, IReadOnlyDictionary<string, AsyncFilterDelegate> filters, string name, FilterRequest request)
        {
            if (!filters.TryGetValue(name, out AsyncFilterDelegate? filter))
                throw new KeyNotFoundException
                (
                    string.Format(Resources.Culture, Resources.FilterHelpers_FilterNotFound, name)
                );

            htmlWriter.WriteRaw
            (
                await filter(request).ConfigureAwait(false)
            );
        }

        /// <summary>
        /// Renders an interpolated tag to a filter content segment without writing to the document.
        /// </summary>
        /// <param name="render">Writes the tag and its contents to the supplied writer.</param>
        /// <param name="options">The render options that control indentation.</param>
        /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
        /// <returns>The rendered HTML for this tag.</returns>
        public static async ValueTask<string> RenderAsync(Func<HtmlWriter, ValueTask> render, RenderOptions options, CancellationToken cancellationToken)
        {
            using MemoryStream buffer = new();
            using (HtmlWriter writer = new(buffer, cancellationToken))
            {
                writer.Formatting = options.PrettyPrint ? Formatting.Indented : Formatting.None;

                try
                {
                    await render(writer).ConfigureAwait(false);
                }
                catch
                {
                    writer.Abort();
                    throw;
                }
            }

            return buffer.ToUtf8String();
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
        public static ValueTask WriteAsync
        (
            HtmlWriter htmlWriter,
            IReadOnlyDictionary<string, AsyncFilterDelegate> filters,
            string name,
            IReadOnlyList<object?> content,
            IReadOnlyList<KeyValuePair<string, object?>> arguments
        ) =>
            WriteAsync
            (
                htmlWriter,
                filters,
                name,
                new FilterRequest
                {
                    Content = string.Concat(content),
                    Arguments = arguments,
                    CancellationToken = htmlWriter.CancellationToken
                }
            );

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
            WriteAsync
            (
                htmlWriter,
                filters,
                name,
                FilterRequest.Empty with { CancellationToken = htmlWriter.CancellationToken }
            );
    }
}
