/********************************************************************************
* DefaultCompiledAssemblyLoader.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Finds and loads compiled assemblies using APIs available in .NET Standard 2.0.
    /// </summary>
    internal sealed class DefaultCompiledAssemblyLoader : ICompiledAssemblyLoader
    {
        #region Private
        private DefaultCompiledAssemblyLoader() { }
        #endregion

        /// <inheritdoc/>
        public Assembly? Find(Assembly contextAssembly, string typeName) => AppDomain
            .CurrentDomain
            .GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetType(typeName, throwOnError: false) is not null);

        /// <inheritdoc/>
        public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
        {
            assemblyImage.Seek(0, SeekOrigin.Begin);

            using MemoryStream image = new();

            assemblyImage.CopyTo(image);

            return Assembly.Load(image.ToArray());
        }

        /// <summary>
        /// Gets the shared loader instance.
        /// </summary>
        public static ICompiledAssemblyLoader Instance { get; } = new DefaultCompiledAssemblyLoader();
    }
}
