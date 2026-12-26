/********************************************************************************
* Parser.cs                                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace Pug.Parser
{
    using Composition;
    using Lexer;
    using Properties;

    /// <summary>
    /// Parses a composed token stream into the Pug document representation.
    /// </summary>
    internal sealed class Parser
    {
        #region Private
        private readonly ComposedTemplate _source;

        private readonly TokenCursor _tokens;

        private Dictionary<Type, object>? _states;

        private Parser(ComposedTemplate source, DiagnosticBag diagnostics, CancellationToken cancellationToken = default)
        {
            _source = source;
            _tokens = new TokenCursor(source.Tokens!, cancellationToken);
            Diagnostics = diagnostics;

            DoctypeNode.Initialize(this, source.DeclaredDoctype);
        }

        private Block ParseBlock()
        {
            List<Node> nodes = [];

            SkipNewlines();

            while (_tokens.HasCurrent && _tokens.Current is not (OutdentToken or EosToken))
            {
                if (TryParseNode(out Node? node))
                    nodes.Add(node);

                SkipNewlines();
            }

            return nodes.Count is 0 ? Block.Empty : new Block(nodes);
        }

        private bool TryParseNode([NotNullWhen(true)] out Node? result)
        {
            switch (Current)
            {
                case ConditionToken:
                    if (ConditionalNode.TryParse(this, out ConditionalNode? conditional))
                    {
                        result = conditional;
                        return true;
                    }
                    break;
                case EachToken:
                    if (EachNode.TryParse(this, out EachNode? each))
                    {
                        result = each;
                        return true;
                    }
                    break;
                case CaseToken:
                    if (CaseNode.TryParse(this, out CaseNode? @case))
                    {
                        result = @case;
                        return true;
                    }
                    break;
                // Opaque statement damage may have hidden an owner of dependent branches.
                case ErrorToken:
                    return TryParseWithRecovery
                    (
                        static parser =>
                        {
                            parser.Unexpected
                            (
                                parser.Consume<Token>()
                            );
                            return null!;
                        },
                        static token => ConditionalNode.IsDependentBranch(token) || CaseNode.IsDependentSection(token),
                        out result
                    );
                default:
                    return TryParseWithRecovery
                    (
                        static parser =>
                        {
                            switch (parser.Consume<Token>())
                            {
                                case (TagToken or DynamicTagToken or ClassToken or IdToken) and Token element:
                                    return ElementNode.Parse(parser, element);
                                case PipeToken pipe:
                                    return OutputNode.Parse(parser, pipe);
                                // Standalone = and != expressions have no tag or pipe node to parse them.
                                case RenderedExpressionToken expression:
                                    return TextNode.Parse(expression);
                                case DoctypeToken doctype:
                                    return DoctypeNode.Parse(parser, doctype);
                                case CommentToken comment:
                                    return CommentNode.Parse(parser, comment);
                                case UnbufferedCodeToken code:
                                    return CodeNode.Parse(parser, code);
                                case WhileToken @while:
                                    return WhileNode.Parse(parser, @while);
                                case MixinToken mixin:
                                    return MixinDeclarationNode.Parse(parser, mixin);
                                case CallToken call:
                                    return MixinCallNode.Parse(parser, call);
                                case MixinBlockToken block:
                                    return MixinBlockNode.Parse(parser, block);
                                case FilterToken filter:
                                    return FilterNode.Parse(parser, filter);
                                case var token:
                                    parser.Unexpected(token);
                                    return null!;
                            }
                        },
                        null,
                        out result
                    );
            }

            result = null;
            return false;
        }

        private bool TryParseBlockExpansion([NotNullWhen(true)] out Block? result)
        {
            if (!_tokens.TryConsume<ColonToken>(out _))
            {
                result = null;
                return false;
            }

            // A missing expansion must leave an enclosing block's terminator untouched.
            if (Current is null or NewlineToken or OutdentToken or EosToken)
                Expected<Token>();

            result = TryParseNode(out Node? node) ? new Block(node) : Block.Empty;
            return true;
        }

        private bool TryConsumeIndent()
        {
            SkipNewlines();
            return _tokens.TryConsume<IndentToken>(out _);
        }

        private bool TryParseIndentedBlock([NotNullWhen(true)] out Block? result)
        {
            if (!TryConsumeIndent())
            {
                result = null;
                return false;
            }

            result = ParseBlock();
            Consume<OutdentToken>();
            return true;
        }

        // Source failures unwind only to grammar-owned boundaries. No cancellation or
        // invariant exception is caught by recovery.
        private sealed class RecoveryException : Exception;
        #endregion

        /// <summary>
        /// Tries to parse one construct, returning false after a recognized source failure.
        /// Recovery preserves the enclosing boundary and follows the selected grammar.
        /// Cancellation and internal invariant failures propagate.
        /// </summary>
        /// <remarks>
        /// Callbacks keep the recovery signal and checkpoint private to the parser.
        /// The parsing callback runs before the construct's first token is consumed.
        /// The optional predicate identifies dependent siblings to skip at the same depth;
        /// it is consulted only during recovery, never at an enclosing block boundary.
        /// </remarks>
        /// <param name="parse">Parses a construct and returns its non-null result.</param>
        /// <param name="skipDependentSibling">Identifies dependent siblings to skip during recovery, or null.</param>
        /// <param name="result">The parsed construct on success, or null after recovery.</param>
        /// <returns>Whether the construct was parsed successfully.</returns>
        public bool TryParseWithRecovery<T>(Func<Parser, T> parse, Func<Token, bool>? skipDependentSibling, [NotNullWhen(true)] out T? result) where T : class
        {
            int
                position = _tokens.Position,
                depth = _tokens.Depth;

            try
            {
                result = parse(this);
                return true;
            }
            catch (RecoveryException)
            {
                // The cursor tracks consumed layout across composed documents; source spans do not.
                while (Current is not (null or EosToken))
                {
                    // Stop before leaving the failed construct's enclosing block. The caller
                    // must handle the boundary token, including an unconsumed outdent.
                    if (_tokens.Depth < depth || (_tokens.Depth == depth && Current is OutdentToken))
                        break;

                    // After making progress, resume at an independent statement at the original
                    // depth. Skip layout, nested content, and branches owned by the failed construct.
                    if
                    (
                        _tokens.Position > position &&
                        _tokens.Depth == depth &&
                        _tokens.AtStatementStart &&
                        Current is not (NewlineToken or IndentToken) &&
                        skipDependentSibling?.Invoke(Current) is not true
                    )
                        break;

                    _tokens.Consume();
                }

                result = null;
                return false;
            }
        }

        /// <summary>
        /// Gets the token at the current parser position, or <see langword="null"/> when the parser is not positioned on a token.
        /// </summary>
        public Token? Current => _tokens.Current;

        /// <summary>
        /// Gets a value indicating whether the parser is positioned on a token.
        /// </summary>
        public bool HasCurrent => _tokens.HasCurrent;

        /// <summary>
        /// Registers a single instance of a state type for this parse.
        /// </summary>
        public void AddState<TState>(TState state) where TState : class => (_states ??= []).Add(typeof(TState), state);

        /// <summary>
        /// Gets the state shared by all nodes of a construct, creating it on first use.
        /// </summary>
        public TState GetOrCreateState<TState>() where TState : class, new()
        {
            if (TryGetState(out TState? state))
                return state;

            state = new TState();
            AddState(state);
            return state;
        }

        /// <summary>
        /// Tries to read a node parser's state without creating it.
        /// </summary>
        public bool TryGetState<TState>([NotNullWhen(true)] out TState? state) where TState : class
        {
            if (_states is not null && _states.TryGetValue(typeof(TState), out object? value))
            {
                state = (TState) value;
                return true;
            }

            state = null;
            return false;
        }

        /// <summary>
        /// Gets the shared diagnostics for reporting construct-specific errors without interrupting parsing.
        /// </summary>
        public DiagnosticBag Diagnostics { get; }

        /// <summary>
        /// Consumes the current token when it has the requested type.
        /// </summary>
        public bool TryConsume<TToken>([NotNullWhen(true)] out TToken? token) where TToken : Token => _tokens.TryConsume(out token);

        /// <summary>
        /// Consumes the current token as the requested type.
        /// </summary>
        public TToken Consume<TToken>() where TToken : Token
        {
            if (_tokens.Current is not TToken)
                Expected<TToken>();

            return _tokens.Consume<TToken>();
        }

        /// <summary>
        /// Skips structural newlines at the current block level.
        /// </summary>
        public void SkipNewlines()
        {
            while (_tokens.TryConsume<NewlineToken>(out _)) ;
        }

        /// <summary>
        /// Consumes the required indentation introducing a construct-specific body.
        /// </summary>
        public void ConsumeRequiredIndent(Token owner)
        {
            if (!TryConsumeIndent())
                Expected<IndentationToken>(owner);
        }

        /// <summary>
        /// Tries to parse an inline block expansion or an indented body.
        /// </summary>
        public bool TryParseOptionalBody([NotNullWhen(true)] out Block? body) =>
            TryParseBlockExpansion(out body) || TryParseIndentedBlock(out body);

        /// <summary>
        /// Parses an optional inline block expansion or indented body.
        /// </summary>
        public Block ParseOptionalBody() =>
            TryParseOptionalBody(out Block? block) ? block : Block.Empty;

        /// <summary>
        /// Parses a required inline block expansion or indented body.
        /// </summary>
        public Block ParseRequiredBody(Token owner)
        {
            if (!TryParseOptionalBody(out Block? result))
                Expected<IndentationToken>(owner);

            return result;
        }

        /// <summary>
        /// Parses available composition content, appending parser diagnostics to the caller's bag.
        /// The caller must have added upstream diagnostics exactly once before this call.
        /// </summary>
        /// <param name="source">The composition content to parse.</param>
        /// <param name="diagnostics">The upstream diagnostics to extend with parser diagnostics.</param>
        /// <param name="result">The complete document on success, or null when any stage reported errors.</param>
        /// <param name="cancellationToken">The cancellation token to observe while parsing.</param>
        /// <returns>Whether parsing completed with no errors in the supplied diagnostic bag.</returns>
        /// <exception cref="ArgumentException">The source has no available tokens.</exception>
        /// <exception cref="OperationCanceledException">Parsing was cancelled.</exception>
        public static bool TryParse(ComposedTemplate source, DiagnosticBag diagnostics, [NotNullWhen(true)] out Document? result, CancellationToken cancellationToken = default) => source.Tokens is null
            ? throw new ArgumentException(Resources.Parser_TokensUnavailable, nameof(source))
            : new Parser(source, diagnostics, cancellationToken).TryParse(out result);

        /// <summary>
        /// Parses the complete composed token stream.
        /// </summary>
        /// <param name="result">The complete document on success, or null when any stage reported errors.</param>
        /// <returns>Whether parsing completed with no errors in the supplied diagnostic bag.</returns>
        /// <exception cref="OperationCanceledException">Parsing was cancelled.</exception>
        public bool TryParse([NotNullWhen(true)] out Document? result)
        {
            _tokens.MoveNext();

            // Construct parsers recover locally and continue diagnosing later statements.
            // The terminal catch must not turn an escaping recovery signal into a silent block abort.
            Block body = ParseBlock();

            try
            {
                Consume<EosToken>();
                if (Current is not null)
                    Unexpected(Current);
            }
            catch (RecoveryException)
            {
                Debug.Assert(Diagnostics.HasErrors, "No error has been recorded");
            }

            DocType? documentType = DoctypeNode.GetDeclaredType(this) ?? DocType.Infer(body);

            if (_states is not null)
            {
                DocumentMode mode = documentType?.Mode ?? DocumentMode.NonTerse;

                foreach (object entry in _states.Values)
                    if (entry is IParserCompletion completion)
                        completion.Complete(mode, Diagnostics);
            }

            if (Diagnostics.HasErrors)
            {
                result = null;
                return false;
            }

            result = new Document(_source.Usings, body, documentType);
            return true;
        }

        /// <summary>
        /// Reports a missing token and unwinds to the nearest recovery boundary.
        /// </summary>
        [DoesNotReturn]
        public void Expected<TToken>(Token? owner = null) where TToken : Token
        {
            // The lexer has already reported ErrorToken, so recovery must not
            // add a duplicate diagnostic.
            if (Current is not ErrorToken)
            {
                Token? token = Current ?? _tokens.Previous ?? owner;

                Diagnostics.AddParserError
                (
                    DiagnosticCode.ExpectedToken,
                    string.Format
                    (
                        Resources.Culture,
                        Resources.Token_Expected,
                        typeof(TToken).Name
                    ),
                    Current?.SourceSpan.Start ?? token?.SourceSpan.End,
                    token?.SourceSpan.Document ?? owner?.SourceSpan.Document
                );
            }

            throw new RecoveryException();
        }

        /// <summary>
        /// Reports an unexpected token, or recognizes upstream damage, and unwinds for recovery.
        /// </summary>
        [DoesNotReturn]
        public void Unexpected(Token token)
        {
            // The lexer has already reported ErrorToken, so recovery must not
            // add a duplicate diagnostic.
            if (token is not ErrorToken)
                Diagnostics.AddParserError
                (
                    DiagnosticCode.UnexpectedToken,
                    string.Format
                    (
                        Resources.Culture,
                        Resources.Parser_UnexpectedToken,
                        token.GetType().Name
                    ),
                    token.SourceSpan.Start,
                    token.SourceSpan.Document
                );

            throw new RecoveryException();
        }
    }
}
