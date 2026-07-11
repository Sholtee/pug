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
        private const string Whitespaces = " \t";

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

            if (!TryReadNext(out ReadOnlySpan<char> keyword) || !(keyword.Equals("each", StringComparison.Ordinal) || keyword.Equals("for", StringComparison.Ordinal)))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces();

            if (!TryReadIdentifier(out string value))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces();

            string? key = null;

            if (source.Peek(offset) is ',')
            {
                offset++;

                SkipInlineWhitespaces();

                if (!TryReadIdentifier(out key))
                    return TokenizationFailure.Instance;

                SkipInlineWhitespaces();
            }

            if (!TryReadNext(out keyword) || !keyword.Equals("in", StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            SkipInlineWhitespaces();

            return new TokenizationSuccess
            (
                new EachToken
                {
                    Start = source.Location,
                    
                    Value = value,
                    Key = key,
                    Code = ReadExpression(source, offset, "\r\n", out int tokenEnd).ToString(),
                    End = source.Consume(tokenEnd),
                }
            );
       
            bool TryReadNext(out ReadOnlySpan<char> value)
            {
                value = source.ReadUntil(offset, Whitespaces);

                if (value.IsEmpty)
                    return false;

                offset += value.Length;
                return true;
            }

            void SkipInlineWhitespaces() => offset += source.Skip(offset, Whitespaces);

            bool TryReadIdentifier(out string identifier)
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
}
