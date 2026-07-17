/********************************************************************************
* TokenTests.TextInterpolation.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class TextInterpolationTokenTests
    {
        [TestCase("#{name}", "name", true)]
        [TestCase("!{html}", "html", false)]
        public static void TryTokenize_ShouldReturnTextInterpolationToken(string input, string value, bool mustEscape)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(TextInterpolationToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextInterpolationToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value,
                    MustEscape = mustEscape
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterInterpolation()
        {
            SourceReader source = new(new StringReader("#{name}!"));

            Token token = TokenTest.AssertTokenizes(TextInterpolationToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextInterpolationToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 8),
                    Value = "name",
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 8)));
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

            TokenTest.AssertRejects(TextInterpolationToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("#{}")]
        [TestCase("!{}")]
        [TestCase("#{name")]
        [TestCase("!{html")]
        [TestCase("#{name\n}")]
        [TestCase("!{html\r\n}")]
        public static void TryTokenize_ShouldThrowForInvalidInterpolationExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(TextInterpolationToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
