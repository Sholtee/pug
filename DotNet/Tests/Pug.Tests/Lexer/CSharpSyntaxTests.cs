/********************************************************************************
* CSharpSyntaxTests.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class CSharpSyntaxTests
    {
        [Test]
        public static void Empty_ShouldRepresentMissingExpression()
        {
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(CSharpSyntax.Empty.Syntax.IsMissing, Is.True);
                    Assert.That(CSharpSyntax.Empty.SourceSpan, Is.Null);
                    Assert.That(CSharpSyntax.Empty.ToFullString(), Is.Empty);
                    Assert.That(CSharpSyntax.Empty.ToString(), Is.Empty);
                }
            );
        }

        [Test]
        public static void Constructor_ShouldCaptureTheParsedSyntaxSpan()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("prefix value suffix"), document);
            ExpressionSyntax syntax = SyntaxFactory.ParseExpression(" value ");

            CSharpSyntax<ExpressionSyntax> actual = new(source, 6, syntax);

            Assert.That
            (
                actual.SourceSpan,
                Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 8), new SourceLocation(1, 13)))
            );
        }

        [TestCase("  1 +\n  #warning inner\n  2")]
        // When Roslyn skips the unexpected second operand, its directive is inside skipped trivia.
        [TestCase("1\n#warning skipped\n2")]
        public static void Constructor_ShouldExcludeInternalDirectivesFromLeadingTrivia(string expression)
        {
            using SourceReader source = new
            (
                new StringReader(expression)
            );
            ExpressionSyntax syntax = SyntaxFactory.ParseExpression(expression);

            CSharpSyntax<ExpressionSyntax> actual = new(source, 0, syntax);

            Assert.That(actual.LeadingTriviaStart, Is.Null);
        }

        [Test]
        public static void WithoutOuterWhitespaceTrivia_ShouldPreserveCommentsAndSourceSpan()
        {
            SourceSpan sourceSpan = new(null, new SourceLocation(2, 3), new SourceLocation(2, 8));
            CSharpSyntax<ExpressionSyntax> syntax = new
            (
                SyntaxFactory.ParseExpression("  /* before */ value /* after */  ", consumeFullText: true),
                sourceSpan
            );

            CSharpSyntax<ExpressionSyntax> actual = syntax.WithoutOuterWhitespaceTrivia();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(actual.ToFullString(), Is.EqualTo("/* before */ value /* after */"));
                    Assert.That(actual.SourceSpan, Is.EqualTo(sourceSpan));
                }
            );
        }

        [Test]
        public static void WithoutOuterWhitespaceTrivia_ShouldKeepDirectiveAndTokenPositions()
        {
            const string c_expression = "   #warning inline\n  1";
            using SourceReader source = new
            (
                new StringReader("#{" + c_expression + "}")
            );
            CSharpSyntax<ExpressionSyntax> syntax = new
            (
                source,
                2,
                SyntaxFactory.ParseExpression(c_expression)
            );

            CSharpSyntax<ExpressionSyntax> trimmed = syntax.WithoutOuterWhitespaceTrivia();

            Assert.That(trimmed.LeadingTriviaStart, Is.EqualTo(new SourceLocation(1, 6)));
            Assert.That(trimmed.SourceSpan?.Start, Is.EqualTo(new SourceLocation(2, 3)));
        }
    }
}
