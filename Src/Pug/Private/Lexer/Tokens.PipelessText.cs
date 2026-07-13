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
            Location initialLocation = source.Location;
            Location? tokenStart = null;
            bool dedented;

            while (true)
            {
                if (TryReadText(source, out string text, out int textEnd))
                {
                    tokenStart ??= source.Location;
                    value.Append(text);
                    source.Consume(textEnd);

                    continue;
                }

                Location lineStart = source.Location;
                bool appendLineBreak = !context.IsFirstLine;

                if (!TryConsumeLinePrefix(out dedented))
                    break;

                if (appendLineBreak)
                {
                    tokenStart ??= lineStart;
                    value.Append('\n');
                }
            }

            if (tokenStart is not Location start)
            {
                // A dedent commits the mode transition without consuming the outer line.
                if (dedented)
                    return new TokenizationSuccess([]);

                // Structural input, such as the opening line break in "p.\n", was consumed.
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
                    End = source.Location,
                    Value = value.ToString()
                }
            );

            bool TryConsumeLinePrefix(out bool blockDedented)
            {
                blockDedented = false;

                if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                {
                    if (source.Peek(0) is -1)
                        state.ModeState = null;

                    return false;
                }

                if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                {
                    state.ModeState = null;
                    blockDedented = true;
                    return false;
                }

                source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent));
                context.IsFirstLine = false;

                return true;
            }
        }
    }
}
