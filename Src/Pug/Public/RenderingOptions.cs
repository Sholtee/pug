/********************************************************************************
* RenderingOptions.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;

namespace Pug
{
    /// <summary>
    /// Provides the settings used to render a template without model data.
    /// </summary>
    /// <example>
    /// <code>
    /// RenderingOptions options = new();
    /// options = options.WithFilter("markdown", RenderMarkdownAsync);
    /// await render(output, options);
    /// </code>
    /// </example>
    public record RenderingOptions
    {
        /// <summary>
        /// Gets the case-insensitive registry of filters available to the template.
        /// </summary>
        /// <remarks>The default registry is empty.</remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public ImmutableDictionary<string, AsyncFilterDelegate> Filters
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        } = ImmutableDictionary.Create<string, AsyncFilterDelegate>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or initializes a value indicating whether rendered markup is indented.
        /// </summary>
        /// <remarks>
        /// The default is <see langword="false"/>. Indentation may introduce significant whitespace between elements.
        /// </remarks>
        public bool PrettyPrint { get; init; }
    }

    /// <summary>
    /// Provides the strongly typed model and settings used to render a template.
    /// </summary>
    /// <typeparam name="TModel">The template model type.</typeparam>
    /// <example>
    /// <code>
    /// await render(output, new RenderingOptions&lt;PageData&gt; { Model = data });
    /// </code>
    /// </example>
    public sealed record RenderingOptions<TModel> : RenderingOptions where TModel : notnull
    {
        /// <summary>
        /// Gets or initializes the template model.
        /// </summary>
        /// <remarks>
        /// Generated render code exposes all public readable instance properties as statically typed locals.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public required TModel Model
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }
    }

    /// <summary>
    /// Provides extension methods for creating rendering options with registered filters.
    /// </summary>
    public static class RenderingOptionsExtensions
    {
        extension<TOptions>(TOptions options) where TOptions : RenderingOptions
        {
            /// <summary>
            /// Creates a copy of the rendering options with the specified filter registered.
            /// </summary>
            /// <param name="filterName">The case-insensitive name used to invoke the filter from a template.</param>
            /// <param name="filterDelegate">The filter implementation.</param>
            /// <returns>A copy of the rendering options containing the registered filter.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="filterName"/> or <paramref name="filterDelegate"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">A filter with the same name and a different implementation is already registered.</exception>
            public TOptions WithFilter(string filterName, AsyncFilterDelegate filterDelegate)
            {
                return options with
                {
                    Filters = options.Filters.Add
                    (
                        filterName ?? throw new ArgumentNullException(nameof(filterName)),
                        filterDelegate ?? throw new ArgumentNullException(nameof(filterDelegate))
                    )
                };
            }
        }
    }
}
