/********************************************************************************
* Lowerers.Element.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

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
            {
                // Evaluate named attributes and spread operands in template order.
                List<ExpressionSyntax> attributes = new(node.Attributes.Count);

                foreach (ElementAttributeItem attribute in node.Attributes)
                    attributes.Add
                    (
                        attribute switch
                        {
                            ElementAttribute named => CreateObject
                            (
                                context,
                                typeof(AttributeItem),
                                named.Expression is not { } expression
                                    ? [CreateLiteral(context, named.Name)]
                                    :
                                    [
                                        CreateLiteral(context, named.Name),
                                        context.SetSourceMapping(expression),
                                        CreateLiteral(context, named.MustEscape)
                                    ]
                            ),
                            ElementAttributeSpread spread => InvocationExpression
                            (
                                CreateType(context, typeof(Spread)).AccessMember
                                (
                                    nameof(Spread.For)
                                ),
                                ArgumentList
                                (
                                    SeparatedList
                                    (
                                        [
                                            Argument
                                            (
                                                context.SetSourceMapping(spread.Expression!)
                                            ),
                                            Argument
                                            (
                                                CreateLiteral(context, spread.MustEscape)
                                            )
                                        ]
                                    )
                                )
                            )
                        }
                    );

                // Call the extension as a fully qualified static method because generated documents do not import
                // Pug.Runtime.

                output.Add
                (
                    CreateCall
                    (
                        CreateType(context, typeof(HtmlWriterExtensions)),
                        nameof(HtmlWriterExtensions.WriteAttributes),
                        context.HtmlWriter,
                        CreateLiteral(context, terse),
                        // An explicit array avoids requiring expanded collection params before C# 13.
                        CreateArray(context, typeof(AttributeItem), attributes)
                    )
                );
            }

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
