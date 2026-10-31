/********************************************************************************
* Tokens.Case.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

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

            TokenizationResult result = TryReadKeywordExpression(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);
            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new CaseToken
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
