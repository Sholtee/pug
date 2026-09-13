/********************************************************************************
* DependencyCollector.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Collects the types and assembly references required by a runtime compilation.
    /// </summary>
    internal sealed class DependencyCollector(AssemblyReferenceList references)
    {
        private static readonly ConcurrentDictionary<string, Assembly> s_loadedAssemblies = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets an already loaded assembly or loads the assembly identified by <paramref name="assemblyName"/>.
        /// </summary>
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

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly HashSet<Type> _types = [];

        /// <summary>
        /// Adds <paramref name="type"/> and the containing assembly's dependencies.
        /// </summary>
        /// <returns>The metadata reference declaring <paramref name="type"/>.</returns>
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
        public MetadataReference AddAssembly(Assembly assembly)
        {
            MetadataReference result = references.GetOrAdd(assembly, out bool added);

            if (added)
                foreach (AssemblyName dependency in assembly.GetReferencedAssemblies())
                    AddAssembly(GetOrLoadAssembly(dependency));

            return result;
        }

        /// <summary>
        /// Gets the registered types.
        /// </summary>
        public IReadOnlyCollection<Type> Types => _types;

        /// <summary>
        /// Gets the references collected for the compilation.
        /// </summary>
        public IReadOnlyCollection<MetadataReference> References => references;

        /// <summary>
        /// Creates a collector initialized with the active framework's contract assemblies.
        /// </summary>
        public static DependencyCollector CreateDefault() => new(AssemblyReferenceList.CreateFrameworkProvided());
    }
}
