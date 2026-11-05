/********************************************************************************
* Lowerers.Filter.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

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
        private void Lower(FilterNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            List<ArgumentSyntax> arguments =
            [
                Argument(context.HtmlWriter),
                Argument
                (
                    context.Options.AccessMember(nameof(RenderingOptions<object>.Filters))
                ),
                Argument
                (
                    CreateLiteral(context, node.Name)
                )
            ];

            if (node.Content.Nodes.Count > 0 || node.Arguments.Count > 0)
            {
                arguments.Add
                (
                    Argument
                    (
                        CreateArray
                        (
                            context,
                            typeof(object),
                            node.Content.Nodes.Select
                            (
                                content => context.SetSourceMapping(((TextNode) content).Expression)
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
                                    [CreateLiteral(context, argument.Name), context.SetSourceMapping(argument.Expression!)]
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
