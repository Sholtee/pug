/********************************************************************************
* TokenTests.TextInterpolation.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class TextInterpolationTokenTests : ExpressionTokenTest
    {
        [TestCase("#{name}", "name", true)]
        [TestCase("!{html}", "html", false)]
        [TestCase("#{  name \t }", "name", true)]
        [TestCase("!{  html \t }", "html", false)]
        [TestCase("#{new { Name = name }}", "new { Name = name }", true)]
        [TestCase("!{\"}\"}", "\"}\"", false)]
        public static void TryTokenize_ShouldParseInterpolation(string input, string expression, bool mustEscape)
        {
            using SourceReader source = new(new StringReader(input));

            TextInterpolationToken token = AssertExpressionToken<TextInterpolationToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                expression
            );
            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
        }

        [TestCase("#{}", true)]
        [TestCase("!{}", false)]
        public static void TryTokenize_ShouldRetainEmptyExpression(string input, bool mustEscape)
        {
            using SourceReader source = new(new StringReader(input));

            TextInterpolationToken token = AssertTokenizesWithError<TextInterpolationToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    // The closer gives the token a boundary even though its expression is missing.
                    Assert.That(token.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 3)));
                }
            );
        }

        [TestCase("#{name}!", '!')]
        [TestCase("!{html}!", '!')]
        [TestCase("#{name}\nnext", '\n')]
        public static void TryTokenize_ShouldStopAfterInterpolation(string input, char nextCharacter)
        {
            using SourceReader source = new(new StringReader(input));

            AssertTokenizes<TextInterpolationToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 8)));
                    Assert.That(source.Peek(0), Is.EqualTo(nextCharacter));
                }
            );
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("!")]
        [TestCase("#name")]
        [TestCase("!html")]
        [TestCase("@{name}")]
        [TestCase("# {name}")]
        [TestCase("! {html}")]
        [TestCase(@"\#{name}")]
        [TestCase(@"\!{html}")]
        public static void TryTokenize_ShouldRejectNonInterpolation(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TextInterpolationToken>(CreateStateFor(source));
        }

        [TestCase("#{name", 7)]
        [TestCase("!{html", 7)]
        [TestCase("#{name\n}", 7)]
        [TestCase("!{html\r\n}", 7)]
        public static void TryTokenize_ShouldReportInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<TextInterpolationToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
