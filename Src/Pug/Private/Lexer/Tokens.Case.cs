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

        public static bool TryTokenize(LexerState state, out CaseToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd))
                return false;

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

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
