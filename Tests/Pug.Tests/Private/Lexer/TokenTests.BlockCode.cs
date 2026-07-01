/********************************************************************************
* TokenTests.BlockCode.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class BlockCodeTokenTests
    {
        [TestCase("-")]
        [TestCase("- ")]
        [TestCase("-\t")]
        public static void TryTokenize_ShouldReturnBlockCodeTokenAtEndOfSource(string input)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(BlockCodeToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new BlockCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnBlockCodeTokenBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnBlockCodeTokenBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldReturnBlockCodeTokenBeforeLineBreak(string lineBreak)
        {
            string input = "-" + lineBreak + "  var title = \"Pug\"";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(BlockCodeToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new BlockCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak()
        {
            SourceReader source = new(new StringReader("-  \n  var title = \"Pug\""));

            Token token = TokenTest.AssertTokenizes(BlockCodeToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new BlockCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [TestCase("")]
        [TestCase("--")]
        [TestCase("- code")]
        [TestCase("-:")]
        [TestCase("-:\n")]
        [TestCase("-\tcode")]
        [TestCase("code")]
        public static void TryTokenize_ShouldRejectNonBlockCodeToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(BlockCodeToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
