/********************************************************************************
* Lowerers.Each.cs                                                              *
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
    using CodeAnalysis;
    using Lexer;
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers value-only and key/value iteration with an optional empty-source body.
    /// </summary>
    internal sealed class EachLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        /// <summary>
        /// Maps only the type at the variable declaration, leaving repeated helper types suppressed.
        /// </summary>
        private static TypeSyntax MapIterationType(CSharpSyntax<ParameterSyntax> variable, LoweringContext context)
        {
            TypeSyntax type = variable.Syntax.Type!;

            return variable.SourceSpan is not { } span ? type : context.SetSourceMapping
            (
                type.WithoutTrailingTrivia(),
                // The lexer requires a single-line declaration beginning with the type.
                span with
                {
                    End = new SourceLocation
                    (
                        span.Start.Line,
                        span.Start.Column + type.Span.Length
                    )
                }
            );
        }

        private static InvocationExpressionSyntax CreateEachCall(EachNode node, LoweringContext context, params TypeSyntax[] typeArguments) => InvocationExpression
        (
            CreateType(context, typeof(IEnumerableExtensions))
                .AccessMember
                (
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

        private void Lower(EachNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            List<StatementSyntax> body = [];
            string? hasValuesName = null;

            if (node.ElseBody is not null)
            {
                hasValuesName = context.Names.Allocate("hasValues");
                output.Add
                (
                    CreateLocal
                    (
                        CreateType(context, typeof(bool)),
                        Identifier(hasValuesName),
                        LiteralExpression(SyntaxKind.FalseLiteralExpression)
                    )
                );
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
            }

            TypeSyntax valueType = node.Value.Syntax.Type!;
            ForEachStatementSyntax loop;

            if (node.Key is { } key)
            {
                string entryName = context.Names.Allocate("entry");
                TypeSyntax keyType = key.Syntax.Type!;

                AddBinding
                (
                    node.Value,
                    nameof(KeyValuePair<int, int>.Value)
                );
                AddBinding
                (
                    key,
                    nameof(KeyValuePair<int, int>.Key)
                );
                context.Lower(node.Body, body);

                loop = ForEachStatement
                (
                    CreateType(context, typeof(KeyValuePair<,>), keyType, valueType),
                    Identifier(entryName),
                    CreateEachCall(node, context, keyType, valueType),
                    Block(body)
                );

                void AddBinding(CSharpSyntax<ParameterSyntax> variable, string property) => body.Add
                (
                    CreateLocal
                    (
                        MapIterationType(variable, context),
                        variable.Syntax.Identifier,
                        IdentifierName(entryName).AccessMember(property)
                    )
                );
            }
            else
            {
                context.Lower(node.Body, body);

                loop = ForEachStatement
                (
                    MapIterationType(node.Value, context),
                    node.Value.Syntax.Identifier,
                    CreateEachCall(node, context, valueType),
                    Block(body)
                );
            }

            output.Add(loop);

            if (node.ElseBody is { } elseBody)
                output.Add
                (
                    IfStatement
                    (
                        PrefixUnaryExpression
                        (
                            SyntaxKind.LogicalNotExpression,
                            IdentifierName(hasValuesName!)
                        ),
                        context.LowerAsBlock(elseBody)
                    )
                );
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<EachNode>(Lower);
    }
}
