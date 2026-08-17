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
    /// Provides the strongly typed data and named filters used to render a template.
    /// </summary>
    /// <typeparam name="TData">The template data type.</typeparam>
    /// <param name="data">The template data object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    public sealed class Options<TData>(TData data) where TData : notnull
    {
        /// <summary>
        /// Gets the template data object.
        /// </summary>
        /// <remarks>
        /// Generated render code exposes referenced public readable instance properties as statically typed locals.
        /// </remarks>
        public TData Data { get; } = data is null ? throw new ArgumentNullException(nameof(data)) : data;

        /// <summary>
        /// Gets the case-insensitive registry of filters available to the template.
        /// </summary>
        /// <remarks>Configure this registry before rendering. Concurrent mutations are not supported.</remarks>
        public Dictionary<string, FilterDelegate> Filters { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
