/********************************************************************************
* LoweringContextTests.SourceMapping.cs                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Lexer;
    using Parser;

    internal sealed partial class LoweringContextTests
    {
        #region Private
        private static LoweringContext CreateContext(bool requiresSerializableOutput)
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(object),
                "Views/Page.pug",
                dependencyCollector,
                requiresSerializableOutput
            );

            return new LoweringContext
            (
                new LoweringRuleSet(),
                request,
                [],
                dependencyCollector,
                DocumentMode.NonTerse
            );
        }

        private static CompilationUnitSyntax CreateUnit(StatementSyntax statement) => CompilationUnit()
            .AddMembers
            (
                ClassDeclaration("Page")
                    .AddMembers
                    (
                        MethodDeclaration
                        (
                            PredefinedType(Token(SyntaxKind.VoidKeyword)),
                            "Render"
                        )
                        .WithBody
                        (
                            Block(statement)
                        )
                    )
            );
        #endregion

        [TestCase(false)]
        [TestCase(true)]
        public void SetSourceMapping_NullSourceShouldReturnOriginalExpression(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            ExpressionSyntax expression = IdentifierName("value");

            Assert.That(context.SetSourceMapping(new CSharpSyntax<ExpressionSyntax>(expression, null)), Is.SameAs(expression));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SetSourceMapping_NullSourceShouldReturnOriginalStatement(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            StatementSyntax statement = ParseStatement("Call();");

            Assert.That(context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(statement, null)), Is.SameAs(statement));
        }

        // Formatting generated scaffolding must not move embedded C# diagnostic columns.
        [TestCase(false)]
        [TestCase(true)]
        public void FinalizeUnit_ShouldPreserveMappedExpression(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 18)
            );
            ExpressionSyntax expression = context.SetSourceMapping
            (
                new CSharpSyntax<ExpressionSyntax>
                (
                    ParseExpression("first+   second"),
                    source
                )
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                ExpressionStatement
                (
                    InvocationExpression
                    (
                        IdentifierName("Write"),
                        ArgumentList
                        (
                            SingletonSeparatedList(Argument(expression))
                        )
                    )
                )
            );

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That
            (
                finalized.DescendantNodes().OfType<BinaryExpressionSyntax>().Single().ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n\n#line (2, 3) - (2, 18) \"Views/Page.pug\"\n" +
                    "first+   second\n#line default\n#line hidden\n\n#pragma warning disable\n"
                )
            );
        }

        // A multiline code statement retains its internal indentation in both output modes.
        [TestCase(false)]
        [TestCase(true)]
        public void FinalizeUnit_ShouldPreserveMappedStatement(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(3, 20)
            );
            StatementSyntax statement = context.SetSourceMapping
            (
                new CSharpSyntax<StatementSyntax>
                (
                    ParseStatement("if (ready)\n    Call(  value );"),
                    source
                )
            );
            CompilationUnitSyntax unit = CreateUnit(statement);

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That
            (
                finalized.DescendantNodes().OfType<IfStatementSyntax>().Single().ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n\n#line (2, 3) - (3, 20) \"Views/Page.pug\"\n" +
                    "if (ready)\n    Call(  value );\n#line default\n#line hidden\n\n#pragma warning disable\n"
                )
            );
        }

        // In the generated C# `return (value);`, only `value` comes from Page.pug.
        // The closing `)` must start in a hidden region because it was added by the wrapper.
        // This must hold in the original syntax tree and after parsing the generated C# text.
        [TestCase(false)]
        [TestCase(true)]
        public void FinalizeUnit_ShouldHideGeneratedExpressionSuffix(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan span = new
            (
                new SourceDocument("Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 8)
            );
            ExpressionSyntax mapped = context.SetSourceMapping
            (
                new CSharpSyntax<ExpressionSyntax>
                (
                    IdentifierName("value"),
                    span
                ),
                ParenthesizedExpression
            );
            CompilationUnitSyntax unit = context.FinalizeUnit
            (
                CreateUnit(ReturnStatement(mapped))
            );

            SyntaxTree tree = requiresSerializableOutput ? CSharpSyntaxTree.ParseText(unit.ToFullString()) : unit.SyntaxTree;
            ParenthesizedExpressionSyntax wrapper = tree.GetRoot()
                .DescendantNodes()
                .OfType<ParenthesizedExpressionSyntax>()
                .Single();

            Assert.That(tree.GetLineVisibility(wrapper.CloseParenToken.SpanStart), Is.EqualTo(LineVisibility.Hidden));
        }

        [Test]
        public void FinalizeUnit_ShouldHideGeneratedScaffolding()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 10)
            );
            StatementSyntax statement = context.SetSourceMapping
            (
                new CSharpSyntax<StatementSyntax>
                (
                    ParseStatement("Call();"),
                    source
                )
            );

            CompilationUnitSyntax finalized = context.FinalizeUnit
            (
                CreateUnit(statement)
            );

            Assert.That(finalized.ToFullString(), Does.StartWith("#line hidden\n"));
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldReturnOriginalUnitWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            CompilationUnitSyntax unit = CompilationUnit()
                .AddMembers
                (
                    ClassDeclaration("Page")
                );

            Assert.That(context.FinalizeUnit(unit), Is.SameAs(unit));
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldNormalizeUnitWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            CompilationUnitSyntax unit = CompilationUnit()
                .AddMembers
                (
                    ClassDeclaration("Page")
                );

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That(finalized.ToFullString(), Is.EqualTo("class Page\n{\n}"));
        }
    }
}

