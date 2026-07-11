/********************************************************************************
* Tokens.Block.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Describes how a named inheritance block changes existing block content.
    /// </summary>
    internal enum BlockMode
    {
        /// <summary>
        /// Replaces inherited block content.
        /// </summary>
        Replace,

        /// <summary>
        /// Prepends content before inherited block content.
        /// </summary>
        Prepend,

        /// <summary>
        /// Appends content after inherited block content.
        /// </summary>
        Append
    }

    /// <summary>
    /// Represents a <c>block</c> token for an inheritance block declaration or modification.
    /// </summary>
    /// <example><code><![CDATA[block content]]></code></example>
    internal sealed record BlockToken : ValueToken
    {
        /// <summary>
        /// Gets the way the block changes inherited content.
        /// </summary>
        public required BlockMode Mode { get; init; }

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            Token? token =
                TryReadModifiedBlock("append", BlockMode.Append) ??
                TryReadModifiedBlock("prepend", BlockMode.Prepend) ??
                TryReadBlock(0, "block", BlockMode.Replace);

            return token is not null ? new TokenizationSuccess(token) : TokenizationFailure.Instance;

            Token? TryReadModifiedBlock(string keyword, BlockMode mode)
            {
                if (TryReadKeyword(0, "block", out int offset) && TryReadBlock(offset, keyword, mode) is { } block)
                    return block;

                // when using block append or block prepend, the word “block” is optional
                return TryReadBlock(0, keyword, mode);
            }

            Token? TryReadBlock(int offset, string keyword, BlockMode mode)
            {
                if (!TryReadKeyword(offset, keyword, out int nameStart))
                    return null;

                if (!TryReadName(nameStart, out string name, out int tokenEnd))
                    return null;

                return new BlockToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd),
                    Value = name,
                    Mode = mode
                };
            }

            bool TryReadKeyword(int offset, string keyword, out int nextOffset)
            {
                nextOffset = offset;

                if (!source.Read(offset, keyword.Length).Equals(keyword.AsSpan(), StringComparison.Ordinal))
                    return false;

                int spaces = source.Skip(offset + keyword.Length, " ");
                if (spaces is 0)
                    return false;

                nextOffset = offset + keyword.Length + spaces;
                return true;
            }

            bool TryReadName(int start, out string name, out int tokenEnd)
            {
                ReadOnlySpan<char> value = source.ReadUntil(start, " \t\r\n/");

                if (value.IsEmpty)
                {
                    name = null!;
                    tokenEnd = 0;
                    return false;
                }

                name = value.ToString();
                tokenEnd = start + value.Length;
                return true;
            }
        }
    }
}
