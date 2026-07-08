/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record TextInterpolationToken : RenderedValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            bool mustEscape;

            switch (source.Peek(0))
            {
                case '#':
                    mustEscape = true;
                    break;

                case '!':
                    mustEscape = false;
                    break;

                default:
                    return TokenizationFailure.Instance;
            }

            if (source.Peek(1) is not '{' || !TryReadEnclosedExpression(source, 1, out ReadOnlySpan<char> value, out int tokenEnd) || value.IsEmpty)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new TextInterpolationToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(tokenEnd),
                    MustEscape = mustEscape
                }
            );
        }
    }
}
