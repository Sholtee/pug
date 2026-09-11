/********************************************************************************
* Tokens.PipelessText.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Lexer
{
    /// <summary>
    /// Consumes the structural opening line of a pipeless text block without producing a real token.
    /// </summary>
    internal sealed record StartPipelessTextToken : Token
    {
        public static bool TryTokenize(LexerState state, out StartPipelessTextToken token)
        {
            token = null!;
            if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                return false;

            SourceReader source = state.Source;

            if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                return false;

            token = new StartPipelessTextToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent))
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
        }
    }

    /// <summary>
    /// Represents a plain-text segment inside an indentation-delimited pipeless text block.
    /// </summary>
    /// <example><code><![CDATA[script.\n  const ready = true;]]></code></example>
    internal sealed record PipelessTextToken : TextToken
    {
        public static bool TryTokenize(LexerState state, out PipelessTextToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            StringBuilder value = new();
            SourceLocation? tokenStart = null;

            while (true)
            {
                if (TryReadText(source, terminator: null, out string text, out int textEnd))
                {
                    tokenStart ??= source.Location;
                    value.Append(text);
                    source.Consume(textEnd);

                    continue;
                }

                if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                    break;

                if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                    break;

                tokenStart ??= source.Location;
                value.Append('\n');

                source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent));
            }

            if (tokenStart is not SourceLocation start)
                // No text was consumed. Leave the current position for another
                // mode, such as TextInterpolationToken for "#{name}", layout at a dedent,
                // or EosToken at end of source.
                return false;

            token = new PipelessTextToken
            {
                SourceSpan = new
                (
                    source.Document,
                    start,
                    source.Location
                ),
                Value = value.ToString()
            };

            return true;
        }
    }
}
