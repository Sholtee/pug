/********************************************************************************
* Tokens.Each.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>each</c> token for iterating over a C# expression with <c>in</c>.
    /// </summary>
    /// <example><code><![CDATA[each item, index in items]]></code></example>
    internal sealed record EachToken : ValueToken
    {
        private const string s_inlineWhitespaces = " \t";

        /// <summary>
        /// Gets the optional key or index binding.
        /// </summary>
        public required string? Key { get; init; }

        /// <summary>
        /// Gets the C# enumerable expression being iterated.
        /// </summary>
        public required string Code { get; init; }

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            int offset = 0;

            if (!TryReadNext(source, ref offset, out ReadOnlySpan<char> keyword) || !(keyword.Equals("each", StringComparison.Ordinal) || keyword.Equals("for", StringComparison.Ordinal)))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces(source, ref offset);

            if (!TryReadIdentifier(source, ref offset, out string value))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces(source, ref offset);

            string? key = null;

            if (source.Peek(offset) is ',')
            {
                offset++;

                SkipInlineWhitespaces(source, ref offset);

                if (!TryReadIdentifier(source, ref offset, out key))
                    return TokenizationFailure.Instance;

                SkipInlineWhitespaces(source, ref offset);
            }

            if (!TryReadNext(source, ref offset, out keyword) || !keyword.Equals("in", StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces(source, ref offset);

            if (!TryReadExpression(source, offset, "\r\n", out ReadOnlySpan<char> expression, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new EachToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd),
                    Value = value,
                    Key = key,
                    Code = expression.ToString()
                }
            );
        }

        private static bool TryReadNext(SourceReader source, ref int offset, out ReadOnlySpan<char> value)
        {
            value = source.ReadUntil(offset, s_inlineWhitespaces);

            if (value.IsEmpty)
                return false;

            offset += value.Length;
            return true;
        }

        private static void SkipInlineWhitespaces(SourceReader source, ref int offset) => offset += source.Skip(offset, s_inlineWhitespaces);

        private static bool TryReadIdentifier(SourceReader source, ref int offset, out string identifier)
        {
            identifier = string.Empty;

            ReadOnlySpan<char> span = source.Read(offset, source.Skip(offset, WordCharacters));
            if (span.IsEmpty || char.IsDigit(span[0]))
                return false;

            offset += span.Length;
            identifier = span.ToString();

            return true;
        }
    }
}
