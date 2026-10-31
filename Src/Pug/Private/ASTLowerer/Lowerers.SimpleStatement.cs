/********************************************************************************
* Lowerers.SimpleStatement.cs                                                   *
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
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers simple body-level statements.
    /// </summary>
    internal sealed class SimpleStatementLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private static ExpressionStatementSyntax CreateWriterCall(LoweringContext context, string method, params ExpressionSyntax[] arguments) => ExpressionStatement
        (
            InvocationExpression
            (
                MemberAccessExpression
                (
                    SyntaxKind.SimpleMemberAccessExpression,
                    context.HtmlWriter,
                    IdentifierName(method)
                ),
                ArgumentList
                (
                    SeparatedList
                    (
                        arguments.Select(static argument => Argument(argument))
                    )
                )
            )
        );

        /// <summary>
        /// Creates an <see cref="ExpressionStatementSyntax"/> that writes the document type declaration.
        /// </summary>
        private void Lower(DoctypeNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            // PUG's "doctype xml" requests an XML declaration, not a DOCTYPE named "xml".
            if (node.Type.Mode is DocumentMode.Xml)
            {
                output.Add
                (
                    CreateWriterCall
                    (
                        context,
                        nameof(HtmlWriter.WriteRaw),
                        CreateLiteral(context, "<?xml version=\"1.0\" encoding=\"utf-8\" ?>")
                    )
                );
                return;
            }

            // A non-terse type without public or system identifiers is a custom Pug declaration. XmlWriter validates
            // WriteDocType() names as XML names, so declarations containing arbitrary text must be emitted verbatim.
            if (node.Type is { Mode: DocumentMode.NonTerse, PublicId: null, SystemId: null })
            {
                output.Add
                (
                    CreateWriterCall
                    (
                        context,
                        nameof(HtmlWriter.WriteRaw),
                        CreateLiteral(context, string.Concat("<!DOCTYPE ", node.Type.Name, ">"))
                    )
                );
                return;
            }

            output.Add
            (
                CreateWriterCall
                (
                    context,
                    nameof(HtmlWriter.WriteDocType),
                    CreateLiteral(context, node.Type.Name),
                    CreateLiteral(context, node.Type.PublicId),
                    CreateLiteral(context, node.Type.SystemId),
                    CreateLiteral(context, default)
                )
            );
        }

        /// <summary>
        /// Creates an <see cref="ExpressionStatementSyntax"/> that invokes <c>__pug_htmlWriter.WriteComment(value)</c> for
        /// a rendered comment; a silent comment produces no statement.
        /// </summary>
        private void Lower(CommentNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            if (node.IsRendered)
                output.Add(CreateWriterCall(context, nameof(HtmlWriter.WriteComment), CreateLiteral(context, node.Value)));
        }

        /// <summary>
        /// Appends the parser-supplied C# statements in their original order without creating a wrapper statement.
        /// </summary>
        private void Lower(CodeNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            for (int index = 0; index < node.Statements.Count; index++)
                output.Add
                (
                    context.SetSourceMapping(node.Statements[index])
                );
        }

        /// <summary>
        /// Creates a <see cref="WhileStatementSyntax"/> whose block contains the recursively lowered body statements.
        /// </summary>
        private void Lower(WhileNode node, LoweringContext context, IList<StatementSyntax> output) => output.Add
        (
            WhileStatement
            (
                context.SetSourceMapping(node.Condition),
                context.LowerAsBlock(node.Body)
            )
        );
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules
            .Register<DoctypeNode>(Lower)
            .Register<CommentNode>(Lower)
            .Register<CodeNode>(Lower)
            .Register<WhileNode>(Lower);
    }
}
