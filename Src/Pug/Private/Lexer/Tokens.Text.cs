/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Provides neutral extraction and escaping logic for plain-text tokens.
    /// </summary>
    internal abstract record TextToken : ValueToken
    {
        private static bool IsTokenStart(int marker, int delimiter, bool allowTagInterpolation) =>
            (delimiter is '{' && marker is '#' or '!') ||
            (allowTagInterpolation && marker is '#' && delimiter is '[');

        private static bool IsTokenStart(SourceReader source, int offset, bool allowTagInterpolation) =>
            IsTokenStart(source.Peek(offset), source.Peek(offset + 1), allowTagInterpolation);

        private static bool IsTokenStart(string value, int offset, bool allowTagInterpolation) =>
            offset + 1 < value.Length && IsTokenStart(value[offset], value[offset + 1], allowTagInterpolation);

        protected static string EscapeTokenStarts(string value, bool allowTagInterpolation)
        {
            StringBuilder? escaped = null;
            ReadOnlySpan<char> remaining = value.AsSpan();
            int remainingStart = 0, valueStart = 0;

            while (!remaining.IsEmpty)
            {
                int relativeIndex = remaining.IndexOfAny("#!");
                if (relativeIndex < 0)
                    break;

                int index = remainingStart + relativeIndex;
                remainingStart = index + 1;
                remaining = value.AsSpan(remainingStart);

                if (!IsTokenStart(value, index, allowTagInterpolation))
                    continue;

                escaped ??= new StringBuilder(value.Length + 1);
                escaped.Append(value, valueStart, index - valueStart);
                escaped.Append('\\');
                valueStart = index;
            }

            if (escaped is null)
                return value;

            escaped.Append(value, valueStart, value.Length - valueStart);
            return escaped.ToString();
        }

        protected static bool TryReadText(SourceReader source, bool allowTagInterpolation, char? terminator, out string value, out int textEnd)
        {
            value = null!;
            textEnd = 0;

            StringBuilder? valueBuilder = null;
            int valueStart = 0;

            string stopCharacters = c_lineBreakCharacters + "#!";
            if (terminator is { } terminatorCharacter)
                stopCharacters += terminatorCharacter;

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

                if (!IsTokenStart(source, textEnd, allowTagInterpolation))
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
    }
}
