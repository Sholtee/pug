/********************************************************************************
* TemplateTokenReader.Extends.cs                                                *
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

    internal sealed partial class TemplateTokenReader
    {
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
        private sealed class ContentPart(IReadOnlyList<Token> tokens) : LayoutPart
        {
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
                switch (mode)
                {
                    case BlockMode.Replace:
                        _bodies.Clear();
                        _bodies.Add(operationBody);
                        break;

                    case BlockMode.Prepend:
                        _bodies.Insert(0, operationBody);
                        break;

                    case BlockMode.Append:
                        _bodies.Add(operationBody);
                        break;
                }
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
        /// container. A complete tokenized template adds its extracted header through <see cref="TemplateContent" />.
        /// </para>
        /// <code>
        /// TemplateContent : Layout                 one whole tokenized .pug file
        /// |-- Extends                              extracted header directive, if any
        /// |-- Usings                               extracted header directives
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
        private class Layout
        {
            #region Private
            /// <summary>
            /// Reads the body following a block declaration.
            /// </summary>
            /// <param name="currentIndentationWidth">The indentation at which the block declaration was read.</param>
            /// <param name="tokens">The remaining tokens, advanced past the body and closing outdent when present.</param>
            /// <returns>The parsed recursive body and its consumed closing boundary.</returns>
            private static BlockBody ReadBlockBody(int currentIndentationWidth, ref ReadOnlyMemory<Token> tokens)
            {
                if (tokens.IsEmpty || tokens.Span[0] is not IndentToken indent || indent.Width <= currentIndentationWidth)
                {
                    // No indented body:
                    //
                    // block content
                    // p sibling
                    //
                    // Return an empty body without consuming "p sibling".
                    return new BlockBody(new Layout(currentIndentationWidth), null);
                }

                tokens = tokens[1..];

                Layout layout = new(ref tokens, indent.Width);
                OutdentToken boundary = (OutdentToken) tokens.Span[0];

                tokens = tokens[1..];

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
            /// <param name="tokens">The remaining tokens, advanced to the first token outside this layout.</param>
            /// <param name="indentationWidth">The source indentation against which the layout is based.</param>
            private Layout(ref ReadOnlyMemory<Token> tokens, int indentationWidth)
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

                ReadOnlyMemory<Token> contentStart = tokens;

                int
                    contentCount = 0,
                    currentIndentationWidth = indentationWidth;

                IndentationWidth = indentationWidth;

                while (!tokens.IsEmpty)
                {
                    Token token = tokens.Span[0];

                    if (token is OutdentToken outdent && outdent.Width < IndentationWidth)
                        break;

                    tokens = tokens[1..];

                    if (token is ExtendsToken extends)
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.Start, extends.Document);

                    if (token is BlockToken block)
                    {
                        FlushContent();

                        BlockBody body = ReadBlockBody(currentIndentationWidth, ref tokens);

                        parts.Add(new BlockPart(block, currentIndentationWidth, body));

                        if (body.Boundary is { } boundary)
                            currentIndentationWidth = boundary.Width;

                        contentStart = tokens;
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

                    parts.Add(new ContentPart(contentStart[..contentCount].ToArray()));
                    contentCount = 0;
                }
            }
            #endregion

            /// <summary>
            /// Parses a layout from the supplied token span.
            /// </summary>
            /// <param name="tokens">The source tokens beginning at the layout content.</param>
            /// <param name="indentationWidth">The source indentation against which the layout is based.</param>
            protected Layout(ReadOnlyMemory<Token> tokens, int indentationWidth) : this(ref tokens, indentationWidth)
            {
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
                            block.Declaration.Start,
                            block.Declaration.Document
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
                                declaration.Start,
                                declaration.Document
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
                            block.Declaration.Start,
                            block.Declaration.Document
                        );

                    operations.Add(new BlockOperation(block.Declaration, block.Bodies[0]));
                }

                return operations;
            }

            /// <summary>
            /// Streams this layout rebased to the supplied indentation.
            /// </summary>
            /// <param name="indentationWidth">The absolute indentation at which to mount the layout.</param>
            /// <returns>The effective content tokens with block declarations omitted.</returns>
            public IEnumerable<Token> Emit(int indentationWidth)
            {
                Token?
                    boundary = null,
                    previous = null;

                int indentationDelta = indentationWidth - IndentationWidth;

                for (int partIndex = 0; partIndex < Parts.Count; partIndex++)
                    switch (Parts[partIndex])
                    {
                        case ContentPart content:
                            // Ordinary tokens keep their source order. Only structural indentation is rebased;
                            // directives such as IncludeToken remain in the stream for MoveNext() to process later.
                            for (int tokenIndex = 0; tokenIndex < content.Tokens.Count; tokenIndex++)
                            {
                                Token token = content.Tokens[tokenIndex];

                                if (indentationDelta is not 0 && token is IndentationToken indentation)
                                    token = indentation with { Width = indentation.Width + indentationDelta };

                                if (ConsumeBoundary(token) is { } newline)
                                    yield return newline;

                                yield return token;
                                previous = token;
                            }

                            break;

                        case BlockPart block:
                            // The BlockToken declaration itself is omitted. Emit each effective body recursively at
                            // the block's mounted indentation, in replace/prepend/append order.
                            int blockIndentationWidth = block.IndentationWidth + indentationDelta;

                            for (int bodyIndex = 0; bodyIndex < block.Bodies.Count; bodyIndex++)
                            {
                                BlockBody body = block.Bodies[bodyIndex];
                                Token? lastBodyToken = null;

                                foreach (Token token in body.Layout.Emit(blockIndentationWidth))
                                {
                                    lastBodyToken = token;

                                    if (ConsumeBoundary(token) is { } newline)
                                        yield return newline;

                                    yield return token;
                                    previous = token;
                                }

                                if (lastBodyToken is not null)
                                {
                                    Debug.Assert(body.Boundary is not null, "Boundary should not be null here");

                                    // ReadBlockBody() consumed this closing outdent. Retain it until the next emitted
                                    // token determines whether its lost line boundary needs to become a newline.
                                    boundary = body.Boundary;
                                }
                            }

                            break;

                        default:
                            // LayoutPart is closed to this implementation: every concrete part must be handled above.
                            Debug.Fail("Unknown part");
                            break;
                    }

                // ReadBlockBody() consumes the IndentToken and OutdentToken surrounding each block body, while
                // Emit() omits the BlockToken declaration. For example:
                //
                // Root.pug:
                // block content
                //   p Default
                // p After
                //
                // Entry.pug:
                // extends Root.pug
                // block append content
                //   p Appended
                //
                // The effective stream must remain three separate lines:
                //
                // p Default
                // p Appended
                // p After
                //
                // After each body, the next ordinary token has no LayoutToken separating it from the previous
                // ordinary token. ConsumeBoundary() restores a NewlineToken at that point. If either side already
                // supplies a LayoutToken, or the stream is ending, no synthetic newline is needed.
                NewlineToken? ConsumeBoundary(Token token)
                {
                    if (boundary is not { } lineBoundary)
                        return null;

                    boundary = null;

                    if (token is LayoutToken or EosToken || previous is null or LayoutToken)
                        return null;

                    return new NewlineToken
                    {
                        Document = lineBoundary.Document,
                        Start = lineBoundary.Start,
                        End = lineBoundary.End
                    };
                }
            }
        }

        /// <summary>
        /// Stores the processed header and parsed content of one template.
        /// </summary>
        private sealed class TemplateContent : Layout
        {
            /// <summary>
            /// Creates template content from its parsed header and tokenized body.
            /// </summary>
            private TemplateContent(ReadOnlyMemory<Token> tokens, ExtendsToken? extends, IReadOnlyList<UsingToken> usings, int indentationWidth) : base(tokens, indentationWidth)
            {
                Extends = extends;
                Usings = usings;
            }

            /// <summary>
            /// Tokenizes and parses one template source.
            /// </summary>
            /// <param name="source">The resolved template source to consume.</param>
            /// <param name="indentationWidth">The absolute indentation applied while tokenizing the source.</param>
            /// <returns>The extracted header and parsed body layout.</returns>
            public static TemplateContent Create(ResolvedTemplateSource source, int indentationWidth)
            {
                Token[] tokens = [.. Lexer.Tokenize(source.Reader, indentationWidth)];

                List<UsingToken> usings = [];

                ExtendsToken? extends = null;

                int
                    index = 0,
                    directiveIndex = SkipPreambleTrivia(index);

                while (directiveIndex < tokens.Length && tokens[directiveIndex] is UsingToken @using)
                {
                    usings.Add(@using);
                    index = directiveIndex + 1;
                    directiveIndex = SkipPreambleTrivia(index);
                }

                if (directiveIndex < tokens.Length && tokens[directiveIndex] is ExtendsToken candidate)
                {
                    extends = candidate;
                    index = SkipPreambleTrivia(directiveIndex + 1);
                }
                else if (index > 0)
                    index = directiveIndex;

                return new TemplateContent(tokens.AsMemory(index), extends, usings, indentationWidth);

                int SkipPreambleTrivia(int startIndex)
                {
                    while (startIndex < tokens.Length && tokens[startIndex] is NewlineToken or SilentCommentToken)
                        startIndex++;

                    return startIndex;
                }
            }

            /// <summary>
            /// Gets the extended-template directive, if present.
            /// </summary>
            public ExtendsToken? Extends { get; }

            /// <summary>
            /// Gets the using directives declared by the template header.
            /// </summary>
            public IReadOnlyList<UsingToken> Usings { get; }
        }

        /// <summary>
        /// Associates a block declaration with the body supplied by an extending template.
        /// </summary>
        /// <param name="Declaration">The block operation token.</param>
        /// <param name="Body">The operation body.</param>
        private sealed record BlockOperation(BlockToken Declaration, BlockBody Body);

        /// <summary>
        /// Resolves, validates, and parses the parent referenced by an <c>extends</c> directive.
        /// </summary>
        /// <param name="extends">The directive identifying the parent template.</param>
        /// <param name="indentationWidth">The absolute indentation applied to the parent.</param>
        /// <returns>The parsed parent template content.</returns>
        /// <exception cref="SourceException">The parent cannot be resolved or would create a circular reference.</exception>
        private TemplateContent ResolveExtendedTemplate(ExtendsToken extends, int indentationWidth)
        {
            using ResolvedTemplateSource source = ResolveReferencedSource
            (
                extends,
                Resources.TemplateTokenReader_ExtendsSourceResolutionFailed
            );

            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(extends, source);

            _references.Add(new SourceReference(source.Identity, source.Reader.Document));

            return TemplateContent.Create(source, indentationWidth);
        }

        /// <summary>
        /// Resolves and composes the inheritance chain rooted at the supplied source.
        /// </summary>
        /// <param name="source">The source represented by the active frame. This method does not dispose it.</param>
        /// <param name="indentationWidth">The absolute indentation applied to the source and its inheritance chain.</param>
        /// <returns>A deferred token sequence containing the effective root layout.</returns>
        /// <exception cref="SourceException">
        /// The inheritance chain is invalid, circular, cannot be resolved, or contains invalid block operations.
        /// </exception>
        private IEnumerable<Token> ComposeExtends(ResolvedTemplateSource source, int indentationWidth)
        {
            List<IReadOnlyList<BlockOperation>> layers = [];
            TemplateContent template = TemplateContent.Create(source, indentationWidth);

            while (true)
            {
                for (int usingIndex = 0; usingIndex < template.Usings.Count; usingIndex++)
                    AddUsing(template.Usings[usingIndex]);

                if (template.Extends is not { } extends)
                {
                    template.ApplyLayers(layers);
                    return template.Emit(indentationWidth);
                }

                layers.Add(template.ReadLayer());
                template = ResolveExtendedTemplate(extends, indentationWidth);
            }
        }
    }
}
