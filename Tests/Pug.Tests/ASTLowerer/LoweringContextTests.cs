/********************************************************************************
* LoweringContextTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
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

    [TestFixture]
    internal sealed class LoweringContextTests
    {
        #region Private
        private static LoweringContext CreateContext()
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<DoctypeNode>
            (
                static (node, _, output) => output.Add
                (
                    ExpressionStatement
                    (
                        IdentifierName(node.Value)
                    )
                )
            );

            return new LoweringContext(rules, LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"), null);
        }

        private static LoweringContext CreateContext(bool requiresSerializableOutput)
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(object), "Views/Page.pug", compilationContext, requiresSerializableOutput);

            return new LoweringContext(new LoweringRuleSet(), request, compilationContext);
        }

        private static SourceSpan CreateSourceSpan() => new
        (
            new SourceDocument("Views/Page.pug"),
            new SourceLocation(2, 3),
            new SourceLocation(4, 5)
        );
        #endregion

        [TestCase(false)]
        [TestCase(true)]
        public void SetSourceMapping_NullSourceShouldReturnOriginalExpression(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            ExpressionSyntax expression = IdentifierName("value");

            Assert.That(context.SetSourceMapping(expression, null), Is.SameAs(expression));
        }

        [Test]
        public void SetSourceMapping_SourceShouldBeAppliedImmediatelyWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            ExpressionSyntax expression = IdentifierName("value");
            SourceSpan source = CreateSourceSpan();

            ExpressionSyntax mapped = context.SetSourceMapping(expression, source);

            Assert.That(mapped.ToFullString(), Is.EqualTo(expression.WithSourceMapping(source).ToFullString()));
        }

        [Test]
        public void SetSourceMapping_SourceShouldBeDeferredWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);

            ExpressionSyntax mapped = context.SetSourceMapping(IdentifierName("value"), CreateSourceSpan());

            Assert.Multiple(() =>
            {
                Assert.That(mapped.ToString(), Is.EqualTo("__pugMappedExpression"));
                Assert.That(mapped.ContainsAnnotations, Is.True);
            });
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldReturnOriginalUnitWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            CompilationUnitSyntax unit = CompilationUnit().AddMembers(ClassDeclaration("Page"));

            Assert.That(context.FinalizeUnit(unit), Is.SameAs(unit));
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldNormalizeUnitWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            CompilationUnitSyntax unit = CompilationUnit().AddMembers(ClassDeclaration("Page"));

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That(finalized.ToFullString(), Is.EqualTo(unit.NormalizeWhitespace(eol: "\n").ToFullString()));
        }

        [Test]
        public void FinalizeUnit_DeferredMappingShouldRestoreExpressionAndHideGeneratedCode()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            ExpressionSyntax expression = context.SetSourceMapping(IdentifierName("value"), CreateSourceSpan());
            MethodDeclarationSyntax method = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "Render")
                .WithBody(Block(ExpressionStatement(expression)));
            CompilationUnitSyntax unit = CompilationUnit().AddMembers(ClassDeclaration("Page").AddMembers(method));

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.Multiple(() =>
            {
                Assert.That(finalized.ToFullString(), Does.StartWith("#line hidden\n"));
                Assert.That(finalized.ToFullString(), Does.Contain("#line (2, 3) - (4, 5) \"Views/Page.pug\"\n"));
                Assert.That(finalized.DescendantNodes().OfType<IdentifierNameSyntax>().Single().Identifier.ValueText, Is.EqualTo("value"));
            });
        }

        [Test]
        public void Lower_BlockShouldAppendToExistingOutput()
        {
            LoweringContext context = CreateContext();
            List<StatementSyntax> output = [ExpressionStatement(IdentifierName("existing"))];

            context.Lower
            (
                new Block(new DoctypeNode(default, "statement")),
                output
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(output[0].ToString(), Is.EqualTo("existing;"));
                Assert.That(output[1].ToString(), Is.EqualTo("statement;"));
            });
        }

        [Test]
        public void Lower_BlockShouldPreserveNodeOrder()
        {
            LoweringContext context = CreateContext();
            List<StatementSyntax> output = [];

            context.Lower
            (
                new Block
                (
                    new DoctypeNode(default, "first"),
                    new DoctypeNode(default, "second")
                ),
                output
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(output[0].ToString(), Is.EqualTo("first;"));
                Assert.That(output[1].ToString(), Is.EqualTo("second;"));
            });
        }

        [Test]
        public void Lower_BlockShouldReturnLoweredStatements()
        {
            LoweringContext context = CreateContext();

            SyntaxList<StatementSyntax> statements = context.Lower(new Block(new DoctypeNode(default, "statement")));

            Assert.Multiple(() =>
            {
                Assert.That(statements, Has.Count.EqualTo(1));
                Assert.That(statements[0].ToString(), Is.EqualTo("statement;"));
            });
        }

        [Test]
        public void LowerAsBlock_ShouldWrapLoweredStatementsInBlock()
        {
            LoweringContext context = CreateContext();

            Assert.That
            (
                context.LowerAsBlock(new Block(new DoctypeNode(default, "statement"))).NormalizeWhitespace(eol: Environment.NewLine).ToFullString(),
                Is.EqualTo(string.Join(Environment.NewLine, "{", "    statement;", "}"))
            );
        }

        [Test]
        public void Constructor_ShouldExposeRequest()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            LoweringContext context = new(rules, request, null);

            Assert.That(context.Request, Is.SameAs(request));
        }

        [Test]
        public void Constructor_ShouldExposeCompilationContext()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            CompilationContext compilationContext = CompilationContext.CreateDefault();
            LoweringContext context = new(rules, request, compilationContext);

            Assert.That(context.CompilationContext, Is.SameAs(compilationContext));
        }

        [Test]
        public void Constructor_ShouldCreateHtmlWriterIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.HtmlWriter.ToString(), Is.EqualTo("__htmlWriter"));
        }

        [Test]
        public void HtmlWriter_ShouldReturnCachedExpression()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.HtmlWriter, Is.SameAs(context.HtmlWriter));
        }

        [Test]
        public void Constructor_ShouldCreateOptionsIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Options.ToString(), Is.EqualTo("__options"));
        }

        [Test]
        public void Options_ShouldReturnCachedExpression()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Options, Is.SameAs(context.Options));
        }

        [Test]
        public void Constructor_ShouldCreateGeneratedNameAllocator()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Names, Is.Not.Null);
        }
    }
}
