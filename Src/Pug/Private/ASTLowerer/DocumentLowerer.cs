/********************************************************************************
* DocumentLowerer.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Parser;
    using Runtime;

    /// <summary>
    /// Lowers a parser document into its generated C# container and render method.
    /// </summary>
    internal sealed class DocumentLowerer(LoweringRuleSet rules) : SyntaxLowererBase
    {
        #region Private
        private static readonly IdentifierNameSyntax s_streamParameterName = IdentifierName("stream");

        private static readonly LoweringRuleSet s_defaultRules = LoweringRuleSet.CreateDefault();

        private static IEnumerable<LocalDeclarationStatementSyntax> CreateDataPropertyLocals(LoweringContext context)
        {
            foreach (KeyValuePair<string, TypeSyntax> property in context.Request.DataProperties)
            {
                yield return LocalDeclarationStatement
                (
                    VariableDeclaration
                    (
                        property.Value,
                        SingletonSeparatedList
                        (
                            VariableDeclarator
                            (
                                Identifier(property.Key),
                                null,
                                EqualsValueClause
                                (
                                    MemberAccessExpression
                                    (
                                        SyntaxKind.SimpleMemberAccessExpression,
                                        MemberAccessExpression
                                        (
                                            SyntaxKind.SimpleMemberAccessExpression,
                                            context.Options,
                                            IdentifierName(nameof(Options<object>.Data))
                                        ),
                                        IdentifierName(property.Key)
                                    )
                                )
                            )
                        )
                    )
                );
            }
        }

        private static MethodDeclarationSyntax CreateRenderMethod(Document document, LoweringContext context)
        {
            List<StatementSyntax> statements =
            [
                LocalDeclarationStatement
                (
                    VariableDeclaration
                    (
                        CreateType(context, typeof(HtmlWriter)),
                        SingletonSeparatedList
                        (
                            VariableDeclarator
                            (
                                context.HtmlWriter.Identifier,
                                null,
                                EqualsValueClause
                                (
                                    CreateObject
                                    (
                                        context,
                                        typeof(HtmlWriter),
                                        [s_streamParameterName]
                                    )
                                )
                            )
                        )
                    )
                )
                .WithUsingKeyword
                (
                    Token(SyntaxKind.UsingKeyword)
                )
            ];

            statements.AddRange
            (
                [.. CreateDataPropertyLocals(context), .. context.Lower(document.Body)]
            );

            return MethodDeclaration
            (
                CreateType(context, typeof(ValueTask)),
                Identifier("RenderAsync")
            )
            .WithModifiers
            (
                TokenList
                (
                    Token(SyntaxKind.PublicKeyword),
                    Token(SyntaxKind.StaticKeyword),
                    Token(SyntaxKind.AsyncKeyword)
                )
            )
            .WithParameterList
            (
                ParameterList
                (
                    SeparatedList
                    (
                        [
                            Parameter(s_streamParameterName.Identifier).WithType
                            (
                                CreateType(context, typeof(Stream))
                            ),
                            Parameter(context.Options.Identifier).WithType
                            (
                                CreateType(context, typeof(Options<>), context.Request.DataType)
                            )
                        ]
                    )
                )
            )
            .WithBody
            (
                Block
                (
                    List(statements)
                )
            );
        }
        #endregion

        /// <summary>
        /// Creates a document lowerer with the default node-lowering rules.
        /// </summary>
        public DocumentLowerer() : this(s_defaultRules)
        {
        }

        /// <summary>
        /// Lowers <paramref name="document"/> into a complete C# compilation unit.
        /// </summary>
        public CompilationUnitSyntax Lower(Document document, LoweringRequest request, CompilationContext? compilationContext = null) => CompilationUnit()
            .WithUsings
            (
                List
                (
                    document.Usings.Select(UsingDirective)
                )
            )
            .WithMembers
            (
                SingletonList<MemberDeclarationSyntax>
                (
                    NamespaceDeclaration
                    (
                        Qualify
                        (
                            IdentifierName("Pug"),
                            IdentifierName("Templates")
                        )
                    )
                    .WithMembers
                    (
                        SingletonList<MemberDeclarationSyntax>
                        (
                            ClassDeclaration(request.GeneratedTypeName)
                                .WithModifiers
                                (
                                    TokenList
                                    (
                                        Token(SyntaxKind.PublicKeyword),
                                        Token(SyntaxKind.StaticKeyword)
                                    )
                                )
                                .WithMembers
                                (
                                    SingletonList<MemberDeclarationSyntax>
                                    (
                                        CreateRenderMethod(document, new LoweringContext(rules, request, compilationContext))
                                    )
                                )
                        )
                    )
                )
            )
            .WithLeadingTrivia
            (
                Trivia
                (
                    PragmaWarningDirectiveTrivia
                    (
                        Token(SyntaxKind.DisableKeyword),
                        true
                    )
                )
            );
    }
}
