/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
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

        public static bool TryTokenize(LexerState state, out WhileToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadBlockKeywordExpression(source, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd))
                return false;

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

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
