/********************************************************************************
* FilterProviders.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
#if NETCOREAPP3_1_OR_GREATER
using System.Runtime.Loader;
#endif
using System.Threading;

namespace Pug.Tooling.Common
{
    using Properties;

    /// <summary>Resolves explicitly selected provider types, reuses their assembly contexts, and rejects duplicate filter names.</summary>
    internal static class FilterProviders
    {
        #region Private
#if NETCOREAPP3_1_OR_GREATER
        private static readonly Func<string, Assembly> s_defaultAssemblyLoader = static path => new ProviderContext(path).LoadFromAssemblyPath(path);

        /// <summary>
        /// Resolves each provider assembly's private managed and native dependencies so providers can use
        /// different versions of the same managed library. The host and providers share
        /// <see cref="IFilterProvider"/> and <see cref="AsyncFilterDelegate"/> across load contexts.
        /// </summary>
        private sealed class ProviderContext(string path) : AssemblyLoadContext
        {
            // Each type identifies a host assembly to reuse. Loading a provider's private copy
            // would give its IFilterProvider interface or its AsyncFilterDelegate a different type identity.
            private static readonly IReadOnlyCollection<Type> s_sharedContractTypes =
            [
                typeof(IFilterProvider),
                typeof(AsyncFilterDelegate)
            ];

            private readonly AssemblyDependencyResolver _resolver = new(path);

            protected override Assembly? Load(AssemblyName assemblyName)
            {
                foreach (Type type in s_sharedContractTypes)
                {
                    Assembly declaringAssembly = type.Assembly;
                    if (AssemblyName.ReferenceMatchesDefinition(assemblyName, declaringAssembly.GetName()))
                        return declaringAssembly;
                }

                return _resolver.ResolveAssemblyToPath(assemblyName) is not { } dependency
                    ? null
                    : LoadFromAssemblyPath(dependency);
            }

            protected override IntPtr LoadUnmanagedDll(string unmanagedDllName) => _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is not { } dependency
                ? IntPtr.Zero
                : LoadUnmanagedDllFromPath(dependency);
        }
#endif

        /// <summary>Extracts the assembly path and provider type name from a specification.</summary>
        private static (string AssemblyPath, string TypeName) ParseSpecification(string? specification)
        {
            // Provider types are non-generic, so the final comma separates the type from a path that may contain commas.
            int separator = specification?.LastIndexOf(',') ?? -1;
            if (separator < 0)
                throw new InvalidOperationException(Resources.InvalidProviderSpecification);

            ReadOnlySpan<char>
                assemblyPath = specification
                    .AsSpan(0, separator)
                    .Trim(),
                typeName = specification
                    .AsSpan(separator + 1)
                    .Trim();

            if (assemblyPath.Length is 0 || typeName.Length is 0)
                throw new InvalidOperationException(Resources.InvalidProviderSpecification);

            return (assemblyPath.ToString(), typeName.ToString());
        }
        #endregion

        /// <summary>Loads a provider assembly from its absolute path.</summary>
        /// <remarks>.NET Standard throws <see cref="NotSupportedException"/>. On .NET 10 each provider assembly has its own dependency load context.</remarks>
        public static Func<string, Assembly> DefaultAssemblyLoader =>
#if NETCOREAPP3_1_OR_GREATER
            s_defaultAssemblyLoader;
#else
            throw new NotImplementedException();
#endif

        public static IReadOnlyDictionary<string, AsyncFilterDelegate> Load(IEnumerable<string> specifications, Func<string, Assembly> loadAssembly, CancellationToken cancellation = default) =>
            Load(specifications, loadAssembly, Path.GetFullPath, cancellation);

        [SuppressMessage("Performance", "CA1863", Justification = "Format the localized message only when a duplicate filter terminates loading.")]
        public static IReadOnlyDictionary<string, AsyncFilterDelegate> Load(IEnumerable<string> specifications, Func<string, Assembly> loadAssembly, Func<string, string> getFullPath, CancellationToken cancellation = default)
        {
            Dictionary<string, Assembly> assemblies = new(InputPathComparer.Instance);
            HashSet<Type> loadedProviderTypes = [];
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal);

            foreach (string specification in specifications)
            {
                cancellation.ThrowIfCancellationRequested();

                (string assemblyPath, string typeName) = ParseSpecification(specification);

                assemblyPath = getFullPath(assemblyPath);

                if (!assemblies.TryGetValue(assemblyPath, out Assembly? assembly))
                {
                    assembly = loadAssembly(assemblyPath);
                    assemblies.Add(assemblyPath, assembly);
                }

                Type providerType = assembly.GetType(typeName, throwOnError: true, ignoreCase: true)!;
                if (!loadedProviderTypes.Add(providerType))
                    continue;

                foreach (KeyValuePair<string, AsyncFilterDelegate> filter in FilterProviderExtensions.CreateProvider(providerType).Filters)
                {
                    if (filters.ContainsKey(filter.Key))
                        throw new InvalidOperationException
                        (
                            string.Format(Resources.Culture, Resources.DuplicateFilter, filter.Key)
                        );

                    filters.Add(filter.Key, filter.Value);
                }
            }

            return filters;
        }
    }
}
