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
    /// options = options with
    /// {
    ///     Filters = options.Filters.Add("markdown", RenderMarkdownAsync)
    /// };
    /// await render(output, options);
    /// </code>
    /// </example>
    public record RenderingOptions
    {
        /// <summary>
        /// Gets the case-insensitive registry of filters available to the template.
        /// </summary>
        /// <remarks>The default registry is empty.</remarks>
        public ImmutableDictionary<string, FilterDelegate> Filters { get; init; } =
            ImmutableDictionary.Create<string, FilterDelegate>(StringComparer.OrdinalIgnoreCase);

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
}
