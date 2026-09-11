/********************************************************************************
* EachLowerer.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers value-only and key/value iteration with an optional empty-source body.
    /// </summary>
    internal sealed class EachLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private static InvocationExpressionSyntax CreateEachCall(EachNode node, LoweringContext context, params TypeSyntax[] typeArguments) => InvocationExpression
        (
            MemberAccessExpression
            (
                SyntaxKind.SimpleMemberAccessExpression,
                CreateType(context, typeof(IEnumerableExtensions)),
                GenericName
                (
                    Identifier(nameof(IEnumerableExtensions.Each)),
                    TypeArgumentList
                    (
                        SeparatedList(typeArguments)
                    )
                )
            ),
            ArgumentList
            (
                SingletonSeparatedList
                (
                    Argument(context.SetSourceMapping(node.Items))
                )
            )
        );

        private static LocalDeclarationStatementSyntax CreateBinding(VariableDeclarationSyntax declaration, string entryName, string propertyName)
        {
            VariableDeclaratorSyntax variable = declaration.Variables[0].WithInitializer
            (
                EqualsValueClause
                (
                    MemberAccessExpression
                    (
                        SyntaxKind.SimpleMemberAccessExpression,
                        IdentifierName(entryName),
                        IdentifierName(propertyName)
                    )
                )
            );

            return LocalDeclarationStatement
            (
                declaration.WithVariables
                (
                    SingletonSeparatedList(variable)
                )
            );
        }

        private void Lower(EachNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            string? hasValuesName = null;

            if (node.ElseBody is not null)
            {
                hasValuesName = context.Names.Allocate("hasValues");
                output.Add
                (
                    LocalDeclarationStatement
                    (
                        VariableDeclaration
                        (
                            CreateType(context, typeof(bool)),
                            SingletonSeparatedList
                            (
                                VariableDeclarator(hasValuesName).WithInitializer
                                (
                                    EqualsValueClause
                                    (
                                        LiteralExpression(SyntaxKind.FalseLiteralExpression)
                                    )
                                )
                            )
                        )
                    )
                );
            }

            List<StatementSyntax> body = [];

            if (hasValuesName is not null)
                body.Add
                (
                    ExpressionStatement
                    (
                        AssignmentExpression
                        (
                            SyntaxKind.SimpleAssignmentExpression,
                            IdentifierName(hasValuesName),
                            LiteralExpression(SyntaxKind.TrueLiteralExpression)
                        )
                    )
                );

            ForEachStatementSyntax loop;

            if (node.Key is { } key)
            {
                string entryName = context.Names.Allocate("entry");

                body.Add(CreateBinding(node.Value, entryName, nameof(KeyValuePair<int, int>.Value)));
                body.Add(CreateBinding(key, entryName, nameof(KeyValuePair<int, int>.Key)));
                context.Lower(node.Body, body);

                loop = ForEachStatement
                (
                    CreateType(context, typeof(KeyValuePair<,>), key.Type, node.Value.Type),
                    Identifier(entryName),
                    CreateEachCall(node, context, key.Type, node.Value.Type),
                    Block(body)
                );
            }
            else
            {
                context.Lower(node.Body, body);

                loop = ForEachStatement
                (
                    node.Value.Type,
                    node.Value.Variables[0].Identifier,
                    CreateEachCall(node, context, node.Value.Type),
                    Block(body)
                );
            }

            output.Add(loop);

            if (node.ElseBody is not null)
                output.Add
                (
                    IfStatement
                    (
                        PrefixUnaryExpression
                        (
                            SyntaxKind.LogicalNotExpression,
                            IdentifierName(hasValuesName!)
                        ),
                        context.LowerAsBlock(node.ElseBody)
                    )
                );
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<EachNode>(Lower);
    }
}
