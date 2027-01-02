/********************************************************************************
* TokenTests.Slash.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class SlashTokenTests : TokenTest
    {
        [TestCase("")]
        [TestCase("text")]
        [TestCase("/")]
        public static void TryTokenize_ShouldConsumeSingleSlash(string remaining)
        {
            using SourceReader source = new(new StringReader("/" + remaining));

            Token token = AssertTokenizes<SlashToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new SlashToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 2)
                            )
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase("\ntext")]
        [TestCase("\r\ntext")]
        public static void TryTokenize_ShouldConsumeInlineWhitespace(string remaining)
        {
            using SourceReader source = new(new StringReader("/ \t" + remaining));

            Token token = AssertTokenizes<SlashToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new SlashToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 4)
                            )
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" /")]
        public static void TryTokenize_ShouldRejectNonSlashToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<SlashToken>(CreateStateFor(source));
        }

        [TestCase("br/")]
        [TestCase("br/ \t")]
        public static void Lexer_ShouldRecognizeSelfClosingTag(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token[] tokens = Tokenize(source);

            Assert.That
            (
                tokens.Select(static token => token.GetType()),
                Is.EqualTo(new[] { typeof(TagToken), typeof(SlashToken), typeof(EosToken) })
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void Lexer_ShouldRecognizeNewlineAfterSlash(string lineBreak)
        {
            using SourceReader source = new(new StringReader("br/ \t" + lineBreak + "p"));

            Token[] tokens = Tokenize(source);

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

        [TestCase("br/ text", 5)]
        [TestCase("br/\ttext", 5)]
        [TestCase("br/.class", 4)]
        [TestCase("br/#main", 4)]
        [TestCase("br/(class='primary')", 4)]
        [TestCase("br/= value", 4)]
        [TestCase("br//", 4)]
        public static void Lexer_ShouldRejectContinuationAfterSlash(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertLexingError(source);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Does.Contain(nameof(EosToken)));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, column)));
                }
            );
        }
    }
}
