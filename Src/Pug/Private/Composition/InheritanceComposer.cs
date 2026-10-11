/********************************************************************************
* InheritanceComposer.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Applies the block operations from an inheritance chain to its root template.
    /// </summary>
    /// <param name="diagnostics">The shared pipeline bag receiving composition errors.</param>
    /// <remarks>
    /// Root and layer tokens are tokenized at zero indentation; include insertion rebases the composed result.
    /// Invalid declarations and operations are reported to the diagnostic bag while composition continues.
    /// </remarks>
    internal sealed class InheritanceComposer(DiagnosticBag diagnostics)
    {
        #region Private
        private readonly List<IReadOnlyList<BlockOperation>> _layers = [];

        /// <summary>
        /// Collects effective tokens and restores the line boundaries consumed around block bodies.
        /// </summary>
        private sealed class TokenBuffer
        {
            [DebuggerBrowsable(DebuggerBrowsableState.Never)]
            private readonly List<Token> _tokens = [];

            private OutdentToken? _boundary;

            /// <summary>
            /// Appends an ordinary token, separating it from the preceding block body when needed.
            /// </summary>
            /// <param name="token">The token to append at its effective indentation.</param>
            public void Append(Token token)
            {
                if (_boundary is not null && token is not (LayoutToken or EosToken) && _tokens[^1] is not LayoutToken)
                    _tokens.Add
                    (
                        new NewlineToken
                        {
                            SourceSpan = _boundary.SourceSpan
                        }
                    );

                _boundary = null;
                _tokens.Add(token);
            }

            /// <summary>
            /// Appends a rebased block body and retains its closing boundary if it emitted any tokens.
            /// </summary>
            /// <param name="body">The effective block body to emit.</param>
            /// <param name="indentationWidth">The absolute indentation at which to mount the body.</param>
            public void Append(Layout body, int indentationWidth)
            {
                int firstTokenIndex = _tokens.Count;
                body.Emit(this, indentationWidth);

                if (_tokens.Count > firstTokenIndex)
                {
                    Debug.Assert(body.Boundary is not null, "Boundary should not be null here");

                    // The outer body's closing boundary overwrites any pending boundary from its
                    // final nested block. Empty bodies leave the preceding boundary intact.
                    _boundary = body.Boundary;
                }
            }

            /// <summary>
            /// Gets the collected effective tokens.
            /// </summary>
            public IReadOnlyList<Token> Tokens => _tokens;
        }

        /// <summary>
        /// Provides the common base for ordinary content and named blocks stored in a layout.
        /// </summary>
        private abstract class LayoutPart
        {
            /// <summary>
            /// Appends this part rebased by the supplied indentation delta.
            /// </summary>
            /// <param name="output">The shared buffer receiving the effective content tokens.</param>
            /// <param name="indentationDelta">The indentation adjustment applied to this part.</param>
            public abstract void Emit(TokenBuffer output, int indentationDelta);
        }

        /// <summary>
        /// Represents one contiguous token sequence that inheritance composition does not interpret.
        /// </summary>
        /// <param name="tokens">The ordinary source tokens stored in this part.</param>
        /// <param name="start">The index of the first source token in this part.</param>
        /// <param name="count">The number of source tokens in this part.</param>
        private sealed class ContentPart(IReadOnlyList<Token> tokens, int start, int count) : LayoutPart
        {
            /// <inheritdoc />
            public override void Emit(TokenBuffer output, int indentationDelta)
            {
                int end = start + count;

                for (int i = start; i < end; i++)
                    output.Append(tokens[i].Rebase(indentationDelta));
            }
        }

        /// <summary>
        /// Represents one named extension point at a fixed position in a layout.
        /// </summary>
        /// <param name="declaration">The token declaring the block name and initial operation mode.</param>
        /// <param name="indentationWidth">The source indentation at which the block is mounted.</param>
        /// <param name="body">The block's initial effective body.</param>
        private sealed class BlockPart(BlockToken declaration, int indentationWidth, Layout body) : LayoutPart
        {
            [DebuggerBrowsable(DebuggerBrowsableState.Never)]
            private readonly List<Layout> _bodies = [body];

            /// <summary>
            /// Gets the effective bodies in emission order after replacement, prepending, and appending.
            /// </summary>
            public IReadOnlyList<Layout> Bodies => _bodies;

            /// <summary>
            /// Gets the token declaring the block.
            /// </summary>
            public BlockToken Declaration { get; } = declaration;

            /// <summary>
            /// Gets the source indentation at which the block body is mounted.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Applies one inheritance operation to the effective bodies.
            /// </summary>
            /// <param name="mode">The operation to apply.</param>
            /// <param name="operationBody">The body supplied by the operation.</param>
            public void Apply(BlockMode mode, Layout operationBody)
            {
                if (mode is BlockMode.Replace)
                    _bodies.Clear();

                if (mode is BlockMode.Prepend)
                    _bodies.Insert(0, operationBody);
                else
                    _bodies.Add(operationBody);
            }

            /// <inheritdoc />
            public override void Emit(TokenBuffer output, int indentationDelta)
            {
                int indentationWidth = IndentationWidth + indentationDelta;

                for (int i = 0; i < _bodies.Count; i++)
                    output.Append(_bodies[i], indentationWidth);
            }
        }

        /// <summary>
        /// Stores ordered content and named blocks relative to a base source indentation.
        /// Retains the closing outdent consumed when parsing an indented block body.
        /// </summary>
        /// <param name="indentationWidth">The base source indentation, also used when creating an empty layout.</param>
        /// <remarks>
        /// <para>
        /// A layout is a recursive container, while a <see cref="LayoutPart" /> is one ordered item in that
        /// container. Template headers are extracted by <see cref="TokenizedTemplate" /> before parsing the body.
        /// </para>
        /// <code>
        /// Layout                                        one template body or nested block body
        /// `-- Parts : IReadOnlyList&lt;LayoutPart&gt;   ordered body parts
        ///     |-- ContentPart : LayoutPart              contiguous ordinary tokens
        ///     `-- BlockPart : LayoutPart                named extension point
        ///         `-- Bodies : IReadOnlyList&lt;Layout&gt;   effective bodies in emission order
        ///             `-- Layout                        recursive contents of one block body
        /// </code>
        /// <para>
        /// A <see cref="BlockOperation" /> is not part of this tree. It temporarily carries a derived template's
        /// block declaration and body while <see cref="InheritanceComposer.ApplyLayers" /> updates the matching <see cref="BlockPart" />.
        /// </para>
        /// </remarks>
        private sealed class Layout(int indentationWidth)
        {
            #region Private
            /// <summary>
            /// Reads the body following a block declaration.
            /// </summary>
            /// <param name="tokens">The template body tokens.</param>
            /// <param name="currentIndentationWidth">The indentation at which the block declaration was read.</param>
            /// <param name="diagnostics">The shared pipeline diagnostic bag.</param>
            /// <param name="position">The token position, advanced past the body and closing outdent when present.</param>
            /// <returns>The parsed recursive body with its closing boundary, or an empty layout when no indent follows.</returns>
            private static Layout ReadBlockBody(IReadOnlyList<Token> tokens, int currentIndentationWidth, DiagnosticBag diagnostics, ref int position)
            {
                if (tokens[position] is not IndentToken indent)
                {
                    // No indented body:
                    //
                    // block content
                    // p sibling
                    //
                    // Return an empty body without consuming "p sibling".
                    return new Layout(currentIndentationWidth);
                }

                position++;

                // An indented body followed by a sibling:
                //
                // block content
                //   p body
                // p sibling
                //
                // Return the layout containing "p body" and its consumed outdent boundary;
                // "p sibling" remains as the next token.
                return new Layout(tokens, indent.Width, diagnostics, ref position);
            }

            /// <summary>
            /// Parses a layout while advancing the supplied token position.
            /// </summary>
            /// <param name="tokens">The template body tokens.</param>
            /// <param name="indentationWidth">The source indentation against which the layout is based.</param>
            /// <param name="diagnostics">The shared pipeline diagnostic bag.</param>
            /// <param name="position">The token position, advanced past the closing outdent or to the end of the token list.</param>
            private Layout(IReadOnlyList<Token> tokens, int indentationWidth, DiagnosticBag diagnostics, ref int position) : this(indentationWidth)
            {
                // For this Pug:
                //
                // p before
                // block content
                //   p default
                // p after
                //
                // the outer layout receives these parts in source order:
                //
                // 1. A ContentPart containing "p before".
                // 2. A BlockPart for "content".
                // 3. A ContentPart containing "p after".
                //
                // The BlockPart body is a nested Layout containing "p default". That
                // nested constructor consumes the outdent before "p after", leaving the
                // outer constructor to process the sibling.
                List<LayoutPart> parts = [];

                int
                    contentStart = position,
                    contentCount = 0,
                    currentIndentationWidth = indentationWidth;

                while (position < tokens.Count)
                {
                    Token token = tokens[position];

                    if (token is OutdentToken outdent && outdent.Width < indentationWidth)
                    {
                        Boundary = outdent;
                        position++;
                        break;
                    }

                    position++;

                    switch (token)
                    {
                        case ExtendsToken extends:
                        {
                            FlushContent();

                            diagnostics.AddCompositionError
                            (
                                Resources.TemplateTokenReader_InvalidExtends,
                                extends.SourceSpan.Start,
                                extends.SourceSpan.Document
                            );

                            contentStart = position;
                            continue;
                        }

                        case BlockToken block:
                        {
                            FlushContent();

                            Layout body = ReadBlockBody(tokens, currentIndentationWidth, diagnostics, ref position);

                            parts.Add
                            (
                                new BlockPart(block, currentIndentationWidth, body)
                            );

                            contentStart = position;
                            continue;
                        }

                        case ErrorToken:
                        {
                            HasOpaqueContent = true;
                            break;
                        }

                        case IndentationToken indentation:
                        {
                            currentIndentationWidth = indentation.Width;
                            break;
                        }
                    }

                    contentCount++;
                }

                FlushContent();

                Parts = parts;

                void FlushContent()
                {
                    if (contentCount is 0)
                        return;

                    parts.Add(new ContentPart(tokens, contentStart, contentCount));
                    contentCount = 0;
                }
            }
            #endregion

            /// <summary>
            /// Parses one tokenized template body.
            /// </summary>
            /// <param name="tokens">The template body tokens to consume, tokenized at zero indentation.</param>
            /// <param name="diagnostics">The shared pipeline diagnostic bag.</param>
            /// <returns>The parsed body layout.</returns>
            /// <remarks>Body-level extends directives are reported and omitted; error tokens remain as opaque content.</remarks>
            public static Layout Parse(IReadOnlyList<Token> tokens, DiagnosticBag diagnostics)
            {
                int position = 0;
                return new Layout(tokens, 0, diagnostics, ref position);
            }

            /// <summary>
            /// Gets the closing outdent consumed while parsing the body, or <see langword="null" /> if none was consumed.
            /// </summary>
            public OutdentToken? Boundary { get; }

            /// <summary>
            /// Gets the source indentation against which this layout is based.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Gets whether this layout's ordinary content contains error tokens that could hide block declarations.
            /// </summary>
            /// <remarks>Nested block bodies track their own opaque content.</remarks>
            public bool HasOpaqueContent { get; }

            /// <summary>
            /// Gets the ordered layout parts.
            /// </summary>
            public IReadOnlyList<LayoutPart> Parts { get; } = [];

            /// <summary>
            /// Appends this layout rebased to the supplied indentation, omitting block declarations.
            /// </summary>
            /// <param name="output">The shared buffer receiving the effective content tokens.</param>
            /// <param name="indentationWidth">The absolute indentation at which to mount the layout.</param>
            public void Emit(TokenBuffer output, int indentationWidth)
            {
                int indentationDelta = indentationWidth - IndentationWidth;

                for (int i = 0; i < Parts.Count; i++)
                    Parts[i].Emit(output, indentationDelta);
            }
        }

        /// <summary>
        /// Associates a block declaration with the body supplied by an extending template.
        /// </summary>
        /// <param name="Declaration">The block operation token.</param>
        /// <param name="Body">The operation body.</param>
        private sealed record BlockOperation(BlockToken Declaration, Layout Body);

        /// <summary>
        /// Applies inheritance layers from the root's direct child toward the requested template.
        /// </summary>
        /// <param name="root">The root layout to update.</param>
        /// <remarks>
        /// Missing targets are skipped and reported only when no effective layout contains opaque error content.
        /// Duplicate active block names are reported once per duplicate declaration; the first indexed block is retained.
        /// </remarks>
        private void ApplyLayers(Layout root)
        {
            Dictionary<string, BlockPart> activeBlocks = new(StringComparer.Ordinal);
            HashSet<BlockToken> reportedDuplicates = [];
            bool isComplete = IndexBlocks(root);

            for (int layerIndex = _layers.Count - 1; layerIndex >= 0; layerIndex--)
            {
                IReadOnlyList<BlockOperation> operations = _layers[layerIndex];

                for (int i = 0; i < operations.Count; i++)
                {
                    BlockToken declaration = operations[i].Declaration;

                    if (!activeBlocks.TryGetValue(declaration.Value, out BlockPart? block))
                    {
                        if (isComplete)
                            diagnostics.AddCompositionError
                            (
                                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value),
                                declaration.SourceSpan.Start,
                                declaration.SourceSpan.Document
                            );

                        continue;
                    }

                    block.Apply(declaration.Mode, operations[i].Body);

                    // Rebuild from effective bodies because an operation can add or remove nested blocks
                    // and replace opaque content that previously prevented unknown-target diagnostics.
                    activeBlocks.Clear();
                    isComplete = IndexBlocks(root);
                }
            }

            bool IndexBlocks(Layout layout)
            {
                bool isComplete = !layout.HasOpaqueContent;

                for (int i = 0; i < layout.Parts.Count; i++)
                {
                    if (layout.Parts[i] is not BlockPart block)
                        continue;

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

                    for (int j = 0; j < block.Bodies.Count; j++)
                        isComplete &= IndexBlocks(block.Bodies[j]);
                }

                return isComplete;
            }
        }
        #endregion

        /// <summary>
        /// Adds the top-level block operations declared by one extending template in source order.
        /// </summary>
        /// <param name="tokens">The extending template's body tokens, tokenized at zero indentation.</param>
        /// <remarks>
        /// Add layers from the requested template toward the root; composition applies them in reverse order.
        /// Repeated block names within a layer are reported and the first operation is retained.
        /// Ordinary content and blocks inside ordinary indentation do not become layer operations.
        /// </remarks>
        public void AddLayer(IReadOnlyList<Token> tokens)
        {
            Layout layer = Layout.Parse(tokens, diagnostics);
            KeyedList<string, BlockOperation> operations = new(static operation => operation.Declaration.Value, StringComparer.Ordinal);

            for (int i = 0; i < layer.Parts.Count; i++)
            {
                // Layout recurses into block bodies, but not through ordinary Pug indentation.
                // Only blocks mounted at the layer's base indentation are layer operations.
                if (layer.Parts[i] is not BlockPart block || block.IndentationWidth != layer.IndentationWidth)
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

                operations.Add
                (
                    new BlockOperation(block.Declaration, block.Bodies[0])
                );
            }

            _layers.Add(operations);
        }

        /// <summary>
        /// Applies the collected layers to a root template and returns its effective token stream.
        /// </summary>
        /// <param name="tokens">The root template's body tokens, tokenized at zero indentation.</param>
        /// <returns>The effective root token stream with block declarations omitted and source locations preserved.</returns>
        /// <remarks>Composition errors are appended to the diagnostic bag; recovered tokens are still returned.</remarks>
        public IReadOnlyList<Token> Compose(IReadOnlyList<Token> tokens)
        {
            Layout root = Layout.Parse(tokens, diagnostics);
            ApplyLayers(root);

            TokenBuffer output = new();
            root.Emit(output, 0);
            return output.Tokens;
        }
    }
}
