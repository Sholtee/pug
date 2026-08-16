/********************************************************************************
* Nodes.Element.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Base type for an element name.
    /// </summary>
    internal abstract record ElementName;

    /// <summary>
    /// Represents a statically named element.
    /// </summary>
    internal sealed record StaticElementName(string Value) : ElementName;

    /// <summary>
    /// Represents an element whose name is evaluated at render time.
    /// </summary>
    internal sealed record DynamicElementName(ExpressionSyntax Expression) : ElementName;

    /// <summary>
    /// Base type for a PUG attribute value.
    /// </summary>
    internal abstract record AttributeValue;

    /// <summary>
    /// Represents a static shorthand attribute value.
    /// </summary>
    internal sealed record StaticAttributeValue(string Value) : AttributeValue;

    /// <summary>
    /// Represents an attribute value evaluated at render time.
    /// </summary>
    internal sealed record ExpressionAttributeValue(ExpressionSyntax Expression) : AttributeValue;

    /// <summary>
    /// Base type for an item in an element attribute list.
    /// </summary>
    internal abstract record ElementAttributeItem(SourceSpan Source);

    /// <summary>
    /// Represents one explicit or shorthand element attribute.
    /// </summary>
    internal sealed record ElementAttribute(SourceSpan Source, string Name, AttributeValue Value, bool MustEscape) : ElementAttributeItem(Source)
    {
        /// <summary>
        /// Parses a lexer attribute.
        /// </summary>
        public static ElementAttribute Parse(AttributeToken token) => new
        (
            SourceSpan.From(token),
            token.Name,
            new ExpressionAttributeValue(token.Expression),
            token.MustEscape
        );

        /// <summary>
        /// Parses a class shorthand.
        /// </summary>
        public static ElementAttribute Parse(ClassToken token) => new
        (
            SourceSpan.From(token),
            "class",
            new StaticAttributeValue(token.Value),
            false
        );

        /// <summary>
        /// Parses an identifier shorthand.
        /// </summary>
        public static ElementAttribute Parse(IdToken token) => new
        (
            SourceSpan.From(token),
            "id",
            new StaticAttributeValue(token.Value),
            false
        );
    }

    /// <summary>
    /// Represents an expression that expands an object into element attributes.
    /// </summary>
    internal sealed record ElementAttributeSpread(SourceSpan Source, ExpressionSyntax Expression) : ElementAttributeItem(Source)
    {
        /// <summary>
        /// Parses an attribute-spread token.
        /// </summary>
        public static ElementAttributeSpread Parse(AttributeSpreadToken token) => new
        (
            SourceSpan.From(token),
            token.Expression
        );
    }

    /// <summary>
    /// Represents a statically or dynamically named element.
    /// </summary>
    internal sealed record ElementNode
    (
        SourceSpan Source,
        ElementName Name,
        IReadOnlyList<ElementAttributeItem> Attributes,
        bool IsSelfClosing,
        Block Body
    ) : Node(Source)
    {
        #region Private
        private static ElementNode Parse(Parser parser, Token token, bool interpolated)
        {
            List<ElementAttributeItem> attributes = [];

            ElementName name = null!;
            bool hasId = false;

            switch (token)
            {
                case TagToken tag:
                    name = new StaticElementName(tag.Value);
                    break;

                case DynamicTagToken tag:
                    name = new DynamicElementName(tag.Expression);
                    break;

                case ClassToken @class:
                    attributes.Add(ElementAttribute.Parse(@class));
                    name = new StaticElementName("div");
                    break;

                case IdToken id:
                    attributes.Add(ElementAttribute.Parse(id));
                    name = new StaticElementName("div");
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
                                    if (attribute.Name is "id")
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
                        inlineBody = new Block([ExpressionNode.Parse(expression)]);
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
                        inlineBody = parser.TryConsume<StartPipelessTextToken>(out _)
                            ? OutputNode.ParseContent(parser, TextMode.Pipeless)
                            : Block.Empty;
                        goto Parsed;

                    // Tag interpolation deliberately supports only element-to-element
                    // nesting and never enters the normal statement grammar.
                    case ColonToken when interpolated:
                        parser.Consume<ColonToken>();
                        Token child = parser.Current;
                        parser.Consume<Token>();
                        inlineBody = new Block([Parse(parser, child, true)]);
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
