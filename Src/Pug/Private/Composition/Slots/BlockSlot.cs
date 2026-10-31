/********************************************************************************
* BlockSlot.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Threading;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Identifies a block declaration, its body, and its indentation envelope in one template snapshot.
    /// </summary>
    /// <remarks>
    /// All end indexes are exclusive. A block consists of its declaration alone or a declaration followed
    /// by optional blank lines, an opening indent, body, and closing outdent. Body boundaries are derived from that envelope.
    /// Nested blocks remain separate slots in source order.
    /// </remarks>
    /// <param name="Owner">The template snapshot containing the block.</param>
    /// <param name="Declaration">The original block declaration, retaining its name, mode, and source location.</param>
    /// <param name="StartIndex">The declaration's index in the owning template's body.</param>
    /// <param name="EndIndex">The first index after the block, including its closing outdent.</param>
    /// <param name="IndentationWidth">The absolute indentation of the declaration.</param>
    /// <param name="BodyIndentationWidth">The absolute indentation at which the body starts.</param>
    internal readonly record struct BlockSlot
    (
        TokenizedTemplate Owner,
        BlockToken Declaration,
        int StartIndex,
        int EndIndex,
        int IndentationWidth,
        int BodyIndentationWidth
    )
    {
        #region Private
        private TokenSlice GetBodySlice(int indentationWidth) => new
        (
            Owner.Tokens,
            BodyStartIndex,
            BodyEndIndex,
            indentationWidth - BodyIndentationWidth,
            Owner.Tokens[BodyEndIndex - 1] is NewlineToken ? null : Owner.Tokens[EndIndex - 1]
        );

        private TokenizedTemplate Combine(BlockSlot content, bool prepend, CancellationToken cancellationToken)
        {
            if (content.BodyStartIndex == content.BodyEndIndex)
                return Owner.WithAdditionalImports(content.Owner.Usings, cancellationToken);

            if (BodyStartIndex == BodyEndIndex)
                return Replace(content, cancellationToken);

            (BlockSlot first, BlockSlot last) = prepend ? (content, this) : (this, content);

            return Owner.ReplaceRange
            (
                BodyStartIndex,
                BodyEndIndex,
                first.GetBodySlice(BodyIndentationWidth),
                last.GetBodySlice(BodyIndentationWidth),
                content.Owner.Usings,
                cancellationToken
            );
        }

        private TokenizedTemplate Replace(BlockSlot content, CancellationToken cancellationToken) => Owner.ReplaceRange
        (
            StartIndex + 1,
            EndIndex,
            new TokenSlice(content.Owner.Tokens, content.StartIndex + 1, content.EndIndex, IndentationWidth - content.IndentationWidth),
            content.Owner.Usings,
            cancellationToken
        );
        #endregion

        /// <summary>
        /// Gets the first token inside the indentation envelope, or <see cref="EndIndex"/> for a declaration-only block.
        /// </summary>
        public int BodyStartIndex
        {
            get
            {
                if (EndIndex == StartIndex + 1)
                    return EndIndex;

                // Skip blank lines before the opening indent so block edits target the body, not its envelope.
                int index = StartIndex + 1;
                while (Owner.Tokens[index] is NewlineToken)
                    index++;

                return index + 1;
            }
        }

        /// <summary>
        /// Gets the first index after the body, before the closing outdent when present.
        /// </summary>
        public int BodyEndIndex => EndIndex == StartIndex + 1 ? EndIndex : EndIndex - 1;

        /// <summary>
        /// Replaces this already-diagnosed declaration and its body with a damage marker.
        /// </summary>
        public TokenizedTemplate Error(CancellationToken cancellationToken = default) => Owner.ReplaceRange
        (
            StartIndex,
            EndIndex,
            TokenSlice.Error
            (
                new SourceSpan
                (
                    Declaration.SourceSpan.Document,
                    Declaration.SourceSpan.Start,
                    Owner.Tokens[EndIndex - 1].SourceSpan.End
                ),
                // The removed closing outdent also separated the block from its next sibling.
                EndIndex == StartIndex + 1 ? null : Owner.Tokens[EndIndex - 1]
            ),
            [],
            cancellationToken
        );

        /// <summary>
        /// Applies another block's declared operation while retaining the target declaration.
        /// </summary>
        /// <remarks>
        /// Later edits may leave redundant newlines.
        /// </remarks>
        public TokenizedTemplate Apply(BlockSlot content, CancellationToken cancellationToken = default) => content.Declaration.Mode switch
        {
            BlockMode.Prepend => Combine(content, true, cancellationToken),
            BlockMode.Append => Combine(content, false, cancellationToken),
            _ => Replace(content, cancellationToken)
        };
    }
}
