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

            // The opening nonblank text line defines the indentation stripped from the
            // whole pipeless block. Later lines consume at most this many indentation
            // characters, leaving any additional leading spaces as text content.
            int? blockIndent = null;
            bool firstLine = true;

            while (LineIndentation.TryRead(state, out LineIndentation lineIndentation))
            {
                bool blankLine = source.Peek(lineIndentation.PrefixLength) is -1 or '\r' or '\n';

                if (!blankLine)
                {
                    if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
                        break;

                    if (!blockIndent.HasValue)
                        blockIndent = lineIndentation.Indents;
                }

                int contentPrefixLength = lineIndentation.LineBreakLength;

                // Consume the physical newline plus the block indentation prefix. If a
                // line is less indented than the opening content line but still inside
                // the block, consume only the indentation that is actually present.
                if (blockIndent is int indents)
                    contentPrefixLength += lineIndentation.Indents > indents ? indents : lineIndentation.Indents;
                else
                    contentPrefixLength = lineIndentation.PrefixLength;

                Location
                    lineStart = source.Location,
                    contentStart = source.Consume(contentPrefixLength);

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
                            break;
                    }

                    tokens.AddRange(success.Tokens);
                }
            }

            return new TokenizationSuccess(tokens);
        }
    }
}
