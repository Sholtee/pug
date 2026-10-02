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
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Applies the block operations from an inheritance chain to its root template.
    /// </summary>
    /// <remarks>Root and layer tokens are tokenized at zero indentation; include insertion rebases the composed result.</remarks>
    internal sealed class InheritanceComposer
    {
        #region Private
        private readonly List<IReadOnlyList<BlockOperation>> _layers = [];

        /// <summary>
        /// Collects effective tokens and restores the line boundaries consumed around block bodies.
        /// </summary>
        private sealed class TokenBuffer
        {
            private readonly List<Token> _tokens = [];

            private OutdentToken? _boundary;

            /// <summary>
            /// Appends an ordinary token, separating it from the preceding block body when needed.
            /// </summary>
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
            public void Append(BlockBody body, int indentationWidth)
            {
                int firstTokenIndex = _tokens.Count;
                body.Layout.Emit(this, indentationWidth);

                if (_tokens.Count > firstTokenIndex)
                {
                    Debug.Assert(body.Boundary is not null, "Boundary should not be null here");

                    // The outer body's closing boundary supersedes any pending boundary from its
                    // final nested block. Empty bodies leave the preceding boundary intact.
                    _boundary = body.Boundary;
                }
            }

            public IReadOnlyList<Token> Tokens => _tokens;
        }

        /// <summary>
        /// Provides the common base for ordinary content and named blocks stored in a layout.
        /// </summary>
        private abstract class LayoutPart
        {
        }

        /// <summary>
        /// Represents one contiguous token sequence that inheritance composition does not interpret.
        /// </summary>
        /// <param name="tokens">The ordinary source tokens stored in this part.</param>
        /// <param name="start">The index of the first source token in this part.</param>
        /// <param name="count">The number of source tokens in this part.</param>
        private sealed class ContentPart(IReadOnlyList<Token> tokens, int start, int count) : LayoutPart
        {
            /// <summary>
            /// Gets the number of source tokens in this part.
            /// </summary>
            public int Count { get; } = count;

            /// <summary>
            /// Gets the index of the first source token in this part.
            /// </summary>
            public int Start { get; } = start;

            /// <summary>
            /// Gets the source tokens in this part.
            /// </summary>
            public IReadOnlyList<Token> Tokens { get; } = tokens;
        }

        /// <summary>
        /// Represents one named extension point at a fixed position in a layout.
        /// </summary>
        /// <param name="declaration">The token declaring the block name and initial operation mode.</param>
        /// <param name="indentationWidth">The source indentation at which the block is mounted.</param>
        /// <param name="body">The block's initial effective body.</param>
        private sealed class BlockPart(BlockToken declaration, int indentationWidth, BlockBody body) : LayoutPart
        {
            private readonly List<BlockBody> _bodies = [body];

            /// <summary>
            /// Gets the effective bodies in source order.
            /// </summary>
            public IReadOnlyList<BlockBody> Bodies => _bodies;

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
            public void Apply(BlockMode mode, BlockBody operationBody)
            {
                if (mode is BlockMode.Replace)
                    _bodies.Clear();

                if (mode is BlockMode.Prepend)
                    _bodies.Insert(0, operationBody);
                else
                    _bodies.Add(operationBody);
            }
        }

        /// <summary>
        /// Couples one recursive block-body layout with its consumed closing boundary.
        /// </summary>
        /// <param name="Layout">The recursive body layout.</param>
        /// <param name="Boundary">The outdent consumed after the body, or <see langword="null" /> for an empty body.</param>
        private sealed record BlockBody(Layout Layout, OutdentToken? Boundary);

        /// <summary>
        /// Stores the ordered content and named blocks at one source indentation.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A layout is a recursive container, while a <see cref="LayoutPart" /> is one ordered item in that
        /// container. Template headers are extracted by <see cref="TemplateComposer" /> before parsing the body.
        /// </para>
        /// <code>
        /// Layout                                   one template body or nested block body
        /// `-- Parts : IReadOnlyList&lt;LayoutPart&gt;    top-level body, in source order
        ///     |-- ContentPart : LayoutPart         contiguous ordinary tokens
        ///     `-- BlockPart : LayoutPart           named extension point
        ///         `-- Bodies : List&lt;BlockBody&gt;     effective replace/prepend/append bodies
        ///             `-- Layout                   recursive contents of one block body
        /// </code>
        /// <para>
        /// A <see cref="BlockOperation" /> is not part of this tree. It temporarily carries a derived template's
        /// block declaration and body while <see cref="ApplyLayers" /> updates the matching <see cref="BlockPart" />.
        /// </para>
        /// </remarks>
        private sealed class Layout
        {
            #region Private
            /// <summary>
            /// Reads the body following a block declaration.
            /// </summary>
            /// <param name="tokens">The template body tokens.</param>
            /// <param name="currentIndentationWidth">The indentation at which the block declaration was read.</param>
            /// <param name="position">The token position, advanced past the body and closing outdent when present.</param>
            /// <returns>The parsed recursive body and its consumed closing boundary.</returns>
            private static BlockBody ReadBlockBody(IReadOnlyList<Token> tokens, int currentIndentationWidth, ref int position)
            {
                if (tokens[position] is not IndentToken indent)
                {
                    // No indented body:
                    //
                    // block content
                    // p sibling
                    //
                    // Return an empty body without consuming "p sibling".
                    return new BlockBody(new Layout(currentIndentationWidth), null);
                }

                position++;

                Layout layout = new(tokens, indent.Width, ref position);
                OutdentToken boundary = (OutdentToken) tokens[position];

                position++;

                // An indented body followed by a sibling:
                //
                // block content
                //   p body
                // p sibling
                //
                // Return the layout containing "p body" and the outdent boundary;
                // "p sibling" remains as the next token.
                return new BlockBody(layout, boundary);
            }

            /// <summary>
            /// Creates an empty layout based at the supplied indentation.
            /// </summary>
            /// <param name="indentationWidth">The source indentation against which the empty layout is based.</param>
            private Layout(int indentationWidth)
            {
                IndentationWidth = indentationWidth;
                Parts = [];
            }

            /// <summary>
            /// Parses a layout while advancing the supplied token memory.
            /// </summary>
            /// <param name="tokens">The template body tokens.</param>
            /// <param name="indentationWidth">The source indentation against which the layout is based.</param>
            /// <param name="position">The token position, advanced to the first token outside this layout.</param>
            private Layout(IReadOnlyList<Token> tokens, int indentationWidth, ref int position)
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
                // nested constructor stops at the outdent before "p after", leaving the
                // outer constructor to process the sibling.
                List<LayoutPart> parts = [];

                int
                    contentStart = position,
                    contentCount = 0,
                    currentIndentationWidth = indentationWidth,
                    tokenCount = tokens.Count;

                IndentationWidth = indentationWidth;

                while (position < tokenCount)
                {
                    Token token = tokens[position];

                    if (token is OutdentToken outdent && outdent.Width < IndentationWidth)
                        break;

                    position++;

                    if (token is ExtendsToken extends)
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.SourceSpan.Start, extends.SourceSpan.Document);

                    if (token is BlockToken block)
                    {
                        FlushContent();

                        BlockBody body = ReadBlockBody(tokens, currentIndentationWidth, ref position);

                        parts.Add(new BlockPart(block, currentIndentationWidth, body));

                        contentStart = position;
                        continue;
                    }

                    contentCount++;

                    if (token is IndentationToken indentation)
                        currentIndentationWidth = indentation.Width;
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
            /// <param name="tokens">The template body tokens to consume.</param>
            /// <param name="indentationWidth">The absolute indentation applied while tokenizing the source.</param>
            /// <returns>The parsed body layout.</returns>
            public static Layout Parse(IReadOnlyList<Token> tokens, int indentationWidth)
            {
                int position = 0;
                return new Layout(tokens, indentationWidth, ref position);
            }

            /// <summary>
            /// Gets the source indentation against which this layout is based.
            /// </summary>
            public int IndentationWidth { get; }

            /// <summary>
            /// Gets the ordered layout parts.
            /// </summary>
            public IReadOnlyList<LayoutPart> Parts { get; }

            /// <summary>
            /// Adds every named block in this layout and its effective descendant bodies to an index.
            /// </summary>
            /// <param name="blocks">The block-name index to populate.</param>
            /// <exception cref="SourceException">The effective layout contains duplicate block names.</exception>
            public void AddBlocksTo(IDictionary<string, BlockPart> blocks)
            {
                for (int i = 0; i < Parts.Count; i++)
                {
                    if (Parts[i] is not BlockPart block)
                        continue;

                    string name = block.Declaration.Value;

                    if (blocks.ContainsKey(name))
                        throw new SourceException
                        (
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, block.Declaration.Value),
                            block.Declaration.SourceSpan.Start,
                            block.Declaration.SourceSpan.Document
                        );

                    blocks.Add(name, block);

                    for (int j = 0; j < block.Bodies.Count; j++)
                        block.Bodies[j].Layout.AddBlocksTo(blocks);
                }
            }

            /// <summary>
            /// Applies inheritance layers from the root's direct child toward the requested template.
            /// </summary>
            /// <param name="layers">
            /// The layers ordered from the requested template toward the root. The collection is not modified.
            /// </param>
            /// <exception cref="SourceException">
            /// A layer targets an unknown block, or applying an operation creates duplicate active block names.
            /// </exception>
            public void ApplyLayers(IReadOnlyList<IReadOnlyList<BlockOperation>> layers)
            {
                Dictionary<string, BlockPart> activeBlocks = new(StringComparer.Ordinal);
                AddBlocksTo(activeBlocks);

                for (int layerIndex = layers.Count - 1; layerIndex >= 0; layerIndex--)
                {
                    IReadOnlyList<BlockOperation> operations = layers[layerIndex];

                    for (int i = 0; i < operations.Count; i++)
                    {
                        BlockToken declaration = operations[i].Declaration;

                        if (!activeBlocks.TryGetValue(declaration.Value, out BlockPart? block))
                            throw new SourceException
                            (
                                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value),
                                declaration.SourceSpan.Start,
                                declaration.SourceSpan.Document
                            );

                        block.Apply(declaration.Mode, operations[i].Body);

                        activeBlocks.Clear();
                        AddBlocksTo(activeBlocks);
                    }
                }
            }

            /// <summary>
            /// Reads the block operations declared by one extending template.
            /// </summary>
            /// <returns>The top-level block operations in source order.</returns>
            /// <exception cref="SourceException">The template declares multiple operations for one block name.</exception>
            public IReadOnlyList<BlockOperation> ReadLayer()
            {
                KeyedList<string, BlockOperation> operations = new(static operation => operation.Declaration.Value, StringComparer.Ordinal);

                for (int i = 0; i < Parts.Count; i++)
                {
                    // Layout recurses into block bodies, but not through ordinary Pug indentation. For example:
                    //
                    // extends Root.pug
                    // div
                    //   block nested
                    //     p Ignored as a layer operation
                    // block content
                    //   p Applied as a layer operation
                    //
                    // The outer Layout has width 0 and contains both BlockParts: "nested" has width 2, while
                    // "content" has width 0. Only blocks mounted at the Layout's base indentation are top-level
                    // operations belonging to the current inheritance layer.
                    if (Parts[i] is not BlockPart block || block.IndentationWidth != IndentationWidth)
                        continue;

                    if (operations.Contains(block.Declaration.Value))
                        throw new SourceException
                        (
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateOperation, block.Declaration.Value),
                            block.Declaration.SourceSpan.Start,
                            block.Declaration.SourceSpan.Document
                        );

                    operations.Add
                    (
                        new BlockOperation(block.Declaration, block.Bodies[0])
                    );
                }

                return operations;
            }

            /// <summary>
            /// Appends this layout rebased to the supplied indentation, omitting block declarations.
            /// </summary>
            /// <param name="output">The shared buffer receiving the effective content tokens.</param>
            /// <param name="indentationWidth">The absolute indentation at which to mount the layout.</param>
            public void Emit(TokenBuffer output, int indentationWidth)
            {
                int indentationDelta = indentationWidth - IndentationWidth;

                for (int partIndex = 0; partIndex < Parts.Count; partIndex++)
                    switch (Parts[partIndex])
                    {
                        case ContentPart content:
                            int contentEnd = content.Start + content.Count;

                            for (int tokenIndex = content.Start; tokenIndex < contentEnd; tokenIndex++)
                                output.Append
                                (
                                    content.Tokens[tokenIndex].Rebase(indentationDelta)
                                );

                            break;

                        case BlockPart block:
                            int blockIndentationWidth = block.IndentationWidth + indentationDelta;

                            for (int bodyIndex = 0; bodyIndex < block.Bodies.Count; bodyIndex++)
                                output.Append
                                (
                                    block.Bodies[bodyIndex],
                                    blockIndentationWidth
                                );

                            break;

                        default:
                            Debug.Fail("Unknown part");
                            break;
                    }
            }
        }

        /// <summary>
        /// Associates a block declaration with the body supplied by an extending template.
        /// </summary>
        /// <param name="Declaration">The block operation token.</param>
        /// <param name="Body">The operation body.</param>
        private sealed record BlockOperation(BlockToken Declaration, BlockBody Body);
        #endregion

        /// <summary>
        /// Adds the block operations declared by one extending template.
        /// </summary>
        /// <param name="tokens">The extending template's body tokens, tokenized at zero indentation.</param>
        public void AddLayer(IReadOnlyList<Token> tokens) => _layers.Add
        (
            Layout.Parse(tokens, 0).ReadLayer()
        );

        /// <summary>
        /// Applies the collected layers to a root template and returns its effective token stream.
        /// </summary>
        /// <param name="tokens">The root template's body tokens, tokenized at zero indentation.</param>
        /// <returns>The effective root layout.</returns>
        public IReadOnlyList<Token> Compose(IReadOnlyList<Token> tokens)
        {
            Layout root = Layout.Parse(tokens, 0);
            root.ApplyLayers(_layers);

            TokenBuffer output = new();
            root.Emit(output, 0);
            return output.Tokens;
        }
    }
}
