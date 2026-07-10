/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    using Properties;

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

            if (source.Peek(1) is not '{')
                return TokenizationFailure.Instance;

            if (!TryReadEnclosedExpression(source, 1, out ReadOnlySpan<char> value, out int tokenEnd) || value.IsEmpty)
                throw new InvalidOperationException(Resources.Interpolation_InvalidExpression);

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
