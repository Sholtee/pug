/********************************************************************************
* ExtendsTokenProcessor.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Flattens template inheritance while leaving included templates unresolved.
    /// </summary>
    internal sealed class ExtendsTokenProcessor(ITemplateSourceResolver sourceResolver)
    {
        #region Private
        /// <summary>
        /// Stores block content together with the source indentation and trailing layout boundary needed during expansion.
        /// </summary>
        private sealed record BlockBody(int IndentationWidth, List<Token> Tokens, Token? Boundary);

        /// <summary>
        /// Associates a captured block body with the inheritance operation declared for it.
        /// </summary>
        private sealed record BlockOperation(BlockMode Mode, BlockBody Body);

        /// <summary>
        /// Normalizes all operations for a block into the bodies emitted before, instead of, and after its default content.
        /// </summary>
        private sealed class BlockPlan
        {
            private readonly List<BlockBody>
                _appends = [],
                _prepends = [];

            private BlockBody? _replacement;

            /// <summary>
            /// Enumerates the effective bodies in prepend, replacement or default, and append order.
            /// </summary>
            public static IEnumerable<BlockBody> Enumerate(BlockBody defaultBody, BlockPlan? plan)
            {
                if (plan is null)
                {
                    yield return defaultBody;
                    yield break;
                }

                for (int index = plan._prepends.Count - 1; index >= 0; index--)
                    yield return plan._prepends[index];

                yield return plan._replacement ?? defaultBody;

                for (int index = 0; index < plan._appends.Count; index++)
                    yield return plan._appends[index];
            }

            /// <summary>
            /// Folds one inheritance operation into the normalized plan.
            /// </summary>
            public void Apply(BlockOperation operation)
            {
                switch (operation.Mode)
                {
                    case BlockMode.Replace:
                        _replacement = operation.Body;
                        _appends.Clear();
                        _prepends.Clear();
                        break;

                    case BlockMode.Prepend:
                        _prepends.Add(operation.Body);
                        break;

                    case BlockMode.Append:
                        _appends.Add(operation.Body);
                        break;
                }
            }
        }

        /// <summary>
        /// Groups the block operations declared by one extending template, keyed by block name.
        /// </summary>
        private sealed class InheritanceLayer() : Dictionary<string, List<BlockOperation>>(StringComparer.Ordinal) { }

        /// <summary>
        /// Represents a consumed indented region together with its opening indent and closing outdent.
        /// </summary>
        private sealed record IndentedBody(IndentToken Indent, List<Token> Tokens, OutdentToken Boundary);

        /// <summary>
        /// Retains source metadata needed to report an inheritance cycle after the source is disposed.
        /// </summary>
        private sealed record SourceReference(TemplateSourceIdentity Identity, SourceDocument? Document);

        /// <summary>
        /// Contains the block operations and preamble tokens extracted from one extending template.
        /// </summary>
        private sealed record TemplateAnalysis(InheritanceLayer Layer, List<Token> Preamble);

        /// <summary>
        /// Adds single-token lookahead and prefix replay to a lazy token sequence.
        /// </summary>
        private sealed class TokenReader(IEnumerable<Token> tokens) : IDisposable
        {
            private readonly IEnumerator<Token> _tokens = tokens.GetEnumerator();

            private List<Token>? _replay;
            private Token? _lookahead;
            private int _replayIndex;

            /// <summary>
            /// Reads the next replayed token, falling back to the underlying token enumerator.
            /// </summary>
            private bool TryReadSource(out Token token)
            {
                if (_replay is not null)
                {
                    if (_replayIndex < _replay.Count)
                    {
                        token = _replay[_replayIndex++];
                        return true;
                    }

                    _replay = null;
                    _replayIndex = 0;
                }

                if (_tokens.MoveNext())
                {
                    token = _tokens.Current;
                    return true;
                }

                token = null!;
                return false;
            }

            /// <summary>
            /// Schedules a previously consumed prefix to be returned before unread source tokens.
            /// </summary>
            public void Replay(List<Token> replay)
            {
                _replay = replay;
                _replayIndex = 0;
            }

            /// <summary>
            /// Gets the next token without consuming it.
            /// </summary>
            public bool TryPeek(out Token token)
            {
                if (_lookahead is null)
                {
                    if (!TryReadSource(out Token lookahead))
                    {
                        token = null!;
                        return false;
                    }

                    _lookahead = lookahead;
                }

                token = _lookahead!;
                return true;
            }

            /// <summary>
            /// Consumes the next token.
            /// </summary>
            public bool TryRead(out Token token)
            {
                if (_lookahead is null)
                    return TryReadSource(out token);

                token = _lookahead;
                _lookahead = null;
                return true;
            }

            /// <summary>
            /// Disposes the underlying token enumerator.
            /// </summary>
            public void Dispose() => _tokens.Dispose();
        }

        /// <summary>
        /// Appends a block declaration to the operation sequence for its name in the current inheritance layer.
        /// </summary>
        private static void AddBlock(InheritanceLayer layer, BlockToken block, BlockBody body)
        {
            if (!layer.TryGetValue(block.Value, out List<BlockOperation>? operations))
            {
                operations = [];
                layer.Add(block.Value, operations);
            }

            operations.Add(new BlockOperation(block.Mode, body));
        }

        /// <summary>
        /// Extracts permitted preamble statements and block operations from an extending template after its directive.
        /// </summary>
        private static TemplateAnalysis Analyze(TokenReader tokens, int indentationWidth)
        {
            InheritanceLayer layer = new();
            List<Token> preamble = [];

            while (tokens.TryRead(out Token token))
            {
                switch (token)
                {
                    case ExtendsToken candidate:
                        throw new SourceException(Resources.ExtendsTokenProcessor_MultipleExtends, candidate.Start, candidate.Document);

                    case BlockToken block:
                        AddBlock(layer, block, CaptureBlockBody(tokens, indentationWidth));
                        break;

                    case MixinToken:
                    case CommentToken { IsRendered: false }:
                        CaptureStatement(tokens, token, indentationWidth, preamble);
                        break;

                    case UsingToken:
                    case NewlineToken:
                        preamble.Add(token);
                        break;

                    case EosToken:
                        break;

                    default:
                        throw new SourceException(Resources.ExtendsTokenProcessor_InvalidTopLevelToken, token.Start, token.Document);
                }
            }

            return new TemplateAnalysis(layer, preamble);
        }

        /// <summary>
        /// Captures a block's optional indented body and the layout information required to rebase it.
        /// </summary>
        private static BlockBody CaptureBlockBody(TokenReader tokens, int indentationWidth)
        {
            IndentedBody? body = CaptureIndentedBody(tokens, indentationWidth);

            return body is null
                ? new BlockBody(indentationWidth, [], null)
                : new BlockBody(body.Indent.Width, body.Tokens, body.Boundary);
        }

        /// <summary>
        /// Consumes the next region when it descends below the supplied indentation width.
        /// </summary>
        private static IndentedBody? CaptureIndentedBody(TokenReader tokens, int indentationWidth)
        {
            if
            (
                !tokens.TryPeek(out Token token) ||
                token is not IndentToken indent ||
                indent.Width <= indentationWidth
            )
                return null;

            tokens.TryRead(out _);
            List<Token> body = [];

            while (tokens.TryRead(out token))
            {
                if (token is ExtendsToken extends)
                    throw new SourceException(Resources.ExtendsTokenProcessor_ExtendsMustBeTopLevel, extends.Start, extends.Document);

                if (token is OutdentToken outdent && outdent.Width <= indentationWidth)
                    return new IndentedBody(indent, body, outdent);

                body.Add(token);
            }

            throw new InvalidOperationException();
        }

        /// <summary>
        /// Copies a permitted preamble statement and its optional indented body into the result.
        /// </summary>
        private static void CaptureStatement(TokenReader tokens, Token statement, int indentationWidth, List<Token> result)
        {
            result.Add(statement);

            if (CaptureIndentedBody(tokens, indentationWidth) is not { } body)
                return;

            result.Add(body.Indent);
            result.AddRange(body.Tokens);
            result.Add(body.Boundary);
        }

        /// <summary>
        /// Consumes a pending block boundary and creates a newline when adjacent expanded content would otherwise merge.
        /// </summary>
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
        /// Builds an exception whose message contains the repeated portion of the inheritance chain.
        /// </summary>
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
        /// Recursively expands block declarations while rebasing indentation and preserving line boundaries.
        /// </summary>
        private static IEnumerable<Token> Expand(IEnumerable<Token> tokens, int indentationWidth, Dictionary<string, BlockPlan> blocks)
        {
            using TokenReader reader = new(tokens);

            Token? boundary = null;
            Token? previous = null;
            int currentIndentationWidth = indentationWidth;

            while (reader.TryRead(out Token token))
            {
                if (token is BlockToken block)
                {
                    BlockBody defaultBody = CaptureBlockBody(reader, currentIndentationWidth);
                    blocks.TryGetValue(block.Value, out BlockPlan? plan);

                    foreach (BlockBody body in BlockPlan.Enumerate(defaultBody, plan))
                    {
                        Token? lastBodyToken = null;

                        foreach
                        (
                            Token bodyToken in Expand
                            (
                                Rebase(body.Tokens, currentIndentationWidth - body.IndentationWidth),
                                currentIndentationWidth,
                                blocks
                            )
                        )
                        {
                            lastBodyToken = bodyToken;

                            if (ConsumeBoundary(bodyToken, previous, ref boundary) is { } newline)
                            {
                                yield return newline;
                                previous = newline;
                            }

                            yield return bodyToken;
                            previous = bodyToken;
                        }

                        if (lastBodyToken is not null)
                            boundary = body.Boundary ?? lastBodyToken;
                    }

                    continue;
                }

                if (ConsumeBoundary(token, previous, ref boundary) is { } separator)
                {
                    yield return separator;
                    previous = separator;
                }

                yield return token;
                previous = token;

                if (token is IndentationToken indentation)
                    currentIndentationWidth = indentation.Width;
            }
        }

        /// <summary>
        /// Combines inheritance layers from root to leaf into one normalized plan per block name.
        /// </summary>
        private static Dictionary<string, BlockPlan> Flatten(Stack<InheritanceLayer> layers)
        {
            Dictionary<string, BlockPlan> result = new(StringComparer.Ordinal);

            foreach (InheritanceLayer layer in layers)
            {
                foreach (KeyValuePair<string, List<BlockOperation>> block in layer)
                {
                    if (!result.TryGetValue(block.Key, out BlockPlan? plan))
                    {
                        plan = new BlockPlan();
                        result.Add(block.Key, plan);
                    }

                    for (int index = 0; index < block.Value.Count; index++)
                        plan.Apply(block.Value[index]);
                }
            }

            return result;
        }

        /// <summary>
        /// Determines whether a source extends another template while replaying tokens needed by the selected processing path.
        /// </summary>
        private static (ExtendsToken? Extends, Token? InvalidTopLevelToken) Probe(TokenReader tokens, int indentationWidth)
        {
            List<Token> readAhead = [];
            int currentIndentationWidth = indentationWidth;

            while (tokens.TryRead(out Token token))
            {
                if (token is ExtendsToken extends)
                {
                    if (currentIndentationWidth != indentationWidth)
                        throw new SourceException(Resources.ExtendsTokenProcessor_ExtendsMustBeTopLevel, extends.Start, extends.Document);

                    tokens.Replay(readAhead);
                    return (extends, null);
                }

                readAhead.Add(token);

                if (currentIndentationWidth == indentationWidth)
                {
                    switch (token)
                    {
                        case BlockToken:
                        case MixinToken:
                        case CommentToken { IsRendered: false }:
                        case UsingToken:
                        case NewlineToken:
                        case IndentationToken:
                            break;

                        case EosToken:
                            tokens.Replay(readAhead);
                            return (null, null);

                        default:
                            tokens.Replay(readAhead);
                            return (null, token);
                    }
                }

                if (token is IndentationToken indentation)
                    currentIndentationWidth = indentation.Width;
            }

            throw new InvalidOperationException();
        }

        /// <summary>
        /// Prepends inherited declarations and streams the root template while validating a deferred extends directive.
        /// </summary>
        private static IEnumerable<Token> ReadRoot(TokenReader tokens, List<Token> preamble, int indentationWidth, Token? invalidTopLevelToken)
        {
            for (int index = 0; index < preamble.Count; index++)
                yield return preamble[index];

            int currentIndentationWidth = indentationWidth;

            while (tokens.TryRead(out Token token))
            {
                if (token is ExtendsToken extends)
                {
                    if (currentIndentationWidth != indentationWidth)
                        throw new SourceException(Resources.ExtendsTokenProcessor_ExtendsMustBeTopLevel, extends.Start, extends.Document);

                    throw new SourceException
                    (
                        Resources.ExtendsTokenProcessor_InvalidTopLevelToken,
                        invalidTopLevelToken!.Start,
                        invalidTopLevelToken.Document
                    );
                }

                if (token is IndentationToken indentation)
                    currentIndentationWidth = indentation.Width;

                yield return token;
            }
        }

        /// <summary>
        /// Adjusts indentation tokens by the supplied delta while leaving all other tokens unchanged.
        /// </summary>
        private static IEnumerable<Token> Rebase(List<Token> tokens, int indentationDelta)
        {
            for (int index = 0; index < tokens.Count; index++)
            {
                Token token = tokens[index];

                yield return token is IndentationToken indentation
                    ? indentation with { Width = indentation.Width + indentationDelta }
                    : token;
            }
        }

        /// <summary>
        /// Resolves the parent template and attaches directive location information to resolver failures.
        /// </summary>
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
        /// Lazily flattens the inheritance chain rooted at the supplied source.
        /// </summary>
        /// <param name="source">The entry source. The processor does not dispose it.</param>
        /// <param name="indentationWidth">The absolute indentation applied to the source.</param>
        /// <returns>A deferred token sequence containing the root template with all named blocks expanded.</returns>
        public IEnumerable<Token> Process(ResolvedTemplateSource source, int indentationWidth = 0)
        {
            Stack<InheritanceLayer> layers = new();
            List<Token> preamble = [];
            KeyedList<TemplateSourceIdentity, SourceReference> sources = new(static source => source.Identity)
            {
                new SourceReference(source.Identity, source.Reader.Document)
            };

            ResolvedTemplateSource? ownedSource = null;

            try
            {
                while (true)
                {
                    TemplateAnalysis analysis;
                    ExtendsToken extends;

                    using (TokenReader tokens = new(Lexer.Tokenize((ownedSource ?? source).Reader, indentationWidth)))
                    {
                        (ExtendsToken? extendsCandidate, Token? invalidTopLevelToken) = Probe(tokens, indentationWidth);

                        if (extendsCandidate is null)
                        {
                            Dictionary<string, BlockPlan> blocks = Flatten(layers);

                            foreach (Token token in Expand(ReadRoot(tokens, preamble, indentationWidth, invalidTopLevelToken), indentationWidth, blocks))
                                yield return token;

                            yield break;
                        }

                        extends = extendsCandidate;
                        analysis = Analyze(tokens, indentationWidth);
                    }

                    layers.Push(analysis.Layer);
                    preamble.AddRange(analysis.Preamble);

                    ResolvedTemplateSource parentSource = Resolve(extends);

                    if (sources.Contains(parentSource.Identity))
                    {
                        using (parentSource)
                            throw CreateCircularReferenceException(extends, parentSource, sources, sources.IndexOfKey(parentSource.Identity));
                    }

                    ResolvedTemplateSource? previousOwnedSource = ownedSource;
                    ownedSource = parentSource;
                    previousOwnedSource?.Dispose();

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
