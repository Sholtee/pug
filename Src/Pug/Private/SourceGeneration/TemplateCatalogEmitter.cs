/********************************************************************************
* TemplateCatalogEmitter.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.SourceGeneration
{
    using ASTLowerer;
    using CodeAnalysis;

    using static CodeAnalysis.SyntaxFactoryHelpers;

    /// <summary>
    /// Emits strongly typed source-generated template catalog fragments and their shared metadata.
    /// </summary>
    internal static class TemplateCatalogEmitter
    {
        public const string CatalogName = "Templates";

        #region Private
        private static ClassDeclarationSyntax CreateCatalogDeclaration() => ClassDeclaration(CatalogName).WithModifiers
        (
            TokenList
            (
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.StaticKeyword),
                Token(SyntaxKind.PartialKeyword)
            )
        );

        private static CompilationUnitSyntax CreateCompilationUnit(ClassDeclarationSyntax catalog) => CompilationUnit()
            .WithMembers
            (
                SingletonList<MemberDeclarationSyntax>
                (
                    NamespaceDeclaration(IdentifierName("Pug")).WithMembers
                    (
                        SingletonList<MemberDeclarationSyntax>(catalog)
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
        #endregion

        /// <summary>
        /// Emits the public catalog property for one validated template export.
        /// </summary>
        public static CompilationUnitSyntax Emit(string memberName, TypeSyntax dataType, string generatedTypeName) => CreateCompilationUnit
        (
            CreateCatalogDeclaration().WithMembers
            (
                SingletonList<MemberDeclarationSyntax>
                (
                    PropertyDeclaration
                    (
                        CreateType(dependencyCollector: null, typeof(AsyncRenderDelegate<>), dataType),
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
        ).NormalizeWhitespace();

        /// <summary>
        /// Emits the generated metadata applied once to the partial template catalog.
        /// </summary>
        public static CompilationUnitSyntax EmitMetadata() => CreateCompilationUnit
        (
            CreateCatalogDeclaration().WithAttributeLists
            (
                GeneratedAttributes.Create(dependencyCollector: null)
            )
        ).NormalizeWhitespace();

        /// <summary>
        /// Registers the shared catalog metadata output when at least one template lowers successfully.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <param name="generations">The indexed template generation provider.</param>
        public static void RegisterMetadataOutput(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<ImmutableDictionary<string, TemplateGeneration>> generations)
        {
            // Cache metadata independently; only the presence of a lowered implementation matters.
            IncrementalValueProvider<bool> needsMetadata = generations
                .Select(static (items, _) => items.Values.Any(static item => item.IsLowered))
                .WithTrackingName("CatalogMetadata");

            context.RegisterSourceOutput
            (
                needsMetadata,
                static (productionContext, emitMetadata) =>
                {
                    if (emitMetadata)
                        productionContext.AddSource("Pug.Templates.Metadata.g.cs", EmitMetadata());
                }
            );
        }
    }
}
