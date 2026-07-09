/********************************************************************************
* Tokens.Dot.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>dot</c> token that starts a pipeless text block after a tag.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record DotToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return TokenizationFailure.Instance;

            int tokenEnd = source.Skip(1, " \t") + 1;

            if (source.Peek(tokenEnd) is not '\n' && (source.Peek(tokenEnd) is not '\r' || source.Peek(tokenEnd + 1) is not '\n'))
                return TokenizationFailure.Instance;

            Location start = source.Location;

            List<Token> tokens =
            [
                new DotToken
                {
                    Start = start,
                    End = source.Consume(tokenEnd)
                }
            ];

            bool firstLine = true;

            while (LineIndentation.TryRead(state, out LineIndentation lineIndentation))
            {
                if (source.Peek(lineIndentation.PrefixLength) is not (-1 or '\r' or '\n') && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                    break;

                Location
                    lineStart = source.Location,
                    contentStart = source.Consume(lineIndentation.PrefixLength);

                if (!firstLine)
                    tokens.Add
                    (
                        new TextToken
                        {
                            Start = lineStart,
                            End = contentStart,
                            Value = "\n"
                        }
                    );

                firstLine = false;

                while (source.Peek(0) is not (-1 or '\r' or '\n'))
                {
                    TokenizationSuccess? success = TextToken.TryTokenize(state) as TokenizationSuccess;

                    if (success is null)
                    {
                        success = TextInterpolationToken.TryTokenize(state) as TokenizationSuccess;

                        if (success is null)
                            return TokenizationFailure.Instance;
                    }

                    tokens.AddRange(success.Tokens);
                }
            }

            return new TokenizationSuccess(tokens);
        }
    }
}
