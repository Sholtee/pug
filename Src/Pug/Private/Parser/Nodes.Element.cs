/********************************************************************************
* Nodes.Element.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Base type for an item in an element attribute list.
    /// </summary>
    internal abstract record ElementAttributeItem(SourceSpan Source, ExpressionSyntax Expression);

    /// <summary>
    /// Represents one explicit or shorthand element attribute.
    /// </summary>
    internal sealed record ElementAttribute(SourceSpan Source, string Name, ExpressionSyntax Expression, bool MustEscape) : ElementAttributeItem(Source, Expression)
    {
        private static ExpressionSyntax CreateStaticValue(string value) => SyntaxFactory.LiteralExpression
        (
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(value)
        );

        /// <summary>
        /// Gets a value indicating whether the attribute has an explicit value.
        /// </summary>
        internal bool HasValue => Expression is not null;

        /// <summary>
        /// Parses a lexer attribute.
        /// </summary>
        public static ElementAttribute Parse(AttributeToken token) => new
        (
            SourceSpan.From(token),
            token.Name,
            token.Expression,
            token.MustEscape
        );

        /// <summary>
        /// Parses a lexer attribute as a filter argument, treating a missing value as <see langword="true"/>.
        /// </summary>
        public static ElementAttribute ParseFilterArgument(AttributeToken token) => new
        (
            SourceSpan.From(token),
            token.Name,
            token.Expression ?? SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression),
            token.MustEscape
        );

        /// <summary>
        /// Parses a class shorthand.
        /// </summary>
        public static ElementAttribute Parse(ClassToken token) => new
        (
            SourceSpan.From(token),
            "class",
            CreateStaticValue(token.Value),
            false
        );

        /// <summary>
        /// Parses an identifier shorthand.
        /// </summary>
        public static ElementAttribute Parse(IdToken token) => new
        (
            SourceSpan.From(token),
            "id",
            CreateStaticValue(token.Value),
            false
        );
    }

    /// <summary>
    /// Represents an expression that expands an object into element attributes.
    /// </summary>
    internal sealed record ElementAttributeSpread(SourceSpan Source, ExpressionSyntax Expression, bool MustEscape) : ElementAttributeItem(Source, Expression)
    {
        /// <summary>
        /// Parses an attribute-spread token.
        /// </summary>
        public static ElementAttributeSpread Parse(AttributeSpreadToken token) => new
        (
            SourceSpan.From(token),
            token.Expression,
            token.MustEscape
        );
    }

    /// <summary>
    /// Represents an element.
    /// </summary>
    internal sealed record ElementNode(SourceSpan Source, ExpressionSyntax Name, IReadOnlyList<ElementAttributeItem> Attributes, bool IsSelfClosing, Block Body) : Node(Source)
    {
        #region Private
        private static ExpressionSyntax CreateStaticName(string value) => SyntaxFactory.LiteralExpression
        (
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(value)
        );

        private static ElementNode Parse(Parser parser, Token token, bool interpolated)
        {
            const string 
                c_divTag = "div",
                c_idAttr = "id";

            List<ElementAttributeItem> attributes = [];

            ExpressionSyntax name = null!;
            bool hasId = false;

            switch (token)
            {
                case TagToken tag:
                    name = CreateStaticName(tag.Value);
                    break;

                case DynamicTagToken tag:
                    name = tag.Expression;
                    break;

                case ClassToken @class:
                    attributes.Add(ElementAttribute.Parse(@class));
                    name = CreateStaticName(c_divTag);
                    break;

                case IdToken id:
                    attributes.Add(ElementAttribute.Parse(id));
                    name = CreateStaticName(c_divTag);
                    hasId = true;
                    break;

                default:
                    parser.Unexpected(token);
                    break;
            }

            bool selfClosing = false;
            Block? inlineBody = null;

            while (parser.HasCurrent)
            {
                switch (parser.Current)
                {
                    case ClassToken @class:
                        parser.Consume<ClassToken>();
                        attributes.Add(ElementAttribute.Parse(@class));
                        break;

                    case IdToken id:
                        if (hasId)
                            parser.Unexpected(id);

                        parser.Consume<IdToken>();
                        attributes.Add(ElementAttribute.Parse(id));
                        hasId = true;
                        break;

                    case StartAttributesToken:
                        parser.Consume<StartAttributesToken>();
                        while (parser.Current is AttributeToken or AttributeSpreadToken)
                        {
                            switch (parser.Current)
                            {
                                case AttributeToken attribute:
                                    if (attribute.Name is c_idAttr)
                                    {
                                        if (hasId)
                                            parser.Unexpected(attribute);

                                        hasId = true;
                                    }

                                    parser.Consume<AttributeToken>();
                                    attributes.Add(ElementAttribute.Parse(attribute));
                                    break;

                                case AttributeSpreadToken spread:
                                    parser.Consume<AttributeSpreadToken>();
                                    attributes.Add(ElementAttributeSpread.Parse(spread));
                                    break;
                            }
                        }
                        parser.Consume<EndAttributesToken>();
                        break;

                    case SlashToken:
                        parser.Consume<SlashToken>();
                        selfClosing = true;
                        goto Parsed;

                    case RenderedExpressionToken expression when !interpolated:
                        parser.Consume<RenderedExpressionToken>();
                        inlineBody = new Block(TextNode.Parse(expression));
                        goto Parsed;

                    case StartTextToken:
                        parser.Consume<StartTextToken>();
                        inlineBody = OutputNode.ParseContent
                        (
                            parser,
                            interpolated ? TextMode.InterpolatedTag : TextMode.Inline
                        );
                        goto Parsed;

                    case DotToken when !interpolated:
                        parser.Consume<DotToken>();
                        inlineBody = parser.TryConsume<StartPipelessTextToken>(out _) ? OutputNode.ParseContent(parser, TextMode.Pipeless) : Block.Empty;
                        goto Parsed;

                    // Tag interpolation deliberately supports only element-to-element
                    // nesting and never enters the normal statement grammar.
                    case ColonToken when interpolated:
                        parser.Consume<ColonToken>();
                        Token child = parser.Current;
                        parser.Consume<Token>();
                        inlineBody = new Block(Parse(parser, child, true));
                        goto Parsed;

                    default:
                        goto Parsed;
                }
            }

        Parsed:
            return new ElementNode
            (
                SourceSpan.From(token),
                name,
                attributes,
                selfClosing,
                // PugJS accepts an indented body after inline content, but the
                // combination is undocumented. Treat inline content as the complete
                // body unless it becomes part of the official language.
                inlineBody ?? (interpolated || selfClosing ? Block.Empty : parser.ParseOptionalBody())
            );
        }
        #endregion

        /// <summary>
        /// Parses a regular element after its introducing token has been consumed.
        /// </summary>
        public static ElementNode Parse(Parser parser, Token token) => Parse(parser, token, false);

        /// <summary>
        /// Parses an element embedded in a text interpolation.
        /// </summary>
        public static ElementNode ParseInterpolated(Parser parser, StartTagInterpolationToken start)
        {
            if (!parser.HasCurrent)
                parser.Expected<TagToken>(start);

            Token token = parser.Current;
            parser.Consume<Token>();

            ElementNode result = Parse(parser, token, true);
            parser.Consume<EndTagInterpolationToken>();
            return result;
        }
    }
}
