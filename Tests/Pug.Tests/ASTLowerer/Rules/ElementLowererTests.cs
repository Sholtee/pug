/********************************************************************************
* ElementLowererTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Exceptions;
    using Parser;
    using Properties;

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
        public void Lower_EscapedValueAttributeShouldUseDefaultEscaping()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttribute(default, "title", CSharp(IdentifierName("title")), true)]
                )
            );

            AssertCode(nameof(Lower_EscapedValueAttributeShouldUseDefaultEscaping), output);
        }

        [Test]
        public void Lower_BooleanAttributeShouldUseNameOnlyConstructor()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttribute(default, "disabled", null, true)]
                )
            );

            AssertCode(nameof(Lower_BooleanAttributeShouldUseNameOnlyConstructor), output);
        }

        [Test]
        public void Lower_EscapedAttributeSpreadShouldUseDefaultEscaping()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div")),
                    [new ElementAttributeSpread(default, CSharp(IdentifierName("defaults")), true)]
                )
            );

            AssertCode(nameof(Lower_EscapedAttributeSpreadShouldUseDefaultEscaping), output);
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

        [Test]
        public void Lower_VoidElementWithContentShouldThrowSourceException()
        {
            SourceException exception = Assert.Throws<SourceException>
            (
                () => Lower
                (
                    CreateElement
                    (
                        LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("img")),
                        body: new Block
                        (
                            CreateElement(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("span")))
                        )
                    )
                )
            )!;

            Assert.Multiple(() =>
            {
                Assert.That
                (
                    exception.Diagnostics[0].Message,
                    Is.EqualTo(string.Format(CultureInfo.InvariantCulture, Resources.ElementLowerer_SelfClosingContent, "img"))
                );
                Assert.That(exception.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Lowering));
            });
        }
    }
}
