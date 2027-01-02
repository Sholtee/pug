/********************************************************************************
* Tokens.When.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>when</c> token inside a case block.
    /// </summary>
    /// <example><code><![CDATA[when "admin"]]></code></example>
    internal sealed record WhenToken : KeywordExpressionToken
    {
        private const string c_keyword = "when";

        public static TokenizationResult TryTokenize(LexerState state, out WhenToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadExpressionStart(source, c_keyword, 0, out int start))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            ExpressionResult result = ReadBlockExpression(state, start);
            token = new WhenToken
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
