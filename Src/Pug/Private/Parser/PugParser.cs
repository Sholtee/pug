/********************************************************************************
* PugParser.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Parses a composed token stream into the PUG document representation.
    /// </summary>
    internal sealed class PugParser(TemplateTokenReader source)
    {
        #region Private
        private readonly TokenCursor _tokens = new(source);

        private PugBlock ParseBlock()
        {
            List<PugNode> nodes = [];

            SkipNewlines();

            while (_tokens.HasCurrent && _tokens.Current is not (OutdentToken or EosToken))
            {
                nodes.Add(ParseNode());
                SkipNewlines();
            }

            return nodes.Count is 0 ? PugBlock.Empty : new PugBlock(nodes);
        }

        private PugNode ParseNode()
        {
            Token token = _tokens.Consume();

            PugNode? result = token switch
            {
                TagToken or DynamicTagToken or ClassToken or IdToken => PugElementNode.Parse(this, token),
                PipeToken pipe => PugOutputNode.Parse(this, pipe),
                DoctypeToken doctype => PugDoctypeNode.Parse(doctype),
                RenderedCommentToken comment => PugCommentNode.Parse(comment),
                SilentCommentToken comment => PugCommentNode.Parse(comment),
                UnbufferedCodeToken code => PugCodeNode.Parse(code),
                IfToken condition => PugConditionalNode.Parse(this, condition),
                EachToken each => PugEachNode.Parse(this, each),
                WhileToken @while => PugWhileNode.Parse(this, @while),
                CaseToken @case => PugCaseNode.Parse(this, @case),
                MixinToken mixin => PugMixinDeclarationNode.Parse(this, mixin),
                CallToken call => PugMixinCallNode.Parse(this, call),
                MixinBlockToken block => PugMixinBlockNode.Parse(block),
                FilterToken filter => PugFilterNode.Parse(this, filter),
                _ => null
            };

            if (result is null)
                Unexpected(token);

            return result;
        }

        private bool TryParseBlockExpansion(out PugBlock result)
        {
            if (!_tokens.TryConsume<ColonToken>(out _))
            {
                result = default!;
                return false;
            }

            result = new PugBlock([ParseNode()]);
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
        /// Gets the token at the current parser position.
        /// </summary>
        public Token Current => _tokens.Current;

        /// <summary>
        /// Gets a value indicating whether the parser is positioned on a token.
        /// </summary>
        public bool HasCurrent => _tokens.HasCurrent;

        /// <summary>
        /// Consumes the current token when it has the requested type.
        /// </summary>
        public bool TryConsume<TToken>(out TToken token) where TToken : Token => _tokens.TryConsume(out token);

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
            while (_tokens.TryConsume<NewlineToken>(out _))
            {
            }
        }

        /// <summary>
        /// Tries to parse an inline block expansion or an indented body.
        /// </summary>
        public bool TryParseOptionalBody(out PugBlock body) =>
            TryParseBlockExpansion(out body) || TryParseIndentedBody(ParseBlock, out body);

        /// <summary>
        /// Parses an optional inline block expansion or indented body.
        /// </summary>
        public PugBlock ParseOptionalBody() =>
            TryParseOptionalBody(out PugBlock block) ? block : PugBlock.Empty;

        /// <summary>
        /// Parses a required inline block expansion or indented body.
        /// </summary>
        public PugBlock ParseRequiredBody(Token owner)
        {
            if (!TryParseOptionalBody(out PugBlock result))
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
        public PugDocument Parse()
        {
            _tokens.MoveNext();

            PugBlock body = ParseBlock();
            Consume<EosToken>();

            if (_tokens.HasCurrent)
                Unexpected(_tokens.Current);

            return new PugDocument([.. source.Usings], body);
        }

        /// <summary>
        /// Creates an exception when an expected token is missing.
        /// </summary>
        [DoesNotReturn]
        public void Expected<TToken>(Token? owner = null) where TToken : Token
        {
            Token? token;
            SourceLocation location;

            if (_tokens.HasCurrent)
            {
                token = _tokens.Current;
                location = token.Start;
            }
            else
            {
                token = _tokens.Previous ?? owner;
                location = token?.End ?? default;
            }

            throw new SourceException
            (
                string.Format(Resources.Culture, Resources.PugParser_ExpectedToken, typeof(TToken).Name),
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
            string.Format(Resources.Culture, Resources.PugParser_UnexpectedToken, token.GetType().Name),
            token.Start,
            token.Document
        );
    }
}
