/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            const string keyword = "else";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal) || source.Peek(keyword.Length) is not (' ' or '\t'))
                return TokenizationFailure.Instance;

            int ifStart = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!TryReadKeywordExpression(source, "if", out string value, out int tokenEnd, ifStart))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new ElseIfToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
