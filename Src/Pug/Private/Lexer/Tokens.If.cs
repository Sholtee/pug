/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>if</c> token for an <c>if</c> or <c>unless</c> conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : KeywordExpressionToken
    {
        private const string c_keyword = "if";

        public static bool TryTokenize(LexerState state, out IfToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (TryReadBlockKeywordExpression(source, c_keyword, out ExpressionSyntax expression, out int tokenEnd))
            {
                token = new IfToken
                {
                    Expression = expression,
                    SourceSpan = new
                    (
                        source.Document,
                        source.Location,
                        source.Consume(tokenEnd)
                    )
                };
                return true;
            }

            if (TryReadBlockKeywordExpression(source, "unless", out expression, out tokenEnd))
            {
                token = new IfToken
                {
                    Expression = SyntaxFactory.PrefixUnaryExpression
                    (
                        SyntaxKind.LogicalNotExpression,
                        SyntaxFactory.ParenthesizedExpression(expression)
                    ),
                    SourceSpan = new
                    (
                        source.Document,
                        source.Location,
                        source.Consume(tokenEnd)
                    )
                };
                return true;
            }

            return false;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Expression.ToFullString());
        }
    }
}
