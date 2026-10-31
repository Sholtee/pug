/********************************************************************************
* TokenTests.RenderedExpression.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class RenderedExpressionTokenTests : ExpressionTokenTest
    {
        [TestCase("=title", "title", true)]
        [TestCase("!=html", "html", false)]
        [TestCase("= title", "title", true)]
        [TestCase("!= html", "html", false)]
        [TestCase("=   title", "title", true)]
        [TestCase("!=\thtml", "html", false)]
        [TestCase("= title ", "title", true)]
        [TestCase("!= html\t", "html", false)]
        [TestCase("= items[0] + 1", "items[0] + 1", true)]
        public static void TryTokenize_ShouldReturnRenderedExpression(string input, string value, bool mustEscape)
        {
            using SourceReader source = new(new StringReader(input));

            RenderedExpressionToken token = AssertExpressionToken<RenderedExpressionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
        }

        [TestCase("= title", "\n")]
        [TestCase("= title", "\r\n")]
        [TestCase("= title \t", "\n")]
        [TestCase("= title \t", "\r\n")]
        [TestCase("!= title \t", "\n")]
        [TestCase("!= title \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string input, string lineBreak)
        {
            using SourceReader source = new(new StringReader(input + lineBreak + "p= title"));

            AssertExpressionToken<RenderedExpressionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                "title"
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("= items[0", 10)]
        [TestCase("!= 'multiple characters'", 4)]
        [TestCase("= (items\n)", 9)]
        [TestCase("= title extra", 9)]
        [TestCase("!= title extra", 10)]
        public static void TryTokenize_ShouldReportInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<RenderedExpressionToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("= items[0")]
        [TestCase("!= title extra")]
        public static void TryTokenize_ShouldPreserveSourceOnError(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<RenderedExpressionToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("= ")]
        [TestCase("=\n")]
        [TestCase("= \t\r\n")]
        [TestCase("!=")]
        [TestCase("!= ")]
        [TestCase("!=\n")]
        [TestCase("!= \t\r\n")]
        [TestCase("!")]
        [TestCase("! code")]
        [TestCase("- var x = 10")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonRenderedExpressions(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<RenderedExpressionToken>(CreateStateFor(source));
        }
    }
}
