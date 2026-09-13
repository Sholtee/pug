/********************************************************************************
* AssemblyLoadContext.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Loads a generated renderer into the assembly load context.
    /// </summary>
    /// <remarks>
    /// A runtime type's identity includes its assembly load context. Test runners and plug-in hosts can load
    /// data outside the default context, so using <c>Assembly.Load(byte[])</c> can create
    /// a renderer whose model parameter has a different runtime identity and cannot bind to
    /// <see cref="RenderDelegate{TData}"/>, even when both types have the same assembly-qualified name.
    /// </remarks>
    internal static class AssemblyLoadContext
    {
        private delegate Assembly LoadFromStreamDelegate(Assembly useContextOf, Stream stream);

        private static readonly LoadFromStreamDelegate? s_loader = BuildLoader();

        private static LoadFromStreamDelegate? BuildLoader()
        {
            Type? assemblyLoadContextType = Type.GetType("System.Runtime.Loader.AssemblyLoadContext, System.Runtime.Loader", throwOnError: false);
            if (assemblyLoadContextType is null)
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
                            assemblyLoadContextType
                                .GetMethod("GetLoadContext", BindingFlags.Public | BindingFlags.Static, null, [typeof(Assembly)], null),
                            asm
                        ),
                        assemblyLoadContextType
                            .GetMethod("LoadFromStream", [typeof(Stream)]),
                        stream
                    ),
                    asm,
                    stream
                )
                .Compile();
        }

        public static Assembly Load<TData>(MemoryStream image)
        {
            if (s_loader is null)
                return Assembly.Load(image.ToArray());

            image.Seek(0, SeekOrigin.Begin);

            return s_loader(typeof(TData).Assembly, image);
        }
    }
}
