/********************************************************************************
* Options.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug
{
    /// <summary>
    /// Provides the settings used to render a template without model data.
    /// </summary>
    /// <example>
    /// <code>
    /// Options options = new();
    /// options.Filters["markdown"] = RenderMarkdownAsync;
    /// await render(output, options);
    /// </code>
    /// </example>
    public class Options
    {
        internal Options(Dictionary<string, FilterDelegate> filters) => Filters = filters;

        /// <summary>
        /// Creates render options with an empty filter registry.
        /// </summary>
        public Options() : this(new Dictionary<string, FilterDelegate>(StringComparer.OrdinalIgnoreCase)) { }

        /// <summary>
        /// Gets the case-insensitive registry of filters available to the template.
        /// </summary>
        /// <remarks>Configure this registry before rendering. Concurrent mutations are not supported.</remarks>
        public Dictionary<string, FilterDelegate> Filters { get; }

        /// <summary>
        /// Gets or sets a value indicating whether rendered markup is indented.
        /// </summary>
        /// <remarks>
        /// The default is <see langword="false"/>. Indentation may introduce significant whitespace between elements.
        /// </remarks>
        public bool PrettyPrint { get; set; }
    }

    /// <summary>
    /// Provides the strongly typed data and named filters used to render a template.
    /// </summary>
    /// <typeparam name="TData">The template data type.</typeparam>
    /// <example>
    /// <code>
    /// await render(output, new Options&lt;PageData&gt;(data));
    /// </code>
    /// </example>
    public sealed class Options<TData> : Options where TData : notnull
    {
        internal Options(TData data, Options options) : base(options.Filters)
        {
            Data = data;
            PrettyPrint = options.PrettyPrint;
        }

        /// <summary>
        /// Creates render options containing the template data and an empty filter registry.
        /// </summary>
        /// <param name="data">The template data object.</param>
        /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
        public Options(TData data) => Data = data ?? throw new ArgumentNullException(nameof(data));

        /// <summary>
        /// Gets the template data object.
        /// </summary>
        /// <remarks>
        /// Generated render code exposes all public readable instance properties as statically typed locals.
        /// </remarks>
        public TData Data { get; }
    }
}
