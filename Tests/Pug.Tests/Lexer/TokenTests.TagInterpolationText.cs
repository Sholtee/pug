/********************************************************************************
* TokenTests.TagInterpolationText.cs                                           *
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
    internal sealed class TagInterpolationTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnOneTagInterpolationTextToken()
        {
            using SourceReader source = new(new StringReader("Hello #{name}!"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 7),
                    Value = "Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeTagInterpolation()
        {
            using SourceReader source = new(new StringReader("Hello #[strong text]"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 7),
                    Value = "Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Read(0, 14).ToString(), Is.EqualTo("#[strong text]"));
        }

        [Test]
        public static void TryTokenize_ShouldUnescapeEscapedInterpolationStart()
        {
            using SourceReader source = new(new StringReader("Hello \\#{name}"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 15),
                    Value = "Hello #{name}"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldUnescapeEscapedTagInterpolationStart()
        {
            using SourceReader source = new(new StringReader("Hello \\#[strong]"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 17),
                    Value = "Hello #[strong]"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase('#')]
        [TestCase('!')]
        public static void TryTokenize_ShouldNotConsumeLineBreakAfterEscapedInterpolationStart(char marker)
        {
            using SourceReader source = new(new StringReader($"Hello \\{marker}{{\nspan"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 10),
                    Value = $"Hello {marker}{{"
                }));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [TestCase('#')]
        [TestCase('!')]
        public static void TryTokenize_ShouldNotReadPastEndAfterEscapedInterpolationStart(char marker)
        {
            using SourceReader source = new(new StringReader($"Hello \\{marker}{{"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 10),
                    Value = $"Hello {marker}{{"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForUnsupportedLineEnding()
        {
            using SourceReader source = new(new StringReader("Hello\rnext"));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<TagInterpolationTextToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.TextToken_UnsupportedLineEnding));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 6)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeLineBreak()
        {
            using SourceReader source = new(new StringReader("Hello\np Next"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 6),
                    Value = "Hello"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 6)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [Test]
        public static void TryTokenize_ShouldKeepClosingBracketInText()
        {
            using SourceReader source = new(new StringReader("Hello ] text"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 13),
                    Value = "Hello ] text"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("Hello #!", 9)]
        [TestCase("#!", 3)]
        public static void TryTokenize_ShouldKeepBareInterpolationPrefixesInText(string input, int endColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TagInterpolationTextToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, endColumn),
                    Value = input
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("")]
        [TestCase("\n")]
        [TestCase("#{name}")]
        [TestCase("!{html}")]
        public static void TryTokenize_ShouldRejectNonTagInterpolationTextToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TagInterpolationTextToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
