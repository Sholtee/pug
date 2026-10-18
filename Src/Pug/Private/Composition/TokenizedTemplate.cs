/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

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
        /// Copies a source range, rebasing only indentation tokens.
        /// </summary>
        private static void AppendRange
        (
            ImmutableArray<Token>.Builder output,
            IReadOnlyList<Token> content,
            int start,
            int end,
            int indentationOffset,
            CancellationToken cancellationToken
        )
        {
            for (int index = start; index < end; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                output.Add
                (
                    content[index].Rebase(indentationOffset)
                );
            }
        }

        /// <summary>
        /// Derives composition slots and opaque-content state from the current token body.
        /// </summary>
        private (IReadOnlyList<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, IReadOnlyList<MixinSlot> Mixins, bool HasOpaqueContent) IndexBody(ImmutableArray<Token> tokens, CancellationToken cancellationToken)
        {
            ImmutableArray<IncludeSlot>.Builder includes = ImmutableArray.CreateBuilder<IncludeSlot>();
            ImmutableArray<BlockSlot>.Builder blocks = ImmutableArray.CreateBuilder<BlockSlot>(0);
            ImmutableArray<MixinSlot>.Builder mixins = ImmutableArray.CreateBuilder<MixinSlot>(0);

            Stack<int>
                openBlocks = [],
                openMixins = [];

            bool
                hasOpaqueContent = false,
                atTopLevel = true;

            for (int index = 0, indentationWidth = 0; index < tokens.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[index];

                if (token is IndentToken indent && blocks.Count > 0 && blocks[^1].StartIndex == index - 1)
                {
                    int blockIndex = blocks.Count - 1;

                    blocks[blockIndex] = blocks[blockIndex] with
                    {
                        BodyIndentationWidth = indent.Width
                    };

                    openBlocks.Push(blockIndex);
                }

                if (token is OutdentToken outdent)
                    while (openBlocks.Count > 0 && blocks[openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                    {
                        int blockIndex = openBlocks.Pop();
                        blocks[blockIndex] = blocks[blockIndex] with
                        {
                            EndIndex = index + 1
                        };
                    }

                switch (token)
                {
                    case IncludeToken or IncludePathToken:
                        includes.Add
                        (
                            new IncludeSlot(this, token, index, indentationWidth)
                        );
                        break;

                    case BlockToken block:
                        blocks.Add
                        (
                            new BlockSlot(this, block, index, index + 1, indentationWidth, indentationWidth)
                        );
                        break;

                    case MixinToken mixin:
                        openMixins.Push(mixins.Count);
                        mixins.Add
                        (
                            new MixinSlot(this, mixin, index, index + 1, indentationWidth, atTopLevel)
                        );
                        break;

                    case ErrorToken:
                        hasOpaqueContent = true;
                        break;

                    case IndentationToken indentation:
                        indentationWidth = indentation.Width;
                        break;
                }

                // Indented and colon-expanded bodies end at the first layout boundary at or above
                // their declaration's indentation. EOF also closes malformed declarations without bodies.
                if (token is LayoutToken or EosToken)
                    while (openMixins.Count > 0 && (token is EosToken || mixins[openMixins.Peek()].IndentationWidth >= indentationWidth))
                    {
                        int mixinIndex = openMixins.Pop();

                        mixins[mixinIndex] = mixins[mixinIndex] with
                        {
                            EndIndex = token is EosToken ? index : index + 1
                        };
                    }

                // Zero indentation alone is insufficient: colon expansion still belongs to its parent.
                atTopLevel = indentationWidth is 0 && token is LayoutToken;
            }

            return (includes.ToImmutable(), blocks.ToImmutable(), mixins.ToImmutable(), hasOpaqueContent);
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
            Usings = usings;
            Extends = extends;
            Diagnostics = diagnostics;
            IsValid = isValid;
            (Includes, Blocks, Mixins, HasOpaqueContent) = IndexBody(tokens, cancellationToken);
        }

        /// <summary>
        /// Splices and rebases a token range, then indexes the resulting body.
        /// </summary>
        private TokenizedTemplate ReplaceRange
        (
            int startIndex,
            int endIndex,
            IReadOnlyList<Token> content,
            int contentStartIndex,
            int contentEndIndex,
            int indentationOffset,
            CancellationToken cancellationToken
        )
        {
            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
            (
                _tokens.Length - (endIndex - startIndex) + contentEndIndex - contentStartIndex
            );

            tokens.AddRange
            (
                _tokens.AsSpan(0, startIndex)
            );

            AppendRange
            (
                tokens,
                content,
                contentStartIndex,
                contentEndIndex,
                indentationOffset,
                cancellationToken
            );

            tokens.AddRange
            (
                _tokens.AsSpan(endIndex, _tokens.Length - endIndex)
            );

            return WithTokens(tokens.MoveToImmutable(), cancellationToken);
        }

        /// <summary>
        /// Creates a snapshot with new tokens while retaining the source metadata.
        /// </summary>
        private TokenizedTemplate WithTokens(ImmutableArray<Token> tokens, CancellationToken cancellationToken) => new
        (
            tokens,
            Usings,
            Extends,
            Diagnostics,
            IsValid,
            cancellationToken
        );
        #endregion

        /// <summary>
        /// Identifies a mixin declaration and its complete body in one template snapshot.
        /// </summary>
        /// <remarks>
        /// Ranges include the closing layout token when present, but never the end-of-source token.
        /// Nested declarations have their own slots inside the enclosing declaration's range.
        /// </remarks>
        /// <param name="Owner">The immutable snapshot containing the declaration and its body.</param>
        /// <param name="Declaration">The original mixin declaration, retaining its source location.</param>
        /// <param name="StartIndex">The declaration's index in the owning template's body.</param>
        /// <param name="EndIndex">The first index after the declaration and its complete body.</param>
        /// <param name="IndentationWidth">The absolute indentation at the declaration.</param>
        /// <param name="IsTopLevel">Whether the declaration begins a top-level statement, excluding colon expansion.</param>
        public readonly record struct MixinSlot
        (
            TokenizedTemplate Owner,
            MixinToken Declaration,
            int StartIndex,
            int EndIndex,
            int IndentationWidth,
            bool IsTopLevel
        )
        {
            /// <summary>
            /// Prepends this top-level declaration and its complete body to another template.
            /// </summary>
            /// <remarks>
            /// The caller selects slots with <see cref="IsTopLevel"/>. The indexed range retains caller-block
            /// placeholders, includes, and original source locations. Returns a new snapshot whose slots
            /// belong to that snapshot; both source templates remain unchanged.
            /// </remarks>
            /// <param name="target">The template receiving the declaration.</param>
            /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
            public TokenizedTemplate Prepend(TokenizedTemplate target, CancellationToken cancellationToken = default)
            {
                Token boundary = Owner._tokens[EndIndex - 1];

                ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
                (
                    EndIndex - StartIndex + target._tokens.Length + (boundary is LayoutToken ? 0 : 1)
                );

                tokens.AddRange
                (
                    Owner._tokens.AsSpan(StartIndex, EndIndex - StartIndex)
                );

                // A malformed declaration without a body still needs a boundary before the layout.
                if (boundary is not LayoutToken)
                    tokens.Add
                    (
                        new NewlineToken { SourceSpan = boundary.SourceSpan }
                    );

                tokens.AddRange(target._tokens);
                return target.WithTokens(tokens.MoveToImmutable(), cancellationToken);
            }
        }

        /// <summary>
        /// Identifies an ordinary or filtered include directive in one template snapshot.
        /// </summary>
        /// <param name="Owner">The template snapshot containing the directive.</param>
        /// <param name="Declaration">The original include or literal-path token, retaining its source location.</param>
        /// <param name="Index">The directive's index in the owning template's body.</param>
        /// <param name="IndentationWidth">The absolute indentation at the insertion point.</param>
        public readonly record struct IncludeSlot(TokenizedTemplate Owner, Token Declaration, int Index, int IndentationWidth)
        {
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
            public TokenizedTemplate Replace(IReadOnlyList<Token> content, CancellationToken cancellationToken = default) => Owner.ReplaceRange
            (
                Index,
                Index + 1,
                content,
                0,
                content.Count - 1,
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
        /// <param name="Owner">The template snapshot containing the block.</param>
        /// <param name="Declaration">The original block declaration, retaining its name, mode, and source location.</param>
        /// <param name="StartIndex">The declaration's index in the owning template's body.</param>
        /// <param name="EndIndex">The first index after the block, including its closing outdent.</param>
        /// <param name="IndentationWidth">The absolute indentation of the declaration.</param>
        /// <param name="BodyIndentationWidth">The absolute indentation at which the body starts.</param>
        public readonly record struct BlockSlot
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
            private bool HasTrailingNewline => Owner._tokens[BodyEndIndex - 1] is NewlineToken;

            private void AppendBody(ImmutableArray<Token>.Builder output, int indentationWidth, CancellationToken cancellationToken)
            {
                AppendRange
                (
                    output,
                    Owner._tokens,
                    BodyStartIndex,
                    BodyEndIndex,
                    indentationWidth - BodyIndentationWidth,
                    cancellationToken
                );

                if (!HasTrailingNewline)
                    output.Add
                    (
                        new NewlineToken
                        {
                            SourceSpan = Owner._tokens[EndIndex - 1].SourceSpan
                        }
                    );
            }

            private TokenizedTemplate Combine(BlockSlot content, bool prepend, CancellationToken cancellationToken)
            {
                int contentBodyLength = content.BodyEndIndex - content.BodyStartIndex;
                if (contentBodyLength == 0)
                    return Owner;

                if (BodyStartIndex == BodyEndIndex)
                    return Replace(content, cancellationToken);

                (BlockSlot first, BlockSlot last) = prepend ? (content, this) : (this, content);

                ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
                (
                    Owner._tokens.Length + contentBodyLength + (first.HasTrailingNewline ? 0 : 1) + (last.HasTrailingNewline ? 0 : 1)
                );

                tokens.AddRange
                (
                    Owner._tokens.AsSpan(0, BodyStartIndex)
                );

                first.AppendBody
                (
                    tokens,
                    BodyIndentationWidth,
                    cancellationToken
                );

                last.AppendBody
                (
                    tokens,
                    BodyIndentationWidth,
                    cancellationToken
                );

                tokens.AddRange
                (
                    Owner._tokens.AsSpan
                    (
                        BodyEndIndex,
                        Owner._tokens.Length - BodyEndIndex
                    )
                );

                return Owner.WithTokens
                (
                    tokens.MoveToImmutable(),
                    cancellationToken
                );
            }

            private TokenizedTemplate Replace(BlockSlot content, CancellationToken cancellationToken) => Owner.ReplaceRange
            (
                StartIndex + 1,
                EndIndex,
                content.Owner._tokens,
                content.StartIndex + 1,
                content.EndIndex,
                IndentationWidth - content.IndentationWidth,
                cancellationToken
            );
            #endregion

            /// <summary>
            /// Gets the first token inside the indentation envelope, or <see cref="EndIndex"/> for a declaration-only block.
            /// </summary>
            public int BodyStartIndex => EndIndex == StartIndex + 1 ? EndIndex : StartIndex + 2;

            /// <summary>
            /// Gets the first index after the body, before the closing outdent when present.
            /// </summary>
            public int BodyEndIndex => EndIndex == StartIndex + 1 ? EndIndex : EndIndex - 1;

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

        /// <summary>
        /// Gets the normalized namespace imports extracted from the source preamble, retaining duplicates.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; }

        /// <summary>
        /// Gets the recognized inheritance directive from the source header, or <see langword="null"/> when none was extracted.
        /// </summary>
        public ExtendsToken? Extends { get; }

        /// <summary>
        /// Gets a read-only snapshot of the lexing and directive-placement diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// Replacement preserves this snapshot; the composer owns merging diagnostics from referenced sources.
        /// </remarks>
        public IReadOnlyCollection<SourceDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether this source's diagnostics contain no errors, regardless of errors from other sources.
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
        /// Gets all mixin declaration ranges, including nested declarations, in body order.
        /// </summary>
        public IReadOnlyList<MixinSlot> Mixins { get; }

        /// <summary>
        /// Gets whether the current body contains opaque recovery content that may hide composition directives.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="IsValid"/>, this describes the effective body and changes when recovery tokens are replaced.
        /// </remarks>
        public bool HasOpaqueContent { get; }

        /// <summary>
        /// Gets the effective token body, normalizing block declarations on demand.
        /// </summary>
        /// <remarks>
        /// Composition retains block declarations and their original indentation so later overrides can
        /// still target nested blocks. Before parsing, these declarations must be removed, their contents
        /// rebased, and line separation between contributing bodies preserved.
        /// Normalization is deferred until this method is called to avoid creating normalized bodies for
        /// intermediate include and inheritance snapshots. Call after the composition edits are complete.
        /// Each call normalizes independently without changing this snapshot or previously returned bodies.
        /// When no block declarations require normalization, the original tokens are returned without checking cancellation.
        /// </remarks>
        /// <param name="cancellationToken">Cancels body normalization.</param>
        /// <returns>The normalized body, or the original tokens when there are no block declarations.</returns>
        /// <exception cref="OperationCanceledException">Body normalization was canceled.</exception>
        public IReadOnlyList<Token> GetBody(CancellationToken cancellationToken = default)
        {
            if (Blocks.Count is 0)
                return _tokens;

            List<Token> output = new(_tokens.Length);
            Token? boundary = null;
            int blockIndex = 0;

            Emit(0, _tokens.Length, 0);
            return output;

            void Emit(int start, int end, int indentationOffset)
            {
                for (int index = start; index < end;)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (blockIndex < Blocks.Count && Blocks[blockIndex].StartIndex == index)
                    {
                        BlockSlot block = Blocks[blockIndex++];
                        int firstToken = output.Count;

                        Emit
                        (
                            block.BodyStartIndex,
                            block.BodyEndIndex,
                            indentationOffset + block.IndentationWidth - block.BodyIndentationWidth
                        );

                        if (output.Count > firstToken)
                            boundary = _tokens[block.EndIndex - 1];

                        index = block.EndIndex;
                        continue;
                    }

                    Token token = _tokens[index++].Rebase(indentationOffset);

                    if (boundary is not null && token is not (LayoutToken or EosToken) && output[^1] is not LayoutToken)
                        output.Add
                        (
                            new NewlineToken
                            {
                                SourceSpan = boundary.SourceSpan
                            }
                        );

                    boundary = null;
                    output.Add(token);
                }
            }
        }

        /// <summary>
        /// Reports source diagnostics, extracts trustworthy headers, and indexes the recovered body.
        /// </summary>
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

                if (token is ExtendsToken invalidExtends)
                    diagnostics.AddCompositionError(Resources.TemplateTokenReader_InvalidExtends, invalidExtends.SourceSpan.Start, invalidExtends.SourceSpan.Document);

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
