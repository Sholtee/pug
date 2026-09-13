/********************************************************************************
* ICompiledAssemblyLoader.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Finds and loads assemblies produced by runtime template compilation.
    /// </summary>
    /// <remarks>
    /// Implementations must be safe for concurrent calls. A loader for an isolated runtime should use the
    /// context assembly supplied to each operation to select the loading scope containing the model type.
    /// </remarks>
    public interface ICompiledAssemblyLoader
    {
        /// <summary>
        /// Finds an assembly containing a generated type in the loading scope associated with an assembly.
        /// </summary>
        /// <param name="contextAssembly">The model assembly that identifies the loading scope.</param>
        /// <param name="typeName">The full name of the generated type.</param>
        /// <returns>The matching assembly, or <see langword="null"/> when no match is loaded.</returns>
        Assembly? Find(Assembly contextAssembly, string typeName);

        /// <summary>
        /// Loads a compiled assembly image into the loading scope associated with an assembly.
        /// </summary>
        /// <param name="contextAssembly">The model assembly that identifies the loading scope.</param>
        /// <param name="assemblyImage">
        /// A seekable stream containing the complete assembly image. Pug leaves the stream open.
        /// </param>
        /// <returns>The loaded assembly.</returns>
        Assembly Load(Assembly contextAssembly, Stream assemblyImage);
    }
}
