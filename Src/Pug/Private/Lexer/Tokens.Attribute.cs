/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>attribute</c> token for a single attribute name and its C# value expression.
    /// </summary>
    /// <example><code><![CDATA[input(type="checkbox" checked)]]></code></example>
    internal sealed record AttributeToken : RenderedValueTokenEx<string>
    {
        private const string s_whitespace = " \t\r\n";

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            int leadingWhitespace = source.Skip(0, s_whitespace);

            if (!TryReadName(source, leadingWhitespace, out string name, out int offset))
                return false;

            if (!TryReadValue(source, offset, out string value, out bool mustEscape, out int tokenEnd))
            {
                value = name;
                tokenEnd = offset;
                mustEscape = false;
            }

            int trailingOffset = tokenEnd + source.Skip(tokenEnd, s_whitespace);

            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            token = new AttributeToken
            {
                Start = source.Commit(leadingWhitespace),
                End = source.Commit(tokenEnd - leadingWhitespace),
                Name = name,
                Value = value,
                IsRendered = true,
                MustEscape = mustEscape
            };

            source.Commit(trailingOffset - tokenEnd);

            return true;
        }

        private static bool TryReadName(SourceReader source, int start, out string name, out int tokenEnd)
        {
            // ')' closes the attributes list and ',' separates attributes; neither can start a name.
            ReadOnlySpan<char> value = source.ReadUntil(start, "),!='\" \t\r\n");

            if (value.IsEmpty)
            {
                name = string.Empty;
                tokenEnd = start;
                return false;
            }

            name = value.ToString();
            tokenEnd = start + value.Length;
            return true;
        }

        private static bool TryReadValue(SourceReader source, int offset, out string value, out bool mustEscape, out int tokenEnd)
        {
            value = null!;
            mustEscape = false;
            tokenEnd = 0;

            int offsetAfterName = offset + source.Skip(offset, s_whitespace);

            switch (source.Peek(offsetAfterName))
            {
                case '=':
                    mustEscape = true;
                    offsetAfterName++;
                    break;

                case '!' when source.Peek(offsetAfterName + 1) is '=':
                    mustEscape = false;
                    offsetAfterName += 2;
                    break;

                default:
                    return false;
            }

            int valueStart = offsetAfterName + source.Skip(offsetAfterName, s_whitespace);

            switch (source.Peek(valueStart))
            {
                case '\'' or '"':
                    if (!ExpressionReader.TryReadQuoted(source, valueStart, out string text, out tokenEnd))
                        return false;

                    value = text;
                    return true;

                case '(':
                    if (!ExpressionReader.TryReadEnclosed(source, valueStart, '(', out tokenEnd))
                        return false;

                    value = source.Read(valueStart + 1, tokenEnd - valueStart - 2).ToString();
                    return true;

                default:
                    if (!ExpressionReader.TryReadBare(source, valueStart, " \t\r\n),", out string expression, out tokenEnd))
                        return false;

                    value = expression;
                    return true;
            }
        }

    }
}
