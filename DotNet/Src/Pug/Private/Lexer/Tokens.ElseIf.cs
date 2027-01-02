/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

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

            int ifStart = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!TryReadExpressionStart(source, c_if, ifStart, out int start))
                return TokenizationResult.NoMatch;

            ExpressionResult result = ReadBlockExpression(state, start);
            token = new ElseIfToken
            {
                Expression = result.Expression,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(result.TokenEnd)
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
