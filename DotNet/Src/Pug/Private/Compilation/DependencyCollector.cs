/********************************************************************************
* DependencyCollector.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    using Properties;

    /// <summary>
    /// Collects the types and assembly references required by a runtime compilation.
    /// </summary>
    /// <param name="referenceProvider">The provider supplying reusable reference entries and resolving dependencies.</param>
    internal sealed class DependencyCollector(AssemblyReferenceProvider referenceProvider)
    {
        private readonly Dictionary<string, AssemblyReferenceEntry> _referencesBySimpleName = CreateInitialReferences(referenceProvider);

        /// <summary>
        /// Creates the compilation's reference dictionary from framework entries, falling back to runtime entries.
        /// </summary>
        private static Dictionary<string, AssemblyReferenceEntry> CreateInitialReferences(AssemblyReferenceProvider referenceProvider)
        {
            IReadOnlyDictionary<string, AssemblyReferenceEntry> initialReferences = referenceProvider.FrameworkReferences ?? referenceProvider.RuntimeReferences;

            Dictionary<string, AssemblyReferenceEntry> result = new(initialReferences.Count, StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, AssemblyReferenceEntry> kvp in initialReferences)
                result.Add(kvp.Key, kvp.Value);

            return result;
        }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly HashSet<Type> _types = [];

        /// <summary>
        /// Registers <paramref name="type"/> and collects its containing assembly's dependencies.
        /// </summary>
        /// <param name="type">The type to register; array, pointer, and by-reference types are unwrapped to their element type.</param>
        /// <returns>The metadata reference declaring the registered type.</returns>
        public MetadataReference AddType(Type type)
        {
            if (type.HasElementType)
                return AddType(type.GetElementType());

            _types.Add(type);
            return AddAssembly(type.Assembly);
        }

        /// <summary>
        /// Adds an assembly and its dependencies to the compilation references.
        /// </summary>
        /// <param name="assembly">The assembly whose reference and dependencies are required.</param>
        /// <returns>The selected metadata reference for <paramref name="assembly"/>.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="assembly"/> is dynamic.</exception>
        public MetadataReference AddAssembly(Assembly assembly)
        {
            if (assembly.IsDynamic)
                throw new InvalidOperationException(Resources.AssemblyReferenceList_DynamicAssembly);

            AssemblyName assemblyName = assembly.GetName();

            if (_referencesBySimpleName.TryGetValue(assemblyName.Name, out AssemblyReferenceEntry storedReference) && HasSufficientVersion(storedReference.Name, assemblyName))
                return storedReference.Reference;

            if (referenceProvider.RuntimeReferences.TryGetValue(assemblyName.Name, out storedReference) && HasSufficientVersion(storedReference.Name, assemblyName))
                return storedReference.Reference;

            // Select the additional entry, replacing any lower-version entry for the same simple name.
            MetadataReference result = (_referencesBySimpleName[assemblyName.Name] = referenceProvider.GetOrAddReferenceEntry(assembly)).Reference;

            foreach (AssemblyName dependency in assembly.GetReferencedAssemblies())
                AddAssembly
                (
                    referenceProvider.GetOrLoadAssembly(assembly, dependency)
                );

            return result;

            static bool HasSufficientVersion(AssemblyName available, AssemblyName requested) => available.Version!.CompareTo(requested.Version) >= 0;
        }

        /// <summary>
        /// Gets the registered types after element-type normalization.
        /// </summary>
        public IEnumerable<Type> Types => _types;

        /// <summary>
        /// Gets the simple names of the selected compilation references.
        /// </summary>
        public IEnumerable<string> AssemblyNames => _referencesBySimpleName.Keys;

        /// <summary>
        /// Gets the Roslyn metadata references selected for this compilation, resolving entries as they are enumerated.
        /// </summary>
        public IEnumerable<MetadataReference> MetadataReferences
        {
            get
            {
                foreach (AssemblyReferenceEntry reference in _referencesBySimpleName.Values)
                    yield return reference.Reference;
            }
        }
    }
}
