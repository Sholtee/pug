/********************************************************************************
* IAssemblyReferenceList.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Resolves an assembly reference alias.
    /// </summary>
    internal delegate string? ReferenceAliasProvider(AssemblyName assemblyName);

    /// <summary>
    /// Defines a collection of assembly references for a runtime compilation.
    /// </summary>
    internal interface IAssemblyReferenceList : IReadOnlyCollection<MetadataReference>
    {
        /// <summary>
        /// Gets or adds the assembly at <paramref name="assemblyPath"/>.
        /// </summary>
        MetadataReference GetOrAdd(string assemblyPath, ReferenceAliasProvider? getAlias = null);

        /// <summary>
        /// Gets or adds <paramref name="assembly"/>.
        /// </summary>
        MetadataReference GetOrAdd(Assembly assembly, ReferenceAliasProvider? getAlias = null);

        /// <summary>
        /// Gets or adds the assembly identified by <paramref name="assemblyName"/>.
        /// </summary>
        MetadataReference GetOrAdd(AssemblyName assemblyName, ReferenceAliasProvider? getAlias = null);
    }
}
