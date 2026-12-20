/********************************************************************************
* FilterProviderTypes.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

#pragma warning disable CA1034 // Public nested types exercise fully qualified provider names.

namespace Pug.Tooling.Tests
{
    using Common;

    /// <summary>Supplies real provider shapes for reflection and assembly-loading tests.</summary>
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "These types exercise public provider activation.")]
    public static class FilterProviderTypes
    {
        [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Tests deliberately reject this inaccessible provider type.")]
        internal sealed class NonPublicProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>();
        }

        public sealed class UpperProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>
            {
                ["upper"] = static request => new ValueTask<string>
                (
                    request.Content.ToUpperInvariant()
                )
            };
        }

        /// <summary>Renders an identifier unique to this provider instance.</summary>
        public sealed class InstanceProvider : IFilterProvider
        {
            public InstanceProvider()
            {
                string id = Guid.NewGuid().ToString("N");
                Filters = new Dictionary<string, AsyncFilterDelegate>
                {
                    ["instance"] = _ => new ValueTask<string>(id)
                };
            }

            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; }
        }

        public sealed class IdentityProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>
            {
                ["identity"] = static request => new ValueTask<string>(request.Content)
            };
        }

        public abstract class AbstractProvider : IFilterProvider
        {
            public abstract IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; }
        }

        public sealed class GenericProvider<T> : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>();
        }

        public sealed class PrivateConstructorProvider : IFilterProvider
        {
            private PrivateConstructorProvider() { }

            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>();
        }

        public sealed class ParameterizedProvider(string prefix) : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>
            {
                ["prefix"] = request => new ValueTask<string>(prefix + request.Content)
            };
        }

        [SuppressMessage("Performance", "CA1815:Override equals and operator equals on value types", Justification = "The provider is tested only for registration; value equality is irrelevant.")]
        public readonly struct ValueProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters => new Dictionary<string, AsyncFilterDelegate>();
        }

        public sealed class ThrowingConstructorProvider : IFilterProvider
        {
            public ThrowingConstructorProvider() => throw new InvalidOperationException("Provider construction failed.");

            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters => new Dictionary<string, AsyncFilterDelegate>();
        }

        public sealed class ThrowingRegistryProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters => throw new InvalidOperationException("Provider registry failed.");
        }

        public sealed class NullRegistryProvider : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters => null!;
        }
    }
}
