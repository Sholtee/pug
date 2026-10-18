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
    /// Retains an immutable template body, indexed composition slots, and the imports required by its contributors.
    /// </summary>
    /// <remarks>
    /// Imports are distinct normalized namespace names in first-discovery order. Slot edits merge incoming
    /// imports while retaining the receiving source's inheritance header and diagnostics.
    /// </remarks>
    internal sealed class TokenizedTemplate
    {
        #region Private
        private readonly ImmutableArray<Token> _tokens;
        private readonly TemplateImports _imports;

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
        /// Derives composition slots from the current token body.
        /// </summary>
        /// <remarks>
        /// Construction-local mutable state shared by source tokenization and edited snapshots.
        /// Slots reference the snapshot under construction, which is published only after completion.
        /// </remarks>
        private struct BodyIndexer(TokenizedTemplate owner)
        {
            private readonly ImmutableArray<IncludeSlot>.Builder _includes = ImmutableArray.CreateBuilder<IncludeSlot>();

            private readonly ImmutableArray<BlockSlot>.Builder _blocks = ImmutableArray.CreateBuilder<BlockSlot>(0);

            private readonly ImmutableArray<MixinSlot>.Builder _mixins = ImmutableArray.CreateBuilder<MixinSlot>(0);

            private readonly Stack<int> _openBlocks = [];

            private int
                _indentationWidth = 0,
                _openMixin = -1;

            private bool _atTopLevel = true;

            /// <summary>
            /// Restores the initial layout state when source headers discard leading trivia.
            /// </summary>
            /// <remarks>
            /// Only newlines and silent comments can have been indexed before this reset.
            /// Token positions are supplied by the caller, and no slots have been opened.
            /// </remarks>
            public void ResetPreamble() => _atTopLevel = true;

            /// <summary>
            /// Indexes one retained token without publishing the owning snapshot.
            /// </summary>
            public void Add(Token token, int index)
            {
                if (token is IndentToken indent && _blocks.Count > 0 && _blocks[^1].StartIndex == index - 1)
                {
                    int blockIndex = _blocks.Count - 1;

                    _blocks[blockIndex] = _blocks[blockIndex] with
                    {
                        BodyIndentationWidth = indent.Width
                    };

                    _openBlocks.Push(blockIndex);
                }

                if (token is OutdentToken outdent)
                    while (_openBlocks.Count > 0 && _blocks[_openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                    {
                        int blockIndex = _openBlocks.Pop();
                        _blocks[blockIndex] = _blocks[blockIndex] with
                        {
                            EndIndex = index + 1
                        };
                    }

                switch (token)
                {
                    case IncludeToken or IncludePathToken:
                        _includes.Add
                        (
                            new IncludeSlot(owner, token, index, _indentationWidth)
                        );
                        break;

                    case BlockToken block:
                        _blocks.Add
                        (
                            new BlockSlot(owner, block, index, index + 1, _indentationWidth, _indentationWidth)
                        );
                        break;

                    case MixinToken mixin when _atTopLevel:
                        _openMixin = _mixins.Count;
                        _mixins.Add
                        (
                            new MixinSlot(owner, mixin, index, index + 1)
                        );
                        break;

                    case IndentationToken indentation:
                        _indentationWidth = indentation.Width;
                        break;
                }

                // Only top-level declarations need slots. The boundary before the next declaration
                // closes the current range; nested declarations remain within its tokens.
                // EOF also closes malformed declarations without bodies.
                if (_openMixin >= 0 && (token is EosToken || token is LayoutToken && _indentationWidth is 0))
                {
                    _mixins[_openMixin] = _mixins[_openMixin] with
                    {
                        EndIndex = token is EosToken ? index : index + 1
                    };
                    _openMixin = -1;
                }

                // Zero indentation alone is insufficient: colon expansion still belongs to its parent.
                _atTopLevel = _indentationWidth is 0 && token is LayoutToken;
            }

            /// <summary>
            /// Freezes the completed index for publication with its owning snapshot.
            /// </summary>
            public readonly (IReadOnlyList<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, IReadOnlyList<MixinSlot> TopLevelMixins) Build() =>
                (_includes.ToImmutable(), _blocks.ToImmutable(), _mixins.ToImmutable());
        }

        private TokenizedTemplate(SourceReader source, DiagnosticBag diagnostics, CSharpParseOptions? parseOptions, CancellationToken cancellationToken)
        {
            int
                diagnosticCheckpoint = diagnostics.Count,
                errorCheckpoint = diagnostics.ErrorCount;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>();
            TemplateImports.Builder? usings = null;
            BodyIndexer indexer = new(this);

            ExtendsToken? extends = null;
            bool inPreamble = true;

            foreach (Token token in Lexer.Tokenize(source, diagnostics, 0, parseOptions, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (inPreamble)
                {
                    switch (token)
                    {
                        case NewlineToken or SilentCommentToken:
                            if (usings is null && extends is null)
                                Add(token);
                            continue;

                        case UsingToken @using when extends is null:
                            tokens.Clear();
                            indexer.ResetPreamble();
                            (usings ??= new()).Add(@using.Value.WithoutTrivia().NormalizeWhitespace());
                            continue;

                        case ExtendsToken parent when extends is null:
                            tokens.Clear();
                            indexer.ResetPreamble();
                            extends = parent;
                            continue;
                    }

                    inPreamble = false;
                }

                if (token is ExtendsToken invalidExtends)
                    diagnostics.AddCompositionError(Resources.TemplateTokenReader_InvalidExtends, invalidExtends.SourceSpan.Start, invalidExtends.SourceSpan.Document);

                Add(token);
            }

            _tokens = tokens.ToImmutable();
            _imports = usings?.Build() ?? TemplateImports.Empty;
            Extends = extends;
            Diagnostics = diagnostics.ToReadOnlyList(diagnosticCheckpoint);
            IsValid = diagnostics.ErrorCount == errorCheckpoint;
            (Includes, Blocks, TopLevelMixins) = indexer.Build();

            void Add(Token token)
            {
                int index = tokens.Count;
                tokens.Add(token);
                indexer.Add(token, index);
            }
        }

        private TokenizedTemplate(TokenizedTemplate source, ImmutableArray<Token> tokens, TemplateImports imports, CancellationToken cancellationToken)
        {
            _tokens = tokens;
            _imports = imports;
            Extends = source.Extends;
            Diagnostics = source.Diagnostics;
            IsValid = source.IsValid;

            BodyIndexer indexer = new(this);

            for (int index = 0; index < tokens.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                indexer.Add(tokens[index], index);
            }

            (Includes, Blocks, TopLevelMixins) = indexer.Build();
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
            IReadOnlyCollection<NameSyntax> usings,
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

            return WithTokens(tokens.MoveToImmutable(), usings, cancellationToken);
        }

        /// <summary>
        /// Creates a snapshot with new tokens while retaining the source metadata.
        /// </summary>
        private TokenizedTemplate WithTokens(ImmutableArray<Token> tokens, IReadOnlyCollection<NameSyntax> usings, CancellationToken cancellationToken) =>
            new(this, tokens, _imports.Union(usings, cancellationToken), cancellationToken);

        /// <summary>
        /// Changes only the imports, retaining immutable tokens and rebuilding slot ownership when needed.
        /// </summary>
        private TokenizedTemplate WithImports(TemplateImports imports, CancellationToken cancellationToken) => ReferenceEquals(imports, _imports)
            ? this
            : new(this, _tokens, imports, cancellationToken);
        #endregion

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
        public readonly record struct MixinSlot(TokenizedTemplate Owner, MixinToken Declaration, int StartIndex, int EndIndex)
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
                        new NewlineToken
                        {
                            SourceSpan = boundary.SourceSpan
                        }
                    );

                tokens.AddRange(target._tokens);
                return target.WithTokens(tokens.MoveToImmutable(), Owner.Usings, cancellationToken);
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
            /// the owning template. This token-only overload is for content without additional imports.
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
                TemplateImports.Empty,
                cancellationToken
            );

            /// <summary>
            /// Replaces this include with a completed fragment, merging its imports into the returned snapshot.
            /// </summary>
            /// <remarks>The caller supplies a successful composition result. Both inputs remain unchanged.</remarks>
            public TokenizedTemplate Replace(ComposedTemplate content, CancellationToken cancellationToken = default) => Owner.ReplaceRange
            (
                Index,
                Index + 1,
                content.Tokens!,
                0,
                content.Tokens!.Count - 1,
                IndentationWidth,
                content.Usings,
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
                    return Owner.WithImports(Owner._imports.Union(content.Owner.Usings, cancellationToken), cancellationToken);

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
                    content.Owner.Usings,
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
                content.Owner.Usings,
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
        /// Gets the distinct normalized imports required by this snapshot, in first-discovery order.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings => _imports;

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
        /// Gets top-level mixin declaration ranges in body order, excluding colon-expanded declarations.
        /// </summary>
        public IReadOnlyList<MixinSlot> TopLevelMixins { get; }

        /// <summary>
        /// Selects a parent layout while retaining this descendant's imports ahead of the parent's imports.
        /// </summary>
        /// <remarks>
        /// Imports contribute even when a descendant has no slots. The parent retains its tokens, source
        /// diagnostics, and inheritance header; neither input snapshot is changed.
        /// </remarks>
        public TokenizedTemplate Inherit(TokenizedTemplate parent, CancellationToken cancellationToken = default) =>
            parent.WithImports(_imports.Union(parent.Usings, cancellationToken), cancellationToken);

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
        public static TokenizedTemplate Create(SourceReader source, DiagnosticBag diagnostics, CSharpParseOptions? parseOptions, CancellationToken cancellation) =>
            new(source, diagnostics, parseOptions, cancellation);
    }
}
