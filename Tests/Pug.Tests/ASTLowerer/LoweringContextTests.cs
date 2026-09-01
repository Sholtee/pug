/********************************************************************************
* LoweringContextTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Parser;

    [TestFixture]
    internal sealed class LoweringContextTests
    {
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

            return new LoweringContext(rules, LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate"), null);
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
                context.LowerAsBlock(new Block(new DoctypeNode(default, "statement"))).NormalizeWhitespace().ToFullString(),
                Is.EqualTo(string.Join(Environment.NewLine, "{", "    statement;", "}"))
            );
        }

        [Test]
        public void Constructor_ShouldExposeRequest()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate");
            LoweringContext context = new(rules, request, null);

            Assert.That(context.Request, Is.SameAs(request));
        }

        [Test]
        public void Constructor_ShouldExposeCompilationContext()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate");
            CompilationContext compilationContext = CompilationContext.CreateDefault();
            LoweringContext context = new(rules, request, compilationContext);

            Assert.That(context.CompilationContext, Is.SameAs(compilationContext));
        }

        [Test]
        public void Constructor_ShouldCreateHtmlWriterIdentifier()
        {
            LoweringContext context = CreateContext();

            Assert.That(context.HtmlWriter.ToString(), Is.EqualTo("htmlWriter"));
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

            Assert.That(context.Options.ToString(), Is.EqualTo("options"));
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
