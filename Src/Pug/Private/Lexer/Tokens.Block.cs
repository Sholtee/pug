/********************************************************************************
* Tokens.Block.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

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

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            Token? token =
                TryReadModifiedBlock(c_append, BlockMode.Append) ??
                TryReadModifiedBlock(c_prepend, BlockMode.Prepend) ??
                TryReadBlock(0, c_keyword, BlockMode.Replace);

            if (token is null)
                return false;

            tokens.Add(token);
            return true;

            Token? TryReadModifiedBlock(string keyword, BlockMode mode)
            {
                if (TryReadKeyword(0, c_keyword, out int offset) && TryReadBlock(offset, keyword, mode) is { } block)
                    return block;

                // when using block append or block prepend, the word “block” is optional
                return TryReadBlock(0, keyword, mode);
            }

            Token? TryReadBlock(int offset, string keyword, BlockMode mode)
            {
                if (!TryReadKeyword(offset, keyword, out int nameStart))
                    return null;

                ReadOnlySpan<char> name = source.ReadUntil(nameStart, c_whitespaceCharacters + "/");
                if (name.IsEmpty)
                    return null;

                int tokenEnd = nameStart + name.Length;
                int trailingWhitespaces = source.Skip(tokenEnd, c_inlineWhitespaceCharacters);
                if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                    tokenEnd += trailingWhitespaces;

                return new BlockToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = name.ToString(),
                    End = source.Consume(tokenEnd),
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
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write
            (
                Mode switch
                {
                    BlockMode.Replace => $"{c_keyword}",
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
