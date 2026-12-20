/********************************************************************************
* Tokens.When.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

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

            TokenizationResult result = TryReadBlockKeywordExpression(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);
            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new WhenToken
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
            output.Write($"{c_keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
