/********************************************************************************
* FilterProvider.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Pug
{
    using Properties;

    /// <summary>
    /// Creates explicitly selected filter providers for hosts that manage their registration.
    /// </summary>
    public static class FilterProvider
    {
        /// <summary>
        /// Creates a filter provider without reading or copying its filter registry.
        /// </summary>
        /// <param name="providerType">A public, concrete, non-generic class implementing <see cref="IFilterProvider"/> with a public parameterless constructor.</param>
        /// <returns>A new provider instance owned by the caller.</returns>
        /// <remarks>
        /// Both open and closed generic types are unsupported. The caller controls the provider's lifetime and registration policy.
        /// Exceptions thrown by the provider's constructor propagate to the caller.
        /// This factory supports trimming and Native AOT when the provider is compatible. The type parameter preserves its public parameterless constructor.
        /// </remarks>
        /// <example><code>
        /// IFilterProvider provider = FilterProvider.Create(typeof(TextFilters));
        /// RenderOptions options = RenderOptions.Default.WithFilterProvider(provider);
        /// </code></example>
        /// <exception cref="ArgumentNullException"><paramref name="providerType"/> is null.</exception>
        /// <exception cref="ArgumentException">The type does not meet the provider requirements.</exception>
        public static IFilterProvider Create([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type providerType)
        {
            if (providerType is null)
                throw new ArgumentNullException(nameof(providerType));

            if
            (
                providerType is not { IsClass: true, IsVisible: true, IsAbstract: false, IsGenericType: false } ||
                !typeof(IFilterProvider).IsAssignableFrom(providerType) || providerType.GetConstructor(Type.EmptyTypes) is not { } ctor
            )
                throw new ArgumentException(Resources.RenderOptionsExtensions_InvalidFilterProviderType, nameof(providerType));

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
    }
}
