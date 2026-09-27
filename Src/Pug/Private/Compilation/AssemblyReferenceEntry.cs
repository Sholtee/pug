/********************************************************************************
* AssemblyReferenceEntry.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Holds an assembly's metadata.
    /// </summary>
    internal sealed class AssemblyReferenceEntry(AssemblyName name, string assemblyPath)
    {
        public AssemblyReferenceEntry(string assemblyPath) : this(AssemblyName.GetAssemblyName(assemblyPath), assemblyPath) { }

        /// <summary>
        /// Gets the assembly identity used for version selection.
        /// </summary>
        public AssemblyName Name { get; } = name;

        /// <summary>
        /// Gets the metadata snapshot.
        /// </summary>
        public PortableExecutableReference Reference => field ??= MetadataReference.CreateFromFile(assemblyPath);
    }
}
