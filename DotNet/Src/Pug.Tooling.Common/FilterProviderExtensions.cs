/********************************************************************************
* FilterProviderExtensions.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Pug.Tooling.Common
{
    using Properties;

    /// <summary>Extends <see cref="RenderOptions"/> to integrate filters from an <see cref="IFilterProvider"/>.</summary>
    public static class FilterProviderExtensions
    {
        /// <summary>Constructs the selected provider and propagates its constructor exceptions to the caller.</summary>
        internal static IFilterProvider CreateProvider(Type providerType)
        {
            if (providerType is null)
                throw new ArgumentNullException(nameof(providerType));

            if
            (
                providerType is not { IsClass: true, IsVisible: true, IsAbstract: false, IsGenericType: false } ||
                !typeof(IFilterProvider).IsAssignableFrom(providerType) || providerType.GetConstructor(Type.EmptyTypes) is not { } ctor
            )
                throw new ArgumentException(Resources.InvalidFilterProviderType, nameof(providerType));

            try
            {
                return (IFilterProvider) ctor.Invoke(null);
            }
            catch (TargetInvocationException error) when (error.InnerException is { } inner)
            {
                ExceptionDispatchInfo
                    .Capture(inner)
                    .Throw();
                return null!;
            }
        }

        extension(RenderOptions options)
        {
            /// <summary>
            /// Creates a copy of the rendering options with the supplied provider's filters registered.
            /// </summary>
            /// <param name="provider">The non-generic provider instance.</param>
            /// <returns>A copy of the rendering options containing the provider's filters.</returns>
            /// <remarks>
            /// It reads the provider's registry once and copies it using the comparer and replacement rules of <see cref="RenderOptionsExtensions.WithFilters"/>.
            /// The caller owns the provider and any resources used by its delegates.
            /// </remarks>
            /// <example><code>
            /// RenderOptions options = RenderOptions.Default.WithFilterProvider(new TextFilters());
            /// </code></example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="provider"/> is null.</exception>
            /// <exception cref="ArgumentException">The provider's type is generic, its registry is null, or an existing or supplied entry has a null name or implementation.</exception>
            public RenderOptions WithFilterProvider(IFilterProvider provider)
            {
                if (provider is null)
                    throw new ArgumentNullException(nameof(provider));

                if (provider.GetType().IsGenericType)
                    throw new ArgumentException(Resources.GenericFilterProvider, nameof(provider));

                return options.WithFilters
                (
                    provider.Filters ?? throw new ArgumentException(Resources.NullProviderFilters, nameof(provider))
                );
            }

            /// <summary>
            /// Creates a provider of the specified type and registers its filters in a copy of the rendering options.
            /// </summary>
            /// <param name="providerType">A public, concrete, non-generic class implementing <see cref="IFilterProvider"/> with a public parameterless constructor.</param>
            /// <returns>A copy of the rendering options containing the provider's filters.</returns>
            /// <remarks>
            /// The provider is constructed once per call. To manage its lifetime, construct the provider and register the instance.
            /// Filter registration follows <see cref="FilterProviderExtensions.WithFilterProvider(RenderOptions, IFilterProvider)"/>.
            /// Exceptions thrown by the provider's constructor propagate to the caller.
            /// </remarks>
            /// <example><code>
            /// RenderOptions options = RenderOptions.Default.WithFilterProvider(typeof(TextFilters));
            /// </code></example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="providerType"/> is null.</exception>
            /// <exception cref="ArgumentException">The type does not meet the provider requirements, its registry is null, or an existing or supplied entry has a null name or implementation.</exception>
            public RenderOptions WithFilterProvider(Type providerType) => options.WithFilterProvider
            (
                CreateProvider(providerType)
            );

            /// <summary>
            /// Resolves an assembly-qualified provider type name and registers its filters in a copy of the rendering options.
            /// </summary>
            /// <param name="assemblyQualifiedTypeName">The provider's fully qualified type name followed by its assembly name.</param>
            /// <returns>A copy of the rendering options containing the provider's filters.</returns>
            /// <remarks>
            /// Resolution uses the runtime's assembly search rules; the assembly name is not a file path.
            /// The type must meet the requirements of <see cref="FilterProviderExtensions.WithFilterProvider(RenderOptions, Type)"/>.
            /// Exceptions thrown by the provider's constructor propagate to the caller.
            /// </remarks>
            /// <example><code>
            /// RenderOptions options = RenderOptions.Default.WithFilterProvider("Acme.TextFilters, Acme.Filters");
            /// </code></example>
            /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="assemblyQualifiedTypeName"/> is null.</exception>
            /// <exception cref="ArgumentException">The type name is invalid, the type does not meet the provider requirements, or its filter registry is invalid.</exception>
            /// <exception cref="TypeLoadException">The provider type cannot be found.</exception>
            /// <exception cref="System.IO.FileNotFoundException">The provider's assembly cannot be found.</exception>
            public RenderOptions WithFilterProvider(string assemblyQualifiedTypeName) => options.WithFilterProvider
            (
                Type.GetType
                (
                    assemblyQualifiedTypeName ?? throw new ArgumentNullException(nameof(assemblyQualifiedTypeName)),
                    throwOnError: true
                )!
            );
        }
    }
}
