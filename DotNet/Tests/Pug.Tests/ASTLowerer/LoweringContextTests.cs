/********************************************************************************
* LoweringContextTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Parser;

    [TestFixture]
    internal sealed partial class LoweringContextTests : LowererTestsBase
    {
        private static LoweringContext CreateContext(CancellationToken cancellationToken = default) => new
        (
            LoweringRuleSet.CreateDefault(),
            LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
            [],
            null,
            DocumentMode.NonTerse,
            cancellationToken
        );

        private static CodeNode CreateCode(string statement) => new
        (
            default,
            CSharp
            (
                SingletonList(ParseStatement(statement))
            )
        );

        [Test]
        public void Lower_BlockShouldAppendToExistingOutput()
        {
            LoweringContext context = CreateContext();
            List<StatementSyntax> output = [ParseStatement("Before();")];

            context.Lower
            (
                new Block(CreateCode("After();")),
                output
            );

            Assert.That(output.Select(static statement => statement.ToString()), Is.EqualTo(new[] { "Before();", "After();" }));
        }

        [Test]
        public void Lower_CanceledTokenShouldStopLowering()
        {
            CancellationToken cancellationToken = new(canceled: true);
            LoweringContext context = CreateContext(cancellationToken);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => context.Lower
                (
                    new Block(CreateCode("Call();"))
                )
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
                    CreateCode("First();"),
                    CreateCode("Second();")
                ),
                output
            );

            Assert.That(output.Select(static statement => statement.ToString()), Is.EqualTo(new[] { "First();", "Second();" }));
        }

        [Test]
        public void Lower_BlockShouldReturnLoweredStatements()
        {
            LoweringContext context = CreateContext();

            SyntaxList<StatementSyntax> statements = context.Lower
            (
                new Block(CreateCode("Call();"))
            );

            Assert.That(statements.Select(static statement => statement.ToString()), Is.EqualTo(new[] { "Call();" }));
        }

        [Test]
        public void LowerAsBlock_ShouldWrapLoweredStatementsInBlock()
        {
            LoweringContext context = CreateContext();

            Assert.That
            (
                context.LowerAsBlock(new Block(CreateCode("Call();"))).NormalizeWhitespace(eol: "\n").ToFullString(),
                Is.EqualTo("{\n    Call();\n}")
            );
        }

        [Test]
        public void Constructor_ShouldExposeRequest()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            LoweringContext context = new(rules, request, [], null, DocumentMode.NonTerse);

            Assert.That(context.Request, Is.SameAs(request));
        }

        [Test]
        public void Constructor_ShouldExposeDependencyCollector()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(object), "Views/Page.pug", dependencyCollector);
            LoweringContext context = new
            (
                new LoweringRuleSet(),
                request,
                [],
                dependencyCollector,
                DocumentMode.NonTerse
            );

            Assert.That(context.DependencyCollector, Is.SameAs(dependencyCollector));
        }

        [Test]
        public void Constructor_ShouldExposeDocumentMode()
        {
            LoweringContext context = new
            (
                new LoweringRuleSet(),
                LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
                [],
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
        public void Constructor_ShouldCreateOptionsIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.Options.ToString(), Is.EqualTo("__pug_options"));
        }

        [Test]
        public void Constructor_ShouldCreateRequestIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.RenderRequest.ToString(), Is.EqualTo("__pug_request"));
        }

        [Test]
        public void Names_ShouldUseRequestCodeGenerationOptions()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration
            (
                SourceTypes.PageData,
                "Views/Page.pug",
                new CodeGenerationOptions
                {
                    InternalVariableNamePrefix = "_custom_"
                }
            );
            LoweringContext context = new
            (
                new LoweringRuleSet(),
                request,
                [],
                null,
                DocumentMode.NonTerse
            );

            Assert.That(context.Names.Allocate("entry"), Is.EqualTo("_custom_entry_0"));
        }
    }
}
