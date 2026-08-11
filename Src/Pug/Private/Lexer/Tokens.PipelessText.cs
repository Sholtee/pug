/********************************************************************************
* Tokens.PipelessText.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Consumes the structural opening line of a pipeless text block without producing a real token.
    /// </summary>
    internal sealed record StartPipelessTextToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                return false;

            SourceReader source = state.Source;

            if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                return false;

            tokens.Add
            (
                new StartPipelessTextToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent))
                }
            );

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
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            StringBuilder value = new();
            SourceLocation? tokenStart = null;

            while (true)
            {
                if (TryReadText(source, allowTagInterpolation: false, terminator: null, out string text, out int textEnd))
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

            tokens.Add
            (
                new PipelessTextToken
                {
                    Document = source.Document,
                    Start = start,
                    End = source.Location,
                    Value = value.ToString()
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write(EscapeTokenStarts(Value, allowTagInterpolation: false));
    }
}
