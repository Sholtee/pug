/********************************************************************************
* Tokens.PipelessText.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        public static TokenizationResult TryTokenize(LexerState state, out StartPipelessTextToken token)
        {
            token = null!;

            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation lineIndentation);
            if (result is not TokenizationResult.Matched)
                return result;

            SourceReader source = state.Source;

            if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                return TokenizationResult.NoMatch;

            token = new StartPipelessTextToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent))
                )
            };

            return TokenizationResult.Matched;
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
        public static TokenizationResult TryTokenize(LexerState state, out PipelessTextToken token)
        {
            token = null!;

            SourceReader source = state.Source;
            StringBuilder? value = null;
            SourceLocation start = source.Location;

            try
            {
                while (true)
                {
                    TokenizationResult result = TryReadText(state, terminator: null, out TextSegment text);
                    if (result is TokenizationResult.Error)
                        return result;

                    if (result is TokenizationResult.NoMatch)
                    {
                        result = LineIndentation.TryRead(state, out LineIndentation lineIndentation);

                        if (result is TokenizationResult.Error)
                            return result;

                        if (result is TokenizationResult.NoMatch)
                            break;

                        if (!source.IsEndOfLine(lineIndentation.PrefixLength) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                            break;

                        text = new TextSegment
                        (
                            "\n",
                            lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent)
                        );
                    }

                    value ??= state.StringBuilderPool.Rent();
                    value.Append(text.Value);
                    source.Consume(text.TokenEnd);
                }

                if (value is null)
                    // No text was consumed. Leave the current position for another
                    // mode, such as TextInterpolationToken for "#{name}", layout at a dedent,
                    // or EosToken at end of source.
                    return TokenizationResult.NoMatch;

                token = new PipelessTextToken
                {
                    SourceSpan = new SourceSpan
                    (
                        source.Document,
                        start,
                        source.Location
                    ),
                    Value = value.ToString()
                };

                return TokenizationResult.Matched;
            }
            finally
            {
                if (value is not null)
                    state.StringBuilderPool.Return(value);
            }
        }
    }
}
