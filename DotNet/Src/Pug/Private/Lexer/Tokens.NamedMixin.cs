/********************************************************************************
* Tokens.NamedMixin.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Lexer
{
    /// <summary>
    /// Base type for tokens that name a mixin.
    /// </summary>
    /// <typeparam name="TSyntax">The type of input list syntax captured by the token.</typeparam>
    internal abstract record NamedMixinToken<TSyntax> : CSharpInputToken where TSyntax : CSharpSyntaxNode
    {
        protected delegate TSyntax ParenthesizedSyntaxReaderDelegate(string input, int offset, CSharpParseOptions options, bool consumeFullText);

        protected readonly record struct ParenthesizedSyntax(TSyntax Syntax, int TokenEnd);

        /// <summary>
        /// Reads parenthesized C# syntax, including explicitly continued lines.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the syntax starts.</param>
        /// <param name="parse">The parser used to create the syntax node.</param>
        /// <param name="result">The parsed syntax and the offset immediately after the closing parenthesis on success.</param>
        /// <returns><see langword="true"/> when parsing succeeds; otherwise, <see langword="false"/> after reporting an error.</returns>
        protected static bool TryReadParenthesizedSyntax(LexerState state, int start, ParenthesizedSyntaxReaderDelegate parse, out ParenthesizedSyntax result)
        {
            SourceReader source = state.Source;
            TSyntax syntax = parse
            (
                ReadExpressionInput(state, start),
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: false
            );

            SyntaxToken close = syntax.GetLastToken(includeZeroWidth: true);
            bool valid = true;
            foreach (RoslynDiagnostic diagnostic in syntax.GetDiagnostics())
            {
                int offset = diagnostic.Location.SourceSpan.Start;
                if
                (
                    diagnostic.Severity is not RoslynDiagnosticSeverity.Error ||
                    offset > close.Span.End ||
                    (offset == close.Span.End && !close.IsMissing)
                )
                    continue;

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(start + offset),
                    source.Document
                );
                valid = false;
            }

            result = valid ? new ParenthesizedSyntax(syntax, start + close.Span.End) : default;
            return valid;
        }

        /// <summary>
        /// Gets the mixin name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the input list captured by the token, or <see langword="null" /> when none was provided.
        /// </summary>
        public required TSyntax? InputList { get; init; }
    }
}
