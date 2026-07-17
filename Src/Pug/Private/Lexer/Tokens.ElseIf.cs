/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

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

            const string keyword = "else";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal) || source.Peek(keyword.Length) is not (' ' or '\t'))
                return false;

            int ifStart = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!TryReadKeywordExpression(source, "if", out string value, out int tokenEnd, ifStart))
                return false;

            tokens.Add
            (
                new ElseIfToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
