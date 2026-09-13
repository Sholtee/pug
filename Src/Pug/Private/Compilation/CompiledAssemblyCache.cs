/********************************************************************************
* CompiledAssemblyCache.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Pug.Compilation
{
    /// <summary>
    /// Describes a context-scoped compiled assembly resolution.
    /// </summary>
    internal readonly record struct CompiledAssemblyRequest
    (
        Assembly ContextAssembly,
        ICompiledAssemblyLoader Loader,
        string AssemblyName,
        string TypeName,
        Func<Assembly> Factory
    );

    /// <summary>
    /// Coordinates runtime template compilation for each model assembly.
    /// </summary>
    internal static class CompiledAssemblyCache
    {
        #region Private
        private sealed class AssemblyCache
        {
            private readonly ConcurrentDictionary<string, Lazy<Assembly>> _assemblies = new(StringComparer.Ordinal);

            // Keep the capturing factory on the miss path so cache hits do not allocate a closure.
            private Lazy<Assembly> Add(CompiledAssemblyRequest request) => _assemblies.GetOrAdd
            (
                request.AssemblyName,
                _ => new Lazy<Assembly>
                (
                    // Another compiler may have loaded this type with context resolution disabled.
                    () => request.Loader.Find(request.ContextAssembly, request.TypeName) ?? request.Factory(),
                    LazyThreadSafetyMode.ExecutionAndPublication
                )
            );

            /// <summary>
            /// Coordinates one build per assembly name without blocking unrelated templates.
            /// </summary>
            public Assembly GetOrAdd(CompiledAssemblyRequest request)
            {
                if (!_assemblies.TryGetValue(request.AssemblyName, out Lazy<Assembly>? operation))
                    operation = Add(request);

                try
                {
                    return operation.Value;
                }
                catch
                {
                    // ExecutionAndPublication caches factory exceptions in the Lazy instance.
                    // Remove the failed operation so a later call can retry, then rethrow
                    // the original exception.
                    ICollection<KeyValuePair<string, Lazy<Assembly>>> coll = _assemblies;

                    coll.Remove
                    (
                        new KeyValuePair<string, Lazy<Assembly>>(request.AssemblyName, operation)
                    );

                    throw;
                }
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
