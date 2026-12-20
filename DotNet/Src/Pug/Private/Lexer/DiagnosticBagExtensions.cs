/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.Lexer
{
    using CodeAnalysis;

    /// <summary>
    /// Extends <see cref="DiagnosticBag"/> to report template and embedded C# errors during tokenization.
    /// </summary>
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            /// <summary>
            /// Reports a lexer error with optional template source information.
            /// </summary>
            public void AddLexerError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) => self.AddError
            (
                DiagnosticOrigin.Lexer,
                code,
                message,
                location,
                document
            );

            /// <summary>
            /// Reports a Roslyn error at the template location selected by its tokenizer.
            /// </summary>
            public void AddLexerError(RoslynDiagnostic diagnostic, SourceLocation location, SourceDocument? document) => self.Add
            (
                diagnostic.ToPugDiagnostic
                (
                    DiagnosticOrigin.Lexer,
                    location,
                    document
                )
            );
        }
    }
}
