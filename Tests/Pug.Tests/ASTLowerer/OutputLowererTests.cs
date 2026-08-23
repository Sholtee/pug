/********************************************************************************
* OutputLowererTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class OutputLowererTests
    {
        #region Private
        private sealed record SeparatorNode(SourceSpan Source) : Node(Source);

        private static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            new LoweringRequest(IdentifierName("PageData")),
            null
        );

        private static TextNode CreateLiteral(string value) => new
        (
            default,
            LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value)),
            true
        );

        private static TextNode CreateRendered(string expression, bool mustEscape) => new
        (
            default,
            ParseExpression(expression),
            mustEscape
        );

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace().ToFullString();
        #endregion

        [Test]
        public void Lower_ShouldWrapStaticTextAsEscaped()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            rules.Lower(CreateLiteral("Text content"), CreateContext(rules), output);

            Assert.That(Normalize(output[0]), Is.EqualTo("global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Escaped(\"Text content\"));"));
        }

        [Test]
        public void Lower_ShouldPreserveUnescapedStringLiteralAsTrusted()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            rules.Lower(CreateRendered("\"<strong>raw</strong>\"", false), CreateContext(rules), output);

            Assert.That
            (
                Normalize(output[0]),
                Is.EqualTo("global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Trusted(\"<strong>raw</strong>\"));")
            );
        }

        [TestCase(true, "Escaped")]
        [TestCase(false, "Trusted")]
        public void Lower_ShouldWrapRenderedExpression(bool mustEscape, string factory)
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            rules.Lower(CreateRendered("expression", mustEscape), CreateContext(rules), output);

            Assert.That
            (
                Normalize(output[0]),
                Is.EqualTo($"global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.{factory}(expression));")
            );
        }

        [Test]
        public void Lower_ShouldBatchAdjacentTextNodes()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            CreateContext(rules).Lower
            (
                new Block
                (
                    CreateLiteral("Text "),
                    CreateRendered("expression", true),
                    CreateLiteral(" and "),
                    CreateRendered("trustedMarkup", false)
                ),
                output
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(1));
                Assert.That
                (
                    Normalize(output[0]),
                    Is.EqualTo
                    (
                        "global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Escaped(\"Text \"), global::Pug.Runtime.ContentItem.Escaped(expression), global::Pug.Runtime.ContentItem.Escaped(\" and \"), global::Pug.Runtime.ContentItem.Trusted(trustedMarkup));"
                    )
                );
            });
        }

        [Test]
        public void Lower_OutputNodeShouldPreserveNestedNodeOrder()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault().Register<SeparatorNode>
            (
                static (_, _, output) => output.Add(ExpressionStatement(IdentifierName("separator")))
            );
            List<StatementSyntax> output = [];
            OutputNode node = new
            (
                default,
                new Block
                (
                    CreateLiteral("Before "),
                    CreateRendered("value", true),
                    new SeparatorNode(default),
                    CreateLiteral(" after")
                )
            );

            rules.Lower(node, CreateContext(rules), output);

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(3));
                Assert.That(Normalize(output[0]), Is.EqualTo("global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Escaped(\"Before \"), global::Pug.Runtime.ContentItem.Escaped(value));"));
                Assert.That(Normalize(output[1]), Is.EqualTo("separator;"));
                Assert.That(Normalize(output[2]), Is.EqualTo("global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Escaped(\" after\"));"));
            });
        }

        [Test]
        public void Lower_ShouldNotMergeWithTemplateCode()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            CreateContext(rules).Lower
            (
                new Block
                (
                    new CodeNode(default, SingletonList<StatementSyntax>(ParseStatement("htmlWriter.WriteContent(\"manual\");"))),
                    CreateLiteral("generated")
                ),
                output
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteContent(\"manual\");"));
                Assert.That(Normalize(output[1]), Is.EqualTo("global::Pug.Runtime.HtmlWriterExtensions.WriteContent(htmlWriter, global::Pug.Runtime.ContentItem.Escaped(\"generated\"));"));
            });
        }

        [Test]
        public void Lower_EmptyOutputNodeShouldProduceNoStatements()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];

            rules.Lower(new OutputNode(default, Block.Empty), CreateContext(rules), output);

            Assert.That(output, Is.Empty);
        }
    }
}
