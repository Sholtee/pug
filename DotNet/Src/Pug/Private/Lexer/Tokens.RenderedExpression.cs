/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents a rendered expression token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record RenderedExpressionToken : RenderedValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out RenderedExpressionToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int valueStart;
            bool mustEscape;

            switch (source.Peek(0))
            {
                case '=':
                    valueStart = 1;
                    mustEscape = true;
                    break;

                case '!' when source.Peek(1) == '=':
                    valueStart = 2;
                    mustEscape = false;
                    break;

                default:
                    return TokenizationResult.NoMatch;
            }

            valueStart += source.Skip(valueStart, c_inlineWhitespaceCharacters);

            if (source.IsEndOfLine(valueStart))
                return TokenizationResult.NoMatch;

            if (!TryReadExpression(state, valueStart, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd))
                return TokenizationResult.Error;

            token = new RenderedExpressionToken
            {
                Expression = expression,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                ),
                MustEscape = mustEscape
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? "= " : "!= ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
