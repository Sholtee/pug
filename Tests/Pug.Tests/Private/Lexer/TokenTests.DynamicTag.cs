/********************************************************************************
* TokenTests.DynamicTag.cs                                                      *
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
    internal sealed class DynamicTagTokenTests
    {
        [TestCase("#{tagName}", "tagName")]
        [TestCase("#{tagFactory(\"section\")}", "tagFactory(\"section\")")]
        public static void TryTokenize_ShouldReturnDynamicTagToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(DynamicTagToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new DynamicTagToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterInterpolation()
        {
            SourceReader source = new(new StringReader("#{tagName}.class"));

            Token token = TokenTest.AssertTokenizes(DynamicTagToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new DynamicTagToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 11),
                    Value = "tagName"
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 11)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo(".class"));
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("!")]
        [TestCase("#tagName")]
        [TestCase("!tagName")]
        [TestCase("!{}")]
        [TestCase("!{tagName}")]
        public static void TryTokenize_ShouldRejectNonDynamicTagToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(DynamicTagToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("#{}")]
        [TestCase("#{tagName")]
        [TestCase("#{tagName\n}")]
        public static void TryTokenize_ShouldThrowForInvalidInterpolationExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(DynamicTagToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
