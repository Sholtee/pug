/********************************************************************************
* FilterProviders.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace Pug.Compiler
{
    using Properties;

    /// <summary>Resolves explicitly selected provider types, reuses their assembly contexts, and rejects duplicate filter names.</summary>
    internal static class FilterProviders
    {
        /// <summary>
        /// Resolves each provider assembly's private managed and native dependencies so providers can use
        /// different versions of the same managed library. Shares the host's Pug assembly so both sides
        /// use the same <see cref="IFilterProvider"/> type.
        /// </summary>
        private sealed class ProviderContext(string path) : AssemblyLoadContext
        {
            private readonly AssemblyDependencyResolver _resolver = new(path);

            protected override Assembly? Load(AssemblyName assemblyName)
            {
                // Even a self-contained provider directory must use the host's filter contract.
                Assembly contract = typeof(IFilterProvider).Assembly;
                if (AssemblyName.ReferenceMatchesDefinition(assemblyName, contract.GetName()))
                    return contract;

                return _resolver.ResolveAssemblyToPath(assemblyName) is not { } dependency
                    ? null
                    : LoadFromAssemblyPath(dependency);
            }

            protected override IntPtr LoadUnmanagedDll(string unmanagedDllName) => _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is not { } dependency
                ? IntPtr.Zero
                : LoadUnmanagedDllFromPath(dependency);
        }

        /// <summary>Loads a provider assembly from its absolute path in a context that resolves its private dependencies.</summary>
        public static Func<string, Assembly> DefaultAssemblyLoader { get; } = static path => new ProviderContext(path)
            .LoadFromAssemblyPath(path);

        public static IReadOnlyDictionary<string, AsyncFilterDelegate> Load(IEnumerable<string> specifications, Func<string, Assembly> loadAssembly, CancellationToken cancellation = default)
        {
            Dictionary<string, Assembly> assemblies = new(InputPathComparer.Instance);
            HashSet<Type> loaded = [];
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal);

            foreach (string specification in specifications)
            {
                cancellation.ThrowIfCancellationRequested();

                // Provider types are non-generic, so the final comma separates the type from a path that may contain commas.
                int separator = specification.LastIndexOf(',');
                if (separator < 0)
                    InvalidOperationException.Throw(Resources.InvalidProviderSpecification);

                string
                    path = specification[..separator].Trim(),
                    typeName = specification[(separator + 1)..].Trim();

                if (path.Length is 0 || typeName.Length is 0)
                    InvalidOperationException.Throw(Resources.InvalidProviderSpecification);

                string fullPath = Path.GetFullPath(path);
                if (!assemblies.TryGetValue(fullPath, out Assembly? assembly))
                {
                    assembly = loadAssembly(fullPath);
                    assemblies.Add(fullPath, assembly);
                }

                Type type = assembly.GetType(typeName, throwOnError: true, ignoreCase: true)!;
                if (!loaded.Add(type))
                    continue;

                foreach ((string name, AsyncFilterDelegate filter) in FilterProvider.Create(type).Filters)
                    if (!filters.TryAdd(name, filter))
                        InvalidOperationException.Throw(Resources.DuplicateFilter, name);
            }

            return filters;
        }
    }
}
