/********************************************************************************
* TokenTests.Dot.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class DotTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnDotToken()
        {
            SourceReader source = new(new StringReader(".\n  text"));
            LexerState state = new(source);

            Assert.That(state.ModeState, Is.Null);

            Token token = TokenTest.AssertTokenizes(DotToken.TryTokenize(state));

            Assert.That(
                token,
                Is.EqualTo(new DotToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("\n  text"));
            Assert.That(state.ModeState, Is.TypeOf<PipelessTextContext>());
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak()
        {
            SourceReader source = new(new StringReader(". \t\r\n  text"));

            Token token = TokenTest.AssertTokenizes(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                token,
                Is.EqualTo(new DotToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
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
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(DotToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
