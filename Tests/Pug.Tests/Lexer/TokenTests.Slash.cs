/********************************************************************************
* TokenTests.Slash.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;

    [TestFixture]
    internal sealed class SlashTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnSlashToken()
        {
            using SourceReader source = new(new StringReader("/text"));

            Token token = AssertTokenizes<SlashToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 2)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceBeforeLineBreak(string lineBreak)
        {
            using SourceReader source = new(new StringReader("/ \t" + lineBreak + "text"));

            Token token = AssertTokenizes<SlashToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 4)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.Read(0, lineBreak.Length + 4).ToString(), Is.EqualTo(lineBreak + "text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingWhitespaceAtEndOfSource()
        {
            using SourceReader source = new(new StringReader("/ \t"));

            Token token = AssertTokenizes<SlashToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 4)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.EndOfSource, Is.True);
        }

        [Test]
        public static void TryTokenize_ShouldConsumeWhitespaceBeforeText()
        {
            using SourceReader source = new(new StringReader("/ text"));

            Token token = AssertTokenizes<SlashToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new SlashToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 3)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" /")]
        public static void TryTokenize_ShouldRejectNonSlashToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<SlashToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void Lexer_ShouldRecognizeExplicitSelfClosingTag()
        {
            using SourceReader source = new(new StringReader("br/"));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 3)
                        ),
                        Value = "br"
                    },
                    new SlashToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 3),
                            new SourceLocation(1, 4)
                        )
                    },
                    new EosToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 4),
                            new SourceLocation(1, 4)
                        )
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.EndOfSource, Is.True);
        }

        [Test]
        public static void Lexer_ShouldRecognizeExplicitSelfClosingTagBeforeLineBreak()
        {
            using SourceReader source = new(new StringReader("br/\np"));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            Assert.That
            (
                tokens.Select(static token => token.GetType()),
                Is.EqualTo
                (
                    new[]
                    {
                        typeof(TagToken),
                        typeof(SlashToken),
                        typeof(NewlineToken),
                        typeof(TagToken),
                        typeof(EosToken)
                    }
                )
            );
        }

        [TestCase("br/ text", "text", 5)]
        [TestCase("br/\ttext", "text", 5)]
        [TestCase("br/.class", ".class", 4)]
        [TestCase("br/#main", "#main", 4)]
        [TestCase("br/(class='primary')", "(class='primary')", 4)]
        [TestCase("br/= value", "= value", 4)]
        public static void Lexer_ShouldRejectTagContinuationsAfterSlash(string input, string remaining, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => Lexer.Tokenize(source).ToArray()
            )!;

            Assert.That(error.Diagnostics[0].Message, Does.Contain(nameof(EosToken)));
            foreach (string expectedTokenName in LayoutToken.ExpectedTokenNames)
                Assert.That(error.Diagnostics[0].Message, Does.Contain(expectedTokenName));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(source.Location));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, column)));
            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }
    }
}
