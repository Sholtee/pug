/********************************************************************************
* Lowerers.Output.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        /// content value to the immediately preceding generated invocation's array with the same escaping mode.
        /// </summary>
        private void Lower(TextNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            ExpressionSyntax content = context.SetSourceMapping
            (
                node.Expression,
                static expression => CastExpression
                (
                    NullableType
                    (
                        PredefinedType
                        (
                            Token(SyntaxKind.ObjectKeyword)
                        )
                    ),
                    // Parentheses keep the cast on the whole expression when generated C# is reparsed.
                    ParenthesizedExpression(expression)
                )
            );

            SyntaxAnnotation annotation = node.MustEscape ? s_escapedContentWriteAnnotation : s_trustedContentWriteAnnotation;

            // Reuse values only from an adjacent generated write with the same escaping mode.
            // Calls originating from CodeNode remain separate even when their syntax matches.
            if
            (
                output.Count > 0 &&
                output[^1] is ExpressionStatementSyntax statement &&
                statement.HasAnnotation(annotation) &&
                statement.Expression is InvocationExpressionSyntax invocation &&
                invocation.ArgumentList.Arguments[1].Expression is ArrayCreationExpressionSyntax arrayCreation
            )
                output[^1] = CreateWriteCall
                (
                    arrayCreation.Initializer!.Expressions.Add(content)
                );
            else
                output.Add
                (
                    CreateWriteCall(content)
                );

            ExpressionStatementSyntax CreateWriteCall(params IEnumerable<ExpressionSyntax> values) => CreateCall
            (
                CreateType(context, typeof(HtmlWriterExtensions)),
                node.MustEscape ? nameof(HtmlWriterExtensions.WriteContent) : nameof(HtmlWriterExtensions.WriteTrustedContent),
                context.HtmlWriter,
                // Explicit arrays preserve calls from consumers before C# 13, which cannot expand collection params.
                CreateArray(context, typeof(object), values)
            )
            .WithAdditionalAnnotations(annotation);
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules
            .Register<OutputNode>(Lower)
            .Register<TextNode>(Lower);
    }
}
