/********************************************************************************
* Parser.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Composition;
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Identifies the lexer text mode consumed by an output sequence.
    /// </summary>
    internal enum TextMode
    {
        Inline,
        InterpolatedTag,
        Pipeless
    }

    /// <summary>
    /// Parses a composed token stream into the PUG document representation.
    /// </summary>
    internal sealed class Parser
    {
        #region Private
        private readonly ComposedTemplate _source;

        private readonly TokenCursor _tokens;

#if DEBUG
        internal
#else
        private
#endif
        Parser(ComposedTemplate source, CancellationToken cancellationToken = default)
        {
            _source = source;
            _tokens = new(source.Tokens!, cancellationToken);
        }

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
                DoctypeToken doctype => DoctypeNode.Parse(this, doctype),
                RenderedCommentToken comment => CommentNode.Parse(comment),
                SilentCommentToken comment => CommentNode.Parse(comment),
                UnbufferedCodeToken code => CodeNode.Parse(code),
                ConditionToken condition => ConditionalNode.Parse(this, condition),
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

            result = new Block(ParseNode());
            return true;
        }

        private bool TryConsumeIndent()
        {
            SkipNewlines();
            return _tokens.TryConsume<IndentToken>(out _);
        }

        private bool TryParseIndentedBlock(out Block result)
        {
            if (!TryConsumeIndent())
            {
                result = default!;
                return false;
            }

            result = ParseBlock();
            Consume<OutdentToken>();
            return true;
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
        /// Gets or sets the effective document type encountered during parsing.
        /// </summary>
        public DocType? DocumentType
        {
            get;
            set
            {
                if (field is not null)
                    throw new InvalidOperationException(Resources.Parser_DocumentTypeAlreadySet);

                field = value;
            }
        }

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
        /// Parses an ordered output sequence in the requested lexer text mode.
        /// </summary>
        public Block ParseTextBody(TextMode mode)
        {
            List<Node> content = [];

            while (HasCurrent)
            {
                switch (Current)
                {
                    case PipelessTextToken text when mode is TextMode.Pipeless:
                        Consume<PipelessTextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    case TagInterpolationTextToken text when mode is TextMode.InterpolatedTag:
                        Consume<TagInterpolationTextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    // Mode-specific text tokens derive from TextToken. Exclude them so a
                    // failed mode guard above cannot consume them as inline text.
                    case TextToken text when mode is TextMode.Inline && text is not (PipelessTextToken or TagInterpolationTextToken):
                        Consume<TextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    case TextInterpolationToken expression:
                        Consume<TextInterpolationToken>();
                        content.Add(TextNode.Parse(expression));
                        break;

                    case StartTagInterpolationToken start when mode is not TextMode.InterpolatedTag:
                        Consume<StartTagInterpolationToken>();
                        content.Add(ElementNode.ParseInterpolated(this, start));
                        break;

                    default:
                        goto Return;
                }
            }

        Return:
            return content.Count is 0 ? Block.Empty : new Block(content);
        }

        /// <summary>
        /// Tries to parse an inline block expansion or an indented body.
        /// </summary>
        public bool TryParseOptionalBody(out Block body) =>
            TryParseBlockExpansion(out body) || TryParseIndentedBlock(out body);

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
        /// Rejects failed composition before parsing its complete token stream.
        /// </summary>
        /// <param name="source">The composition result to validate and parse.</param>
        /// <param name="cancellationToken">A token that can cancel parsing.</param>
        /// <exception cref="SourceException">Composition or parsing reports source errors.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public static Document Parse(ComposedTemplate source, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!source.IsValid)
                throw SourceException.FromDiagnostics(source.Diagnostics);

            return new Parser(source, cancellationToken).Parse();
        }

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

            // Match PugJS by inferring HTML mode only from a static root tag. Dynamic tag values are deliberately
            // ignored when selecting the rendering mode.
            if
            (
                DocumentType is null &&
                body.Nodes.Count > 0 &&
                body.Nodes[0] is ElementNode element &&
                element.Name.Syntax is LiteralExpressionSyntax name &&
                name.Token.ValueText is "html"
            )
                DocumentType = DocType.Html;

            return new Document(_source.Usings, body, DocumentType);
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
                location = current.SourceSpan.Start;
            }
            else
            {
                token = _tokens.Previous ?? owner;
                location = token?.SourceSpan.End ?? default;
            }

            throw new SourceException
            (
                SourceDiagnosticOrigin.Parser,
                string.Format(Resources.Culture, Resources.Token_Expected, typeof(TToken).Name),
                location,
                token?.SourceSpan.Document ?? owner?.SourceSpan.Document
            );
        }

        /// <summary>
        /// Creates an exception for an unexpected token.
        /// </summary>
        [DoesNotReturn]
        public void Unexpected(Token token) => throw new SourceException
        (
            SourceDiagnosticOrigin.Parser,
            string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, token.GetType().Name),
            token.SourceSpan.Start,
            token.SourceSpan.Document
        );
    }
}
