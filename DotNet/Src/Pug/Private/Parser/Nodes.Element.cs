/********************************************************************************
* Nodes.Element.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;
    using Properties;
    using Runtime;

    /// <summary>
    /// Base type for an item in an element attribute list.
    /// </summary>
    internal closed record ElementAttributeItem(SourceSpan Source, CSharpSyntax<ExpressionSyntax>? Expression, bool MustEscape);

    /// <summary>
    /// Represents one explicit or shorthand element attribute.
    /// </summary>
    internal sealed record ElementAttribute(SourceSpan Source, string Name, CSharpSyntax<ExpressionSyntax>? Expression, bool MustEscape) : ElementAttributeItem(Source, Expression, MustEscape)
    {
        private static CSharpSyntax<ExpressionSyntax> CreateTrueValue() => new
        (
            SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression),
            null
        );

        /// <summary>
        /// Parses an element attribute and reports an invalid name at its source token.
        /// </summary>
        public static ElementAttribute Parse(AttributeToken token, DiagnosticBag diagnostics)
        {
            if (!HtmlWriter.IsValidAttributeName(token.Name))
                diagnostics.AddParserError
                (
                    DiagnosticCode.InvalidAttributeName,
                    Resources.HtmlWriter_InvalidAttributeName,
                    token.SourceSpan.Start,
                    token.SourceSpan.Document
                );

            return new ElementAttribute
            (
                token.SourceSpan,
                token.Name,
                token.Expression == CSharpSyntax.Empty ? null : token.Expression,
                token.MustEscape
            );
        }

        /// <summary>
        /// Parses a lexer attribute as a filter argument, treating a missing value as <see langword="true"/>.
        /// </summary>
        public static ElementAttribute ParseFilterArgument(AttributeToken token) => new
        (
            token.SourceSpan,
            token.Name,
            token.Expression == CSharpSyntax.Empty ? CreateTrueValue() : token.Expression,
            token.MustEscape
        );

        /// <summary>
        /// Parses a class shorthand.
        /// </summary>
        public static ElementAttribute Parse(ClassToken token) => new
        (
            token.SourceSpan,
            "class",
            CSharpSyntax.FromStringLiteral(token.Value),
            false
        );

        /// <summary>
        /// Parses an identifier shorthand.
        /// </summary>
        public static ElementAttribute Parse(IdToken token) => new
        (
            token.SourceSpan,
            "id",
            CSharpSyntax.FromStringLiteral(token.Value),
            false
        );
    }

    /// <summary>
    /// Represents an expression that expands an object into element attributes.
    /// </summary>
    internal sealed record ElementAttributeSpread(SourceSpan Source, CSharpSyntax<ExpressionSyntax> Expression, bool MustEscape) : ElementAttributeItem(Source, Expression, MustEscape)
    {
        /// <summary>
        /// Parses an unquoted <c>@attributes</c> directive, which always requires a value.
        /// </summary>
        public static ElementAttributeSpread Parse(AttributeToken token, DiagnosticBag diagnostics)
        {
            if (token.Expression == CSharpSyntax.Empty)
                diagnostics.AddParserError
                (
                    DiagnosticCode.MissingKeywordValue,
                    string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, token.Name),
                    token.SourceSpan.Start,
                    token.SourceSpan.Document
                );

            return new ElementAttributeSpread(token.SourceSpan, token.Expression, token.MustEscape);
        }
    }

    /// <summary>
    /// Represents an element.
    /// </summary>
    internal sealed record ElementNode(SourceSpan Source, CSharpSyntax<ExpressionSyntax> Name, IReadOnlyList<ElementAttributeItem> Attributes, bool IsSelfClosing, Block Body) : TextBodyNode(Source)
    {
        #region Private
        /// <summary>
        /// Parses the element's closing slash or body and handles trailing lexer errors before optional block parsing.
        /// </summary>
        private static Block ParseBody(Parser parser, out bool selfClosing)
        {
            selfClosing = false;
            Block? inlineBody = null;

            switch (parser.Current)
            {
                case SlashToken:
                    parser.Consume<SlashToken>();
                    selfClosing = true;
                    break;

                case RenderedExpressionToken expression:
                    parser.Consume<RenderedExpressionToken>();
                    inlineBody = new Block
                    (
                        TextNode.Parse(expression)
                    );
                    break;

                case StartTextToken:
                    parser.Consume<StartTextToken>();
                    inlineBody = TextBodyNode.ParseBlock(parser);
                    break;

                case DotToken:
                    parser.Consume<DotToken>();
                    inlineBody = parser.TryConsume<StartPipelessTextToken>(out _) ? TextBodyNode.ParseBlock(parser) : Block.Empty;
                    break;
            }

            // Keep trailing lexer damage in the recognized element's recovery scope.
            if (parser.Current is ErrorToken error)
                parser.Unexpected(error);

            // PugJS accepts an indented body after inline content, but the
            // combination is undocumented. Treat inline content as the complete
            // body unless it becomes part of the official language.
            return inlineBody ?? (selfClosing ? Block.Empty : parser.ParseOptionalBody());
        }
        #endregion

        /// <summary>
        /// Parses an element after its introducing token has been consumed.
        /// </summary>
        public static ElementNode Parse(Parser parser, Token token)
        {
            const string
                c_divTag = "div",
                c_idAttr = "id";

            List<ElementAttributeItem> attributes = [];

            CSharpSyntax<ExpressionSyntax> name = null!;
            bool hasId = false;

            switch (token)
            {
                case TagToken tag:
                    name = CSharpSyntax.FromStringLiteral(tag.Value);
                    break;

                case DynamicTagToken tag:
                    name = tag.Expression;
                    break;

                case ClassToken @class:
                    attributes.Add
                    (
                        ElementAttribute.Parse(@class)
                    );
                    name = CSharpSyntax.FromStringLiteral(c_divTag);
                    break;

                case IdToken id:
                    RegisterId(id);
                    attributes.Add
                    (
                        ElementAttribute.Parse(id)
                    );
                    name = CSharpSyntax.FromStringLiteral(c_divTag);
                    break;

                default:
                    parser.Unexpected(token);
                    break;
            }

            while (true)
            {
                if (parser.TryConsume(out ClassToken? @class))
                {
                    attributes.Add
                    (
                        ElementAttribute.Parse(@class)
                    );
                    continue;
                }

                if (parser.Current is not IdToken id)
                    break;

                RegisterId(id);
                parser.Consume<IdToken>();
                attributes.Add
                (
                    ElementAttribute.Parse(id)
                );
            }

            if (parser.TryConsume<StartAttributesToken>(out _))
            {
                while (parser.Current is AttributeToken attribute)
                {
                    if (attribute.Name is c_idAttr)
                        RegisterId(attribute);

                    parser.Consume<AttributeToken>();
                    attributes.Add
                    (
                        attribute.IsSpread
                            ? ElementAttributeSpread.Parse(attribute, parser.Diagnostics)
                            : ElementAttribute.Parse(attribute, parser.Diagnostics)
                    );
                }

                parser.Consume<EndAttributesToken>();

                // An element can have only one parenthesized attribute list, and class and ID shorthand must come before it.
                if (parser.Current is (ClassToken or IdToken or StartAttributesToken) and Token modifier)
                    parser.Unexpected(modifier);
            }

            ElementNode result = new
            (
                token.SourceSpan,
                name,
                attributes,
                // Arguments are evaluated left to right, so ParseBody must assign selfClosing first.
                Body: ParseBody(parser, out bool selfClosing),
                IsSelfClosing: selfClosing
            );

            if (result.IsHtmlVoidElement && result.Body.HasMeaningfulContent && DoctypeNode.GetDeclaredType(parser)?.Mode is not DocumentMode.Xml)
                parser.Diagnostics.AddParserError
                (
                    DiagnosticCode.VoidElementContent,
                    string.Format
                    (
                        CultureInfo.InvariantCulture,
                        Resources.Parser_VoidElementContent,
                        result.StaticName
                    ),
                    result.Source.Start,
                    result.Source.Document
                );

            return result;

            void RegisterId(Token id)
            {
                if (hasId)
                    parser.Unexpected(id);

                hasId = true;
            }
        }

        /// <summary>
        /// Gets the tag name, or null for a dynamic tag.
        /// </summary>
        public string? StaticName =>
            // A static input tag has a synthesized name without a source span.
            // In #{"input"}, the span points to the "input" expression in the template.
            Name is { SourceSpan: null, Syntax: LiteralExpressionSyntax literal } &&
            literal.Kind() is SyntaxKind.StringLiteralExpression
                ? literal.Token.ValueText
                : null;

        /// <summary>
        /// Gets whether this element has a static HTML void tag name, independently of document mode or body content.
        /// </summary>
        public bool IsHtmlVoidElement =>
            StaticName is
                "area" or
                "base" or
                "br" or
                "col" or
                "embed" or
                "hr" or
                "img" or
                "input" or
                "link" or
                "meta" or
                "param" or
                "source" or
                "track" or
                "wbr";

        /// <summary>
        /// Parses an element embedded in a text interpolation.
        /// </summary>
        public static ElementNode ParseInterpolated(Parser parser, StartTagInterpolationToken start)
        {
            if (!parser.HasCurrent)
                parser.Expected<TagToken>(start);

            ElementNode result = Parse
            (
                parser,
                parser.Consume<Token>()
            );
            parser.Consume<EndTagInterpolationToken>();
            return result;
        }
    }
}
