/********************************************************************************
* CompiledAssemblyCache.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Pug.Compilation
{
    /// <summary>
    /// Describes a context-scoped compiled assembly resolution.
    /// </summary>
    internal readonly record struct CompiledAssemblyRequest(Assembly ContextAssembly, ICompiledAssemblyLoader Loader, string AssemblyName, string TypeName, Func<Assembly> Factory);

    /// <summary>
    /// Coordinates runtime template compilation for each model assembly.
    /// </summary>
    internal static class CompiledAssemblyCache
    {
        #region Private
        private sealed class AssemblyEntry
        {
            private Assembly? _assembly;

            private Assembly Initialize(CompiledAssemblyRequest request)
            {
                lock (this)
                {
                    if (_assembly is not null)
                        return _assembly;

                    // Another compiler may have loaded this type with context resolution disabled.
                    Assembly assembly =
                        request.Loader.Find(request.ContextAssembly, request.TypeName)
                        ?? request.Factory();

                    Volatile.Write(ref _assembly, assembly);
                    return assembly;
                }
            }

            public Assembly GetOrAdd(CompiledAssemblyRequest request) =>
                Volatile.Read(ref _assembly) ?? Initialize(request);
        }

        private sealed class AssemblyCache
        {
            private readonly ConcurrentDictionary<string, AssemblyEntry> _assemblies = new(StringComparer.Ordinal);

            /// <summary>
            /// Coordinates one build per assembly name without blocking unrelated templates.
            /// </summary>
            public Assembly GetOrAdd(CompiledAssemblyRequest request)
            {
                AssemblyEntry entry = _assemblies.GetOrAdd
                (
                    request.AssemblyName,
                    static _ => new AssemblyEntry()
                );

                return entry.GetOrAdd(request);
            }
        }

        /// <summary>
        /// Scopes build coordination without preventing collectible model assemblies from unloading.
        /// </summary>
        private static readonly ConditionalWeakTable<Assembly, AssemblyCache> s_assemblyCaches = new();
        #endregion

        /// <summary>
        /// Resolves an assembly already loaded for the model assembly, or creates it once for that
        /// model assembly and simple name.
        /// </summary>
        /// <param name="request">The compiled assembly resolution request.</param>
        /// <returns>The resolved or newly loaded assembly.</returns>
        public static Assembly GetOrAdd(CompiledAssemblyRequest request)
        {
            AssemblyCache cache = s_assemblyCaches.GetValue
            (
                request.ContextAssembly,
                static _ => new AssemblyCache()
            );

            return cache.GetOrAdd(request);
        }
    }
}
