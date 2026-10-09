/********************************************************************************
* TokenTests.Newline.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class NewlineTokenTests : TokenTest
    {
        [TestCase("\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithCrLf")]
        public static void TryTokenize_ShouldReturnNewlineTokenForSameIndentation(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"{lineBreak}span"));

            Token token = AssertTokenizes<NewlineToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnNewlineTokenForBlankLine()
        {
            using SourceReader source = new(new StringReader("\n\nspan"));

            Token token = AssertTokenizes<NewlineToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [Test]
        public static void TryTokenize_ShouldTreatTrailingWhitespaceAsBlankLine()
        {
            using SourceReader source = new(new StringReader("\n  "));
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<NewlineToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 1)
                    )
                }));
            Assert.That(state.Indentation.IndentCharacter, Is.Null);
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentationFromBlankLine()
        {
            using SourceReader source = new(new StringReader("\n\t\n  span"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<NewlineToken>(state);
            Token token = AssertTokenizes<LayoutToken>(state);

            Assert.That(token, Is.TypeOf<IndentToken>());
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldNotValidateIndentationOnBlankLine()
        {
            using SourceReader source = new(new StringReader("\n  span\n\t\n  sibling"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<LayoutToken>(state);
            source.Consume(4);
            AssertTokenizes<NewlineToken>(state);
            Token token = AssertTokenizes<NewlineToken>(state);

            Assert.That(token, Is.TypeOf<NewlineToken>());
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("sibling"));
        }
    }
}
