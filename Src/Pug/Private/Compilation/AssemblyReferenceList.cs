/********************************************************************************
* AssemblyReferenceList.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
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
        private static readonly IReadOnlyDictionary<string, Lazy<PortableExecutableReference>> s_runtimeAssemblies = CreateRuntimeAssemblyReferences();

        private static readonly AssemblyReferenceList s_frameworkProvidedAssemblies = new(ReferenceAssemblies.FrameworkProvided);

        private readonly Dictionary<string, PortableExecutableReference> _items;

        private static IReadOnlyDictionary<string, Lazy<PortableExecutableReference>> CreateRuntimeAssemblyReferences()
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

        /// <summary>
        /// Gets or adds an assembly reference by simple name. Runtime assemblies are returned from the shared cache without being added.
        /// </summary>
        private MetadataReference GetOrAddCore(string assemblyPath, AssemblyName assemblyName, out bool added)
        {
            string name = assemblyName.Name;

            if (s_runtimeAssemblies.TryGetValue(name, out Lazy<PortableExecutableReference>? runtimeAssembly))
            {
                added = false;
                return runtimeAssembly.Value;
            }

            if (_items.TryGetValue(name, out PortableExecutableReference? reference))
            {
                added = false;
                return reference;
            }

            added = true;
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
        /// Gets or adds <paramref name="assembly"/>.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        /// <param name="added">Whether the reference was added.</param>
        public MetadataReference GetOrAdd(Assembly assembly, out bool added)
        {
            if (assembly.IsDynamic)
                throw new InvalidOperationException(Resources.AssemblyReferenceList_DynamicAssembly);

            return GetOrAddCore(assembly.Location, assembly.GetName(), out added);
        }

        /// <summary>
        /// Creates a reference list initialized with the active framework's contract assemblies.
        /// </summary>
        public static AssemblyReferenceList CreateFrameworkProvided() => new(s_frameworkProvidedAssemblies);
    }
}
