/********************************************************************************
* FilterLowererTests.cs                                                         *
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
    using Lexer;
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
                    [
                        new TextNode
                        (
                            default,
                            CSharpSyntax.FromStringLiteral("# Welcome "),
                            false
                        ),
                        new ElementNode
                        (
                            default,
                            CSharpSyntax.FromStringLiteral("span"),
                            [],
                            false,
                            Block.Empty
                        ),
                        new TextNode
                        (
                            default,
                            CSharp
                            (
                                IdentifierName("name")
                            ),
                            false
                        )
                    ]
                )
            );

            AssertCode(nameof(Lower_ContentShouldPreserveSourceOrder), output);
        }

        [Test]
        public void Lower_ShouldKeepAwaitedNestedContentInsideRenderCallback()
        {
            TextNode text = new
            (
                default,
                CSharp
                (
                    ParseExpression("await GetTextAsync()")
                ),
                true
            );
            ElementNode
                inner = Wrap("em", text),
                outer = Wrap("p", inner);

            List<StatementSyntax> output = Lower
            (
                new FilterNode(default, "plain", [], [outer])
            );

            AssertCode(nameof(Lower_ShouldKeepAwaitedNestedContentInsideRenderCallback), output);

            static ElementNode Wrap(string name, Node child) => new
            (
                default,
                CSharpSyntax.FromStringLiteral(name),
                [],
                false,
                new Block(child)
            );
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
                    []
                )
            );

            AssertCode(nameof(Lower_ArgumentsShouldPreserveSourceOrder), output);
        }

        [Test]
        public void Lower_WithoutContentOrArgumentsShouldUseShortOverload()
        {
            List<StatementSyntax> output = Lower
            (
                new FilterNode(default, "plain", [], [])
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
                    [
                        new TextNode
                        (
                            default,
                            CSharpSyntax.FromStringLiteral("content"),
                            false
                        )
                    ]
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
                    []
                )
            );

            AssertCode(nameof(Lower_WithOnlyArgumentsShouldPassEmptyContent), output);
        }
    }
}
