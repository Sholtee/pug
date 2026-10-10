/********************************************************************************
* Compiler.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;

namespace Pug.Compilation
{
    using CodeAnalysis;
    using Exceptions;
    using Properties;

    /// <summary>
    /// Compiles Roslyn syntax trees into managed assemblies.
    /// </summary>
    internal static class Compiler
    {
        /// <summary>
        /// Emits <paramref name="compilationUnit"/> to <paramref name="output"/>.
        /// </summary>
        public static void Emit
        (
            CompilationUnitSyntax compilationUnit,
            string assemblyName,
            IEnumerable<MetadataReference> references,
            CSharpParseOptions? parseOptions,
            Stream output,
            CancellationToken cancellationToken = default
        )
        {
            SyntaxTree syntaxTree = CSharpSyntaxTree.Create
            (
                compilationUnit,
                parseOptions ?? CSharpParseOptions.Latest,
                path: $"{assemblyName}.g.cs"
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

            EmitResult result = compilation.Emit(output, cancellationToken: cancellationToken);

            if (!result.Success)
            {
                CompilationException compilationException = new(result.Diagnostics);

                ImmutableList<SourceDiagnostic> sourceErrorDiagnostics = ImmutableList<SourceDiagnostic>.Empty;

                foreach (Diagnostic diagnostic in result.Diagnostics)
                {
                    if (diagnostic.Location.GetMappedLineSpan() is not { IsValid: true, HasMappedPath: true } mapped || diagnostic.Severity is not DiagnosticSeverity.Error)
                        continue;

                    sourceErrorDiagnostics = sourceErrorDiagnostics.Add
                    (
                        new SourceDiagnostic
                        (
                            diagnostic.GetMessage(Resources.Culture),
                            (SourceDiagnosticSeverity) diagnostic.Severity,
                            new SourceLocation(mapped.StartLinePosition.Line + 1, mapped.StartLinePosition.Character + 1),
                            new SourceDocument(mapped.Path)
                        )
                        {
                            Code = diagnostic.Id,
                            Origin = SourceDiagnosticOrigin.Compilation
                        }
                    );
                }

                if (sourceErrorDiagnostics.Count > 0)
                    throw SourceException.FromDiagnostics(sourceErrorDiagnostics, compilationException);

                throw compilationException;
            }

            if (output.CanSeek)
                output.Seek(0, SeekOrigin.Begin);
        }
    }
}
