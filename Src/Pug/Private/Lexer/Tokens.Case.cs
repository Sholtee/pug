/********************************************************************************
* Tokens.Case.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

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

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, c_keyword, out ExpressionSyntax expression, out int tokenEnd))
                return false;

            tokens.Add
            (
                new CaseToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Expression = expression,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Expression.ToFullString());
        }
    }
}
