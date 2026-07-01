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
    internal sealed record BlockToken : ValueToken<string>
    {
        private const string
            append = nameof(append),
            prepend = nameof(prepend),
            block = nameof(block);

        /// <summary>
        /// Gets the way the block changes inherited content.
        /// </summary>
        public required BlockMode Mode { get; init; }

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if
            (
                TryReadModifiedBlock(source, append, BlockMode.Append, out Token? token) ||
                TryReadModifiedBlock(source, prepend, BlockMode.Prepend, out token) ||
                TryReadBlock(source, 0, block, BlockMode.Replace, out token)
            )
                return new TokenizationSuccess(token!);

            return TokenizationFailure.Instance;
        }

        /// <summary>
        /// Reads either <c>append name</c>, <c>prepend name</c>, or their <c>block append name</c>/<c>block prepend name</c> aliases.
        /// </summary>
        private static bool TryReadModifiedBlock(SourceReader source, string keyword, BlockMode mode, out Token? token)
        {
            if (TryReadKeyword(source, 0, block, out int offset) && TryReadBlock(source, offset, keyword, mode, out token))
                return true;

            return TryReadBlock(source, 0, keyword, mode, out token);
        }

        /// <summary>
        /// Reads a block directive made of one keyword and a required block name.
        /// </summary>
        private static bool TryReadBlock(SourceReader source, int offset, string keyword, BlockMode mode, out Token? token)
        {
            token = null;

            if (!TryReadKeyword(source, offset, keyword, out int nameStart))
                return false;

            if (!TryReadName(source, nameStart, out string name, out int tokenEnd))
                return false;

            token = new BlockToken
            {
                Start = source.Location,
                End = source.Commit(tokenEnd),
                Value = name,
                Mode = mode
            };

            return true;
        }

        /// <summary>
        /// Reads a keyword followed by at least one space and returns the offset after that separator.
        /// </summary>
        private static bool TryReadKeyword(SourceReader source, int offset, string keyword, out int nextOffset)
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

        /// <summary>
        /// Reads the single-word block name without consuming following whitespace or inline comments.
        /// </summary>
        private static bool TryReadName(SourceReader source, int start, out string name, out int tokenEnd)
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
