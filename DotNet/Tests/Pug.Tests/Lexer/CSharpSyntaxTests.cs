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

        [TestCase("  /* before */ value /* after */  ", 16, 21)]
        [TestCase("  /* before */ value /* after */", 16, 21)]
        [TestCase("/* before */ value /* after */  ", 14, 19)]
        [TestCase("/* before */ value /* after */", 14, 19)]
        public static void CreateTrimmed_ShouldPreserveCommentsAndSourceSpan(string expression, int startColumn, int endColumn)
        {
            using SourceReader source = new
            (
                new StringReader(expression)
            );

            CSharpSyntax<ExpressionSyntax> actual = CSharpSyntax<ExpressionSyntax>.CreateTrimmed
            (
                source,
                0,
                SyntaxFactory.ParseExpression(expression)
            );

            SourceSpan expected = new
            (
                null,
                new SourceLocation(1, startColumn),
                new SourceLocation(1, endColumn)
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(actual.ToFullString(), Is.EqualTo("/* before */ value /* after */"));
                    Assert.That(actual.SourceSpan, Is.EqualTo(expected));
                }
            );
        }

        [Test]
        public static void CreateTrimmed_ShouldKeepDirectiveAndTokenPositions()
        {
            const string c_expression = "   #warning inline\n  1  ";
            using SourceReader source = new
            (
                new StringReader("#{" + c_expression + "}")
            );

            CSharpSyntax<ExpressionSyntax> trimmed = CSharpSyntax<ExpressionSyntax>.CreateTrimmed
            (
                source,
                2,
                SyntaxFactory.ParseExpression(c_expression)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(trimmed.LeadingTriviaStart, Is.EqualTo(new SourceLocation(1, 6)));
                    Assert.That(trimmed.SourceSpan?.Start, Is.EqualTo(new SourceLocation(2, 3)));
                }
            );
        }
    }
}
