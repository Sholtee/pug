/********************************************************************************
* Tokens.UnbufferedCode.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an unbuffered C# code token.
    /// </summary>
    /// <example><code><![CDATA[- var title = "Pug"]]></code></example>
    internal sealed record UnbufferedCodeToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '-')
                return false;

            SourceLocation start = source.Location;
            int valueStart = source.Skip(1, " \t") + 1;

            tokens.Add
            (
                source.IsEndOfLine(valueStart) ? TryTokenizeBlock() : TryTokenizeStatement()
            );

            return true;

            UnbufferedCodeToken TryTokenizeStatement()
            {
                ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");
                if (value.IsEmpty)
                    throw new LexerException(Resources.UnbufferedCodeToken_EmptyCode, source.GetLocation(valueStart));

                return new UnbufferedCodeToken
                {
                    Start = start,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length)
                };
            }

            UnbufferedCodeToken TryTokenizeBlock()
            {
                StringBuilder value = new();

                int tokenEnd = valueStart;
                int? blockIndent = null;

                bool
                    firstLine = true,
                    hasCode = false;

                while (LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation))
                {
                    if (!source.IsEndOfLine(tokenEnd + lineIndentation.PrefixLength))
                    {
                        if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
                            break;

                        // Block code consumes line prefixes without producing layout tokens.
                        // Record its first nonblank indentation so a later space-indented line
                        // cannot silently follow an unrecorded tab, as in:
                        // -
                        // <TAB>code
                        //   p
                        state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

                        if (!blockIndent.HasValue)
                            blockIndent = lineIndentation.Indents;
                    }

                    int contentPrefixLength = lineIndentation.PrefixLength;

                    if (blockIndent is int indents)
                        contentPrefixLength = lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, indents);

                    int
                        contentStart = tokenEnd + contentPrefixLength,
                        contentLength = source.ReadUntil(contentStart, "\r\n").Length;

                    if (!firstLine)
                        value.Append('\n');

                    firstLine = false;

                    if (contentLength > 0)
                    {
                        ReadOnlySpan<char> line = source.Read(contentStart, contentLength);

                        // Validate without allocating per-line strings that the block contains
                        // more than whitespace. Once code is found, later lines need no scan.
                        for (int index = 0; index < line.Length && !hasCode; index++)
                            hasCode = !char.IsWhiteSpace(line[index]);

                        source.AppendTo(value, contentStart, contentLength);
                    }

                    tokenEnd = contentStart + contentLength;
                }

                if (!hasCode)
                    throw new LexerException(Resources.UnbufferedCodeToken_EmptyCode, source.GetLocation(tokenEnd));

                SourceLocation end = source.Consume(tokenEnd);

                return new UnbufferedCodeToken
                {
                    Start = start,
                    Value = value.ToString(),
                    End = end
                };
            }
        }
    }
}
