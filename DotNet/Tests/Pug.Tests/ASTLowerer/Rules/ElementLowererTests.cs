/********************************************************************************
* ElementLowererTests.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class ElementLowererTests : LowererTestsBase
    {
        #region Private
        private static ElementNode CreateElement(ExpressionSyntax name, IReadOnlyList<ElementAttributeItem>? attributes = null, bool isSelfClosing = false, Block? body = null) => new
        (
            default,
            CSharp(name),
            attributes ?? [],
            isSelfClosing,
            body ?? Block.Empty
        );
        #endregion

        [Test]
        public void Lower_StaticElementShouldWriteFullElement()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div"))
                )
            );

            AssertCode(nameof(Lower_StaticElementShouldWriteFullElement), output);
        }

        [TestCase(DocumentMode.Html, "__pug_htmlWriter.WriteEmptyElement(true);")]
        [TestCase(DocumentMode.NonTerse, "__pug_htmlWriter.WriteEmptyElement(false);")]
        [TestCase(DocumentMode.Xml, "__pug_htmlWriter.WriteFullEndElement();")]
        public void Lower_ShouldRespectDocumentModeForVoidTagNames(DocumentMode documentMode, string expected)
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            LoweringContext context = new
            (
                rules,
                LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
                [],
                null,
                documentMode
            );
            List<StatementSyntax> output = [];

            rules.Lower(CreateElement(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("img"))), context, output);

            Assert.That(output[output.Count - 1].ToString(), Is.EqualTo(expected));
        }

        [Test]
        public void Lower_DynamicSelfClosingElementShouldEvaluateNameOnce()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement(IdentifierName("elementName"), isSelfClosing: true)
            );

            AssertCode(nameof(Lower_DynamicSelfClosingElementShouldEvaluateNameOnce), output);
        }

        [Test]
        public void Lower_AttributesShouldPreserveSourceOrder()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [
                        new ElementAttribute(default, "first", CSharp(IdentifierName("firstValue")), true),
                        new ElementAttribute(default, "second", CSharp(IdentifierName("secondValue")), true),
                        new ElementAttribute(default, "third", CSharp(IdentifierName("thirdValue")), true)
                    ]
                )
            );

            AssertCode(nameof(Lower_AttributesShouldPreserveSourceOrder), output);
        }

        [Test]
        public void Lower_UnescapedValueAttributeShouldPassFalseEscapingFlag()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttribute(default, "class", CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("primary"))), false)]
                )
            );

            AssertCode(nameof(Lower_UnescapedValueAttributeShouldPassFalseEscapingFlag), output);
        }

        [Test]
        public void Lower_EscapedValueAttributeShouldPassTrueEscapingFlag()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttribute(default, "title", CSharp(IdentifierName("title")), true)]
                )
            );

            AssertCode(nameof(Lower_EscapedValueAttributeShouldPassTrueEscapingFlag), output);
        }

        [Test]
        public void Lower_BooleanAttributeShouldPassOnlyNameToFactory()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttribute(default, "disabled", null, true)]
                )
            );

            AssertCode(nameof(Lower_BooleanAttributeShouldPassOnlyNameToFactory), output);
        }

        [Test]
        public void Lower_EscapedAttributeSpreadShouldPassTrueEscapingFlag()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttributeSpread(default, CSharp(IdentifierName("defaults")), true)]
                )
            );

            AssertCode(nameof(Lower_EscapedAttributeSpreadShouldPassTrueEscapingFlag), output);
        }

        [Test]
        public void Lower_UnescapedAttributeSpreadShouldPassFalseEscapingFlag()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttributeSpread(default, CSharp(IdentifierName("overrides")), false)]
                )
            );

            AssertCode(nameof(Lower_UnescapedAttributeSpreadShouldPassFalseEscapingFlag), output);
        }

        [Test]
        public void Lower_NestedElementsShouldPreserveSourceOrder()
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

            AssertCode(nameof(Lower_NestedElementsShouldPreserveSourceOrder), output);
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
                        new CodeNode(default, CSharp(SingletonList(ParseStatement("string text = \"PUG\";")))),
                        child
                    )
                )
            );

            AssertCode(nameof(Lower_CodeBodyShouldBeScopedToElement), output);
        }
    }
}
