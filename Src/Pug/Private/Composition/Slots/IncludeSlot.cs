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
    /// Identifies the ordinary or filtered include directive owned by an include slot.
    /// </summary>
    /// <remarks>Slots require a non-null directive; a default declaration is not a valid slot input.</remarks>
    internal readonly union IncludeDeclaration(IncludeToken, IncludePathToken)
    {
        /// <summary>
        /// Gets the directive's shared path and source information.
        /// </summary>
        public readonly ValueToken<string> Token => (ValueToken<string>) Value;
    }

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
        IncludeDeclaration Declaration,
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
            [],
            cancellationToken
        );

        /// <summary>
        /// Replaces this include directive with a template body at the include's indentation.
        /// </summary>
        /// <remarks>
        /// Returns a new template without changing the owning snapshot. Subsequent replacements must use
        /// slots from the returned template. Content must have a zero-offset body and a terminal
        /// end-of-source token, which is not inserted. Headers and source diagnostics are retained from
        /// the owning template. This token-only overload is for content without additional imports.
        /// </remarks>
        /// <param name="content">The content to insert.</param>
        /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
        public TokenizedTemplate Replace(IReadOnlyList<Token> content, CancellationToken cancellationToken = default) => Owner.ReplaceRange
        (
            Index,
            Index + 1,
            new TokenSlice(content, 0, content.Count - 1, IndentationWidth),
            [],
            cancellationToken
        );

        /// <summary>
        /// Replaces this include with an available fragment, merging its imports into the returned snapshot.
        /// </summary>
        /// <remarks>The caller supplies non-null tokens, which may contain diagnosed damage. Both inputs remain unchanged.</remarks>
        public TokenizedTemplate Replace(ComposedTemplate content, CancellationToken cancellationToken = default) => Owner.ReplaceRange
        (
            Index,
            Index + 1,
            new TokenSlice(content.Tokens!, 0, content.Tokens!.Count - 1, IndentationWidth),
            content.Usings,
            cancellationToken
        );
    }
}
