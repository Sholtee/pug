/********************************************************************************
* AssemblyLoadContextLoader.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
#if NETCOREAPP
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace Pug.TestUtilities
{
    using Compilation;

    /// <summary>
    /// Example loader for model types hosted in dedicated assembly load contexts.
    /// </summary>
    internal sealed class AssemblyLoadContextLoader : IAssemblyLoader
    {
        private static AssemblyLoadContext GetContext(Assembly contextAssembly) => AssemblyLoadContext.GetLoadContext(contextAssembly) ?? AssemblyLoadContext.Default;

        /// <inheritdoc/>
        public Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName) => GetContext(contextAssembly).LoadFromAssemblyName(assemblyName);

        /// <inheritdoc/>
        public Assembly? Find(Assembly contextAssembly, string typeName)
        {
            Type? result = null;

            foreach (Assembly assembly in GetContext(contextAssembly).Assemblies)
            {
                Type? type = assembly.GetType(typeName, throwOnError: false);
                if (type is null)
                    continue;

                if (result is not null && result != type)
                    throw new AmbiguousMatchException();

                result = type;
            }

            return result?.Assembly;
        }

        /// <inheritdoc/>
        public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
        {
            assemblyImage.Seek(0, SeekOrigin.Begin);

            return GetContext(contextAssembly).LoadFromStream(assemblyImage);
        }
    }
}
#endif
