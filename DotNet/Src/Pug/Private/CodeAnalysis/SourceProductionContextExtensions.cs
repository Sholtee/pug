/********************************************************************************
* SourceProductionContextExtensions.cs                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Extends <see cref="SourceProductionContext"/> to publish template generation results through Roslyn.
    /// </summary>
    internal static class SourceProductionContextExtensions
    {
        extension(SourceProductionContext context)
        {
            /// <summary>
            /// Adds a compilation unit to the generated sources using UTF-8 encoding.
            /// </summary>
            /// <param name="hintName">The unique name used to identify the generated source.</param>
            /// <param name="unit">The compilation unit to emit.</param>
            public void AddSource(string hintName, CompilationUnitSyntax unit) => context.AddSource
            (
                hintName,
                SourceText.From(unit.ToFullString(), Encoding.UTF8)
            );

            /// <summary>
            /// Reports each supplied diagnostic, optionally assigning a fallback location to diagnostics without one.
            /// </summary>
            /// <param name="diagnostics">The diagnostics to report, or <see langword="null"/> to report none.</param>
            /// <param name="fallback">The location assigned to diagnostics whose location is <see cref="Location.None"/>.</param>
            public void ReportDiagnostics(IEnumerable<RoslynDiagnostic>? diagnostics, Location? fallback = null)
            {
                if (diagnostics is null)
                    return;

                foreach (RoslynDiagnostic diagnostic in diagnostics)
                    context.ReportDiagnostic
                    (
                        diagnostic.Location == Location.None && fallback is not null
                            ? diagnostic.WithLocation(fallback)
                            : diagnostic
                    );
            }
        }
    }
}
