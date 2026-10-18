/********************************************************************************
* InheritanceComposer.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Preserves top-level mixins and applies block operations from an inheritance chain to its root template.
    /// </summary>
    /// <param name="diagnostics">The shared pipeline bag receiving composition errors.</param>
    /// <remarks>
    /// Root and layer snapshots must be valid and tokenized at zero indentation, with directive placement already validated.
    /// Include insertion rebases the composed result.
    /// TemplateComposer accumulates chain imports during parent resolution, including on failure.
    /// Invalid declarations and operations are reported to the diagnostic bag while composition continues.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        private readonly Stack<TokenizedTemplate> _layers = new();

        /// <summary>
        /// Retains a descendant and reports duplicate operations before parent resolution can fail.
        /// </summary>
        /// <param name="template">The descendant snapshot, supplied before its parent.</param>
        /// <param name="cancellationToken">Cancellation for operation validation.</param>
        public void AddLayer(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            HashSet<string> operations = new(StringComparer.Ordinal);

            foreach (BlockSlot block in template.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.IndentationWidth is 0 && !operations.Add(block.Declaration.Value))
                    diagnostics.AddCompositionError
                    (
                        string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateOperation, block.Declaration.Value),
                        block.Declaration.SourceSpan.Start,
                        block.Declaration.SourceSpan.Document
                    );
            }

            _layers.Push(template);
        }

        /// <summary>
        /// Applies ancestors' operations before descendants' operations, retaining an immutable result.
        /// </summary>
        /// <param name="template">The root layout snapshot with the inheritance chain's imports already merged.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>The effective layout with an editable body.</returns>
        public TokenizedTemplate Compose(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            Dictionary<string, BlockSlot> activeBlocks = new(template.Blocks.Count, StringComparer.Ordinal);
            HashSet<BlockToken> reportedDuplicates = [];
            HashSet<string> operations = new(StringComparer.Ordinal);

            IndexBlocks();

            foreach (TokenizedTemplate layer in _layers)
            {
                // Prepending in reverse keeps declarations in their original source order.
                foreach (MixinSlot mixin in layer.TopLevelMixins.Reverse())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    template = mixin.Prepend(template, cancellationToken);
                }

                if (layer.TopLevelMixins.Count > 0)
                    IndexBlocks();

                // Rescan the indexed slots instead of retaining a second collection per layer.
                // Duplicate operations were already reported by AddLayer.
                operations.Clear();
                foreach (BlockSlot operation in layer.Blocks)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (operation.IndentationWidth is not 0 || !operations.Add(operation.Declaration.Value))
                        continue;

                    BlockToken declaration = operation.Declaration;

                    if (!activeBlocks.TryGetValue(declaration.Value, out BlockSlot block))
                    {
                        diagnostics.AddCompositionError
                        (
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value),
                            declaration.SourceSpan.Start,
                            declaration.SourceSpan.Document
                        );
                        continue;
                    }

                    template = block.Apply(operation, cancellationToken);

                    // Each edit can introduce or remove nested targets.
                    IndexBlocks();
                }
            }

            return template;

            void IndexBlocks()
            {
                activeBlocks.Clear();

                foreach (BlockSlot block in template.Blocks)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string name = block.Declaration.Value;

                    if (activeBlocks.ContainsKey(name))
                    {
                        if (reportedDuplicates.Add(block.Declaration))
                            diagnostics.AddCompositionError
                            (
                                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, name),
                                block.Declaration.SourceSpan.Start,
                                block.Declaration.SourceSpan.Document
                            );
                    }
                    else
                        activeBlocks.Add(name, block);
                }
            }
        }
    }
}
