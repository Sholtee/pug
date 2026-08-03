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

            // Pipeless blocks consume line prefixes without producing layout tokens, so
            // their first nonblank line must establish the document's indentation style.
            // Otherwise the following would accept spaces after an unrecorded tab:
            //
            // script.
            // <TAB>code
            //   p
            state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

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

        public override void WriteTo(TemplateTokenWriter writer) => writer.BeginPipelessText();
    }

    /// <summary>
    /// Represents a plain-text segment inside an indentation-delimited pipeless text block.
    /// </summary>
    /// <example><code><![CDATA[script.\n  const ready = true;]]></code></example>
    internal sealed record PipelessTextToken : TextToken
    {
        public new static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            StringBuilder value = new();
            SourceLocation? tokenStart = null;

            while (true)
            {
                if (TryReadText(source, out string text, out int textEnd))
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

                // The opening line may have been blank, so a later nonblank line can be
                // the first meaningful indentation observed for this pipeless block.
                state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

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

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteMultiline(EscapeInterpolations(Value));
    }
}
