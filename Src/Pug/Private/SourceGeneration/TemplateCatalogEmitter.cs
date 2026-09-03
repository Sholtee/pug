/********************************************************************************
* TemplateCatalogEmitter.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.SourceGeneration
{
    using ASTLowerer;

    using static ASTLowerer.SyntaxLowererBase;

    /// <summary>
    /// Emits one strongly typed source-generated template catalog fragment.
    /// </summary>
    internal static class TemplateCatalogEmitter
    {
        private static ExpressionSyntax CreateNamespaceReference(NameSyntax name) => name is QualifiedNameSyntax qualifiedName
            ? MemberAccessExpression
            (
                SyntaxKind.SimpleMemberAccessExpression,
                CreateNamespaceReference(qualifiedName.Left),
                qualifiedName.Right
            )
            : AliasQualifiedName
            (
                IdentifierName(Token(SyntaxKind.GlobalKeyword)),
                (SimpleNameSyntax) name
            );

        /// <summary>
        /// Emits the public catalog property for one validated template export.
        /// </summary>
        public static CompilationUnitSyntax Emit(string memberName, TypeSyntax dataType, string generatedTypeName) => CompilationUnit()
            .WithMembers
            (
                SingletonList<MemberDeclarationSyntax>
                (
                    NamespaceDeclaration(IdentifierName("Pug")).WithMembers
                    (
                        SingletonList<MemberDeclarationSyntax>
                        (
                            ClassDeclaration("Templates")
                                .WithModifiers
                                (
                                    TokenList
                                    (
                                        Token(SyntaxKind.PublicKeyword),
                                        Token(SyntaxKind.StaticKeyword),
                                        Token(SyntaxKind.PartialKeyword)
                                    )
                                )
                                .WithMembers
                                (
                                    SingletonList<MemberDeclarationSyntax>
                                    (
                                        PropertyDeclaration
                                        (
                                            CreateType(compilationContext: null, typeof(RenderDelegate<>), dataType),
                                            Identifier(memberName)
                                        )
                                        .WithModifiers
                                        (
                                            TokenList
                                            (
                                                Token(SyntaxKind.PublicKeyword),
                                                Token(SyntaxKind.StaticKeyword)
                                            )
                                        )
                                        .WithAccessorList
                                        (
                                            AccessorList
                                            (
                                                SingletonList
                                                (
                                                    AccessorDeclaration(SyntaxKind.GetAccessorDeclaration).WithSemicolonToken
                                                    (
                                                        Token(SyntaxKind.SemicolonToken)
                                                    )
                                                )
                                            )
                                        )
                                        .WithInitializer
                                        (
                                            EqualsValueClause
                                            (
                                                MemberAccessExpression
                                                (
                                                    SyntaxKind.SimpleMemberAccessExpression,
                                                    MemberAccessExpression
                                                    (
                                                        SyntaxKind.SimpleMemberAccessExpression,
                                                        CreateNamespaceReference(DocumentLowerer.Namespace.Name),
                                                        IdentifierName(generatedTypeName)
                                                    ),
                                                    IdentifierName(DocumentLowerer.RenderMethodName)
                                                )
                                            )
                                        )
                                        .WithSemicolonToken
                                        (
                                            Token(SyntaxKind.SemicolonToken)
                                        )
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
