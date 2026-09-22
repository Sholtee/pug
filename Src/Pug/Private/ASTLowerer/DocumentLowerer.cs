/********************************************************************************
* DocumentLowerer.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Parser;
    using Runtime;

    using static CodeAnalysis.SyntaxFactoryHelpers;

    /// <summary>
    /// Lowers a parser document into its generated C# container and render method.
    /// </summary>
    internal sealed class DocumentLowerer(LoweringRuleSet rules) : SyntaxLowererBase
    {
        #region Private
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
                                            IdentifierName(nameof(RenderingOptions<object>.Model))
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
                                        [context.Output],
                                        new Dictionary<string, ExpressionSyntax>
                                        {
                                            [nameof(XmlTextWriter.Formatting)] = ConditionalExpression
                                            (
                                                MemberAccessExpression
                                                (
                                                    SyntaxKind.SimpleMemberAccessExpression,
                                                    context.Options,
                                                    IdentifierName(nameof(RenderingOptions.PrettyPrint))
                                                ),
                                                MemberAccessExpression
                                                (
                                                    SyntaxKind.SimpleMemberAccessExpression,
                                                    CreateType(context, typeof(Formatting)),
                                                    IdentifierName(nameof(Formatting.Indented))
                                                ),
                                                MemberAccessExpression
                                                (
                                                    SyntaxKind.SimpleMemberAccessExpression,
                                                    CreateType(context, typeof(Formatting)),
                                                    IdentifierName(nameof(Formatting.None))
                                                )
                                            )
                                        }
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
                RenderMethodName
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
                            Parameter(context.Output.Identifier).WithType
                            (
                                CreateType(context, typeof(Stream))
                            ),
                            Parameter(context.Options.Identifier).WithType
                            (
                                CreateType(context, typeof(RenderingOptions<>), context.Request.DataType)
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
        /// Gets the shared document lowerer using the default node-lowering rules.
        /// </summary>
        public static DocumentLowerer Default { get; } = new(s_defaultRules);

        /// <summary>
        /// Gets the namespace declaration shared by generated template implementations.
        /// </summary>
        public static NamespaceDeclarationSyntax Namespace { get; } = NamespaceDeclaration
        (
            Qualify
            (
                IdentifierName("Pug"),
                IdentifierName("Generated")
            )
        );

        /// <summary>
        /// Gets the identifier token for the generated template render method.
        /// </summary>
        public static SyntaxToken RenderMethodName { get; } = Identifier("RenderAsync");

        /// <summary>
        /// Lowers <paramref name="document"/> into a complete C# compilation unit.
        /// </summary>
        public CompilationUnitSyntax Lower(Document document, LoweringRequest request, DependencyCollector? dependencyCollector = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            LoweringContext context = new
            (
                rules,
                request,
                dependencyCollector,
                document.DocType?.Mode ?? DocumentMode.NonTerse,
                cancellationToken
            );

            CompilationUnitSyntax unit = CompilationUnit()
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
                        Namespace.WithMembers
                        (
                            SingletonList<MemberDeclarationSyntax>
                            (
                                ClassDeclaration(request.GeneratedTypeName)
                                    .WithAttributeLists
                                    (
                                        GeneratedAttributes.Create(dependencyCollector, request.TemplatePath)
                                    )
                                    .WithModifiers
                                    (
                                        TokenList
                                        (
                                            Token(SyntaxKind.InternalKeyword),
                                            Token(SyntaxKind.StaticKeyword)
                                        )
                                    )
                                    .WithMembers
                                    (
                                        SingletonList<MemberDeclarationSyntax>
                                        (
                                            CreateRenderMethod(document, context)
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

            return context.FinalizeUnit(unit);
        }
    }
}
