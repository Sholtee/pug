/********************************************************************************
* Tokens.Path.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>path</c> token containing the path that follows <c>extends</c> or <c>include</c>.
    /// </summary>
    /// <example><code><![CDATA[include includes/nav.pug]]></code></example>
    internal sealed record PathToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not ' ')
                return TokenizationFailure.Instance;

            ReadOnlySpan<char> rawValue = source.ReadUntil(1, "\r\n");

            if (rawValue.ToString().Trim() is not { Length: > 0 } value)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new PathToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(rawValue.Length + 1)
                }
            );
        }
    }
}
