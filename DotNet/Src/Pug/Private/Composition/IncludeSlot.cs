/********************************************************************************
* IncludeSlot.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Identifies an ordinary or filtered include directive in one template snapshot.
    /// </summary>
    /// <param name="Owner">The template snapshot containing the directive.</param>
    /// <param name="Declaration">The original include or literal-path token, retaining its source location.</param>
    /// <param name="StartIndex">The beginning of the construct, including a filtered include's header and arguments.</param>
    /// <param name="Index">The directive's index in the owning template's body.</param>
    /// <param name="IndentationWidth">The absolute indentation at the insertion point.</param>
    internal readonly record struct IncludeSlot
    (
        TokenizedTemplate Owner,
        CompositionDirective Declaration,
        int StartIndex,
        int Index,
        int IndentationWidth
    )
    {
        /// <summary>
        /// Replaces this already-diagnosed include construct with a damage marker, retaining independent content.
        /// </summary>
        public TokenizedTemplate Error(CancellationToken cancellationToken = default) => Owner.ReplaceRange
        (
            StartIndex,
            Index + 1,
            TokenSlice.Error
            (
                new SourceSpan
                (
                    Declaration.Token.SourceSpan.Document,
                    Owner.Tokens[StartIndex].SourceSpan.Start,
                    Declaration.Token.SourceSpan.End
                )
            ),
            cancellationToken
        );

        /// <summary>
        /// Replaces this include directive with a template body at the include's indentation.
        /// </summary>
        /// <remarks>
        /// Returns a new template without changing the owning snapshot. Subsequent replacements must use
        /// slots from the returned template. Content must have a zero-offset body and a terminal
        /// end-of-source token, which is not inserted. The body may contain diagnosed damage.
        /// The owning template retains its headers, imports and source diagnostics.
        /// </remarks>
        /// <param name="content">The content to insert.</param>
        /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
        public TokenizedTemplate Replace(IReadOnlyList<Token> content, CancellationToken cancellationToken = default) => Owner.ReplaceRange
        (
            Index,
            Index + 1,
            new TokenSlice(content, 0, content.Count - 1, IndentationWidth),
            cancellationToken
        );
    }
}
