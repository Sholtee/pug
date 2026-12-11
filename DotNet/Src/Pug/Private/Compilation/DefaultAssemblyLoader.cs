/********************************************************************************
* DefaultAssemblyLoader.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Resolves dependencies and loads compiled assemblies using APIs available in .NET Standard 2.0.
    /// </summary>
    internal sealed class DefaultAssemblyLoader : IAssemblyLoader
    {
        private DefaultAssemblyLoader() { }

        /// <inheritdoc/>
        public Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName) => Array.Find
        (
            AppDomain.CurrentDomain.GetAssemblies(),
            // ReferenceMatchesDefinition ignores version, culture, and public key token on modern .NET.
            // Leave partial matches to the runtime binder.
            assembly => string.Equals(assembly.GetName().FullName, assemblyName.FullName, StringComparison.OrdinalIgnoreCase)
        )
        ?? Assembly.Load(assemblyName.FullName);

        /// <inheritdoc/>
        public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
        {
            assemblyImage.Seek(0, SeekOrigin.Begin);

            if (assemblyImage is MemoryStream memoryImage)
            {
                memoryImage.Position = memoryImage.Length;
                // GetBuffer() can throw for a hidden buffer or include bytes outside the stream's slice.
                // ToArray() respects the stream's offset and length.
                return Assembly.Load(memoryImage.ToArray());
            }

            using MemoryStream image = new();

            assemblyImage.CopyTo(image);

            return Assembly.Load(image.ToArray());
        }

        /// <summary>
        /// Gets the shared loader instance.
        /// </summary>
        public static IAssemblyLoader Instance { get; } = new DefaultAssemblyLoader();
    }
}
