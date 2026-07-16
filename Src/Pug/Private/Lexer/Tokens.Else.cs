/********************************************************************************
* Tokens.Else.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else]]></code></example>
    internal sealed record ElseToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string keyword = "else";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            tokens.Add
            (
                new ElseToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
