/********************************************************************************
* Tokens.When.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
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

        public static bool TryTokenize(LexerState state, out WhenToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadBlockKeywordExpression(source, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd))
                return false;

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

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
