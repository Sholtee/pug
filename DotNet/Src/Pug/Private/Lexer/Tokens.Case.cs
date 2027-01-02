/********************************************************************************
* Tokens.Case.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>case</c> token that starts a switch-style selection.
    /// </summary>
    /// <example><code><![CDATA[case role]]></code></example>
    internal sealed record CaseToken : KeywordExpressionToken
    {
        private const string c_keyword = "case";

        public static TokenizationResult TryTokenize(LexerState state, out CaseToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadExpressionStart(source, c_keyword, 0, out int start))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            ExpressionResult result = ReadLineExpression(state, start);
            token = new CaseToken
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
