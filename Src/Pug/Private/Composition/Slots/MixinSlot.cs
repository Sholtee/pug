/********************************************************************************
* MixinSlot.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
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
        /// Prepends this top-level declaration and its complete body to another template.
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
            Token boundary = Owner.Tokens[EndIndex - 1];

            // A malformed declaration without a body still needs a boundary before the layout.
            TokenSlice content = new
            (
                Owner.Tokens,
                StartIndex,
                EndIndex,
                trailingNewlineSource: boundary is LayoutToken ? null : boundary
            );
            return target.ReplaceRange(0, 0, content, Owner.Usings, cancellationToken);
        }
    }
}
