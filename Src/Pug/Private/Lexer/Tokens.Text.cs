/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents a <c>text</c> token for plain text content.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal record TextToken : ValueToken
    {
        protected static string EscapeInterpolations(string value)
        {
            StringBuilder? escaped = null;
            ReadOnlySpan<char> remaining = value.AsSpan();
            int remainingStart = 0, valueStart = 0;

            while (remaining.Length > 1)
            {
                int relativeIndex = remaining[..^1].IndexOfAny("#!");
                if (relativeIndex < 0)
                    break;

                int index = remainingStart + relativeIndex;
                remainingStart = index + 1;
                remaining = value.AsSpan(remainingStart);

                if (value[index + 1] is not '{')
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

        protected static bool TryReadText(SourceReader source, out string value, out int textEnd)
        {
            value = null!;
            textEnd = 0;

            StringBuilder? valueBuilder = null;
            int valueStart = 0;

            while (true)
            {
                textEnd += source.ReadUntil(textEnd, c_lineBreakCharacters + "#!").Length;

                if (source.IsEndOfLine(textEnd))
                {
                    if (textEnd is 0)
                        return false;

                    value = ReadTextValue(valueStart, textEnd);
                    return true;
                }

                switch (source.Peek(textEnd))
                {
                    case '#' or '!':
                        if (source.Peek(textEnd + 1) is not '{')
                        {
                            textEnd++;
                            continue;
                        }

                        // escaped interpolation: \#{..}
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

                    default:
                        throw new SourceException(Resources.TextToken_UnsupportedLineEnding, source.GetLocation(textEnd), source.Document);
                }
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

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadText(source, out string value, out int textEnd))
                return false;

            tokens.Add
            (
                new TextToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(textEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline(EscapeInterpolations(Value));
    }
}
