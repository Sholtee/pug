/********************************************************************************
* InheritanceComposer.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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
    /// Operations with no active target are reported to the diagnostic bag while composition continues.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        private readonly Stack<TokenizedTemplate> _layers = new();

        /// <summary>
        /// Retains a descendant for composition after its parent has been resolved.
        /// </summary>
        /// <param name="template">The descendant snapshot, supplied before its parent.</param>
        public void AddLayer(TokenizedTemplate template) => _layers.Push(template);

        /// <summary>
        /// Applies ancestors' operations before descendants' operations, retaining an immutable result.
        /// </summary>
        /// <param name="template">The root layout snapshot with the inheritance chain's imports already merged.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>The effective layout with an editable body.</returns>
        public TokenizedTemplate Compose(TokenizedTemplate template, CancellationToken cancellationToken = default)
        {
            List<int> targets = [];

            foreach (TokenizedTemplate layer in _layers)
            {
                // Prepending in reverse keeps declarations in their original source order.
                foreach (MixinSlot mixin in layer.TopLevelMixins.Reverse())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    template = mixin.Prepend(template, cancellationToken);
                }

                foreach (BlockSlot operation in layer.Blocks)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (operation.IndentationWidth is not 0)
                        continue;

                    BlockToken declaration = operation.Declaration;
                    targets.Clear();

                    for (int index = 0, replacedEndIndex = 0; index < template.Blocks.Count; index++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        BlockSlot block = template.Blocks[index];

                        if (block.StartIndex < replacedEndIndex || block.Declaration.Value != declaration.Value)
                            continue;

                        targets.Add(index);

                        // Replacing an outer target removes its nested targets.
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
                        continue;
                    }

                    // Freeze the target set before editing: inserted blocks are eligible only for later operations.
                    // Slots are ordered by declaration position. Editing bodies from last to first preserves the
                    // earlier slot indexes, including enclosing targets, whose updated bodies must be reacquired
                    // from the current snapshot. Token identity cannot identify occurrences after duplication.
                    for (int index = targets.Count - 1; index >= 0; index--)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        template = template.Blocks[targets[index]].Apply(operation, cancellationToken);
                    }
                }
            }

            return template;
        }
    }
}
