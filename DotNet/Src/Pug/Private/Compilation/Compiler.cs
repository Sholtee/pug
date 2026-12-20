/********************************************************************************
* Compiler.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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
        #region Private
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
                    diagnostic.ToPugDiagnostic(DiagnosticOrigin.Compilation, location, document)
                );
            }
        }
        #endregion

        /// <summary>
        /// Creates release library options, enabling Roslyn's internal accessibility bypass on request.
        /// </summary>
        public static CSharpCompilationOptions CreateOptions(bool ignoreAccessibility)
        {
            CSharpCompilationOptions options = new
            (
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                nullableContextOptions: NullableContextOptions.Annotations,
                metadataImportOptions: ignoreAccessibility ? MetadataImportOptions.All : MetadataImportOptions.Public
            );

            if (ignoreAccessibility)
            {
                const string c_ignoreAccessibilityFlag = "IgnoreAccessibility";

                if
                (
                    typeof(CSharpCompilationOptions).GetProperty("TopLevelBinderFlags", BindingFlags.Instance | BindingFlags.NonPublic) is not { SetMethod: not null, PropertyType.IsEnum: true } flags ||
                    !Enum.IsDefined(flags.PropertyType, c_ignoreAccessibilityFlag)
                )
                    throw new NotSupportedException(Resources.Compiler_AccessibilityBypassUnavailable);

                flags.SetValue
                (
                    options,
                    Enum.Parse(flags.PropertyType, c_ignoreAccessibilityFlag)
                );
            }

            return options;
        }

        /// <summary>
        /// Creates the C# compilation shared by diagnostics queries and emission.
        /// </summary>
        public static CSharpCompilation CreateCompilation
        (
            CompilationUnitSyntax compilationUnit,
            string assemblyName,
            IEnumerable<MetadataReference> references,
            CSharpParseOptions? parseOptions,
            CSharpCompilationOptions? options = null
        ) => CSharpCompilation.Create
        (
            assemblyName,
            [
                CSharpSyntaxTree.Create
                (
                    compilationUnit,
                    parseOptions ?? CSharpParseOptions.Latest,
                    path: $"{assemblyName}.g.cs"
                )
            ],
            references,
            options ?? CreateOptions(ignoreAccessibility: false)
        );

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
