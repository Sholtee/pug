/********************************************************************************
* TokenTests.DynamicTag.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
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
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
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
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 11),
                    Value = "tagName"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 11)));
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
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("#{}", 3)]
        [TestCase("#{tagName", 10)]
        [TestCase("#{tagName\n}", 10)]
        public static void TryTokenize_ShouldThrowForInvalidInterpolationExpression(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(DynamicTagToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
