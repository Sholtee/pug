/********************************************************************************
* RenderOptions.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
    /// await render(RenderRequest.Empty with { Output = output }, options);
    /// </code>
    /// </example>
    public sealed record RenderOptions
    {
        private static readonly ReadOnlyDictionary<string, AsyncFilterDelegate> s_emptyFilters = new
        (
            new Dictionary<string, AsyncFilterDelegate>(0, StringComparer.Ordinal)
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
    /// Provides helpers for customizing <see cref="RenderOptions"/> while preserving the original settings.
    /// </summary>
    public static class RenderOptionsExtensions
    {
        #region Private
        /// <summary>Retains the name comparer for subsequent copies of a helper-created registry.</summary>
        private sealed class FilterRegistry(Dictionary<string, AsyncFilterDelegate> entries) : ReadOnlyDictionary<string, AsyncFilterDelegate>(entries)
        {
            public IEqualityComparer<string> Comparer { get; } = entries.Comparer;
        }

        private static RenderOptions CopyFilters(RenderOptions options, IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>> filters, IEqualityComparer<string>? comparer = null)
        {
            if (options is null)
                throw new ArgumentNullException(nameof(options));

            Dictionary<string, AsyncFilterDelegate> entries = new
            (
                options.Filters.Count + filters.Count,
                comparer ?? options.Filters switch
                {
                    FilterRegistry registry => registry.Comparer,
                    Dictionary<string, AsyncFilterDelegate> dictionary => dictionary.Comparer,
                    _ => StringComparer.Ordinal
                }
            );

            CopyEntries(options.Filters, nameof(options));
            CopyEntries(filters, nameof(filters));

            return options with
            {
                Filters = new FilterRegistry(entries)
            };

            void CopyEntries(IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>> source, string parameterName)
            {
                foreach (KeyValuePair<string, AsyncFilterDelegate> entry in source)
                {
                    if (entry.Key is null || entry.Value is null)
                        throw new ArgumentException(Resources.RenderOptionsExtensions_NullFilterEntry, parameterName);

                    entries[entry.Key] = entry.Value;
                }
            }
        }
        #endregion

        extension(RenderOptions options)
        {
            /// <summary>
            /// Copies the current filter registry using the specified name comparer for lookup and subsequent registrations.
            /// </summary>
            /// <param name="comparer">The comparer for filter names. Use <see cref="StringComparer.OrdinalIgnoreCase"/> to ignore case.</param>
            /// <returns>A copy of the rendering options with an independent filter registry.</returns>
            /// <remarks>When names compare equal, the copy keeps the first spelling and the last implementation in enumeration order.</remarks>
            /// <example><code>
            /// RenderOptions options = RenderOptions.Default.WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
            ///     .WithFilter("markdown", RenderMarkdownAsync);
            /// </code></example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="comparer"/> is null.</exception>
            /// <exception cref="ArgumentException">The existing registry contains a null filter name or implementation.</exception>
            public RenderOptions WithFilterNameComparer(StringComparer comparer) => CopyFilters
            (
                options,
                [],
                comparer ?? throw new ArgumentNullException(nameof(comparer))
            );

            /// <summary>
            /// Creates a copy of the rendering options with the specified filter registered.
            /// </summary>
            /// <param name="filterName">The name used to invoke the filter from a template.</param>
            /// <param name="filterDelegate">The filter implementation.</param>
            /// <returns>A copy of the rendering options containing the registered filter.</returns>
            /// <remarks>
            /// The supplied filter replaces any existing registration with an equal name under the rules of <see cref="WithFilters"/>.
            /// The new registry is independent of the source dictionary.
            /// </remarks>
            /// <example>
            /// <code>
            /// RenderOptions customized = options.WithFilter("markdown", CustomMarkdownAsync);
            /// </code>
            /// </example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/>, <paramref name="filterName"/>, or <paramref name="filterDelegate"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">The existing registry contains a null filter name or implementation.</exception>
            public RenderOptions WithFilter(string filterName, AsyncFilterDelegate filterDelegate) => options.WithFilters
            (
                new KeyValuePair<string, AsyncFilterDelegate>
                (
                    filterName ?? throw new ArgumentNullException(nameof(filterName)),
                    filterDelegate ?? throw new ArgumentNullException(nameof(filterDelegate))
                )
            );

            /// <summary>
            /// Creates a copy of the rendering options with the specified filters registered.
            /// </summary>
            /// <param name="filters">The filter names and their implementations.</param>
            /// <returns>A copy of the rendering options containing the existing and supplied filters.</returns>
            /// <remarks>
            /// The supplied sequence is enumerated once during this call. The new registry is independent of the source registry and the supplied sequence.
            /// The copy retains the comparer of a helper-created registry or an assigned <see cref="Dictionary{TKey, TValue}"/>.
            /// Other registries use <see cref="StringComparer.Ordinal"/>. Use <see cref="WithFilterNameComparer"/> to select a comparer explicitly.
            /// Existing entries are copied first, then supplied entries are applied in enumeration order.
            /// For equal names, the copy keeps the first spelling and the last implementation, including when copying the existing registry.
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
            /// options = options.WithFilter("markdown", CustomMarkdownAsync);
            /// </code>
            /// </example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="filters"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">An existing or supplied filter entry has a null name or implementation.</exception>
            public RenderOptions WithFilters(params IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>> filters) => CopyFilters
            (
                options,
                filters ?? throw new ArgumentNullException(nameof(filters))
            );
        }
    }
}
