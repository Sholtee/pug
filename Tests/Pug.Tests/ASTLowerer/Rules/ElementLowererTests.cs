/********************************************************************************
* ElementLowererTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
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
            name,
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
                        new ElementAttribute(default, "first", IdentifierName("firstValue"), true),
                        new ElementAttribute(default, "second", IdentifierName("secondValue"), true),
                        new ElementAttribute(default, "third", IdentifierName("thirdValue"), true)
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
                    [new ElementAttribute(default, "class", LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("primary")), false)]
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
                    [new ElementAttribute(default, "title", IdentifierName("title"), true)]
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
                    [new ElementAttribute(default, "disabled", null!, true)]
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
                    [new ElementAttributeSpread(default, IdentifierName("defaults"), true)]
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
                    [new ElementAttributeSpread(default, IdentifierName("overrides"), false)]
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
                        new CodeNode(default, SingletonList(ParseStatement("string text = \"PUG\";"))),
                        child
                    )
                )
            );

            AssertCode(nameof(Lower_CodeBodyShouldBeScopedToElement), output);
        }
    }
}
