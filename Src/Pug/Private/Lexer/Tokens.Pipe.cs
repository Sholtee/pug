/********************************************************************************
* Tokens.Pipe.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>pipe</c> token that starts a pipe-prefixed text line.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record PipeToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '|')
                return TokenizationFailure.Instance;

            List<Token> tokens =
            [
                new PipeToken
                {
                    Start = source.Location,
                    End = source.Consume(1)
                }
            ];

            if (source.Peek(0) is ' ')
                source.Consume(1);

            while (source.Peek(0) is not (-1 or '\r' or '\n'))
            {
                TokenizationSuccess? success = TextToken.TryTokenize(state) as TokenizationSuccess;

                if (success is null)
                {
                    success = TextInterpolationToken.TryTokenize(state) as TokenizationSuccess;

                    if (success is null)
                        break;
                }

                tokens.AddRange(success.Tokens);
            }

            return new TokenizationSuccess(tokens);
        }
    }
}
