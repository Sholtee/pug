/********************************************************************************
* TokenTests.TextInterpolation.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class TextInterpolationTokenTests : TokenTest
    {
        [TestCase("#{name}", "name", true)]
        [TestCase("!{html}", "html", false)]
        public static void TryTokenize_ShouldReturnTextInterpolationToken(string input, string value, bool mustEscape)
        {
            SourceReader source = new(new StringReader(input));

            TextInterpolationToken token = AssertExpressionToken<TextInterpolationToken>
            (
                AssertTokenizes<TextInterpolationToken>(new LexerState(source)),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterInterpolation()
        {
            SourceReader source = new(new StringReader("#{name}!"));

            TextInterpolationToken token = AssertExpressionToken<TextInterpolationToken>
            (
                AssertTokenizes<TextInterpolationToken>(new LexerState(source)),
                new SourceLocation(1, 1),
                new SourceLocation(1, 8),
                "name"
            );
            Assert.That(token.MustEscape, Is.True);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 8)));
            Assert.That(source.Peek(0), Is.EqualTo('!'));
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("!")]
        [TestCase("#name")]
        [TestCase("!html")]
        [TestCase(@"\#{name}")]
        public static void TryTokenize_ShouldRejectNonInterpolationToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            AssertRejects<TextInterpolationToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("#{}", 3)]
        [TestCase("!{}", 3)]
        [TestCase("#{name", 7)]
        [TestCase("!{html", 7)]
        [TestCase("#{name\n}", 7)]
        [TestCase("!{html\r\n}", 7)]
        public static void TryTokenize_ShouldThrowForInvalidInterpolationExpression(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<TextInterpolationToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
