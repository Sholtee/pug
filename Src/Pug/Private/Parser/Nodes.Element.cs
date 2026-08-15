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
    internal abstract record PugElementName;

    /// <summary>
    /// Represents a statically named element.
    /// </summary>
    internal sealed record PugStaticElementName(string Value) : PugElementName;

    /// <summary>
    /// Represents an element whose name is evaluated at render time.
    /// </summary>
    internal sealed record PugDynamicElementName(ExpressionSyntax Expression) : PugElementName;

    /// <summary>
    /// Base type for a PUG attribute value.
    /// </summary>
    internal abstract record PugAttributeValue;

    /// <summary>
    /// Represents a static shorthand attribute value.
    /// </summary>
    internal sealed record PugStaticAttributeValue(string Value) : PugAttributeValue;

    /// <summary>
    /// Represents an attribute value evaluated at render time.
    /// </summary>
    internal sealed record PugExpressionAttributeValue(ExpressionSyntax Expression) : PugAttributeValue;

    /// <summary>
    /// Represents one explicit or shorthand element attribute.
    /// </summary>
    internal sealed record PugAttribute(PugSourceSpan Source, string Name, PugAttributeValue Value, bool MustEscape)
    {
        /// <summary>
        /// Parses a lexer attribute.
        /// </summary>
        public static PugAttribute Parse(AttributeToken token) => new
        (
            PugSourceSpan.From(token),
            token.Name,
            new PugExpressionAttributeValue(token.Expression),
            token.MustEscape
        );

        /// <summary>
        /// Parses a class shorthand.
        /// </summary>
        public static PugAttribute Parse(ClassToken token) => new
        (
            PugSourceSpan.From(token),
            "class",
            new PugStaticAttributeValue(token.Value),
            false
        );

        /// <summary>
        /// Parses an identifier shorthand.
        /// </summary>
        public static PugAttribute Parse(IdToken token) => new
        (
            PugSourceSpan.From(token),
            "id",
            new PugStaticAttributeValue(token.Value),
            false
        );
    }

    /// <summary>
    /// Represents an <c>&amp;attributes</c> expression.
    /// </summary>
    internal sealed record PugAdditionalAttributes(PugSourceSpan Source, ExpressionSyntax Expression)
    {
        /// <summary>
        /// Parses an additional-attributes token.
        /// </summary>
        public static PugAdditionalAttributes Parse(AndAttributesToken token) => new
        (
            PugSourceSpan.From(token),
            token.Expression
        );
    }

    /// <summary>
    /// Represents a statically or dynamically named element.
    /// </summary>
    internal sealed record PugElementNode
    (
        PugSourceSpan Source,
        PugElementName Name,
        IReadOnlyList<PugAttribute> Attributes,
        IReadOnlyList<PugAdditionalAttributes> AdditionalAttributes,
        bool IsSelfClosing,
        PugBlock Body
    ) : PugNode(Source)
    {
        #region Private
        private static PugElementNode Parse(PugParser parser, Token token, bool interpolated)
        {
            List<PugAttribute> attributes = [];
            List<PugAdditionalAttributes> additionalAttributes = [];

            PugElementName name = null!;

            switch (token)
            {
                case TagToken tag:
                    name = new PugStaticElementName(tag.Value);
                    break;

                case DynamicTagToken tag:
                    name = new PugDynamicElementName(tag.Expression);
                    break;

                case ClassToken @class:
                    attributes.Add(PugAttribute.Parse(@class));
                    name = new PugStaticElementName("div");
                    break;

                case IdToken id:
                    attributes.Add(PugAttribute.Parse(id));
                    name = new PugStaticElementName("div");
                    break;

                default:
                    parser.Unexpected(token);
                    break;
            }

            bool selfClosing = false;
            PugBlock? inlineBody = null;

            while (parser.HasCurrent)
            {
                switch (parser.Current)
                {
                    case ClassToken @class:
                        parser.Consume<ClassToken>();
                        attributes.Add(PugAttribute.Parse(@class));
                        break;

                    case IdToken id:
                        parser.Consume<IdToken>();
                        attributes.Add(PugAttribute.Parse(id));
                        break;

                    case StartAttributesToken:
                        parser.Consume<StartAttributesToken>();
                        while (parser.Current is AttributeToken attribute)
                        {
                            parser.Consume<AttributeToken>();
                            attributes.Add(PugAttribute.Parse(attribute));
                        }
                        parser.Consume<EndAttributesToken>();
                        break;

                    case AndAttributesToken additional:
                        parser.Consume<AndAttributesToken>();
                        additionalAttributes.Add(PugAdditionalAttributes.Parse(additional));
                        break;

                    case SlashToken:
                        parser.Consume<SlashToken>();
                        selfClosing = true;
                        goto Parsed;

                    case RenderedExpressionToken expression when !interpolated:
                        parser.Consume<RenderedExpressionToken>();
                        inlineBody = new PugBlock([PugExpressionNode.Parse(expression)]);
                        goto Parsed;

                    case StartTextToken:
                        parser.Consume<StartTextToken>();
                        inlineBody = PugOutputNode.ParseContent
                        (
                            parser,
                            interpolated ? PugTextMode.InterpolatedTag : PugTextMode.Inline
                        );
                        goto Parsed;

                    case DotToken when !interpolated:
                        parser.Consume<DotToken>();
                        inlineBody = parser.TryConsume<StartPipelessTextToken>(out _)
                            ? PugOutputNode.ParseContent(parser, PugTextMode.Pipeless)
                            : PugBlock.Empty;
                        goto Parsed;

                    // Tag interpolation deliberately supports only element-to-element
                    // nesting and never enters the normal statement grammar.
                    case ColonToken when interpolated:
                        parser.Consume<ColonToken>();
                        Token child = parser.Current;
                        parser.Consume<Token>();
                        inlineBody = new PugBlock([Parse(parser, child, true)]);
                        goto Parsed;

                    default:
                        goto Parsed;
                }
            }

        Parsed:
            return new PugElementNode
            (
                PugSourceSpan.From(token),
                name,
                attributes,
                additionalAttributes,
                selfClosing,
                // PugJS accepts an indented body after inline content, but the
                // combination is undocumented. Treat inline content as the complete
                // body unless it becomes part of the official language.
                inlineBody ?? (interpolated || selfClosing ? PugBlock.Empty : parser.ParseOptionalBody())
            );
        }
        #endregion

        /// <summary>
        /// Parses a regular element after its introducing token has been consumed.
        /// </summary>
        public static PugElementNode Parse(PugParser parser, Token token) => Parse(parser, token, false);

        /// <summary>
        /// Parses an element embedded in a text interpolation.
        /// </summary>
        public static PugElementNode ParseInterpolated(PugParser parser, StartTagInterpolationToken start)
        {
            if (!parser.HasCurrent)
                parser.Expected<TagToken>(start);

            Token token = parser.Current;
            parser.Consume<Token>();

            PugElementNode result = Parse(parser, token, true);
            parser.Consume<EndTagInterpolationToken>();
            return result;
        }
    }
}
