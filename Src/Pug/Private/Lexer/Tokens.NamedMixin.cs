/********************************************************************************
* Tokens.NamedMixin.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;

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

        /// <summary>
        /// Reads parenthesized C# syntax, including explicitly continued lines.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the syntax starts.</param>
        /// <param name="parse">The parser used to create the syntax node.</param>
        /// <param name="syntax">The parsed syntax node when parsing succeeds.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the closing parenthesis.</param>
        /// <returns><see langword="true"/> when parsing succeeds; otherwise, <see langword="false"/> after reporting an error.</returns>
        protected static bool TryReadParenthesizedSyntax
        (
            LexerState state,
            int start,
            ParenthesizedSyntaxReaderDelegate parse,
            [NotNullWhen(true)] out TSyntax? syntax,
            out int tokenEnd
        )
        {
            SourceReader source = state.Source;

            syntax = parse
            (
                ReadExpressionInput(source, start),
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

            if (!valid)
            {
                syntax = null;
                tokenEnd = 0;
                return false;
            }

            tokenEnd = start + close.Span.End;
            return true;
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
