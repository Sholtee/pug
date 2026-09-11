/********************************************************************************
* TokenTests.TagInterpolationText.cs                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class TagInterpolationTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnTagInterpolationTextToken()
        {
            using SourceReader source = new(new StringReader("important] trailing"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 10)
                        ),
                        Value = "important"
                    }));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 10)));
                    Assert.That(source.Read(0, 10).ToString(), Is.EqualTo("] trailing"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeValueInterpolation()
        {
            using SourceReader source = new(new StringReader("Hello #{name}]"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
            {
                SourceSpan = new
                (
                    null,
                    new SourceLocation(1, 1),
                    new SourceLocation(1, 7)
                ),
                Value = "Hello "
            }));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("#{name}]"));
        }

        [Test]
        public static void TryTokenize_ShouldUnescapeEscapedTagInterpolationStart()
        {
            using SourceReader source = new(new StringReader("\\#[strong text]"));

            Token token = AssertTokenizes<TagInterpolationTextToken>(new LexerState(source));

            Assert.That(token, Is.EqualTo(new TagInterpolationTextToken
            {
                SourceSpan = new
                (
                    null,
                    new SourceLocation(1, 1),
                    new SourceLocation(1, 15)
                ),
                Value = "#[strong text"
            }));
            Assert.That(source.Peek(0), Is.EqualTo(']'));
        }

        [TestCase("]")]
        [TestCase("#{name}")]
        [TestCase("#[strong text]")]
        [TestCase("\n")]
        public static void TryTokenize_ShouldRejectNonTagInterpolationText(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TagInterpolationTextToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
