/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>if</c> token for an <c>if</c> or <c>unless</c> conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : KeywordExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (TryReadKeywordExpression(source, "if", out ExpressionSyntax expression, out int tokenEnd))
            {
                tokens.Add
                (
                    new IfToken
                    {
                        Document = source.Document,
                        Start = source.Location,
                        Expression = expression,
                        End = source.Consume(tokenEnd)
                    }
                );
                return true;
            }

            if (TryReadKeywordExpression(source, "unless", out expression, out tokenEnd))
            {
                tokens.Add
                (
                    new IfToken
                    {
                        Document = source.Document,
                        Start = source.Location,
                        Expression = SyntaxFactory.PrefixUnaryExpression
                        (
                            SyntaxKind.LogicalNotExpression,
                            SyntaxFactory.ParenthesizedExpression(expression)
                        ),
                        End = source.Consume(tokenEnd)
                    }
                );
                return true;
            }

            return false;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("if ");
            writer.WriteInline(Expression.ToFullString());
        }
    }
}
