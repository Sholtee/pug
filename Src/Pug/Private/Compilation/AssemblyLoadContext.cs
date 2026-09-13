/********************************************************************************
* AssemblyLoadContext.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Assembly load context helpers.
    /// </summary>
    internal static class AssemblyLoadContext
    {
        #region Private
        private delegate Assembly LoadFromStreamDelegate(Assembly useContextOf, Stream stream);

        private delegate IEnumerable<Assembly> GetLoadedAssembliesDelegate(Assembly useContextOf);

        private static readonly Type? s_assemblyLoadContextType = Type.GetType("System.Runtime.Loader.AssemblyLoadContext, System.Runtime.Loader", throwOnError: false);

        private static readonly LoadFromStreamDelegate? s_loadFromStream = BuildLoadFromStream();

        private static readonly GetLoadedAssembliesDelegate? s_getLoadedAssemblies = BuildGetLoadedAssemblies();

        private static LoadFromStreamDelegate? BuildLoadFromStream()
        {
            if (s_assemblyLoadContextType is null)
                return null;

            ParameterExpression
                asm = Expression.Parameter(typeof(Assembly), nameof(asm)),
                stream = Expression.Parameter(typeof(Stream), nameof(stream));

            return Expression
                .Lambda<LoadFromStreamDelegate>
                (
                    Expression.Call
                    (
                        Expression.Call
                        (
                            null,
                            s_assemblyLoadContextType
                                .GetMethod("GetLoadContext", BindingFlags.Public | BindingFlags.Static, null, [typeof(Assembly)], null),
                            asm
                        ),
                        s_assemblyLoadContextType
                            .GetMethod("LoadFromStream", [typeof(Stream)]),
                        stream
                    ),
                    asm,
                    stream
                )
                .Compile();
        }

        private static GetLoadedAssembliesDelegate? BuildGetLoadedAssemblies()
        {
            if (s_assemblyLoadContextType is null)
                return null;

            ParameterExpression
                asm = Expression.Parameter(typeof(Assembly), nameof(asm)),
                context = Expression.Variable(s_assemblyLoadContextType, nameof(context));

            return Expression
                .Lambda<GetLoadedAssembliesDelegate>
                (
                    Expression.Block
                    (
                        [context],
                        Expression.Assign
                        (
                            context,
                            Expression.Call
                            (
                                null,
                                s_assemblyLoadContextType
                                    .GetMethod("GetLoadContext", BindingFlags.Public | BindingFlags.Static, null, [typeof(Assembly)], null),
                                asm
                            )
                        ),
                        Expression.Condition
                        (
                            Expression.Equal
                            (
                                context,
                                Expression.Constant(null, s_assemblyLoadContextType)
                            ),
                            Expression.Constant
                            (
                                Array.Empty<Assembly>(),
                                typeof(IEnumerable<Assembly>)
                            ),
                            Expression.Property
                            (
                                context,
                                s_assemblyLoadContextType.GetProperty("Assemblies", BindingFlags.Instance | BindingFlags.Public)
                            )
                        )
                    ),
                    asm
                )
                .Compile();
        }
        #endregion

        /// <summary>
        /// Loads an assembly image into the assembly load context containing <typeparamref name="TData"/>.
        /// </summary>
        /// <typeparam name="TData">A type whose assembly determines the target assembly load context.</typeparam>
        /// <param name="image">The stream containing the assembly image.</param>
        /// <returns>The loaded assembly.</returns>
        /// <remarks>
        /// A runtime type's identity includes its assembly load context. Test runners and plug-in hosts can load
        /// data outside the default context, so using <c>Assembly.Load(byte[])</c> can create
        /// a renderer whose model parameter has a different runtime identity and cannot bind to
        /// <see cref="RenderDelegate{TData}"/>, even when both types have the same assembly-qualified name.
        /// </remarks>
        public static Assembly Load<TData>(MemoryStream image)
        {
            if (s_loadFromStream is null)
                return Assembly.Load(image.ToArray());

            image.Seek(0, SeekOrigin.Begin);

            return s_loadFromStream(typeof(TData).Assembly, image);
        }

        /// <summary>
        /// Finds a loaded assembly by its simple name in the assembly load context containing <typeparamref name="TData"/>.
        /// </summary>
        /// <typeparam name="TData">A type whose assembly determines the assembly load context to search.</typeparam>
        /// <param name="assemblyName">The case-sensitive simple name of the assembly.</param>
        /// <returns>The matching assembly, or <see langword="null"/> if the assembly is not loaded.</returns>
        public static Assembly? Find<TData>(string assemblyName)
        {
            IEnumerable<Assembly> loadedAsms = s_getLoadedAssemblies is null
                ? AppDomain.CurrentDomain.GetAssemblies()
                : s_getLoadedAssemblies(typeof(TData).Assembly);

            return loadedAsms.FirstOrDefault
            (
                asm => string.Equals
                (
                    asm.GetName().Name,
                    assemblyName,
                    StringComparison.Ordinal
                )
            );
        }
    }
}
