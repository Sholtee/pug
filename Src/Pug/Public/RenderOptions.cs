/********************************************************************************
* RenderOptions.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Pug
{
    using Properties;

    /// <summary>
    /// Provides the settings shared across template render invocations.
    /// </summary>
    /// <example>
    /// <code>
    /// RenderOptions options = RenderOptions.Default;
    /// options = options.WithFilter("markdown", RenderMarkdownAsync);
    /// await render(new RenderRequest&lt;EmptyModel&gt; { Output = output, Model = EmptyModel.Instance }, options);
    /// </code>
    /// </example>
    public sealed record RenderOptions
    {
        private static readonly ReadOnlyDictionary<string, AsyncFilterDelegate> s_emptyFilters = new
        (
            new Dictionary<string, AsyncFilterDelegate>(0, StringComparer.OrdinalIgnoreCase)
        );

        /// <summary>
        /// Gets or initializes the registry of filters available to the template.
        /// </summary>
        /// <remarks>The default registry is empty. Rendering uses the assigned dictionary and its key comparer directly.</remarks>
        /// <example>
        /// <code>
        /// RenderOptions options = new()
        /// {
        ///     Filters = new Dictionary&lt;string, AsyncFilterDelegate&gt;(StringComparer.OrdinalIgnoreCase) { ["markdown"] = RenderMarkdownAsync }
        /// };
        /// </code>
        /// </example>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        } = s_emptyFilters;

        /// <summary>
        /// Gets or initializes a value indicating whether rendered markup is indented.
        /// </summary>
        /// <remarks>
        /// The default is <see langword="false"/>. Indentation may introduce significant whitespace between elements.
        /// </remarks>
        public bool PrettyPrint { get; init; }

        /// <summary>
        /// Gets the shared default rendering settings.
        /// </summary>
        /// <remarks>
        /// The default settings have an empty, read-only filter registry and disable pretty printing.
        /// Use a <see langword="with"/> expression or the filter extension methods to create customized settings.
        /// </remarks>
        /// <example>
        /// <code>
        /// RenderOptions options = RenderOptions.Default with { PrettyPrint = true };
        /// </code>
        /// </example>
        public static RenderOptions Default { get; } = new();
    }

    /// <summary>
    /// Provides extension methods for creating rendering options with registered filters.
    /// </summary>
    public static class RenderOptionsExtensions
    {
        extension(RenderOptions options)
        {
            /// <summary>
            /// Creates a copy of the rendering options with the specified filter registered.
            /// </summary>
            /// <param name="filterName">The case-insensitive name used to invoke the filter from a template.</param>
            /// <param name="filterDelegate">The filter implementation.</param>
            /// <returns>A copy of the rendering options containing the registered filter.</returns>
            /// <remarks>
            /// The supplied filter replaces any existing registration with the same ordinal case-insensitive name.
            /// The new registry is independent of the source dictionary.
            /// </remarks>
            /// <example>
            /// <code>
            /// RenderOptions customized = options.WithFilter("markdown", CustomMarkdownAsync);
            /// </code>
            /// </example>
            /// <exception cref="ArgumentNullException"><paramref name="filterName"/> or <paramref name="filterDelegate"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">The existing registry contains a null filter name or implementation.</exception>
            public RenderOptions WithFilter(string filterName, AsyncFilterDelegate filterDelegate)
            {
                if (filterName is null)
                    throw new ArgumentNullException(nameof(filterName));

                if (filterDelegate is null)
                    throw new ArgumentNullException(nameof(filterDelegate));

                return options.WithFilters
                (
                    new KeyValuePair<string, AsyncFilterDelegate>(filterName, filterDelegate)
                );
            }

            /// <summary>
            /// Creates a copy of the rendering options with the specified filters registered.
            /// </summary>
            /// <param name="filters">The case-insensitive filter names and their implementations.</param>
            /// <returns>A copy of the rendering options containing the existing and supplied filters.</returns>
            /// <remarks>
            /// The supplied sequence is enumerated once during this call. The new registry uses ordinal
            /// case-insensitive names and is independent of both the source registry and the supplied sequence.
            /// Existing entries are copied first, then supplied entries are applied in enumeration order.
            /// For repeated case-insensitive names, the last entry wins, including when copying the existing registry.
            /// An empty sequence still creates an independent copy of the registry.
            /// </remarks>
            /// <example>
            /// <code>
            /// RenderOptions options = RenderOptions.Default
            ///     .WithFilters
            ///     (
            ///         new KeyValuePair&lt;string, AsyncFilterDelegate&gt;("markdown", RenderMarkdownAsync),
            ///         new KeyValuePair&lt;string, AsyncFilterDelegate&gt;("highlight", HighlightAsync)
            ///     );
            /// options = options.WithFilter("MARKDOWN", CustomMarkdownAsync);
            /// </code>
            /// </example>
            /// <exception cref="ArgumentNullException"><paramref name="filters"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">An existing or supplied filter entry has a null name or implementation.</exception>
            public RenderOptions WithFilters(params IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>> filters)
            {
                if (filters is null)
                    throw new ArgumentNullException(nameof(filters));

                Dictionary<string, AsyncFilterDelegate> entries = new
                (
                    options.Filters.Count + filters.Count,
                    StringComparer.OrdinalIgnoreCase
                );

                foreach (KeyValuePair<string, AsyncFilterDelegate> entry in (IEnumerable<KeyValuePair<string, AsyncFilterDelegate>>) [.. options.Filters, .. filters])
                {
                    if (entry.Key is null || entry.Value is null)
                        throw new ArgumentException(Resources.RenderOptionsExtensions_NullFilterEntry, nameof(filters));

                    entries[entry.Key] = entry.Value;
                }

                return options with
                {
                    Filters = new ReadOnlyDictionary<string, AsyncFilterDelegate>(entries)
                };
            }
        }
    }
}
