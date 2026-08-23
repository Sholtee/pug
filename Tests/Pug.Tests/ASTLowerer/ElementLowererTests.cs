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
        public void Lower_StaticElementShouldWriteStartAndFullEnd()
        {
            List<StatementSyntax> output = Lower
            (
                CreateElement
                (
                    LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("div"))
                )
            );

            AssertCode(nameof(Lower_StaticElementShouldWriteStartAndFullEnd), output);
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

            AssertCode(nameof(Lower_AttributesShouldPreserveSourceOrderAndConstructorSemantics), output);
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

            AssertCode(nameof(Lower_ShouldPreserveNestedElementOrder), output);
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
