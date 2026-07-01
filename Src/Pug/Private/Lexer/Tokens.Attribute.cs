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

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            int leadingWhitespace = source.Skip(0, s_whitespace);

            if (!TryReadName(source, leadingWhitespace, out string name, out int offset))
                return TokenizationFailure.Instance;

            string value;

            if (!TryReadValue(source, offset, out ReadOnlySpan<char> valueSpan, out bool mustEscape, out int tokenEnd))
            {
                value = name;
                tokenEnd = offset;
                mustEscape = false;
            }
            else
                value = valueSpan.ToString();

            int trailingOffset = tokenEnd + source.Skip(tokenEnd, s_whitespace);

            // "," is allowed (but optional) after attributes 
            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            AttributeToken token = new()
            {
                Start = source.Commit(leadingWhitespace),
                End = source.Commit(tokenEnd - leadingWhitespace),
                Name = name,
                Value = value,
                IsRendered = true,
                MustEscape = mustEscape
            };

            source.Commit(trailingOffset - tokenEnd);

            return new TokenizationSuccess(token);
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

        private static bool TryReadValue(SourceReader source, int offset, out ReadOnlySpan<char> value, out bool mustEscape, out int tokenEnd)
        {
            value = ReadOnlySpan<char>.Empty;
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
                    if (!ExpressionReader.TryReadQuoted(source, valueStart, out value, out tokenEnd))
                        return false;

                    return true;

                case '(':
                    if (!ExpressionReader.TryReadEnclosed(source, valueStart, '(', out value, out tokenEnd))
                        return false;

                    return true;

                default:
                    if (!ExpressionReader.TryReadBare(source, valueStart, " \t\r\n),", out value, out tokenEnd))
                        return false;

                    return true;
            }
        }

    }
}
