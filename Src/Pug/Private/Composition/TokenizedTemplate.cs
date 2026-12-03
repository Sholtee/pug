/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Retains an immutable template body, indexed composition slots, and the imports required by its contributors.
    /// </summary>
    /// <remarks>
    /// Imports are distinct normalized namespace names without ordering guarantees. Slot edits merge incoming
    /// imports while retaining the receiving source's inheritance header and diagnostics.
    /// Slot ranges and structural boundaries belong to this snapshot and remain unchanged after publication.
    /// </remarks>
    internal sealed class TokenizedTemplate
    {
        #region Private
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly ImmutableArray<Token> _tokens;

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly ImmutableHashSet<NameSyntax> _imports;

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly ImmutableArray<int> _indexBoundaries;

        /// <summary>
        /// Finds a candidate end for reindexing at or after the token index, or the token count if no boundary remains.
        /// </summary>
        /// <remarks>
        /// A structural boundary is a top-level token position with no pending block, open block, or open mixin.
        /// Unchanged suffix indexes can be reused only if the edited tokens also leave the indexer in this state.
        /// </remarks>
        private int FindBoundaryAtOrAfter(int index)
        {
            int boundaryIndex = _indexBoundaries.BinarySearch(index);
            // BinarySearch encodes a miss as ~insertionIndex. For example, searching [0, 5, 10]
            // for 7 returns ~2; decoding it selects the next boundary, 10.
            if (boundaryIndex < 0)
                boundaryIndex = ~boundaryIndex;

            return boundaryIndex < _indexBoundaries.Length ? _indexBoundaries[boundaryIndex] : _tokens.Length;
        }

        /// <summary>
        /// Finds the nearest structural boundary at or before the token index from which to reindex an edited range.
        /// </summary>
        /// <remarks>
        /// A structural boundary is a top-level token position with no pending block, open block, or open mixin,
        /// allowing indexing to restart without retaining state from earlier tokens.
        /// </remarks>
        private int FindBoundaryBeforeOrAt(int index)
        {
            int boundaryIndex = _indexBoundaries.BinarySearch(index);
            if (boundaryIndex < 0)
                boundaryIndex = ~boundaryIndex - 1;

            return _indexBoundaries[boundaryIndex];
        }

        private TokenizedTemplate(SourceReader source, DiagnosticBag diagnostics, Lexer lexer, CancellationToken cancellationToken)
        {
            int
                diagnosticCheckpoint = diagnostics.Count,
                errorCheckpoint = diagnostics.ErrorCount;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>();

            ImmutableHashSet<NameSyntax>.Builder usings = ImmutableHashSet<NameSyntax>.CreateBuilder
            (
                static import => import.ToFullString(),
                StringComparer.Ordinal
            );

            BodyIndexer indexer = new(this);

            ExtendsToken? extends = null;

            bool inPreamble = true;

            foreach (Token token in lexer.Tokenize(source, diagnostics, 0, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (token is DoctypeToken doctype)
                    DeclaredDoctype ??= doctype;

                if (inPreamble)
                {
                    switch (token)
                    {
                        case NewlineToken or CommentToken { IsRendered: false }:
                            if (usings.Count is 0 && extends is null)
                                Add(token);
                            continue;

                        case UsingToken @using when extends is null:
                            tokens.Clear();
                            indexer.ResetPreamble();
                            usings.Add
                            (
                                @using.Value.WithoutTrivia().NormalizeWhitespace()
                            );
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
                    diagnostics.AddCompositionError
                    (
                        DiagnosticCode.InvalidExtends,
                        Resources.TemplateTokenReader_InvalidExtends,
                        invalidExtends.SourceSpan.Start,
                        invalidExtends.SourceSpan.Document
                    );

                Add(token);
            }

            _tokens = tokens.ToImmutable();
            _imports = usings.ToImmutable();

            Extends = extends;
            Diagnostics = diagnostics.ToReadOnlyList(diagnosticCheckpoint);
            IsValid = diagnostics.ErrorCount == errorCheckpoint;

            (Includes, Blocks, TopLevelMixins, _indexBoundaries) = indexer.Build();

            void Add(Token token)
            {
                tokens.Add(token);
                indexer.Add(token, tokens.Count - 1);
            }
        }

        private TokenizedTemplate
        (
            // The previous snapshot supplies document metadata and reusable slot indexes.
            TokenizedTemplate previousSnapshot,
            // Complete body of the new snapshot. ReplaceRange supplies the edited tokens,
            // while WithAdditionalImports shares the previous snapshot's token array.
            ImmutableArray<Token> resultTokens,
            ImmutableHashSet<NameSyntax> imports,
            int startIndexInclusive,
            int endIndexExclusive,
            CancellationToken cancellationToken
        )
        {
            _tokens = resultTokens;
            _imports = imports;

            Extends = previousSnapshot.Extends;
            DeclaredDoctype = previousSnapshot.DeclaredDoctype;
            Diagnostics = previousSnapshot.Diagnostics;
            IsValid = previousSnapshot.IsValid;

            int
                delta = resultTokens.Length - previousSnapshot._tokens.Length,
                windowStart = previousSnapshot.FindBoundaryBeforeOrAt(startIndexInclusive),
                sourceWindowEnd = previousSnapshot.FindBoundaryAtOrAfter(endIndexExclusive),
                tokenIndex = windowStart;

            BodyIndexer indexer = new(this);
            indexer.CopyPrefix(previousSnapshot, windowStart, cancellationToken);

            // Reindex the edited region
            for (int targetWindowEnd = sourceWindowEnd + delta; ; targetWindowEnd = sourceWindowEnd + delta)
            {
                for (; tokenIndex < targetWindowEnd; tokenIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    indexer.Add(resultTokens[tokenIndex], tokenIndex);
                }

                // At a stable boundary, the indexer is at top level with no open block or mixin,
                // so the unchanged suffix indexes can be reused. At the end of the source, all
                // remaining tokens have been reindexed and there is no suffix left to reuse.
                if (indexer.IsStable || sourceWindowEnd == previousSnapshot._tokens.Length)
                    break;

                sourceWindowEnd = previousSnapshot.FindBoundaryAtOrAfter(sourceWindowEnd + 1);
            }

            indexer.CopySuffix(previousSnapshot, sourceWindowEnd, delta, cancellationToken);

            (Includes, Blocks, TopLevelMixins, _indexBoundaries) = indexer.Build();
        }
        #endregion

        /// <summary>
        /// Replaces a snapshot range with one slice and retains the source metadata.
        /// </summary>
        public TokenizedTemplate ReplaceRange
        (
            int startIndex,
            int endIndex,
            TokenSlice content,
            IReadOnlyCollection<NameSyntax> usings,
            CancellationToken cancellationToken
        ) => ReplaceRange(startIndex, endIndex, content, default, usings, cancellationToken);

        /// <summary>
        /// Replaces a snapshot range with two slices, preserving surrounding tokens and source metadata.
        /// </summary>
        /// <remarks>The replaced range also determines the region supplied to incremental indexing.</remarks>
        public TokenizedTemplate ReplaceRange
        (
            int startIndex,
            int endIndex,
            TokenSlice first,
            TokenSlice second,
            IReadOnlyCollection<NameSyntax> usings,
            CancellationToken cancellationToken
        )
        {
            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
            (
                _tokens.Length - (endIndex - startIndex) + first.Count + second.Count
            );

            tokens.AddRange
            (
                _tokens.AsSpan(0, startIndex)
            );

            first.AppendTo(tokens, cancellationToken);

            second.AppendTo(tokens, cancellationToken);

            tokens.AddRange
            (
                _tokens.AsSpan(endIndex, _tokens.Length - endIndex)
            );

            ImmutableHashSet<NameSyntax> imports = _imports.Union(usings);

            return new
            (
                this,
                tokens.MoveToImmutable(),
                imports,
                startIndex,
                endIndex,
                cancellationToken
            );
        }

        /// <summary>
        /// Gets the unnormalized tokens used by snapshot-owned slot ranges.
        /// </summary>
        public IReadOnlyList<Token> Tokens => _tokens;

        /// <summary>
        /// Gets token offsets at which indexing can resume without open declarations or indentation state.
        /// </summary>
        /// <example>
        /// <code language="pug">
        /// include header
        /// block content
        ///   p Original
        /// include footer
        /// </code>
        /// Changing <c>p Original</c> to <c>p Updated</c> reindexes from <c>block content</c>
        /// through the outdent before <c>include footer</c>. It cannot start directly at
        /// <c>p Original</c> because the enclosing block must be tracked. The slots for
        /// <c>include header</c> and <c>include footer</c> are reused.
        /// Boundaries store the token offsets of these safe restart points, not line numbers.
        /// </example>
        public IReadOnlyList<int> IndexBoundaries => _indexBoundaries;

        /// <summary>
        /// Retains this body while merging imports from another snapshot.
        /// </summary>
        public TokenizedTemplate WithAdditionalImports(IReadOnlyCollection<NameSyntax> usings, CancellationToken cancellationToken) => new TokenizedTemplate
        (
            this,
            _tokens,
            _imports.Union(usings),
            0,
            0,
            cancellationToken
        );

        /// <summary>
        /// Gets the distinct normalized imports required by this snapshot, without ordering guarantees.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings => _imports;

        /// <summary>
        /// Gets the recognized inheritance directive from the source header, or <see langword="null"/> when none was extracted.
        /// </summary>
        public ExtendsToken? Extends { get; }

        /// <summary>
        /// Gets the first explicit doctype from this source, or the root layout after inheritance.
        /// </summary>
        /// <remarks>Snapshot edits preserve the declaration without inferring a document mode from body content.</remarks>
        public DoctypeToken? DeclaredDoctype { get; }

        /// <summary>
        /// Gets a read-only snapshot of the lexing and directive-placement diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// Replacement preserves this snapshot; the composer owns merging diagnostics from referenced sources.
        /// </remarks>
        public IReadOnlyCollection<Diagnostic> Diagnostics { get; }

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
        /// Selects a parent layout while retaining both snapshots' imports.
        /// </summary>
        /// <remarks>
        /// Imports contribute even when a descendant has no slots. The parent retains its tokens, source
        /// diagnostics, and inheritance header; neither input snapshot is changed.
        /// </remarks>
        public TokenizedTemplate SelectParentLayout(TokenizedTemplate parent, CancellationToken cancellationToken = default) => parent.WithAdditionalImports
        (
            _imports,
            cancellationToken
        );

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
                return Tokens;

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
        public static TokenizedTemplate Create(SourceReader source, DiagnosticBag diagnostics, Lexer lexer, CancellationToken cancellation) => new
        (
            source,
            diagnostics,
            lexer,
            cancellation
        );
    }
}
