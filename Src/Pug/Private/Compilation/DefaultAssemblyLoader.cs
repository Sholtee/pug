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
    using Properties;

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
            assembly => string.Equals(assembly.GetName().FullName, assemblyName.FullName, StringComparison.OrdinalIgnoreCase)
        )
        ?? Assembly.Load(assemblyName.FullName);

        /// <inheritdoc/>
        public Assembly? Find(Assembly contextAssembly, string typeName)
        {
            Type? result = null;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type? type = assembly.GetType(typeName, throwOnError: false);
                if (type is null)
                    continue;

                if (result is not null && result != type)
                    throw new AmbiguousMatchException(Resources.AssemblyLoader_AmbiguousTypeName);

                result = type;
            }

            return result?.Assembly;
        }

        /// <inheritdoc/>
        public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
        {
            assemblyImage.Seek(0, SeekOrigin.Begin);

            if (assemblyImage is MemoryStream memoryImage)
            {
                memoryImage.Position = memoryImage.Length;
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
