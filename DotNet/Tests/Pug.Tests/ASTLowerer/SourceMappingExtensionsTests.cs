/********************************************************************************
* SourceMappingExtensionsTests.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
    using Parser;

    [TestFixture]
    internal sealed class SourceMappingExtensionsTests
    {
        private static CSharpSyntax<StatementSyntax> Statement(string text) => new
        (
            ParseStatement(text),
            null
        );

        [TestCase(0, "\n#pragma warning restore\n#line (2, 3) - (5, 12) \"Views/Page.pug\"\n\n    First();\n")]
        [TestCase(1, "    Middle();\n")]
        [TestCase(2, "    Last();\n#line default\n#line hidden\n\n#pragma warning disable\n")]
        public void GetMappedStatement_ShouldMapOnlyBlockBoundaries(int index, string expected)
        {
            CodeNode block = new
            (
                new SourceSpan
                (
                    new SourceDocument("Views/Page.pug"),
                    new SourceLocation(2, 3),
                    new SourceLocation(5, 12)
                ),
                [
                    Statement("\n    First();\n"),
                    Statement("    Middle();\n"),
                    Statement("    Last();")
                ]
            );

            Assert.That(block.GetMappedStatement(index).ToFullString(), Is.EqualTo(expected));
        }

        [Test]
        public void GetMappedStatement_ShouldSurroundASingleStatementIncludingItsTrivia()
        {
            CodeNode block = new
            (
                new SourceSpan
                (
                    new SourceDocument("Page.pug"),
                    new SourceLocation(1, 1),
                    new SourceLocation(2, 18)
                ),
                [Statement("\n  Call(); // keep")]
            );

            Assert.That
            (
                block.GetMappedStatement(0).ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n#line (1, 1) - (2, 18) \"Page.pug\"\n" +
                    "\n  Call(); // keep\n#line default\n#line hidden\n\n#pragma warning disable\n"
                )
            );
        }

        [Test]
        public void WithHiddenSourceMapping_ShouldPrependDirectiveAndPreserveExistingTrivia()
        {
            Assert.That
            (
                CompilationUnit().WithLeadingTrivia(Comment("// generated"), LineFeed).WithHiddenSourceMapping().ToFullString(),
                Is.EqualTo("#line hidden\n// generated\n")
            );
        }

        [Test]
        public void WithSourceMapping_ShouldSurroundExpressionWithDirectivesAndPreserveTrivia()
        {
            ExpressionSyntax expression = IdentifierName("value")
                .WithLeadingTrivia(Comment("/* before */"))
                .WithTrailingTrivia(Comment("/* after */"));
            SourceSpan span = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(4, 5)
            );

            ExpressionSyntax mapped = expression.WithSourceMapping(span);

            Assert.That
            (
                mapped.ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n/* before */\n#line (2, 3) - (4, 5) \"Views/Page.pug\"\n" +
                    "value\n#line default\n#line hidden\n/* after */\n#pragma warning disable\n"
                )
            );
        }

        // The generated cast type has the same text as the operand, which starts after "(value)(".
        [Test]
        public void WithSourceMapping_ShouldMeasureThePrefixBeforeTheWrappedOperand()
        {
            ExpressionSyntax expression = IdentifierName("value");
            SourceSpan span = new
            (
                new SourceDocument("Page.pug"),
                new SourceLocation(1, 1),
                new SourceLocation(1, 6)
            );

            ExpressionSyntax mapped = expression.WithSourceMapping
            (
                span,
                static operand => CastExpression
                (
                    IdentifierName("value"),
                    ParenthesizedExpression(operand)
                )
            );

            Assert.That(mapped.ToFullString(), Does.Contain("#line (1, 1) - (1, 6) 8 \"Page.pug\""));
        }

        [TestCase(null, "<anonymous>")]
        [TestCase("Views\\Page.pug", "Views\\Page.pug")]
        [TestCase("Views/%\"Page\"\r\n\u0085\u2028\u2029.pug", "Views/%25%22Page%22%0D%0A%C2%85%E2%80%A8%E2%80%A9.pug")]
        public void WithSourceMapping_ShouldEscapeDirectivePath(string? documentName, string expectedPath)
        {
            SourceSpan span = new
            (
                documentName is null ? null : new SourceDocument(documentName),
                new SourceLocation(1, 1),
                new SourceLocation(1, 6)
            );

            ExpressionSyntax mapped = IdentifierName("value").WithSourceMapping(span);

            Assert.That(mapped.ToFullString(), Does.Contain($"#line (1, 1) - (1, 6) \"{expectedPath}\"\n"));
        }
    }
}
