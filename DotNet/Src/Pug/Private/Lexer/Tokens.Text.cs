/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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

        protected readonly record struct TextSegment(string Value, int TokenEnd);

        protected static TokenizationResult TryReadText(LexerState state, char? terminator, out TextSegment result)
        {
            SourceReader source = state.Source;
            StringBuilder? valueBuilder = null;
            int
                segmentStart = 0,
                textEnd = 0;

            result = default;

            const string c_stopCharacters = c_lineBreakCharacters + c_interpolationMarkers;

            ReadOnlySpan<char> stopCharacters = terminator is { } terminatorCharacter
                ? [.. c_stopCharacters, terminatorCharacter]
                : c_stopCharacters;

            try
            {
                while (true)
                {
                    textEnd += source.ReadUntil(textEnd, stopCharacters).Length;

                    if (source.IsEndOfLine(textEnd))
                        break;

                    int current = source.Peek(textEnd);

                    if (current is '\r')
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

                    if (current == terminator)
                        break;

                    if (!IsTokenStart(current, source.Peek(textEnd + 1)))
                    {
                        textEnd++;
                        continue;
                    }

                    if (textEnd is 0 || source.Peek(textEnd - 1) is not '\\')
                        break;

                    // An escaped token start is text content, without its escape character.
                    valueBuilder ??= state.StringBuilderPool.Rent();
                    source.AppendTo(valueBuilder, segmentStart, textEnd - segmentStart - 1);
                    segmentStart = textEnd;
                    textEnd += 2;
                }

                if (textEnd is 0)
                    return TokenizationResult.NoMatch;

                string value;
                if (valueBuilder is null)
                    value = source.Read(0, textEnd).ToString();
                else
                {
                    source.AppendTo(valueBuilder, segmentStart, textEnd - segmentStart);
                    value = valueBuilder.ToString();
                }

                result = new TextSegment(value, textEnd);
                return TokenizationResult.Matched;
            }
            finally
            {
                if (valueBuilder is not null)
                    state.StringBuilderPool.Return(valueBuilder);
            }
        }

        public static TokenizationResult TryTokenize(LexerState state, out TextToken token)
        {
            SourceReader source = state.Source;

            TokenizationResult result = TryReadText(state, terminator: null, out TextSegment text);

            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new TextToken
            {
                Value = text.Value,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(text.TokenEnd)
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
