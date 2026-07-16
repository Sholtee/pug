/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>text</c> token for plain text content.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal record TextToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadText(source, out string value, out int textEnd))
                return false;

            tokens.Add
            (
                new TextToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(textEnd)
                }
            );

            return true;
        }

        protected static bool TryReadText(SourceReader source, out string value, out int textEnd)
        {
            value = null!;
            textEnd = 0;

            StringBuilder? valueBuilder = null;
            int valueStart = 0;

            while (true)
            {
                textEnd += source.ReadUntil(textEnd, "\r\n#!").Length;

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
                            textEnd += 3;

                            continue;
                        }

                        if (textEnd is 0)
                            return false;

                        value = ReadTextValue(valueStart, textEnd);
                        return true;

                    default:
                        Debug.Fail("Unknown control character");
                        return false;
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
                    valueBuilder.Append(source.Read(start, length).ToString());
            }
        }
    }
}
