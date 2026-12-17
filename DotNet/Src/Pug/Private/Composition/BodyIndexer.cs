/********************************************************************************
* BodyIndexer.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Derives composition slots and stable indexing boundaries from a snapshot's token body.
    /// </summary>
    /// <remarks>
    /// Construction-local state; the owner must remain unpublished until indexing completes.
    /// Reference identity keeps builders and scanner state together; value copies could diverge.
    /// </remarks>
    internal sealed class BodyIndexer(TokenizedTemplate owner)
    {
        #region Private
        private const int c_noIndex = -1;

        private readonly ImmutableArray<IncludeSlot>.Builder _includes = ImmutableArray.CreateBuilder<IncludeSlot>();

        private readonly ImmutableArray<BlockSlot>.Builder _blocks = ImmutableArray.CreateBuilder<BlockSlot>(0);

        private readonly ImmutableArray<MixinSlot>.Builder _mixins = ImmutableArray.CreateBuilder<MixinSlot>(0);

        private readonly ImmutableArray<int>.Builder _boundaries = ImmutableArray.CreateRange([0]).ToBuilder();

        private readonly Stack<int> _openBlocks = [];

        private int
            _indentationWidth,
            // Retains the filter header's start so recovery removes its header and arguments with the path.
            _filteredIncludeStartIndex = c_noIndex;

        private bool
            _atTopLevel = true,
            _hasPendingBlock,
            _inMixin,
            _hasInlineBranch;

        private void CloseMixin(int endIndex)
        {
            // Only top-level mixins get slots, so the open declaration is always last.
            _mixins[^1] = _mixins[^1] with { EndIndex = endIndex };
            _inMixin = false;
            _hasInlineBranch = false;
        }
        #endregion

        /// <summary>
        /// Restores the initial layout state when source headers discard leading trivia.
        /// </summary>
        /// <remarks>
        /// Only newlines and silent comments can have been indexed before this reset.
        /// </remarks>
        public void ResetPreamble()
        {
            _atTopLevel = true;
            _boundaries.Clear();
            _boundaries.Add(0);
        }

        /// <summary>
        /// Indexes one retained token.
        /// </summary>
        public void Add(Token token, int index)
        {
            // Leave a block pending across blank lines. The next non-newline token opens its
            // body if it is an indent; otherwise, the block keeps its declaration-only range.
            if (_hasPendingBlock && token is not NewlineToken)
            {
                if (token is IndentToken indent)
                {
                    int blockIndex = _blocks.Count - 1;
                    _blocks[blockIndex] = _blocks[blockIndex] with { BodyIndentationWidth = indent.Width };
                    _openBlocks.Push(blockIndex);
                }
                _hasPendingBlock = false;
            }

            // Blank lines can precede the body. Keep same-level branches for the parser
            // to match, even when several statements share a line through colon expansion.
            if (_inMixin)
            {
                if (token is EosToken || (_atTopLevel && token is not (LayoutToken or ElseToken or ElseIfToken)))
                    CloseMixin(index);
                else if (token is OutdentToken { Width: 0 } && !_hasInlineBranch)
                    CloseMixin(index + 1);
                else if (_indentationWidth is 0 && token is ConditionToken or EachToken)
                    _hasInlineBranch = true;
            }

            switch (token)
            {
                case FilteredIncludeToken:
                    _filteredIncludeStartIndex = index;
                    break;

                case IncludeToken include:
                    _includes.Add
                    (
                        new IncludeSlot(owner, include, index, index, _indentationWidth)
                    );
                    break;

                case IncludePathToken include:
                    _includes.Add
                    (
                        new IncludeSlot(owner, include, _filteredIncludeStartIndex, index, _indentationWidth)
                    );
                    break;

                case BlockToken block:
                    _hasPendingBlock = true;
                    _blocks.Add
                    (
                        new BlockSlot(owner, block, index, index + 1, _indentationWidth, _indentationWidth)
                    );
                    break;

                case MixinToken mixin when _atTopLevel:
                    _inMixin = true;
                    _mixins.Add
                    (
                        new MixinSlot(owner, mixin, index, index + 1)
                    );
                    break;

                case LayoutToken layout:
                    // An outdent ends every open block whose body is deeper than the new level.
                    // Include the closing outdent in each completed block's range.
                    if (layout is OutdentToken outdent)
                        while (_openBlocks.Count > 0 && _blocks[_openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                        {
                            int blockIndex = _openBlocks.Pop();
                            _blocks[blockIndex] = _blocks[blockIndex] with
                            {
                                EndIndex = index + 1
                            };
                        }

                    // Both indents and outdents set the indentation used by subsequent declarations.
                    if (layout is IndentationToken indentation)
                        _indentationWidth = indentation.Width;

                    // The saved header belongs only to the current statement; a layout boundary ends that scope.
                    _filteredIncludeStartIndex = c_noIndex;
                    break;
            }

            // Zero indentation alone is insufficient: colon expansion still belongs to its parent.
            // The switch above uses the preceding token's scope when opening a mixin slot.
            _atTopLevel = _indentationWidth is 0 && token is LayoutToken;

            // At a stable top-level boundary, no pending block or open block/mixin spans
            // the next token position, so edits can reuse the indexed slots on either side.
            if (IsStable)
                _boundaries.Add(index + 1);
        }

        /// <summary>
        /// Copies index metadata for an unchanged prefix and rebinds its slots to the owner.
        /// </summary>
        /// <remarks>
        /// Requires a fresh indexer and a stable, exclusive end boundary in the source.
        /// </remarks>
        public void CopyPrefix(TokenizedTemplate source, int endIndex, CancellationToken cancellationToken)
        {
            _includes.Capacity = source.Includes.Count;
            _blocks.Capacity = source.Blocks.Count;
            _mixins.Capacity = source.TopLevelMixins.Count;
            _boundaries.Capacity = source.IndexBoundaries.Count;

            foreach (IncludeSlot include in source.Includes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (include.Index < endIndex)
                    _includes.Add(include with { Owner = owner });
            }

            foreach (BlockSlot block in source.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.EndIndex <= endIndex)
                    _blocks.Add(block with { Owner = owner });
            }

            foreach (MixinSlot mixin in source.TopLevelMixins)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (mixin.EndIndex <= endIndex)
                    _mixins.Add(mixin with { Owner = owner });
            }

            // The prefix supplies the scan's starting boundary exactly once.
            _boundaries.Clear();
            foreach (int boundary in source.IndexBoundaries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (boundary <= endIndex)
                    _boundaries.Add(boundary);
            }
        }

        /// <summary>
        /// Copies index metadata for an unchanged suffix, rebinding and shifting its slots into the owner.
        /// </summary>
        /// <remarks>
        /// A nonempty suffix requires stable source and target boundaries at its start.
        /// </remarks>
        public void CopySuffix(TokenizedTemplate source, int startIndex, int delta, CancellationToken cancellationToken)
        {
            foreach (IncludeSlot include in source.Includes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (include.Index >= startIndex)
                    _includes.Add
                    (
                        include with
                        {
                            Owner = owner,
                            StartIndex = include.StartIndex + delta,
                            Index = include.Index + delta
                        }
                    );
            }

            foreach (BlockSlot block in source.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.StartIndex >= startIndex)
                    _blocks.Add
                    (
                        block with
                        {
                            Owner = owner,
                            StartIndex = block.StartIndex + delta,
                            EndIndex = block.EndIndex + delta
                        }
                    );
            }

            foreach (MixinSlot mixin in source.TopLevelMixins)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (mixin.StartIndex >= startIndex)
                    _mixins.Add
                    (
                        mixin with
                        {
                            Owner = owner,
                            StartIndex = mixin.StartIndex + delta,
                            EndIndex = mixin.EndIndex + delta
                        }
                    );
            }

            foreach (int boundary in source.IndexBoundaries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (boundary > startIndex)
                    _boundaries.Add(boundary + delta);
            }
        }

        /// <summary>
        /// Gets whether indexing can resume later without retaining structural state.
        /// </summary>
        // A pending declaration must survive until its body is found or ruled out, even at top level.
        public bool IsStable => _atTopLevel && !_hasPendingBlock && _openBlocks.Count is 0 && !_inMixin;

        /// <summary>
        /// Consumes the completed indexes.
        /// </summary>
        /// <remarks>The indexer must not be reused afterward.</remarks>
        public
        (
            ImmutableArray<IncludeSlot> Includes,
            ImmutableArray<BlockSlot> Blocks,
            ImmutableArray<MixinSlot> TopLevelMixins,
            // Token offsets where a fresh indexer can resume at top level, with no
            // pending or open block/mixin. Edits use these to limit how much is rescanned.
            // Example:
            //   include header
            //   block content
            //     p Original
            //   include footer
            // Changing p Original to p Updated rescans from block content through the
            // outdent before include footer, since the enclosing block must be tracked.
            // The slots for include header and include footer are reused.
            // Offsets count tokens, not source characters or lines.
            ImmutableArray<int> Boundaries
        ) Build() =>
            (_includes.DrainToImmutable(), _blocks.DrainToImmutable(), _mixins.DrainToImmutable(), _boundaries.DrainToImmutable());
    }
}
