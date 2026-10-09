/********************************************************************************
* TokenTests.Dot.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class DotTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnDotToken()
        {
            using SourceReader source = new(new StringReader(".\n  text"));
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<DotToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new DotToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 2)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("\n  text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak()
        {
            using SourceReader source = new(new StringReader(". \t\r\n  text"));

            Token token = AssertTokenizes<DotToken>(CreateStateFor(source));

            Assert.That(
                token,
                Is.EqualTo(new DotToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 4)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("\r\n  text"));
        }

        [TestCase("")]
        [TestCase(".")]
        [TestCase(". ")]
        [TestCase(".text")]
        [TestCase(".\r")]
        [TestCase(" .\n")]
        public static void TryTokenize_ShouldRejectNonDotToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DotToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
