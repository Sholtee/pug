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
    /// <param name="maxExpansionTokens">The cumulative token budget for block operations across all layers.</param>
    /// <remarks>
    /// The root and layers are tokenized at zero indentation with directive placement already validated.
    /// Recoverable lexer errors do not prevent inheritance.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics, int maxExpansionTokens = CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens)
    {
        private readonly Stack<TokenizedTemplate> _layers = [];

        /// <summary>
        /// Retains a descendant for composition after its parent has been resolved.
        /// </summary>
        /// <param name="template">The descendant snapshot, supplied before its parent.</param>
        public void AddLayer(TokenizedTemplate template) => _layers.Push(template);

        /// <summary>
        /// Applies ancestor layers before their descendants, stopping if a block operation exceeds the expansion limit.
        /// </summary>
        /// <param name="template">The root layout snapshot.</param>
        /// <param name="layout">The effective layout on success, or <see langword="null"/> on failure.</param>
        /// <param name="cancellationToken">Cancellation for slot edits.</param>
        /// <returns>Whether all block operations found targets and fit the budget, regardless of earlier diagnostics.</returns>
        public bool TryCompose(TokenizedTemplate template, [NotNullWhen(true)] out TokenizedTemplate? layout, CancellationToken cancellationToken = default)
        {
            // Targets are collected in declaration order but must be applied in reverse order
            Stack<int> targets = [];
            long remainingTokens = maxExpansionTokens;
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

                    // Suppose the layout has one "block content" and the child repeats this directive.
                    //
                    //   append content
                    //     section
                    //       append content
                    //
                    // EndIndex is exclusive. Subtract one for the outer declaration because each
                    // target keeps its own. That leaves six tokens per copy (indent, section,
                    // indent, nested append, outdent, outdent).
                    //
                    // Each copy adds another "content" target for the next directive. The first
                    // three directives match 1, 2 and 4 blocks, costing 6, 12 and 24 tokens.
                    // With a budget of 30, only 12 remain after the first two. Reject the third
                    // before editing any of its four targets.
                    //
                    // Replacement copies the entire range after the declaration. Append and prepend
                    // can reuse the target's indents and add up to two separating newlines instead,
                    // so counting both indentation tokens gives a safe upper bound without inspecting
                    // each target. An empty body costs zero.
                    //
                    // Widen before multiplying to avoid overflow. A later replacement cannot undo
                    // the work of copying earlier bodies, so it never refunds their cost.
                    long cost = (long) targets.Count * (operation.EndIndex - operation.StartIndex - 1);
                    if (cost > remainingTokens)
                    {
                        diagnostics.AddCompositionError
                        (
                            DiagnosticCode.InheritanceExpansionLimitExceeded,
                            string.Format(Resources.Culture, Resources.InheritanceComposer_ExpansionLimitExceeded, declaration.Value, maxExpansionTokens),
                            declaration.SourceSpan.Start,
                            declaration.SourceSpan.Document
                        );
                        layout = null;
                        return false;
                    }

                    remainingTokens -= cost;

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
