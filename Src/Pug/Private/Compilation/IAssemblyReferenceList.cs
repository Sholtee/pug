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
    /// Defines a collection of assembly references for a runtime compilation.
    /// </summary>
    internal interface IAssemblyReferenceList : IReadOnlyCollection<MetadataReference>
    {
        /// <summary>
        /// Gets or adds the assembly at <paramref name="assemblyPath"/>.
        /// </summary>
        MetadataReference GetOrAdd(string assemblyPath);

        /// <summary>
        /// Gets or adds <paramref name="assembly"/>.
        /// </summary>
        MetadataReference GetOrAdd(Assembly assembly);

        /// <summary>
        /// Gets or adds the assembly identified by <paramref name="assemblyName"/>.
        /// </summary>
        MetadataReference GetOrAdd(AssemblyName assemblyName);
    }
}
