/********************************************************************************
* LoweringContextTests.cs                                                      *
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

            return new LoweringContext(rules, new LoweringRequest(IdentifierName("PageData")), null);
        }
        #endregion

        [Test]
        public void Lower_ShouldAppendStatementsInNodeOrder()
        {
            LoweringContext context = CreateContext();
            List<StatementSyntax> output = [ExpressionStatement(IdentifierName("existing"))];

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
                Assert.That(output, Has.Count.EqualTo(3));
                Assert.That(output[0].ToString(), Is.EqualTo("existing;"));
                Assert.That(output[1].ToString(), Is.EqualTo("first;"));
                Assert.That(output[2].ToString(), Is.EqualTo("second;"));
            });
        }

        [Test]
        public void Lower_ShouldCreateStatementList()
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
        public void LowerAsBlock_ShouldCreateBlock()
        {
            LoweringContext context = CreateContext();

            Assert.That
            (
                context.LowerAsBlock(new Block(new DoctypeNode(default, "statement"))).NormalizeWhitespace().ToFullString(),
                Is.EqualTo(string.Join(Environment.NewLine, "{", "    statement;", "}"))
            );
        }

        [Test]
        public void Constructor_ShouldExposeOperationState()
        {
            LoweringRuleSet rules = new();
            LoweringRequest request = new(IdentifierName("PageData"));
            CompilationContext compilationContext = CompilationContext.CreateDefault();
            LoweringContext context = new(rules, request, compilationContext);

            Assert.Multiple(() =>
            {
                Assert.That(context.Request, Is.SameAs(request));
                Assert.That(context.CompilationContext, Is.SameAs(compilationContext));
                Assert.That(context.HtmlWriter.ToString(), Is.EqualTo("htmlWriter"));
                Assert.That(context.HtmlWriter, Is.SameAs(context.HtmlWriter));
                Assert.That(context.Options.ToString(), Is.EqualTo("options"));
                Assert.That(context.Options, Is.SameAs(context.Options));
                Assert.That(context.Names, Is.Not.Null);
            });
        }
    }
}
