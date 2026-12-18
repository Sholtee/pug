/********************************************************************************
* Lowerers.Filter.cs                                                            *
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
    /// Lowers named filter invocations and their evaluated body segments and arguments.
    /// </summary>
    internal sealed class FilterLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        /// <summary>
        /// Passes text values directly to the filter and renders interpolated tags as HTML segments.
        /// </summary>
        private static ExpressionSyntax LowerContent(TextBodyNode content, LoweringContext context) => content switch
        {
            TextNode text => context.SetSourceMapping(text.Expression),
            ElementNode element => AwaitExpression
            (
                CreateInvocation
                (
                    CreateType(context, typeof(FilterHelpers)),
                    nameof(FilterHelpers.RenderAsync),
                    SimpleLambdaExpression
                    (
                        // The lambda parameter shadows the document writer so normal element lowering
                        // writes only to the filter's buffer, including for nested tags and awaited expressions.
                        Parameter(context.HtmlWriter.Identifier),
                        context.LowerAsBlock
                        (
                            new Block(element)
                        )
                    )
                    .WithAsyncKeyword
                    (
                        Token(SyntaxKind.AsyncKeyword)
                    ),
                    context.Options,
                    // A mixin parameter can shadow the template-visible cancellation local.
                    context.RenderRequest.AccessMember(nameof(RenderRequest<>.CancellationToken))
                )
            )
        };

        private void Lower(FilterNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            List<ArgumentSyntax> arguments =
            [
                Argument(context.HtmlWriter),
                Argument
                (
                    context.Options.AccessMember(nameof(RenderOptions.Filters))
                ),
                Argument
                (
                    CreateLiteral(context, node.Name)
                )
            ];

            if (node.Content.Count > 0 || node.Arguments.Count > 0)
            {
                arguments.Add
                (
                    Argument
                    (
                        CreateArray
                        (
                            context,
                            typeof(object),
                            node.Content.Select
                            (
                                content => LowerContent(content, context)
                            )
                        )
                    )
                );
                arguments.Add
                (
                    Argument
                    (
                        CreateArray
                        (
                            context,
                            typeof(KeyValuePair<string, object>),
                            node.Arguments.Select
                            (
                                argument => CreateObject
                                (
                                    context,
                                    typeof(KeyValuePair<string, object?>),
                                    [
                                        CreateLiteral(context, argument.Name),
                                        context.SetSourceMapping(argument.Expression!)
                                    ]
                                )
                            )
                        )
                    )
                );
            }

            output.Add
            (
                ExpressionStatement
                (
                    AwaitExpression
                    (
                        InvocationExpression
                        (
                            CreateType(context, typeof(FilterHelpers))
                                .AccessMember(nameof(FilterHelpers.WriteAsync)),
                            ArgumentList
                            (
                                SeparatedList(arguments)
                            )
                        )
                    )
                )
            );
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<FilterNode>(Lower);
    }
}
