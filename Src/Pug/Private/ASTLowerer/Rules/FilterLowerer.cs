/********************************************************************************
* FilterLowerer.cs                                                              *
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
    /// Lowers named filter invocations and their evaluated body segments and arguments.
    /// </summary>
    internal sealed class FilterLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private static ArrayCreationExpressionSyntax CreateArray(TypeSyntax elementType, IEnumerable<ExpressionSyntax> elements) => ArrayCreationExpression
        (
            ArrayType
            (
                elementType,
                SingletonList
                (
                    ArrayRankSpecifier
                    (
                        SingletonSeparatedList<ExpressionSyntax>
                        (
                            OmittedArraySizeExpression()
                        )
                    )
                )
            ),
            InitializerExpression
            (
                SyntaxKind.ArrayInitializerExpression,
                SeparatedList(elements)
            )
        );

        private void Lower(FilterNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            List<ArgumentSyntax> arguments =
            [
                Argument(context.HtmlWriter),
                Argument
                (
                    MemberAccessExpression
                    (
                        SyntaxKind.SimpleMemberAccessExpression,
                        context.Options,
                        IdentifierName(nameof(Options<object>.Filters))
                    )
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
                            CreateType(context, typeof(object)),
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
                            CreateType(context, typeof(KeyValuePair<string, object>)),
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
                            MemberAccessExpression
                            (
                                SyntaxKind.SimpleMemberAccessExpression,
                                CreateType(context, typeof(FilterHelpers)),
                                IdentifierName(nameof(FilterHelpers.WriteAsync))
                            ),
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
