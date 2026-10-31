/********************************************************************************
* Lowerers.Mixin.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers mixin declarations, calls, and caller-block output.
    /// </summary>
    internal sealed class MixinLowerer : LowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private const string c_block = "block";

        /// <summary>
        /// Preserves C# identifiers and encodes other PUG names within the reserved generated-name prefix.
        /// </summary>
        private static string GetIdentifier(string name, LoweringContext context)
        {
            // PUG permits hyphens and C# keywords in mixin names, which cannot be emitted as C# function names.
            if
            (
                SyntaxFacts.IsValidIdentifier(name) &&
                SyntaxFacts.GetKeywordKind(name) is SyntaxKind.None &&
                SyntaxFacts.GetContextualKeywordKind(name) is SyntaxKind.None
            )
                return name;

            return context.Request.CodeGeneration.CreateInternalVariableName
            (
                string.Concat
                (
                    "mixin_",
                    string.Concat
                    (
                        name.Select(static character => ((int) character).ToString("X4", CultureInfo.InvariantCulture))
                    )
                )
            );
        }
        private void Lower(MixinDeclarationNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            ParameterListSyntax parameters = node.Parameters ?? ParameterList();

            if (parameters.Parameters.Count > 0)
                parameters = parameters.WithParameters
                (
                    SeparatedList
                    (
                        parameters.Parameters.Select
                        (
                            (parameter, index) => parameter.Default is { } @default
                                ? parameter.WithDefault
                                (
                                    @default.WithValue
                                    (
                                        context.SetSourceMapping
                                        (
                                            node.ParameterDefaults[index]!
                                        )
                                    )
                                )
                                : parameter
                        ),
                        parameters.Parameters.GetSeparators()
                    )
                );

            output.Add
            (
                LocalFunctionStatement
                (
                    CreateType(context, typeof(ValueTask)),
                    Identifier
                    (
                        GetIdentifier(node.Name, context)
                    )
                )
                .WithModifiers
                (
                    TokenList
                    (
                        Token(SyntaxKind.AsyncKeyword)
                    )
                )
                .WithParameterList
                (
                    parameters.AddParameters
                    (
                        Parameter
                        (
                            Identifier(c_block)
                        )
                        .WithType
                        (
                            CreateType(context, typeof(MixinBlock))
                        )
                        .WithDefault
                        (
                            EqualsValueClause
                            (
                                LiteralExpression(SyntaxKind.DefaultLiteralExpression)
                            )
                        )
                    )
                )
                .WithBody
                (
                    context.LowerAsBlock(node.Body)
                )
            );
        }

        private void Lower(MixinCallNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            ArgumentListSyntax arguments = node.Arguments ?? ArgumentList();

            if (arguments.Arguments.Count > 0)
                arguments = arguments.WithArguments
                (
                    SeparatedList
                    (
                        arguments.Arguments.Select
                        (
                            (argument, index) => argument.WithExpression
                            (
                                context.SetSourceMapping
                                (
                                    node.ArgumentExpressions[index]
                                )
                            )
                        ),
                        arguments.Arguments.GetSeparators()
                    )
                );

            if (node.Body.Nodes.Count > 0)
            {
                ParenthesizedLambdaExpressionSyntax callback = ParenthesizedLambdaExpression()
                    .WithAsyncKeyword
                    (
                        Token(SyntaxKind.AsyncKeyword)
                    )
                    .WithParameterList
                    (
                        ParameterList()
                    )
                    .WithBlock
                    (
                        context.LowerAsBlock(node.Body)
                    );

                // Name the caller block so calls can omit optional parameters or reorder named arguments.
                // For panel(string heading, string kind = "details", MixinBlock block = default),
                // panel("Summary", callback) would otherwise bind the callback to kind.
                arguments = arguments.AddArguments
                (
                    Argument
                    (
                        CreateObject(context, typeof(MixinBlock), arguments: [callback])
                    )
                    .WithNameColon
                    (
                        NameColon(c_block)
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
                            IdentifierName
                            (
                                GetIdentifier(node.Name, context)
                            ),
                            arguments
                        )
                    )
                )
            );
        }

        private void Lower(MixinBlockNode _, LoweringContext __, IList<StatementSyntax> output) => output.Add
        (
            ExpressionStatement
            (
                AwaitExpression
                (
                    IdentifierName(c_block)
                )
            )
        );
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules
            .Register<MixinDeclarationNode>(Lower)
            .Register<MixinCallNode>(Lower)
            .Register<MixinBlockNode>(Lower);
    }
}
