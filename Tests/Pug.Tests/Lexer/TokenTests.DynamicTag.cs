/********************************************************************************
* TokenTests.DynamicTag.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class DynamicTagTokenTests : ExpressionTokenTest
    {
        [TestCase("#{tagName}", "tagName")]
        [TestCase("#{tagFactory(\"section\")}", "tagFactory(\"section\")")]
        [TestCase("#{ \t tagName \t }", "tagName")]
        [TestCase("#{new { Name = \"section\" }.Name}", "new { Name = \"section\" }.Name")]
        [TestCase("#{tagFactory(\"}\")}", "tagFactory(\"}\")")]
        public static void TryTokenize_ShouldReturnDynamicTag(string input, string expression)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<DynamicTagToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                expression
            );
        }

        [Test]
        public static void TryTokenize_ShouldRetainEmptyExpression()
        {
            using SourceReader source = new(new StringReader("#{}"));

            DynamicTagToken token = AssertTokenizesWithError<DynamicTagToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    // The closer gives the token a boundary even though its expression is missing.
                    Assert.That(token.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 3)));
                }
            );
        }

        [TestCase("")]
        [TestCase(".class")]
        [TestCase("(id=\"tag\")")]
        [TestCase(" text")]
        [TestCase("\n")]
        public static void TryTokenize_ShouldConsumeInterpolation(string suffix)
        {
            using SourceReader source = new(new StringReader("#{tagName}" + suffix));

            AssertTokenizes<DynamicTagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 11)));
                    Assert.That(source.Read(0, suffix.Length).ToString(), Is.EqualTo(suffix));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldUseCurrentLocation()
        {
            using SourceReader source = new(new StringReader("\n  #{tagName}"));
            source.Consume(3);

            AssertExpressionToken<DynamicTagToken>
            (
                CreateStateFor(source),
                new SourceLocation(2, 3),
                new SourceLocation(2, 13),
                "tagName"
            );
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("!")]
        [TestCase("tagName")]
        [TestCase("#tagName")]
        [TestCase("!tagName")]
        [TestCase("!{}")]
        [TestCase("!{tagName}")]
        [TestCase(" #{tagName}")]
        public static void TryTokenize_ShouldRejectInvalidPrefix(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DynamicTagToken>(CreateStateFor(source));
        }

        [TestCase("#{", 3)]
        [TestCase("#{tagName", 10)]
        [TestCase("#{tagName)", 10)]
        [TestCase("#{tagName\n}", 10)]
        public static void TryTokenize_ShouldReportInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<DynamicTagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("#{tagName")]
        public static void TryTokenize_ShouldPreserveSourceOnInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<DynamicTagToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
