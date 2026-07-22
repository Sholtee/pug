/********************************************************************************
* Tokens.NamedMixinToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for tokens that name a mixin.
    /// </summary>
    internal abstract record NamedMixinToken : Token
    {
        protected const string c_spaces = " \t";

        /// <summary>
        /// Reads parenthesized C# syntax from the current line.
        /// </summary>
        /// <typeparam name="TSyntax">The type of syntax to read.</typeparam>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the syntax starts.</param>
        /// <param name="parse">The parser used to create the syntax node.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the closing parenthesis.</param>
        /// <returns>The parsed syntax node.</returns>
        protected static TSyntax ReadParenthesizedSyntax<TSyntax>(SourceReader source, int start, Func<string, int, CSharpParseOptions?, bool, TSyntax> parse, out int tokenEnd) where TSyntax : CSharpSyntaxNode
        {
            TSyntax syntax = parse
            (
                source.ReadUntil(start, "\r\n").ToString(),
                0,
                CSharpParseOptions.Default,
                false
            );

            SyntaxToken close = syntax.GetLastToken(includeZeroWidth: true);

            int? errorOffset = close.IsMissing
                ? close.SpanStart
                : syntax
                    .GetDiagnostics()
                    .FirstOrDefault(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error && diagnostic.Location.SourceSpan.Start < close.Span.End)?
                    .Location.SourceSpan.Start;

            if (errorOffset is { } offset)
                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + offset));

            tokenEnd = start + close.Span.End;

            return syntax;
        }

        /// <summary>
        /// Gets the mixin name.
        /// </summary>
        public required string Name { get; init; }
    }
}
