/********************************************************************************
* TokenTests.MixinBlock.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class MixinBlockTokenTests : TokenTest
    {
        [TestCase("block")]
        [TestCase("block ")]
        [TestCase("block\t  ")]
        public static void TryTokenize_ShouldReturnMixinBlockToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<MixinBlockToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinBlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "block  \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Content"));

            Token token = AssertTokenizes<MixinBlockToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinBlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_statement.Length + 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("blocks")]
        [TestCase("BLOCK")]
        [TestCase(" block")]
        [TestCase("block content")]
        public static void TryTokenize_ShouldRejectNonMixinBlockToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<MixinBlockToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
