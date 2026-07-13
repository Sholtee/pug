/********************************************************************************
* Tokens.PipelessText.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Holds indentation state for one pipeless text block.
    /// </summary>
    internal sealed class PipelessTextContext
    {
        /// <summary>
        /// Gets or sets whether the opening line break is still to be consumed.
        /// </summary>
        public bool IsFirstLine { get; set; } = true;
    }

    /// <summary>
    /// Represents a plain-text segment inside an indentation-delimited pipeless text block.
    /// </summary>
    /// <example><code><![CDATA[script.
    ///   const ready = true;]]></code></example>
    internal sealed record PipelessTextToken : TextToken
    {
        public new static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (state.ModeState is not PipelessTextContext context)
                return TokenizationFailure.Instance;

            StringBuilder value = new();

            Location
                initialLocation = source.Location,
                tokenEnd = initialLocation;

            Location? tokenStart = null;

            if (context.IsFirstLine && source.GetLineBreakLength() > 0 && !TryConsumeLinePrefix(out _, out _, out _, out _))
                // A dedenting first content line terminates a valid, empty pipeless block.
                // The empty success commits the mode-state transition without consuming that line.
                // Example:
                //     script.
                //     p
                // the "p" line belongs to the outer mode.
                return new TokenizationSuccess([]);

            while (true)
            {
                if (TryReadText(source, out string text, out int textEnd))
                {
                    tokenStart ??= source.Location;
                    value.Append(text);
                    tokenEnd = source.Consume(textEnd);

                    continue;
                }

                if (!TryConsumeLinePrefix(out Location lineStart, out Location contentStart, out bool appendLineBreak, out bool blockEnded))
                {
                    // A dedent after interpolation may end the block before this invocation emits text.
                    // Example:
                    //    p.
                    //       #{name}
                    //    span
                    if (blockEnded && tokenStart is null)
                        return new TokenizationSuccess([]);

                    break;
                }

                if (appendLineBreak)
                {
                    tokenStart ??= lineStart;
                    value.Append('\n');
                    tokenEnd = contentStart;
                }
            }

            if (tokenStart is not Location start)
            {
                // Structural input may be consumed without producing text.
                // Example: the trailing opening line break in "p.\n" is consumed before reaching EOS.
                if (source.Location != initialLocation)
                    return new TokenizationSuccess([]);

                // No text or structural input was consumed. Leave the current position for another
                // tokenizer, such as TextInterpolationToken for "#{name}" or EosToken at end of source.
                return TokenizationFailure.Instance;
            }

            return new TokenizationSuccess
            (
                new PipelessTextToken
                {
                    Start = start,
                    End = tokenEnd,
                    Value = value.ToString()
                }
            );

            bool TryConsumeLinePrefix(out Location lineStart, out Location contentStart, out bool appendLineBreak, out bool blockEnded)
            {
                lineStart = source.Location;
                contentStart = lineStart;
                appendLineBreak = false;
                blockEnded = false;

                if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                {
                    if (source.Peek(0) is -1)
                        state.ModeState = null;

                    return false;
                }

                if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                {
                    state.ModeState = null;
                    blockEnded = true;
                    return false;
                }

                contentStart = source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent));
                appendLineBreak = !context.IsFirstLine;
                context.IsFirstLine = false;

                return true;
            }
        }
    }
}
