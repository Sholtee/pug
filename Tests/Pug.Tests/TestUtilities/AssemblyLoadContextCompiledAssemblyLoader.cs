/********************************************************************************
* AssemblyLoadContextCompiledAssemblyLoader.cs                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
#if NETCOREAPP
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace Pug.TestUtilities
{
    using Compilation;

    /// <summary>
    /// Example loader for model types hosted in dedicated assembly load contexts.
    /// </summary>
    internal sealed class AssemblyLoadContextCompiledAssemblyLoader : ICompiledAssemblyLoader
    {
        #region Private
        private static AssemblyLoadContext GetContext(Assembly contextAssembly) => AssemblyLoadContext.GetLoadContext(contextAssembly) ?? AssemblyLoadContext.Default;
        #endregion

        /// <inheritdoc/>
        public Assembly? Find(Assembly contextAssembly, string typeName) => GetContext(contextAssembly)
            .Assemblies
            .FirstOrDefault(assembly => assembly.GetType(typeName, throwOnError: false) is not null);

        /// <inheritdoc/>
        public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
        {
            assemblyImage.Seek(0, SeekOrigin.Begin);

            return GetContext(contextAssembly).LoadFromStream(assemblyImage);
        }
    }
}
#endif
