/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents plain text that recognizes expression and inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal record TextToken : ValueToken
    {
        private const string c_interpolationMarkers = "#!";

        private static bool IsTokenStart(int marker, int delimiter) =>
            (delimiter is '{' && marker is '#' or '!') ||
            (marker is '#' && delimiter is '[');

        protected static TokenizationResult TryReadText(LexerState state, char? terminator, out string value, out int textEnd)
        {
            SourceReader source = state.Source;
            value = null!;
            textEnd = 0;

            StringBuilder? valueBuilder = null;
            int valueStart = 0;

            const string c_stopCharacters = c_lineBreakCharacters + c_interpolationMarkers;

            ReadOnlySpan<char> stopCharacters = terminator is { } terminatorCharacter
                ? [.. c_stopCharacters, terminatorCharacter]
                : c_stopCharacters;

            while (true)
            {
                textEnd += source.ReadUntil(textEnd, stopCharacters).Length;

                if (source.IsEndOfLine(textEnd))
                    break;

                if (source.Peek(textEnd) is '\r')
                {
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.UnsupportedLineEnding,
                        Resources.TextToken_UnsupportedLineEnding,
                        source.GetLocation(textEnd),
                        source.Document
                    );
                    return TokenizationResult.Error;
                }

                if (terminator is { } end && source.Peek(textEnd) == end)
                    break;

                if (!IsTokenStart(source.Peek(textEnd), source.Peek(textEnd + 1)))
                {
                    textEnd++;
                    continue;
                }

                if (textEnd is 0 || source.Peek(textEnd - 1) is not '\\')
                    break;

                // An escaped token start is text content, without its escape character.
                valueBuilder ??= new StringBuilder();
                source.AppendTo(valueBuilder, valueStart, textEnd - valueStart - 1);
                valueStart = textEnd;
                textEnd += 2;
            }

            if (textEnd is 0)
                return TokenizationResult.NoMatch;

            if (valueBuilder is null)
                value = source.Read(0, textEnd).ToString();
            else
            {
                source.AppendTo(valueBuilder, valueStart, textEnd - valueStart);
                value = valueBuilder.ToString();
            }

            return TokenizationResult.Matched;
        }

        public static TokenizationResult TryTokenize(LexerState state, out TextToken token)
        {
            SourceReader source = state.Source;

            TokenizationResult result = TryReadText(state, terminator: null, out string value, out int textEnd);

            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new TextToken
            {
                Value = value,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(textEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            StringBuilder? escaped = null;
            int remainingStart = 0, valueStart = 0;

            while (remainingStart < Value.Length)
            {
                int relativeIndex = Value.AsSpan(remainingStart).IndexOfAny(c_interpolationMarkers);
                if (relativeIndex < 0)
                    break;

                int index = remainingStart + relativeIndex;
                remainingStart = index + 1;

                if (index + 1 >= Value.Length || !IsTokenStart(Value[index], Value[index + 1]))
                    continue;

                escaped ??= new StringBuilder(Value.Length + 1);
                escaped
                    .Append(Value, valueStart, index - valueStart)
                    .Append('\\');

                valueStart = index;
            }

            if (escaped is null)
            {
                output.Write(Value);
                return;
            }

            escaped.Append(Value, valueStart, Value.Length - valueStart);
            output.Write(escaped.ToString());
        }
    }
}
