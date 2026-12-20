/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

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

            TokenizationResult result = TryReadBlockKeywordExpression(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new WhileToken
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
