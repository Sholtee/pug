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
    /// Applies the block operations from an inheritance chain to its root template.
    /// </summary>
    /// <param name="diagnostics">The shared pipeline bag receiving composition errors.</param>
    /// <remarks>
    /// Root and layer tokens are tokenized at zero indentation, with directive placement already validated.
    /// Include insertion rebases the composed result.
    /// Invalid declarations and operations are reported to the diagnostic bag while composition continues.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        private readonly Stack<IReadOnlyList<TokenizedTemplate.BlockSlot>> _layers = new();

        /// <summary>
        /// Collects a descendant's top-level operations in source order.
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

            _layers.Push(operations);
        }

        /// <summary>
        /// Applies ancestors' operations before descendants' operations, retaining an immutable result.
        /// </summary>
        /// <param name="template">The root layout snapshot.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>The effective layout with its body already normalized.</returns>
        public TokenizedTemplate Compose(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            Dictionary<string, TokenizedTemplate.BlockSlot> activeBlocks = new(template.Blocks.Count, StringComparer.Ordinal);
            HashSet<BlockToken> reportedDuplicates = [];

            IndexBlocks();

            foreach (TokenizedTemplate.BlockSlot operation in _layers.SelectMany(static layer => layer))
            {
                cancellationToken.ThrowIfCancellationRequested();

                BlockToken declaration = operation.Declaration;

                if (!activeBlocks.TryGetValue(declaration.Value, out TokenizedTemplate.BlockSlot block))
                {
                    if (!template.HasOpaqueContent)
                        diagnostics.AddCompositionError
                        (
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value),
                            declaration.SourceSpan.Start,
                            declaration.SourceSpan.Document
                        );
                    continue;
                }

                template = block.Apply(operation, cancellationToken);

                // Each edit can introduce or remove nested targets and opaque recovery content.
                IndexBlocks();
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
