/********************************************************************************
* SourceProductionContextExtensions.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Pug.CodeAnalysis
{
    internal static class SourceProductionContextExtensions
    {
        extension(SourceProductionContext context)
        {
            public void AddSource(string hintName, CompilationUnitSyntax unit) => context.AddSource
            (
                hintName,
                SourceText.From(unit.ToFullString(), Encoding.UTF8)
            );

            public void ReportDiagnostics(IEnumerable<Diagnostic>? diagnostics, Location? fallback = null)
            {
                if (diagnostics is null)
                    return;

                foreach (Diagnostic diagnostic in diagnostics)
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
