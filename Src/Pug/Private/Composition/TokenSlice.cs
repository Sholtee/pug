/********************************************************************************
* TokenSlice.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Describes tokens contributed to a snapshot edit, with optional rebasing and a trailing newline.
    /// </summary>
    /// <remarks>
    /// End indexes are exclusive. A default slice contributes no tokens. Slices borrow immutable input
    /// and copy directly into the edit's destination builder, without materializing intermediate arrays.
    /// </remarks>
    internal readonly struct TokenSlice
    (
        IReadOnlyList<Token> tokens,
        int startIndex,
        int endIndex,
        int indentationOffset = 0,
        Token? trailingNewlineSource = null
    )
    {
        // Retain immutable storage directly so snapshot slices do not keep a boxed collection view.
        private readonly ImmutableArray<Token> _immutableTokens = tokens is ImmutableArray<Token> immutable ? immutable : default;

        private readonly IReadOnlyList<Token>? _tokens = tokens is ImmutableArray<Token> ? null : tokens;

        /// <summary>
        /// Gets the exact number of contributed tokens, including the requested newline.
        /// </summary>
        public int Count => endIndex - startIndex + (trailingNewlineSource is null ? 0 : 1);

        /// <summary>
        /// Appends the selected content and retains the originating source spans.
        /// </summary>
        public void AppendTo(ImmutableArray<Token>.Builder output, CancellationToken cancellationToken)
        {
            if (indentationOffset is 0 && !_immutableTokens.IsDefault)
                output.AddRange
                (
                    _immutableTokens.AsSpan(startIndex, endIndex - startIndex)
                );
            else
                for (int index = startIndex; index < endIndex; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    output.Add
                    (
                        (_tokens is null ? _immutableTokens[index] : _tokens[index]).Rebase(indentationOffset)
                    );
                }

            if (trailingNewlineSource is not null)
                output.Add
                (
                    new NewlineToken
                    {
                        SourceSpan = trailingNewlineSource.SourceSpan
                    }
                );
        }
    }
}
