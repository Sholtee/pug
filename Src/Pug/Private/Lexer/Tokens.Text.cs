/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents plain text that recognizes expression and inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal record TextToken : ValueToken
    {
        private static bool IsTokenStart(int marker, int delimiter) =>
            (delimiter is '{' && marker is '#' or '!') ||
            (marker is '#' && delimiter is '[');

        protected static bool TryReadText(SourceReader source, char? terminator, out string value, out int textEnd)
        {
            value = null!;
            textEnd = 0;

            StringBuilder? valueBuilder = null;
            int valueStart = 0;

            const string c_stopCharacters = c_lineBreakCharacters + "#!";

            ReadOnlySpan<char> stopCharacters = terminator is { } terminatorCharacter
                ? [.. c_stopCharacters, terminatorCharacter]
                : c_stopCharacters;

            while (true)
            {
                textEnd += source.ReadUntil(textEnd, stopCharacters).Length;

                if (source.IsEndOfLine(textEnd))
                {
                    if (textEnd is 0)
                        return false;

                    value = ReadTextValue(valueStart, textEnd);
                    return true;
                }

                if (source.Peek(textEnd) is '\r')
                    throw new SourceException(Resources.TextToken_UnsupportedLineEnding, source.GetLocation(textEnd), source.Document);

                if (terminator is { } end && source.Peek(textEnd) == end)
                {
                    if (textEnd is 0)
                        return false;

                    value = ReadTextValue(valueStart, textEnd);
                    return true;
                }

                if (!IsTokenStart(source.Peek(textEnd), source.Peek(textEnd + 1)))
                {
                    textEnd++;
                    continue;
                }

                // An escaped token start is text content, without its escape character.
                if (textEnd > 0 && source.Peek(textEnd - 1) is '\\')
                {
                    valueBuilder ??= new StringBuilder();

                    AppendText(valueStart, textEnd - valueStart - 1);
                    AppendText(textEnd, 2);

                    valueStart = textEnd + 2;
                    textEnd += 2;

                    continue;
                }

                if (textEnd is 0)
                    return false;

                value = ReadTextValue(valueStart, textEnd);
                return true;
            }

            string ReadTextValue(int valueStart, int textEnd)
            {
                if (valueBuilder is null)
                    return source.Read(0, textEnd).ToString();

                AppendText(valueStart, textEnd - valueStart);
                return valueBuilder.ToString();
            }

            void AppendText(int start, int length)
            {
                if (length > 0)
                    source.AppendTo(valueBuilder, start, length);
            }
        }

        public static bool TryTokenize(LexerState state, out TextToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadText(source, terminator: null, out string value, out int textEnd))
                return false;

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

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            StringBuilder? escaped = null;
            ReadOnlySpan<char> remaining = Value.AsSpan();
            int remainingStart = 0, valueStart = 0;

            while (!remaining.IsEmpty)
            {
                int relativeIndex = remaining.IndexOfAny("#!");
                if (relativeIndex < 0)
                    break;

                int index = remainingStart + relativeIndex;
                remainingStart = index + 1;
                remaining = Value.AsSpan(remainingStart);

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
