/********************************************************************************
* FilterLowererTests.cs                                                         *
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
    internal sealed class FilterLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_ContentShouldPreserveSourceOrder()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode
                (
                    default,
                    "markdown",
                    [],
                    new Block
                    (
                        new TextNode(default, CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("# Welcome "))), false),
                        new TextNode(default, CSharp(IdentifierName("name")), false)
                    )
                )
            );

            AssertCode(nameof(Lower_ContentShouldPreserveSourceOrder), output);
        }

        [Test]
        public void Lower_ArgumentsShouldPreserveSourceOrder()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode
                (
                    default,
                    "markdown",
                    [
                        new ElementAttribute(default, "flavor", CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("commonmark"))), true),
                        new ElementAttribute(default, "sanitize", CSharp(LiteralExpression(SyntaxKind.TrueLiteralExpression)), false)
                    ],
                    Block.Empty
                )
            );

            AssertCode(nameof(Lower_ArgumentsShouldPreserveSourceOrder), output);
        }

        [Test]
        public void Lower_WithoutContentOrArgumentsShouldUseShortOverload()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode(default, "plain", [], Block.Empty)
            );

            AssertCode(nameof(Lower_WithoutContentOrArgumentsShouldUseShortOverload), output);
        }

        [Test]
        public void Lower_WithOnlyContentShouldPassEmptyArguments()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode
                (
                    default,
                    "plain",
                    [],
                    new Block(new TextNode(default, CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("content"))), false))
                )
            );

            AssertCode(nameof(Lower_WithOnlyContentShouldPassEmptyArguments), output);
        }

        [Test]
        public void Lower_WithOnlyArgumentsShouldPassEmptyContent()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode
                (
                    default,
                    "plain",
                    [new ElementAttribute(default, "enabled", CSharp(LiteralExpression(SyntaxKind.TrueLiteralExpression)), true)],
                    Block.Empty
                )
            );

            AssertCode(nameof(Lower_WithOnlyArgumentsShouldPassEmptyContent), output);
        }
    }
}
