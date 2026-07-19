/********************************************************************************
* Tokens.Each.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an <c>each</c> token for iterating over a C# expression with <c>in</c>.
    /// </summary>
    /// <example><code><![CDATA[each item, index in items]]></code></example>
    internal sealed record EachToken : ExpressionToken
    {
        /// <summary>
        /// Gets the optional key or index binding.
        /// </summary>
        public required string? Key { get; init; }

        /// <summary>
        /// Gets the C# enumerable expression being iterated.
        /// </summary>
        public required string Code { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_whitespaces = " \t";

            SourceReader source = state.Source;

            int offset = 0;

            if (!TryReadNext(out ReadOnlySpan<char> keyword) || !(keyword.Equals("each", StringComparison.Ordinal) || keyword.Equals("for", StringComparison.Ordinal)))
                return false;

            SkipInlineWhitespaces();

            string value = ReadIdentifier();

            SkipInlineWhitespaces();

            string? key = null;

            if (source.Peek(offset) is ',')
            {
                offset++;

                SkipInlineWhitespaces();

                key = ReadIdentifier();

                SkipInlineWhitespaces();
            }

            // TryReadNext() may modify the offset
            int keywordStart = offset;

            if (!TryReadNext(out keyword) || !keyword.Equals("in", StringComparison.Ordinal))
                throw new LexerException(Resources.EachToken_MissingInKeyword, source.GetLocation(keywordStart));

            SkipInlineWhitespaces();

            tokens.Add
            (
                new EachToken
                {
                    Start = source.Location,
                    Value = value,
                    Key = key,
                    Code = ReadExpression(source, offset, out offset, consumeFullText: true),
                    End = source.Consume(offset),
                }
            );

            return true;

            bool TryReadNext(out ReadOnlySpan<char> value)
            {
                value = source.ReadUntil(offset, c_whitespaces);

                if (value.IsEmpty)
                    return false;

                offset += value.Length;
                return true;
            }

            void SkipInlineWhitespaces() => offset += source.Skip(offset, c_whitespaces);

            string ReadIdentifier()
            {
                ReadOnlySpan<char> span = source.Read(offset, source.Skip(offset, c_wordCharacters));
                if (span.IsEmpty || char.IsDigit(span[0]))
                    throw new LexerException(Resources.EachToken_InvalidIdentifier, source.GetLocation(offset));

                offset += span.Length;
                return span.ToString();
            }
        }
    }
}
