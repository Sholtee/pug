/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : KeywordExpressionToken
    {
        private const string
            c_keyword = "else",
            c_if = "if";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal) || c_inlineWhitespaceCharacters.AsSpan().IndexOf((char) source.Peek(c_keyword.Length)) < 0)
                return false;

            if (!TryReadBlockKeywordExpression(source, c_if, c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters), out ExpressionSyntax expression, out int tokenEnd))
                return false;

            tokens.Add
            (
                new ElseIfToken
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
            output.Write($"{c_keyword} {c_if} ");
            output.Write(Expression.ToFullString());
        }
    }
}
