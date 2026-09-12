/********************************************************************************
* ElementLowerer.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Exceptions;
    using Parser;
    using Properties;
    using Runtime;

    /// <summary>
    /// Lowers elements and their ordered attribute items.
    /// </summary>
    internal sealed class ElementLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private static ExpressionStatementSyntax CreateCall(ExpressionSyntax target, string method, params IEnumerable<ExpressionSyntax> arguments) => ExpressionStatement
        (
            InvocationExpression
            (
                MemberAccessExpression
                (
                    SyntaxKind.SimpleMemberAccessExpression,
                    target,
                    IdentifierName(method)
                ),
                ArgumentList
                (
                    SeparatedList
                    (
                        arguments.Select(Argument)
                    )
                )
            )
        );

        private static bool HasMeaningfulContent(Block body) => body.Nodes.Any
        (
            static node =>
                node is not TextNode text ||
                text.Expression.Syntax is not LiteralExpressionSyntax literal ||
                literal.Kind() is not SyntaxKind.StringLiteralExpression ||
                !string.IsNullOrWhiteSpace(literal.Token.ValueText)
        );

        private static bool IsVoidElement(string? name) => name is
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

        private void Lower(ElementNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            string? staticName = node.Name.Syntax is LiteralExpressionSyntax literal && literal.Kind() is SyntaxKind.StringLiteralExpression
                ? literal.Token.ValueText
                : null;

            bool
                implicitVoid = context.DocumentMode is not DocumentMode.Xml && IsVoidElement(staticName),
                empty = node.IsSelfClosing || implicitVoid,
                terse = context.DocumentMode is DocumentMode.Html;

            if (implicitVoid && HasMeaningfulContent(node.Body))
                throw new SourceException
                (
                    string.Format(CultureInfo.InvariantCulture, Resources.ElementLowerer_SelfClosingContent, staticName),
                    node.Source.Start,
                    node.Source.Document
                );

            // __pug_htmlWriter.WriteStartElement("div"); or
            // __pug_htmlWriter.WriteStartElement((elementName).ToString());
            ExpressionSyntax
                sourceName = context.SetSourceMapping(node.Name),
                name = node.Name.Syntax.Kind() is SyntaxKind.StringLiteralExpression ? sourceName : InvocationExpression
                (
                    MemberAccessExpression
                    (
                        SyntaxKind.SimpleMemberAccessExpression,
                        ParenthesizedExpression(sourceName),
                        IdentifierName(nameof(object.ToString))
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

                    switch (attribute)
                    {
                        case ElementAttribute item:
                            arguments.Add
                            (
                                CreateLiteral(context, item.Name)
                            );

                            if (item.Expression is { } expression)
                            {
                                arguments.Add(context.SetSourceMapping(expression));

                                if (!item.MustEscape)
                                    arguments.Add(CreateLiteral(context, false));
                            }

                            break;

                        case ElementAttributeSpread spread:
                            // Spreads pass their dictionary expression and append false only for trusted values.
                            arguments.Add(context.SetSourceMapping(spread.Expression));

                            if (!spread.MustEscape)
                                arguments.Add(CreateLiteral(context, false));

                            break;

                        default:
                            Debug.Fail($"Unknown attribute type: {attribute.GetType().Name}");
                            break;
                    }

                    attributes.Add
                    (
                        CreateObject(context, typeof(AttributeItem), arguments)
                    );
                }

                // Call the extension as a fully qualified static method because generated documents do not import
                // Pug.Runtime:
                //   global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
                //       __pug_htmlWriter, false, new global::Pug.Runtime.AttributeItem(...), ...);
                attributes.Insert(0, context.HtmlWriter);
                attributes.Insert(1, CreateLiteral(context, terse));

                output.Add
                (
                    CreateCall
                    (
                        CreateType(context, typeof(HtmlWriterExtensions)),
                        nameof(HtmlWriterExtensions.WriteAttributes),
                        attributes
                    )
                );
            }

            // Emit non-empty bodies as blocks so generated C# indentation and lexical scope mirror the element tree.
            if (!empty && node.Body.Nodes.Count > 0)
                output.Add(context.LowerAsBlock(node.Body));

            if (empty)
            {
                output.Add
                (
                    CreateCall
                    (
                        context.HtmlWriter,
                        nameof(HtmlWriter.WriteEmptyElement),
                        CreateLiteral(context, terse && implicitVoid && !node.IsSelfClosing)
                    )
                );
            }
            else
            {
                output.Add
                (
                    CreateCall(context.HtmlWriter, nameof(HtmlWriter.WriteFullEndElement))
                );
            }
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<ElementNode>(Lower);
    }
}
