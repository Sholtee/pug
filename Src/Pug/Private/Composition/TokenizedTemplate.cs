/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Retains an immutable template body, indexed composition slots, and extracted source headers.
    /// </summary>
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <see cref="TemplateComposer"/>
    /// removes duplicates.
    /// </remarks>
    internal sealed class TokenizedTemplate
    {
        #region Private
        private readonly ImmutableArray<Token> _tokens;

        /// <summary>
        /// Derives composition slots and opaque-content state from the current token body.
        /// </summary>
        private (IReadOnlyList<IncludeSlot> Includes, IReadOnlyList<BlockSlot> Blocks, bool HasOpaqueContent) IndexBody(ImmutableArray<Token> tokens, CancellationToken cancellationToken)
        {
            ImmutableArray<IncludeSlot>.Builder includes = ImmutableArray.CreateBuilder<IncludeSlot>();
            ImmutableArray<BlockSlot>.Builder blocks = ImmutableArray.CreateBuilder<BlockSlot>();
            Stack<int> openBlocks = [];

            bool hasOpaqueContent = false;

            for (int index = 0, indentationWidth = 0, pendingBlock = -1; index < tokens.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[index];

                if (pendingBlock >= 0 && token is IndentToken indent)
                {
                    BlockSlot slot = blocks[pendingBlock];
                    blocks[pendingBlock] = new BlockSlot
                    (
                        this,
                        slot.Declaration,
                        slot.StartIndex,
                        slot.EndIndex,
                        slot.IndentationWidth,
                        indent.Width
                    );
                    openBlocks.Push(pendingBlock);
                }

                pendingBlock = -1;

                if (token is OutdentToken outdent)
                    while (openBlocks.Count > 0 && blocks[openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                    {
                        int blockIndex = openBlocks.Pop();
                        BlockSlot slot = blocks[blockIndex];
                        blocks[blockIndex] = new BlockSlot
                        (
                            this,
                            slot.Declaration,
                            slot.StartIndex,
                            index + 1,
                            slot.IndentationWidth,
                            slot.BodyIndentationWidth
                        );
                    }

                switch (token)
                {
                    case IncludeToken or IncludePathToken:
                        includes.Add
                        (
                            new IncludeSlot(this, (KeywordValueToken) token, index, indentationWidth)
                        );
                        break;

                    case BlockToken block:
                        pendingBlock = blocks.Count;
                        blocks.Add
                        (
                            new BlockSlot(this, block, index, index + 1, indentationWidth, indentationWidth)
                        );
                        break;

                    case ErrorToken:
                        hasOpaqueContent = true;
                        break;

                    case IndentationToken indentation:
                        indentationWidth = indentation.Width;
                        break;
                }
            }

            return (includes.ToImmutable(), blocks.ToImmutable(), hasOpaqueContent);
        }

        private TokenizedTemplate
        (
            ImmutableArray<Token> tokens,
            IReadOnlyCollection<NameSyntax> usings,
            ExtendsToken? extends,
            IReadOnlyCollection<SourceDiagnostic> diagnostics,
            bool isValid,
            CancellationToken cancellationToken
        )
        {
            _tokens = tokens;
            Body = tokens;
            Usings = usings;
            Extends = extends;
            Diagnostics = diagnostics;
            IsValid = isValid;
            (Includes, Blocks, HasOpaqueContent) = IndexBody(tokens, cancellationToken);
        }

        /// <summary>
        /// Splices and rebases a token range, then indexes the resulting body.
        /// </summary>
        private TokenizedTemplate ReplaceRange
        (
            int startIndex,
            int endIndex,
            TokenizedTemplate content,
            int contentStartIndex,
            int contentEndIndex,
            int indentationOffset,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            int length = _tokens.Length - (endIndex - startIndex) + contentEndIndex - contentStartIndex;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>(length);

            tokens.AddRange
            (
                _tokens.AsSpan(0, startIndex)
            );

            for (int index = contentStartIndex; index < contentEndIndex; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                tokens.Add
                (
                    content._tokens[index].Rebase(indentationOffset)
                );
            }

            tokens.AddRange
            (
                _tokens.AsSpan(endIndex, _tokens.Length - endIndex)
            );

            return new TokenizedTemplate
            (
                tokens.MoveToImmutable(),
                Usings,
                Extends,
                Diagnostics,
                IsValid,
                cancellationToken
            );
        }
        #endregion

        /// <summary>
        /// Identifies an ordinary or filtered include directive in one template snapshot.
        /// </summary>
        /// <param name="owner">The template snapshot containing the directive.</param>
        /// <param name="declaration">The original include or literal-path token.</param>
        /// <param name="index">The directive's index in the owning template's body.</param>
        /// <param name="indentationWidth">The absolute indentation at the insertion point.</param>
        public readonly struct IncludeSlot(TokenizedTemplate owner, KeywordValueToken declaration, int index, int indentationWidth)
        {
            private readonly TokenizedTemplate _owner = owner;

            /// <summary>
            /// Gets the original include or literal-path token, including its source location.
            /// </summary>
            public KeywordValueToken Declaration { get; } = declaration;

            /// <summary>
            /// Gets the directive's index in the owning template's body.
            /// </summary>
            public int Index { get; } = index;

            /// <summary>
            /// Gets the absolute indentation at the insertion point.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Replaces this include directive with a template body at the include's indentation.
            /// </summary>
            /// <remarks>
            /// Returns a new template without changing the owning snapshot. Subsequent replacements must use
            /// slots from the returned template. Content must have a zero-offset body and a terminal
            /// end-of-source token, which is not inserted. Headers and source diagnostics are retained from
            /// the owning template; the composer owns merging source metadata and resolving inserted directives.
            /// </remarks>
            /// <param name="content">The content to insert.</param>
            /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
            public TokenizedTemplate Replace(TokenizedTemplate content, CancellationToken cancellationToken = default) => _owner.ReplaceRange
            (
                Index,
                Index + 1,
                content,
                0,
                content._tokens.Length - 1,
                IndentationWidth,
                cancellationToken
            );
        }

        /// <summary>
        /// Identifies a block declaration, its body, and its indentation envelope in one template snapshot.
        /// </summary>
        /// <remarks>
        /// All end indexes are exclusive. A block consists of its declaration alone or a declaration followed
        /// by an opening indent, body, and closing outdent. Body boundaries are derived from that envelope.
        /// Nested blocks remain separate slots in source order.
        /// </remarks>
        /// <param name="owner">The template snapshot containing the block.</param>
        /// <param name="declaration">The original block declaration.</param>
        /// <param name="startIndex">The declaration's index in the owning template's body.</param>
        /// <param name="endIndex">The first index after the block, including its closing outdent.</param>
        /// <param name="indentationWidth">The absolute indentation of the declaration.</param>
        /// <param name="bodyIndentationWidth">The absolute indentation at which the body starts.</param>
        public readonly struct BlockSlot
        (
            TokenizedTemplate owner,
            BlockToken declaration,
            int startIndex,
            int endIndex,
            int indentationWidth,
            int bodyIndentationWidth
        )
        {
            private readonly TokenizedTemplate _owner = owner;

            /// <summary>
            /// Gets the original declaration, including its name, mode, and source location.
            /// </summary>
            public BlockToken Declaration { get; } = declaration;

            /// <summary>
            /// Gets the declaration's index in the owning template's body.
            /// </summary>
            public int StartIndex { get; } = startIndex;

            /// <summary>
            /// Gets the first index after the entire block, including its closing outdent.
            /// </summary>
            public int EndIndex { get; } = endIndex;

            /// <summary>
            /// Gets the absolute indentation of the declaration.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Gets the absolute indentation at which the body starts.
            /// </summary>
            public int BodyIndentationWidth { get; } = bodyIndentationWidth;

            /// <summary>
            /// Gets the first token inside the indentation envelope, or <see cref="EndIndex"/> for a declaration-only block.
            /// </summary>
            public int BodyStartIndex => EndIndex == StartIndex + 1 ? EndIndex : StartIndex + 2;

            /// <summary>
            /// Gets the first index after the body, before the closing outdent when present.
            /// </summary>
            public int BodyEndIndex => EndIndex == StartIndex + 1 ? EndIndex : EndIndex - 1;

            /// <summary>
            /// Replaces this block's body with another block's body while retaining the target declaration.
            /// </summary>
            /// <remarks>
            /// Each slot supplies its owning snapshot. The donor's indentation envelope and source spans
            /// are transplanted at the target declaration's indentation. Returns a new template without
            /// changing either snapshot; subsequent replacements must use slots from the returned template.
            /// The target remains addressable in the returned template. This performs replacement regardless
            /// of the donor declaration's mode; operation selection belongs to the composer.
            /// Headers and source diagnostics are retained from the target's owning template.
            /// </remarks>
            /// <param name="content">The block whose body supplies the replacement.</param>
            /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
            public TokenizedTemplate Replace(BlockSlot content, CancellationToken cancellationToken = default) => _owner.ReplaceRange
            (
                StartIndex + 1,
                EndIndex,
                content._owner,
                content.StartIndex + 1,
                content.EndIndex,
                IndentationWidth - content.IndentationWidth,
                cancellationToken
            );
        }

        /// <summary>
        /// Gets the immutable source tokens remaining after header extraction, including opaque recovery markers.
        /// </summary>
        public IReadOnlyList<Token> Body { get; }

        /// <summary>
        /// Gets the normalized namespace imports extracted from the source preamble, retaining duplicates.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; }

        /// <summary>
        /// Gets the recognized inheritance directive from the source header, or <see langword="null"/> when none was extracted.
        /// </summary>
        public ExtendsToken? Extends { get; }

        /// <summary>
        /// Gets a read-only snapshot of the lexing diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// Replacement preserves this snapshot; the composer owns merging diagnostics from referenced sources.
        /// </remarks>
        public IReadOnlyCollection<SourceDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether this source's lexing diagnostics contain no errors, regardless of errors from other sources.
        /// </summary>
        public bool IsValid { get; }

        /// <summary>
        /// Gets the ordinary and filtered include slots in body order.
        /// </summary>
        public IReadOnlyList<IncludeSlot> Includes { get; }

        /// <summary>
        /// Gets all block slots, including nested declarations, in body order.
        /// </summary>
        public IReadOnlyList<BlockSlot> Blocks { get; }

        /// <summary>
        /// Gets whether the current body contains opaque recovery content that may hide composition directives.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="IsValid"/>, this describes the effective body and changes when recovery tokens are replaced.
        /// </remarks>
        public bool HasOpaqueContent { get; }

        /// <summary>
        /// Reports lexing diagnostics, extracts trustworthy headers, and indexes the recovered body.
        /// </summary>
        /// <remarks>
        /// The first error marker ends header recognition and remains in the body with all following tokens.
        /// Slot discovery preserves duplicates and does not resolve references or validate inheritance operations.
        /// The retained diagnostic snapshot belongs only to this source.
        /// </remarks>
        public static TokenizedTemplate Create(SourceReader source, DiagnosticBag diagnostics, CSharpParseOptions? parseOptions, CancellationToken cancellation)
        {
            int
                diagnosticCheckpoint = diagnostics.Count,
                errorCheckpoint = diagnostics.ErrorCount;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>();
            ImmutableArray<NameSyntax>.Builder usings = ImmutableArray.CreateBuilder<NameSyntax>();

            ExtendsToken? extends = null;
            bool inPreamble = true;

            foreach (Token token in Lexer.Tokenize(source, diagnostics, 0, parseOptions, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();

                if (inPreamble)
                {
                    switch (token)
                    {
                        case NewlineToken or SilentCommentToken:
                            if (usings.Count is 0 && extends is null)
                                tokens.Add(token);
                            continue;

                        case UsingToken @using when extends is null:
                            tokens.Clear();
                            usings.Add(@using.Value.WithoutTrivia().NormalizeWhitespace());
                            continue;

                        case ExtendsToken parent when extends is null:
                            tokens.Clear();
                            extends = parent;
                            continue;
                    }

                    inPreamble = false;
                }

                tokens.Add(token);
            }

            return new TokenizedTemplate
            (
                tokens.ToImmutable(),
                usings.ToImmutable(),
                extends,
                diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                diagnostics.ErrorCount == errorCheckpoint,
                cancellation
            );
        }
    }
}
