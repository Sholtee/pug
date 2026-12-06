/********************************************************************************
* IFilterProvider.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/

using System.Collections.Generic;

namespace Pug.Tooling.Common
{
    /// <summary>
    /// Supplies named filters for template rendering.
    /// </summary>
    /// <remarks>
    /// Providers must be non-generic. Applications can register an existing instance with
    /// <see cref="FilterProviderExtensions.WithFilterProvider(RenderOptions, IFilterProvider)"/>.
    /// Reflection-based registration and pugc require a public, concrete class with a public parameterless constructor.
    /// The pugc command selects a type explicitly and creates it once per batch.
    /// Its filter names are case-sensitive and must be unique across selected providers.
    /// Library registration follows the comparer and replacement rules of <see cref="RenderOptionsExtensions.WithFilters"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// public sealed class TextFilters : IFilterProvider
    /// {
    ///     public IReadOnlyDictionary&lt;string, AsyncFilterDelegate&gt; Filters { get; } =
    ///         new Dictionary&lt;string, AsyncFilterDelegate&gt;
    ///         {
    ///             ["upper"] = request =&gt; new ValueTask&lt;string&gt;(request.Content.ToUpperInvariant())
    ///         };
    /// }
    /// </code>
    /// </example>
    public interface IFilterProvider
    {
        /// <summary>
        /// Gets the filters to register for filter blocks and filtered includes.
        /// </summary>
        IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; }
    }
}
