/********************************************************************************
* OutputLowerer.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers text and output containers.
    /// </summary>
    internal sealed class OutputLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private const string c_contentWriteAnnotation = "Pug.ASTLowerer.OutputLowerer.ContentWrite";

        /// <summary>
        /// Lowers the contained nodes in order without creating a wrapper statement.
        /// </summary>
        private void Lower(OutputNode node, LoweringContext context, IList<StatementSyntax> output) =>
            context.Lower(node.Content, output);

        /// <summary>
        /// Creates an <see cref="ExpressionStatementSyntax"/> that invokes
        /// <c>global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, ...)</c>, or appends the content
        /// argument to the immediately preceding generated invocation.
        /// </summary>
        private void Lower(TextNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            // Convert one parser node to one WriteContent argument:
            //   Text                 -> ContentItem.Escaped("Text")
            //   #{expression}        -> ContentItem.Escaped(expression)
            //   !{trustedMarkup}     -> ContentItem.Trusted(trustedMarkup)
            ExpressionSyntax content = InvocationExpression
            (
                MemberAccessExpression
                (
                    SyntaxKind.SimpleMemberAccessExpression,
                    CreateType<ContentItem>(context),
                    IdentifierName(node.MustEscape ? nameof(ContentItem.Escaped) : nameof(ContentItem.Trusted))
                ),
                ArgumentList
                (
                    SingletonSeparatedList
                    (
                        Argument(node.Expression)
                    )
                )
            );

            int lastIndex = output.Count - 1;

            // LoweringContext dispatches the nodes in "Text #{expression}" separately. The first node creates:
            //   HtmlWriterExtensions.WriteContent(htmlWriter, ContentItem.Escaped("Text "));
            // The second node extends that generated statement to:
            //   HtmlWriterExtensions.WriteContent(htmlWriter, ContentItem.Escaped("Text "), ContentItem.Escaped(expression));
            // Only annotated statements are extended, so an identical call originating from CodeNode remains intact.
            if (lastIndex >= 0 && output[lastIndex] is ExpressionStatementSyntax statement && statement.HasAnnotations(c_contentWriteAnnotation) && statement.Expression is InvocationExpressionSyntax invocation)
            {
                output[lastIndex] = statement.WithExpression
                (
                    invocation.WithArgumentList
                    (
                        invocation.ArgumentList.AddArguments
                        (
                            Argument(content)
                        )
                    )
                );
                return;
            }

            // No adjacent generated call exists, so create and annotate a new statement:
            //   HtmlWriterExtensions.WriteContent(htmlWriter, content);
            output.Add
            (
                ExpressionStatement
                (
                    InvocationExpression
                    (
                        MemberAccessExpression
                        (
                            SyntaxKind.SimpleMemberAccessExpression,
                            CreateType(context, typeof(HtmlWriterExtensions)),
                            IdentifierName(nameof(HtmlWriterExtensions.WriteContent))
                        ),
                        ArgumentList
                        (
                            SeparatedList
                            ([
                                Argument(context.HtmlWriter),
                                Argument(content)
                            ])
                        )
                    )
                )
                .WithAdditionalAnnotations(new SyntaxAnnotation(c_contentWriteAnnotation))
            );
        }
        #endregion

        /// <summary>
        /// Creates an output lowerer.
        /// </summary>
        public OutputLowerer()
        {
        }

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules
            .Register<OutputNode>(Lower)
            .Register<TextNode>(Lower);
    }
}
