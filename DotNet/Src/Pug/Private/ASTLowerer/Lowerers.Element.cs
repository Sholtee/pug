/********************************************************************************
* Lowerers.Element.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers elements and their ordered attribute items.
    /// </summary>
    internal sealed class ElementLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        /// <summary>
        /// Builds the writer call that evaluates attribute factories in template order.
        /// </summary>
        private static ExpressionStatementSyntax LowerAttributes(IReadOnlyList<ElementAttributeItem> attributes, LoweringContext context, bool terse)
        {
            TypeSyntax attributeFactory = CreateType(context, typeof(Attribute));

            ExpressionSyntax flags = CreateType(context, typeof(AttributeWritingFlags)).AccessMember
            (
                terse ? nameof(AttributeWritingFlags.Terse) : nameof(AttributeWritingFlags.None)
            );

            return CreateCall
            (
                CreateType(context, typeof(HtmlWriterExtensions)),
                nameof(HtmlWriterExtensions.WriteAttributes),
                context.HtmlWriter,
                flags,
                CreateArray
                (
                    context,
                    typeof(AttributeItem),
                    attributes.Select(LowerAttribute)
                )
            );

            ExpressionSyntax LowerAttribute(ElementAttributeItem attribute) => attribute switch
            {
                ElementAttribute { Expression: { } expression } named => CreateInvocation
                (
                    attributeFactory,
                    nameof(Attribute.Item),
                    CreateLiteral(context, named.Name),
                    context.SetSourceMapping(expression),
                    CreateLiteral(context, named.MustEscape)
                ),
                ElementAttribute named => CreateInvocation
                (
                    attributeFactory,
                    nameof(Attribute.Item),
                    CreateLiteral(context, named.Name)
                ),
                ElementAttributeSpread spread => CreateInvocation
                (
                    attributeFactory,
                    nameof(Attribute.Spread),
                    context.SetSourceMapping(spread.Expression!),
                    CreateLiteral(context, spread.MustEscape)
                )
            };
        }

        private void Lower(ElementNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            bool
                implicitVoid = context.DocumentMode is not DocumentMode.Xml && node.IsHtmlVoidElement,
                empty = node.IsSelfClosing || implicitVoid,
                terse = context.DocumentMode is DocumentMode.Html;

            // __pug_htmlWriter.WriteStartElement("div"); or
            // __pug_htmlWriter.WriteStartElement((elementName).ToString());
            ExpressionSyntax name = node.Name.Syntax.Kind() is SyntaxKind.StringLiteralExpression
                ? context.SetSourceMapping(node.Name)
                : context.SetSourceMapping
                (
                    node.Name,
                    static expression => InvocationExpression
                    (
                        ParenthesizedExpression(expression).AccessMember
                        (
                            nameof(object.ToString)
                        )
                    )
                );

            output.Add
            (
                CreateCall(context.HtmlWriter, nameof(HtmlWriter.WriteStartElement), name)
            );

            if (node.Attributes.Count > 0)
                output.Add
                (
                    LowerAttributes(node.Attributes, context, terse)
                );

            // Emit non-empty bodies as blocks so generated C# indentation and lexical scope mirror the element tree.
            if (!empty && node.Body.Nodes.Count > 0)
                output.Add
                (
                    context.LowerAsBlock(node.Body)
                );

            output.Add
            (
                empty
                    ? CreateCall
                    (
                        context.HtmlWriter,
                        nameof(HtmlWriter.WriteEmptyElement),
                        CreateLiteral(context, terse && implicitVoid && !node.IsSelfClosing)
                    )
                    : CreateCall
                    (
                        context.HtmlWriter,
                        nameof(HtmlWriter.WriteFullEndElement)
                    )
            );

        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<ElementNode>(Lower);
    }
}
