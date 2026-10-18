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
    /// Derives composition slots from the current token body.
    /// </summary>
    /// <remarks>
    /// Construction-local mutable state shared by source tokenization and edited snapshots.
    /// Slots reference the snapshot under construction, which is published only after completion.
    /// Reference identity keeps the mutable builders and scanner state together instead of allowing
    /// value copies with shared builders and independent scanner state.
    /// </remarks>
    internal sealed class BodyIndexer
    {
        #region Private
        private readonly TokenizedTemplate _owner;

        private readonly ImmutableArray<IncludeSlot>.Builder _includes = ImmutableArray.CreateBuilder<IncludeSlot>();

        private readonly ImmutableArray<BlockSlot>.Builder _blocks = ImmutableArray.CreateBuilder<BlockSlot>(0);

        private readonly ImmutableArray<MixinSlot>.Builder _mixins = ImmutableArray.CreateBuilder<MixinSlot>(0);

        private readonly ImmutableArray<int>.Builder _boundaries = ImmutableArray.CreateBuilder<int>();

        private readonly Stack<int> _openBlocks = [];

        private int
            _indentationWidth,
            _openMixin = -1;

        private bool _atTopLevel = true;
        #endregion

        public BodyIndexer(TokenizedTemplate owner)
        {
            _owner = owner;
            _boundaries.Add(0);
        }

        /// <summary>
        /// Restores the initial layout state when source headers discard leading trivia.
        /// </summary>
        /// <remarks>
        /// Only newlines and silent comments can have been indexed before this reset.
        /// Token positions are supplied by the caller, and no slots have been opened.
        /// </remarks>
        public void ResetPreamble()
        {
            _atTopLevel = true;
            _boundaries.Clear();
            _boundaries.Add(0);
        }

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
                        new IncludeSlot(_owner, token, index, _indentationWidth)
                    );
                    break;

                case BlockToken block:
                    _blocks.Add
                    (
                        new BlockSlot(_owner, block, index, index + 1, _indentationWidth, _indentationWidth)
                    );
                    break;

                case MixinToken mixin when _atTopLevel:
                    _openMixin = _mixins.Count;
                    _mixins.Add
                    (
                        new MixinSlot(_owner, mixin, index, index + 1)
                    );
                    break;

                case IndentationToken indentation:
                    _indentationWidth = indentation.Width;
                    break;
            }

            // Zero indentation alone is insufficient: colon expansion still belongs to its parent.
            // The switch above uses the preceding token's scope when opening a mixin slot.
            _atTopLevel = _indentationWidth is 0 && token is LayoutToken;

            // Only top-level declarations need slots. The boundary before the next declaration
            // closes the current range; nested declarations remain within its tokens.
            // EOF also closes malformed declarations without bodies.
            if (_openMixin >= 0 && (token is EosToken || _atTopLevel))
            {
                _mixins[_openMixin] = _mixins[_openMixin] with
                {
                    EndIndex = token is EosToken ? index : index + 1
                };
                _openMixin = -1;
            }

            if (IsStable)
                _boundaries.Add(index + 1);
        }

        /// <summary>
        /// Copies the unchanged prefix into a fresh indexer without changing its scanner state.
        /// </summary>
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
                    _includes.Add(include with { Owner = _owner });
            }

            foreach (BlockSlot block in source.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.EndIndex <= endIndex)
                    _blocks.Add(block with { Owner = _owner });
            }

            foreach (MixinSlot mixin in source.TopLevelMixins)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (mixin.EndIndex <= endIndex)
                    _mixins.Add(mixin with { Owner = _owner });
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
        /// Copies the unchanged suffix after scanning, shifting ranges into the new snapshot.
        /// </summary>
        public void CopySuffix(TokenizedTemplate source, int startIndex, int delta, CancellationToken cancellationToken)
        {
            foreach (IncludeSlot include in source.Includes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (include.Index >= startIndex)
                    _includes.Add(include with { Owner = _owner, Index = include.Index + delta });
            }

            foreach (BlockSlot block in source.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.StartIndex >= startIndex)
                    _blocks.Add
                    (
                        block with
                        {
                            Owner = _owner,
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
                            Owner = _owner,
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
        public bool IsStable => _atTopLevel && _openBlocks.Count is 0 && _openMixin < 0;

        /// <summary>
        /// Consumes the completed index builders for publication with their owning snapshot.
        /// </summary>
        /// <remarks>Construction calls this once, allowing full slot buffers to be transferred without copying.</remarks>
        public
        (
            ImmutableArray<IncludeSlot> Includes,
            ImmutableArray<BlockSlot> Blocks,
            ImmutableArray<MixinSlot> TopLevelMixins,
            ImmutableArray<int> Boundaries
        ) Build() =>
            (_includes.DrainToImmutable(), _blocks.DrainToImmutable(), _mixins.DrainToImmutable(), _boundaries.DrainToImmutable());
    }
}
