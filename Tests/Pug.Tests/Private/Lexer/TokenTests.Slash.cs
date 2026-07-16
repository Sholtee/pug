/********************************************************************************
* TokenTests.Slash.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class SlashTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnSlashToken()
        {
            SourceReader source = new(new StringReader("/text"));

            Token token = TokenTest.AssertTokenizes(SlashToken.TryTokenize(new LexerState(source)));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak(string lineBreak)
        {
            SourceReader source = new(new StringReader("/ \t" + lineBreak + "text"));

            Token token = TokenTest.AssertTokenizes(SlashToken.TryTokenize(new LexerState(source)));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.Read(0, lineBreak.Length + 4).ToString(), Is.EqualTo(lineBreak + "text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceAtEndOfSource()
        {
            SourceReader source = new(new StringReader("/ \t"));

            Token token = TokenTest.AssertTokenizes(SlashToken.TryTokenize(new LexerState(source)));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.EndOfSource, Is.True);
        }

        [Test]
        public static void TryTokenize_ShouldConsumeWhitespaceBeforeText()
        {
            SourceReader source = new(new StringReader("/ text"));

            Token token = TokenTest.AssertTokenizes(SlashToken.TryTokenize(new LexerState(source)));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 3)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" /")]
        public static void TryTokenize_ShouldRejectNonSlashToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(SlashToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void Tokenizer_ShouldRecognizeExplicitSelfClosingTag()
        {
            SourceReader source = new(new StringReader("br/"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 3),
                        Value = "br"
                    },
                    new SlashToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 4)
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.EndOfSource, Is.True);
        }

        [TestCase("br/ text")]
        [TestCase("br/\ttext")]
        public static void Tokenizer_ShouldRejectTextAfterSlash(string input)
        {
            SourceReader source = new(new StringReader(input));

            Assert.Throws<InvalidOperationException>(() => Tokenizer.TryTokenize(source).ToArray());
            Assert.That(source.Location, Is.EqualTo(new Location(1, 5)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }
    }
}
