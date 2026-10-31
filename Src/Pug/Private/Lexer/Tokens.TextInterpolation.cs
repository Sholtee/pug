/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record TextInterpolationToken : RenderedValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out TextInterpolationToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            bool mustEscape;

            switch (source.Peek(0))
            {
                case '#':
                    mustEscape = true;
                    break;

                case '!':
                    mustEscape = false;
                    break;

                default:
                    return TokenizationResult.NoMatch;
            }

            if (source.Peek(1) is not '{')
                return TokenizationResult.NoMatch;

            if (!TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd))
                return TokenizationResult.Error;

            token = new TextInterpolationToken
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
            output.Write(MustEscape ? "#{" : "!{");
            output.Write(Expression.Syntax.ToFullString());
            output.Write("}");
        }
    }
}
