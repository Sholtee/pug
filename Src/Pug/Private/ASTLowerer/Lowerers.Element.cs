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
    using Lexer;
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
            ExpressionSyntax
                sourceName = context.SetSourceMapping(node.Name),
                name = node.Name.Syntax.Kind() is SyntaxKind.StringLiteralExpression ? sourceName : InvocationExpression
                (
                    ParenthesizedExpression(sourceName).AccessMember
                    (
                        nameof(object.ToString)
                    )
                );

            output.Add
            (
                CreateCall(context.HtmlWriter, nameof(HtmlWriter.WriteStartElement), name)
            );

            if (node.Attributes.Count > 0)
            {
                // Preserve source order by creating one AttributeItem expression per parser item. Constructor shape
                // carries the item kind and escaping mode: valueless attributes pass only their name, escaped values
                // use the default overload, and trusted values append false.
                List<ExpressionSyntax>
                    attributes = new(node.Attributes.Count),
                    arguments = [];

                foreach (ElementAttributeItem attribute in node.Attributes)
                {
                    arguments.Clear();

                    (string? attributeName, CSharpSyntax<ExpressionSyntax>? expression, bool mustEscape) = attribute switch
                    {
                        ElementAttribute item => (item.Name, item.Expression, item.MustEscape),
                        ElementAttributeSpread spread => (null, spread.Expression, spread.MustEscape)
                    };

                    if (attributeName is not null)
                        arguments.Add
                        (
                            CreateLiteral(context, attributeName)
                        );

                    if (expression is not null)
                    {
                        arguments.Add
                        (
                            context.SetSourceMapping(expression)
                        );

                        if (!mustEscape)
                            arguments.Add
                            (
                                CreateLiteral(context, false)
                            );
                    }

                    attributes.Add
                    (
                        CreateObject(context, typeof(AttributeItem), arguments)
                    );
                }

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
