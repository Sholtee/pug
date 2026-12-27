/********************************************************************************
* MixinSlot.cs                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Threading;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Identifies a top-level mixin declaration and its complete body in one template snapshot.
    /// </summary>
    /// <remarks>
    /// Ranges include the closing layout token when present, but never the end-of-source token.
    /// Nested declarations remain within the enclosing declaration's range without separate slots.
    /// </remarks>
    /// <param name="Owner">The immutable snapshot containing the declaration and its body.</param>
    /// <param name="Declaration">The original mixin declaration, retaining its source location.</param>
    /// <param name="StartIndex">The declaration's index in the owning template's body.</param>
    /// <param name="EndIndex">The first index after the declaration and its complete body.</param>
    internal readonly record struct MixinSlot(TokenizedTemplate Owner, MixinToken Declaration, int StartIndex, int EndIndex)
    {
        /// <summary>
        /// Prepends this declaration and its body after the target's optional doctype.
        /// </summary>
        /// <remarks>
        /// The indexed range retains nested mixin declarations, caller-block
        /// placeholders, includes, and original source locations. Returns a new snapshot whose slots
        /// belong to that snapshot; both source templates remain unchanged.
        /// </remarks>
        /// <param name="target">The template receiving the declaration.</param>
        /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
        public TokenizedTemplate Prepend(TokenizedTemplate target, CancellationToken cancellationToken = default)
        {
            int index = 0;
            TokenSlice separator = default;

            if (target.DeclaredDoctypeIndex is int doctypeIndex)
            {
                index = doctypeIndex + 1;
                if (target.Tokens[index] is NewlineToken)
                    index++;
                else
                    // If the template contains only "doctype xml" with no trailing newline, the lexer
                    // emits DoctypeToken followed by EosToken. Insert a NewlineToken so the indexer
                    // recognizes the child's mixin as a separate top-level declaration.
                    //
                    //   doctype xml
                    //   mixin image()
                    //     img Body
                    separator = new TokenSlice
                    (
                        target.Tokens,
                        index,
                        index,
                        trailingNewlineSource: target.Tokens[doctypeIndex]
                    );
            }

            return target.ReplaceRange
            (
                index,
                index,
                separator,
                new TokenSlice
                (
                    Owner.Tokens,
                    StartIndex,
                    EndIndex,
                    trailingNewlineSource: Owner.Tokens[EndIndex - 1] is { } boundary and not LayoutToken
                        ? boundary
                        : null
                ),
                cancellationToken
            );
        }
    }
}
