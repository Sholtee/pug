/********************************************************************************
* LoweringContextTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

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
        private static LoweringContext CreateContext(CancellationToken cancellationToken = default)
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<DoctypeNode>
            (
                static (node, _, output) => output.Add
                (
                    ExpressionStatement
                    (
                        IdentifierName(node.Type.Name)
                    )
                )
            );

            return new LoweringContext
            (
                rules,
                LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
                null,
                DocumentMode.NonTerse,
                cancellationToken
            );
        }

        private static LoweringContext CreateContext(bool requiresSerializableOutput)
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(object), "Views/Page.pug", dependencyCollector, requiresSerializableOutput);

            return new LoweringContext(new LoweringRuleSet(), request, dependencyCollector, DocumentMode.NonTerse);
        }

        private static SourceSpan CreateSourceSpan() => new
        (
            new SourceDocument("Views/Page.pug"),
            new SourceLocation(2, 3),
            new SourceLocation(4, 5)
        );

        private static CompilationUnitSyntax CreateUnit(params StatementSyntax[] statements) => CompilationUnit().AddMembers
        (
            ClassDeclaration("Page").AddMembers
            (
                MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "Render")
                    .WithBody(Block(statements))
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

        [Test]
        public void SetSourceMapping_SourceShouldBeAppliedImmediatelyWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            ExpressionSyntax expression = IdentifierName("value");
            SourceSpan source = CreateSourceSpan();

            ExpressionSyntax mapped = context.SetSourceMapping(new CSharpSyntax<ExpressionSyntax>(expression, source));

            Assert.That(mapped.ToFullString(), Is.EqualTo(expression.WithSourceMapping(source).ToFullString()));
        }

        [Test]
        public void SetSourceMapping_SourceShouldUseExpressionPlaceholderWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);

            ExpressionSyntax mapped = context.SetSourceMapping(new CSharpSyntax<ExpressionSyntax>(ParseExpression("first + second"), CreateSourceSpan()));

            Assert.Multiple(() =>
            {
                Assert.That(mapped, Is.TypeOf<IdentifierNameSyntax>());
                Assert.That(mapped.ContainsAnnotations, Is.True);
            });
        }

        [Test]
        public void SetSourceMapping_SourceShouldUseStatementPlaceholderWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            StatementSyntax statement = ParseStatement("{ first(); second(); }");

            StatementSyntax mapped = context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(statement, CreateSourceSpan()));

            Assert.Multiple(() =>
            {
                Assert.That(mapped, Is.TypeOf<EmptyStatementSyntax>());
                Assert.That(mapped.ContainsAnnotations, Is.True);
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SetSourceMapping_NullSourceShouldReturnOriginalStatement(bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            StatementSyntax statement = ParseStatement("Call();");

            Assert.That(context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(statement, null)), Is.SameAs(statement));
        }

        [Test]
        public void SetSourceMapping_StatementSourceShouldBeAppliedImmediatelyWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            StatementSyntax statement = ParseStatement("Call();");
            SourceSpan source = CreateSourceSpan();

            StatementSyntax mapped = context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(statement, source));

            Assert.That(mapped.ToFullString(), Is.EqualTo(statement.WithSourceMapping(source).ToFullString()));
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
            ExpressionSyntax expression = context.SetSourceMapping(new CSharpSyntax<ExpressionSyntax>(IdentifierName("value"), CreateSourceSpan()));
            MethodDeclarationSyntax method = MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "Render")
                .WithBody(Block(ExpressionStatement(expression)));

            CompilationUnitSyntax
                unit = CompilationUnit().AddMembers(ClassDeclaration("Page").AddMembers(method)),
                finalized = context.FinalizeUnit(unit);

            Assert.Multiple(() =>
            {
                Assert.That(finalized.ToFullString(), Does.StartWith("#line hidden\n"));
                Assert.That(finalized.ToFullString(), Does.Contain("#line (2, 3) - (4, 5) \"Views/Page.pug\"\n"));
                Assert.That(finalized.DescendantNodes().OfType<IdentifierNameSyntax>().Single().Identifier.ValueText, Is.EqualTo("value"));
            });
        }

        [Test]
        public void FinalizeUnit_StatementMappingsShouldRemainAppliedWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            StatementSyntax statement = context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(ParseStatement("Call();"), CreateSourceSpan()));
            CompilationUnitSyntax unit = CreateUnit(statement);

            Assert.That(context.FinalizeUnit(unit), Is.SameAs(unit));
        }

        [Test]
        public void Lower_BlockShouldAppendToExistingOutput()
        {
            LoweringContext context = CreateContext();
            List<StatementSyntax> output = [ExpressionStatement(IdentifierName("existing"))];

            context.Lower
            (
                new Block(new DoctypeNode(default, DocType.Parse("statement"))),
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
        public void Lower_CanceledTokenShouldStopLowering()
        {
            CancellationToken cancellationToken = new(canceled: true);
            LoweringContext context = CreateContext(cancellationToken);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => context.Lower(new Block(new DoctypeNode(default, DocType.Parse("statement"))))
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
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
                    new DoctypeNode(default, DocType.Parse("first")),
                    new DoctypeNode(default, DocType.Parse("second"))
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

            SyntaxList<StatementSyntax> statements = context.Lower(new Block(new DoctypeNode(default, DocType.Parse("statement"))));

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
                context.LowerAsBlock(new Block(new DoctypeNode(default, DocType.Parse("statement")))).NormalizeWhitespace(eol: Environment.NewLine).ToFullString(),
                Is.EqualTo(string.Join(Environment.NewLine, "{", "    statement;", "}"))
            );
        }

        [Test]
        public void Constructor_ShouldExposeRequest()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            LoweringContext context = new(rules, request, null, DocumentMode.NonTerse);

            Assert.That(context.Request, Is.SameAs(request));
        }

        [Test]
        public void Constructor_ShouldExposeDependencyCollector()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();
            LoweringContext context = new(rules, request, dependencyCollector, DocumentMode.NonTerse);

            Assert.That(context.DependencyCollector, Is.SameAs(dependencyCollector));
        }

        [Test]
        public void Constructor_ShouldExposeDocumentMode()
        {
            LoweringContext context = new
            (
                new LoweringRuleSet(),
                LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
                null,
                DocumentMode.Xml
            );

            Assert.That(context.DocumentMode, Is.EqualTo(DocumentMode.Xml));
        }

        [Test]
        public void Constructor_ShouldCreateHtmlWriterIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.HtmlWriter.ToString(), Is.EqualTo("__pug_htmlWriter"));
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

            Assert.That(context.Options.ToString(), Is.EqualTo("__pug_options"));
        }

        [Test]
        public void Options_ShouldReturnCachedExpression()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Options, Is.SameAs(context.Options));
        }

        [Test]
        public void Constructor_ShouldCreateOutputIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Output.ToString(), Is.EqualTo("__pug_output"));
        }

        [Test]
        public void Output_ShouldReturnCachedExpression()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Output, Is.SameAs(context.Output));
        }

        [Test]
        public void Constructor_ShouldCreateGeneratedNameAllocator()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Names, Is.Not.Null);
        }
    }
}
