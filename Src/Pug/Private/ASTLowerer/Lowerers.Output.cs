/********************************************************************************
* Lowerers.Output.cs                                                            *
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
    internal sealed class OutputLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private static readonly SyntaxAnnotation
            s_escapedContentWriteAnnotation = new($"{typeof(OutputLowerer).FullName}.EscapedContentWrite"),
            s_trustedContentWriteAnnotation = new($"{typeof(OutputLowerer).FullName}.TrustedContentWrite");

        /// <summary>
        /// Lowers the contained nodes in order without creating a wrapper statement.
        /// </summary>
        private void Lower(OutputNode node, LoweringContext context, IList<StatementSyntax> output) =>
            context.Lower(node.Content, output);

        /// <summary>
        /// Creates an <see cref="ExpressionStatementSyntax"/> that invokes
        /// <c>global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, ...)</c> or
        /// <c>global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, ...)</c>, or appends the
        /// content argument to the immediately preceding generated invocation with the same escaping mode.
        /// </summary>
        private void Lower(TextNode node, LoweringContext context, IList<StatementSyntax> output)
        {          
            ExpressionSyntax content = CastExpression
            (
                NullableType
                (
                    PredefinedType
                    (
                        Token(SyntaxKind.ObjectKeyword)
                    ),
                    Token(SyntaxKind.QuestionToken)
                ),
                // Parentheses keep the cast on the whole expression when generated C# is reparsed
                ParenthesizedExpression
                (
                    context.SetSourceMapping(node.Expression)
                )
            );

            SyntaxAnnotation annotation = node.MustEscape ? s_escapedContentWriteAnnotation : s_trustedContentWriteAnnotation;

            int lastIndex = output.Count - 1;

            // LoweringContext dispatches the nodes in "Text #{expression}" separately. The first node creates:
            //   HtmlWriterExtensions.WriteContent(__pug_htmlWriter, (object?) ("Text "));
            // The second node extends that generated statement to:
            //   HtmlWriterExtensions.WriteContent(__pug_htmlWriter, (object?) ("Text "), (object?) (expression));
            // Only generated statements with the same escaping mode are extended, so trusted content and identical
            // calls originating from CodeNode remain separate.
            if (lastIndex >= 0 && output[lastIndex] is ExpressionStatementSyntax statement && statement.HasAnnotation(annotation) && statement.Expression is InvocationExpressionSyntax invocation)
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
            //   HtmlWriterExtensions.WriteContent(__pug_htmlWriter, content); or
            //   HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, content);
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
                            IdentifierName(node.MustEscape ? nameof(HtmlWriterExtensions.WriteContent) : nameof(HtmlWriterExtensions.WriteTrustedContent))
                        ),
                        ArgumentList
                        (
                            SeparatedList
                            (
                                [
                                    Argument(context.HtmlWriter),
                                    Argument(content)
                                ]
                            )
                        )
                    )
                )
                .WithAdditionalAnnotations(annotation)
            );
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules
            .Register<OutputNode>(Lower)
            .Register<TextNode>(Lower);
    }
}
