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
        /// Maps the type on the generic call and the name on the inferred variable declaration.
        /// </summary>
        private static (TypeSyntax Type, SyntaxToken Identifier) MapIterationVariable(CSharpSyntax<ParameterSyntax> variable, LoweringContext context)
        {
            TypeSyntax type = variable.Syntax.Type!;
            SyntaxToken identifier = variable.Syntax.Identifier;
            if (variable.SourceSpan is not { } span)
                return (type, identifier);

            // The lexer requires a single line starting with the type and ending with the identifier.
            // Measure from both ends so whitespace and comments between them do not affect either span.
            return
            (
                context.SetSourceMapping
                (
                    type.WithoutTrailingTrivia(),
                    span with { End = new SourceLocation(span.Start.Line, span.Start.Column + type.Span.Length) }
                ),
                context.SetSourceMapping
                (
                    identifier,
                    span with { Start = new SourceLocation(span.End.Line, span.End.Column - identifier.Span.Length) }
                )
            );
        }

        private static InvocationExpressionSyntax CreateEachCall(EachNode node, LoweringContext context, params TypeSyntax[] typeArguments) => InvocationExpression
        (
            CreateObject
            (
                context,
                typeof(EachSource),
                [context.SetSourceMapping(node.Items)]
            )
            .AccessMember
            (
                GenericName
                (
                    Identifier(nameof(EachSource.Each)),
                    TypeArgumentList
                    (
                        SeparatedList(typeArguments)
                    )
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

            (TypeSyntax valueType, SyntaxToken valueName) = MapIterationVariable(node.Value, context);
            IdentifierNameSyntax varType = IdentifierName("var");
            SyntaxToken loopVariable;
            InvocationExpressionSyntax items;

            if (node.Key is { } key)
            {
                (TypeSyntax keyType, SyntaxToken keyName) = MapIterationVariable(key, context);
                loopVariable = Identifier
                (
                    context.Names.Allocate("entry")
                );
                items = CreateEachCall(node, context, keyType, valueType);

                AddBinding
                (
                    valueName,
                    nameof(KeyValuePair<,>.Value)
                );
                AddBinding
                (
                    keyName,
                    nameof(KeyValuePair<,>.Key)
                );

                void AddBinding(SyntaxToken name, string property) => body.Add
                (
                    CreateLocal
                    (
                        varType,
                        name,
                        IdentifierName(loopVariable).AccessMember(property)
                    )
                );
            }
            else
            {
                loopVariable = valueName;
                items = CreateEachCall(node, context, valueType);
            }

            context.Lower(node.Body, body);
            output.Add
            (
                ForEachStatement
                (
                    varType,
                    loopVariable,
                    items,
                    Block(body)
                )
            );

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
