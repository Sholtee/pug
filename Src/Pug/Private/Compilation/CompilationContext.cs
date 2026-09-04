/********************************************************************************
* CompilationContext.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Collects the types and assembly references required by a runtime compilation.
    /// </summary>
    internal sealed class CompilationContext
    {
        private readonly HashSet<Assembly> _processedAssemblies = [];

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly AssemblyReferenceList _references;

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly HashSet<Type> _types = [];

        /// <summary>
        /// Creates a compilation context backed by <paramref name="references"/>.
        /// </summary>
        internal CompilationContext(AssemblyReferenceList references) => _references = references;

        /// <summary>
        /// Adds <paramref name="type"/> and the containing assembly's direct dependencies.
        /// </summary>
        /// <returns>The metadata reference declaring <paramref name="type"/>.</returns>
        public MetadataReference AddType(Type type)
        {
            while (type.HasElementType)
                type = type.GetElementType()!;

            _types.Add(type);
            return AddAssembly(type.Assembly);
        }

        /// <summary>
        /// Adds an assembly and its direct dependencies to the compilation references.
        /// </summary>
        public MetadataReference AddAssembly(Assembly assembly)
        {
            MetadataReference result = _references.GetOrAdd(assembly);

            if (_processedAssemblies.Add(assembly))
                foreach (AssemblyName dependency in assembly.GetReferencedAssemblies())
                    _references.GetOrAdd(dependency);

            return result;
        }

        /// <summary>
        /// Gets the registered types.
        /// </summary>
        public IReadOnlyCollection<Type> Types => _types;

        /// <summary>
        /// Gets the references collected for the compilation.
        /// </summary>
        public IReadOnlyCollection<MetadataReference> References => _references;

        /// <summary>
        /// Creates a context initialized with the active framework's contract assemblies.
        /// </summary>
        public static CompilationContext CreateDefault() => new(AssemblyReferenceList.CreateFrameworkProvided());
    }
}
