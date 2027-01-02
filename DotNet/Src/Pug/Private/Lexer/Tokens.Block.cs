/********************************************************************************
* Tokens.Block.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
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
        private const string
            c_keyword = "block",
            c_append = "append",
            c_prepend = "prepend";

        /// <summary>
        /// Gets the way the block changes inherited content.
        /// </summary>
        public required BlockMode Mode { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out BlockToken token)
        {
            SourceReader source = state.Source;

            return
                TryReadModifiedBlock(c_append, BlockMode.Append, out token) ||
                TryReadModifiedBlock(c_prepend, BlockMode.Prepend, out token) ||
                TryReadBlock(0, c_keyword, BlockMode.Replace, out token)
                    ? TokenizationResult.Matched
                    : TokenizationResult.NoMatch;

            bool TryReadModifiedBlock(string keyword, BlockMode mode, out BlockToken result)
            {
                if (TryReadKeyword(0, c_keyword, out int offset) && TryReadBlock(offset, keyword, mode, out result))
                    return true;

                // when using block append or block prepend, the word “block” is optional
                return TryReadBlock(0, keyword, mode, out result);
            }

            bool TryReadBlock(int offset, string keyword, BlockMode mode, out BlockToken result)
            {
                result = null!;
                if (!TryReadKeyword(offset, keyword, out int nameStart))
                    return false;

                ReadOnlySpan<char> name = source.ReadUntil(nameStart, c_whitespaceCharacters + "/");
                if (name.IsEmpty)
                    return false;

                int
                    tokenEnd = nameStart + name.Length,
                    trailingWhitespaces = source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

                if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                    tokenEnd += trailingWhitespaces;

                result = new BlockToken
                {
                    Value = name.ToString(),
                    SourceSpan = new SourceSpan
                    (
                        source.Document,
                        source.Location,
                        source.Consume(tokenEnd)
                    ),
                    Mode = mode
                };
                return true;
            }

            bool TryReadKeyword(int offset, string keyword, out int nextOffset)
            {
                nextOffset = offset;

                if (!source.Read(offset, keyword.Length).Equals(keyword.AsSpan(), StringComparison.Ordinal))
                    return false;

                int separatorLength = source.Skip(offset + keyword.Length, c_inlineWhitespaceCharacters);
                if (separatorLength is 0)
                    return false;

                nextOffset = offset + keyword.Length + separatorLength;
                return true;
            }
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write
            (
                Mode switch
                {
                    BlockMode.Replace => c_keyword,
                    BlockMode.Prepend => $"{c_keyword} {c_prepend}",
                    BlockMode.Append => $"{c_keyword} {c_append}",
                    _ => throw new NotSupportedException(Mode.ToString())
                }
            );
            output.Write(" ");
            output.Write(Value);
        }
    }
}
