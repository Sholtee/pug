/********************************************************************************
* Compiler.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.Compilation
{
    using CodeAnalysis;
    using Properties;

    /// <summary>
    /// Compiles Roslyn syntax trees into managed assemblies.
    /// </summary>
    internal static class Compiler
    {
        private static void AddDiagnostics(IEnumerable<RoslynDiagnostic> source, DiagnosticBag diagnostics)
        {
            foreach (RoslynDiagnostic diagnostic in source)
            {
                SourceLocation? location = null;
                SourceDocument? document = null;

                if (diagnostic.Location.GetMappedLineSpan() is { IsValid: true, HasMappedPath: true } mapped)
                {
                    location = new SourceLocation(mapped.StartLinePosition.Line + 1, mapped.StartLinePosition.Character + 1);
                    document = new SourceDocument(mapped.Path);
                }

                diagnostics.Add
                (
                    new Diagnostic
                    (
                        diagnostic.Id,
                        diagnostic.GetMessage(Resources.Culture),
                        (DiagnosticSeverity) diagnostic.Severity,
                        location,
                        document
                    )
                    {
                        Origin = DiagnosticOrigin.Compilation
                    }
                );
            }
        }

        /// <summary>
        /// Creates the C# compilation shared by diagnostics queries and emission.
        /// </summary>
        public static CSharpCompilation CreateCompilation(CompilationUnitSyntax compilationUnit, string assemblyName, IEnumerable<MetadataReference> references, CSharpParseOptions? parseOptions)
        {
            SyntaxTree syntaxTree = CSharpSyntaxTree.Create
            (
                compilationUnit,
                parseOptions ?? CSharpParseOptions.Latest,
                path: $"{assemblyName}.g.cs"
            );

            return CSharpCompilation.Create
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
        }

        /// <summary>
        /// Collects syntax, declaration, and binding diagnostics without emitting an assembly.
        /// </summary>
        public static void GetDiagnostics(CSharpCompilation compilation, DiagnosticBag diagnostics, CancellationToken cancellationToken = default) => AddDiagnostics
        (
            compilation.GetDiagnostics(cancellationToken),
            diagnostics
        );

        /// <summary>
        /// Emits the compilation and collects all diagnostics, including warnings on success.
        /// </summary>
        public static bool TryEmit(CSharpCompilation compilation, Stream output, DiagnosticBag diagnostics, CancellationToken cancellationToken = default)
        {
            EmitResult result = compilation.Emit(output, cancellationToken: cancellationToken);
            AddDiagnostics(result.Diagnostics, diagnostics);

            if (result.Success && output.CanSeek)
                output.Seek(0, SeekOrigin.Begin);

            return result.Success;
        }
    }
}
