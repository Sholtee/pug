/********************************************************************************
* TokenTests.Text.cs                                                           *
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
    internal sealed class TextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnOneTextToken()
        {
            using SourceReader source = new(new StringReader("Hello #{name}!"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 7)
                    ),
                    Value = "Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeTagInterpolation()
        {
            using SourceReader source = new(new StringReader("Hello #[strong text]"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 7)
                    ),
                    Value = "Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Read(0, 14).ToString(), Is.EqualTo("#[strong text]"));
        }

        [Test]
        public static void TryTokenize_ShouldUnescapeEscapedInterpolationStart()
        {
            using SourceReader source = new(new StringReader("Hello \\#{name}"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 15)
                    ),
                    Value = "Hello #{name}"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldUnescapeEscapedTagInterpolationStart()
        {
            using SourceReader source = new(new StringReader("Hello \\#[strong]"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 17)
                    ),
                    Value = "Hello #[strong]"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase('#')]
        [TestCase('!')]
        public static void TryTokenize_ShouldNotConsumeLineBreakAfterEscapedInterpolationStart(char marker)
        {
            using SourceReader source = new(new StringReader($"Hello \\{marker}{{\nspan"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 10)
                    ),
                    Value = $"Hello {marker}{{"
                }));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [TestCase('#')]
        [TestCase('!')]
        public static void TryTokenize_ShouldNotReadPastEndAfterEscapedInterpolationStart(char marker)
        {
            using SourceReader source = new(new StringReader($"Hello \\{marker}{{"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 10)
                    ),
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
                () => TryTokenize<TextToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.TextToken_UnsupportedLineEnding));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 6)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeLineBreak()
        {
            using SourceReader source = new(new StringReader("Hello\np Next"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 6)
                    ),
                    Value = "Hello"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 6)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [Test]
        public static void TryTokenize_ShouldKeepClosingBracketInText()
        {
            using SourceReader source = new(new StringReader("Hello ] text"));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 13)
                    ),
                    Value = "Hello ] text"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("Hello #!", 9)]
        [TestCase("#!", 3)]
        [TestCase("!text", 6)]
        public static void TryTokenize_ShouldKeepBareInterpolationPrefixesInText(string input, int endColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TextToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new TextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, endColumn)
                    ),
                    Value = input
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("")]
        [TestCase("\n")]
        [TestCase("#{name}")]
        [TestCase("!{html}")]
        public static void TryTokenize_ShouldRejectNonTextToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TextToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
