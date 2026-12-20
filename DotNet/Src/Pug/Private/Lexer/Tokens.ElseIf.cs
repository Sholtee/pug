/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : KeywordExpressionToken
    {
        private const string
            c_keyword = "else",
            c_if = "if";

        public static TokenizationResult TryTokenize(LexerState state, out ElseIfToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal) || c_inlineWhitespaceCharacters.AsSpan().IndexOf((char) source.Peek(c_keyword.Length)) < 0)
                return TokenizationResult.NoMatch;

            TokenizationResult result = TryReadBlockKeywordExpression
            (
                state,
                c_if,
                c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters),
                out CSharpSyntax<ExpressionSyntax> expression,
                out int tokenEnd
            );
            if (result is not TokenizationResult.Matched)
                return result;

            token = new ElseIfToken
            {
                Expression = expression,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} {c_if} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
