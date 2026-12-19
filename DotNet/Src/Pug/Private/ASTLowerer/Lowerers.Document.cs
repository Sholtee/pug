/********************************************************************************
* Lowerers.Document.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;
    using Compilation;
    using Parser;
    using Runtime;

    using static CodeAnalysis.SyntaxFactoryHelpers;

    /// <summary>
    /// Lowers a parser document into its generated C# container and render method.
    /// </summary>
    internal sealed class DocumentLowerer(LoweringRuleSet rules) : LowererBase
    {
        #region Private
        // Generated files need an explicit nullable context. Let the consumer choose which warnings to report.
        private static readonly SyntaxTriviaList s_rendererDirectives = ParseLeadingTrivia
        (
            "#pragma warning disable\n#nullable enable annotations\n#nullable restore warnings\n"
        );

        private static readonly LoweringRuleSet s_defaultRules = LoweringRuleSet.CreateDefault();

        private static LocalDeclarationStatementSyntax CreateLocal(TypeSyntax type, SyntaxToken name, ExpressionSyntax value) => LocalDeclarationStatement
        (
            VariableDeclaration
            (
                type,
                SingletonSeparatedList
                (
                    VariableDeclarator
                    (
                        name,
                        null,
                        EqualsValueClause(value)
                    )
                )
            )
        );

        private static IEnumerable<LocalDeclarationStatementSyntax> CreateModelPropertyLocals(LoweringContext context)
        {
            MemberAccessExpressionSyntax model = context
                .RenderRequest
                .AccessMember(nameof(RenderRequest<>.Model));

            foreach (KeyValuePair<string, TypeSyntax?> property in context.Request.DataProperties)
            {
                ExpressionSyntax receiver = model;
                if (property.Value is { } receiverType)
                    receiver = ParenthesizedExpression
                    (
                        CastExpression(receiverType, model)
                    );

                // Symbols expose the unescaped name. Preserve the identifier value in the
                // syntax tree and escape keywords when the generated C# is parsed again.
                SyntaxToken name = SyntaxFacts.GetKeywordKind(property.Key) is SyntaxKind.None && SyntaxFacts.GetContextualKeywordKind(property.Key) is SyntaxKind.None
                    ? Identifier(property.Key)
                    : ParseToken($"@{property.Key}");

                // Use var so Roslyn preserves dynamic in the property type, including array elements
                // and generic arguments. Spelling out the reflected type would replace dynamic with object.
                yield return CreateLocal
                (
                    IdentifierName("var"),
                    name,
                    receiver.AccessMember
                    (
                        IdentifierName(name)
                    )
                );
            }
        }

        private static IfStatementSyntax CreateNullCheck(LoweringContext context, ExpressionSyntax value, string parameterName) => IfStatement
        (
            BinaryExpression
            (
                SyntaxKind.EqualsExpression,
                value,
                LiteralExpression(SyntaxKind.NullLiteralExpression)
            ),
            ThrowStatement
            (
                CreateObject
                (
                    context,
                    typeof(ArgumentNullException),
                    [CreateLiteral(context, parameterName)]
                )
            )
        );

        private static MethodDeclarationSyntax CreateRenderMethod(Document document, LoweringContext context)
        {
            MemberAccessExpressionSyntax
                output = context.RenderRequest.AccessMember(nameof(RenderRequest<>.Output)),
                model = context.RenderRequest.AccessMember(nameof(RenderRequest<>.Model));

            List<StatementSyntax> statements =
            [
                // Default structs bypass required members and their validating init accessors.
                CreateNullCheck(context, output, output.ToString()),
                CreateNullCheck
                (
                    context,
                    // Object equality accepts every model type and bypasses overloaded operators.
                    CastExpression
                    (
                        PredefinedType
                        (
                            Token(SyntaxKind.ObjectKeyword)
                        ),
                        model
                    ),
                    model.ToString()
                ),
                CreateLocal
                (
                    CreateType(context, typeof(CancellationToken)),
                    context.Cancellation.Identifier,
                    context.RenderRequest.AccessMember(nameof(RenderRequest<>.CancellationToken))
                ),
                // Evaluate getters before allocating a writer that would need cleanup if they throw.
                .. CreateModelPropertyLocals(context),
                CreateLocal
                (
                    CreateType(context, typeof(HtmlWriter)),
                    context.HtmlWriter.Identifier,
                    CreateObject
                    (
                        context,
                        typeof(HtmlWriter),
                        [
                            context.RenderRequest.AccessMember(nameof(RenderRequest<>.Output)),
                            context.Cancellation
                        ],
                        new Dictionary<string, ExpressionSyntax>
                        {
                            [nameof(XmlTextWriter.Formatting)] = ConditionalExpression
                            (
                                context.Options.AccessMember(nameof(RenderOptions.PrettyPrint)),
                                CreateType(context, typeof(Formatting)).AccessMember(nameof(Formatting.Indented)),
                                CreateType(context, typeof(Formatting)).AccessMember(nameof(Formatting.None))
                            )
                        }
                    )
                )
                .WithUsingKeyword
                (
                    Token(SyntaxKind.UsingKeyword)
                )
            ];

            statements.Add
            (
                TryStatement
                (
                    Block
                    (
                        List
                        (
                            context.Lower(document.Body)
                        )
                    ),
                    SingletonList
                    (
                        CatchClause().WithBlock
                        (
                            Block
                            (
                                CreateCall(context.HtmlWriter, nameof(HtmlWriter.Abort)),
                                ThrowStatement()
                            )
                        )
                    ),
                    null
                )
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
                    // A private entry point may use a non-public model in its signature.
                    Token(context.Request.PrivateRenderMethod ? SyntaxKind.PrivateKeyword : SyntaxKind.PublicKeyword),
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
                            Parameter(context.RenderRequest.Identifier).WithType
                            (
                                CreateType(context, typeof(RenderRequest<>), context.Request.DataType)
                            ),
                            Parameter(context.Options.Identifier).WithType
                            (
                                CreateType(context, typeof(RenderOptions))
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
                .WithLeadingTrivia(s_rendererDirectives);

            return context.FinalizeUnit(unit);
        }
    }
}
