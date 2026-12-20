/********************************************************************************
* InheritanceComposer.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
    /// The root and layers are tokenized at zero indentation with directive placement already validated.
    /// Recoverable lexer errors do not prevent inheritance.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        private readonly Stack<TokenizedTemplate> _layers = [];

        /// <summary>
        /// Retains a descendant for composition after its parent has been resolved.
        /// </summary>
        /// <param name="template">The descendant snapshot, supplied before its parent.</param>
        public void AddLayer(TokenizedTemplate template) => _layers.Push(template);

        /// <summary>
        /// Applies ancestor layers before their descendants and reports all operations with no active target.
        /// </summary>
        /// <param name="template">The root layout snapshot.</param>
        /// <param name="layout">The effective layout on success, or <see langword="null"/> on failure.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>Whether every block operation found a target, regardless of earlier diagnostics.</returns>
        public bool TryCompose(TokenizedTemplate template, [NotNullWhen(true)] out TokenizedTemplate? layout, CancellationToken cancellationToken = default)
        {
            // Targets are collected in declaration order but must be applied in reverse order
            Stack<int> targets = [];
            bool success = true;

            foreach (TokenizedTemplate layer in _layers)
            {
                // Prepending in reverse keeps declarations in their original source order.
                for (int index = layer.TopLevelMixins.Count - 1; index >= 0; index--)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    template = layer.TopLevelMixins[index].Prepend(template, cancellationToken);
                }

                foreach (BlockSlot operation in layer.Blocks)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Only top-level blocks in a layer are operations.
                    //   block content
                    //     block sidebar
                    //       p Default
                    // Here "sidebar" is part of the replacement body. Applying it separately
                    // would also overwrite other "sidebar" blocks in the layout.
                    if (operation.IndentationWidth is not 0)
                        continue;

                    // Freeze the targets before editing so only later operations see inserted blocks.
                    BlockToken declaration = operation.Declaration;
                    targets.Clear();

                    for (int index = 0, replacedEndIndex = 0; index < template.Blocks.Count; index++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        BlockSlot block = template.Blocks[index];

                        // Replacing "content" targets only the first and last blocks in this layout.
                        //   block content
                        //     block content
                        //   block sidebar
                        //   block content
                        // The nested match starts before replacedEndIndex and disappears with the
                        // outer block's body. Append and prepend target all three "content" blocks.
                        if (block.StartIndex < replacedEndIndex || block.Declaration.Value != declaration.Value)
                            continue;

                        targets.Push(index);

                        if (declaration.Mode is BlockMode.Replace)
                            replacedEndIndex = block.EndIndex;
                    }

                    if (targets.Count is 0)
                    {
                        diagnostics.AddCompositionError
                        (
                            DiagnosticCode.UnknownBlock,
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value),
                            declaration.SourceSpan.Start,
                            declaration.SourceSpan.Document
                        );
                        success = false;
                        continue;
                    }

                    // Editing right to left preserves earlier slot indexes. Reacquire each slot
                    // from the latest snapshot so enclosing blocks retain edits to their children.
                    foreach (int index in targets)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        template = template.Blocks[index].Apply(operation, cancellationToken);
                    }
                }
            }

            layout = success ? template : null;
            return success;
        }
    }
}
