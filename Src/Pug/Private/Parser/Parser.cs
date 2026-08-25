/********************************************************************************
* Parser.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;

namespace Pug.Parser
{
    using Composition;
    using Lexer;
    using Properties;

    /// <summary>
    /// Parses a composed token stream into the PUG document representation.
    /// </summary>
    internal sealed class Parser(TemplateTokenReader source)
    {
        #region Private
        private readonly TokenCursor _tokens = new(source);

        private Block ParseBlock()
        {
            List<Node> nodes = [];

            SkipNewlines();

            while (_tokens.HasCurrent && _tokens.Current is not (OutdentToken or EosToken))
            {
                nodes.Add(ParseNode());
                SkipNewlines();
            }

            return nodes.Count is 0 ? Block.Empty : new Block(nodes);
        }

        private Node ParseNode()
        {
            Token token = _tokens.Consume();

            Node? result = token switch
            {
                TagToken or DynamicTagToken or ClassToken or IdToken => ElementNode.Parse(this, token),
                PipeToken pipe => OutputNode.Parse(this, pipe),
                DoctypeToken doctype => DoctypeNode.Parse(doctype),
                RenderedCommentToken comment => CommentNode.Parse(comment),
                SilentCommentToken comment => CommentNode.Parse(comment),
                UnbufferedCodeToken code => CodeNode.Parse(code),
                IfToken condition => ConditionalNode.Parse(this, condition),
                EachToken each => EachNode.Parse(this, each),
                WhileToken @while => WhileNode.Parse(this, @while),
                CaseToken @case => CaseNode.Parse(this, @case),
                MixinToken mixin => MixinDeclarationNode.Parse(this, mixin),
                CallToken call => MixinCallNode.Parse(this, call),
                MixinBlockToken block => MixinBlockNode.Parse(block),
                FilterToken filter => FilterNode.Parse(this, filter),
                _ => null
            };

            if (result is null)
                Unexpected(token);

            return result;
        }

        private bool TryParseBlockExpansion(out Block result)
        {
            if (!_tokens.TryConsume<ColonToken>(out _))
            {
                result = default!;
                return false;
            }

            result = new Block([ParseNode()]);
            return true;
        }

        private bool TryParseIndentedBody<TResult>(Func<TResult> parse, out TResult result)
        {
            SkipNewlines();

            if (!_tokens.TryConsume<IndentToken>(out _))
            {
                result = default!;
                return false;
            }

            result = parse();
            Consume<OutdentToken>();
            return true;
        }

        private TResult ParseBody<TResult>(Token owner, Func<TResult> parse)
        {
            if (!TryParseIndentedBody(parse, out TResult result))
                Expected<IndentationToken>(owner);

            return result;
        }
        #endregion

        /// <summary>
        /// Gets the token at the current parser position, or <see langword="null"/> when the parser is not positioned on a token.
        /// </summary>
        public Token? Current => _tokens.Current;

        /// <summary>
        /// Gets a value indicating whether the parser is positioned on a token.
        /// </summary>
        public bool HasCurrent => _tokens.HasCurrent;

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
        /// Tries to parse an inline block expansion or an indented body.
        /// </summary>
        public bool TryParseOptionalBody(out Block body) =>
            TryParseBlockExpansion(out body) || TryParseIndentedBody(ParseBlock, out body);

        /// <summary>
        /// Parses an optional inline block expansion or indented body.
        /// </summary>
        public Block ParseOptionalBody() =>
            TryParseOptionalBody(out Block block) ? block : Block.Empty;

        /// <summary>
        /// Parses a required inline block expansion or indented body.
        /// </summary>
        public Block ParseRequiredBody(Token owner)
        {
            if (!TryParseOptionalBody(out Block result))
                Expected<IndentationToken>(owner);

            return result;
        }

        /// <summary>
        /// Parses construct-specific content enclosed by a required indentation pair.
        /// </summary>
        public TResult ParseRequiredBody<TResult>(Token owner, Func<TResult> parse) =>
            ParseBody(owner, parse);

        /// <summary>
        /// Parses the complete composed token stream.
        /// </summary>
        public Document Parse()
        {
            _tokens.MoveNext();

            Block body = ParseBlock();
            Consume<EosToken>();

            if (_tokens.Current is Token token)
                Unexpected(token);

            return new Document(source.Usings, body);
        }

        /// <summary>
        /// Creates an exception when an expected token is missing.
        /// </summary>
        [DoesNotReturn]
        public void Expected<TToken>(Token? owner = null) where TToken : Token
        {
            Token? token;
            SourceLocation location;

            if (_tokens.Current is Token current)
            {
                token = current;
                location = current.Start;
            }
            else
            {
                token = _tokens.Previous ?? owner;
                location = token?.End ?? default;
            }

            throw new SourceException
            (
                string.Format(Resources.Culture, Resources.Token_Expected, typeof(TToken).Name),
                location,
                token?.Document ?? owner?.Document
            );
        }

        /// <summary>
        /// Creates an exception for an unexpected token.
        /// </summary>
        [DoesNotReturn]
        public void Unexpected(Token token) => throw new SourceException
        (
            string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, token.GetType().Name),
            token.Start,
            token.Document
        );
    }
}
