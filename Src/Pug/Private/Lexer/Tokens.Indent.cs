/********************************************************************************
* Tokens.Indent.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

namespace Pug.Internals
{
    using Pug.Properties;

    /// <summary>
    /// Represents an <c>indent</c> token emitted when a nested block begins.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One]]></code></example>
    internal sealed record IndentToken : ValueToken<int>
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            IndentationContext indentation = state.Indentation;

            // Indentation tokens are only considered immediately after a physical line break.
            int lineBreakLength = source.Peek(0) switch
            {
                '\n' => 1,
                '\r' when source.Peek(1) == '\n' => 2,
                _ => -1
            };
            if (lineBreakLength is -1)
                return TokenizationFailure.Instance;

            int indents = CountIndentation(source, indentation, lineBreakLength);

            Location
                end = source.Commit(lineBreakLength + indents),
                start = new(end.Line, 1);

            // The consumed line contained no statement, so keep the next physical line break for the next scan.
            if (source.Peek(0) is '\r' or '\n')
                return new TokenizationSuccess
                (
                    new NewlineToken
                    {
                        Start = start,
                        End = start
                    }
                );

            if (indents < indentation.CurrentIndent)
            {
                // Outdents may close several nested blocks at once, but only to a previously seen indentation column.
                int outdentCount = 0;

                while (indentation.CurrentIndent > indents)
                {
                    if (indentation.NextIndent < indents)
                        throw new InvalidOperationException
                        (
                            string.Format
                            (
                                Resources.IndentToken_InconsistentIndentation,
                                indentation.NextIndent,
                                indentation.CurrentIndent
                            )
                        );

                    outdentCount++;
                    indentation.PopIndent();
                }

                return new TokenizationSuccess
                (
                    Enumerable.Repeat
                    (
                        new OutdentToken
                        {
                            Start = start,
                            End = new Location(end.Line, indentation.CurrentIndent + 1)
                        },
                        outdentCount
                    )
                );
            }

            if (indents != 0 && indents != indentation.CurrentIndent)
            {
                // Any greater indentation starts exactly one nested block, regardless of the column distance.
                indentation.PushIndent(indents);

                return new TokenizationSuccess
                (
                    new IndentToken
                    {
                        Start = start,
                        End = end,
                        Value = indents
                    }
                );
            }

            // Same-column line breaks are ordinary sibling separators.
            return new TokenizationSuccess
            (
                new NewlineToken
                {
                    Start = start,
                    End = new Location(end.Line, Math.Min(indentation.CurrentIndent, indents) + 1)
                }
            );
        }

        private static int CountIndentation(SourceReader source, IndentationContext indentation, int offset)
        {
            char? indentCharacter = indentation.IndentCharacter;
            int count = 0;

            // Once a file chooses spaces or tabs for indentation, every following indentation prefix must match it.
            while (source.Peek(offset + count) is { } current and (' ' or '\t'))
            {
                indentCharacter ??= (char) current;

                if (current != indentCharacter)
                    throw new InvalidOperationException(Resources.IndentToken_MixedIndentation);

                count++;
            }

            indentation.IndentCharacter ??= indentCharacter;

            return count;
        }
    }
}
