/********************************************************************************
* Compiler.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;

namespace Pug.Compilation
{
    using Properties;

    /// <summary>
    /// Compiles Roslyn syntax trees into managed assemblies.
    /// </summary>
    internal static class Compiler
    {
        /// <summary>
        /// Emits <paramref name="compilationUnit"/> to <paramref name="output"/>.
        /// </summary>
        public static void Emit(CompilationUnitSyntax compilationUnit, string assemblyName, IEnumerable<MetadataReference> references, Stream output)
        {
            SyntaxTree syntaxTree = CSharpSyntaxTree.Create
            (
                compilationUnit,
                new CSharpParseOptions(LanguageVersion.Latest)
            );

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                assemblyName,
                [syntaxTree],
                references,
                new CSharpCompilationOptions
                (
                    OutputKind.DynamicallyLinkedLibrary,
                    optimizationLevel: OptimizationLevel.Release
                )
            );

            EmitResult result = compilation.Emit(output);
            
            if (!result.Success)
            {
                string errors = string.Join
                (
                    Environment.NewLine,
                    result
                        .Diagnostics
                        .Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
                        .Select(static diagnostic => diagnostic.ToString())
                );

                throw new InvalidOperationException(string.Format(Resources.Compiler_CompilationFailed, errors));
            }

            if (output.CanSeek)
                output.Seek(0, SeekOrigin.Begin);
        }
    }
}
