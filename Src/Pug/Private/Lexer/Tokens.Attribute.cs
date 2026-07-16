/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>attribute</c> token for a single attribute name and its C# value expression.
    /// </summary>
    /// <example><code><![CDATA[input(type="checkbox" checked)]]></code></example>
    internal sealed record AttributeToken : RenderedValueToken
    {
        private const string s_whitespace = " \t\r\n";

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, s_whitespace),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name))
                return false;

            string value;

            if (!TryReadValue(source, ref offset, out ReadOnlySpan<char> valueSpan, out bool mustEscape))
            {
                value = name;
                mustEscape = false;
            }
            else
                value = valueSpan.ToString();

            int trailingOffset = offset + source.Skip(offset, s_whitespace);

            // "," is allowed (but optional) after attributes 
            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            AttributeToken token = new()
            {
                Start = source.Consume(leadingWhitespace),
                End = source.Consume(offset - leadingWhitespace),
                Name = name,
                Value = value,
                MustEscape = mustEscape
            };

            source.Consume(trailingOffset - offset);

            tokens.Add(token);
            return true;
        }

        private static bool TryReadName(SourceReader source, ref int offset, out string name)
        {
            // ')' closes the attributes list and ',' separates attributes; neither can start a name.
            ReadOnlySpan<char> value = source.ReadUntil(offset, "),!='\" \t\r\n");

            if (value.IsEmpty)
            {
                name = string.Empty;
                return false;
            }

            name = value.ToString();
            offset += value.Length;
            return true;
        }

        private static bool TryReadValue(SourceReader source, ref int offset, out ReadOnlySpan<char> value, out bool mustEscape)
        {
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
                    value = default;
                    mustEscape = false;
                    return false;
            }

            int valueStart = offsetAfterName + source.Skip(offsetAfterName, s_whitespace);

            switch (source.Peek(valueStart))
            {
                case '\'' or '"':
                    value = ReadString(source, valueStart, out offset);
                    return true;

                default:
                    value = ReadExpression(source, valueStart, " \t\r\n),", out offset);
                    return true;
            }
        }
    }
}
