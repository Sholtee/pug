/********************************************************************************
* TokenTests.TagInterpolationText.cs                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class TagInterpolationTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldStopBeforeClosingBracket()
        {
            using SourceReader source = new(new StringReader("important] trailing"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 10)
                        ),
                        Value = "important"
                    }));
                    Assert.That(source.Read(0, 10).ToString(), Is.EqualTo("] trailing"));
                }
            );
        }

        [TestCase("#{name}]")]
        [TestCase("!{name}]")]
        [TestCase("#[strong text]]")]
        public static void TryTokenize_ShouldStopBeforeInterpolation(string remaining)
        {
            using SourceReader source = new(new StringReader("Hello " + remaining));

            Token token = AssertTokenizes<TagInterpolationTextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 7)
                        ),
                        Value = "Hello "
                    }));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase(@"\#[strong text]", "#[strong text")]
        [TestCase(@"\#{name}]", "#{name}")]
        [TestCase(@"\!{name}]", "!{name}")]
        public static void TryTokenize_ShouldUnescapeInterpolationStart(string input, string expected)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagInterpolationTextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, input.Length)
                        ),
                        Value = expected
                    }));
                    Assert.That(source.Peek(0), Is.EqualTo(']'));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReportUnsupportedLineEnding()
        {
            using SourceReader source = new(new StringReader("text\rnext]"));

            Diagnostic error = AssertReportsError<TagInterpolationTextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TextToken_UnsupportedLineEnding));
                    Assert.That(error.Code, Is.EqualTo("PUG012"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 5)));
                }
            );
        }

        [TestCase("")]
        [TestCase("]")]
        [TestCase("#{name}")]
        [TestCase("!{name}")]
        [TestCase("#[strong text]")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldRejectNonText(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TagInterpolationTextToken>(CreateStateFor(source));
        }
    }
}
