/********************************************************************************
* AssemblyReferenceList.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    using Properties;

    /// <summary>
    /// Stores compilation references by assembly name.
    /// </summary>
    internal sealed class AssemblyReferenceList : IReadOnlyCollection<MetadataReference>
    {
        #region Private
        private static readonly Dictionary<string, Lazy<PortableExecutableReference>> s_runtimeAssemblies = CreateRuntimeAssemblyReferences();

        private static readonly ConcurrentDictionary<string, Assembly> s_loadedAssemblies = new(StringComparer.OrdinalIgnoreCase);
        
        private static readonly AssemblyReferenceList s_frameworkProvidedAssemblies = new(ReferenceAssemblies.FrameworkProvided);

        private readonly Dictionary<string, PortableExecutableReference> _items;

        private static Dictionary<string, Lazy<PortableExecutableReference>> CreateRuntimeAssemblyReferences()
        {
            Dictionary<string, Lazy<PortableExecutableReference>> result = new(StringComparer.OrdinalIgnoreCase);

            foreach (string assemblyPath in ReferenceAssemblies.RuntimeProvided)
            {
                result[AssemblyName.GetAssemblyName(assemblyPath).Name] = new Lazy<PortableExecutableReference>
                (
                    () => MetadataReference.CreateFromFile(assemblyPath),
                    isThreadSafe: true
                );
            }

            return result;
        }

        private static Assembly GetOrLoadAssembly(AssemblyName assemblyName) => s_loadedAssemblies.GetOrAdd
        (
            assemblyName.FullName!,
            static fullName =>
            {
                foreach (Assembly loadedAssembly in AppDomain.CurrentDomain.GetAssemblies())
                    if (string.Equals(loadedAssembly.GetName().FullName, fullName, StringComparison.OrdinalIgnoreCase))
                        return loadedAssembly;

                return Assembly.Load(fullName);
            }
        );

        /// <summary>
        /// Gets or adds an assembly reference by simple name. Runtime assemblies are returned from the shared cache without being added.
        /// </summary>
        private MetadataReference GetOrAddCore(string assemblyPath, AssemblyName assemblyName)
        {
            string name = assemblyName.Name;

            if (s_runtimeAssemblies.TryGetValue(name, out Lazy<PortableExecutableReference>? runtimeAssembly))
                return runtimeAssembly.Value;

            if (_items.TryGetValue(name, out PortableExecutableReference? reference))
                return reference;

            return _items[name] = MetadataReference.CreateFromFile(assemblyPath);
        }

        private AssemblyReferenceList(IEnumerable<string> assemblyPaths) : this()
        {
            foreach (string assemblyPath in assemblyPaths)
                _items[AssemblyName.GetAssemblyName(assemblyPath).Name!] = MetadataReference.CreateFromFile(assemblyPath);
        }
        #endregion

        /// <summary>
        /// Creates an empty reference list.
        /// </summary>
        public AssemblyReferenceList() => _items = new Dictionary<string, PortableExecutableReference>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Creates a copy of <paramref name="copyFrom"/>.
        /// </summary>
        public AssemblyReferenceList(AssemblyReferenceList copyFrom) =>
            _items = new Dictionary<string, PortableExecutableReference>(copyFrom._items, StringComparer.OrdinalIgnoreCase);

        /// <inheritdoc/>
        public int Count => _items.Count;

        /// <inheritdoc/>
        public IEnumerator<MetadataReference> GetEnumerator() => _items.Values.GetEnumerator();

        /// <inheritdoc/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Gets or adds the assembly at <paramref name="assemblyPath"/>.
        /// </summary>
        public MetadataReference GetOrAdd(string assemblyPath) => GetOrAddCore(assemblyPath, AssemblyName.GetAssemblyName(assemblyPath));

        /// <summary>
        /// Gets or adds <paramref name="assembly"/>.
        /// </summary>
        public MetadataReference GetOrAdd(Assembly assembly)
        {
            if (assembly.IsDynamic)
                throw new InvalidOperationException(Resources.AssemblyReferenceList_DynamicAssembly);

            return GetOrAddCore(assembly.Location, assembly.GetName());
        }

        /// <summary>
        /// Gets or adds the assembly identified by <paramref name="assemblyName"/>.
        /// </summary>
        public MetadataReference GetOrAdd(AssemblyName assemblyName) => GetOrAdd(GetOrLoadAssembly(assemblyName));

        /// <summary>
        /// Creates a reference list initialized with the active framework's contract assemblies.
        /// </summary>
        public static AssemblyReferenceList CreateFrameworkProvided() => new(s_frameworkProvidedAssemblies);
    }
}
