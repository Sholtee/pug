/********************************************************************************
* Tokens.NamedMixinToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Base type for tokens that name a mixin.
    /// </summary>
    /// <typeparam name="TSyntax">The type of input list syntax captured by the token.</typeparam>
    internal abstract record NamedMixinToken<TSyntax> : Token where TSyntax : CSharpSyntaxNode
    {
        protected delegate TSyntax ParenthesizedSyntaxReaderDelegate(string input, int offset, CSharpParseOptions options, bool consumeFullText);

        /// <summary>
        /// Reads parenthesized C# syntax from the current line.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the syntax starts.</param>
        /// <param name="parse">The parser used to create the syntax node.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the closing parenthesis.</param>
        /// <returns>The parsed syntax node.</returns>
        protected static TSyntax ReadParenthesizedSyntax(LexerState state, int start, ParenthesizedSyntaxReaderDelegate parse, out int tokenEnd)
        {
            SourceReader source = state.Source;

            TSyntax syntax = parse
            (
                source.ReadUntil(start, c_lineBreakCharacters).ToString(),
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: false
            );

            SyntaxToken close = syntax.GetLastToken(includeZeroWidth: true);

            int? errorOffset = close.IsMissing
                ? close.SpanStart
                : syntax
                    .GetDiagnostics()
                    .FirstOrDefault(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error && diagnostic.Location.SourceSpan.Start < close.Span.End)?
                    .Location
                    .SourceSpan
                    .Start;

            if (errorOffset is { } offset)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + offset), source.Document);

            tokenEnd = start + close.Span.End;

            return syntax;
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
