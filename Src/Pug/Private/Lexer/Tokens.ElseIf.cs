/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : KeywordExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string c_keyword = "else";

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal) || c_inlineWhitespaceCharacters.AsSpan().IndexOf((char) source.Peek(c_keyword.Length)) < 0)
                return false;

            if (!TryReadKeywordExpression(source, "if", c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters), out ExpressionSyntax expression, out int tokenEnd))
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

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("else if ");
            writer.WriteInline(Expression.ToFullString());
        }
    }
}
