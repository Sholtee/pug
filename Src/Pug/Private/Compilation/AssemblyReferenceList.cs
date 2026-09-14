/********************************************************************************
* AssemblyReferenceList.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace Pug.Compilation
{
    using Properties;

    /// <summary>
    /// Stores compilation references by assembly name.
    /// </summary>
    internal sealed class AssemblyReferenceList : IReadOnlyCollection<MetadataReference>
    {
        #region Private
        private sealed class AssemblyReferenceEntry
        {
            [DebuggerBrowsable(DebuggerBrowsableState.Never)]
            private readonly object _reference;

            public AssemblyReferenceEntry(AssemblyName name, Lazy<PortableExecutableReference> lazyReference)
            {
                Name = name;
                _reference = lazyReference;
            }

            public AssemblyReferenceEntry(AssemblyName name, PortableExecutableReference reference)
            {
                Name = name;
                _reference = reference;
            }

            public AssemblyName Name { get; }

            public PortableExecutableReference Reference => _reference is Lazy<PortableExecutableReference> lazyReference
                ? lazyReference.Value
                : (PortableExecutableReference) _reference;
        }

        private static readonly IReadOnlyDictionary<string, AssemblyReferenceEntry> s_runtimeAssemblies = CreateRuntimeAssemblyReferences();

        private static readonly AssemblyReferenceList s_frameworkProvidedAssemblies = new(ReferenceAssemblies.FrameworkProvided);

        private readonly Dictionary<string, AssemblyReferenceEntry> _items;

        private static IReadOnlyDictionary<string, AssemblyReferenceEntry> CreateRuntimeAssemblyReferences()
        {
            Dictionary<string, AssemblyReferenceEntry> result = new(StringComparer.OrdinalIgnoreCase);

            foreach (string assemblyPath in ReferenceAssemblies.RuntimeProvided)
            {
                AssemblyName assemblyName = AssemblyName.GetAssemblyName(assemblyPath);

                result[assemblyName.Name] = new AssemblyReferenceEntry
                (
                    assemblyName,
                    new Lazy<PortableExecutableReference>
                    (
                        () => MetadataReference.CreateFromFile(assemblyPath),
                        isThreadSafe: true
                    )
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

            if (_items.TryGetValue(name, out AssemblyReferenceEntry assemblyReference) && Satisfies(assemblyReference.Name, assemblyName))
            {
                added = false;
                return assemblyReference.Reference;
            }

            if (s_runtimeAssemblies.TryGetValue(name, out assemblyReference) && Satisfies(assemblyReference.Name, assemblyName))
            {
                added = false;
                return assemblyReference.Reference;
            }

            added = true;
            return (_items[name] = new AssemblyReferenceEntry(assemblyName, MetadataReference.CreateFromFile(assemblyPath))).Reference;

            static bool Satisfies(AssemblyName available, AssemblyName requested) => available.Version!.CompareTo(requested.Version) >= 0;
        }

        private AssemblyReferenceList(IEnumerable<string> assemblyPaths) : this()
        {
            foreach (string assemblyPath in assemblyPaths)
            {
                AssemblyName assemblyName = AssemblyName.GetAssemblyName(assemblyPath);
                _items[assemblyName.Name!] = new AssemblyReferenceEntry(assemblyName, MetadataReference.CreateFromFile(assemblyPath));
            }
        }
        #endregion

        /// <summary>
        /// Creates an empty reference list.
        /// </summary>
        public AssemblyReferenceList() =>
            _items = new Dictionary<string, AssemblyReferenceEntry>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Creates a copy of <paramref name="copyFrom"/>.
        /// </summary>
        public AssemblyReferenceList(AssemblyReferenceList copyFrom) =>
            _items = new Dictionary<string, AssemblyReferenceEntry>(copyFrom._items, StringComparer.OrdinalIgnoreCase);


        /// <inheritdoc/>
        public int Count => _items.Count;

        /// <inheritdoc/>
        public IEnumerator<MetadataReference> GetEnumerator()
        {
            foreach (AssemblyReferenceEntry entry in _items.Values)
                yield return entry.Reference;
        }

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
