/********************************************************************************
* TokenSlice.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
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
        /// <summary>
        /// Gets the exact number of contributed tokens, including the requested newline.
        /// </summary>
        public int Count => endIndex - startIndex + (trailingNewlineSource is null ? 0 : 1);

        /// <summary>
        /// Creates a slice marking already-diagnosed damage, optionally retaining a following statement boundary.
        /// </summary>
        public static TokenSlice Error(SourceSpan sourceSpan, Token? trailingNewlineSource = null) => new
        (
            [new ErrorToken { SourceSpan = sourceSpan }],
            0,
            1,
            trailingNewlineSource: trailingNewlineSource
        );

        /// <summary>
        /// Appends the selected content and retains the originating source spans.
        /// </summary>
        public void AppendTo(IList<Token> output, CancellationToken cancellationToken)
        {
            for (int index = startIndex; index < endIndex; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                output.Add
                (
                    tokens[index].Rebase(indentationOffset)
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
