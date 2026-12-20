/********************************************************************************
* DiagnosticsTarget.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

namespace Pug.Fuzz
{
    using Compilation;

    /// <summary>
    /// Checks diagnostic severity through lowering and Roslyn analysis without emitting a renderer.
    /// </summary>
    internal static class DiagnosticsTarget
    {
        private static readonly TemplateCompiler s_compiler = new
        (
            new CompilationOptions
            {
                SourceFactory = static _ => throw new FileNotFoundException()
            }
        );

        public static void Run(string input)
        {
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>(input);

            if (result.IsSuccess == result.Diagnostics.Any(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error))
                throw new InvalidOperationException
                (
                    result.IsSuccess
                        ? "GetDiagnosticsText reported success with an error diagnostic."
                        : "GetDiagnosticsText reported failure without an error diagnostic."
                );
        }
    }
}
