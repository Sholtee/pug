/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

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

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadBlockKeywordExpression(source, c_keyword, out ExpressionSyntax expression, out int tokenEnd))
                return false;

            tokens.Add
            (
                new WhileToken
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
