/********************************************************************************
* DocumentLowerer.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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
        private const string c_streamParameterName = "stream";

        private static readonly LoweringRuleSet s_defaultRules = LoweringRuleSet.CreateDefault();

        private static MethodDeclarationSyntax CreateRenderMethod(Document document, LoweringContext context)
        {
            SyntaxList<StatementSyntax> body = context.Lower(document.Body);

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
                            Parameter(Identifier(c_streamParameterName)).WithType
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
                    body.Insert
                    (
                        0,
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
                                                [IdentifierName(c_streamParameterName)]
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
                    )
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
        public CompilationUnitSyntax Lower(Document document, LoweringRequest request, CompilationContext? compilationContext = null)
        {
            LoweringContext context = new(rules, request, compilationContext);

            return CompilationUnit()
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
                                    CreateRenderMethod(document, context)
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
}
