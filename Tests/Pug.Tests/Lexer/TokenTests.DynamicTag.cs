/********************************************************************************
* TokenTests.DynamicTag.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class DynamicTagTokenTests : ExpressionTokenTest
    {
        [TestCase("#{tagName}", "tagName")]
        [TestCase("#{tagFactory(\"section\")}", "tagFactory(\"section\")")]
        public static void TryTokenize_ShouldReturnDynamicTagToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<DynamicTagToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterInterpolation()
        {
            using SourceReader source = new(new StringReader("#{tagName}.class"));

            AssertExpressionToken<DynamicTagToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, 11),
                "tagName"
            );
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
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DynamicTagToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("#{}", 3)]
        [TestCase("#{tagName", 10)]
        [TestCase("#{tagName\n}", 10)]
        public static void TryTokenize_ShouldThrowForInvalidInterpolationExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<DynamicTagToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
