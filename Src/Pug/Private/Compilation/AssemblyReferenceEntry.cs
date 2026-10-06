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
    internal sealed class AssemblyReferenceEntry(string assemblyPath)
    {
        /// <summary>
        /// Gets the assembly identity used for version selection.
        /// </summary>
        public AssemblyName Name { get; } = AssemblyName.GetAssemblyName(assemblyPath);

        /// <summary>
        /// Gets the metadata snapshot.
        /// </summary>
        public PortableExecutableReference Reference => field ??= MetadataReference.CreateFromFile(assemblyPath);
    }
}
