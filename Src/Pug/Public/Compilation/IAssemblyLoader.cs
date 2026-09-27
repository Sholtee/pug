/********************************************************************************
* IAssemblyLoader.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Resolves dependencies and finds and loads assemblies produced by runtime template compilation.
    /// </summary>
    /// <remarks>
    /// Implementations must be safe for concurrent calls. A loader for an isolated runtime should use the
    /// context assembly supplied to each operation to select its loading scope. For generated assemblies,
    /// this is the model assembly; for dependencies, it is the assembly declaring the reference.
    /// </remarks>
    public interface IAssemblyLoader
    {
        /// <summary>
        /// Resolves an assembly dependency in the loading scope associated with the referencing assembly.
        /// </summary>
        /// <param name="contextAssembly">The assembly declaring the dependency.</param>
        /// <param name="assemblyName">The assembly identity to resolve.</param>
        /// <returns>The existing or newly loaded dependency assembly.</returns>
        /// <exception cref="FileNotFoundException">The dependency cannot be found.</exception>
        /// <exception cref="FileLoadException">The dependency cannot be loaded.</exception>
        /// <exception cref="BadImageFormatException">The dependency is not a compatible managed assembly.</exception>
        /// <example>
        /// A modern .NET loader can resolve dependencies through the referencing assembly's load context:
        /// <code>
        /// public Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName) =&gt;
        ///     AssemblyLoadContext.GetLoadContext(contextAssembly)!.LoadFromAssemblyName(assemblyName);
        /// </code>
        /// </example>
        Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName);

        /// <summary>
        /// Finds an assembly containing a generated type in the loading scope associated with an assembly.
        /// </summary>
        /// <param name="contextAssembly">The model assembly that identifies the loading scope.</param>
        /// <param name="typeName">The full name of the generated type.</param>
        /// <returns>The assembly defining the unique matching type, or <see langword="null"/> when no match is loaded.</returns>
        /// <remarks>Type forwarders to the same type do not constitute multiple matches.</remarks>
        /// <exception cref="AmbiguousMatchException">Multiple distinct loaded types in the loading scope have the requested full name.</exception>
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
