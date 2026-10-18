/********************************************************************************
* InheritanceComposer.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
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
    /// Invalid declarations and operations are reported to the diagnostic bag while composition continues.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        private readonly Stack<(TokenizedTemplate Template, IReadOnlyList<TokenizedTemplate.BlockSlot> Operations)> _layers = new();

        /// <summary>
        /// Retains a descendant's imports and mixin slots and collects its top-level block operations in source order.
        /// </summary>
        /// <param name="template">The descendant snapshot, supplied before its parent.</param>
        /// <param name="cancellationToken">Cancellation for operation collection.</param>
        public void AddLayer(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            KeyedList<string, TokenizedTemplate.BlockSlot> operations = new(static slot => slot.Declaration.Value, StringComparer.Ordinal);

            foreach (TokenizedTemplate.BlockSlot block in template.Blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (block.IndentationWidth is not 0)
                    continue;

                if (operations.Contains(block.Declaration.Value))
                {
                    diagnostics.AddCompositionError
                    (
                        string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateOperation, block.Declaration.Value),
                        block.Declaration.SourceSpan.Start,
                        block.Declaration.SourceSpan.Document
                    );
                    continue;
                }

                operations.Add(block);
            }

            _layers.Push((template, operations));
        }

        /// <summary>
        /// Applies ancestors' operations before descendants' operations, retaining an immutable result.
        /// </summary>
        /// <param name="template">The root layout snapshot.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>The effective layout with merged imports and an editable body.</returns>
        public TokenizedTemplate Compose(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            Dictionary<string, TokenizedTemplate.BlockSlot> activeBlocks = new(template.Blocks.Count, StringComparer.Ordinal);
            HashSet<BlockToken> reportedDuplicates = [];

            IndexBlocks();

            foreach ((TokenizedTemplate layer, IReadOnlyList<TokenizedTemplate.BlockSlot> operations) in _layers)
            {
                TokenizedTemplate previous = template;
                template = layer.Inherit(template, cancellationToken);
                IReadOnlyList<TokenizedTemplate.MixinSlot> mixins = layer.TopLevelMixins;
                // Prepending in reverse keeps declarations in their original source order.
                for (int index = mixins.Count - 1; index >= 0; index--)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    template = mixins[index].Prepend(template, cancellationToken);
                }

                if (!ReferenceEquals(previous, template))
                    IndexBlocks();

                foreach (TokenizedTemplate.BlockSlot operation in operations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    BlockToken declaration = operation.Declaration;

                    if (!activeBlocks.TryGetValue(declaration.Value, out TokenizedTemplate.BlockSlot block))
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

                foreach (TokenizedTemplate.BlockSlot block in template.Blocks)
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
