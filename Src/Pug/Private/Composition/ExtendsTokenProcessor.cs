/********************************************************************************
* ExtendsTokenProcessor.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Resolves template inheritance into a composed token stream.
    /// </summary>
    /// <param name="sourceResolver">Resolves templates referenced by <see cref="ExtendsToken"/> instances.</param>
    internal sealed class ExtendsTokenProcessor(ITemplateSourceResolver sourceResolver)
    {
        #region Private
        /// <summary>
        /// Provides a common base for ordered layout parts.
        /// </summary>
        private abstract class LayoutPart
        {
        }

        /// <summary>
        /// Represents one ordinary token sequence in a layout.
        /// </summary>
        /// <param name="tokens">The source tokens in this part.</param>
        private sealed class ContentPart(ReadOnlyMemory<Token> tokens) : LayoutPart
        {
            /// <summary>
            /// Gets the source tokens in this part.
            /// </summary>
            public ReadOnlyMemory<Token> Tokens { get; } = tokens;
        }

        /// <summary>
        /// Represents the body of a named block and its consumed closing boundary.
        /// </summary>
        /// <param name="Layout">The recursive body layout.</param>
        /// <param name="Boundary">The outdent consumed after the body, if it has one.</param>
        private sealed record BlockBody(Layout Layout, OutdentToken? Boundary);

        /// <summary>
        /// Represents one named extension point in a layout.
        /// </summary>
        /// <param name="declaration">The token declaring the block.</param>
        /// <param name="indentationWidth">The absolute indentation of the declaration.</param>
        /// <param name="body">The block's initial body.</param>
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
            /// <param name="activeBlocks">The active block index to update.</param>
            public void Apply(BlockMode mode, BlockBody operationBody, Dictionary<string, BlockPart> activeBlocks)
            {
                switch (mode)
                {
                    case BlockMode.Replace:
                        for (int bodyIndex = 0; bodyIndex < _bodies.Count; bodyIndex++)
                            _bodies[bodyIndex].Layout.RemoveBlocks(activeBlocks);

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

                operationBody.Layout.AddBlocks(activeBlocks);
            }
        }

        /// <summary>
        /// Stores one recursive layout and its source indentation.
        /// </summary>
        private class Layout
        {
            #region Private
            /// <summary>
            /// Reads the body following a block declaration.
            /// </summary>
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
            /// Parses a layout while advancing the supplied token memory.
            /// </summary>
            private Layout(int indentationWidth)
            {
                IndentationWidth = indentationWidth;
                Parts = [];
            }

            /// <summary>
            /// Parses a layout while advancing the supplied token memory.
            /// </summary>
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
                        throw new SourceException(Resources.ExtendsTokenProcessor_InvalidExtends, extends.Start, extends.Document);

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

                    parts.Add(new ContentPart(contentStart[..contentCount]));
                    contentCount = 0;
                }
            }

            [DoesNotReturn]
            private static void RaiseBlockException(string message, BlockToken block) => throw new SourceException
            (
                string.Format(Resources.Culture, message, block.Value),
                block.Start,
                block.Document
            );
            #endregion

            /// <summary>
            /// Parses a layout from the supplied token span.
            /// </summary>
            /// <param name="tokens">The source tokens beginning at the layout content.</param>
            /// <param name="indentationWidth">The indentation against which stored tokens are based.</param>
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
            /// Adds the named blocks in this layout and its descendants to the supplied index.
            /// </summary>
            /// <param name="blocks">The block index to populate.</param>
            public void AddBlocks(Dictionary<string, BlockPart> blocks)
            {
                for (int i = 0; i < Parts.Count; i++)
                {
                    if (Parts[i] is not BlockPart block)
                        continue;

                    string name = block.Declaration.Value;

                    if (blocks.ContainsKey(name))
                        RaiseBlockException(Resources.ExtendsTokenProcessor_DuplicateBlock, block.Declaration);

                    blocks.Add(name, block);

                    for (int j = 0; j < block.Bodies.Count; j++)
                        block.Bodies[j].Layout.AddBlocks(blocks);
                }
            }

            /// <summary>
            /// Applies the inheritance layers from the root's direct child to this layout.
            /// </summary>
            /// <param name="layers">The layers stacked from the requested template toward the root.</param>
            public void ApplyLayers(Stack<IReadOnlyList<BlockOperation>> layers)
            {
                Dictionary<string, BlockPart> activeBlocks = new(StringComparer.Ordinal);
                AddBlocks(activeBlocks);

                while (layers.Count > 0)
                {
                    IReadOnlyList<BlockOperation> operations = layers.Pop();

                    for (int i = 0; i < operations.Count; i++)
                    {
                        BlockToken declaration = operations[i].Declaration;

                        if (!activeBlocks.TryGetValue(declaration.Value, out BlockPart? block))
                            RaiseBlockException(Resources.ExtendsTokenProcessor_UnknownBlock, declaration);

                        block.Apply(declaration.Mode, operations[i].Body, activeBlocks);
                    }
                }
            }

            /// <summary>
            /// Removes the named blocks in this layout and its descendants from the supplied index.
            /// </summary>
            /// <param name="blocks">The block index to update.</param>
            public void RemoveBlocks(Dictionary<string, BlockPart> blocks)
            {
                for (int i = 0; i < Parts.Count; i++)
                {
                    if (Parts[i] is not BlockPart block)
                        continue;

                    blocks.Remove(block.Declaration.Value);

                    for (int j = 0; j < block.Bodies.Count; j++)
                        block.Bodies[j].Layout.RemoveBlocks(blocks);
                }
            }

            /// <summary>
            /// Reads the block operations declared by one extending template.
            /// </summary>
            /// <returns>The block operations in source order.</returns>
            public IReadOnlyList<BlockOperation> ReadLayer()
            {
                KeyedList<string, BlockOperation> operations = new(static operation => operation.Declaration.Value, StringComparer.Ordinal);

                for (int i = 0; i < Parts.Count; i++)
                {
                    if (Parts[i] is not BlockPart block || block.IndentationWidth != IndentationWidth)
                        continue;

                    if (operations.Contains(block.Declaration.Value))
                        RaiseBlockException(Resources.ExtendsTokenProcessor_DuplicateOperation, block.Declaration);

                    operations.Add(new BlockOperation(block.Declaration, block.Bodies[0]));
                }

                return operations;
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
            /// <param name="source">The template source to read.</param>
            /// <param name="indentationWidth">The absolute indentation applied to the source.</param>
            /// <returns>The parsed template content.</returns>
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
        /// Retains source metadata used to describe an inheritance cycle.
        /// </summary>
        /// <param name="Identity">The canonical source identity.</param>
        /// <param name="Document">The source document, if known.</param>
        private sealed record SourceReference(TemplateSourceIdentity Identity, SourceDocument? Document);

        /// <summary>
        /// Stores the ordered, distinct namespaces required by the inheritance chain.
        /// </summary>
        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

        /// <summary>
        /// Builds an exception whose message contains the repeated inheritance-chain segment.
        /// </summary>
        /// <param name="extends">The directive that repeated a source.</param>
        /// <param name="source">The repeated source.</param>
        /// <param name="sources">The sources already visited.</param>
        /// <param name="firstSourceIndex">The first occurrence of the repeated source.</param>
        /// <returns>The constructed source exception.</returns>
        private static SourceException CreateCircularReferenceException(ExtendsToken extends, ResolvedTemplateSource source, IReadOnlyList<SourceReference> sources, int firstSourceIndex)
        {
            const string c_arrow = " -> ";

            StringBuilder referenceChain = new();

            for (int index = firstSourceIndex; index < sources.Count; index++)
            {
                if (referenceChain.Length > 0)
                    referenceChain.Append(c_arrow);

                SourceReference reference = sources[index];
                referenceChain.Append(reference.Document?.Name ?? reference.Identity.FilePath);
            }

            referenceChain
                .Append(c_arrow)
                .Append(source.Reader.Document?.Name ?? source.Identity.FilePath);

            return new SourceException
            (
                string.Format
                (
                    Resources.Culture,
                    Resources.TemplateTokenReader_CircularReference,
                    referenceChain
                ),
                extends.Start,
                extends.Document
            );
        }

        /// <summary>
        /// Consumes a pending block boundary and creates a newline when adjacent content would otherwise merge.
        /// </summary>
        /// <param name="token">The next token to emit.</param>
        /// <param name="previous">The previously emitted token, if any.</param>
        /// <param name="boundary">The pending block boundary, if any.</param>
        /// <returns>A separating newline when one is required; otherwise, <see langword="null"/>.</returns>
        private static NewlineToken? ConsumeBoundary(Token token, Token? previous, ref Token? boundary)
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

        /// <summary>
        /// Streams a recursive layout rebased to the supplied indentation.
        /// </summary>
        /// <param name="layout">The layout to emit.</param>
        /// <param name="indentationWidth">The target indentation for the layout.</param>
        /// <returns>The composed tokens in source order.</returns>
        private static IEnumerable<Token> Emit(Layout layout, int indentationWidth)
        {
            Token? boundary = null;
            Token? previous = null;
            int indentationDelta = indentationWidth - layout.IndentationWidth;

            for (int partIndex = 0; partIndex < layout.Parts.Count; partIndex++)
            {
                LayoutPart part = layout.Parts[partIndex];

                if (part is ContentPart content)
                {
                    ReadOnlyMemory<Token> tokens = content.Tokens;

                    for (int tokenIndex = 0; tokenIndex < tokens.Length; tokenIndex++)
                    {
                        Token token = tokens.Span[tokenIndex];

                        if (indentationDelta is not 0 && token is IndentationToken indentation)
                            token = indentation with { Width = indentation.Width + indentationDelta };

                        if (ConsumeBoundary(token, previous, ref boundary) is { } newline)
                            yield return newline;

                        yield return token;
                        previous = token;
                    }

                    continue;
                }

                BlockPart block = (BlockPart) part;
                int blockIndentationWidth = block.IndentationWidth + indentationDelta;

                for (int bodyIndex = 0; bodyIndex < block.Bodies.Count; bodyIndex++)
                {
                    BlockBody body = block.Bodies[bodyIndex];
                    Token? lastBodyToken = null;

                    foreach (Token token in Emit(body.Layout, blockIndentationWidth))
                    {
                        lastBodyToken = token;

                        if (ConsumeBoundary(token, previous, ref boundary) is { } newline)
                            yield return newline;

                        yield return token;
                        previous = token;
                    }

                    if (lastBodyToken is not null)
                        boundary = body.Boundary ?? lastBodyToken;
                }
            }
        }

        /// <summary>
        /// Adds a normalized namespace when it has not already been collected.
        /// </summary>
        /// <param name="token">The using directive to collect.</param>
        private void AddUsing(UsingToken token)
        {
            NameSyntax @using = token.Value
                .WithoutTrivia()
                .NormalizeWhitespace();

            if (!_usings.Contains(@using.ToFullString()))
                _usings.Add(@using);
        }

        /// <summary>
        /// Resolves an extended template and attaches directive location information to failures.
        /// </summary>
        /// <param name="extends">The directive identifying the parent template.</param>
        /// <returns>The resolved parent source.</returns>
        private ResolvedTemplateSource Resolve(ExtendsToken extends)
        {
            try
            {
                return sourceResolver.Resolve(extends.Value, extends.Document);
            }
            catch (Exception exception)
            {
                throw new SourceException
                (
                    string.Format
                    (
                        Resources.Culture,
                        Resources.ExtendsTokenProcessor_SourceResolutionFailed,
                        extends.Value
                    ),
                    extends.Start,
                    extends.Document,
                    exception
                );
            }
        }

        #endregion

        /// <summary>
        /// Gets the ordered, distinct namespaces required by the last processed inheritance chain.
        /// </summary>
        public IReadOnlyList<NameSyntax> Usings => _usings;

        /// <summary>
        /// Resolves and composes the inheritance chain rooted at the supplied source.
        /// </summary>
        /// <param name="source">The entry source. The processor does not dispose it.</param>
        /// <param name="indentationWidth">The absolute indentation applied to the source.</param>
        /// <returns>A deferred token sequence containing the effective root layout.</returns>
        public IEnumerable<Token> Process(ResolvedTemplateSource source, int indentationWidth = 0)
        {
            Stack<IReadOnlyList<BlockOperation>> layers = new();
            KeyedList<TemplateSourceIdentity, SourceReference> sources = new(static source => source.Identity)
            {
                new SourceReference(source.Identity, source.Reader.Document)
            };

            ResolvedTemplateSource? ownedSource = null;
            _usings.Clear();

            try
            {
                while (true)
                {
                    TemplateContent template = TemplateContent.Create(ownedSource ?? source, indentationWidth);

                    for (int usingIndex = 0; usingIndex < template.Usings.Count; usingIndex++)
                        AddUsing(template.Usings[usingIndex]);

                    if (template.Extends is not { } extends)
                    {
                        template.ApplyLayers(layers);
                        return Emit(template, indentationWidth);
                    }

                    layers.Push(template.ReadLayer());

                    ResolvedTemplateSource parentSource = Resolve(extends);

                    if (sources.Contains(parentSource.Identity))
                    {
                        parentSource.Dispose();
                        throw CreateCircularReferenceException(extends, parentSource, sources, sources.IndexOfKey(parentSource.Identity));
                    }

                    ownedSource?.Dispose();
                    ownedSource = parentSource;

                    sources.Add(new SourceReference(parentSource.Identity, parentSource.Reader.Document));
                }
            }
            finally
            {
                ownedSource?.Dispose();
            }
        }
    }
}
