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

    [TestFixture]
    internal sealed class SourceMappingExtensionsTests
    {
        [Test]
        public void WithHiddenSourceMapping_ShouldPrependDirectiveAndPreserveExistingTrivia()
        {
            CompilationUnitSyntax unit = CompilationUnit().WithLeadingTrivia(Comment("// generated"), LineFeed);

            CompilationUnitSyntax mapped = unit.WithHiddenSourceMapping();

            Assert.That(mapped.ToFullString(), Is.EqualTo("#line hidden\n// generated\n"));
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
                    "\n/* before */\n#line (2, 3) - (4, 5) \"Views/Page.pug\"\n" +
                    "value\n#line default\n#line hidden\n/* after */\n"
                )
            );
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
