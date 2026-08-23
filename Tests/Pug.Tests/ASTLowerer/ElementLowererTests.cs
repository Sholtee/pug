/********************************************************************************
* ElementLowererTests.cs                                                        *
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
    internal sealed class ElementLowererTests
    {
        #region Private
        private static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            new LoweringRequest(IdentifierName("PageData")),
            null
        );

        private static ElementNode CreateElement(ExpressionSyntax name, IReadOnlyList<ElementAttributeItem>? attributes = null, bool isSelfClosing = false, Block? body = null) => new
        (
            default,
            name,
            attributes ?? [],
            isSelfClosing,
            body ?? Block.Empty
        );

        private static List<StatementSyntax> Lower(ElementNode node)
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];
            rules.Lower(node, CreateContext(rules), output);
            return output;
        }

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace().ToFullString();
        #endregion

        [Test]
        public void Lower_StaticElementShouldWriteStartAndFullEnd()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div"))
                )
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteStartElement(\"div\");"));
                Assert.That(Normalize(output[1]), Is.EqualTo("htmlWriter.WriteFullEndElement();"));
            });
        }

        [Test]
        public void Lower_DynamicSelfClosingElementShouldEvaluateNameOnce()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement(IdentifierName("elementName"), isSelfClosing: true)
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteStartElement((elementName).ToString());"));
                Assert.That(Normalize(output[1]), Is.EqualTo("htmlWriter.WriteEndElement();"));
            });
        }

        [Test]
        public void Lower_AttributesShouldPreserveSourceOrderAndConstructorSemantics()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [
                        new ElementAttribute(default, "class", LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("primary")), false),
                        new ElementAttribute(default, "title", IdentifierName("title"), true),
                        new ElementAttribute(default, "disabled", null!, true),
                        new ElementAttributeSpread(default, IdentifierName("defaults"), true),
                        new ElementAttributeSpread(default, IdentifierName("overrides"), false)
                    ]
                )
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(3));
                Assert.That
                (
                    Normalize(output[1]),
                    Is.EqualTo
                    (
                        "global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(htmlWriter, new global::Pug.Runtime.AttributeItem(\"class\", \"primary\", false), new global::Pug.Runtime.AttributeItem(\"title\", title), new global::Pug.Runtime.AttributeItem(\"disabled\"), new global::Pug.Runtime.AttributeItem(defaults), new global::Pug.Runtime.AttributeItem(overrides, false));"
                    )
                );
            });
        }

        [Test]
        public void Lower_ShouldPreserveNestedElementOrder()
        {
            ElementNode child = CreateElement
            (
                LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("span"))
            );
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    body: new Block(child)
                )
            );

            BlockSyntax body = (BlockSyntax) output[1];

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(3));
                Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteStartElement(\"div\");"));
                Assert.That(body.Statements, Has.Count.EqualTo(2));
                Assert.That(Normalize(body.Statements[0]), Is.EqualTo("htmlWriter.WriteStartElement(\"span\");"));
                Assert.That(Normalize(body.Statements[1]), Is.EqualTo("htmlWriter.WriteFullEndElement();"));
                Assert.That(Normalize(output[2]), Is.EqualTo("htmlWriter.WriteFullEndElement();"));
            });
        }

        [Test]
        public void Lower_CodeBodyShouldBeScopedToElement()
        {
            ElementNode child = CreateElement
            (
                LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("span"))
            );
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    body: new Block
                    (
                        new CodeNode(default, SingletonList(ParseStatement("string text = \"PUG\";"))),
                        child
                    )
                )
            );

            BlockSyntax body = (BlockSyntax) output[1];

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(3));
                Assert.That(body.Statements, Has.Count.EqualTo(3));
                Assert.That(Normalize(body.Statements[0]), Is.EqualTo("string text = \"PUG\";"));
                Assert.That(Normalize(body.Statements[1]), Is.EqualTo("htmlWriter.WriteStartElement(\"span\");"));
                Assert.That(Normalize(body.Statements[2]), Is.EqualTo("htmlWriter.WriteFullEndElement();"));
            });
        }
    }
}
