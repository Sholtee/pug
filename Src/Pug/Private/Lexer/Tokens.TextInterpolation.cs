/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record TextInterpolationToken : RenderedValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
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
                    return false;
            }

            if (source.Peek(1) is not '{')
                return false;

            string value = ReadExpression(source, 2, '}', out int tokenEnd);

            tokens.Add
            (
                new TextInterpolationToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd),
                    MustEscape = mustEscape
                }
            );

            return true;
        }
    }
}
