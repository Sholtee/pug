/********************************************************************************
* Tokens.Else.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else]]></code></example>
    internal sealed record ElseToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            const string keyword = "else";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            int tokenEnd = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!source.IsEndOfLine(tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new ElseToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
