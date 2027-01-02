/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>while</c> token for a C# while loop.
    /// </summary>
    /// <example><code><![CDATA[while n < 5]]></code></example>
    internal sealed record WhileToken : KeywordExpressionToken
    {
        private const string c_keyword = "while";

        public static TokenizationResult TryTokenize(LexerState state, out WhileToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadExpressionStart(source, c_keyword, 0, out int start))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            ExpressionResult result = ReadBlockExpression(state, start);
            token = new WhileToken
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
            output.Write($"{c_keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
