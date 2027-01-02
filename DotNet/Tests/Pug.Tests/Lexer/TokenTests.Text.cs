/********************************************************************************
* TokenTests.Text.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class TextTokenTests : TokenTest
    {
        [TestCase("#{name}")]
        [TestCase("!{html}")]
        [TestCase("#[strong text]")]
        public static void TryTokenize_ShouldStopBeforeInterpolation(string interpolation)
        {
            using SourceReader source = new(new StringReader("Hello " + interpolation));

            Token token = AssertTokenizes<TextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 7)
                            ),
                            Value = "Hello "
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 7)));
                    Assert.That(source.Read(0, interpolation.Length).ToString(), Is.EqualTo(interpolation));
                }
            );
        }

        [TestCase("Hello \\#{name}", "Hello #{name}")]
        [TestCase("Hello \\!{html}", "Hello !{html}")]
        [TestCase("Hello \\#[strong]", "Hello #[strong]")]
        [TestCase("\\#{first}\\!{second}\\#[strong]", "#{first}!{second}#[strong]")]
        public static void TryTokenize_ShouldUnescapeInterpolation(string input, string expected)
        {
            using SourceReader source = new(new StringReader(input));
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            Token token = AssertTokenizes<TextToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = expected
                        })
                    );
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
            pool.Verify();
        }

        [Test]
        public static void TryTokenize_ShouldReturnBufferAfterLineEndingError()
        {
            using SourceReader source = new
            (
                new StringReader("\\#{literal}\rbad")
            );
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            Diagnostic error = AssertReportsError<TextToken>(state);

            Assert.That(error.Code, Is.EqualTo("PUG012"));
            pool.Verify();
        }

        [Test]
        public static void TryTokenize_ShouldReturnBufferAfterSourceFailure()
        {
            IOException failure = new();
            Mock<TextReader> reader = CreateFailingReader("\\#{literal}", failure);
            using SourceReader source = new(reader.Object, leaveOpen: true);
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            IOException actual = Assert.Throws<IOException>
            (
                () => TryTokenize<TextToken>(state)
            )!;

            Assert.That(actual, Is.SameAs(failure));
            pool.Verify();
        }

        [TestCase("#{")]
        [TestCase("!{")]
        [TestCase("#[")]
        public static void TryTokenize_ShouldStopAtLineBreakAfterEscapedPrefix(string prefix)
        {
            using SourceReader source = new(new StringReader($"Hello \\{prefix}\nspan"));

            Token token = AssertTokenizes<TextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 10)
                            ),
                            Value = $"Hello {prefix}"
                        })
                    );
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                }
            );
        }

        [TestCase("#{")]
        [TestCase("!{")]
        [TestCase("#[")]
        public static void TryTokenize_ShouldAcceptEscapedPrefixAtEnd(string prefix)
        {
            using SourceReader source = new(new StringReader($"Hello \\{prefix}"));

            Token token = AssertTokenizes<TextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 10)
                            ),
                            Value = $"Hello {prefix}"
                        })
                    );
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase("\r", 1)]
        [TestCase("Hello\rnext", 6)]
        public static void TryTokenize_ShouldReportUnsupportedLineEnding(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<TextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TextToken_UnsupportedLineEnding));
                    Assert.That(error.Code, Is.EqualTo("PUG012"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            using SourceReader source = new(new StringReader("Hello" + lineBreak + "p Next"));

            Token token = AssertTokenizes<TextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 6)
                            ),
                            Value = "Hello"
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 6)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("Hello")]
        [TestCase(" Hello ")]
        [TestCase("Hello ] text")]
        [TestCase("Hello #!")]
        [TestCase("#!")]
        [TestCase("!text")]
        [TestCase("Hello \\world")]
        [TestCase("\\#text")]
        [TestCase("\\![text]")]
        [TestCase("Hello \\")]
        public static void TryTokenize_ShouldPreserveLiteralText(string input)
        {
            using SourceReader source = new(new StringReader(input));
            Mock<IStringBuilderPool> pool = new(MockBehavior.Strict);

            Token token = AssertTokenizes<TextToken>
            (
                CreateStateFor(source, stringBuilderPool: pool.Object)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = input
                        })
                    );
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
            pool.VerifyNoOtherCalls();
        }

        [TestCase("")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("#{name}")]
        [TestCase("!{html}")]
        [TestCase("#[strong text]")]
        public static void TryTokenize_ShouldRejectNonTextToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TextToken>(CreateStateFor(source));
        }
    }
}
